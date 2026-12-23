using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace KeyboardCleaner
{
    internal static class Artwork
    {
        private static readonly Color Ink = Color.FromArgb(29, 36, 64);
        private static readonly Color Muted = Color.FromArgb(87, 98, 122);
        private static readonly Color Accent = Color.FromArgb(68, 81, 211);
        private static readonly Color Amber = Color.FromArgb(182, 88, 8);

        internal static void Prepare(Graphics g, float scale)
        {
            g.ScaleTransform(scale, scale);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        }

        private static GraphicsPath Rounded(float x, float y, float w, float h, float r)
        {
            var path = new GraphicsPath();
            float d = r * 2;
            path.AddArc(x, y, d, d, 180, 90);
            path.AddArc(x + w - d, y, d, d, 270, 90);
            path.AddArc(x + w - d, y + h - d, d, d, 0, 90);
            path.AddArc(x, y + h - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private static void Fill(Graphics g, Color color, float x, float y, float w, float h, float r)
        {
            using (GraphicsPath p = Rounded(x, y, w, h, r))
            using (var brush = new SolidBrush(color)) g.FillPath(brush, p);
        }

        private static void Label(Graphics g, string text, float x, float y, float size, Color color,
                                  bool bold = false, bool center = false, string face = "Microsoft YaHei UI")
        {
            using (var format = new StringFormat(StringFormat.GenericTypographic))
            using (var font = new Font(face, size, bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel))
            using (var brush = new SolidBrush(color))
            {
                format.LineAlignment = StringAlignment.Center;
                format.Alignment = center ? StringAlignment.Center : StringAlignment.Near;
                format.FormatFlags |= StringFormatFlags.NoWrap;
                g.DrawString(text, font, brush, x, y, format);
            }
        }

        internal static void Header(Graphics g, string title, string subtitle, Mode mode)
        {
            bool warning = mode == Mode.Failed || mode == Mode.KeyHeld || mode == Mode.Unresponsive;
            Color signal = warning ? Amber : mode == Mode.Active || mode == Mode.Starting
                ? Accent : Color.FromArgb(13, 157, 111);
            Fill(g, Color.FromArgb(28, signal), 26, 29, 20, 20, 10);
            Fill(g, signal, 31, 34, 10, 10, 5);
            Label(g, title, 56, 38, 24, Ink, true);
            Label(g, subtitle, 26, 70, 14, warning ? Amber : Muted);
            using (var p = new Pen(Muted, 1.6f))
            using (var mouse = Rounded(391, 30, 13, 19, 6.5f))
            {
                g.DrawPath(p, mouse);
                g.DrawLine(p, 397.5f, 34, 397.5f, 38);
            }
            Label(g, "鼠标可用", 413, 39, 14, Muted);
        }

        internal static Color DurationColor(bool selected, bool invalid)
        {
            return invalid ? Color.FromArgb(255, 243, 236) : selected ?
                Color.FromArgb(237, 240, 255) : Color.FromArgb(245, 247, 252);
        }

        internal static void Caption(Graphics g, bool idle, bool custom, bool invalid)
        {
            Label(g, idle ? "清洁时长" : "本次时长", 26, 282, 16, Ink, true);
            var range = CleaningSession.MinSeconds + "–" + CleaningSession.MaxSeconds + " 秒";
            if (invalid)
                Label(g, "请输入整数秒数（" + range + "）", 278, 282, 14, Amber);
            else if (idle)
                Label(g, "自定义 " + range, 363, 282, 14, Muted);
            else
                Label(g, "到时自动恢复", 386, 282, 14, Muted);
            using (var field = Rounded(327, 309, 142, 40, 10))
            using (var bg = new SolidBrush(DurationColor(custom, invalid)))
            using (var edge = new Pen(invalid ? Amber : custom ? Accent : Color.FromArgb(212, 218, 232), custom ? 1.7f : 1f))
            {
                g.FillPath(bg, field);
                g.DrawPath(edge, field);
            }
            Label(g, "自定义", 338, 329, 13, custom ? Accent : Muted);
            Label(g, "秒", 443, 329, 13, Muted);
            using (var p = new Pen(Muted, 1.4f))
            {
                g.DrawEllipse(p, 94, 448, 14, 14);
                g.DrawLine(p, 101, 451, 101, 456);
                g.DrawLine(p, 101, 458, 101, 459);
            }
            Label(g, "请避开电源键、Fn 组合键和 Ctrl + Alt + Del。", 116, 455, 14, Muted);
        }

        private static void Panel(Graphics g, bool urgent)
        {
            var rect = new Rectangle(26, 96, 444, 158);
            using (var p = Rounded(rect.X, rect.Y, rect.Width, rect.Height, 18))
            using (var brush = new LinearGradientBrush(rect,
                urgent ? Color.FromArgb(255, 248, 229) : Color.FromArgb(232, 243, 255),
                urgent ? Color.FromArgb(255, 236, 218) : Color.FromArgb(237, 234, 255), 25f))
                g.FillPath(brush, p);
        }

        internal static void Countdown(Graphics g, string time, int remaining, int seconds, bool paused)
        {
            bool urgent = !paused && remaining <= Math.Min(10, seconds / 3);
            Color color = paused ? Color.FromArgb(9, 121, 89) : urgent ? Amber : Accent;
            Panel(g, urgent);
            Label(g, paused ? "本次剩余时间" : urgent ? "即将恢复，请停止擦拭" : "距离自动恢复",
                  248, 126, 15, color, true, true);
            Label(g, time, 248, 174, 62, urgent ? Amber : Ink, true, true, "Segoe UI");
            Fill(g, Color.FromArgb(32, color), 72, 222, 352, 7, 3.5f);
            float width = Math.Max(7, 352f * remaining / seconds);
            Fill(g, color, 72, 222, width, 7, 3.5f);
        }

        private static void Shine(Graphics g, float x, float y, float radius, Color color)
        {
            using (var star = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            {
                float k = radius * 0.24f;
                star.AddBezier(x, y - radius, x + k, y - k, x + k, y - k, x + radius, y);
                star.AddBezier(x + radius, y, x + k, y + k, x + k, y + k, x, y + radius);
                star.AddBezier(x, y + radius, x - k, y + k, x - k, y + k, x - radius, y);
                star.AddBezier(x - radius, y, x - k, y - k, x - k, y - k, x, y - radius);
                g.FillPath(brush, star);
            }
        }

        // Draw keycaps without showing or collecting the user's keystrokes.
        internal static void Keyboard(Graphics g)
        {
            Panel(g, false);
            Color violet = Color.FromArgb(103, 113, 231);
            Color lilac = Color.FromArgb(161, 171, 252);
            Color rim = Color.FromArgb(171, 183, 225);
            for (int i = 10; i >= 1; --i)
                Fill(g, Color.FromArgb(5, Accent), 100 - i, 125 + i / 2f, 296 + i * 2, 108 + i, 14 + i);
            Fill(g, rim, 100, 122, 296, 108, 14);
            Fill(g, Color.FromArgb(251, 253, 255), 100, 118, 296, 108, 14);
            Fill(g, Color.FromArgb(215, 224, 250), 104, 122, 288, 100, 11);
            int[][] rows = {
                new[] { 19, 19, 19, 19, 19, 19, 19, 19, 19, 19, 46 },
                new[] { 29, 19, 19, 19, 19, 19, 19, 19, 19, 19, 36 },
                new[] { 38, 19, 19, 19, 19, 19, 19, 19, 19, 50 },
                new[] { 25, 21, 25, 113, 25, 21, 22 }
            };
            for (int row = 0; row < rows.Length; ++row)
            {
                int x = 110, y = 128 + 23 * row;
                foreach (int width in rows[row])
                {
                    bool accent = (row == 0 && x == 110) || width == 50;
                    Fill(g, accent ? Accent : rim, x, y + 2, width, 17, 4);
                    Fill(g, accent ? violet : width == 113 ? lilac : Color.White, x, y, width, 17, 4);
                    x += width + 4;
                }
            }
            using (var pen = new Pen(Color.White, 1.8f) { LineJoin = LineJoin.Round })
            {
                g.DrawLines(pen, new[] { new Point(370, 179), new Point(370, 185), new Point(357, 185) });
                g.DrawLines(pen, new[] { new Point(361, 181), new Point(357, 185), new Point(361, 189) });
            }
            Shine(g, 74, 154, 16, violet);
            Shine(g, 58, 175, 7, lilac);
            Shine(g, 422, 190, 14, violet);
            Shine(g, 437, 172, 7, lilac);
            Shine(g, 385, 118, 17, Color.White);
        }

        internal static void ButtonFace(Graphics g, CleanButton button, float w, float h, bool hot, bool pressed)
        {
            bool primary = button.Primary;
            bool picked = button.Selected;
            Color tint = Color.FromArgb(237, 240, 255);
            Color fill = primary ? (pressed ? Color.FromArgb(45, 54, 172) : hot ?
                Color.FromArgb(56, 69, 197) : Accent) : picked || pressed ? tint :
                hot ? Color.FromArgb(246, 247, 255) : Color.White;
            Color stroke = primary ? fill : picked || hot ? Accent : Color.FromArgb(212, 218, 232);
            Color text = primary ? Color.White : picked ? Accent : button.Enabled ? Ink : Muted;
            if (primary && !button.Enabled) stroke = fill = Color.FromArgb(154, 163, 192);
            using (var path = Rounded(1, 1, w - 2, h - 2, primary ? 12 : 10))
            using (var brush = new SolidBrush(fill))
            using (var pen = new Pen(stroke, picked ? 1.7f : 1f))
            {
                g.FillPath(brush, path);
                g.DrawPath(pen, path);
            }
            float mid = h / 2;
            if (primary)
            {
                float x = w / 2 - (button.Text.Length * 17 + 28) / 2f;
                using (var pen = new Pen(Color.White, 1.9f))
                using (var body = Rounded(x + 1, mid - 2, 15, 11, 2.5f))
                {
                    g.DrawPath(pen, body);
                    g.DrawArc(pen, x + 4, mid - 10, 9, 10, 180, 180);
                    g.DrawLine(pen, x + 4, mid - 5, x + 4, mid - 2);
                    if (!button.StopAction) g.DrawLine(pen, x + 13, mid - 5, x + 13, mid - 2);
                    g.DrawLine(pen, x + 8.5f, mid + 2, x + 8.5f, mid + 5);
                }
            }
            Label(g, button.Text, w / 2 + (primary ? 14 : 0), mid, primary ? 17 : 15, text, picked || primary, true);
        }
    }

    internal sealed class CleanButton : Button
    {
        private readonly float scale;
        private bool hot, pressed;
        internal readonly bool Primary;
        internal bool Selected, StopAction;

        internal CleanButton(float scale, bool primary)
        {
            this.scale = scale;
            Primary = primary;
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            BackColor = Color.White;
            DoubleBuffered = true;
        }

        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { pressed = true; Invalidate(); base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { pressed = false; Invalidate(); base.OnMouseUp(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(BackColor);
            Artwork.Prepare(g, scale);
            Artwork.ButtonFace(g, this, Width / scale, Height / scale, hot && Enabled, pressed && Enabled);
            g.ResetTransform();
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -6, -6));
        }
    }
}
