// Blurr (motion blur cursor) - tray menu and settings window (Windows 11 style, dark, custom drawn).
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

static class Theme
{
    public static readonly float K = N.GetDpiForSystem() / 96f;
    public static int P(float v) { return (int)Math.Round(v * K); }

    public static readonly Color Bg = Color.FromArgb(32, 32, 32);
    public static readonly Color Card = Color.FromArgb(43, 43, 43);
    public static readonly Color CardBorder = Color.FromArgb(54, 54, 54);
    public static readonly Color Text = Color.FromArgb(255, 255, 255);
    public static readonly Color Sub = Color.FromArgb(166, 166, 166);
    public static readonly Color Dim = Color.FromArgb(105, 105, 105);
    public static readonly Color Accent = Color.FromArgb(145, 80, 240);
    public static readonly Color AccentHi = Color.FromArgb(162, 104, 245);
    public static readonly Color Track = Color.FromArgb(78, 78, 78);
    public static readonly Color MenuBg = Color.FromArgb(44, 44, 44);
    public static readonly Color MenuHover = Color.FromArgb(61, 61, 61);
    public static readonly Color MenuSep = Color.FromArgb(66, 66, 66);

    static readonly string UiFamily = Pick("Segoe UI Variable Text", "Segoe UI");
    static readonly string DisplayFamily = Pick("Segoe UI Variable Display", "Segoe UI");
    static readonly string IconFamily = Pick("Segoe Fluent Icons", "Segoe MDL2 Assets");

    static string Pick(params string[] names)
    {
        foreach (var n in names) { try { using (new FontFamily(n)) return n; } catch { } }
        return "Segoe UI";
    }

