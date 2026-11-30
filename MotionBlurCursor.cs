// MotionBlurCursor - system-wide version of the "mouse cursor motion blur" CodePen effect.
// A trail of semi-transparent dots (or copies of the current cursor) chases the pointer,
// each one starting a little later than the one before, so fast movement smears into a blur.
// Each dot is a tiny click-through layered window; only positions/alpha change per frame.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Forms;

static class N
{
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr h; public uint m; public IntPtr w, l; public uint t; public POINT p; }
    [StructLayout(LayoutKind.Sequential)] public struct CURSORINFO { public int cbSize; public int flags; public IntPtr hCursor; public POINT pt; }
    [StructLayout(LayoutKind.Sequential)] public struct MONITORINFO { public int cbSize; public RECT rcMonitor, rcWork; public uint dwFlags; }
    [StructLayout(LayoutKind.Sequential)] public struct ICONINFO { public bool fIcon; public int xHotspot, yHotspot; public IntPtr hbmMask, hbmColor; }
    public delegate IntPtr WndProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct WNDCLASSEX
    {
        public int cbSize; public uint style; public WndProc lpfnWndProc; public int cbClsExtra, cbWndExtra;
        public IntPtr hInstance, hIcon, hCursor, hbrBackground; public string lpszMenuName, lpszClassName; public IntPtr hIconSm;
    }

    [DllImport("user32")] public static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] public static extern bool GetCursorInfo(ref CURSORINFO ci);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern ushort RegisterClassEx(ref WNDCLASSEX wc);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr CreateWindowEx(int ex, string cls, string name, uint style, int x, int y, int w, int h, IntPtr parent, IntPtr menu, IntPtr inst, IntPtr param);
    [DllImport("user32")] public static extern bool DestroyWindow(IntPtr h);
    [DllImport("user32")] public static extern IntPtr DefWindowProc(IntPtr h, uint m, IntPtr w, IntPtr l);
    [DllImport("user32")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr hdcDst, ref POINT ptDst, ref SIZE size, IntPtr hdcSrc, ref POINT ptSrc, int key, ref BLENDFUNCTION bf, int flags);
    [DllImport("user32", EntryPoint = "UpdateLayeredWindow")] public static extern bool UpdateLayeredWindowPos(IntPtr h, IntPtr hdcDst, ref POINT ptDst, IntPtr size, IntPtr hdcSrc, IntPtr ptSrc, int key, ref BLENDFUNCTION bf, int flags);
    [DllImport("user32")] public static extern bool ShowWindow(IntPtr h, int cmd);
    [DllImport("user32")] public static extern bool PeekMessage(out MSG m, IntPtr h, uint a, uint b, uint remove);
    [DllImport("user32")] public static extern bool TranslateMessage(ref MSG m);
    [DllImport("user32")] public static extern IntPtr DispatchMessage(ref MSG m);
    [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("dwmapi")] public static extern int DwmFlush();
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool IsZoomed(IntPtr h);
    [DllImport("user32")] public static extern int GetWindowLong(IntPtr h, int i);
    [DllImport("user32")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
    [DllImport("user32")] public static extern IntPtr MonitorFromWindow(IntPtr h, uint f);
    [DllImport("user32")] public static extern bool GetMonitorInfo(IntPtr m, ref MONITORINFO mi);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
    [DllImport("user32")] public static extern bool SetProcessDpiAwarenessContext(IntPtr v);
    [DllImport("user32")] public static extern uint GetDpiForSystem();
    [DllImport("user32")] public static extern bool GetIconInfo(IntPtr h, out ICONINFO ii);
    [DllImport("kernel32")] public static extern IntPtr GetModuleHandle(IntPtr n);

    // Window trails (DWM live thumbnails + WinEvent hooks)
    [StructLayout(LayoutKind.Sequential)]
    public struct DWM_THUMBNAIL_PROPERTIES
    {
        public uint dwFlags; public RECT rcDestination; public RECT rcSource; public byte opacity;
        [MarshalAs(UnmanagedType.Bool)] public bool fVisible;
        [MarshalAs(UnmanagedType.Bool)] public bool fSourceClientAreaOnly;
    }
    public delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
    [DllImport("user32")] public static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint tid, uint flags);
    [DllImport("user32")] public static extern bool UnhookWinEvent(IntPtr h);
    [DllImport("dwmapi")] public static extern int DwmRegisterThumbnail(IntPtr dest, IntPtr src, out IntPtr thumb);
    [DllImport("dwmapi")] public static extern int DwmUnregisterThumbnail(IntPtr thumb);
    [DllImport("dwmapi")] public static extern int DwmUpdateThumbnailProperties(IntPtr thumb, ref DWM_THUMBNAIL_PROPERTIES p);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hgt, uint flags);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern bool IsWindow(IntPtr h);
    [DllImport("gdi32")] public static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
    [DllImport("gdi32")] public static extern int CombineRgn(IntPtr dst, IntPtr a, IntPtr b, int mode);
    [DllImport("user32")] public static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);
    [DllImport("dwmapi")] public static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT r, int size);
    [DllImport("winmm")] public static extern uint timeBeginPeriod(uint p);
}

