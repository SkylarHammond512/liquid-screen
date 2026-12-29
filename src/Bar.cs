// The black strips that cover the dead part of the screen.

using System;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace LiquidScreen
{
    // A black strip docked to one edge, registered like a taskbar so Windows keeps maximized windows out of it.
    class Bar : Form
    {
        const uint ABM_NEW = 0, ABM_REMOVE = 1, ABM_QUERYPOS = 2, ABM_SETPOS = 3;
        static readonly uint Callback = Native.RegisterWindowMessage("LiquidScreenBar");
        readonly uint edge; readonly Rectangle strip;
        RECT last; bool placed, busy, registered;

        public Bar(uint edge, Rectangle strip)
        {
            this.edge = edge; this.strip = strip;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None; BackColor = Color.Black; Bounds = strip; Text = "Liquid Screen";
        }
        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000 | 0x8; return p; }
        }
        Native.APPBARDATA Data()
        {
            Native.APPBARDATA d = new Native.APPBARDATA();
            d.cbSize = Marshal.SizeOf(typeof(Native.APPBARDATA));
            d.hWnd = Handle; d.uCallbackMessage = Callback; d.uEdge = edge; d.rc = new RECT(strip);
            return d;
        }
        public void Dock_()
        {
            Show();
            Native.APPBARDATA d = Data();
            registered = Native.SHAppBarMessage(ABM_NEW, ref d) != IntPtr.Zero;
            Place();
        }
        // Windows may shove the outer edge past a taskbar; the edge next to the good area must not move.
        void KeepInner(ref RECT r)
        {
            if (edge == 0) r.R = strip.Right; else if (edge == 1) r.B = strip.Bottom;
            else if (edge == 2) r.L = strip.Left; else r.T = strip.Top;
        }
        void Place()
        {
            if (busy) return;
            busy = true;
            try
            {
                Native.APPBARDATA d = Data();
                if (registered) { Native.SHAppBarMessage(ABM_QUERYPOS, ref d); KeepInner(ref d.rc); }
                if (placed && d.rc.Rect == last.Rect) return;
                last = d.rc; placed = true;
                if (registered && d.rc.R > d.rc.L && d.rc.B > d.rc.T) Native.SHAppBarMessage(ABM_SETPOS, ref d);
                // The cover always paints the whole dead strip.
                Native.SetWindowPos(Handle, new IntPtr(-1), strip.X, strip.Y, strip.Width, strip.Height, Native.NOACTIVATE);
            }
            finally { busy = false; }
        }
        protected override void WndProc(ref Message m)
        {
            if (Callback != 0 && m.Msg == (int)Callback && m.WParam.ToInt64() == 1) { if (registered) Place(); return; }
            base.WndProc(ref m);
        }
        public void Undock()
        {
            if (registered) { Native.APPBARDATA d = Data(); Native.SHAppBarMessage(ABM_REMOVE, ref d); registered = false; }
            Close(); Dispose();
        }
    }
}