    public static Font Ui(float px, FontStyle st = FontStyle.Regular) { return new Font(UiFamily, px * K, st, GraphicsUnit.Pixel); }
    public static Font Display(float px, FontStyle st = FontStyle.Regular) { return new Font(DisplayFamily, px * K, st, GraphicsUnit.Pixel); }
    public static Font Glyph(float px) { return new Font(IconFamily, px * K, FontStyle.Regular, GraphicsUnit.Pixel); }

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0.5f) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }

    public static void Fill(Graphics g, Color c, RectangleF r, float rad)
    {
        using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
    }

    public static void Stroke(Graphics g, Color c, RectangleF r, float rad, float w)
    {
        using (var p = Round(r, rad)) using (var pen = new Pen(c, w)) g.DrawPath(pen, p);
    }

    const TextFormatFlags TF = TextFormatFlags.NoPadding | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
    public static void Draw(Graphics g, string s, Font f, Color c, int x, int y) { TextRenderer.DrawText(g, s, f, new Point(x, y), c, TF); }
    public static void DrawRight(Graphics g, string s, Font f, Color c, int right, int y)
    {
        var sz = TextRenderer.MeasureText(g, s, f, Size.Empty, TF);
        TextRenderer.DrawText(g, s, f, new Point(right - sz.Width, y), c, TF);
    }
    public static void DrawCentered(Graphics g, string s, Font f, Color c, Rectangle r)
    {
        TextRenderer.DrawText(g, s, f, r, c, TF | TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
    // Icon-font glyphs: greyscale anti-aliasing (ClearType adds colour fringes to thin icon strokes)
    public static void DrawGlyph(Graphics g, string s, Font f, Color c, int x, int y)
    {
        var old = g.TextRenderingHint;
        g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
        using (var b = new SolidBrush(c)) g.DrawString(s, f, b, x, y, StringFormat.GenericTypographic);
        g.TextRenderingHint = old;
    }
    public static int Measure(string s, Font f) { return TextRenderer.MeasureText(s, f, Size.Empty, TF).Width; }

    public static Color Mix(Color a, Color b, float t)
    {
        t = Math.Max(0, Math.Min(1, t));
        return Color.FromArgb((int)(a.A + (b.A - a.A) * t), (int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
    }

    // --- DWM: dark title bar, rounded corners, border/caption colours ---
    [DllImport("dwmapi")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);
    static int Ref(Color c) { return c.R | (c.G << 8) | (c.B << 16); }
    public static void DarkWindow(IntPtr h, Color caption)
    {
        int one = 1; DwmSetWindowAttribute(h, 20, ref one, 4);   // DWMWA_USE_IMMERSIVE_DARK_MODE
        int cap = Ref(caption); DwmSetWindowAttribute(h, 35, ref cap, 4); // DWMWA_CAPTION_COLOR
    }
    public static void RoundPopup(IntPtr h, Color border)
    {
        int round = 2; DwmSetWindowAttribute(h, 33, ref round, 4); // DWMWA_WINDOW_CORNER_PREFERENCE = ROUND
        int b = Ref(border); DwmSetWindowAttribute(h, 34, ref b, 4); // DWMWA_BORDER_COLOR
        int one = 1; DwmSetWindowAttribute(h, 20, ref one, 4);
    }

    // --- Icons: soft rounded pointer (tip, bottom corner, inner notch, right corner in a unit square) ---
    static readonly float[,] Ptr = { { 0.10f, 0.06f }, { 0.30f, 0.94f }, { 0.46f, 0.60f }, { 0.94f, 0.52f } };

    public static void DrawPointer(Graphics g, float x, float y, float s, Color c)
    {
        var pts = new PointF[Ptr.GetLength(0)];
        for (int i = 0; i < pts.Length; i++) pts[i] = new PointF(x + Ptr[i, 0] * s, y + Ptr[i, 1] * s);
        using (var b = new SolidBrush(c)) g.FillPolygon(b, pts);
        using (var pen = new Pen(c, s * 0.13f) { LineJoin = LineJoin.Round }) g.DrawPolygon(pen, pts); // rounds the corners
    }

    // App icon: lavender tile, white pointer, faint blur swept down-left along the pointer's edges.
    public static void DrawAppIcon(Graphics g, RectangleF r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float S = r.Width;
        var tile = new RectangleF(r.X + S * 0.02f, r.Y + S * 0.02f, S * 0.96f, S * 0.96f);
        float ps = tile.Width * 0.52f, px = tile.X + tile.Width * 0.5f - ps * 0.47f, py = tile.Y + tile.Height * 0.5f - ps * 0.49f;
        using (var path = Round(tile, tile.Width * 0.227f))
        {
            using (var br = new LinearGradientBrush(tile, Color.FromArgb(196, 202, 250), Color.FromArgb(140, 150, 236), 45f))
                g.FillPath(br, path);
            if (S >= 40)
            {
                var st = g.Save(); g.SetClip(path);
                const int n = 80; const float amax = 3.0f, len = 1.15f, slope = 0.58f;
                for (int i = n; i >= 1; i--)
                {
                    float f = i / (float)n, v = amax * (1 - f) + 1;
                    int a = (int)Math.Floor(v); if (v - a > (i * 0.618f) % 1) a++;
                    DrawPointer(g, px - len * ps * f, py + len * slope * ps * f, ps, Color.FromArgb(a, 255, 255, 255));
                }
                g.Restore(st);
            }
        }
        DrawPointer(g, px, py, ps, Color.White);
    }

    // Tray icon: plain white pointer (monochrome, like other tray icons).
    public static void DrawTrayIcon(Graphics g, RectangleF r)
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        float s = r.Width * 0.80f;
        DrawPointer(g, r.X + r.Width * 0.5f - s * 0.52f, r.Y + r.Height * 0.5f - s * 0.50f, s, Color.White);
    }

    public static Icon MakeIcon(int size) { return Render(size, DrawAppIcon); }
    public static Icon MakeTrayIcon(int size) { return Render(size, DrawTrayIcon); }

    static Icon Render(int size, Action<Graphics, RectangleF> draw)
    {
        using (var bmp = new Bitmap(size, size))
        {
            using (var g = Graphics.FromImage(bmp)) { g.Clear(Color.Transparent); draw(g, new RectangleF(0, 0, size, size)); }
            return Icon.FromHandle(bmp.GetHicon());
        }
    }
}

// Current refresh rate of the monitor under the mouse.
static class Display
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct DEVMODE
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion, dmDriverVersion, dmSize, dmDriverExtra;
        public int dmFields, dmPositionX, dmPositionY, dmDisplayOrientation, dmDisplayFixedOutput;
        public short dmColor, dmDuplex, dmYResolution, dmTTOption, dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel, dmPelsWidth, dmPelsHeight, dmDisplayFlags, dmDisplayFrequency;
        public int dmICMMethod, dmICMIntent, dmMediaType, dmDitherType, dmReserved1, dmReserved2, dmPanningWidth, dmPanningHeight;
    }
    [DllImport("user32", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);

    public static int CurrentHz()
    {
        var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(typeof(DEVMODE));
        string dev = Screen.FromPoint(Cursor.Position).DeviceName;
        if (!EnumDisplaySettings(dev, -1, ref dm)) return 0; // ENUM_CURRENT_SETTINGS
        return dm.dmDisplayFrequency > 1 ? dm.dmDisplayFrequency : 0;
    }
}

static class App
{
    public static Settings S;
    public static string SettingsPath;
    public static Renderer R;
    public static NotifyIcon Tray;
    public static event Action Changed;
    public const string Version = "1.2.2";
    public const string Repo = "https://github.com/Amith-John/motion-blur-cursor";

    static Thread worker;
    static System.Windows.Forms.Timer saveTimer;
    static SettingsForm form;
    static TrayMenu menu;

    [DllImport("user32")] static extern int GetSystemMetrics(int i);

    public static void Run(Renderer r, Thread t, string path)
    {
        R = r; worker = t; SettingsPath = path;
        for (int i = 0; i < 10 && S == null; i++) { try { S = Settings.Load(path); } catch (IOException) { Thread.Sleep(50); } }
        if (S == null) S = new Settings();
        R.Paused = !S.Enabled;

        saveTimer = new System.Windows.Forms.Timer { Interval = 120 };
        saveTimer.Tick += (a, b) => Flush();

        int ic = Math.Max(16, GetSystemMetrics(49)); // SM_CXSMICON
        Tray = new NotifyIcon { Icon = Theme.MakeTrayIcon(ic), Text = "Blurr", Visible = true };
        Tray.MouseUp += (s, e) =>
        {
            if (e.Button == MouseButtons.Right) ShowMenu();
            else if (e.Button == MouseButtons.Left) ShowSettings();
        };
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "--settings") > 0) ShowSettings();
        Application.Run();
        Tray.Visible = false;
        Tray.Dispose();
    }

    // Settings changed in the UI: save (debounced) and let the renderer reload.
    public static void Commit()
    {
        saveTimer.Stop(); saveTimer.Start();
        if (Changed != null) Changed();
    }

    static void Flush()
    {
        saveTimer.Stop();
        try { S.Save(SettingsPath); R.ReloadRequested = true; } catch (IOException) { saveTimer.Start(); }
    }

    public static void ReloadFromFile()
    {
        try { S = Settings.Load(SettingsPath); } catch (IOException) { }
        R.ReloadRequested = true;
        if (Changed != null) Changed();
    }

    public static bool Paused
    {
        // Master switch: saved in settings (Enabled=0/1) so it survives restarts; R.Paused applies it
        // to the renderer immediately, before the debounced save + reload.
        get { return !S.Enabled; }
        set { S.Enabled = !value; R.Paused = value; Commit(); }
    }

    // --- Launch at startup (HKCU Run key). Also cleans up entries from the old "Motion Blur Cursor" name. ---
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run", RunName = "Blurr", OldRunName = "MotionBlurCursor";
    static string OldStartupLnk { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup), "Motion Blur Cursor.lnk"); } }

    public static bool Startup
    {
        get
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(RunKey))
                    if (k != null && (k.GetValue(RunName) != null || k.GetValue(OldRunName) != null)) return true;
            }
            catch { }
            return File.Exists(OldStartupLnk);
        }
        set
        {
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(RunKey))
                {
                    if (value) k.SetValue(RunName, "\"" + Application.ExecutablePath + "\"");
                    else k.DeleteValue(RunName, false);
                    k.DeleteValue(OldRunName, false);
                }
                if (File.Exists(OldStartupLnk)) File.Delete(OldStartupLnk);
            }
            catch { }
            if (Changed != null) Changed();
        }
    }

    public static void ShowSettings()
    {
        if (menu != null && !menu.IsDisposed) menu.Close();
        if (form == null || form.IsDisposed) form = new SettingsForm();
        if (!form.Visible) form.Show();
        if (form.WindowState == FormWindowState.Minimized) form.WindowState = FormWindowState.Normal;
        form.Activate();
    }

    public static void ShowMenu()
    {
        if (menu != null && !menu.IsDisposed) menu.Close();
        menu = new TrayMenu();
        menu.ShowAt(Cursor.Position);
    }

    public static void Exit()
    {
        if (saveTimer.Enabled) Flush();
        R.Running = false;
        Tray.Visible = false;
        worker.Join(500);
        Application.Exit();
    }

    public static void OpenUrl(string url)
    {
        try { System.Diagnostics.Process.Start(url); } catch { }
    }
}