class Settings
{
    // Frame-blend model: like 240 fps footage blended down to 60 fps. The copies sit exactly on the
    // path travelled during the last "shutter" interval, all equally faint, so they merge into one smear.
    public string Mode = "cursor";     // cursor | circle
    public int Count = 20;             // copies spread across the shutter interval (more = smoother smear)
    public int ShutterMs = 25;         // 17 = one 60 fps frame, 33 = one 30 fps frame (longer smear)
    public int Strength = 45;          // how solid the smear looks, in %
    public int Size = 25;              // circle diameter at 100% scaling (circle mode only)
    public string Color = "FFFFFF";    // circle colour (circle mode only)
    public bool PauseInFullscreen = true;
    public bool WindowBlur = true;     // smear when dragging app windows / dragged items
    public int WindowCopies = 8;
    public int WindowShutterMs = 17;
    public int WindowStrength = 25;
    public int LeadMs = 6;             // predict ahead to cancel display delay (closes the gap at the cursor)
    public int WindowLeadMs = 0;       // windows are composited in the same frame as their copies: no look-ahead needed
    public bool CursorBlur = true;     // smear behind the mouse pointer
    public int MinSpeed = 600;         // px/s (at 100% scaling) below which the cursor smear stays off
    public int WindowMinSpeed = 400;   // same for dragged windows / items

    // 0 below the threshold, fading to 1 by 1.5x the threshold (no popping).
    public static double SpeedFade(double pxPerSec, int min)
    {
        if (min <= 0) return 1;
        return Math.Max(0, Math.Min(1, (pxPerSec - min) / (min * 0.5)));
    }
    public static readonly double DpiScale = Math.Max(1, N.GetDpiForSystem()) / 96.0;
    public int RefreshHz = 240;        // display refresh rate the timing values were derived from
    public bool Enabled = true;        // master on/off (also the tray menu's Pause)
    public const int MinHz = 30, MaxHz = 500;

    // Tuned timing at known refresh rates; any other rate is interpolated between them.
    // Columns: ShutterMs, Count, LeadMs, WindowShutterMs. Windows need no look-ahead: DWM draws the
    // copies in the same frame as the window itself, so WindowLeadMs is always 0.
    public static readonly int[] PresetHz = { 60, 120, 144, 165, 240 };
    static readonly double[][] PresetVals = {
        new double[] { 33, 12, 20, 33 }, new double[] { 30, 16, 12, 25 }, new double[] { 25, 16, 10, 20 },
        new double[] { 25, 16, 9, 18 },  new double[] { 25, 20, 6, 17 } };

    static int[] TimingFor(int hz)
    {
        var r = new int[4];
        for (int c = 0; c < 4; c++)
        {
            double v;
            if (hz <= PresetHz[0]) v = PresetVals[0][c];
            else if (hz >= PresetHz[PresetHz.Length - 1])
                v = c == 2 ? Math.Max(3, 1450.0 / hz) : PresetVals[PresetHz.Length - 1][c]; // look-ahead ~1.5 frames
            else
            {
                int i = 1; while (PresetHz[i] < hz) i++;
                double f = (hz - PresetHz[i - 1]) / (double)(PresetHz[i] - PresetHz[i - 1]);
                v = PresetVals[i - 1][c] + (PresetVals[i][c] - PresetVals[i - 1][c]) * f;
            }
            r[c] = (int)Math.Round(v);
        }
        return r;
    }

    public void ApplyRefresh(int hz)
    {
        hz = Math.Max(MinHz, Math.Min(MaxHz, hz));
        var v = TimingFor(hz);
        ShutterMs = v[0]; Count = v[1]; LeadMs = v[2]; WindowShutterMs = v[3]; WindowLeadMs = 0; RefreshHz = hz;
    }

    // True when the timing values are exactly what RefreshHz gives (false = hand-tuned).
    public bool TimingMatchesRefresh()
    {
        var v = TimingFor(RefreshHz);
        return ShutterMs == v[0] && Count == v[1] && LeadMs == v[2] && WindowShutterMs == v[3] && WindowLeadMs == 0;
    }

    public Settings Clone() { return (Settings)MemberwiseClone(); }

    // Opacity of each copy so that N stacked copies add up to the requested total strength.
    public static byte PerCopyAlpha(int strengthPct, int n)
    {
        double total = Math.Max(0.01, Math.Min(0.99, strengthPct / 100.0));
        double a = 1 - Math.Pow(1 - total, 1.0 / Math.Max(1, n));
        return (byte)Math.Max(1, Math.Round(a * 255));
    }

