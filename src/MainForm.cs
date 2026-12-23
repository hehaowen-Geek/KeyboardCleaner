using System;
using System.Drawing;
using System.Globalization;
using System.Windows.Forms;

namespace KeyboardCleaner
{
    internal sealed class MainForm : Form
    {
        private const string AppName = "键盘清洁助手";
        private const int CanvasWidth = 496, CanvasHeight = 486;
        private readonly Func<long> clock;
        private readonly Func<IKeyboardSource> createSource;
        private readonly Timer timer = new Timer { Interval = 100 };
        private readonly CleanButton action, pause;
        private readonly TextBox custom;
        private readonly CleanButton[] choices = new CleanButton[3];
        private readonly int[] durations = { 30, 60, 120 };
        private readonly float scale;
        private volatile CleaningSession session;
        private int seconds = 60, remaining;
        private Mode mode;
        private string headline, detail;
        private bool startPressed, pausePressed, useCustom, invalidDuration;
        private long allowStartAfter, allowPauseAfter;

        internal MainForm(Func<long> clock, Func<IKeyboardSource> createSource)
        {
            this.clock = clock;
            this.createSource = createSource;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.White;
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            DoubleBuffered = true;
            Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                float dpi = g.DpiX / 96f;
                Rectangle area = Screen.FromPoint(Cursor.Position).WorkingArea;
                scale = Math.Min(dpi, Math.Min((area.Width - 26 * dpi) / CanvasWidth,
                                                (area.Height - 60 * dpi) / CanvasHeight));
            }
            ClientSize = new Size(Px(CanvasWidth), Px(CanvasHeight));

            for (int i = 0; i < choices.Length; ++i)
            {
                int duration = durations[i];
                var choice = new CleanButton(scale, false)
                {
                    Text = duration == 30 ? "30 秒" : (duration / 60) + " 分钟",
                    Bounds = Box(26 + i * 100, 308, 92, 42),
                    TabIndex = i
                };
                choice.Click += delegate
                {
                    if (session != null) return;
                    useCustom = false;
                    seconds = duration;
                    SetChoices();
                };
                choices[i] = choice;
                Controls.Add(choice);
            }

            action = new CleanButton(scale, true)
            {
                Bounds = Box(26, 372, 444, 54),
                TabIndex = choices.Length + 1
            };
            // Only a left-button gesture that began in the idle state can start.
            // Enter, Space, PerformClick and a double-click on Stop cannot rearm.
            action.MouseDown += delegate(object sender, MouseEventArgs args)
            {
                startPressed = args.Button == MouseButtons.Left && args.Clicks == 1 &&
                               session == null && !invalidDuration && clock() >= allowStartAfter;
            };
            action.Click += delegate { EndSession(Mode.Stopped); };
            action.MouseClick += delegate(object sender, MouseEventArgs args)
            {
                if (!startPressed || args.Button != MouseButtons.Left || session != null || invalidDuration) return;
                startPressed = false;
                StartSession(null);
            };
            Controls.Add(action);
            custom = new TextBox
            {
                Name = "CustomSeconds",
                AccessibleName = "自定义清洁时长（秒）",
                Text = "90",
                TextAlign = HorizontalAlignment.Center,
                Font = new Font("Segoe UI", 16 * scale, FontStyle.Bold, GraphicsUnit.Pixel),
                BorderStyle = BorderStyle.None,
                ShortcutsEnabled = true,
                TabIndex = choices.Length,
                Width = Px(56)
            };
            custom.Location = new Point(Px(381), Px(329) - custom.PreferredHeight / 2);
            custom.Enter += delegate { ChooseCustom(); };
            custom.TextChanged += delegate { ChooseCustom(); };
            custom.MouseDown += delegate { ChooseCustom(); };
            Controls.Add(custom);
            pause = new CleanButton(scale, false)
            {
                Name = "Pause",
                Bounds = Box(26, 372, 148, 54),
                TabIndex = choices.Length + 2
            };
            pause.MouseDown += delegate(object sender, MouseEventArgs args)
            {
                pausePressed = args.Button == MouseButtons.Left && args.Clicks == 1 &&
                    pause.Enabled && clock() >= allowPauseAfter;
            };
            pause.MouseClick += delegate(object sender, MouseEventArgs args)
            {
                if (!pausePressed || args.Button != MouseButtons.Left || session == null) return;
                pausePressed = false;
                allowPauseAfter = clock() + SystemInformation.DoubleClickTime;
                if (mode == Mode.Active)
                {
                    session.Stop(Mode.Paused);
                    UpdateSession();
                }
                else if (mode == Mode.Paused)
                {
                    if (clock() >= session.Deadline) UpdateSession();
                    else StartSession(session.Deadline);
                }
            };
            Controls.Add(pause);
            timer.Tick += delegate { UpdateSession(); };
            ShowMode(Mode.Ready);
        }