// ---------------------------------------------------------------------------------------------
// Tray menu: dark rounded popup with icons, like the Windows 11 shell menus.
class TrayMenu : Form
{
    class Item
    {
        public string Glyph; public Func<string> Label; public Func<bool> Toggle; public Action Act; public bool Sep;
    }

    [DllImport("user32")] static extern bool SetForegroundWindow(IntPtr h);

    readonly List<Item> items = new List<Item>();
    readonly List<Rectangle> rects = new List<Rectangle>();
    int hover = -1;
    readonly Font font = Theme.Ui(14), icon = Theme.Glyph(16);

    public TrayMenu()
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
        StartPosition = FormStartPosition.Manual; BackColor = Theme.MenuBg; KeyPreview = true;
        AutoScaleMode = AutoScaleMode.None;
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);

        items.Add(new Item { Glyph = "", Label = () => App.Paused ? "Resume" : "Pause", Act = () => App.Paused = !App.Paused });
        items[0].Glyph = null;
        items.Add(new Item { Sep = true });
        items.Add(new Item { Glyph = "", Label = () => "Cursor blur", Toggle = () => App.S.CursorBlur, Act = () => { App.S.CursorBlur = !App.S.CursorBlur; App.Commit(); } });
        items.Add(new Item { Glyph = "", Label = () => "Window blur", Toggle = () => App.S.WindowBlur, Act = () => { App.S.WindowBlur = !App.S.WindowBlur; App.Commit(); } });
        items.Add(new Item { Sep = true });
        items.Add(new Item { Glyph = "", Label = () => "Settings", Act = App.ShowSettings });
        items.Add(new Item { Glyph = "", Label = () => "Reload settings file", Act = App.ReloadFromFile });
        items.Add(new Item { Sep = true });
        items.Add(new Item { Glyph = "", Label = () => "Exit", Act = App.Exit });

        int pad = Theme.P(5), y = pad, w = Theme.P(248);
        foreach (var it in items)
        {
            int h = it.Sep ? Theme.P(9) : Theme.P(38);
            rects.Add(new Rectangle(pad, y, w - 2 * pad, h));
            y += h;
        }
        ClientSize = new Size(w, y + pad);
    }

    protected override CreateParams CreateParams
    {
        get { var cp = base.CreateParams; cp.ExStyle |= 0x80; return cp; } // WS_EX_TOOLWINDOW: no Alt+Tab entry
    }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.RoundPopup(Handle, Theme.MenuSep); }

    public void ShowAt(Point p)
    {
        var wa = Screen.FromPoint(p).WorkingArea;
        int x = p.X, y = p.Y - Height;
        if (x + Width > wa.Right) x = p.X - Width;
        if (x < wa.Left) x = wa.Left;
        if (y < wa.Top) y = Math.Min(p.Y, wa.Bottom - Height);
        Location = new Point(x, y);
        Show(); Activate(); SetForegroundWindow(Handle);
    }

    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); Close(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.MenuBg);
        for (int i = 0; i < items.Count; i++)
        {
            var it = items[i]; var r = rects[i];
            if (it.Sep)
            {
                using (var pen = new Pen(Theme.MenuSep, Math.Max(1, Theme.P(1))))
                    g.DrawLine(pen, r.X - Theme.P(1), r.Y + r.Height / 2, r.Right + Theme.P(1), r.Y + r.Height / 2);
                continue;
            }
            if (i == hover) Theme.Fill(g, Theme.MenuHover, r, Theme.P(5));
            string glyph = it.Glyph ?? (App.Paused ? "" : "");
            int ty = r.Y + (r.Height - font.Height) / 2;
            Theme.DrawGlyph(g, glyph, icon, Theme.Text, r.X + Theme.P(12), r.Y + (r.Height - icon.Height) / 2 + Theme.P(1));
            Theme.Draw(g, it.Label(), font, Theme.Text, r.X + Theme.P(44), ty);
            if (it.Toggle != null) MiniSwitch(g, it.Toggle(), new RectangleF(r.Right - Theme.P(48), r.Y + (r.Height - Theme.P(18)) / 2f, Theme.P(36), Theme.P(18)));
        }
    }

    static void MiniSwitch(Graphics g, bool on, RectangleF r)
    {
        float rad = r.Height / 2, k = r.Height * (on ? 0.28f : 0.22f);
        if (on) Theme.Fill(g, Theme.Accent, r, rad);
        else Theme.Stroke(g, Theme.Sub, new RectangleF(r.X + 0.5f, r.Y + 0.5f, r.Width - 1, r.Height - 1), rad, Math.Max(1f, Theme.K));
        float cx = on ? r.Right - rad : r.X + rad, cy = r.Y + rad;
        using (var b = new SolidBrush(on ? Color.White : Theme.Sub)) g.FillEllipse(b, cx - k, cy - k, 2 * k, 2 * k);
    }

    int HitTest(Point p)
    {
        for (int i = 0; i < rects.Count; i++) if (!items[i].Sep && rects[i].Contains(p)) return i;
        return -1;
    }

    protected override void OnMouseMove(MouseEventArgs e) { int h = HitTest(e.Location); if (h != hover) { hover = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); }
    protected override void OnMouseUp(MouseEventArgs e) { int h = HitTest(e.Location); if (h >= 0) Run(h); }

    void Run(int i)
    {
        var act = items[i].Act;
        Close();
        BeginInvokeSafe(act);
    }

    static void BeginInvokeSafe(Action a)
    {
        var t = new System.Windows.Forms.Timer { Interval = 1 };
        t.Tick += (s, e) => { t.Stop(); t.Dispose(); a(); };
        t.Start();
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        if (keyData == Keys.Down || keyData == Keys.Up)
        {
            int d = keyData == Keys.Down ? 1 : -1, i = hover;
            for (int n = 0; n < items.Count; n++) { i = (i + d + items.Count) % items.Count; if (!items[i].Sep) break; }
            hover = i; Invalidate(); return true;
        }
        if (keyData == Keys.Enter && hover >= 0) { Run(hover); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    protected override void Dispose(bool disposing) { if (disposing) { font.Dispose(); icon.Dispose(); } base.Dispose(disposing); }
}

// ---------------------------------------------------------------------------------------------
// Controls
abstract class Smooth : Control
{
    protected Smooth()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer |
                 ControlStyles.ResizeRedraw | ControlStyles.Selectable, true);
        SetStyle(ControlStyles.StandardDoubleClick, false); // quick repeated clicks each count as a click
        BackColor = Theme.Card;
    }
    protected override void OnEnabledChanged(EventArgs e) { base.OnEnabledChanged(e); Invalidate(); }
}

