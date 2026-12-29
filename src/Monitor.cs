// Finds the connected monitors and gives each one an id that survives a reboot.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;

namespace LiquidScreen
{
    class Mon
    {
        public Rectangle Bounds, Work;
        public string Id;
        public IntPtr Handle;

        public static List<Mon> All()
        {
            List<Mon> list = new List<Mon>();
            Native.MonitorEnumProc cb = delegate(IntPtr h, IntPtr dc, IntPtr rc, IntPtr data)
            {
                Mon m = FromHandle(h);
                if (m != null) list.Add(m);
                return true;
            };
            Native.EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, cb, IntPtr.Zero);
            GC.KeepAlive(cb);
            return list;
        }

        static Mon FromHandle(IntPtr h)
        {
            Native.MONITORINFOEX mi = new Native.MONITORINFOEX();
            mi.cbSize = Marshal.SizeOf(typeof(Native.MONITORINFOEX));
            if (!Native.GetMonitorInfo(h, ref mi)) return null;
            Mon m = new Mon();
            m.Handle = h; m.Bounds = mi.rcMonitor.Rect; m.Work = mi.rcWork.Rect; m.Id = mi.szDevice;
            // Prefer the hardware path: \\.\DISPLAY2 style names can swap after a reboot.
            Native.DISPLAY_DEVICE dd = new Native.DISPLAY_DEVICE();
            dd.cb = Marshal.SizeOf(typeof(Native.DISPLAY_DEVICE));
            if (Native.EnumDisplayDevices(mi.szDevice, 0, ref dd, 1) && !string.IsNullOrEmpty(dd.DeviceID)) m.Id = dd.DeviceID;
            return m;
        }
    }
}
