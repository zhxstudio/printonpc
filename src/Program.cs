using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;

static class Native
{
    [StructLayout(LayoutKind.Sequential)] public struct PT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct RC { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)]
    public unsafe struct ULWINFO
    {
        public int cbSize; public IntPtr hdcDst; public PT* pptDst; public PT* psize; public IntPtr hdcSrc;
        public PT* pptSrc; public int crKey; public BLEND* pblend; public int dwFlags; public RC* prcDirty;
    }
    [StructLayout(LayoutKind.Sequential)]
    public struct BMI
    {
        public int Size, W, H; public short Planes, Bits;
        public int Compression, SizeImage, Xppm, Yppm, Used, Important, Pad;
    }

    [DllImport("user32.dll", SetLastError = true)] public static extern bool UpdateLayeredWindowIndirect(IntPtr h, ref ULWINFO i);
    [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr h, int id, uint mod, uint vk);
    [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int w, int hh, uint f);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32.dll")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BMI b, uint use, out IntPtr bits, IntPtr sec, uint off);

    public static void Raise(Form f)
    {
        // HWND_TOPMOST, без активации, перемещения и изменения размера
        if (f != null && !f.IsDisposed && f.Visible)
            SetWindowPos(f.Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
    }
}

enum Brushes2 { Glass, Metal, Mercury, Board, Paint, Rainbow, Lava, Holo, Galaxy, Slime, Splat, Fire, Bubbles, Confetti, Firework, Eraser }

// Прозрачное окно с рисунком: клики всегда проходят насквозь
class Overlay : Form
{
    public Overlay(Rectangle r)
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual; Bounds = r; Text = "Fun";
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000 | 0x8; return p; }
    }
}

// Почти невидимое окно, которое ловит мышь, пока включено рисование
class Catcher : Form
{
    bool catching;
    public Catcher(Rectangle r)
    {
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual; Bounds = r; BackColor = Color.Black; Opacity = 0.01;
        Cursor = Cursors.Cross; Text = "Fun";
    }
    public bool Catching
    {
        get { return catching; }
        set { if (catching != value) { catching = value; UpdateStyles(); } }
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams p = base.CreateParams;
            p.ExStyle |= 0x80000 | 0x80 | 0x08000000 | 0x8;
            if (!catching) p.ExStyle |= 0x20;
            return p;
        }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }   // не забирать фокус у Zoom
        base.WndProc(ref m);
    }
}

class Btn : Control
{
    public bool On; public Color? Swatch; public Color Accent = Color.FromArgb(88, 120, 255);
    bool hover;
    public Btn()
    {
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Cursor = Cursors.Hand;
    }
    protected override void OnMouseEnter(EventArgs e) { hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hover = false; Invalidate(); base.OnMouseLeave(e); }
    public static GraphicsPath Round(RectangleF r, float d)
    {
        GraphicsPath p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
        PanelGlass.Under(g, this);
        RectangleF r = new RectangleF(1.5f, 1.5f, Width - 4, Height - 4);
        Color c = Swatch.HasValue ? Swatch.Value : On ? Color.FromArgb(205, Accent) : Color.FromArgb(hover ? 70 : 34, 255, 255, 255);
        using (GraphicsPath p = Round(r, Swatch.HasValue ? r.Height : Height * .62f))
        using (SolidBrush b = new SolidBrush(c))
        {
            g.FillPath(b, p);
            if (!Swatch.HasValue)
                using (LinearGradientBrush lb = new LinearGradientBrush(new RectangleF(0, 0, Width, Height), Color.FromArgb(130, 255, 255, 255), Color.FromArgb(25, 255, 255, 255), 70f))
                using (Pen rim = new Pen(lb, 1.2f)) g.DrawPath(rim, p);
            if (Swatch.HasValue && (On || hover))
                using (Pen pen = new Pen(On ? Color.White : Color.Gray, Math.Max(2f, Height / 11f))) g.DrawPath(pen, p);
        }
        if (!Swatch.HasValue)
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Color.White,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
    }
}