    public static Settings Load(string path)
    {
        var s = new Settings();
        if (!File.Exists(path)) { s.Save(path); return s; }
        bool oldFormat = true;
        foreach (var raw in File.ReadAllLines(path)) if (raw.Trim().ToLowerInvariant().StartsWith("shutterms")) oldFormat = false;
        if (oldFormat) { s.Save(path); return s; } // upgrade the old CodePen-style settings file
        bool pre121 = true; // files from before 1.2.1 have no Enabled= line
        foreach (var raw in File.ReadAllLines(path)) if (raw.Trim().ToLowerInvariant().StartsWith("enabled")) pre121 = false;
        foreach (var raw in File.ReadAllLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith(";") || line.StartsWith("#")) continue;
            int eq = line.IndexOf('='); if (eq < 0) continue;
            string k = line.Substring(0, eq).Trim().ToLowerInvariant(), v = line.Substring(eq + 1).Trim();
            int n; int.TryParse(v, out n);
            switch (k)
            {
                case "mode": s.Mode = v.ToLowerInvariant(); break;
                case "count": if (n > 0) s.Count = Math.Min(n, 60); break;
                case "shutterms": if (n > 0) s.ShutterMs = Math.Min(n, 200); break;
                case "strength": if (n > 0) s.Strength = Math.Min(n, 95); break;
                case "size": if (n > 0) s.Size = n; break;
                case "color": s.Color = v.TrimStart('#'); break;
                case "pauseinfullscreen": s.PauseInFullscreen = v != "0" && v.ToLowerInvariant() != "false"; break;
                case "windowblur": s.WindowBlur = v != "0" && v.ToLowerInvariant() != "false"; break;
                case "windowcopies": if (n > 0) s.WindowCopies = Math.Min(n, 20); break;
                case "windowshutterms": if (n > 0) s.WindowShutterMs = Math.Min(n, 200); break;
                case "windowstrength": if (n > 0) s.WindowStrength = Math.Min(n, 95); break;
                case "leadms": if (n >= 0) s.LeadMs = Math.Min(n, 20); break;
                case "windowleadms": if (n >= 0) s.WindowLeadMs = Math.Min(n, 20); break;
                case "cursorblur": s.CursorBlur = v != "0" && v.ToLowerInvariant() != "false"; break;
                case "refreshhz": if (n > 0) s.RefreshHz = Math.Max(MinHz, Math.Min(MaxHz, n)); break;
                case "enabled": s.Enabled = v != "0" && v.ToLowerInvariant() != "false"; break;
                case "minspeed": if (n >= 0) s.MinSpeed = Math.Min(n, 5000); break;
                case "windowminspeed": if (n >= 0) s.WindowMinSpeed = Math.Min(n, 5000); break;
            }
        }
        // 1.2.1: window look-ahead caused jitter on dragged windows/folders, so it starts at 0.
        if (pre121) s.WindowLeadMs = 0;
        return s;
    }

    public void Save(string path)
    {
        File.WriteAllText(path,
            "; Blurr settings. Easiest: use the Settings window (click the tray icon).\r\n" +
            "; If you edit this file by hand, save it, then choose \"Reload settings\" from the tray icon.\r\n" +
            "; Works like high-refresh footage blended down to a lower frame rate: everything that moved\r\n" +
            "; during the last ShutterMs is smeared into one soft blur.\r\n" +
            "\r\n; Master switch (1 = on, 0 = paused)\r\nEnabled=" + (Enabled ? 1 : 0) + "\r\n" +
            "; Your display refresh rate in Hz (the Settings window derives the timing below from it)\r\nRefreshHz=" + RefreshHz + "\r\n" +
            "\r\n; --- Cursor ---\r\n" +
            "; On/off (1/0)\r\nCursorBlur=" + (CursorBlur ? 1 : 0) + "\r\n" +
            "; cursor = smear of your real pointer, circle = round dots\r\nMode=" + Mode + "\r\n" +
            "; Blur length: 17 = one 60 fps frame (subtle), 33 = one 30 fps frame (stronger)\r\nShutterMs=" + ShutterMs + "\r\n" +
            "; How visible the smear is, 10-90 %\r\nStrength=" + Strength + "\r\n" +
            "; Copies used to draw the smear (more = smoother)\r\nCount=" + Count + "\r\n" +
            "; Only blur above this speed in px/s (slow moves stay sharp). 0 = always\r\nMinSpeed=" + MinSpeed + "\r\n" +
            "; Circle mode only: size in px at 100% scaling, and colour\r\nSize=" + Size + "\r\nColor=" + Color + "\r\n" +
            "; Hide the effect while a fullscreen app or game is in front (1/0)\r\nPauseInFullscreen=" + (PauseInFullscreen ? 1 : 0) + "\r\n" +
            "\r\n; --- Dragged app windows and dragged items (files, icons) ---\r\n" +
            "; On/off (1/0)\r\nWindowBlur=" + (WindowBlur ? 1 : 0) + "\r\n" +
            "; Blur length in ms (17 = 60 fps frame)\r\nWindowShutterMs=" + WindowShutterMs + "\r\n" +
            "; How visible the smear is, 10-90 %\r\nWindowStrength=" + WindowStrength + "\r\n" +
            "; Copies used to draw the smear\r\nWindowCopies=" + WindowCopies + "\r\n" +
            "; Only blur above this speed in px/s. 0 = always\r\nWindowMinSpeed=" + WindowMinSpeed + "\r\n" +
            "\r\n; --- Gap fix ---\r\n" +
            "; Predict ahead (ms) so the smear starts right at the cursor. Raise if there's still a gap,\r\n" +
            "; lower if the smear pokes out in front of the cursor. 0 = off.\r\nLeadMs=" + LeadMs + "\r\nWindowLeadMs=" + WindowLeadMs + "\r\n");
    }
}

