using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Fuse;

internal static class Win
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect
    {
        public int L, T, R, B;
        public Rectangle Box => Rectangle.FromLTRB(L, T, R, B);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Limits { public Point Reserved, MaxSize, MaxPosition, MinTrack, MaxTrack; }

    public delegate void EventHandler(nint hook, uint ev, nint h, int obj, int child, uint thread, uint time);
    delegate bool EnumHandler(nint h, nint arg);
    [DllImport("user32")] public static extern nint SetWinEventHook(uint first, uint last, nint module, EventHandler callback, uint pid, uint tid, uint flags);
    [DllImport("user32")] public static extern bool UnhookWinEvent(nint hook);
    [DllImport("user32")] static extern bool EnumWindows(EnumHandler cb, nint arg);
    [DllImport("user32")] public static extern nint GetForegroundWindow();
    [DllImport("user32")] public static extern bool IsWindowVisible(nint h);
    [DllImport("user32")] public static extern bool IsWindow(nint h);
    [DllImport("user32")] public static extern bool IsHungAppWindow(nint h);
    [DllImport("user32")] public static extern bool IsZoomed(nint h);
    [DllImport("user32")] public static extern bool IsIconic(nint h);
    [DllImport("user32")] static extern int GetWindowLongW(nint h,int i);
    [DllImport("user32")] static extern bool GetWindowRect(nint h, out Rect r);
    [DllImport("user32")] static extern uint GetWindowThreadProcessId(nint h, out int pid);
    [DllImport("user32")] static extern uint GetDpiForWindow(nint h);
    [DllImport("user32")] static extern short GetAsyncKeyState(int vk);
    [DllImport("user32")] static extern bool SendMessageTimeoutW(nint h, uint msg, nint w, ref Limits limits, uint flags, uint timeout, out nint result);
    [DllImport("user32")] static extern int GetClassNameW(nint h, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder buf, int len);
    [DllImport("user32")] static extern nint BeginDeferWindowPos(int count);
    [DllImport("user32")] static extern nint DeferWindowPos(nint batch, nint h, nint after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32")] static extern bool EndDeferWindowPos(nint batch);
    [DllImport("user32")] public static extern bool SetWindowPos(nint h, nint after, int x, int y, int w, int ht, uint flags);
    [DllImport("user32")] public static extern bool ShowWindowAsync(nint h, int show);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint h, int a, out Rect value, int size);
    [DllImport("dwmapi")] static extern int DwmGetWindowAttribute(nint h, int a, out int value, int size);

    public static bool Down(int vk) => GetAsyncKeyState(vk) < 0;
    public static int Pid(nint h) { GetWindowThreadProcessId(h, out var p); return p; }
    public static int Px(nint h, int dips) => (int)Math.Round(Math.Max(96, GetDpiForWindow(h)) * dips / 96.0);
    public static bool Cloaked(nint h) => DwmGetWindowAttribute(h, 14, out int v, 4) == 0 && v != 0;
    public static Rectangle Bounds(nint h)
    {
        if (DwmGetWindowAttribute(h, 9, out Rect r, 16) != 0) GetWindowRect(h, out r);
        return r.Box;
    }
    public static string ProcessName(nint h)
    {
        try { using var p = Process.GetProcessById(Pid(h)); return p.ProcessName; }
        catch { return ""; }
    }
    [DllImport("user32")] static extern int GetWindowTextW(nint h, [MarshalAs(UnmanagedType.LPWStr)] StringBuilder buffer, int size);
    [DllImport("user32")] static extern bool EnumChildWindows(nint parent, EnumHandler cb, nint arg);
    [DllImport("user32")] static extern nint MonitorFromPoint(Point point, uint flags);
    [DllImport("shcore")] static extern int GetDpiForMonitor(nint monitor, int kind, out uint x, out uint y);

    public static int Dpi(Screen screen)
    {
        var bounds = screen.Bounds;
        var monitor = MonitorFromPoint(new Point(bounds.Left + bounds.Width/2, bounds.Top + bounds.Height/2), 2);
        return GetDpiForMonitor(monitor, 0, out uint dpi, out _) == 0 ? (int)dpi : 96;
    }

    public static LiveWindow Describe(nint h)
    {
        string app = ProcessName(h);
        int pid = Pid(h);
        if (app.Equals("ApplicationFrameHost", StringComparison.OrdinalIgnoreCase))
        {
            // Packaged Windows apps can share the same frame host.
            EnumChildWindows(h, (child, _) => {
                if (Pid(child) == pid) return true;
                string childName = ProcessName(child);
                if (childName.Length == 0) return true;
                app = childName;
                return false;
            }, 0);
        }
        var text = new StringBuilder(2048);
        GetWindowTextW(h, text, text.Capacity);
        string title = text.ToString();
        return new(h, WindowKey.Create(app, title), title, pid);
    }

    public static List<LiveWindow> Candidates(Settings prefs, HashSet<string> apps)
    {
        List<LiveWindow> result = [];
        EnumWindows((h, _) => {
            if (Eligible(h, prefs, true))
            {
                var w = Describe(h);
                if (apps.Contains(w.Key.App) && !prefs.Excluded.Contains(w.Key.App, StringComparer.OrdinalIgnoreCase))
                    result.Add(w);
            }
            return true;
        }, 0);
        return result;
    }

    public static bool Eligible(nint h, Settings prefs, bool includeRestorable = false)
    {
        if (!IsWindowVisible(h) || Cloaked(h)) return false;
        bool suspended = IsIconic(h) || IsZoomed(h);
        if (!includeRestorable && suspended) return false;
        int pid = Pid(h);
        if (pid == 0 || pid == Environment.ProcessId || (prefs.Only.Count > 0 && !prefs.Only.Contains(pid))) return false;
        if ((GetWindowLongW(h, -16) & 0x40040000) != 0x40000 || (GetWindowLongW(h, -20) & 0x08000088) != 0) return false;
        var name = new StringBuilder(256);
        GetClassNameW(h,name,name.Capacity);
        if (name.ToString() is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "#32770") return false;
        var b = Bounds(h);
        return (suspended || (b.Width >= 100 && b.Height >= 60 && b != Screen.FromHandle(h).Bounds)) &&
            (prefs.Excluded.Length == 0 || !prefs.Excluded.Contains(ProcessName(h),StringComparer.OrdinalIgnoreCase));
    }
    public static List<(nint H,Rectangle Box,bool Candidate)> Targets(nint dragging, Settings prefs)
    {
        var list = new List<(nint,Rectangle,bool)>();
        EnumWindows((h,_) => {
            if (h != dragging && IsWindowVisible(h) && !IsIconic(h) && !Cloaked(h) && Pid(h) != Environment.ProcessId &&
                (GetWindowLongW(h,-20) & 0x20) == 0)
            {
                var box = Bounds(h);
                if (box.Width > 0 && box.Height > 0) list.Add((h, box, Eligible(h,prefs)));
            }
            return true;
        },0);
        return list;
    }

    public static Leaf Measure(nint h)
    {
        GetWindowRect(h, out var raw);
        var b = Bounds(h);
        var limits = new Limits();
        SendMessageTimeoutW(h, 0x24, 0, ref limits, 2, 60, out _);
        int w = limits.MinTrack.X - raw.Box.Width + b.Width;
        int ht = limits.MinTrack.Y - raw.Box.Height + b.Height;
        return new(h,new Size(Math.Clamp(w,100,Math.Max(100,b.Width)), Math.Clamp(ht,60,Math.Max(60,b.Height))));
    }

    // DWM excludes invisible resize borders; SetWindowPos expects them included.
    public static bool Apply(Dictionary<nint,Rectangle> tiles, nint except = 0)
    {
        if (tiles.Keys.Any(IsHungAppWindow)) return false;
        var batch = BeginDeferWindowPos(tiles.Count);
        if (batch == 0) return false;
        foreach (var (h, b) in tiles)
        {
            if (h == except || !IsWindow(h) || IsIconic(h) || IsZoomed(h)) continue;
            var v = Bounds(h);
            if (v == b || !GetWindowRect(h, out var raw)) continue;
            batch = DeferWindowPos(batch,h,0,b.X + raw.L - v.Left,b.Y + raw.T - v.Top,
                b.Width + raw.Box.Width - v.Width,b.Height + raw.Box.Height - v.Height,
                0x0014 | 0x0200);
            if (batch == 0) return false;
        }
        return EndDeferWindowPos(batch);
    }
    public static void Raise(IEnumerable<nint> members, nint active)
    {
        foreach (var h in members)
            if (h != active && !IsIconic(h)) SetWindowPos(h,active,0,0,0,0,0x4213);
    }
}