class SizeBar : Control
{
    public int Value = 14; public const int Min = 3, Max = 60;
    public event EventHandler Changed;
    public SizeBar()
    {
        SetStyle(ControlStyles.Selectable, false);
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
        Cursor = Cursors.Hand;
    }
    public void Set(int v)
    {
        Value = Math.Max(Min, Math.Min(Max, v)); Invalidate();
        if (Changed != null) Changed(this, EventArgs.Empty);
    }
    void FromX(int x) { float p = Height / 2f; Set((int)Math.Round(Min + (x - p) / (Width - 2 * p) * (Max - Min))); }
    protected override void OnMouseDown(MouseEventArgs e) { FromX(e.X); }
    protected override void OnMouseMove(MouseEventArgs e) { if (e.Button == MouseButtons.Left) FromX(e.X); }
    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; PanelGlass.Under(g, this);
        float p = Height / 2f, x = p + (Width - 2 * p) * (Value - Min) / (float)(Max - Min), k = Height * .32f;
        using (Pen a = new Pen(Color.FromArgb(80, 255, 255, 255), Height * .18f))
        using (Pen b = new Pen(Color.FromArgb(88, 120, 255), Height * .18f))
        {
            g.DrawLine(a, p, p, Width - p, p); g.DrawLine(b, p, p, x, p);
        }
        g.FillEllipse(Brushes.White, x - k, p - k, 2 * k, 2 * k);
    }
}

class Panel2 : Form
{
    readonly float S;
    readonly Catcher catcher; readonly Overlay overlay; readonly Canvas canvas;
    readonly Rectangle area;
    readonly System.Windows.Forms.Timer timer = new System.Windows.Forms.Timer();
    readonly System.Diagnostics.Stopwatch clock = System.Diagnostics.Stopwatch.StartNew();
    readonly NotifyIcon tray = new NotifyIcon();
    readonly ToolTip tip = new ToolTip();
    readonly Random rnd = new Random();
    readonly List<Btn> brushBtns = new List<Btn>(), colorBtns = new List<Btn>();
    readonly List<KeyValuePair<Control, string>> labels = new List<KeyValuePair<Control, string>>(), hints = new List<KeyValuePair<Control, string>>();
    readonly Btn langBtn, drawBtn, dripBtn, snowBtn; Backdrop back; int shotTick; readonly SizeBar sizeBar; readonly Label sizeLbl;

    Brushes2 brush = Brushes2.Glass; int color = 0xD8DEEA; bool dripping = true, everything = true;
    bool down, erasing; float lx, ly, lr, travel, hue; double lastT; int raiseTick;
    Point dragFrom; bool dragging;

    int P(float v) { return (int)Math.Round(v * S); }

