using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ZapretHappTray
{
    internal static class Palette
    {
        public static readonly Color Background = Color.FromArgb(32, 33, 45);
        public static readonly Color Card = Color.FromArgb(44, 46, 64);
        public static readonly Color CardHover = Color.FromArgb(65, 67, 92);
        public static readonly Color Border = Color.FromArgb(69, 70, 95);
        public static readonly Color Text = Color.FromArgb(245, 243, 252);
        public static readonly Color TextSoft = Color.FromArgb(225, 223, 239);
        public static readonly Color Muted = Color.FromArgb(184, 184, 208);
        public static readonly Color Dim = Color.FromArgb(168, 168, 193);
        public static readonly Color Accent = Color.FromArgb(184, 174, 241);
        public static readonly Color Green = Color.FromArgb(147, 217, 190);
        public static readonly Color Blue = Color.FromArgb(173, 201, 250);
        public static readonly Color Amber = Color.FromArgb(242, 201, 160);
        public static readonly Color Red = Color.FromArgb(251, 166, 181);
        public static readonly Color LogBackground = Color.FromArgb(41, 43, 59);

        public static readonly Color ButtonPrimary = Color.FromArgb(197, 186, 248);
        public static readonly Color ButtonPrimaryHover = Color.FromArgb(212, 203, 255);
        public static readonly Color ButtonPrimaryPressed = Color.FromArgb(175, 161, 232);
        public static readonly Color ButtonDanger = Color.FromArgb(243, 175, 193);
        public static readonly Color ButtonDangerHover = Color.FromArgb(249, 198, 211);
        public static readonly Color ButtonDangerPressed = Color.FromArgb(229, 154, 181);
        public static readonly Color ButtonNeutral = Color.FromArgb(55, 57, 79);
        public static readonly Color ButtonNeutralHover = Color.FromArgb(72, 75, 102);
        public static readonly Color ButtonNeutralPressed = Color.FromArgb(50, 52, 72);
        public static readonly Color ButtonDisabled = Color.FromArgb(45, 47, 65);
        public static readonly Color ButtonDisabledText = Color.FromArgb(147, 148, 173);
        public static readonly Color ButtonText = Color.FromArgb(45, 37, 70);
    }

    internal static class UiDrawing
    {
        public static GraphicsPath RoundedRect(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float r = Math.Min(radius, Math.Min(rect.Width, rect.Height) / 2f);
            if (r <= 0.5f)
            {
                path.AddRectangle(rect);
                return path;
            }
            float d = r * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class RoundedButton : Button
    {
        private bool _hover;
        private bool _pressed;

        public Color FillColor { get; set; }
        public Color HoverColor { get; set; }
        public Color PressedColor { get; set; }
        public Color TextEnabledColor { get; set; }
        public Color BorderColor { get; set; }
        public bool ShowBorder { get; set; }
        public float Radius { get; set; }

        public RoundedButton()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            UseVisualStyleBackColor = false;
            Cursor = Cursors.Hand;
            Radius = 14f;
            FillColor = Palette.Card;
            HoverColor = Palette.CardHover;
            PressedColor = Palette.Border;
            TextEnabledColor = Palette.Text;
            BorderColor = Palette.Border;
            ShowBorder = false;
            BackColor = Palette.Background;
            ForeColor = Palette.Text;
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Color fill;
            if (!Enabled)
            {
                fill = Palette.ButtonDisabled;
            }
            else if (_pressed)
            {
                fill = PressedColor;
            }
            else if (_hover)
            {
                fill = HoverColor;
            }
            else
            {
                fill = FillColor;
            }

            RectangleF rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = UiDrawing.RoundedRect(rect, Radius))
            {
                using (SolidBrush brush = new SolidBrush(fill))
                {
                    e.Graphics.FillPath(brush, path);
                }
                if (ShowBorder)
                {
                    Color border = Enabled ? BorderColor : Palette.ButtonDisabled;
                    using (Pen pen = new Pen(border, 1f))
                    {
                        e.Graphics.DrawPath(pen, path);
                    }
                }
            }

            Color textColor = Enabled ? TextEnabledColor : Palette.ButtonDisabledText;
            TextRenderer.DrawText(
                e.Graphics,
                Text,
                Font,
                ClientRectangle,
                textColor,
                TextFormatFlags.HorizontalCenter |
                TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine |
                TextFormatFlags.EndEllipsis |
                TextFormatFlags.NoPrefix |
                TextFormatFlags.NoPadding);

            if (Focused && Enabled && ShowFocusCues)
            {
                ControlPaint.DrawFocusRectangle(
                    e.Graphics,
                    new Rectangle(4, 4, Width - 8, Height - 8),
                    textColor,
                    fill);
            }
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            _hover = true;
            Invalidate();
            base.OnMouseEnter(e);
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            _hover = false;
            _pressed = false;
            Invalidate();
            base.OnMouseLeave(e);
        }

        protected override void OnMouseDown(MouseEventArgs mevent)
        {
            if (mevent.Button == MouseButtons.Left)
            {
                _pressed = true;
                Invalidate();
            }
            base.OnMouseDown(mevent);
        }

        protected override void OnMouseUp(MouseEventArgs mevent)
        {
            _pressed = false;
            Invalidate();
            base.OnMouseUp(mevent);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Invalidate();
            base.OnEnabledChanged(e);
        }

        protected override void OnGotFocus(EventArgs e)
        {
            Invalidate();
            base.OnGotFocus(e);
        }

        protected override void OnLostFocus(EventArgs e)
        {
            Invalidate();
            base.OnLostFocus(e);
        }
    }

    internal sealed class ToggleSwitch : Control
    {
        private bool _checked;

        public event EventHandler CheckedChanged;

        public ToggleSwitch()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.Selectable,
                true);
            Size = new Size(50, 28);
            Cursor = Cursors.Hand;
            TabStop = true;
            BackColor = Palette.Background;
        }

        public bool Checked
        {
            get { return _checked; }
            set
            {
                if (_checked != value)
                {
                    _checked = value;
                    Invalidate();
                }
            }
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;

            Color track;
            if (!Enabled)
            {
                track = Color.FromArgb(30, 41, 59);
            }
            else if (_checked)
            {
                track = Palette.Accent;
            }
            else
            {
                track = Palette.CardHover;
            }

            RectangleF trackRect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
            using (GraphicsPath path = UiDrawing.RoundedRect(trackRect, Height / 2f))
            using (SolidBrush brush = new SolidBrush(track))
            {
                e.Graphics.FillPath(brush, path);
            }

            float diameter = Height - 8f;
            float x = _checked ? Width - 4f - diameter : 4f;
            RectangleF knob = new RectangleF(x, 4f, diameter, diameter);
            Color knobColor = Enabled ? Color.FromArgb(248, 250, 252) : Color.FromArgb(100, 116, 139);
            using (SolidBrush knobBrush = new SolidBrush(knobColor))
            {
                e.Graphics.FillEllipse(knobBrush, knob);
            }

            if (Focused)
            {
                using (Pen focusPen = new Pen(Palette.TextSoft, 1f))
                {
                    focusPen.DashStyle = DashStyle.Dot;
                    e.Graphics.DrawPath(focusPen, UiDrawing.RoundedRect(new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f), Height / 2f));
                }
            }
        }

        protected override void OnClick(EventArgs e)
        {
            if (Enabled)
            {
                _checked = !_checked;
                Invalidate();
                EventHandler handler = CheckedChanged;
                if (handler != null)
                {
                    handler(this, EventArgs.Empty);
                }
            }
            base.OnClick(e);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter)
            {
                if (Enabled)
                {
                    _checked = !_checked;
                    Invalidate();
                    EventHandler handler = CheckedChanged;
                    if (handler != null)
                    {
                        handler(this, EventArgs.Empty);
                    }
                }
                e.Handled = true;
            }
            base.OnKeyDown(e);
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            Cursor = Enabled ? Cursors.Hand : Cursors.Default;
            Invalidate();
            base.OnEnabledChanged(e);
        }
    }

    internal sealed class LogView : Control
    {
        private string[] _lines = new string[0];
        private readonly Font _font;

        public LogView()
        {
            SetStyle(
                ControlStyles.UserPaint |
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw,
                true);
            BackColor = Palette.LogBackground;
            _font = new Font("Segoe UI", 9.25f, FontStyle.Regular, GraphicsUnit.Point);
        }

        public void SetLines(string[] lines)
        {
            _lines = lines ?? new string[0];
            Invalidate();
        }

        protected override void OnPaintBackground(PaintEventArgs pevent)
        {
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(BackColor);
            int padding = 14;
            int lineHeight = _font.Height + 7;
            int maxLines = Math.Max(1, (Height - padding * 2) / lineHeight);

            if (_lines.Length == 0)
            {
                TextRenderer.DrawText(
                    e.Graphics,
                    "Событий пока нет.",
                    _font,
                    new Rectangle(padding, padding, Width - padding * 2, lineHeight),
                    Palette.Dim,
                    TextFormatFlags.Left | TextFormatFlags.Top | TextFormatFlags.NoPrefix);
                return;
            }

            int start = Math.Max(0, _lines.Length - maxLines);
            int y = padding;
            for (int i = start; i < _lines.Length; i++)
            {
                string line = _lines[i] ?? string.Empty;
                if(line.Length>22 && line[0]=='[' && line[20]==']') line=line.Substring(12,8)+"     "+line.Substring(22);
                Color color = Palette.TextSoft;
                if (line.IndexOf("Ошибка", StringComparison.OrdinalIgnoreCase) >= 0 ||
                    line.IndexOf("Не удалось", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    color = Palette.Red;
                }
                else if (line.IndexOf("запущена", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         line.IndexOf("VPN отключён", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    color = Palette.Green;
                }
                else if (line.IndexOf("остановлена", StringComparison.OrdinalIgnoreCase) >= 0 ||
                         line.IndexOf("VPN подключён", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    color = Palette.Blue;
                }

                Rectangle rect = new Rectangle(padding, y, Width - padding * 2, lineHeight);
                TextRenderer.DrawText(
                    e.Graphics,
                    line,
                    _font,
                    rect,
                    color,
                    TextFormatFlags.Left |
                    TextFormatFlags.VerticalCenter |
                    TextFormatFlags.SingleLine |
                    TextFormatFlags.EndEllipsis |
                    TextFormatFlags.NoPrefix |
                    TextFormatFlags.NoPadding);
                y += lineHeight;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _font.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class DarkMenuColorTable : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground { get { return Palette.Card; } }
        public override Color MenuBorder { get { return Palette.Border; } }
        public override Color MenuItemBorder { get { return Palette.Accent; } }
        public override Color MenuItemSelected { get { return Palette.CardHover; } }
        public override Color MenuItemSelectedGradientBegin { get { return Palette.CardHover; } }
        public override Color MenuItemSelectedGradientEnd { get { return Palette.CardHover; } }
        public override Color MenuItemPressedGradientBegin { get { return Palette.Border; } }
        public override Color MenuItemPressedGradientEnd { get { return Palette.Border; } }
        public override Color ImageMarginGradientBegin { get { return Palette.Card; } }
        public override Color ImageMarginGradientMiddle { get { return Palette.Card; } }
        public override Color ImageMarginGradientEnd { get { return Palette.Card; } }
        public override Color CheckBackground { get { return Palette.Card; } }
        public override Color CheckPressedBackground { get { return Palette.CardHover; } }
        public override Color CheckSelectedBackground { get { return Palette.CardHover; } }
        public override Color SeparatorDark { get { return Palette.Border; } }
        public override Color SeparatorLight { get { return Palette.Card; } }
        public override Color ToolStripBorder { get { return Palette.Border; } }
    }

    internal sealed class DarkMenuRenderer : ToolStripProfessionalRenderer
    {
        public DarkMenuRenderer() : base(new DarkMenuColorTable())
        {
            RoundedEdges = false;
        }

        protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
        {
            if (!e.Item.Enabled)
            {
                e.TextColor = Palette.Dim;
            }
            else
            {
                e.TextColor = Palette.Text;
            }
            base.OnRenderItemText(e);
        }

        protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
        {
            Rectangle rect = e.ImageRectangle;
            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return;
            }
            GraphicsState state = e.Graphics.Save();
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen pen = new Pen(Palette.Accent, 2f))
            {
                PointF[] points = new PointF[]
                {
                    new PointF(rect.Left + 2f, rect.Top + rect.Height / 2f),
                    new PointF(rect.Left + rect.Width / 2f - 1f, rect.Bottom - 3f),
                    new PointF(rect.Right - 2f, rect.Top + 3f)
                };
                e.Graphics.DrawLines(pen, points);
            }
            e.Graphics.Restore(state);
        }

        protected override void OnRenderSeparator(ToolStripSeparatorRenderEventArgs e)
        {
            int y = e.Item.Height / 2;
            using (Pen pen = new Pen(Palette.Border, 1f))
            {
                e.Graphics.DrawLine(pen, 8, y, e.Item.Width - 8, y);
            }
        }

        protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e)
        {
            using (Pen pen = new Pen(Palette.Border, 1f))
            {
                e.Graphics.DrawRectangle(pen, 0, 0, e.AffectedBounds.Width - 1, e.AffectedBounds.Height - 1);
            }
        }
    }

    internal static class IconFactory
    {
        public static Icon CreateTrayIcon(Color dotColor)
        {
            using (Bitmap bitmap = new Bitmap(32, 32))
            {
                using (Graphics graphics = Graphics.FromImage(bitmap))
                {
                    graphics.Clear(Color.Transparent);
                    graphics.SmoothingMode = SmoothingMode.AntiAlias;
                    graphics.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;

                    RectangleF background = new RectangleF(1.5f, 1.5f, 29f, 29f);
                    using (GraphicsPath path = UiDrawing.RoundedRect(background, 8f))
                    {
                        using (SolidBrush fill = new SolidBrush(Color.FromArgb(15, 23, 42)))
                        {
                            graphics.FillPath(fill, path);
                        }
                        using (Pen border = new Pen(Palette.CardHover, 2f))
                        {
                            graphics.DrawPath(border, path);
                        }
                    }

                    using (Font font = new Font("Segoe UI", 15f, FontStyle.Bold, GraphicsUnit.Pixel))
                    using (SolidBrush letterBrush = new SolidBrush(Palette.Accent))
                    using (StringFormat format = new StringFormat())
                    {
                        format.Alignment = StringAlignment.Center;
                        format.LineAlignment = StringAlignment.Center;
                        graphics.DrawString("Z", font, letterBrush, new RectangleF(0f, -1f, 25f, 30f), format);
                    }

                    using (SolidBrush dotBrush = new SolidBrush(dotColor))
                    {
                        graphics.FillEllipse(dotBrush, 18.5f, 18.5f, 11f, 11f);
                    }
                    using (Pen dotBorder = new Pen(Color.FromArgb(15, 23, 42), 2f))
                    {
                        graphics.DrawEllipse(dotBorder, 18.5f, 18.5f, 11f, 11f);
                    }
                }

                IntPtr hIcon = bitmap.GetHicon();
                try
                {
                    using (Icon temporary = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temporary.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }
}
