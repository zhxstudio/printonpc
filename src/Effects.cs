using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;

static class Mat { public const int Paint = 0, Metal = 1, Glass = 2, Lava = 3, Holo = 4, Slime = 5, Galaxy = 6, Board = 7; }

// Снимок экрана под рисунком: его преломляет стекло. Остаётся только в памяти, никуда не сохраняется.
unsafe class Backdrop
{
    [DllImport("user32.dll")] static extern bool SetWindowDisplayAffinity(IntPtr h, uint a);
    [DllImport("dwmapi.dll")] static extern int DwmFlush();
    [DllImport("gdi32.dll")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint op);

    readonly int X, Y, W, H; readonly IntPtr[] own; readonly IntPtr dc, bits; readonly int[][] buf = new int[2][];
    int busy, turn; volatile int[] shot; volatile bool fresh;

    public Backdrop(System.Drawing.Rectangle r, params IntPtr[] windows)
    {
        X = r.X; Y = r.Y; W = r.Width; H = r.Height; own = windows;
        Native.BMI b = new Native.BMI(); b.Size = 40; b.W = W; b.H = -H; b.Planes = 1; b.Bits = 32;
        dc = Native.CreateCompatibleDC(IntPtr.Zero);
        IntPtr bmp = Native.CreateDIBSection(dc, ref b, 0, out bits, IntPtr.Zero, 0);
        if (bmp != IntPtr.Zero) Native.SelectObject(dc, bmp);
        buf[0] = new int[W * H]; buf[1] = new int[W * H];
    }
    public int[] Shot { get { return shot; } }
    public bool TakeFresh() { bool f = fresh; fresh = false; return f; }

    public void Request()
    {
        if (bits == IntPtr.Zero || Interlocked.Exchange(ref busy, 1) == 1) return;
        ThreadPool.QueueUserWorkItem(delegate { try { Grab(); } catch (Exception) { } finally { busy = 0; } });
    }

    void Grab()
    {
        // На пару кадров убираем из снимка свои окна, иначе стекло преломляло бы само себя. Потом сразу возвращаем.
        bool ok = true;
        try
        {
            foreach (IntPtr h in own) ok &= SetWindowDisplayAffinity(h, 0x11);
            if (!ok && shot != null) return;
            DwmFlush(); DwmFlush();
            IntPtr s = Native.GetDC(IntPtr.Zero);
            bool got = BitBlt(dc, 0, 0, W, H, s, X, Y, 0x00CC0020);
            Native.ReleaseDC(IntPtr.Zero, s);
            if (!got) return;
        }
        finally { foreach (IntPtr h in own) SetWindowDisplayAffinity(h, 0); }
        int[] to = buf[turn]; turn ^= 1;
        Marshal.Copy(bits, to, 0, to.Length);
        shot = to; fresh = true;
    }
}

class Bit
{
    public int Kind, Color, L, T, R, B; public float X, Y, VX, VY, Life, Max, Size, A, Spin;
    public const int Fire = 0, Spark = 1, Confetti = 2, Bubble = 3, Snow = 4, Rocket = 5;
}
class Flame { public float X, Y, R, Life; }

unsafe partial class Canvas
{
    public int[] Back; public bool Snowing;
    readonly bool[] glassy; int glassTiles;
    readonly List<Bit> bits2 = new List<Bit>(); readonly List<Flame> flames = new List<Flame>();
    static readonly float[] noise = MakeNoise();

    public bool HasGlass { get { return glassTiles > 0; } }
    public void BackChanged() { for (int i = 0; i < glassy.Length; i++) if (glassy[i]) dirty[i] = true; }

    static float[] MakeNoise()
    {
        Random r = new Random(7); float[] n = new float[65536];
        for (int i = 0; i < n.Length; i++) n[i] = (float)r.NextDouble();
        return n;
    }
    static float Cell(int x, int y) { return noise[(y & 255) << 8 | (x & 255)]; }
    static float Noise(float x, float y)
    {
        int ix = (int)Math.Floor(x), iy = (int)Math.Floor(y); float fx = x - ix, fy = y - iy;
        fx = fx * fx * (3 - 2 * fx); fy = fy * fy * (3 - 2 * fy);
        return Mix(Mix(Cell(ix, iy), Cell(ix + 1, iy), fx), Mix(Cell(ix, iy + 1), Cell(ix + 1, iy + 1), fx), fy);
    }
    static float Cos01(float v) { return .5f + .5f * (float)Math.Cos(6.2832f * v); }