    public Panel2(Catcher c, Overlay o, Canvas cv, Rectangle a, float s)
    {
        catcher = c; overlay = o; canvas = cv; area = a; S = s;
        FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; AutoScaleMode = AutoScaleMode.None;
        StartPosition = FormStartPosition.Manual; BackColor = Color.FromArgb(28, 29, 37); ForeColor = Color.White;
        DoubleBuffered = true; Text = "Fun"; Font = new Font("Segoe UI", 13 * S, GraphicsUnit.Pixel);
        const int W = 236; int y = 8;

        Label title = new Label();
        title.Text = "Fun"; Hint(title, "Тяни, чтобы передвинуть"); title.ForeColor = Color.White; title.BackColor = Color.Transparent;
        title.SetBounds(P(10), P(y), P(112), P(26)); title.TextAlign = ContentAlignment.MiddleLeft;
        title.Cursor = Cursors.SizeAll; Controls.Add(title);
        MouseEventHandler md = delegate(object q, MouseEventArgs e) { dragging = e.Button == MouseButtons.Left; dragFrom = Cursor.Position; };
        MouseEventHandler mm = delegate
        {
            if (!dragging) return;
            Point n = Cursor.Position; Location = new Point(Left + n.X - dragFrom.X, Top + n.Y - dragFrom.Y); dragFrom = n; Reglass();
        };
        MouseEventHandler mu = delegate { if (dragging && back != null) back.Request(); dragging = false; };
        title.MouseDown += md; title.MouseMove += mm; title.MouseUp += mu;
        MouseDown += md; MouseMove += mm; MouseUp += mu;

        langBtn = Add("", W - 110, y, 34, 26, "Switch to English", delegate { L.En = !L.En; L.Put("English", L.En ? 1 : 0); Relabel(); });
        Add("–", W - 70, y, 28, 26, "Спрятать панель (вернуть: значок возле часов)", delegate { SetDraw(false); Hide(); });
        Btn x = Add("✕", W - 38, y, 28, 26, "Выйти (Ctrl+Alt+Q)", delegate { Quit(); });
        x.Accent = Color.FromArgb(200, 60, 70); x.On = true;
        y += 34;

        drawBtn = Add("", 10, y, W - 20, 36, "Ctrl+Alt+D", delegate { SetDraw(!catcher.Catching); });
        drawBtn.Accent = Color.FromArgb(40, 165, 95);
        y += 42;

        string[] names = { "Стекло", "Металл", "Ртуть", "Доска", "Краска", "Радуга", "Лава", "Голограм", "Галактика", "Слизь", "Клякса", "Огонь", "Пузыри", "Конфетти", "Салют", "Ластик" };
        for (int i = 0; i < names.Length; i++)
        {
            Brushes2 b = (Brushes2)i;
            Btn bt = Add(names[i], 10 + (i % 3) * 73, y + (i / 3) * 32, i == 15 ? 216 : 70, 30, i == 3 ? "Тяни мышкой: ртуть будет отскакивать" : null, delegate { brush = b; back.Request(); Sync(); SetDraw(true); });
            brushBtns.Add(bt);
        }
        dripBtn = Add("Стекает", 10, y + 194, 106, 30, "Включить или выключить подтёки", delegate { dripping = !dripping; Sync(); });
        dripBtn.Accent = Color.FromArgb(40, 165, 95);
        snowBtn = Add("Снег", 120, y + 194, 106, 30, "Снегопад на весь экран", delegate { canvas.Snowing = !canvas.Snowing; Sync(); });
        snowBtn.Accent = Color.FromArgb(70, 150, 230);
        y += 232;

        int[] cols = { 0xD8DEEA, 0xF2B632, 0xE8763A, 0xEB2F3F, 0xFF5FB0, 0x9A4DFF, 0x2F6BFF, 0x22C4E8, 0x2DC653, 0xB6E51E, 0xFFFFFF, 0x202028 };
        for (int i = 0; i < cols.Length; i++)
        {
            int cc = cols[i];
            Btn bt = Add("", 11 + (i % 6) * 36, y + (i / 6) * 32, 34, 30, null, delegate
            {
                color = cc;
                if (brush == Brushes2.Rainbow || brush == Brushes2.Eraser || brush == Brushes2.Lava || brush == Brushes2.Holo || brush == Brushes2.Galaxy) brush = Brushes2.Paint;
                Sync();
            });
            bt.Swatch = Color.FromArgb(255, Color.FromArgb(cc)); bt.Tag = cc; colorBtns.Add(bt);
        }
        y += 68;

        sizeLbl = new Label(); sizeLbl.BackColor = Color.Transparent; sizeLbl.SetBounds(P(10), P(y), P(62), P(24)); sizeLbl.TextAlign = ContentAlignment.MiddleLeft;
        Controls.Add(sizeLbl);
        sizeBar = new SizeBar(); sizeBar.SetBounds(P(72), P(y), P(W - 82), P(24)); Controls.Add(sizeBar);
        sizeBar.Changed += delegate { sizeLbl.Text = L.T("Размер ") + sizeBar.Value; };
        sizeBar.Set(L.Get("Size", 16));
        y += 30;

        Add("Отменить", 10, y, 106, 30, "Ctrl+Alt+Z", delegate { Undo(); });
        Add("Стереть всё", 120, y, 106, 30, "Ctrl+Alt+C", delegate { Wipe(); });
        y += 36;

        Label help = new Label(); help.ForeColor = Color.FromArgb(215, 220, 235); help.BackColor = Color.Transparent;
        help.Font = new Font("Segoe UI", 11 * S, GraphicsUnit.Pixel);
        labels.Add(new KeyValuePair<Control, string>(help, "Ctrl+Alt+D рисовать вкл/выкл\nCtrl+Alt+Z отменить\nCtrl+Alt+C стереть, +Q выйти\nCtrl+Alt+H спрятать всё\nПравая кнопка: ластик, колесо: размер"));
        help.SetBounds(P(10), P(y), P(W - 14), P(82)); Controls.Add(help);
        y += 88;

        ClientSize = new Size(P(W), P(y));
        using (GraphicsPath shape = Btn.Round(new RectangleF(0, 0, ClientSize.Width, ClientSize.Height), 40 * S)) Region = new Region(shape);
        Rectangle wa = Screen.PrimaryScreen.WorkingArea;
        Location = new Point(wa.Right - Width - P(16), wa.Top + Math.Max(0, Math.Min(P(40), wa.Height - Height)));
        Point was = new Point(L.Get("X", int.MinValue), L.Get("Y", int.MinValue));       // там, где панель стояла в прошлый раз
        foreach (Screen sc in Screen.AllScreens) if (sc.WorkingArea.Contains(was.X + P(60), was.Y + P(20))) Location = was;
        int sb = L.Get("Brush", 0); if (sb >= 0 && sb <= (int)Brushes2.Eraser) brush = (Brushes2)sb;
        color = L.Get("Color", color); dripping = L.Get("Drips", 1) == 1;

        catcher.MouseDown += CanvasDown; catcher.MouseMove += CanvasMove;
        catcher.MouseUp += delegate
        {
            if (down && !erasing && brush == Brushes2.Board) canvas.AddBoard(bx, by, lx, ly, BoardHalf);
            down = false;
        };
        catcher.MouseWheel += delegate(object q, MouseEventArgs e) { sizeBar.Set(sizeBar.Value + Math.Sign(e.Delta) * 2); };

        using (Bitmap bmp = new Bitmap(32, 32))
        {
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.FillEllipse(Brushes.DeepPink, 2, 1, 28, 18);
                g.FillRectangle(Brushes.DeepPink, 6, 10, 5, 18); g.FillRectangle(Brushes.DeepPink, 15, 10, 5, 12); g.FillRectangle(Brushes.DeepPink, 23, 10, 4, 15);
                g.FillEllipse(Brushes.White, 8, 4, 8, 5);
            }
            tray.Icon = Icon.FromHandle(bmp.GetHicon());
        }
        