// Win11-style on/off switch with a sliding knob.
class ToggleSwitch : Smooth
{
    bool on; float pos; readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 15 };
    public event EventHandler Toggled;

    public ToggleSwitch()
    {
        Size = new Size(Theme.P(44), Theme.P(22)); Cursor = Cursors.Hand;
        anim.Tick += (s, e) =>
        {
            float target = on ? 1 : 0, d = target - pos;
            if (Math.Abs(d) < 0.08f) { pos = target; anim.Stop(); } else pos += Math.Sign(d) * 0.16f;
            Invalidate();
        };
    }

    public bool On
    {
        get { return on; }
        set { if (on == value) return; on = value; if (IsHandleCreated && Visible) anim.Start(); else { pos = on ? 1 : 0; Invalidate(); } }
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e); if (!Enabled) return;
        On = !On; if (Toggled != null) Toggled(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys k) { return k == Keys.Space || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space) OnClick(e); base.OnKeyDown(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        float rad = r.Height / 2;
        Color fill = Theme.Mix(BackColor, Enabled ? Theme.Accent : Theme.Dim, pos);
        Theme.Fill(g, fill, r, rad);
        if (pos < 1) Theme.Stroke(g, Theme.Mix(Enabled ? Theme.Sub : Theme.Dim, fill, pos), r, rad, Math.Max(1f, Theme.K));
        float k = r.Height * (0.22f + 0.07f * pos);
        float cx = r.X + rad + (r.Width - 2 * rad) * pos, cy = r.Y + rad;
        using (var b = new SolidBrush(Theme.Mix(Enabled ? Theme.Sub : Theme.Dim, Color.White, pos))) g.FillEllipse(b, cx - k, cy - k, 2 * k, 2 * k);
        if (Focused && ShowFocusCues) Theme.Stroke(g, Color.FromArgb(120, 255, 255, 255), new RectangleF(0, 0, Width - 1, Height - 1), Height / 2f, 1);
    }

    protected override void Dispose(bool d) { if (d) anim.Dispose(); base.Dispose(d); }
}

// Pill-shaped segmented picker (white "thumb" slides over a purple pill).
class Segmented : Smooth
{
    public string[] Items = new string[0];
    int sel = -1, hover = -1; float pos = -1;
    readonly System.Windows.Forms.Timer anim = new System.Windows.Forms.Timer { Interval = 15 };
    readonly Font font = Theme.Ui(14, FontStyle.Bold);
    public event EventHandler Changed;

    public Segmented()
    {
        Cursor = Cursors.Hand;
        anim.Tick += (s, e) =>
        {
            float d = sel - pos;
            if (Math.Abs(d) < 0.04f) { pos = sel; anim.Stop(); } else pos += d * 0.3f;
            Invalidate();
        };
    }

    public int Selected
    {
        get { return sel; }
        set
        {
            if (sel == value) return;
            bool animate = sel >= 0 && value >= 0 && IsHandleCreated && Visible;
            sel = value;
            if (animate) anim.Start(); else { pos = sel; Invalidate(); }
        }
    }

    float SegW { get { return (Width - 2f * Theme.P(5)) / Math.Max(1, Items.Length); } }
    int IndexAt(int x) { return Math.Max(0, Math.Min(Items.Length - 1, (int)((x - Theme.P(5)) / SegW))); }