    float Peek(float x, float y, int shift)
    {
        int ix = (int)(x + .5f), iy = (int)(y + .5f);
        if (ix < 0) ix = 0; else if (ix >= W) ix = W - 1;
        if (iy < 0) iy = 0; else if (iy >= H) iy = H - 1;
        return ((Back[iy * W + ix] >> shift) & 255) / 255f;
    }

    // n: отражение в таблице студии, f: насколько поверхность повёрнута боком
    void Special(int mat, int x, int y, int i, int n, float nx, float ny, float nz, float f, float dif, float wob,
                 float cr, float cg, float cb, ref float a, out float r, out float g, out float b)
    {
        float lm = lamp[n], h = hgt[i];
        if (mat == Mat.Board) { r = cr * dif * 1.1f + lm * .1f; g = cg * dif * 1.1f + lm * .1f; b = cb * dif * 1.1f + lm * .1f; return; }
        if (mat == Mat.Glass || mat == Mat.Slime)
        {
            float k = 4 + Math.Min(44, h) * .95f, side = 1 - nz;
            if (Back != null)
            {
                // линза: луч уходит к середине, красный и синий преломляются по-разному
                r = Peek(x - nx * k * .88f, y - ny * k * .88f, 16);
                g = Peek(x - nx * k, y - ny * k, 8);
                b = Peek(x - nx * k * 1.12f, y - ny * k * 1.12f, 0);
            }
            else { r = g = b = .85f; a *= .35f; }
            if (mat == Mat.Glass)
            {
                float rim = side * side * (.12f + .75f * Math.Abs(nx * .55f + ny * .83f));     // светятся два противоположных края
                r = r * (.86f + .12f * cr) + cr * .05f + rim + lm * .75f + envR[n] * f * .2f;
                g = g * (.86f + .12f * cg) + cg * .05f + rim + lm * .75f + envG[n] * f * .2f;
                b = b * (.86f + .12f * cb) + cb * .05f + rim + lm * .75f + envB[n] * f * .2f;
                return;
            }
            float glow = .45f + .3f * side;
            r = Mix(r * (.25f + .75f * cr), cr * dif, glow); g = Mix(g * (.25f + .75f * cg), cg * dif, glow); b = Mix(b * (.25f + .75f * cb), cb * dif, glow);
            int bx = x / 22, by = y / 22; float q = Cell(bx + 31, by + 17);
            if (q > .55f)       // пузырьки воздуха внутри
            {
                float rad = 2 + q * 4, ox = x - bx * 22 - 11 - (Cell(by, bx) - .5f) * 8, oy = y - by * 22 - 11 - (Cell(bx, by + 90) - .5f) * 8;
                float d = (float)Math.Sqrt(ox * ox + oy * oy) / rad;
                if (d < 1) { float s = d * d * .22f + (ox < 0 && oy < 0 && d > .3f && d < .7f ? .35f : 0); r += s; g += s; b += s; }
            }
            r += lm * .7f; g += lm * .7f; b += lm * .7f;
            return;
        }
        if (mat == Mat.Lava)
        {
            float u = x * .022f, v = y * .022f - time * .1f;
            float w = Noise(u + time * .12f, v), z = Noise(u * 2.1f + w * 2.2f, v * 2.1f - w * 1.8f + time * .15f) * .7f + Noise(u * 5.3f, v * 5.3f + w) * .3f;
            float crack = 1 - Math.Abs(2 * z - 1); crack *= crack; crack *= crack;
            float heat = Math.Min(1.3f, crack * 1.25f + Smooth(.55f, .85f, w) * .55f);
            float crust = (.05f + .13f * z) * dif * (1 - Math.Min(1, heat));
            r = crust * 1.2f + heat * 1.35f + lm * .1f; g = crust + heat * heat * .72f + lm * .1f; b = crust + heat * heat * heat * heat * .3f + lm * .1f;
            return;
        }
        if (mat == Mat.Holo)
        {
            // тонкая плёнка: цвет зависит от угла и толщины
            float p = nz * 1.25f + h * .028f + (x + y) * .0035f + wob * 1.8f + time * .12f, e = .5f + .5f * Math.Min(1.3f, envG[n]);
            r = Cos01(p) * e * .75f + e * .25f + lm * .6f; g = Cos01(p + .33f) * e * .75f + e * .25f + lm * .6f; b = Cos01(p + .67f) * e * .75f + e * .25f + lm * .6f;
            return;
        }
        // Галактика
        {
            float u = x * .012f + time * .03f, v = y * .012f, w = Noise(u, v), z = Noise(u * 2.4f + w * 2, v * 2.4f - time * .05f), c = Smooth(.35f, .95f, z), t = Smooth(.45f, .9f, w);
            r = .03f + c * .5f + t * .16f; g = .02f + c * .12f + t * .2f; b = .1f + c * .58f + t * .5f;
            int sx = x / 9, sy = y / 9; float s = Cell(sx + 7, sy + 99);
            if (s > .72f)
            {
                float ox = x - sx * 9 - 4.5f - (Cell(sy, sx + 5) - .5f) * 4, oy = y - sy * 9 - 4.5f - (Cell(sx + 60, sy) - .5f) * 4;
                float d = 1 - (ox * ox + oy * oy) / (1 + (s - .72f) * 14);
                if (d > 0) { d *= .6f + .5f * (float)Math.Sin(time * 2.5f + s * 200); r += d; g += d; b += d * 1.1f; }
            }
            float edge = (1 - nz) * (1 - nz) * .35f;
            r += lm * .35f + edge * .6f; g += lm * .35f + edge * .4f; b += lm * .35f + edge;
        }
    }

