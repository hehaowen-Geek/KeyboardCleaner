#if SAFE_TESTS
using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;

namespace KeyboardCleaner
{
    internal static class Tests
    {
        private static void Require(bool ok, string message)
        {
            if (!ok) throw new Exception(message);
        }

        private sealed class SimulatedKeyboard : IKeyboardSource
        {
            internal volatile KeyboardFilter Filter;
            internal volatile bool Disposed;
            internal bool Held;
            internal int Cycles;
            public bool IsInputDesktop() { return true; }
            public bool HasHeldKey() { return Held; }
            public void Install(KeyboardFilter filter) { Filter = filter; }
            public void PumpOnce() { Interlocked.Increment(ref Cycles); Thread.Sleep(2); }
            public void Dispose() { Disposed = true; }
            internal bool Blocked { get { return Filter != null && Filter(0, 0x100); } }
        }

        // Invoke managed events on a hidden form. Never inject system input.
        private static void Raise(Control control, string method, EventArgs args)
        {
            var info = control.GetType().GetMethod(method, BindingFlags.NonPublic | BindingFlags.Instance);
            info.Invoke(control, new object[] { args });
        }

        private static void LeftClick(Button button)
        {
            var mouse = new MouseEventArgs(MouseButtons.Left, 1, 10, 10, 0);
            Raise(button, "OnMouseDown", mouse);
            Raise(button, "OnClick", EventArgs.Empty);
            Raise(button, "OnMouseClick", mouse);
            Raise(button, "OnMouseUp", mouse);
        }

        private static void Snapshot(Form form, string name)
        {
            Require(!form.Visible, "UI test must stay hidden");
            using (var image = new Bitmap(form.Width, form.Height))
            {
                form.DrawToBitmap(image, new Rectangle(0, 0, form.Width, form.Height));
                // A hidden parent's WM_PRINT can skip child HWNDs. Paint them
                // explicitly at their actual client coordinates.
                Point origin = form.PointToScreen(Point.Empty);
                foreach (Control control in form.Controls)
                {
                    if (control.Name == "Pause" && !control.Enabled) continue;
                    var bounds = control.Bounds;
                    bounds.Offset(origin.X - form.Left, origin.Y - form.Top);
                    control.DrawToBitmap(image, bounds);
                }
                image.Save(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name + ".png"), ImageFormat.Png);
            }
        }