        private void StartSession(long? deadline)
        {
            // Resuming always performs a fresh preflight and hook installation.
            // The old worker stays stopped, and its original deadline still applies.
            session = new CleaningSession(seconds, clock, createSource, deadline);
            ShowMode(Mode.Starting);
            session.Start();
            timer.Start();
        }

        private int Px(int value) { return (int)Math.Round(scale * value); }
        private Rectangle Box(int x, int y, int width, int height)
        {
            return new Rectangle(Px(x), Px(y), Px(width), Px(height));
        }

        private void SetChoices()
        {
            invalidDuration = session == null && useCustom && !TryDuration(custom.Text, out seconds);
            action.Enabled = !invalidDuration;
            custom.Enabled = session == null;
            custom.BackColor = Artwork.DurationColor(useCustom, invalidDuration);
            custom.ForeColor = invalidDuration ? Color.Firebrick : Color.FromArgb(29, 36, 64);
            for (int i = 0; i < choices.Length; ++i)
            {
                choices[i].Enabled = session == null;
                choices[i].Selected = !useCustom && seconds == durations[i];
                choices[i].AccessibleName = choices[i].Text + (choices[i].Selected ? "，已选中" : "");
                choices[i].Invalidate();
            }
            Invalidate(Box(24, 258, 448, 100));
        }

        internal static bool TryDuration(string text, out int value)
        {
            return int.TryParse(text.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out value) &&
                value >= CleaningSession.MinSeconds && value <= CleaningSession.MaxSeconds;
        }