    // ---------- частицы ----------
    float Rnd(float a, float b) { return a + (float)rnd.NextDouble() * (b - a); }
    Bit Throw(int kind, float x, float y, float vx, float vy, float life, float size, int color)
    {
        Bit p = new Bit(); p.Kind = kind; p.X = x; p.Y = y; p.VX = vx; p.VY = vy; p.Life = p.Max = life; p.Size = size; p.Color = color;
        p.A = Rnd(0, 6.28f); p.Spin = Rnd(-.2f, .2f);
        if (bits2.Count < 1400) bits2.Add(p);
        return p;
    }
    static readonly int[] Party = { 0xFF3B5C, 0xFFC93B, 0x3BE07A, 0x3BA8FF, 0xB45CFF, 0xFF8A3B };
    public void AddFire(float x, float y, float r)
    {
        if (flames.Count >= 110) flames.RemoveAt(0);
        Flame f = new Flame(); f.X = x; f.Y = y; f.R = r; f.Life = 260; flames.Add(f);
    }
    public void AddBubble(float x, float y, float r) { Throw(Bit.Bubble, x + Rnd(-r, r), y, Rnd(-.5f, .5f), Rnd(-2.2f, -.9f), Rnd(150, 420), r * Rnd(.5f, 1.5f) + 4, 0); }
    public void AddConfetti(float x, float y, int count)
    {
        for (int i = 0; i < count; i++) Throw(Bit.Confetti, x, y, Rnd(-6, 6), Rnd(-11, -2), Rnd(140, 260), Rnd(4, 8), Party[rnd.Next(Party.Length)]);
    }
    public void AddRocket(float x, float y, float size, int color)
    {
        float t = 48; Bit p = Throw(Bit.Rocket, x + Rnd(-60, 60), H, 0, 0, t, size, color);
        p.VX = (x - p.X) / t; p.VY = (y - H) / t;
    }

    static void Hold(ref int v, int max) { if (v < 0) v = 0; else if (v > max) v = max; }
    void Touch(int l, int t, int r, int b)
    {
        if (l >= r || t >= b) return;
        for (int y = t / TS; y <= (b - 1) / TS; y++) for (int x = l / TS; x <= (r - 1) / TS; x++) dirty[y * tw + x] = true;
    }