    protected override void OnMouseMove(MouseEventArgs e) { int h = IndexAt(e.X); if (h != hover) { hover = h; Invalidate(); } }
    protected override void OnMouseLeave(EventArgs e) { hover = -1; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); Focus();
        Pick(IndexAt(e.X));
    }

    void Pick(int i)
    {
        if (i == sel) return;
        if (sel < 0) pos = i;
        Selected = i;
        if (Changed != null) Changed(this, EventArgs.Empty);
    }

    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Pick(Math.Max(0, sel - 1));
        if (e.KeyCode == Keys.Right) Pick(Math.Min(Items.Length - 1, sel + 1));
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
        var outer = new RectangleF(0, 0, Width - 1, Height - 1);
        Theme.Fill(g, Theme.Accent, outer, outer.Height / 2);
        float pad = Theme.P(5), sw = SegW, ih = Height - 1 - 2 * pad;
        if (hover >= 0 && hover != sel)
            Theme.Fill(g, Color.FromArgb(34, 255, 255, 255), new RectangleF(pad + hover * sw, pad, sw, ih), ih / 2);
        if (sel >= 0)
            Theme.Fill(g, Color.White, new RectangleF(pad + pos * sw, pad, sw, ih), ih / 2);
        for (int i = 0; i < Items.Length; i++)
        {
            float t = sel >= 0 ? 1 - Math.Min(1, Math.Abs(pos - i)) : 0;
            var r = new Rectangle((int)(pad + i * sw), (int)pad, (int)sw, (int)ih);
            Theme.DrawCentered(g, Items[i], font, Theme.Mix(Color.White, Theme.Accent, t), r);
        }
        if (Focused && ShowFocusCues) Theme.Stroke(g, Color.FromArgb(160, 255, 255, 255), outer, outer.Height / 2, 1);
    }

    protected override void Dispose(bool d) { if (d) { anim.Dispose(); font.Dispose(); } base.Dispose(d); }
}

// Labelled slider: "Label ............ value" on top, track below, optional tick marks under it.
// Click the value to type an exact number.
class Slider : Smooth
{
    public string Label = "", Suffix = "";
    public int Min, Max, Step = 1;
    public int EditMax;                // typed values may go up to this (beyond the track); 0 = Max
    public string ZeroText;            // shown instead of "0" + suffix, e.g. "Always"
    public int[] Marks;                // labelled ticks under the track (click to jump)
    int val; bool drag, hover, hoverValue; int hoverMark = -1;
    Rectangle valueRect;
    TextBox editor;
    readonly Font font = Theme.Ui(14), valFont = Theme.Ui(13), markFont = Theme.Ui(12);
    public event EventHandler ValueChanged;

    public Slider() { Height = Theme.P(52); Cursor = Cursors.Hand; }

    int Upper { get { return EditMax > Max ? EditMax : Max; } }
    public int Value { get { return val; } set { int v = Math.Max(Min, Math.Min(Upper, value)); if (v != val) { val = v; Invalidate(); } } }

    float R { get { return Theme.P(10); } }
    float TrackY { get { return Theme.P(37); } }
    float X0 { get { return R; } }
    float X1 { get { return Width - R - 1; } }
    float XOf(int v) { return Max > Min ? X0 + (X1 - X0) * (Math.Min(Max, Math.Max(Min, v)) - Min) / (float)(Max - Min) : X0; }
    float ThumbX { get { return XOf(val); } }
    string ValueText { get { return val == 0 && ZeroText != null ? ZeroText : val + Suffix; } }

    Rectangle MarkRect(int i)
    {
        string s = Marks[i].ToString();
        int w = Theme.Measure(s, markFont) + Theme.P(10), x = (int)XOf(Marks[i]) - w / 2;
        return new Rectangle(x, (int)TrackY + Theme.P(12), w, markFont.Height + Theme.P(4));
    }
    int MarkAt(Point p)
    {
        if (Marks == null) return -1;
        for (int i = 0; i < Marks.Length; i++) if (MarkRect(i).Contains(p)) return i;
        return -1;
    }

    void SetFromX(int x)
    {
        float f = Math.Max(0, Math.Min(1, (x - X0) / Math.Max(1, X1 - X0)));
        Set(Min + (int)Math.Round(f * (Max - Min) / Step) * Step);
    }

    void Set(int v)
    {
        v = Math.Max(Min, Math.Min(Upper, v));
        if (v == val) return;
        val = v; Invalidate();
        if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
    }

    // --- typing an exact value ---
    void BeginEdit()
    {
        if (editor != null || Parent == null) return;
        int w = Math.Max(valueRect.Width + Theme.P(16), Theme.P(64));
        editor = new TextBox
        {
            Text = val.ToString(), BorderStyle = BorderStyle.FixedSingle, Font = valFont, TextAlign = HorizontalAlignment.Right,
            BackColor = Color.FromArgb(30, 30, 30), ForeColor = Color.White, MaxLength = 5,
        };
        editor.Bounds = new Rectangle(Left + Width - w, Top - Theme.P(2), w, valueRect.Height + Theme.P(4));
        editor.KeyDown += (s, e) =>
        {
            if (e.KeyCode == Keys.Enter) { e.SuppressKeyPress = true; EndEdit(true); }
            else if (e.KeyCode == Keys.Escape) { e.SuppressKeyPress = true; EndEdit(false); }
        };
        editor.KeyPress += (s, e) => { if (!char.IsDigit(e.KeyChar) && !char.IsControl(e.KeyChar)) e.Handled = true; };
        editor.LostFocus += (s, e) => EndEdit(true);
        Parent.Controls.Add(editor); editor.BringToFront(); editor.Focus(); editor.SelectAll();
    }

