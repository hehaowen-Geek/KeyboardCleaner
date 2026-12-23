#if SAFE_TESTS
using System;
using System.ComponentModel;
using System.Threading;

namespace KeyboardCleaner
{
    internal static class SessionTests
    {
        private const int Down = 0x100;
        private const int Timeout = 5000;
        private const long StartTime = 123456789;

        private static void Check(bool condition, string description)
        {
            if (!condition) throw new Exception("Session test failed: " + description);
        }

        // Script each event on the worker. No keyboard, hook, wall clock or sleep.
        private sealed class Fake : IKeyboardSource
        {
            internal long Now = StartTime;
            internal bool Desktop = true, Held, ClockFault, CleanupFault;
            internal int Pumps;
            internal Action Installing, Pump;
            internal Func<int, int, bool> Blocks;
            internal readonly CleaningSession Session;
            private int disposals;
            private bool blockedDuringDisposal;

            internal Fake()
            {
                Session = new CleaningSession(30, ReadClock, () => this);
            }

            private long ReadClock()
            {
                if (ClockFault) throw new InvalidOperationException("Simulated clock failure");
                return Now;
            }
            public bool IsInputDesktop() { return Desktop; }
            public bool HasHeldKey() { return Held; }
            public void Install(Func<int, int, bool> callback)
            {
                Blocks = callback;
                if (Installing != null) Installing();
            }
            public void PumpOnce()
            {
                if (++Pumps > 300 || Pump == null) throw new Exception("Unexpected pump");
                Pump();
            }
            public void Dispose()
            {
                disposals++;
                blockedDuringDisposal = Blocks != null && Blocks(0, Down);
                if (CleanupFault) throw new Win32Exception(6);
            }

            internal void Run(Mode expected)
            {
                Session.Start();
                VerifyEnd(expected);
            }
            internal void VerifyEnd(Mode expected)
            {
                Check(Session.WaitForExit(Timeout), "worker did not exit");
                Check(Session.State == expected, "expected " + expected + ", got " + Session.State);
                Check(disposals == 1 && !blockedDuringDisposal, "must release before disposing once");
                Session.UiTick();
                Check(!Session.Running && (Blocks == null || !Blocks(0, Down)), "late callback");
            }
        }

        private static Fake CancelWhilePaused(bool installing, Fake previous)
        {
            var f = new Fake();
            using (var reached = new ManualResetEventSlim())
            using (var resume = new ManualResetEventSlim())
            {
                Action pause = delegate
                {
                    reached.Set();
                    if (!resume.Wait(Timeout)) throw new TimeoutException();
                };
                if (installing) f.Installing = pause;
                else f.Pump = pause;
                f.Session.Start();
                try
                {
                    Check(reached.Wait(Timeout), "worker did not reach barrier");
                    if (installing)
                        Check(f.Session.State == Mode.Starting && !f.Blocks(0, Down), "pending installation");
                    else
                    {
                        Check(!previous.Blocks(0, Down), "old session isolated");
                        foreach (int message in new[] { Down, 0x101, 0x104, 0x105 })
                            Check(f.Blocks(0, message), "keyboard message " + message);
                        Check(!f.Blocks(0, 0x200) && !f.Blocks(0, 0x201) && !f.Blocks(0, 0x102),
                            "mouse and unrelated messages must pass");
                        Check(!f.Blocks(-1, Down) && !f.Blocks(1, Down), "only HC_ACTION");
                    }
                    f.Session.Stop(Mode.Stopped);
                    f.Session.Stop(Mode.Interrupted);
                    Check(!f.Blocks(0, Down), "must release without waiting for worker");
                }
                finally { resume.Set(); }
                f.VerifyEnd(Mode.Stopped);
            }
            return f;
        }