    void MoveBits(float f)
    {
        for (int i = flames.Count - 1; i >= 0; i--)
        {
            Flame q = flames[i]; q.Life -= f; if (q.Life <= 0) { flames.RemoveAt(i); continue; }
            if (rnd.NextDouble() < .42 * f) Throw(Bit.Fire, q.X + Rnd(-.5f, .5f) * q.R, q.Y, Rnd(-.4f, .4f), Rnd(-3.2f, -1.4f), Rnd(26, 52), q.R * Rnd(.6f, 1.15f) * Math.Min(1, .3f + q.Life / 120) + 2, 0);
            if (rnd.NextDouble() < .012 * f) Throw(Bit.Spark, q.X, q.Y - q.R, Rnd(-1.5f, 1.5f), Rnd(-5, -2), Rnd(25, 55), 1.3f, 0xFFB040);
        }
        if (Snowing && rnd.NextDouble() < W / 1920.0 * .8 * f) Throw(Bit.Snow, Rnd(-20, W + 20), -8, Rnd(-.4f, .4f), Rnd(1, 2.8f), 2000, Rnd(1.8f, 5), 0);

        for (int i = bits2.Count - 1; i >= 0; i--)
        {
            Bit p = bits2[i]; Touch(p.L, p.T, p.R, p.B);
            p.Life -= f; p.A += p.Spin * f;
            switch (p.Kind)
            {
                case Bit.Fire: p.VX += Rnd(-.12f, .12f) * f; break;
                case Bit.Spark: p.VY += .055f * f; p.VX *= .975f; p.VY *= .975f; break;
                case Bit.Confetti: p.VX *= .97f; p.VY += (2.2f - p.VY) * .035f * f; p.VX += (float)Math.Sin(p.A) * .06f; break;
                case Bit.Bubble: p.VX += (float)Math.Sin(p.Life * .05f + p.A) * .02f * f; p.VX *= .985f; break;
                case Bit.Snow: p.VX += (float)Math.Sin(p.Life * .02f + p.Size) * .01f * f; break;
            }
            p.X += p.VX * f; p.Y += p.VY * f;
            bool dead = p.Life <= 0 || p.Y > H + 30 || p.Y < -80;
            if (dead)
            {
                bits2.RemoveAt(i);
                if (p.Kind == Bit.Rocket)
                {
                    int c2 = Party[rnd.Next(Party.Length)]; float pow = 3 + p.Size * .13f;
                    for (int k = 0; k < 110; k++)
                    {
                        float a = Rnd(0, 6.283f), v = pow * (k % 3 == 0 ? .5f : 1) * Rnd(.85f, 1.1f);
                        Throw(Bit.Spark, p.X, p.Y, (float)Math.Cos(a) * v, (float)Math.Sin(a) * v, Rnd(45, 95), 2.4f, k % 3 == 0 ? c2 : p.Color);
                    }
                }
                else if (p.Kind == Bit.Bubble)
                    for (int k = 0; k < 7; k++) { float a = k * .9f; Throw(Bit.Spark, p.X + (float)Math.Cos(a) * p.Size, p.Y + (float)Math.Sin(a) * p.Size, (float)Math.Cos(a) * 1.4f, (float)Math.Sin(a) * 1.4f, 16, 1.5f, 0xBFE8FF); }
                continue;
            }
            if (p.Kind == Bit.Rocket) Throw(Bit.Spark, p.X, p.Y, Rnd(-.4f, .4f), Rnd(.2f, 1.4f), Rnd(12, 26), 1.7f, 0xFFD080);
        }
        foreach (Bit p in bits2)
        {
            float e = p.Size + 2, tail = p.Kind == Bit.Spark ? 3 : 0;
            p.L = (int)(Math.Min(p.X, p.X - p.VX * tail) - e); p.T = (int)(Math.Min(p.Y, p.Y - p.VY * tail) - e);
            p.R = (int)(Math.Max(p.X, p.X - p.VX * tail) + e) + 2; p.B = (int)(Math.Max(p.Y, p.Y - p.VY * tail) + e) + 2;
            Hold(ref p.L, W); Hold(ref p.R, W); Hold(ref p.T, H); Hold(ref p.B, H);
            Touch(p.L, p.T, p.R, p.B);
        }
    }

    void Put(int i, float r, float g, float b, float a)      // цвет обычный 0..1, a: непрозрачность
    {
        if (a <= .004f) return; if (a > 1) a = 1;
        int d = px[i]; float k = 1 - a, s = 255 * a;
        px[i] = ((int)(((d >> 24) & 255) * k + s) << 24) | ((int)(((d >> 16) & 255) * k + Math.Min(1, r) * s) << 16)
              | ((int)(((d >> 8) & 255) * k + Math.Min(1, g) * s) << 8) | (int)((d & 255) * k + Math.Min(1, b) * s);
    }

