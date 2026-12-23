using System;
using System.Threading;

namespace KeyboardCleaner
{
    internal enum Mode
    {
        Ready, Starting, Active, Stopped, Expired, Interrupted, Unresponsive, KeyHeld, Failed
    }

    // All methods, including Dispose, are called on the hook's own thread.
    internal interface IKeyboardSource : IDisposable
    {
        bool IsInputDesktop();
        bool HasHeldKey();
        void Install(Func<int, int, bool> shouldBlock);
        void PumpOnce();
    }

    // One session per deliberate click. A terminal state can never be rearmed,
    // even by a late callback, a delayed installation or a resumed UI timer.
    internal sealed class CleaningSession
    {
        internal const int MaxSilenceMs = 3000;
        // On current Windows a stalled low-level hook can be silently removed
        // after at most 1000 ms. End early on a slow message pump.
        internal const int MaxPumpGapMs = 750;
        private readonly Func<long> clock;
        private readonly Func<IKeyboardSource> createSource;
        private readonly Thread worker;
        private readonly long started;
        private long uiPulse, workerPulse;
        private int state = (int)Mode.Starting;
        private int errorCode;

        internal readonly long Deadline;
        internal Mode State { get { return (Mode)Volatile.Read(ref state); } }
        internal int ErrorCode { get { return Volatile.Read(ref errorCode); } }
        internal bool Running { get { return IsRunning(State); } }

        internal CleaningSession(int seconds, Func<long> clock, Func<IKeyboardSource> createSource)
        {
            if (seconds != 30 && seconds != 60 && seconds != 120)
                throw new ArgumentOutOfRangeException("seconds");
            this.clock = clock;
            this.createSource = createSource;
            started = uiPulse = workerPulse = clock();
            Deadline = checked(started + seconds * 1000);
            worker = new Thread(Run) { IsBackground = true, Name = "Keyboard cleaner" };
        }

        internal void Start()
        {
            try { worker.Start(); }
            catch (Exception) { Stop(Mode.Failed); }
        }

        internal bool WaitForExit(int milliseconds)
        {
            return !worker.IsAlive || worker.Join(milliseconds);
        }

        private static bool IsRunning(Mode mode)
        {
            return mode == Mode.Starting || mode == Mode.Active;
        }

        internal void Stop(Mode reason)
        {
            if (IsRunning(reason) || reason == Mode.Ready)
                throw new ArgumentOutOfRangeException("reason");
            Mode prior;
            do
            {
                prior = State;
                if (!IsRunning(prior)) return;
            }
            while (Interlocked.CompareExchange(ref state, (int)reason, (int)prior) != (int)prior);
        }

        // Check the previous heartbeat BEFORE updating it. A stalled thread
        // cannot renew its own lease on wake. The absolute deadline never moves.
        private bool Check(long now)
        {
            if (now >= Deadline)
                Stop(Mode.Expired);
            else if (now < started || now - Interlocked.Read(ref uiPulse) >= MaxSilenceMs ||
                     (State == Mode.Active && now - Interlocked.Read(ref workerPulse) >= MaxPumpGapMs) ||
                     (State == Mode.Starting && now - started >= MaxSilenceMs))
                Stop(Mode.Unresponsive);
            return Running;
        }

        internal long UiTick()
        {
            long now = clock();
            if (Check(now)) Interlocked.Exchange(ref uiPulse, now);
            return now;
        }

        private bool ShouldBlock(int code, int message)
        {
            // HC_ACTION only. Never inspect the key code, text or device data.
            if (code != 0 || (message != 0x100 && message != 0x101 &&
                              message != 0x104 && message != 0x105)) return false;
            try
            {
                return State == Mode.Active && Check(clock()) && State == Mode.Active;
            }
            catch (Exception)
            {
                Stop(Mode.Failed);
                return false;
            }
        }

        private bool SafeToStart(IKeyboardSource source)
        {
            if (!source.IsInputDesktop()) Stop(Mode.Interrupted);
            else if (source.HasHeldKey()) Stop(Mode.KeyHeld);
            return Check(clock());
        }

        private void Run()
        {
            IKeyboardSource source = null;
            try
            {
                if (!Check(clock())) return;
                source = createSource();
                if (!SafeToStart(source)) return;
                source.Install(ShouldBlock);
                if (!SafeToStart(source)) return;
                Interlocked.Exchange(ref workerPulse, clock());
                Interlocked.CompareExchange(ref state, (int)Mode.Active, (int)Mode.Starting);
                while (Running)
                {
                    long now = clock();
                    if (!Check(now)) break;
                    Interlocked.Exchange(ref workerPulse, now);
                    if (!source.IsInputDesktop())
                    {
                        Stop(Mode.Interrupted);
                        break;
                    }
                    source.PumpOnce();
                }
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Volatile.Write(ref errorCode, ex.NativeErrorCode);
                Stop(Mode.Failed);
            }
            catch (Exception) { Stop(Mode.Failed); }
            finally
            {
                // Fail open before unloading. Even if Unhook fails, this worker
                // exits without processing more callbacks or retaining a lease.
                Stop(Mode.Failed);
                if (source != null)
                {
                    try { source.Dispose(); }
                    catch (Exception) { /* Already passing input. Let the hook thread terminate. */ }
                }
            }
        }
    }
}