        private void ChooseCustom()
        {
            if (session != null) return;
            useCustom = true;
            SetChoices();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && session == null && Box(326, 308, 144, 42).Contains(e.Location))
            {
                ChooseCustom();
                custom.Focus();
                custom.SelectAll();
            }
        }

        private void ShowMode(Mode next, int errorCode = 0)
        {
            mode = next;
            bool busy = session != null;
            TopMost = busy && mode != Mode.Paused;
            headline = "键盘可用";
            detail = "开启后，内置和外接键盘的普通按键将暂时停用。";
            switch (mode)
            {
                case Mode.Starting:
                    headline = "正在准备";
                    detail = "请松开所有按键，等到清洁模式开启后再擦拭。";
                    break;
                case Mode.Active:
                    headline = "清洁模式已开启";
                    detail = "普通按键已屏蔽。点击结束按钮或按 Ctrl + Alt + Esc 退出。";
                    break;
                case Mode.Paused:
                    headline = "键盘已临时解锁";
                    detail = "现在可以打字。倒计时继续，点击「继续清洁」才会重新屏蔽。";
                    break;
                case Mode.Shortcut:
                    headline = "键盘已恢复";
                    detail = "已通过 Ctrl + Alt + Esc 结束清洁。";
                    break;
                case Mode.Expired:
                case Mode.Stopped:
                    headline = "键盘已恢复";
                    detail = mode == Mode.Expired ? "清洁时间已到，键盘已自动恢复输入。" : "清洁已结束，现在可以正常使用键盘。";
                    break;
                case Mode.Interrupted:
                    headline = "键盘可用";
                    detail = "窗口、桌面或电源状态变化，清洁模式已取消。";
                    break;
                case Mode.Unresponsive:
                    detail = "程序响应超时，已停止清洁。请确认窗口正常后再试。";
                    break;
                case Mode.KeyHeld:
                    detail = "检测到按键仍被按住。请松开所有按键，再点击开始。";
                    break;
                case Mode.Failed:
                    detail = "清洁模式不可用，请关闭工具后重试。";
                    if (errorCode != 0) detail += "（错误 " + errorCode + "）";
                    break;
            }
            bool canPause = mode == Mode.Active || mode == Mode.Paused;
            pause.Visible = pause.Enabled = canPause;
            pause.Text = mode == Mode.Paused ? "继续清洁" : "临时解锁";
            pause.AccessibleDescription = "使用鼠标或触摸板点击，倒计时不会重置";
            action.Bounds = canPause ? Box(186, 372, 284, 54) : Box(26, 372, 444, 54);
            action.StopAction = busy;
            action.Text = mode == Mode.Starting ? "取消启动" : mode == Mode.Paused ?
                "结束清洁" : busy ? "结束清洁，恢复键盘" : "开始清洁";
            action.AccessibleDescription = busy ? "立即恢复键盘输入" : "仅接受鼠标左键点击";
            SetChoices();
            Text = busy ? headline + " · " + AppName : AppName;
            AccessibleDescription = headline + "。" + detail;
            Invalidate();
        }

        internal void UpdateSession()
        {
            var current = session;
            if (current == null) return;
            long now = current.UiTick();
            Mode next = current.State;
            if (next == Mode.Starting) return;
            if (next == Mode.Paused && now >= current.Deadline) next = Mode.Expired;
            if (next != Mode.Active && next != Mode.Paused)
            {
                FinishSession(next, current.ErrorCode);
                return;
            }

            int left = (int)((current.Deadline - now + 999) / 1000);
            if (mode != next || remaining != left)
            {
                remaining = left;
                if (mode != next) ShowMode(next);
                Text = TimeText + (next == Mode.Paused ? " · 临时解锁 · " : " · 清洁中 · ") + AppName;
                Invalidate(Box(26, 96, 444, 158));
            }
        }

        private string TimeText { get { return string.Format("{0:00}:{1:00}", remaining / 60, remaining % 60); } }

        private void EndSession(Mode reason)
        {
            if (session == null) return;
            if (session.State == Mode.Paused)
            {
                FinishSession(reason, 0);
                return;
            }
            session.Stop(reason);
            UpdateSession();
        }

        private void FinishSession(Mode reason, int errorCode)
        {
            timer.Stop();
            session = null;
            startPressed = pausePressed = false;
            allowStartAfter = clock() + SystemInformation.DoubleClickTime;
            ShowMode(reason, errorCode);
        }

        internal void ReleaseKeyboard()
        {
            var current = session;
            if (current != null) current.Stop(Mode.Interrupted);
        }

        protected override void OnResize(EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized) EndSession(Mode.Interrupted);
            base.OnResize(e);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            if (!Visible) EndSession(Mode.Interrupted);
            base.OnVisibleChanged(e);
        }

        protected override void WndProc(ref Message m)
        {
            const int WM_QUERYENDSESSION = 0x11, WM_ENDSESSION = 0x16, WM_POWERBROADCAST = 0x218;
            // Suspend, resume from suspend, or automatic resume.
            long power = m.WParam.ToInt64();
            if (m.Msg == WM_QUERYENDSESSION || m.Msg == WM_ENDSESSION ||
                (m.Msg == WM_POWERBROADCAST && (power == 4 || power == 7 || power == 18)))
                EndSession(Mode.Interrupted);
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            ReleaseKeyboard();
            base.OnFormClosing(e);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ReleaseKeyboard();
                timer.Dispose();
                if (session != null) session.WaitForExit(250);
            }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            var g = e.Graphics;
            Artwork.Prepare(g, scale);
            Artwork.Header(g, headline, detail, mode);
            if (mode == Mode.Active || mode == Mode.Paused)
                Artwork.Countdown(g, TimeText, remaining, seconds, mode == Mode.Paused);
            else
                Artwork.Keyboard(g);
            Artwork.Caption(g, session == null, useCustom, invalidDuration);
        }
    }
}
