using System;
using System.Drawing;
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
        private readonly CleanButton action;
        private readonly CleanButton[] choices = new CleanButton[3];
        private readonly int[] durations = { 30, 60, 120 };
        private readonly float scale;
        private volatile CleaningSession session;
        private int seconds = 60, remaining;
        private Mode mode;
        private string headline, detail;
        private bool startPressed;
        private long allowStartAfter;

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
                    Bounds = Box(26 + i * 151, 308, 142, 42),
                    TabIndex = i
                };
                choice.Click += delegate
                {
                    if (session != null) return;
                    seconds = duration;
                    SetChoices();
                };
                choices[i] = choice;
                Controls.Add(choice);
            }

            action = new CleanButton(scale, true)
            {
                Bounds = Box(26, 372, 444, 54),
                TabIndex = choices.Length
            };
            // Only a left-button gesture that began in the idle state can start.
            // Enter, Space, PerformClick and a double-click on Stop cannot rearm.
            action.MouseDown += delegate(object sender, MouseEventArgs args)
            {
                startPressed = args.Button == MouseButtons.Left && args.Clicks == 1 &&
                               session == null && clock() >= allowStartAfter;
            };
            action.Click += delegate { EndSession(Mode.Stopped); };
            action.MouseClick += delegate(object sender, MouseEventArgs args)
            {
                if (!startPressed || args.Button != MouseButtons.Left || session != null) return;
                startPressed = false;
                session = new CleaningSession(seconds, clock, createSource);
                ShowMode(Mode.Starting);
                session.Start();
                timer.Start();
            };
            Controls.Add(action);
            timer.Tick += delegate { UpdateSession(); };
            ShowMode(Mode.Ready);
        }

        private int Px(int value) { return (int)Math.Round(scale * value); }
        private Rectangle Box(int x, int y, int width, int height)
        {
            return new Rectangle(Px(x), Px(y), Px(width), Px(height));
        }

        private void SetChoices()
        {
            for (int i = 0; i < choices.Length; ++i)
            {
                choices[i].Enabled = session == null;
                choices[i].Selected = seconds == durations[i];
                choices[i].AccessibleName = choices[i].Text + (choices[i].Selected ? "，已选中" : "");
                choices[i].Invalidate();
            }
        }

        private void ShowMode(Mode next, int errorCode = 0)
        {
            mode = next;
            bool busy = session != null;
            TopMost = busy;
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
                    detail = "普通按键已屏蔽。用鼠标点击下方按钮即可恢复输入。";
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
            action.StopAction = busy;
            action.Text = mode == Mode.Starting ? "取消启动" : busy ? "结束清洁，恢复键盘" : "开始清洁";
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
            if (next != Mode.Active)
            {
                timer.Stop();
                session = null;
                startPressed = false;
                allowStartAfter = clock() + SystemInformation.DoubleClickTime;
                ShowMode(next, current.ErrorCode);
                return;
            }

            int left = (int)((current.Deadline - now + 999) / 1000);
            if (mode != next || remaining != left)
            {
                remaining = left;
                if (mode != next) ShowMode(next);
                Text = TimeText + " · 清洁中 · " + AppName;
                Invalidate(Box(26, 96, 444, 158));
            }
        }

        private string TimeText { get { return string.Format("{0:00}:{1:00}", remaining / 60, remaining % 60); } }

        private void EndSession(Mode reason)
        {
            if (session == null) return;
            session.Stop(reason);
            UpdateSession();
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
            if (mode == Mode.Active)
                Artwork.Countdown(g, TimeText, remaining, seconds);
            else
                Artwork.Keyboard(g);
            Artwork.Caption(g, session == null);
        }
    }
}
