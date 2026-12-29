// The tray icon, and the code that keeps windows inside the good area.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LiquidScreen
{
    class App : Form
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        static readonly string[] SkipClasses = { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd", "Windows.UI.Core.CoreWindow", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame", "ForegroundStaging" };
        static readonly string[] SkipProcs = { "screenclippinghost", "snippingtool", "sharex", "lockapp", "searchhost", "searchapp", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "wallpaper32", "wallpaper64", "nvidia overlay", "nvidia share", "logonui" };

        static readonly string[] Browsers = { "opera", "opera_gx", "chrome", "msedge", "firefox", "brave", "vivaldi" };

        Config cfg = Config.Load();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly List<Bar> bars = new List<Bar>();
        readonly List<Picker> pickers = new List<Picker>();
        readonly List<IntPtr> hooks = new List<IntPtr>();
        readonly Native.WinEventProc hookProc;
        readonly System.Windows.Forms.Timer check = new System.Windows.Forms.Timer(), poll = new System.Windows.Forms.Timer(), rebuild = new System.Windows.Forms.Timer();
        readonly Dictionary<IntPtr, bool> pending = new Dictionary<IntPtr, bool>();   // value: window was just shown
        readonly Dictionary<IntPtr, List<DateTime>> tries = new Dictionary<IntPtr, List<DateTime>>();
        readonly uint taskbarCreated = Native.RegisterWindowMessage("TaskbarCreated");
        readonly uint myPid = (uint)Process.GetCurrentProcess().Id;
        ToolStripMenuItem onItem, fsItem, mouseItem, startItem;
        IntPtr monHandle; Rectangle monBounds; bool active; MouseSkip mouse;

        public App()
        {
            Text = "Liquid Screen controller"; ShowInTaskbar = false;
            IntPtr force = Handle;
            Native.RegisterHotKey(force, 1, 0x4003, (uint)Keys.B);   // Ctrl+Alt+B

            ContextMenuStrip menu = new ContextMenuStrip();
            menu.Items.Add("Redraw the good area...", null, delegate { Setup(); });
            menu.Items.Add("Pull windows out of the dead area", null, delegate { Rescue(); });
            menu.Items.Add(new ToolStripSeparator());
            onItem = new ToolStripMenuItem("On  (Ctrl+Alt+B)", null, delegate { Toggle(); });
            fsItem = new ToolStripMenuItem("Also shrink true fullscreen (F11, video, borderless games)", null, delegate { cfg.Fullscreen = !cfg.Fullscreen; cfg.Save(); });
            mouseItem = new ToolStripMenuItem("Mouse skips the dead area", null, delegate { cfg.Mouse = !cfg.Mouse; cfg.Save(); UpdateMouse(); });
            startItem = new ToolStripMenuItem("Start with Windows", null, delegate { SetStartup(!GetStartup()); });
            menu.Items.Add(onItem); menu.Items.Add(fsItem); menu.Items.Add(mouseItem); menu.Items.Add(startItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Copy log for troubleshooting", null, delegate { CopyLog(); });
            menu.Items.Add("Quit", null, delegate { Quit(); });
            menu.Opening += delegate { onItem.Checked = cfg.On; fsItem.Checked = cfg.Fullscreen; mouseItem.Checked = cfg.Mouse; startItem.Checked = GetStartup(); };
            tray.ContextMenuStrip = menu; tray.Icon = MakeIcon(); tray.Text = "Liquid Screen"; tray.Visible = true;
            tray.DoubleClick += delegate { Setup(); };

            check.Interval = 80; check.Tick += delegate { check.Stop(); Drain(); };
            // Backstop in case a program goes fullscreen without Windows announcing the change.
            poll.Interval = 500; poll.Tick += delegate { Poll(); };
            poll.Start();
            rebuild.Interval = 1500; rebuild.Tick += delegate { rebuild.Stop(); if (pickers.Count == 0) Apply(); };
            SystemEvents.DisplaySettingsChanged += DisplayChanged;

            hookProc = OnWinEvent;
            foreach (uint ev in new uint[] { 0x0003, 0x8002, 0x800B })   // foreground, show, move/resize
                hooks.Add(Native.SetWinEventHook(ev, ev, IntPtr.Zero, hookProc, 0, 0, 0));

            if (cfg.Monitor == "") { SetStartup(true); Setup(); } else Apply();
        }
        protected override void SetVisibleCore(bool value) { base.SetVisibleCore(false); }

        void DisplayChanged(object s, EventArgs e)
        {
            if (InvokeRequired) { BeginInvoke(new EventHandler(DisplayChanged), s, e); return; }
            rebuild.Stop(); rebuild.Start();
        }
        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0312) { Toggle(); return; }
            if (taskbarCreated != 0 && m.Msg == (int)taskbarCreated) { rebuild.Stop(); rebuild.Start(); }
            base.WndProc(ref m);
        }

        void Clear()
        {
            active = false;
            foreach (Bar b in bars) b.Undock();
            bars.Clear();
            UpdateMouse();
        }
        void UpdateMouse()
        {
            if (mouse != null) { mouse.Stop(); mouse = null; }
            if (!active || !cfg.Mouse) return;
            List<Rectangle> screens = new List<Rectangle>();
            foreach (Mon m in Mon.All()) screens.Add(m.Bounds);
            mouse = new MouseSkip(new MouseMap(monBounds, cfg.Good(monBounds), screens.ToArray()));
            if (!mouse.Working) Log("mouse hook FAILED");
        }
        void Apply()
        {
            Clear();
            if (!cfg.On || cfg.Monitor == "") return;
            Mon m = null;
            foreach (Mon x in Mon.All()) if (x.Id == cfg.Monitor) m = x;
            if (m == null) { tray.ShowBalloonTip(5000, "Liquid Screen", "The broken monitor isn't connected, or moved to another port. Double-click the tray icon to set it up again.", ToolTipIcon.Info); return; }
            Rectangle b = m.Bounds, g = cfg.Good(b);
            monHandle = m.Handle; monBounds = b;
            if (g.Top > b.Top) bars.Add(new Bar(1, Rectangle.FromLTRB(b.Left, b.Top, b.Right, g.Top)));
            if (g.Bottom < b.Bottom) bars.Add(new Bar(3, Rectangle.FromLTRB(b.Left, g.Bottom, b.Right, b.Bottom)));
            if (g.Left > b.Left) bars.Add(new Bar(0, Rectangle.FromLTRB(b.Left, g.Top, g.Left, g.Bottom)));
            if (g.Right < b.Right) bars.Add(new Bar(2, Rectangle.FromLTRB(g.Right, g.Top, b.Right, g.Bottom)));
            foreach (Bar x in bars) x.Dock_();
            active = bars.Count > 0;
            UpdateMouse();
        }
        void Toggle() { if (pickers.Count > 0) return; cfg.On = !cfg.On; cfg.Save(); Apply(); }

        void Setup()
        {
            if (pickers.Count > 0) return;
            Clear();
            foreach (Mon m in Mon.All())
            {
                Rectangle old = Rectangle.Empty;
                if (m.Id == cfg.Monitor) { old = cfg.Good(m.Bounds); old.Offset(-m.Bounds.X, -m.Bounds.Y); }
                Picker p = new Picker(m, old);
                p.Started = delegate(Picker me) { foreach (Picker q in pickers) if (q != me) q.ClearBox(); };
                p.Cancelled = delegate { EndSetup(); Apply(); };
                p.Accepted = delegate
                {
                    Picker hit = null;
                    foreach (Picker q in pickers) { Rectangle qb = q.Box; if (!qb.IsEmpty) hit = q; }
                    Rectangle bx = hit == null ? Rectangle.Empty : hit.Box;
                    if (bx.Width < 200 || bx.Height < 200) { System.Media.SystemSounds.Beep.Play(); return; }
                    double w = hit.Mon.Bounds.Width, h = hit.Mon.Bounds.Height;
                    cfg.Monitor = hit.Mon.Id; cfg.On = true;
                    cfg.L = bx.Left / w; cfg.R = bx.Right / w; cfg.T = bx.Top / h; cfg.B = bx.Bottom / h;
                    cfg.Save(); EndSetup(); Apply(); Rescue();
                    tray.ShowBalloonTip(6000, "Liquid Screen is on", "Right-click the tray icon to change it. Ctrl+Alt+B turns it off and on.", ToolTipIcon.Info);
                };
                pickers.Add(p);
            }
            foreach (Picker p in pickers) p.Show();
            if (pickers.Count > 0) pickers[0].Activate();
        }
        void EndSetup()
        {
            List<Picker> old = new List<Picker>(pickers);
            pickers.Clear();
            foreach (Picker p in old) p.Close();
        }

        // Usable area right now: the good box minus any taskbar.
        Rectangle Area()
        {
            Rectangle g = cfg.Good(monBounds);
            foreach (Mon m in Mon.All()) if (m.Id == cfg.Monitor) { Rectangle r = Rectangle.Intersect(g, m.Work); if (r.Width > 100 && r.Height > 100) return r; }
            return g;
        }

        void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (!active || idObject != 0 || idChild != 0 || hwnd == IntPtr.Zero) return;
            if (Native.GetAncestor(hwnd, 2) != hwnd) return;
            bool shown; pending.TryGetValue(hwnd, out shown);
            pending[hwnd] = shown || ev == 0x8002;
            if (!check.Enabled) check.Start();
        }
        void Poll()
        {
            if (!active) return;
            Native.EnumWindowsProc cb = delegate(IntPtr h, IntPtr l)
            {
                RECT r;
                if (Native.IsWindowVisible(h) && Native.GetWindowRect(h, out r) && Covers(r.Rect) && !pending.ContainsKey(h)) pending[h] = false;
                return true;
            };
            Native.EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
            if (pending.Count > 0 && !check.Enabled) check.Start();
        }
        void Drain()
        {
            List<KeyValuePair<IntPtr, bool>> todo = new List<KeyValuePair<IntPtr, bool>>(pending);
            pending.Clear();
            if (!active) return;
            foreach (KeyValuePair<IntPtr, bool> k in todo)
            {
                RECT r;
                if (!Eligible(k.Key) || !Native.GetWindowRect(k.Key, out r)) continue;
                Rectangle w = r.Rect;
                if (Covers(w))
                {
                    if (!cfg.Fullscreen) continue;
                    if (Skipped(k.Key)) Log("skip (program list) " + WinName(k.Key));
                    else if (ExclusiveGame(k.Key)) Log("skip (exclusive fullscreen) " + WinName(k.Key));
                    else if (!MayTry(k.Key)) Log("gave up for now " + WinName(k.Key) + " " + w);
                    else MoveTo(k.Key, Area());
                }
                else if (k.Value) Nudge(k.Key, w);
            }
        }
        // Browsers leave a background fullscreen window 1 pixel short, so allow a little slack.
        // Bigger than one monitor means a screenshot or capture overlay: leave it.
        bool Covers(Rectangle w)
        {
            return w.Contains(Rectangle.Inflate(monBounds, -8, -8)) && w.Width <= monBounds.Width + 40 && w.Height <= monBounds.Height + 40;
        }
        static readonly List<string> log = new List<string>();
        static string lastLog = "";
        static void Log(string s)
        {
            if (s == lastLog) return;
            lastLog = s;
            if (log.Count > 200) log.RemoveAt(0);
            log.Add(DateTime.Now.ToString("HH:mm:ss.fff ") + s);
        }
        // Program and window class only; never window titles.
        static string WinName(IntPtr h)
        {
            StringBuilder sb = new StringBuilder(256); Native.GetClassName(h, sb, 256);
            return ProcName(h) + "/" + sb;
        }
        static string ProcName(IntPtr h)
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            try { using (Process p = Process.GetProcessById((int)pid)) return p.ProcessName.ToLowerInvariant(); } catch { return "?"; }
        }
        void CopyLog()
        {
            StringBuilder sb = new StringBuilder("Liquid Screen v2 log\r\n");
            sb.AppendLine("Windows " + Environment.OSVersion.Version + "  on=" + cfg.On + " active=" + active + " fullscreen=" + cfg.Fullscreen + " mouse=" + (mouse != null && mouse.Working) + " bars=" + bars.Count);
            foreach (Mon m in Mon.All()) sb.AppendLine((m.Id == cfg.Monitor ? "* " : "  ") + "screen " + m.Bounds + " usable " + m.Work + (m.Id == cfg.Monitor ? " good " + cfg.Good(m.Bounds) : ""));
            Native.EnumWindowsProc cb = delegate(IntPtr h, IntPtr l)
            {
                RECT r;
                if (Native.IsWindowVisible(h) && !Native.IsIconic(h) && Native.MonitorFromWindow(h, 2) == monHandle && Native.GetWindowRect(h, out r) && r.Rect.Width > 300 && r.Rect.Height > 200)
                    sb.AppendLine("window " + WinName(h) + " " + r.Rect + " ok=" + Eligible(h) + " max=" + Native.IsZoomed(h) + " style=" + Native.GetWindowLong(h, GWL_STYLE).ToString("X") + " ex=" + Native.GetWindowLong(h, GWL_EXSTYLE).ToString("X"));
                return true;
            };
            Native.EnumWindows(cb, IntPtr.Zero); GC.KeepAlive(cb);
            foreach (string s in log) sb.AppendLine(s);
            try { Clipboard.SetText(sb.ToString()); tray.ShowBalloonTip(3000, "Liquid Screen", "Log copied. Paste it to Claude.", ToolTipIcon.Info); } catch { }
        }
        bool Eligible(IntPtr h)
        {
            if (!Native.IsWindowVisible(h) || Native.IsIconic(h)) return false;
            if (Native.MonitorFromWindow(h, 2) != monHandle) return false;
            int ex = Native.GetWindowLong(h, GWL_EXSTYLE);
            if ((ex & (0x80 | 0x08000000 | 0x20)) != 0) return false;   // tool, no-activate, click-through
            int cloaked;
            try { if (Native.DwmGetWindowAttribute(h, 14, out cloaked, 4) == 0 && cloaked != 0) return false; } catch { }
            StringBuilder sb = new StringBuilder(256); Native.GetClassName(h, sb, 256);
            if (Array.IndexOf(SkipClasses, sb.ToString()) >= 0) return false;
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            if (pid == myPid) return false;
            return true;
        }
        // Looking up a process name is slow, so only do it for a window about to be moved.
        static bool Skipped(IntPtr h)
        {
            uint pid; Native.GetWindowThreadProcessId(h, out pid);
            try { using (Process p = Process.GetProcessById((int)pid)) if (Array.IndexOf(SkipProcs, p.ProcessName.ToLowerInvariant()) >= 0) return true; } catch { }
            return false;
        }
        static bool ExclusiveGame(IntPtr h)
        {
            int s;
            string n = ProcName(h);   // browsers are never exclusive, whatever Windows reports
            if (Array.IndexOf(Browsers, n) >= 0) return false;
            try { return h == Native.GetForegroundWindow() && Native.SHQueryUserNotificationState(out s) == 0 && s == 3; } catch { return false; }
        }
        // If a program keeps forcing itself back to full size, stop fighting it for a while.
        bool MayTry(IntPtr h)
        {
            List<DateTime> t;
            if (tries.Count > 200) tries.Clear();
            if (!tries.TryGetValue(h, out t)) tries[h] = t = new List<DateTime>();
            DateTime now = DateTime.UtcNow;
            t.RemoveAll(delegate(DateTime d) { return (now - d).TotalSeconds > 10; });
            if (t.Count >= 10) return false;
            t.Add(now);
            return true;
        }
        static void MoveTo(IntPtr h, Rectangle r)
        {
            // NOSENDCHANGING: browsers in fullscreen rewrite the size when asked first, so don't ask.
            bool ok = Native.SetWindowPos(h, IntPtr.Zero, r.X, r.Y, r.Width, r.Height, Native.NOZORDER | Native.NOACTIVATE | Native.ASYNC | Native.NOSENDCHANGING);
            Log("move " + WinName(h) + " to " + r + (ok ? " ok" : " FAILED error " + Marshal.GetLastWin32Error()));
        }
        void Nudge(IntPtr h, Rectangle w)
        {
            if (Native.IsZoomed(h) || (Native.GetWindowLong(h, GWL_STYLE) & 0x00C00000) != 0x00C00000) return;
            Rectangle a = Area(), slack = Rectangle.Inflate(a, 12, 12);
            // Only the part on this monitor matters; a window hanging onto the other screen is fine there.
            Rectangle on = Rectangle.Intersect(w, monBounds);
            if (on.IsEmpty || slack.Contains(on) || Skipped(h)) return;
            int nw = Math.Min(w.Width, a.Width), nh = Math.Min(w.Height, a.Height);
            MoveTo(h, new Rectangle(Math.Max(a.Left, Math.Min(w.X, a.Right - nw)), Math.Max(a.Top, Math.Min(w.Y, a.Bottom - nh)), nw, nh));
        }
        void Rescue()
        {
            if (!active) return;
            Native.EnumWindowsProc cb = delegate(IntPtr h, IntPtr l) { RECT r; if (Eligible(h) && Native.GetWindowRect(h, out r)) Nudge(h, r.Rect); return true; };
            Native.EnumWindows(cb, IntPtr.Zero);
            GC.KeepAlive(cb);
        }

        static bool GetStartup() { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("LiquidScreen") != null; }
        static void SetStartup(bool on)
        {
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (on) k.SetValue("LiquidScreen", "\"" + Application.ExecutablePath + "\""); else k.DeleteValue("LiquidScreen", false);
            }
        }
        static Icon MakeIcon()
        {
            Bitmap b = new Bitmap(32, 32);
            using (Graphics g = Graphics.FromImage(b))
            {
                g.FillRectangle(Brushes.Black, 1, 5, 30, 22); g.FillRectangle(Brushes.MediumSeaGreen, 3, 7, 17, 18);
                g.DrawRectangle(Pens.White, 1, 5, 29, 21);
            }
            return Icon.FromHandle(b.GetHicon());
        }
        void Quit()
        {
            Clear();
            foreach (IntPtr h in hooks) Native.UnhookWinEvent(h);
            SystemEvents.DisplaySettingsChanged -= DisplayChanged;
            tray.Visible = false; tray.Dispose();
            Application.Exit();
        }

        [STAThread]
        static void Main()
        {
            // Must come before any window exists, so coordinates are real pixels on every monitor.
            try { if (!Native.SetProcessDpiAwarenessContext(new IntPtr(-4))) Native.SetProcessDPIAware(); }
            catch { try { Native.SetProcessDPIAware(); } catch { } }
            bool first;
            using (Mutex mx = new Mutex(true, "LiquidScreen_single", out first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                App a = new App();
                Application.Run();
                GC.KeepAlive(a); GC.KeepAlive(mx);
            }
        }
    }
}