    void EndEdit(bool commit)
    {
        if (editor == null) return;
        var ed = editor; editor = null;
        int v;
        if (commit && int.TryParse(ed.Text, out v)) Set(v);
        if (ed.Parent != null) ed.Parent.Controls.Remove(ed);
        ed.Dispose();
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e); if (!Enabled) return;
        if (valueRect.Contains(e.Location)) { BeginEdit(); return; }
        int m = MarkAt(e.Location);
        if (m >= 0) { Focus(); Set(Marks[m]); return; }
        Focus(); drag = true; Capture = true; SetFromX(e.X);
    }
    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (drag) SetFromX(e.X);
        bool h = Math.Abs(e.X - ThumbX) <= R * 1.4f && Math.Abs(e.Y - TrackY) <= R * 1.4f;
        bool hv = !drag && valueRect.Contains(e.Location);
        int hm = drag ? -1 : MarkAt(e.Location);
        if (h != hover || hv != hoverValue || hm != hoverMark) { hover = h; hoverValue = hv; hoverMark = hm; Invalidate(); }
        Cursor = hv ? Cursors.IBeam : Cursors.Hand;
    }
    protected override void OnMouseUp(MouseEventArgs e) { base.OnMouseUp(e); drag = false; Capture = false; Invalidate(); }
    protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); hover = false; hoverValue = false; hoverMark = -1; Invalidate(); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Left || k == Keys.Right || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode == Keys.Left) Set(val - Step);
        if (e.KeyCode == Keys.Right) Set(val + Step);
        if (e.KeyCode == Keys.Enter) BeginEdit();
        base.OnKeyDown(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
        Color txt = Enabled ? Theme.Text : Theme.Dim, sub = Enabled ? Theme.Sub : Theme.Dim, acc = Enabled ? Theme.Accent : Theme.Dim;
        Theme.Draw(g, Label, font, txt, 0, Theme.P(2));

        // value (clickable: a subtle pill appears on hover)
        string vt = ValueText;
        int vw = Theme.Measure(vt, valFont);
        valueRect = new Rectangle(Width - 1 - vw - Theme.P(8), 0, vw + Theme.P(8), valFont.Height + Theme.P(6));
        if (hoverValue && Enabled) Theme.Fill(g, Color.FromArgb(28, 255, 255, 255), valueRect, Theme.P(4));
        Theme.DrawRight(g, vt, valFont, hoverValue && Enabled ? Theme.Text : sub, Width - 1 - Theme.P(4), Theme.P(3));

        float th = Theme.P(4), y = TrackY, x = ThumbX;
        Theme.Fill(g, Theme.Track, new RectangleF(X0, y - th / 2, X1 - X0, th), th / 2);
        Theme.Fill(g, acc, new RectangleF(X0, y - th / 2, Math.Max(th, x - X0), th), th / 2);

        if (Marks != null)
            for (int i = 0; i < Marks.Length; i++)
            {
                var mr = MarkRect(i);
                bool on = Marks[i] == val;
                if (i == hoverMark && Enabled) Theme.Fill(g, Color.FromArgb(28, 255, 255, 255), mr, Theme.P(4));
                Theme.DrawCentered(g, Marks[i].ToString(), markFont, on && Enabled ? Theme.Text : sub, mr);
            }

        float r = R;
        using (var b = new SolidBrush(Color.FromArgb(69, 69, 69))) g.FillEllipse(b, x - r, y - r, 2 * r, 2 * r);
        using (var pen = new Pen(Color.FromArgb(90, 90, 90), 1)) g.DrawEllipse(pen, x - r, y - r, 2 * r, 2 * r);
        float ir = r * (drag ? 0.42f : hover ? 0.62f : 0.52f);
        using (var b = new SolidBrush(Enabled && hover ? Theme.AccentHi : acc)) g.FillEllipse(b, x - ir, y - ir, 2 * ir, 2 * ir);
    }

    protected override void Dispose(bool d) { if (d) { EndEdit(false); font.Dispose(); valFont.Dispose(); markFont.Dispose(); } base.Dispose(d); }
}

// Rounded button: filled (accent) or outlined.
class PillButton : Smooth
{
    public bool Primary; bool hover, down;
    readonly Font font = Theme.Ui(14, FontStyle.Bold);
    public PillButton() { Cursor = Cursors.Hand; Height = Theme.P(36); }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override bool IsInputKey(Keys k) { return k == Keys.Space || k == Keys.Enter || base.IsInputKey(k); }
    protected override void OnKeyDown(KeyEventArgs e) { if (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter) OnClick(e); base.OnKeyDown(e); }
    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(BackColor);
        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (Primary) Theme.Fill(g, down ? Theme.Accent : hover ? Theme.AccentHi : Theme.Accent, r, r.Height / 2);
        else
        {
            if (hover) Theme.Fill(g, Color.FromArgb(down ? 18 : 28, 255, 255, 255), r, r.Height / 2);
            Theme.Stroke(g, Color.FromArgb(80, 80, 80), r, r.Height / 2, Math.Max(1f, Theme.K));
        }
        Theme.DrawCentered(g, Text, font, Enabled ? Color.White : Theme.Dim, ClientRectangle);
        if (Focused && ShowFocusCues) Theme.Stroke(g, Color.FromArgb(160, 255, 255, 255), r, r.Height / 2, 1);
    }
    protected override void Dispose(bool d) { if (d) font.Dispose(); base.Dispose(d); }
}

// ---------------------------------------------------------------------------------------------
// Settings window
class SettingsForm : Form
{
    class CardInfo { public Rectangle R; public string Glyph, Title, Desc; public Func<bool> Active; }

    readonly List<CardInfo> cards = new List<CardInfo>();
    readonly Font titleFont = Theme.Display(22, FontStyle.Bold), subFont = Theme.Ui(13), cardTitle = Theme.Ui(15, FontStyle.Bold),
        rowTitle = Theme.Ui(14), rowDesc = Theme.Ui(12.5f), glyphFont = Theme.Glyph(18), smallFont = Theme.Ui(12.5f);

    ToggleSwitch enabledSw, cursorSw, windowSw, startupSw, fullscreenSw;
    Slider hz;
    PillButton detect;
    Slider cStrength, cShutter, cSpeed, cCount, cLead, wStrength, wShutter, wSpeed, wCount, wLead;
    CardInfo hzCard;
    bool syncing;