        ContextMenuStrip menu = new ContextMenuStrip();
        menu.Items.Add("Показать панель", null, delegate { ShowAll(true); });
        menu.Items.Add("Спрятать всё", null, delegate { ShowAll(false); });
        menu.Items.Add("Стереть всё", null, delegate { Wipe(); });
        menu.Items.Add("Выйти", null, delegate { Quit(); });
        foreach (ToolStripItem it in menu.Items) it.Tag = it.Text;
        tray.ContextMenuStrip = menu;
        tray.MouseClick += delegate(object q, MouseEventArgs e) { if (e.Button == MouseButtons.Left) ShowAll(true); };
        tray.Visible = true;

        Relabel();
        timer.Interval = 15; timer.Tick += Tick;
    }

    void Reglass()
    {
        if (back == null || back.Shot == null) return;
        PanelGlass.Build(back.Shot, area.Width, area.Height, Left - area.X, Top - area.Y, ClientSize.Width, ClientSize.Height, S);
        Invalidate(true);
    }
    protected override void OnPaintBackground(PaintEventArgs e)
    {
        if (PanelGlass.Current == null) base.OnPaintBackground(e);
        else e.Graphics.DrawImage(PanelGlass.Current, new Rectangle(0, 0, PanelGlass.Current.Width, PanelGlass.Current.Height));
    }

    public void Start()
    {
        canvas.Floor = Screen.PrimaryScreen.WorkingArea.Bottom - area.Y;     // пол: верх панели задач
        back = new Backdrop(area, overlay.Handle, Handle); back.Request();
        canvas.MarkAll(); canvas.Present(overlay.Handle, area.X, area.Y);
        uint[] keys = { 'D', 'C', 'H', 'Q', 'Z' };
        for (int i = 0; i < keys.Length; i++) Native.RegisterHotKey(Handle, i + 1, 0x4003, keys[i]);
        timer.Start();
    }

    void Hint(Control c, string ru) { hints.Add(new KeyValuePair<Control, string>(c, ru)); }

    void Relabel()
    {
        foreach (KeyValuePair<Control, string> p in labels) { p.Key.Text = L.T(p.Value); p.Key.Invalidate(); }
        foreach (KeyValuePair<Control, string> p in hints) tip.SetToolTip(p.Key, L.T(p.Value));
        foreach (ToolStripItem it in tray.ContextMenuStrip.Items) it.Text = L.T((string)it.Tag);
        tray.Text = L.T("Fun: рисование на экране");
        langBtn.Text = L.En ? "EN" : "RU"; langBtn.Invalidate(); sizeBar.Set(sizeBar.Value);
        Sync();
    }

    void Undo() { down = false; canvas.Undo(); }
    void Wipe() { down = false; canvas.Remember(); canvas.Clear(); }

    void SaveSettings()
    {
        L.Put("Brush", (int)brush); L.Put("Color", color); L.Put("Size", sizeBar.Value); L.Put("Drips", dripping ? 1 : 0);
        L.Put("X", Left); L.Put("Y", Top);
    }

    Btn Add(string text, int x, int y, int w, int h, string hint, EventHandler click)
    {
        Btn b = new Btn(); if (text != "") labels.Add(new KeyValuePair<Control, string>(b, text)); b.SetBounds(P(x), P(y), P(w), P(h)); b.Click += click;
        Controls.Add(b); if (hint != null) Hint(b, hint);
        return b;
    }

    void Sync()
    {
        drawBtn.On = catcher.Catching; drawBtn.Text = L.T(catcher.Catching ? "Рисование включено" : "Начать рисовать"); drawBtn.Invalidate();
        for (int i = 0; i < brushBtns.Count; i++) { brushBtns[i].On = (int)brush == i; brushBtns[i].Invalidate(); }
        foreach (Btn b in colorBtns) { b.On = (int)b.Tag == color; b.Invalidate(); }
        dripBtn.On = dripping; dripBtn.Invalidate(); snowBtn.On = canvas.Snowing; snowBtn.Invalidate();
    }

    void SetDraw(bool on)
    {
        down = false;
        if (on && !everything) ShowAll(true);
        catcher.Catching = on; Sync();
    }

    void ShowAll(bool show)
    {
        everything = show;
        if (!show) { SetDraw(false); }
        overlay.Visible = show; Visible = show;
        if (show) { canvas.MarkAll(); if (back != null) back.Request(); }
    }

    void Quit()
    {
        SaveSettings(); timer.Stop(); tray.Visible = false; tray.Dispose();
        for (int i = 1; i <= 5; i++) Native.UnregisterHotKey(Handle, i);
        Application.Exit();
    }

    // ---- рисование ----
    static int Hsv(float h)
    {
        h = (h % 360 + 360) % 360 / 60; float f = h - (int)h; int u = (int)(255 * f), d = 255 - u;
        switch ((int)h)
        {
            case 0: return 0xFF0000 | (u << 8);
            case 1: return (d << 16) | 0xFF00;
            case 2: return 0xFF00 | u;
            case 3: return (d << 8) | 0xFF;
            case 4: return (u << 16) | 0xFF;
            default: return 0xFF0000 | d;
        }
    }
    int Ink { get { return brush == Brushes2.Rainbow ? Hsv(hue) : color; } }
    int Material
    {
        get
        {
            switch (brush)
            {
                case Brushes2.Glass: return Mat.Glass; case Brushes2.Metal: return Mat.Metal; case Brushes2.Lava: return Mat.Lava;
                case Brushes2.Holo: return Mat.Holo; case Brushes2.Slime: return Mat.Slime; case Brushes2.Galaxy: return Mat.Galaxy;
                default: return Mat.Paint;
            }
        }
    }
    bool Flying { get { return brush == Brushes2.Mercury || brush >= Brushes2.Fire && brush <= Brushes2.Firework; } }

    // Огонь, пузыри и конфетти: летят, а не ложатся на холст
    void Emit(float x, float y, bool click)
    {
        switch (brush)
        {
            case Brushes2.Mercury: canvas.AddMercury(x, y, R, color, click ? 5 : 1); break;
            case Brushes2.Fire: canvas.AddFire(x, y, R); break;
            case Brushes2.Bubbles: canvas.AddBubble(x, y, R); break;
            case Brushes2.Confetti: canvas.AddConfetti(x, y, click ? 45 : 3); break;
            case Brushes2.Firework: if (click) canvas.AddRocket(x, y, R, color); break;
        }
    }
    float R { get { return sizeBar.Value * S; } }

    float bx, by;       // откуда начали тянуть доску
    float BoardHalf { get { return Math.Max(7 * S, R * .55f); } }

    void CanvasDown(object q, MouseEventArgs e)
    {
        if (!catcher.Catching) return;
        if (e.Button != MouseButtons.Left && e.Button != MouseButtons.Right) return;
        erasing = e.Button == MouseButtons.Right || brush == Brushes2.Eraser;
        lx = e.X; ly = e.Y; lr = R; travel = 0;
        if (erasing || !Flying) canvas.Remember();
        if (!erasing && brush == Brushes2.Splat) { Splat(e.X, e.Y); down = false; return; }
        down = true;
        if (!erasing && brush == Brushes2.Board) { bx = lx; by = ly; return; }
        if (!erasing && Flying) { Emit(e.X, e.Y, true); return; }
        if (!erasing && (brush == Brushes2.Glass || brush == Brushes2.Slime)) back.Request();
        Dab(e.X, e.Y);
    }

    void CanvasMove(object q, MouseEventArgs e) { if (down) Dab(e.X, e.Y); }

    void Dab(float x, float y)
    {
        float dist = (float)Math.Sqrt((x - lx) * (x - lx) + (y - ly) * (y - ly));
        if (!erasing && brush == Brushes2.Board) { lx = x; ly = y; return; }
        if (!erasing && Flying)
        {
            travel += dist; float gap = Math.Max(9, R * .8f);
            if (travel > gap) { travel = 0; Emit(x, y, false); }
            lx = x; ly = y; return;
        }
        if (erasing)
        {
            float er = R * 1.6f;
            canvas.EraseDrips(x, y, er);
            canvas.Stroke(lx, ly, er, x, y, er, 0, 0, true);
        }
        else
        {
            hue += dist * .6f;
            float want = R * (1.1f - Math.Min(.45f, dist / (260 * S)));   // быстро ведёшь: линия тоньше
            float r = lr + (want - lr) * .3f;
            canvas.Stroke(lx, ly, lr, x, y, r, Ink, Material, false);
            lr = r; travel += dist;
            if (dripping && travel > R * 2.5f)
            {
                travel = 0;
                if (rnd.NextDouble() < .6) canvas.AddDrip(x, y, r, Ink, Material);
            }
        }
        lx = x; ly = y;
    }

    void Splat(float x, float y)
    {
        float r = R * 1.6f;
        canvas.Stroke(x, y, r, x, y, r, color, 0, false);
        for (int i = 0; i < 16; i++)
        {
            double a = rnd.NextDouble() * Math.PI * 2;
            float d = r * (.8f + (float)rnd.NextDouble() * 2.2f);
            float ex = x + (float)Math.Cos(a) * d, ey = y + (float)Math.Sin(a) * d, er = r * (.08f + (float)rnd.NextDouble() * .22f);
            if (i % 2 == 0) canvas.Stroke(x, y, r * .4f, ex, ey, er, color, 0, false);
            else canvas.Stroke(ex, ey, er, ex, ey, er, color, 0, false);
            if (dripping && i % 3 == 0) canvas.AddDrip(ex, ey, Math.Max(er * 2, r * .3f), color, 0);
        }
        if (dripping) for (int i = -1; i <= 1; i++) canvas.AddDrip(x + i * r * .5f, y + r * .5f, r * .6f, color, 0);
    }

    void Tick(object q, EventArgs e)
    {
        double now = clock.Elapsed.TotalSeconds; float f = (float)Math.Min(3, (now - lastT) * 60); lastT = now;
        if (Program.Wake.WaitOne(0)) ShowAll(true);
        if (!everything) return;
        if (back.TakeFresh()) { canvas.Back = back.Shot; canvas.BackChanged(); if (Visible) Reglass(); }
        if (++shotTick >= 240) { shotTick = 0; if (canvas.HasGlass) back.Request(); }      // под стеклом экран меняется, обновляем раз в 4 секунды
        if (down && !erasing && Flying && brush != Brushes2.Firework && rnd.NextDouble() < .12 * f) Emit(lx, ly, false);
        canvas.Preview = down && !erasing && brush == Brushes2.Board;
        if (canvas.Preview) { canvas.PX0 = bx; canvas.PY0 = by; canvas.PX1 = lx; canvas.PY1 = ly; canvas.PHalf = BoardHalf; }
        if (down && !erasing && !Flying && brush != Brushes2.Board && dripping && rnd.NextDouble() < .05 * f) canvas.AddDrip(lx, ly, lr, Ink, Material);
        Point mp = Cursor.Position; canvas.MouseX = mp.X - area.X; canvas.MouseY = mp.Y - area.Y;
        canvas.Step(f);
        canvas.Present(overlay.Handle, area.X, area.Y);
        if (++raiseTick >= 120)     // Zoom тоже любит быть сверху, поэтому иногда поднимаемся
        {
            raiseTick = 0;
            Native.Raise(catcher); Native.Raise(overlay); Native.Raise(this);
        }
    }

    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams
    {
        get { CreateParams p = base.CreateParams; p.ExStyle |= 0x80 | 0x08000000 | 0x8; return p; }
    }
    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x21) { m.Result = new IntPtr(3); return; }
        if (m.Msg == 0x312)
        {
            switch (m.WParam.ToInt32())
            {
                case 1: SetDraw(!catcher.Catching); break;
                case 2: Wipe(); break;
                case 3: ShowAll(!everything); break;
                case 4: Quit(); break;
                case 5: Undo(); break;
            }
            return;
        }
        base.WndProc(ref m);
    }
}

static class Program
{
    public static EventWaitHandle Wake;

    [STAThread]
    static void Main()
    {
        bool first;
        using (Mutex m = new Mutex(true, "FunScreenDraw_single", out first))
        {
            Wake = new EventWaitHandle(false, EventResetMode.AutoReset, "FunScreenDraw_show");
            if (!first) { Wake.Set(); return; }      // уже запущен: пусть открытая копия покажет панель, без звука
            L.Load(); Native.SetProcessDPIAware();
            Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
            float s; using (Graphics g = Graphics.FromHwnd(IntPtr.Zero)) s = g.DpiX / 96f;
            Rectangle area = SystemInformation.VirtualScreen;
            Catcher c = new Catcher(area); Overlay o = new Overlay(area);
            Panel2 p = new Panel2(c, o, new Canvas(area.Width, area.Height), area, s);
            c.Show(); o.Show(c); p.Show(o);
            p.Start();
            Application.Run();
            GC.KeepAlive(p);
        }
    }
}