        private static void PreflightAndErrors()
        {
            var held = new Fake { Held = true };
            held.Run(Mode.KeyHeld);
            Check(held.Blocks == null, "held key before installation");

            var late = new Fake();
            late.Installing = () => late.Held = true;
            late.Run(Mode.KeyHeld);
            Check(late.Pumps == 0, "held key during installation");

            var slow = new Fake();
            slow.Installing = () => slow.Now += CleaningSession.MaxSilenceMs;
            slow.Run(Mode.Unresponsive);
            Check(slow.Pumps == 0, "stale start");

            var denied = new Fake { Installing = delegate { throw new Win32Exception(5); } };
            denied.Run(Mode.Failed);
            Check(denied.Session.ErrorCode == 5 && denied.Pumps == 0, "installation failure");

            var broken = new Fake { Pump = delegate { throw new Win32Exception(6); } };
            broken.Run(Mode.Failed);
            Check(broken.Session.ErrorCode == 6, "worker failure");

            var switched = new Fake();
            switched.Pump = () => switched.Desktop = false;
            switched.Run(Mode.Interrupted);

            var fault = new Fake { CleanupFault = true };
            bool callbackReleased = false;
            fault.Pump = delegate
            {
                fault.ClockFault = true;
                callbackReleased = !fault.Blocks(0, Down);
                fault.ClockFault = false;
            };
            fault.Run(Mode.Failed);
            Check(callbackReleased && fault.Pumps == 1, "callback and cleanup failure must fail open");
        }

        private static void Deadlines()
        {
            foreach (int seconds in new[] { 30, 60, 120 })
            {
                var duration = new CleaningSession(seconds, () => StartTime, () => new Fake());
                Check(duration.Deadline == StartTime + seconds * 1000L, "duration " + seconds);
            }
            foreach (int invalid in new[] { -1, 0, 59, 121, int.MaxValue })
            {
                try
                {
                    new CleaningSession(invalid, () => StartTime, () => new Fake());
                    throw new Exception("invalid duration accepted");
                }
                catch (ArgumentOutOfRangeException) { }
            }

            var f = new Fake();
            bool before = false, at = true;
            f.Pump = delegate
            {
                f.Now += 500;
                if (f.Pumps == 60)
                {
                    f.Now--;
                    before = f.Blocks(0, Down);
                    f.Now++;
                    at = f.Blocks(0, Down);
                }
                else f.Session.UiTick();
            };
            f.Run(Mode.Expired);
            Check(before && !at && f.Pumps == 60, "fixed deadline at 30000 ms");

            var idle = new Fake();
            idle.Pump = () => idle.Now = idle.Session.Deadline;
            idle.Run(Mode.Expired);
            Check(idle.Pumps == 1, "worker expiry with no callbacks");

            var missing = new Fake();
            missing.Pump = () => missing.Now += 500;
            missing.Run(Mode.Unresponsive);
            Check(missing.Now == StartTime + CleaningSession.MaxSilenceMs, "missing UI heartbeat");

            var resumed = new Fake();
            resumed.Pump = delegate
            {
                resumed.Now += 500;
                if (resumed.Now - StartTime == CleaningSession.MaxSilenceMs)
                    resumed.Session.UiTick();
            };
            resumed.Run(Mode.Unresponsive);
            Check(resumed.Now == StartTime + CleaningSession.MaxSilenceMs, "late UI pulse must not rearm");

            var stalled = new Fake();
            bool released = false;
            stalled.Pump = delegate
            {
                // The UI keeps ticking, but the worker never returns to its loop.
                for (int i = 0; i < CleaningSession.MaxPumpGapMs; i += 250)
                {
                    stalled.Now += 250;
                    stalled.Session.UiTick();
                }
                released = !stalled.Session.Running;
            };
            stalled.Run(Mode.Unresponsive);
            Check(released && stalled.Pumps == 1, "missing worker heartbeat");

            var delayed = new Fake();
            bool passed = false;
            delayed.Pump = delegate
            {
                delayed.Now += CleaningSession.MaxPumpGapMs;
                passed = !delayed.Blocks(0, Down);
            };
            delayed.Run(Mode.Unresponsive);
            Check(passed, "late hook callback must pass through");
        }

        internal static void Run()
        {
            PreflightAndErrors();
            Console.WriteLine("PASS session preflight, desktop switch and failure cleanup");
            Fake canceled = CancelWhilePaused(true, null);
            CancelWhilePaused(false, canceled);
            Console.WriteLine("PASS cancellation, event filtering, immediate release and session isolation");
            Deadlines();
            Console.WriteLine("PASS fixed deadline, idle timeout and heartbeat loss");
        }
    }
}
#endif