        private static void TestWindow()
        {
            long now = 12345000;
            Func<long> clock = () => Interlocked.Read(ref now);
            var keyboard = new SimulatedKeyboard();
            using (var form = new MainForm(clock, () => keyboard))
            {
                var action = (CleanButton)form.Controls[3];
                Snapshot(form, "ready");
                Require(((CleanButton)form.Controls[1]).Selected, "default duration");
                Raise(action, "OnClick", EventArgs.Empty);
                Require(!action.StopAction && keyboard.Filter == null, "no activation with keyboard click");
                Raise(form.Controls[0], "OnClick", EventArgs.Empty);
                LeftClick(action);
                Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "start simulated cleaning");
                form.UpdateSession();
                Require(action.StopAction && !form.Controls[0].Enabled && form.Text.Contains("00:30"), "running status");
                Snapshot(form, "cleaning");
                LeftClick(action);
                Require(!keyboard.Blocked && !action.StopAction, "mouse exit must release immediately");
                LeftClick(action);
                Require(!action.StopAction, "second click must not restart");
                Require(SpinWait.SpinUntil(() => keyboard.Disposed, 2000), "worker stopped");

                keyboard = new SimulatedKeyboard();
                Interlocked.Add(ref now, SystemInformation.DoubleClickTime + 1);
                LeftClick(action);
                Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "restart simulated cleaning");
                for (int i = 1; i <= 60; ++i)
                {
                    Interlocked.Add(ref now, 500);
                    form.UpdateSession();
                    if (i == 42) Snapshot(form, "last-seconds");
                    if (i < 60)
                    {
                        int target = Volatile.Read(ref keyboard.Cycles) + 2;
                        Require(SpinWait.SpinUntil(() => Volatile.Read(ref keyboard.Cycles) >= target, 2000),
                                "worker did not see the simulated clock advance");
                        Require(keyboard.Blocked, "unexpected early timeout");
                    }
                }
                Require(!action.StopAction && !keyboard.Blocked && form.Controls[0].Enabled, "UI timeout");
                Snapshot(form, "restored");
                Require(SpinWait.SpinUntil(() => keyboard.Disposed, 2000), "timeout cleanup");
                keyboard = new SimulatedKeyboard();
                Interlocked.Add(ref now, SystemInformation.DoubleClickTime + 1);
                LeftClick(action);
                Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "simulated close test");
            }
            Require(!keyboard.Blocked && keyboard.Disposed, "form disposal must release keyboard");
        }

        private static void TestDurationAndShortcut()
        {
            var keyboard = new SimulatedKeyboard();
            using (var form = new MainForm(() => 10000L, () => keyboard))
            {
                var action = (CleanButton)form.Controls[3];
                var custom = (TextBox)form.Controls["CustomSeconds"];
                foreach (var bad in new[] { "", " ", "5.5", "-7", "+10", "four", "0", "4", "301", "999999999999" })
                {
                    custom.Text = bad;
                    Require(!action.Enabled, "invalid custom seconds must disable the button");
                    LeftClick(action);
                    Require(!action.StopAction && keyboard.Filter == null, "invalid seconds must never start");
                }
                Snapshot(form, "invalid-duration");
                Raise(form.Controls[0], "OnClick", EventArgs.Empty);
                Require(action.Enabled, "preset must recover from invalid input");
                foreach (var valid in new[] { "5", " 17 ", "30", "300", "137" })
                {
                    custom.Text = valid;
                    Require(action.Enabled && !((CleanButton)form.Controls[0]).Selected, "valid custom seconds");
                }
                LeftClick(action);
                Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "start custom duration");
                form.UpdateSession();
                Require(!custom.Enabled && form.Text.Contains("02:17"), "custom duration displayed and locked");
                Snapshot(form, "custom");
                Require(keyboard.Filter(0, 0x100, 0xA3) && keyboard.Filter(0, 0x104, 0xA4) &&
                        keyboard.Filter(0, 0x104, 0x1B), "shortcut consumed");
                Require(!keyboard.Blocked, "shortcut releases even before the next UI tick");
                form.UpdateSession();
                Require(custom.Enabled && !action.StopAction && form.AccessibleDescription.Contains("Ctrl + Alt + Esc"),
                        "shortcut status and controls restored");
            }
        }

        private static void TestNativeWait()
        {
            bool desktop = false;
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    using (var source = new WindowsKeyboard())
                    {
                        long start = WindowsKeyboard.GetTickCount64();
                        desktop = source.IsInputDesktop();
                        source.PumpOnce();
                        Require(WindowsKeyboard.GetTickCount64() >= start, "native clock");
                    }
                }
                catch (Exception ex) { error = ex; }
            });
            thread.IsBackground = true;
            thread.Start();
            Require(thread.Join(3000), "native message pump timed out");
            if (error != null) throw error;
            Console.WriteLine("PASS native clock, message wait and desktop query (input desktop: {0})", desktop);
        }

        private static void TestTemporaryUnlock()
        {
            long now = 50000;
            var keyboard = new SimulatedKeyboard();
            using (var form = new MainForm(() => Interlocked.Read(ref now), () => keyboard))
            {
                var action = (CleanButton)form.Controls[3];
                var pause = (CleanButton)form.Controls["Pause"];
                var custom = (TextBox)form.Controls["CustomSeconds"];
                custom.Text = "75";
                LeftClick(action);
                Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "start before temporary unlock");
                form.UpdateSession();
                Require(pause.Enabled, "enable pause after successful preflight");
                LeftClick(pause);
                Require(!keyboard.Blocked && !custom.Enabled && form.Text.Contains("临时解锁"), "pause immediately");
                Require(SpinWait.SpinUntil(() => keyboard.Disposed, 2000), "remove hook on pause");
                var retired = keyboard;
                keyboard = new SimulatedKeyboard();
                LeftClick(pause);
                Require(keyboard.Filter == null && form.Text.Contains("临时解锁"), "ignore second tap");
                Interlocked.Add(ref now, 12000);
                form.UpdateSession();
                Snapshot(form, "paused");
                Raise(pause, "OnClick", EventArgs.Empty);
                Require(keyboard.Filter == null && form.Text.Contains("01:03"), "no keyboard resume or timer reset");
                LeftClick(pause);
                Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "mouse-only resume");
                form.UpdateSession();
                Require(!retired.Blocked && form.Text.Contains("01:03"), "original deadline and independent worker");
                Interlocked.Add(ref now, 63000);
                form.UpdateSession();
                Require(!keyboard.Blocked && !action.StopAction, "deadline preserved after resume");
                Require(SpinWait.SpinUntil(() => keyboard.Disposed, 2000), "resumed worker cleanup");

                foreach (bool expire in new[] { true, false })
                {
                    Interlocked.Add(ref now, 12000);
                    keyboard = new SimulatedKeyboard();
                    LeftClick(action);
                    Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "restart before pause");
                    form.UpdateSession();
                    LeftClick(pause);
                    Require(SpinWait.SpinUntil(() => keyboard.Disposed, 2000), "paused worker cleanup");
                    keyboard = new SimulatedKeyboard { Held = true };
                    Interlocked.Add(ref now, expire ? 75000 : 12000);
                    LeftClick(pause);
                    if (!expire)
                        Require(SpinWait.SpinUntil(() => keyboard.Disposed, 2000), "resume preflight");
                    form.UpdateSession();
                    Require(keyboard.Filter == null && !action.StopAction && !pause.Enabled,
                            "resume refused if deadline reached or a key is held");
                }
            }
        }

        private static void TestRealTimeWatchdog()
        {
            var keyboard = new SimulatedKeyboard();
            long start = WindowsKeyboard.GetTickCount64();
            var session = new CleaningSession(60, WindowsKeyboard.GetTickCount64, () => keyboard);
            session.Start();
            Require(SpinWait.SpinUntil(() => keyboard.Blocked, 2000), "simulated session started");
            // No UI heartbeats or input callbacks. The worker alone must release.
            Require(session.WaitForExit(5000), "watchdog did not stop worker");
            long elapsed = WindowsKeyboard.GetTickCount64() - start;
            Require(elapsed >= CleaningSession.MaxSilenceMs && session.State == Mode.Unresponsive,
                    "unexpected real-time watchdog result");
            Require(keyboard.Disposed && !keyboard.Blocked, "watchdog release");
            Console.WriteLine("PASS real-time UI heartbeat timeout after {0} ms (fake keyboard)", elapsed);
        }

        [STAThread]
        internal static int Main()
        {
            try
            {
                Require(typeof(WindowsKeyboard).GetMethod("SetWindowsHookExW",
                    BindingFlags.NonPublic | BindingFlags.Static) == null, "native hook installer present");
                ExitShortcutTests.Run();
                SessionTests.Run();
                TestNativeWait();
                TestRealTimeWatchdog();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                TestWindow();
                Console.WriteLine("PASS hidden window, duration, mouse exit, double click, timeout and disposal");
                TestDurationAndShortcut();
                Console.WriteLine("PASS invalid input, duration bounds, presets and shortcut UI");
                TestTemporaryUnlock();
                Console.WriteLine("PASS pause, deliberate resume, preflight, double-tap protection and fixed deadline");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                return 1;
            }
        }
    }
}
#endif