// Fading copies of a window that is being dragged, placed just below it.
// When the drag starts, the window's on-screen pixels are captured once; each trail copy is a
// click-through layered window showing that snapshot (like the cursor copies). Click-through matters:
// a trail window that can be hit by the mouse becomes a drop target, which blocks drag-and-drop
// (red "no" cursor) and makes dragged items flicker.
class WindowTrail
{
    [StructLayout(LayoutKind.Sequential)]
    struct BITMAPINFOHEADER
    {
        public int biSize, biWidth, biHeight; public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPelsPerMeter, biYPelsPerMeter, biClrUsed, biClrImportant;
    }
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFOHEADER bi, uint usage, out IntPtr bits, IntPtr section, uint offset);
    [DllImport("gdi32")] static extern bool BitBlt(IntPtr dst, int x, int y, int w, int h, IntPtr src, int sx, int sy, uint rop);

    const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOZORDER = 4, SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40, SWP_HIDEWINDOW = 0x80;
    const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_NOACTIVATE = 0x8000000;
    const uint WS_POPUP = 0x80000000;
    const int ULW_ALPHA = 2;

    Settings S;
    IntPtr target = IntPtr.Zero;
    bool dragging;
    double lastActivity;
    IntPtr[] wins = new IntPtr[0];
    double[] x = new double[0], y = new double[0];
    byte[] alpha = new byte[0];
    int w, h;                       // size of the captured visible frame
    double[] ht = new double[2048], hx = new double[2048], hy = new double[2048];
    int head, count;

    public bool Active { get { return target != IntPtr.Zero; } }

    public void Build(Settings s, string cls)
    {
        S = s;
        int n = s.WindowCopies;
        wins = new IntPtr[n]; x = new double[n]; y = new double[n]; alpha = new byte[n];
        for (int i = 0; i < n; i++)
            wins[i] = N.CreateWindowEx(WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE, cls, "", WS_POPUP,
                0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, N.GetModuleHandle(IntPtr.Zero), IntPtr.Zero);
    }

    public void Destroy()
    {
        Release();
        foreach (var h2 in wins) if (h2 != IntPtr.Zero) N.DestroyWindow(h2);
        wins = new IntPtr[0];
    }

    // Visible frame of a window (without the invisible resize borders).
    static bool Frame(IntPtr hwnd, out N.RECT fb)
    {
        if (N.DwmGetWindowAttribute(hwnd, 9, out fb, Marshal.SizeOf(typeof(N.RECT))) == 0) return true;
        return N.GetWindowRect(hwnd, out fb);
    }

    public void Begin(IntPtr hwnd, double now)
    {
        if (S == null || !S.WindowBlur || wins.Length == 0 || hwnd == IntPtr.Zero) return;
        lastActivity = now;
        if (hwnd == target) { dragging = true; return; }
        Release();
        N.RECT fb; if (!Frame(hwnd, out fb)) return;
        int nw = fb.R - fb.L, nh = fb.B - fb.T;
        if (nw < 8 || nh < 8 || (long)nw * nh > 8000L * 5000L) return;
        w = nw; h = nh;
        if (!Snapshot(fb)) return;
        target = hwnd; dragging = true; count = 0;
        Push(now, fb.L, fb.T);
        for (int i = 0; i < wins.Length; i++)
        {
            x[i] = fb.L; y[i] = fb.T; alpha[i] = 0;
            N.SetWindowPos(wins[i], hwnd, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }

    // Capture the window as it looks on screen and load it into every trail window (invisible for now).
    bool Snapshot(N.RECT fb)
    {
        IntPtr screen = N.GetDC(IntPtr.Zero), mem = N.CreateCompatibleDC(screen), bits;
        var bi = new BITMAPINFOHEADER { biSize = Marshal.SizeOf(typeof(BITMAPINFOHEADER)), biWidth = w, biHeight = -h, biPlanes = 1, biBitCount = 32 };
        IntPtr bmp = CreateDIBSection(screen, ref bi, 0, out bits, IntPtr.Zero, 0);
        if (bmp == IntPtr.Zero) { N.DeleteDC(mem); N.ReleaseDC(IntPtr.Zero, screen); return false; }
        IntPtr old = N.SelectObject(mem, bmp);
        BitBlt(mem, 0, 0, w, h, screen, fb.L, fb.T, 0x00CC0020 | 0x40000000); // SRCCOPY | CAPTUREBLT

        // Opaque, with the rounded Windows 11 corners cut out (premultiplied alpha).
        var px = new int[w * h];
        Marshal.Copy(bits, px, 0, px.Length);
        int rad = Math.Max(1, (int)Math.Round(8 * Settings.DpiScale));
        for (int yy = 0; yy < h; yy++)
        {
            bool edgeRow = yy < rad || yy >= h - rad;
            for (int xx = 0; xx < w; xx++)
            {
                int i = yy * w + xx;
                double cov = 1;
                if (edgeRow && (xx < rad || xx >= w - rad))
                {
                    double cx = xx < rad ? rad : w - rad, cy = yy < rad ? rad : h - rad;
                    double d = Math.Sqrt((xx + 0.5 - cx) * (xx + 0.5 - cx) + (yy + 0.5 - cy) * (yy + 0.5 - cy));
                    cov = Math.Max(0, Math.Min(1, rad - d + 0.5));
                }
                int c = px[i];
                if (cov >= 1) px[i] = c | unchecked((int)0xFF000000);
                else
                {
                    int a = (int)(cov * 255);
                    int r = ((c >> 16) & 255) * a / 255, g = ((c >> 8) & 255) * a / 255, b = (c & 255) * a / 255;
                    px[i] = (a << 24) | (r << 16) | (g << 8) | b;
                }
            }
        }
        Marshal.Copy(px, 0, bits, px.Length);

        var size = new N.SIZE { cx = w, cy = h };
        var src = new N.POINT();
        var dst = new N.POINT { X = fb.L, Y = fb.T };
        var bf = new N.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = 0, Format = 1 };
        bool ok = true;
        for (int i = 0; i < wins.Length; i++)
            ok &= N.UpdateLayeredWindow(wins[i], screen, ref dst, ref size, mem, ref src, 0, ref bf, ULW_ALPHA);
        N.SelectObject(mem, old); N.DeleteObject(bmp); N.DeleteDC(mem); N.ReleaseDC(IntPtr.Zero, screen);
        return ok;
    }

    public void End(IntPtr hwnd, double now)
    {
        if (hwnd == target) { dragging = false; lastActivity = now; }
    }

    // Returns true while the trail needs frames.
    public bool Update(double now, double dt, bool off)
    {
        if (target == IntPtr.Zero) return false;
        if (!N.IsWindow(target) || !N.IsWindowVisible(target)) { Release(); return false; }
        N.RECT fb; if (!Frame(target, out fb)) { Release(); return false; }
        // Being resized (or restored from maximised): the snapshot no longer fits, stop the trail.
        if (Math.Abs((fb.R - fb.L) - w) > 2 || Math.Abs((fb.B - fb.T) - h) > 2) { Release(); return false; }
        if (count == 0 || hx[head] != fb.L || hy[head] != fb.T) lastActivity = now;
        Push(now, fb.L, fb.T);

        byte copyA = Settings.PerCopyAlpha(S.WindowStrength, wins.Length);
        bool any = false;
        for (int i = 0; i < wins.Length; i++)
        {
            double delay = i * (double)S.WindowShutterMs / wins.Length - S.WindowLeadMs, tx, ty;
            Sample(now - delay, out tx, out ty);
            x[i] = tx; y[i] = ty;
        }
        if (wins.Length > 1)
        {
            double sx = x[0] - x[wins.Length - 1], sy = y[0] - y[wins.Length - 1];
            double spanMs = S.WindowShutterMs * (wins.Length - 1.0) / wins.Length;
            double speed = Math.Sqrt(sx * sx + sy * sy) / Math.Max(1, spanMs) * 1000 / Settings.DpiScale;
            double fade = Settings.SpeedFade(speed, S.WindowMinSpeed);
            copyA = fade <= 0 ? (byte)0 : (byte)Math.Max(1, Math.Round(copyA * fade));
        }
        for (int i = 0; i < wins.Length; i++)
        {
            double dx = x[i] - fb.L, dy = y[i] - fb.T, dist = Math.Sqrt(dx * dx + dy * dy);
            byte a = (off || dist < 1.0) ? (byte)0 : copyA;
            if (a > 0) any = true;
            if (a == 0 && alpha[i] == 0) continue;
            var pt = new N.POINT { X = (int)Math.Round(x[i]), Y = (int)Math.Round(y[i]) };
            var bf = new N.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = a, Format = 1 };
            N.UpdateLayeredWindowPos(wins[i], IntPtr.Zero, ref pt, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref bf, ULW_ALPHA);
            // keep the copies just below the real window, so it always covers them
            if (a > 0) N.SetWindowPos(wins[i], target, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
            alpha[i] = a;
        }
        if (!dragging && !any && now - lastActivity > 150) { Release(); return false; }
        return true;
    }

    void Release()
    {
        for (int i = 0; i < wins.Length; i++)
        {
            N.SetWindowPos(wins[i], IntPtr.Zero, 0, 0, 0, 0, SWP_HIDEWINDOW | SWP_NOACTIVATE | SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER);
            alpha[i] = 0;
        }
        target = IntPtr.Zero; dragging = false;
    }

    void Push(double t, double px, double py)
    {
        head = (head + 1) % ht.Length; ht[head] = t; hx[head] = px; hy[head] = py;
        if (count < ht.Length) count++;
    }

    void Sample(double t, out double sx, out double sy) { Hist.Sample(ht, hx, hy, head, count, t, out sx, out sy); }
}