    void Dot(Bit p, float cx, float cy, float rad, float r, float g, float b, float a)
    {
        int l = Math.Max(p.L, (int)(cx - rad)), t = Math.Max(p.T, (int)(cy - rad)), rt = Math.Min(p.R, (int)(cx + rad) + 2), bt = Math.Min(p.B, (int)(cy + rad) + 2);
        float inv = 1 / (rad * rad);
        for (int y = t; y < bt; y++)
            for (int x = l; x < rt; x++)
            {
                float d = 1 - ((x - cx) * (x - cx) + (y - cy) * (y - cy)) * inv;
                if (d > 0) Put(y * W + x, r, g, b, d * d * a);
            }
    }

    void DrawBits()
    {
        foreach (Bit p in bits2)
        {
            float k = p.Life / p.Max, cr = ((p.Color >> 16) & 255) / 255f, cg = ((p.Color >> 8) & 255) / 255f, cb = (p.Color & 255) / 255f;
            if (p.Kind == Bit.Fire)
            {
                // от белого через жёлтый и красный к дыму
                float hot = Smooth(.45f, 1, k), smoke = 1 - Smooth(.1f, .3f, k);
                Dot(p, p.X, p.Y, p.Size * (.45f + .55f * k), Mix(1, .22f, smoke), Mix(.18f + .72f * Smooth(.2f, .9f, k), .2f, smoke), Mix(.03f + .6f * hot, .2f, smoke), Mix(.62f, .16f, smoke) * Math.Min(1, k * 5));
            }
            else if (p.Kind == Bit.Spark)
            {
                float a = Math.Min(1, k * 1.8f), w = k * .55f;
                for (int q = 3; q >= 0; q--) Dot(p, p.X - p.VX * q, p.Y - p.VY * q, p.Size * (1.25f - q * .2f), Mix(cr, 1, w), Mix(cg, 1, w), Mix(cb, 1, w), a * (1 - q * .24f));
            }
            else if (p.Kind == Bit.Rocket) Dot(p, p.X, p.Y, 5, 1, .95f, .75f, 1);
            else if (p.Kind == Bit.Snow) Dot(p, p.X, p.Y, p.Size, 1, 1, 1, .92f);
            else if (p.Kind == Bit.Confetti)
            {
                float c = (float)Math.Cos(p.A), s = (float)Math.Sin(p.A), flip = (float)Math.Cos(p.A * 2.3f + p.Size), half = Math.Max(.6f, Math.Abs(flip) * p.Size * .5f), li = .65f + .35f * Math.Abs(flip);
                for (int y = p.T; y < p.B; y++) for (int x = p.L; x < p.R; x++)
                    {
                        float dx = x - p.X, dy = y - p.Y, u = Math.Abs(dx * c + dy * s), v = Math.Abs(dy * c - dx * s);
                        float a = Math.Min(1, p.Size * .8f + .5f - u) * Math.Min(1, half + .5f - v);
                        if (u < p.Size * .8f + .5f && v < half + .5f) Put(y * W + x, cr * li, cg * li, cb * li, a * Math.Min(1, k * 6));
                    }
            }
            else    // мыльный пузырь
            {
                float rad = p.Size * Math.Min(1, (p.Max - p.Life) / 12 + .2f), inv = 1 / rad;
                for (int y = p.T; y < p.B; y++) for (int x = p.L; x < p.R; x++)
                    {
                        float dx = (x - p.X) * inv, dy = (y - p.Y) * inv, d2 = dx * dx + dy * dy; if (d2 >= 1) continue;
                        float d = (float)Math.Sqrt(d2), rim = d2 * d2 * d2, aa = Math.Min(1, (1 - d) * rad);
                        float ph = d2 * 1.6f + dy * .35f + dx * .15f + p.Life * .006f;
                        float g1 = Smooth(.3f, 0, (float)Math.Sqrt((dx + .42f) * (dx + .42f) + (dy + .45f) * (dy + .45f))), g2 = .5f * Smooth(.16f, 0, (float)Math.Sqrt((dx - .45f) * (dx - .45f) + (dy - .5f) * (dy - .5f)));
                        float w = Math.Min(1, g1 + g2);
                        Put(y * W + x, Mix(Cos01(ph), 1, w), Mix(Cos01(ph + .33f), 1, w), Mix(Cos01(ph + .67f), 1, w), (.07f + rim * .6f + w * .8f) * aa);
                    }
            }
        }
    }
}
