// Makes the mouse jump over the dead area, as if the good area were right next to the other monitor.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

namespace LiquidScreen
{
    // Where the mouse should go. No Windows calls in here, so it can be tested anywhere.
    class MouseMap
    {
        readonly Rectangle broken, good;
        readonly Rectangle[] screens;

        public MouseMap(Rectangle broken, Rectangle good, Rectangle[] screens)
        {
            this.broken = broken; this.good = good; this.screens = screens;
        }

        // from: where the mouse is now. to: where it is about to go.
        // Returns true when it should go to "target" instead.
        public bool Route(Point from, Point to, out Point target)
        {
            target = to;
            // A fast move can aim past the edge of every screen. Windows would stop it at the edge, so do the same first.
            if (ScreenAt(to) < 0)
            {
                int i = ScreenAt(from);
                if (i < 0) return false;
                to = Clamp(to, screens[i]);
            }
            if (!broken.Contains(to) || good.Contains(to)) return false;

            target = Clamp(to, good);
            // Leaving the good area: cross to the screen on the far side of the dead strip, if there is one.
            if (good.Contains(from))
            {
                int dx = to.X < good.Left ? to.X - good.Left : to.X >= good.Right ? to.X - good.Right + 1 : 0;
                int dy = to.Y < good.Top ? to.Y - good.Top : to.Y >= good.Bottom ? to.Y - good.Bottom + 1 : 0;
                Point sideways = new Point(dx < 0 ? broken.Left - 1 : broken.Right, to.Y);
                Point upDown = new Point(to.X, dy < 0 ? broken.Top - 1 : broken.Bottom);
                bool canSideways = dx != 0 && ScreenAt(sideways) >= 0, canUpDown = dy != 0 && ScreenAt(upDown) >= 0;
                if (canSideways && (!canUpDown || Math.Abs(dx) >= Math.Abs(dy))) target = sideways;
                else if (canUpDown) target = upDown;
            }
            return true;
        }

        int ScreenAt(Point p)
        {
            for (int i = 0; i < screens.Length; i++) if (screens[i].Contains(p)) return i;
            return -1;
        }
        static Point Clamp(Point p, Rectangle r)
        {
            return new Point(Math.Max(r.Left, Math.Min(p.X, r.Right - 1)), Math.Max(r.Top, Math.Min(p.Y, r.Bottom - 1)));
        }
    }

    // Watches the mouse on a thread of its own, so a busy moment elsewhere in the app can't make the mouse stutter.
    class MouseSkip
    {
        readonly MouseMap map;
        readonly Native.MouseHookProc proc;
        readonly ManualResetEvent ready = new ManualResetEvent(false);
        readonly Thread thread;
        uint threadId; IntPtr hook;

        public MouseSkip(MouseMap map)
        {
            this.map = map;
            proc = OnMouse;
            thread = new Thread(Run);
            thread.IsBackground = true; thread.Priority = ThreadPriority.Highest; thread.Name = "Mouse";
            thread.Start();
            ready.WaitOne();
        }
        void Run()
        {
            threadId = Native.GetCurrentThreadId();
            hook = Native.SetWindowsHookEx(14, proc, Native.GetModuleHandle(null), 0);   // low-level mouse hook
            Application.DoEvents();   // creates the message queue, so Stop can always reach this thread
            ready.Set();
            if (hook == IntPtr.Zero) return;
            Application.Run();
            Native.UnhookWindowsHookEx(hook);
        }
        public bool Working { get { return hook != IntPtr.Zero; } }
        public void Stop()
        {
            if (hook != IntPtr.Zero) Native.PostThreadMessage(threadId, 0x0012, IntPtr.Zero, IntPtr.Zero);   // quit
            thread.Join(1000);
        }
        IntPtr OnMouse(int code, IntPtr msg, ref Native.MOUSEHOOK m)
        {
            Native.POINT now; Point target;
            if (code == 0 && msg.ToInt64() == 0x0200 && Native.GetCursorPos(out now)
                && map.Route(new Point(now.X, now.Y), new Point(m.X, m.Y), out target))
            {
                Native.SetCursorPos(target.X, target.Y);
                // Between screens with different scaling, Windows can land the first jump in the wrong place.
                if (Native.GetCursorPos(out now) && (now.X != target.X || now.Y != target.Y)) Native.SetCursorPos(target.X, target.Y);
                return new IntPtr(1);   // handled: skip the original move
            }
            return Native.CallNextHookEx(IntPtr.Zero, code, msg, ref m);
        }
    }
}