    static Rectangle Rc(int x, int y, int w, int h) { return new Rectangle(Theme.P(x), Theme.P(y), Theme.P(w), Theme.P(h)); }

    public SettingsForm()
    {
        Text = "Blurr Settings";
        Icon = Theme.MakeIcon(Theme.P(32));
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        BackColor = Theme.Bg; ForeColor = Theme.Text;
        DoubleBuffered = true;
        ClientSize = new Size(Theme.P(900), Theme.P(834));
        KeyPreview = true;

        // Header: master on/off
        enabledSw = AddToggle(900 - 24 - 44, 33, Theme.Bg);
        enabledSw.Toggled += (s, e) => { App.Paused = !enabledSw.On; };

        // --- Left column ---
        const int LX = 24, LW = 412;
        hzCard = AddCard(LX, 92, LW, 150, "", "Display refresh rate", "", null);
        hzCard.Active = () => !App.Paused;
        hz = new Slider { Label = "Refresh rate", Suffix = " Hz", Min = Settings.MinHz, Max = 300, EditMax = Settings.MaxHz,
            Marks = new[] { 60, 120, 144, 240 }, Bounds = Rc(LX + 20, 92 + 64, LW - 40, 78) };
        hz.ValueChanged += (s, e) => { if (syncing) return; SetRefresh(hz.Value); };
        Controls.Add(hz);
        detect = new PillButton { Text = "Detect", Bounds = Rc(LX + LW - 20 - 86, 92 + 16, 86, 32) };
        detect.Click += (s, e) => { int d = Display.CurrentHz(); if (d > 0) SetRefresh(d); };
        Controls.Add(detect);
        Func<bool> live = () => !App.Paused;

        int y = 252;
        cursorSw = ToggleCard(LX, ref y, LW, "", "Cursor blur", "Smear behind the mouse pointer",
            on => App.S.CursorBlur = on, live);
        windowSw = ToggleCard(LX, ref y, LW, "", "Window blur", "Smear behind app windows you drag",
            on => App.S.WindowBlur = on, live);
        startupSw = ToggleCard(LX, ref y, LW, "", "Launch at startup", "Start automatically when you sign in", null, null);
        startupSw.Toggled += (s, e) => App.Startup = startupSw.On;
        fullscreenSw = ToggleCard(LX, ref y, LW, "", "Pause in fullscreen", "Turn off while games or fullscreen apps run",
            on => App.S.PauseInFullscreen = on, live);

        // Tips + about / reset cards
        AddCard(LX, 580, LW, 106, "", "Tips", "Click any value to type an exact number.\nWant slow moves blurred too? Lower Min. speed.", null);
        AddCard(LX, 696, LW, 114, "", "Blurr " + App.Version, "Free and open source (MIT)", null);
        var reset = new PillButton { Text = "Reset to defaults", Bounds = Rc(LX + 20, 696 + 62, 180, 36) };
        reset.Click += (s, e) => ResetDefaults();
        var gh = new PillButton { Text = "View on GitHub", Primary = true, Bounds = Rc(LX + 212, 696 + 62, 180, 36) };
        gh.Click += (s, e) => App.OpenUrl(App.Repo);
        Controls.Add(reset); Controls.Add(gh);

        // --- Right column ---
        const int RX = 456, RW = 420, CY = 92, WY = 456, CH = 354;
        AddCard(RX, CY, RW, CH, "", "Cursor trail", "Changes apply instantly", () => !App.Paused && App.S.CursorBlur);
        cStrength = AddSlider(RX, CY, 0, RW, "Strength", "%", 5, 90, v => App.S.Strength = v);
        cShutter = AddSlider(RX, CY, 1, RW, "Blur length", " ms", 8, 60, v => App.S.ShutterMs = v);
        cSpeed = AddSlider(RX, CY, 2, RW, "Min. speed (slow moves stay sharp)", " px/s", 0, 3000, v => App.S.MinSpeed = v);
        cSpeed.Step = 50; cSpeed.ZeroText = "Always";
        cCount = AddSlider(RX, CY, 3, RW, "Smoothness", " copies", 4, 40, v => App.S.Count = v);
        cLead = AddSlider(RX, CY, 4, RW, "Gap fix (look-ahead)", " ms", 0, 20, v => App.S.LeadMs = v);

        AddCard(RX, WY, RW, CH, "", "Window trail", "For app windows you drag", () => !App.Paused && App.S.WindowBlur);
        wStrength = AddSlider(RX, WY, 0, RW, "Strength", "%", 5, 90, v => App.S.WindowStrength = v);
        wShutter = AddSlider(RX, WY, 1, RW, "Blur length", " ms", 8, 60, v => App.S.WindowShutterMs = v);
        wSpeed = AddSlider(RX, WY, 2, RW, "Min. speed (slow moves stay sharp)", " px/s", 0, 3000, v => App.S.WindowMinSpeed = v);
        wSpeed.Step = 50; wSpeed.ZeroText = "Always";
        wCount = AddSlider(RX, WY, 3, RW, "Smoothness", " copies", 2, 16, v => App.S.WindowCopies = v);
        wLead = AddSlider(RX, WY, 4, RW, "Gap fix (look-ahead)", " ms", 0, 20, v => App.S.WindowLeadMs = v);

        Sync();
        App.Changed += OnAppChanged;
    }

