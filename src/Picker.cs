// The setup screen where you drag a box over the part that still works.

using System;
using System.Drawing;
using System.Windows.Forms;

namespace LiquidScreen
{
    // Setup: one of these covers every monitor. Drag a box over the good part of the broken one.
    class Picker : Form
    {
        public readonly Mon Mon;
        public Rectangle Box = Rectangle.Empty;
        public Action<Picker> Started, Accepted; public Action Cancelled;
        Point start; int grab; const int Near = 14;   // grab bits: 1 left, 2 top, 4 right, 8 bottom, 16 new box

        public Picker(Mon m, Rectangle existing)
        {
            Mon = m; Box = existing;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; TopMost = true; DoubleBuffered = true; KeyPreview = true;
            BackColor = Color.FromArgb(24, 26, 32); Bounds = m.Bounds; Cursor = Cursors.Cross; Text = "Liquid Screen setup";
        }
        protected override void OnShown(EventArgs e)
        {
            base.OnShown(e);
            Native.SetWindowPos(Handle, new IntPtr(-1), Mon.Bounds.X, Mon.Bounds.Y, Mon.Bounds.Width, Mon.Bounds.Height, 0);
        }
        public void ClearBox() { Box = Rectangle.Empty; Invalidate(); }
        int Hit(Point p)
        {
            if (Box.IsEmpty || !Rectangle.Inflate(Box, Near, Near).Contains(p)) return 16;
            int g = 0;
            if (Math.Abs(p.X - Box.Left) <= Near) g |= 1; else if (Math.Abs(p.X - Box.Right) <= Near) g |= 4;
            if (Math.Abs(p.Y - Box.Top) <= Near) g |= 2; else if (Math.Abs(p.Y - Box.Bottom) <= Near) g |= 8;
            return g == 0 ? 16 : g;
        }
        protected override void OnMouseDown(MouseEventArgs e)
        {
            Activate();
            if (e.Button != MouseButtons.Left) return;
            if (Started != null) Started(this);
            start = e.Location; grab = Hit(e.Location);
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (grab == 0)
            {
                int h = Hit(e.Location);
                Cursor = h == 16 ? Cursors.Cross : (h == 1 || h == 4) ? Cursors.SizeWE : (h == 2 || h == 8) ? Cursors.SizeNS
                       : (h == 3 || h == 12) ? Cursors.SizeNWSE : Cursors.SizeNESW;
                return;
            }
            int l = Box.Left, t = Box.Top, r = Box.Right, b = Box.Bottom;
            if (grab == 16)
            {
                if (Math.Abs(e.X - start.X) + Math.Abs(e.Y - start.Y) < 12) return;
                l = Math.Min(start.X, e.X); r = Math.Max(start.X, e.X); t = Math.Min(start.Y, e.Y); b = Math.Max(start.Y, e.Y);
            }
            else
            {
                if ((grab & 1) != 0) l = Math.Min(e.X, r - 50);
                if ((grab & 4) != 0) r = Math.Max(e.X, l + 50);
                if ((grab & 2) != 0) t = Math.Min(e.Y, b - 50);
                if ((grab & 8) != 0) b = Math.Max(e.Y, t + 50);
            }
            // Snap to the real screen edges so there is no useless sliver.
            int w = ClientSize.Width, hh = ClientSize.Height, s = 25;
            if (l < s) l = 0; if (t < s) t = 0; if (r > w - s) r = w; if (b > hh - s) b = hh;
            Box = Rectangle.FromLTRB(l, t, r, b);
            Invalidate();
        }
        protected override void OnMouseUp(MouseEventArgs e) { grab = 0; }
        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Escape) { if (Cancelled != null) Cancelled(); }
            else if (e.KeyCode == Keys.Enter) { if (Accepted != null) Accepted(this); }
        }
        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias;
            using (StringFormat f = new StringFormat())
            using (Font big = new Font("Segoe UI", Math.Max(16, ClientSize.Height / 42), FontStyle.Regular, GraphicsUnit.Pixel))
            {
                f.Alignment = StringAlignment.Center; f.LineAlignment = StringAlignment.Center;
                if (Box.IsEmpty)
                {
                    // Repeated across the screen so at least one copy is readable whatever is broken.
                    string s = "Is this the broken screen?\n\nDrag a box over the part\nthat still works.\n\nEsc = cancel";
                    for (int i = 0; i < 3; i++) for (int j = 0; j < 2; j++)
                        g.DrawString(s, big, Brushes.White, new RectangleF(i * ClientSize.Width / 3f, j * ClientSize.Height / 2f, ClientSize.Width / 3f, ClientSize.Height / 2f), f);
                }
                else
                {
                    using (Brush b = new SolidBrush(Color.FromArgb(28, 92, 62))) g.FillRectangle(b, Box);
                    using (Pen p = new Pen(Color.FromArgb(110, 230, 160), 4)) { p.Alignment = System.Drawing.Drawing2D.PenAlignment.Inset; g.DrawRectangle(p, Box); }
                    g.DrawString("Good area: " + Box.Width + " x " + Box.Height + "\n\nEnter = save     Esc = cancel\n\nDrag an edge to adjust it,\nor drag anywhere else to start over.", big, Brushes.White, Box, f);
                }
            }
        }
    }
}