static class Hist
{
    // Position at time t from a ring buffer. Past times are interpolated; times after the newest
    // sample are predicted from the recent velocity (to cancel the 1-2 frame display delay).
    public static void Sample(double[] ht, double[] hx, double[] hy, int head, int count, double t, out double x, out double y)
    {
        int len = ht.Length, i = head;
        x = hx[i]; y = hy[i];
        if (count == 0) return;
        if (t >= ht[head])
        {
            // Look-ahead. Velocity is a least-squares fit over the last ~24 ms, which is robust to the
            // uneven timing of position updates (a 2-point estimate jumps around and caused artifacts).
            double ahead = Math.Min(t - ht[head], 20);
            if (ahead <= 0 || count < 3) return;
            double t0 = ht[head], sn = 0, st = 0, sx = 0, sy = 0, stt = 0, stx = 0, sty = 0;
            int j = head;
            for (int n = 0; n < count && n < 96; n++)
            {
                double tt = ht[j] - t0; if (tt < -24) break;
                sn++; st += tt; sx += hx[j]; sy += hy[j]; stt += tt * tt; stx += tt * hx[j]; sty += tt * hy[j];
                j = (j - 1 + len) % len;
            }
            double den = sn * stt - st * st;
            if (sn < 3 || den < 1e-6) return;
            double vx = (sn * stx - st * sx) / den, vy = (sn * sty - st * sy) / den;
            double m2 = vx * vx + vy * vy;
            if (m2 < 1e-6) return;
            // Only predict while the recent motion (last ~8 ms) agrees with the fit: when the pointer
            // stops, slows or changes direction, prediction fades out instead of overshooting.
            int k = head;
            for (int n = 1; n < count; n++) { k = (k - 1 + len) % len; if (t0 - ht[k] >= 8) break; }
            double span = t0 - ht[k];
            if (span < 0.5) return;
            double rx = (hx[head] - hx[k]) / span, ry = (hy[head] - hy[k]) / span;
            double agree = Math.Max(0, Math.Min(1, (rx * vx + ry * vy) / m2));
            // ...and the newest step on its own (catches a stop within the last frame)
            int p = (head - 1 + len) % len; double step = t0 - ht[p];
            if (step > 0.2)
            {
                double qx = (hx[head] - hx[p]) / step, qy = (hy[head] - hy[p]) / step;
                agree = Math.Min(agree, Math.Max(0, Math.Min(1, (qx * vx + qy * vy) / m2)));
            }
            x += vx * ahead * agree;
            y += vy * ahead * agree;
            return;
        }
        for (int n = 1; n < count; n++)
        {
            int j = (i - 1 + len) % len;
            if (ht[j] <= t)
            {
                double span = ht[i] - ht[j], f = span > 0 ? (t - ht[j]) / span : 0;
                x = hx[j] + (hx[i] - hx[j]) * f; y = hy[j] + (hy[i] - hy[j]) * f;
                return;
            }
            i = j; x = hx[i]; y = hy[i];
        }
    }
}

