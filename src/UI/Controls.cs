using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace Pravka
{
    internal static class Theme
    {
        internal static readonly Color Ink = Color.FromArgb(26, 36, 61);
        internal static readonly Color Muted = Color.FromArgb(86, 101, 128);
        internal static readonly Color Blue = Color.FromArgb(49, 88, 218);
        internal static readonly Color Pale = Color.FromArgb(236, 241, 255);
        internal static readonly Color Paper = Color.FromArgb(244, 246, 251);
        internal static readonly Color Border = Color.FromArgb(219, 225, 238);

        internal static Font Font(float size, bool bold)
        {
            return new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size);
        }

        internal static Label Label(Control parent, string text, int x, int y, int width, int height,
            float size, Color color, bool bold = false)
        {
            var label = new Label { Text = text, AutoSize = false, BackColor = Color.Transparent,
                ForeColor = color, TextAlign = ContentAlignment.MiddleLeft, Font = Font(size, bold),
                Bounds = new Rectangle(x, y, width, height), UseMnemonic = false };
            parent.Controls.Add(label);
            return label;
        }

        internal static GraphicsPath Outline(int w, int h, int r)
        {
            int d = r * 2;
            var path = new GraphicsPath();
            path.AddArc(0, 0, d, d, 180, 90);
            path.AddArc(w - d - 1, 0, d, d, 270, 90);
            path.AddArc(w - d - 1, h - d - 1, d, d, 0, 90);
            path.AddArc(0, h - d - 1, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }
    }

    internal sealed class Card : Panel
    {
        public Color Stroke = Theme.Border;
        public Card(Control parent, int x, int y, int w, int h)
        {
            Bounds = new Rectangle(x, y, w, h);
            DoubleBuffered = true;
            BackColor = Color.White;
            parent.Controls.Add(this);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Parent.BackColor);
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var path = Theme.Outline(Width, Height, (int)(12 * e.Graphics.DpiX / 96)))
            using (var pen = new Pen(Stroke))
            {
                e.Graphics.FillPath(Brushes.White, path);
                e.Graphics.DrawPath(pen, path);
            }
        }
    }

    internal sealed class SoftButton : Button
    {
        private bool hover;
        public SoftButton(Control parent, string text, int x, int y, int w, int h, Color fill, Color ink)
        {
            Text = text;
            Bounds = new Rectangle(x, y, w, h);
            BackColor = fill;
            ForeColor = ink;
            Font = Theme.Font(10, true);
            Cursor = Cursors.Hand;
            FlatStyle = FlatStyle.Flat;
            FlatAppearance.BorderSize = 0;
            DoubleBuffered = true;
            parent.Controls.Add(this);
        }

        protected override void OnMouseEnter(EventArgs e) { base.OnMouseEnter(e); hover = true; Invalidate(); }
        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; Invalidate(); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Parent.BackColor);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var fill = !Enabled ? Theme.Paper : hover ? ControlPaint.Dark(BackColor, 0.045f) : BackColor;
            using (var path = Theme.Outline(Width, Height, Height / 4))
            using (var brush = new SolidBrush(fill))
                g.FillPath(brush, path);
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Enabled ? ForeColor : Theme.Muted,
                TextFormatFlags.VerticalCenter | TextFormatFlags.HorizontalCenter | TextFormatFlags.NoPrefix);
            if (Focused && ShowFocusCues)
                ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(ClientRectangle, -4, -4));
        }
    }

    internal sealed class Option : CheckBox
    {
        public Option(Control parent, string title, int y, bool value)
        {
            Bounds = new Rectangle(20, y, 412, 31);
            Checked = value;
            Text = title;
            Font = Theme.Font(10.5f, false);
            Cursor = Cursors.Hand;
            DoubleBuffered = true;
            parent.Controls.Add(this);
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.Clear(Color.White);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int radius = (int)Math.Round(10 * g.DpiX / 96), pad = Math.Max(2, radius / 4);
            int w = radius * 2, x = Width - radius * 4, y = (Height - w) / 2;
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, x - 5, Height), Enabled ? Theme.Ink : Theme.Muted,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPadding);
            using (var track = new SolidBrush(!Enabled ? Theme.Border : Checked ? Theme.Blue : Color.FromArgb(142, 154, 178)))
            {
                g.FillEllipse(track, x, y, w, w);
                g.FillEllipse(track, x + w - 2, y, w, w);
                g.FillRectangle(track, x + radius, y, w - 2, w);
                g.FillEllipse(Brushes.White, x + pad + (Checked ? w - 2 : 0), y + pad, w - 2 * pad, w - 2 * pad);
            }
            if (Focused && ShowFocusCues) ControlPaint.DrawFocusRectangle(g, ClientRectangle);
        }
    }
}