    void OnAppChanged() { if (!IsDisposed) Sync(); }

    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Theme.DarkWindow(Handle, Theme.Bg); }
    protected override void OnFormClosed(FormClosedEventArgs e) { App.Changed -= OnAppChanged; base.OnFormClosed(e); }
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape) { Close(); return true; }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    CardInfo AddCard(int x, int y, int w, int h, string glyph, string title, string desc, Func<bool> active)
    {
        var c = new CardInfo { R = Rc(x, y, w, h), Glyph = glyph, Title = title, Desc = desc, Active = active };
        cards.Add(c); return c;
    }

    ToggleSwitch AddToggle(int x, int y, Color bg)
    {
        var t = new ToggleSwitch { Location = new Point(Theme.P(x), Theme.P(y)), BackColor = bg };
        Controls.Add(t); return t;
    }

    ToggleSwitch ToggleCard(int x, ref int y, int w, string glyph, string title, string desc, Action<bool> apply, Func<bool> active)
    {
        cards.Add(new CardInfo { R = Rc(x, y, w, 72), Glyph = glyph, Title = title, Desc = desc, Active = active });
        var t = AddToggle(x + w - 20 - 44, y + 25, Theme.Card);
        if (apply != null) t.Toggled += (s, e) => { apply(t.On); App.Commit(); };
        y += 82;
        return t;
    }

    Slider AddSlider(int cx, int cy, int row, int cw, string label, string suffix, int min, int max, Action<int> apply)
    {
        var sl = new Slider { Label = label, Suffix = suffix, Min = min, Max = max, Bounds = Rc(cx + 20, cy + 58 + row * 58, cw - 40, 52) };
        sl.ValueChanged += (s, e) =>
        {
            if (syncing) return;
            apply(sl.Value);
            App.Commit(); Invalidate(hzCard.R);
        };
        Controls.Add(sl); return sl;
    }

    void SetRefresh(int v)
    {
        App.S.ApplyRefresh(v);
        SyncSliders();
        App.Commit();
        Invalidate(hzCard.R);
    }

    void ResetDefaults()
    {
        var d = new Settings();
        d.ApplyRefresh(App.S.RefreshHz);
        d.Mode = App.S.Mode; d.Size = App.S.Size; d.Color = App.S.Color; d.Enabled = App.S.Enabled;
        App.S = d;
        App.Commit();
        Invalidate();
    }

    void Sync()
    {
        syncing = true;
        var s = App.S;
        enabledSw.On = !App.Paused;
        cursorSw.On = s.CursorBlur; windowSw.On = s.WindowBlur; fullscreenSw.On = s.PauseInFullscreen;
        startupSw.On = App.Startup;
        bool live = !App.Paused;
        cursorSw.Enabled = live; windowSw.Enabled = live; fullscreenSw.Enabled = live; detect.Enabled = live;
        SyncSliders();
        syncing = false;
        Invalidate();
    }

    void SyncSliders()
    {
        bool was = syncing; syncing = true;
        var s = App.S;
        hz.Value = s.RefreshHz; hz.Enabled = !App.Paused;
        cStrength.Value = s.Strength; cShutter.Value = s.ShutterMs; cSpeed.Value = s.MinSpeed; cCount.Value = s.Count; cLead.Value = s.LeadMs;
        wStrength.Value = s.WindowStrength; wShutter.Value = s.WindowShutterMs; wSpeed.Value = s.WindowMinSpeed; wCount.Value = s.WindowCopies; wLead.Value = s.WindowLeadMs;
        foreach (var c in new[] { cStrength, cShutter, cSpeed, cCount, cLead }) c.Enabled = !App.Paused && s.CursorBlur;
        foreach (var c in new[] { wStrength, wShutter, wSpeed, wCount, wLead }) c.Enabled = !App.Paused && s.WindowBlur;
        syncing = was;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);

        // Header
        Theme.DrawAppIcon(g, new RectangleF(Theme.P(24), Theme.P(22), Theme.P(48), Theme.P(48)));
        Theme.Draw(g, "Blurr", titleFont, Theme.Text, Theme.P(86), Theme.P(20));
        Theme.Draw(g, "Motion blur for your cursor and the windows you drag", subFont, Theme.Sub, Theme.P(88), Theme.P(51));
        string st = App.Paused ? "Paused" : "On";
        Theme.DrawRight(g, st, rowTitle, App.Paused ? Theme.Sub : Theme.Text, enabledSw.Left - Theme.P(12), enabledSw.Top + (enabledSw.Height - rowTitle.Height) / 2);

        foreach (var c in cards)
        {
            Theme.Fill(g, Theme.Card, c.R, Theme.P(8));
            Theme.Stroke(g, Theme.CardBorder, new RectangleF(c.R.X + 0.5f, c.R.Y + 0.5f, c.R.Width - 1, c.R.Height - 1), Theme.P(8), 1);
            bool active = c.Active == null || c.Active();
            Color tc = active ? Theme.Text : Theme.Dim, sc = active ? Theme.Sub : Theme.Dim;
            int gx = c.R.X + Theme.P(20), tx = c.R.X + Theme.P(56);
            if (c.R.Height <= Theme.P(80))
            {
                // single-setting row card
                Theme.DrawGlyph(g, c.Glyph, glyphFont, tc, gx, c.R.Y + (c.R.Height - glyphFont.Height) / 2 + Theme.P(1));
                Theme.Draw(g, c.Title, rowTitle, tc, tx, c.R.Y + Theme.P(15));
                Theme.Draw(g, c.Desc, rowDesc, sc, tx, c.R.Y + Theme.P(38));
            }
            else
            {
                Theme.DrawGlyph(g, c.Glyph, glyphFont, tc, gx, c.R.Y + Theme.P(19));
                Theme.Draw(g, c.Title, cardTitle, tc, tx, c.R.Y + Theme.P(15));
                string desc = c == hzCard ? HzDesc() : c.Desc;
                var lines = desc.Split('\n');
                for (int i = 0; i < lines.Length; i++)
                    Theme.Draw(g, lines[i], rowDesc, sc, tx, c.R.Y + Theme.P(39 + i * 20));
            }
        }
    }

    static string HzDesc()
    {
        return App.S.TimingMatchesRefresh() ? "Blur timing tuned for " + App.S.RefreshHz + " Hz" : "Custom timing (sliders changed)";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) foreach (var f in new[] { titleFont, subFont, cardTitle, rowTitle, rowDesc, glyphFont, smallFont }) f.Dispose();
        base.Dispose(disposing);
    }
}