class Renderer
{
    readonly WindowTrail wt = new WindowTrail();
    N.WinEventProc evProc;
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();

    void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
    {
        if (idObject != 0 || hwnd == IntPtr.Zero) return; // OBJID_WINDOW only
        double now = clock.Elapsed.TotalMilliseconds;
        switch (ev)
        {
            case 0x000A: wt.Begin(hwnd, now); break;          // EVENT_SYSTEM_MOVESIZESTART: window drag begins
            case 0x000B: wt.End(hwnd, now); break;            // EVENT_SYSTEM_MOVESIZEEND
            // Dragged files/icons (SysDragImage) are not followed: their pixels can't be captured cleanly,
            // and trail windows near the cursor during drag-and-drop interfered with dropping.
        }
    }

    const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80, WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x8000000;
    const uint WS_POPUP = 0x80000000;
    const int ULW_ALPHA = 2;

    public volatile bool Running = true, Paused = false, ReloadRequested = false;
    readonly string settingsPath;
    Settings S;
    N.WndProc proc;
    IntPtr[] wins = new IntPtr[0];
    double[] px, py; byte[] curAlpha;
    int bmpW, bmpH, hotX, hotY;
    IntPtr lastCursor = IntPtr.Zero;

    // pointer history (time ms, x, y)
    double[] ht = new double[4096], hx = new double[4096], hy = new double[4096];
    int hHead = 0, hCount = 0;

    public Renderer(string settingsPath) { this.settingsPath = settingsPath; }

    public void Run()
    {
        N.timeBeginPeriod(1);
        proc = (h, m, w, l) => N.DefWindowProc(h, m, w, l);
        var wc = new N.WNDCLASSEX();
        wc.cbSize = Marshal.SizeOf(typeof(N.WNDCLASSEX));
        wc.lpfnWndProc = proc;
        wc.hInstance = N.GetModuleHandle(IntPtr.Zero);
        wc.lpszClassName = "MotionBlurCursorDot";
        N.RegisterClassEx(ref wc);

        Build();
        evProc = OnWinEvent;
        // WINEVENT_OUTOFCONTEXT (0) | WINEVENT_SKIPOWNPROCESS (2); delivered while this thread pumps messages
        IntPtr hk1 = N.SetWinEventHook(0x000A, 0x000B, IntPtr.Zero, evProc, 0, 0, 2);
        double last = 0, lastMove = 0, lastFsCheck = -1000;
        bool fullscreen = false, idle = false;
        N.POINT prev; N.GetCursorPos(out prev);

        while (Running)
        {
            N.MSG msg;
            while (N.PeekMessage(out msg, IntPtr.Zero, 0, 0, 1)) { N.TranslateMessage(ref msg); N.DispatchMessage(ref msg); }
            if (ReloadRequested) { ReloadRequested = false; Destroy(); Build(); idle = false; }

            N.POINT p; N.GetCursorPos(out p);
            bool moved = p.X != prev.X || p.Y != prev.Y;

            // Idle: all copies hidden and the pointer hasn't moved -> just poll the pointer, nothing else.
            if (idle && !moved && !wt.Active) { Thread.Sleep(15); continue; }

            double now = clock.Elapsed.TotalMilliseconds;
            if (idle)
            {
                // Waking up: seed the history with the resting position so the trail starts from there.
                Push(now - 1, prev.X, prev.Y);
                for (int i = 0; i < px.Length; i++) { px[i] = prev.X; py[i] = prev.Y; }
                last = now - 4;
                idle = false;
            }
            double dt = Math.Max(0.1, Math.Min(50, now - last)); last = now;
            if (moved) lastMove = now;
            prev = p;
            Push(now, p.X, p.Y);

            if (S.PauseInFullscreen && now - lastFsCheck > 250) { fullscreen = IsFullscreenForeground(); lastFsCheck = now; }
            bool off = Paused || !S.Enabled || (S.PauseInFullscreen && fullscreen);
            bool cursorOff = off || !S.CursorBlur;

            if (S.Mode == "cursor" && !cursorOff) RefreshCursorBitmap();

            // Frame blend: copies sit exactly where the pointer was during the last ShutterMs,
            // evenly spaced in time and equally faint, so together they read as one soft smear.
            bool anyVisible = false;
            int nCopies = wins.Length;
            for (int i = 0; i < nCopies; i++)
            {
                double delay = i * (double)S.ShutterMs / nCopies - S.LeadMs;
                Sample(now - delay, out px[i], out py[i]);
            }
            // Strength = how solid the smear looks at any point. At any spot only the copies within
            // about one cursor-width overlap, so size each copy's opacity by that overlap count.
            double spread = 0;
            if (nCopies > 1) { double sx = px[0] - px[nCopies - 1], sy = py[0] - py[nCopies - 1]; spread = Math.Sqrt(sx * sx + sy * sy); }
            double spacing = nCopies > 1 ? spread / (nCopies - 1) : 1;
            double overlap = spacing > 0.01 ? Math.Max(1, Math.Min(nCopies, bmpW * 0.6 / spacing)) : nCopies;
            byte copyA = Settings.PerCopyAlpha(S.Strength, (int)Math.Round(overlap));
            // Slow movement stays sharp: fade the smear in only above MinSpeed.
            double spanMs = nCopies > 1 ? S.ShutterMs * (nCopies - 1.0) / nCopies : 1;
            double speed = spread / Math.Max(1, spanMs) * 1000 / Settings.DpiScale;
            double fade = Settings.SpeedFade(speed, S.MinSpeed);
            copyA = fade <= 0 ? (byte)0 : (byte)Math.Max(1, Math.Round(copyA * fade));

            for (int i = 0; i < nCopies; i++)
            {
                double dx = px[i] - p.X, dy = py[i] - p.Y, dist = Math.Sqrt(dx * dx + dy * dy);
                byte a = (cursorOff || dist < 1.0) ? (byte)0 : copyA;
                if (a == 0 && curAlpha[i] == 0) continue;
                curAlpha[i] = a;
                if (a > 0) anyVisible = true;
                var pt = new N.POINT { X = (int)Math.Round(px[i]) - hotX, Y = (int)Math.Round(py[i]) - hotY };
                var bf = new N.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = a, Format = 1 };
                N.UpdateLayeredWindowPos(wins[i], IntPtr.Zero, ref pt, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref bf, ULW_ALPHA);
            }

            // Idle: nothing drawn and pointer still -> sleep instead of running every frame.
            if (wt.Update(now, dt, off)) anyVisible = true;

            if (!anyVisible && now - lastMove > 100) idle = true;
            else N.DwmFlush(); // pace to the display refresh rate
        }
        N.UnhookWinEvent(hk1);
        Destroy();
    }

    void Build()
    {
        S = Settings.Load(settingsPath);
        double scale = N.GetDpiForSystem() / 96.0;
        Bitmap bmp;
        if (S.Mode == "cursor") { bmp = CursorBitmap(out hotX, out hotY); }
        else
        {
            int d = Math.Max(4, (int)Math.Round(S.Size * scale));
            bmp = new Bitmap(d + 2, d + 2, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);
                int rgb; try { rgb = Convert.ToInt32(S.Color, 16); } catch { rgb = 0xFFFFFF; }
                using (var br = new SolidBrush(System.Drawing.Color.FromArgb(255, System.Drawing.Color.FromArgb(rgb))))
                    g.FillEllipse(br, 1, 1, d, d);
            }
            hotX = bmp.Width / 2; hotY = bmp.Height / 2;
        }
        bmpW = bmp.Width; bmpH = bmp.Height;

        int n = S.Count;
        wins = new IntPtr[n]; px = new double[n]; py = new double[n]; curAlpha = new byte[n];
        N.POINT p; N.GetCursorPos(out p);
        for (int i = 0; i < n; i++)
        {
            wins[i] = N.CreateWindowEx(WS_EX_LAYERED | WS_EX_TRANSPARENT | WS_EX_TOOLWINDOW | WS_EX_TOPMOST | WS_EX_NOACTIVATE,
                "MotionBlurCursorDot", "", WS_POPUP, 0, 0, bmpW, bmpH, IntPtr.Zero, IntPtr.Zero, N.GetModuleHandle(IntPtr.Zero), IntPtr.Zero);
            px[i] = p.X; py[i] = p.Y;
        }
        SetContent(bmp, 0);
        foreach (var w in wins) N.ShowWindow(w, 4); // SW_SHOWNOACTIVATE (alpha 0 = invisible)
        bmp.Dispose();
        wt.Build(S, "MotionBlurCursorDot");
    }

    void SetContent(Bitmap bmp, byte alpha)
    {
        IntPtr screen = N.GetDC(IntPtr.Zero), mem = N.CreateCompatibleDC(screen);
        IntPtr hb = bmp.GetHbitmap(System.Drawing.Color.FromArgb(0)), old = N.SelectObject(mem, hb);
        var size = new N.SIZE { cx = bmp.Width, cy = bmp.Height };
        var src = new N.POINT();
        for (int i = 0; i < wins.Length; i++)
        {
            var dst = new N.POINT { X = (int)px[i] - hotX, Y = (int)py[i] - hotY };
            var bf = new N.BLENDFUNCTION { Op = 0, Flags = 0, Alpha = alpha, Format = 1 };
            N.UpdateLayeredWindow(wins[i], screen, ref dst, ref size, mem, ref src, 0, ref bf, ULW_ALPHA);
            curAlpha[i] = alpha;
        }
        N.SelectObject(mem, old); N.DeleteObject(hb); N.DeleteDC(mem); N.ReleaseDC(IntPtr.Zero, screen);
        bmpW = bmp.Width; bmpH = bmp.Height;
    }

    Bitmap CursorBitmap(out int hx, out int hy)
    {
        var ci = new N.CURSORINFO { cbSize = Marshal.SizeOf(typeof(N.CURSORINFO)) };
        N.GetCursorInfo(ref ci);
        lastCursor = ci.hCursor;
        hx = 0; hy = 0;
        if (ci.hCursor == IntPtr.Zero) return new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
        N.ICONINFO ii;
        if (N.GetIconInfo(ci.hCursor, out ii))
        {
            hx = ii.xHotspot; hy = ii.yHotspot;
            if (ii.hbmMask != IntPtr.Zero) N.DeleteObject(ii.hbmMask);
            if (ii.hbmColor != IntPtr.Zero) N.DeleteObject(ii.hbmColor);
        }
        try { using (var ico = Icon.FromHandle(ci.hCursor)) return ico.ToBitmap(); }
        catch { return new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb); }
    }

    void RefreshCursorBitmap()
    {
        var ci = new N.CURSORINFO { cbSize = Marshal.SizeOf(typeof(N.CURSORINFO)) };
        N.GetCursorInfo(ref ci);
        if (ci.hCursor == lastCursor || ci.hCursor == IntPtr.Zero) return;
        using (var bmp = CursorBitmap(out hotX, out hotY)) SetContent(bmp, 0);
    }

    void Destroy()
    {
        foreach (var w in wins) if (w != IntPtr.Zero) N.DestroyWindow(w);
        wins = new IntPtr[0];
        wt.Destroy();
    }

    void Push(double t, double x, double y)
    {
        hHead = (hHead + 1) % ht.Length; ht[hHead] = t; hx[hHead] = x; hy[hHead] = y;
        if (hCount < ht.Length) hCount++;
    }

    // Pointer position at time t (linear interpolation through the history).
    void Sample(double t, out double x, out double y) { Hist.Sample(ht, hx, hy, hHead, hCount, t, out x, out y); }

    static bool IsFullscreenForeground()
    {
        IntPtr fg = N.GetForegroundWindow();
        if (fg == IntPtr.Zero) return false;
        var sb = new StringBuilder(64); N.GetClassName(fg, sb, 64);
        string cls = sb.ToString();
        if (cls == "Progman" || cls == "WorkerW" || cls == "Shell_TrayWnd") return false;
        // A maximized app (browser, editor...) is not a fullscreen game: its frame pokes past the
        // screen edges, so the rect test alone would wrongly pause the blur.
        if (N.IsZoomed(fg)) return false;
        if ((N.GetWindowLong(fg, -16) & 0x00C00000) == 0x00C00000) return false; // has a title bar (WS_CAPTION)
        N.RECT r; if (!N.GetWindowRect(fg, out r)) return false;
        var mi = new N.MONITORINFO { cbSize = Marshal.SizeOf(typeof(N.MONITORINFO)) };
        if (!N.GetMonitorInfo(N.MonitorFromWindow(fg, 2), ref mi)) return false;
        return r.L <= mi.rcMonitor.L && r.T <= mi.rcMonitor.T && r.R >= mi.rcMonitor.R && r.B >= mi.rcMonitor.B;
    }
}

static class Program
{
    [STAThread]
    static void Main()
    {
        bool created;
        using (var mutex = new Mutex(true, "MotionBlurCursor.SingleInstance", out created))
        {
            if (!created) return;
            N.SetProcessDpiAwarenessContext(new IntPtr(-4)); // per-monitor v2: real pixel coordinates

            string dir = Path.GetDirectoryName(Application.ExecutablePath);
            string settingsPath = Path.Combine(dir, "settings.ini");
            var r = new Renderer(settingsPath);
            var t = new Thread(r.Run) { IsBackground = true, Priority = ThreadPriority.AboveNormal };
            t.Start();

            Application.EnableVisualStyles();
            App.Run(r, t, settingsPath);
        }
    }
}
