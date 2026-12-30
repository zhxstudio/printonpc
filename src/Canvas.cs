using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;

class Drip
{
    public float X, Y, R, V, VX, Speed, Left, Total, Pause; public int Color, Mat;
    public int L, T, Rt, B;     // где капля была нарисована в прошлом кадре
}

// Холст: карта толщины жидкости + цвет.
// Жидкость разравнивается и сползает вниз, свет считается по наклону поверхности.
unsafe partial class Canvas
{
    const int TS = 32, WetTime = 24, EN = 1024;
    public readonly int W, H;
    readonly int tw, th;
    readonly float[] hgt, cov;
    readonly int[] col;                 // 0xMMRRGGBB, MM = материал (класс Mat)
    readonly bool[] dirty, shiny; readonly byte[] wet;
    readonly List<int> work = new List<int>();
    readonly float[] envR = new float[EN * EN], envG = new float[EN * EN], envB = new float[EN * EN], lamp = new float[EN * EN];
    readonly IntPtr memDc; readonly int* px;
    bool full; int frame; float time;
    int dl = int.MaxValue, dt = int.MaxValue, dr = -1, db = -1;
    readonly List<Drip> drips = new List<Drip>();
    readonly Random rnd = new Random();
    float[] saveH = new float[1 << 16], saveC = new float[1 << 16]; int[] saveK = new int[1 << 16]; int saved;

    public Canvas(int w, int h)
    {
        W = w; H = h; tw = (w + TS - 1) / TS; th = (h + TS - 1) / TS;
        hgt = new float[w * h]; cov = new float[w * h]; col = new int[w * h];
        dirty = new bool[tw * th]; shiny = new bool[tw * th]; glassy = new bool[tw * th]; solid = new byte[w * h]; wet = new byte[tw * th];
        Native.BMI b = new Native.BMI();
        b.Size = 40; b.W = w; b.H = -h; b.Planes = 1; b.Bits = 32;
        memDc = Native.CreateCompatibleDC(IntPtr.Zero);
        IntPtr bits;
        IntPtr bmp = Native.CreateDIBSection(memDc, ref b, 0, out bits, IntPtr.Zero, 0);
        if (bmp == IntPtr.Zero) throw new OutOfMemoryException("Не удалось создать холст");
        Native.SelectObject(memDc, bmp);
        px = (int*)bits;
        BuildStudio();
    }

    static float Smooth(float a, float b, float x)
    {
        x = (x - a) / (b - a); if (x < 0) x = 0; else if (x > 1) x = 1;
        return x * x * (3 - 2 * x);
    }
    static float Box(float x, float a, float b, float soft) { return Smooth(a - soft, a + soft, x) * (1 - Smooth(b - soft, b + soft, x)); }
    static float Mix(float a, float b, float t) { return a + (b - a) * t; }

    // Чёрная фотостудия: большой верхний софтбокс, две узкие лампы по бокам, карточка на полу.
    // Металл выглядит металлом именно из-за резких переходов от чёрного к яркому.
    void BuildStudio()
    {
        Studio photo = Studio.Load(); float[] o = new float[3];
        for (int j = 0; j < EN; j++)
            for (int i = 0; i < EN; i++)
            {
                float nx = i / (EN - 1f) * 2 - 1, ny = j / (EN - 1f) * 2 - 1, q = nx * nx + ny * ny;
                if (q > .998f) { float k = (float)Math.Sqrt(.998f / q); nx *= k; ny *= k; q = .998f; }
                float nz = (float)Math.Sqrt(1 - q);
                float rx = 2 * nz * nx, rz = 2 * nz * nz - 1, up = -2 * nz * ny + .16f * rz;

                float wall = .035f + .5f * Smooth(-.02f, .4f, up) * (1 - .75f * Smooth(.4f, 1, up));
                float floor = .42f * Smooth(.3f, .95f, -up);
                float line = .55f * Box(up, -.09f, -.05f, .012f);          // тонкая полоска горизонта
                float key = Box(rx, -.56f, .5f, .015f) * Box(up, .45f, .9f, .015f);
                key *= Mix(1.1f, 2.8f, Smooth(.4f, .95f, up));
                float cool = 1.9f * Box(rx, -.92f, -.75f, .015f) * Box(up, -.55f, .6f, .03f);
                float warm = 1.5f * Box(rx, .71f, .79f, .012f) * Box(up, -.6f, .5f, .03f);
                float dark = 1 - .85f * Box(up, .955f, 1.2f, .02f);        // чёрный флаг над лампой

                int n = j * EN + i;
                if (photo != null)
                {
                    // настоящая съёмка; гамма переводит линейный свет в экранный
                    photo.Sample(rx, up, rz, o);
                    envR[n] = Film(o[0]); envG[n] = Film(o[1]); envB[n] = Film(o[2]);
                    lamp[n] = Math.Max(0, Math.Min(1.3f, (envG[n] - .95f) * 1.1f));
                    continue;
                }
                envR[n] = Curve((wall * .92f + floor * 1.08f + line + key * 1.02f + cool * .84f + warm * 1.12f) * dark);
                envG[n] = Curve((wall * .97f + floor + line + key + cool * .95f + warm * .98f) * dark);
                envB[n] = Curve((wall * 1.1f + floor * .9f + line + key * .98f + cool * 1.12f + warm * .78f) * dark);
                lamp[n] = Math.Min(1.3f, key * .8f + (cool + warm) * .3f);
            }
    }
    static float Film(float v) { return Math.Min(2.6f, Curve((float)Math.Pow(Math.Max(0, v), 1 / 2.2))); }
    // Плёночный контраст: тени глубже, света ярче
    static float Curve(float v) { return v >= 1 ? v : Mix(v, v * v * (3 - 2 * v), .6f); }

    // Медленные складки на поверхности металла, по ним ползут отражения
    static void Ripple(float x, float y, float t, out float a, out float b)
    {
        float u = x * .017f + 1.3f * (float)Math.Sin(y * .011f + t * .5f), v = y * .015f + 1.2f * (float)Math.Sin(x * .013f - t * .4f);
        a = .13f * (float)Math.Sin(u + v * .6f + t * .7f) + .06f * (float)Math.Sin(u * 2.3f - v * 1.7f - t);
        b = .15f * (float)Math.Cos(v - u * .7f + t * .6f) + .06f * (float)Math.Sin(v * 2.6f + u * 1.4f + t * .9f);
    }

    public void Clear()
    {
        Array.Clear(solid, 0, solid.Length); drips.Clear(); ClearBalls(); bits2.Clear(); flames.Clear(); Array.Clear(glassy, 0, glassy.Length);
        Array.Clear(hgt, 0, hgt.Length); Array.Clear(cov, 0, cov.Length); Array.Clear(col, 0, col.Length);
        Array.Clear(wet, 0, wet.Length); Array.Clear(dirty, 0, dirty.Length); Array.Clear(shiny, 0, shiny.Length);
        for (int i = 0, n = W * H; i < n; i++) px[i] = 0;
        full = true;
    }

    public void MarkAll() { full = true; }

    static int Lerp(int a, int b, float t)
    {
        int m = ((t > .5f ? b : a) >> 24) & 255;     // материалы не смешиваются, берём главный
        int r = (int)(((a >> 16) & 255) + (((b >> 16) & 255) - ((a >> 16) & 255)) * t + .5f);
        int g = (int)(((a >> 8) & 255) + (((b >> 8) & 255) - ((a >> 8) & 255)) * t + .5f);
        int l = (int)((a & 255) + ((b & 255) - (a & 255)) * t + .5f);
        return (m << 24) | (r << 16) | (g << 8) | l;
    }

    bool Bounds(float x0, float y0, float x1, float y1, float r, out int l, out int t, out int rt, out int b)
    {
        l = Math.Max(0, (int)(Math.Min(x0, x1) - r - 1)); t = Math.Max(0, (int)(Math.Min(y0, y1) - r - 1));
        rt = Math.Min(W, (int)(Math.Max(x0, x1) + r) + 3); b = Math.Min(H, (int)(Math.Max(y0, y1) + r) + 3);
        return l < rt && t < b;
    }

    // Запас вокруг нужен для тени (падает вправо и вниз) и для расчёта наклона
    void Mark(int l, int t, int r, int b, bool makeWet)
    {
        if (l >= r || t >= b) return;
        int x0 = Math.Max(0, l - 3) / TS, y0 = Math.Max(0, t - 3) / TS;
        int x1 = Math.Min(W - 1, r + 9) / TS, y1 = Math.Min(H - 1, b + 13) / TS;
        for (int y = y0; y <= y1; y++)
            for (int x = x0; x <= x1; x++) { dirty[y * tw + x] = true; if (makeWet) wet[y * tw + x] = WetTime; }
    }

    public void Stroke(float x0, float y0, float r0, float x1, float y1, float r1, int color, int mat, bool erase)
    {
        Pour(x0, y0, r0, x1, y1, r1, color, mat, erase, mat == Mat.Metal ? .85f : mat == Mat.Glass ? .75f : .6f);
    }

    void Pour(float x0, float y0, float r0, float x1, float y1, float r1, int color, int mat, bool erase, float thick)
    {
        int l, t, r, b;
        if (!Bounds(x0, y0, x1, y1, Math.Max(r0, r1), out l, out t, out r, out b)) return;
        Raw(l, t, r, b, x0, y0, r0, x1, y1, r1, color, mat, erase, thick);
        Mark(l, t, r, b, !erase);
    }

    void Raw(int l, int t, int r, int b, float x0, float y0, float r0, float x1, float y1, float r1, int color, int mat, bool erase, float thick)
    {
        int c = (color & 0xFFFFFF) | (mat << 24);
        float dx = x1 - x0, dy = y1 - y0, len = dx * dx + dy * dy;
        float inv = len > 0.0001f ? 1f / len : 0;
        for (int y = t; y < b; y++)
        {
            int i = y * W + l;
            for (int x = l; x < r; x++, i++)
            {
                float ax = x - x0, ay = y - y0, k = (ax * dx + ay * dy) * inv;
                if (k < 0) k = 0; else if (k > 1) k = 1;
                float ex = ax - dx * k, ey = ay - dy * k, rr = r0 + (r1 - r0) * k;
                float d2 = ex * ex + ey * ey;
                if (d2 >= (rr + .5f) * (rr + .5f)) continue;
                float a = Math.Min(1f, rr + .5f - (float)Math.Sqrt(d2));
                if (erase)
                {
                    cov[i] = Math.Min(cov[i], 1 - a);
                    if (a >= 1) hgt[i] = 0;
                    if (a > .5f) solid[i] = 0;
                    continue;
                }
                col[i] = (cov[i] <= 0 || a >= 1) ? c : Lerp(col[i], c, a);
                if (a > cov[i]) cov[i] = a;
                float h = d2 < rr * rr ? (float)Math.Sqrt(rr * rr - d2) * thick : 0;
                if (h > hgt[i]) hgt[i] = h;
            }
        }
    }

    // Поверхностное натяжение и вес: швы сглаживаются, толщина сползает к нижнему краю, цвета подмешиваются
    void Relax(int tile)
    {
        int tx = tile % tw * TS, ty = tile / tw * TS;
        int l = Math.Max(1, tx), t = Math.Max(1, ty), r = Math.Min(W - 1, tx + TS), b = Math.Min(H - 1, ty + TS);
        for (int y = t; y < b; y++)
        {
            int i = y * W + l;
            for (int x = l; x < r; x++, i++)
            {
                if (cov[i] <= 0 || solid[i] != 0) continue;
                float h = hgt[i], e = h * .7f;
                float u = cov[i - W] > 0 ? hgt[i - W] : e, d = cov[i + W] > 0 ? hgt[i + W] : e;
                float q = cov[i - 1] > 0 ? hgt[i - 1] : e, p = cov[i + 1] > 0 ? hgt[i + 1] : e;
                hgt[i] = h * .54f + u * .16f + d * .08f + (q + p) * .11f;
                if (cov[i - W] >= 1 && col[i] != col[i - W]) col[i] = Lerp(col[i], col[i - W], .14f);
            }
        }
        dirty[tile] = true;
    }

    void ShadeTile(int tile)
    {
        int l = tile % tw * TS, t = tile / tw * TS, r = Math.Min(W, l + TS), b = Math.Min(H, t + TS);
        // складки считаем в узлах через 8 точек, между ними плавно
        float* ra = stackalloc float[25]; float* rb = stackalloc float[25]; bool ready = false, moving = false, glass = false;
        for (int y = t; y < b; y++)
        {
            int i = y * W + l;
            int u1 = y > 0 ? W : 0, u2 = y > 1 ? 2 * W : u1, d1 = y < H - 1 ? W : 0, d2 = y < H - 2 ? 2 * W : d1;
            for (int x = l; x < r; x++, i++)
            {
                float a = cov[i], sh = 0;
                if (a < 1 && x >= 8 && y >= 12)
                {
                    // мягкая тень на то, что под жидкостью
                    sh = cov[i - 1 - 2 * W] * .24f + cov[i - 3 - 4 * W] * .22f + cov[i - 1 - 6 * W] * .15f
                       + cov[i - 6 - 5 * W] * .14f + cov[i - 4 - 8 * W] * .13f + cov[i - 8 - 11 * W] * .12f;
                    sh *= .5f * (1 - a);
                }
                if (a <= 0) { px[i] = sh > 0 ? (int)(sh * 255) << 24 : 0; continue; }

                int l1 = x > 0 ? 1 : 0, l2 = x > 1 ? 2 : l1, r1 = x < W - 1 ? 1 : 0, r2 = x < W - 2 ? 2 : r1;
                float gx = (hgt[i + r1] - hgt[i - l1]) * .3f + (hgt[i + r2] - hgt[i - l2]) * .1f;
                float gy = (hgt[i + d1] - hgt[i - u1]) * .3f + (hgt[i + d2] - hgt[i - u2]) * .1f;
                float nz = 1f / (float)Math.Sqrt(1 + gx * gx + gy * gy), nx = -gx * nz, ny = -gy * nz;

                int c = col[i]; int mat = (c >> 24) & 255; float m = mat == Mat.Metal ? 1 : 0;
                float wob = 0, wob2 = 0;
                if (mat == Mat.Glass || mat == Mat.Slime) glass = true;
                else if (mat > 0 && mat != Mat.Board)
                {
                    moving = true;
                    if (!ready)
                    {
                        ready = true;
                        for (int q = 0; q < 25; q++) { float ea, eb; Ripple(l + q % 5 * 8, t + q / 5 * 8, time, out ea, out eb); ra[q] = ea; rb[q] = eb; }
                    }
                    int cx = (x - l) >> 3, cy = (y - t) >> 3, z = cy * 5 + cx;
                    float fx = ((x - l) & 7) / 8f, fy = ((y - t) & 7) / 8f;
                    wob = Mix(Mix(ra[z], ra[z + 1], fx), Mix(ra[z + 5], ra[z + 6], fx), fy) * nz;
                    wob2 = Mix(Mix(rb[z], rb[z + 1], fx), Mix(rb[z + 5], rb[z + 6], fx), fy) * nz;
                }
                int ei = (int)((nx + wob + 1) * .5f * (EN - 1)), ej = (int)((ny + wob2 + 1) * .5f * (EN - 1));
                if (ei < 0) ei = 0; else if (ei >= EN) ei = EN - 1;
                if (ej < 0) ej = 0; else if (ej >= EN) ej = EN - 1;
                int n = ej * EN + ei;

                float f = 1 - nz; float f2 = f * f; f = f2 * f2 * f;
                float dif = nx * -.42f + ny * -.6f + nz * .68f;
                dif = .4f + .62f * Math.Max(0, (dif + .25f) * .8f);
                float gloss = (.05f + .3f * f) * (1 - m), lm = lamp[n] * .5f * (1 - m), edge = f * .3f * m;
                float cr = ((c >> 16) & 255) / 255f, cg = ((c >> 8) & 255) / 255f, cb = (c & 255) / 255f;
                float vr = cr * dif * (1 - m) + envR[n] * (cr * m * (1 - edge) + edge + gloss) + lm;
                float vg = cg * dif * (1 - m) + envG[n] * (cg * m * (1 - edge) + edge + gloss) + lm;
                float vb = cb * dif * (1 - m) + envB[n] * (cb * m * (1 - edge) + edge + gloss) + lm;
                if (mat > Mat.Metal) Special(mat, x, y, i, n, nx, ny, nz, f, dif, wob, cr, cg, cb, ref a, out vr, out vg, out vb);
                if (vr > 1) vr = 1; if (vg > 1) vg = 1; if (vb > 1) vb = 1;
                float k = a * 255;
                px[i] = ((int)Math.Min(255, k + sh * 255) << 24) | ((int)(vr * k) << 16) | ((int)(vg * k) << 8) | (int)(vb * k);
            }
        }
        shiny[tile] = moving; glassy[tile] = glass;
    }

    public void AddDrip(float x, float y, float r, int color, int mat)
    {
        if (drips.Count >= 220) return;
        Drip d = new Drip();
        d.X = x; d.Y = y;
        d.R = Math.Max(2.2f, r * (.28f + (float)rnd.NextDouble() * .3f));
        d.Speed = (mat == Mat.Metal ? 1.3f : .8f) + (float)rnd.NextDouble() * 2.2f;
        d.Total = d.Left = 50 + (float)(rnd.NextDouble() * rnd.NextDouble()) * 480;
        d.Color = color; d.Mat = mat;
        drips.Add(d);
    }

    public void EraseDrips(float x, float y, float r)
    {
        EraseBalls(x, y, r);
        for (int i = drips.Count - 1; i >= 0; i--)
        {
            Drip d = drips[i];
            if ((d.X - x) * (d.X - x) + (d.Y - y) * (d.Y - y) >= r * r) continue;
            Mark(d.L, d.T, d.Rt, d.B, false); drips.RemoveAt(i);
        }
    }

    // Капля худеет: часть жидкости остаётся в следе
    static float HeadR(Drip d) { return d.R * (.72f + .28f * Math.Max(0, d.Left / d.Total)); }
    static float TailLen(Drip d) { return HeadR(d) * (1.3f + Math.Min(1.6f, d.V * .5f)); }

    void Move(Drip d, float f)
    {
        float r = HeadR(d), oy = d.Y - r * .6f, ox = d.X;
        if (d.Pause > 0) d.Pause -= f;
        else if (rnd.NextDouble() < .006 * f) d.Pause = 15 + rnd.Next(50);      // капля залипает, потом срывается
        float target = d.Speed * Math.Min(1.2f, .55f + r / 14f) * Math.Min(1, d.Left / 50f) + .1f;
        if (d.Pause > 0) target *= .1f;
        int ix = (int)d.X, iy = (int)(d.Y + r + 3);
        if (ix >= 0 && ix < W && iy >= 0 && iy < H && cov[iy * W + ix] > .5f) target *= 1.5f;   // по мокрому быстрее
        d.V += (target - d.V) * Math.Min(1, .07f * f);
        d.VX = d.VX * .96f + ((float)rnd.NextDouble() - .5f) * .05f;
        float mv = d.V * f;
        d.Y += mv; d.Left -= mv; d.X += d.VX * mv;
        float tr = Math.Max(1.4f, r * .62f);
        Pour(ox, oy, tr, d.X, d.Y - HeadR(d) * .6f, tr, d.Color, d.Mat, false, .55f);
    }

    void Merge()
    {
        for (int i = drips.Count - 1; i > 0; i--)
            for (int j = 0; j < i; j++)
            {
                Drip a = drips[j], b = drips[i]; float dx = a.X - b.X, dy = a.Y - b.Y, s = (HeadR(a) + HeadR(b)) * .7f;
                if (dx * dx + dy * dy > s * s || a.V < .3f && b.V < .3f) continue;
                a.X = (a.X + b.X) * .5f; a.Y = Math.Max(a.Y, b.Y);
                a.R = Math.Min(Math.Max(a.R, b.R) * 1.35f, (float)Math.Sqrt(a.R * a.R + b.R * b.R));
                a.V = Math.Max(a.V, b.V); a.Left = Math.Max(a.Left, b.Left) + 30; a.Total = Math.Max(a.Total, a.Left); a.Pause = 0;
                a.Color = Lerp(a.Color, b.Color, .5f) & 0xFFFFFF;
                Mark(b.L, b.T, b.Rt, b.B, false); drips.RemoveAt(i);
                break;
            }
    }

    void Save(Drip d)
    {
        int need = saved + (d.Rt - d.L) * (d.B - d.T);
        if (need > saveH.Length)
        {
            int n = Math.Max(need, saveH.Length * 2);
            Array.Resize(ref saveH, n); Array.Resize(ref saveC, n); Array.Resize(ref saveK, n);
        }
        int w = d.Rt - d.L;
        for (int y = d.T; y < d.B; y++, saved += w)
        {
            Array.Copy(hgt, y * W + d.L, saveH, saved, w); Array.Copy(cov, y * W + d.L, saveC, saved, w); Array.Copy(col, y * W + d.L, saveK, saved, w);
        }
    }
    void Restore(Drip d)
    {
        int w = d.Rt - d.L;
        for (int y = d.B - 1; y >= d.T; y--)
        {
            saved -= w;
            Array.Copy(saveH, saved, hgt, y * W + d.L, w); Array.Copy(saveC, saved, cov, y * W + d.L, w); Array.Copy(saveK, saved, col, y * W + d.L, w);
        }
    }

    public void Step(float f)
    {
        if ((++frame & 1) == 0)
        {
            for (int i = 0; i < wet.Length; i++) if (wet[i] > 0) { wet[i]--; Relax(i); }
            Merge();
        }

        for (int i = drips.Count - 1; i >= 0; i--)
        {
            Drip d = drips[i];
            Mark(d.L, d.T, d.Rt, d.B, false);
            Move(d, f);
            if (d.Left > 0 && d.Y < H + 40) continue;
            float r = HeadR(d);         // остановилась: застывает на холсте
            Pour(d.X, d.Y - TailLen(d), r * .6f, d.X, d.Y, r, d.Color, d.Mat, false, 1);
            drips.RemoveAt(i);
        }

        // Живые капли временно кладём на холст, рисуем кадр и убираем обратно
        saved = 0;
        foreach (Drip d in drips)
        {
            float r = HeadR(d), tail = TailLen(d);
            if (!Bounds(d.X, d.Y - tail, d.X, d.Y, r, out d.L, out d.T, out d.Rt, out d.B)) { d.L = d.Rt = d.T = d.B = 0; continue; }
            Save(d);
            Raw(d.L, d.T, d.Rt, d.B, d.X, d.Y - tail, r * .6f, d.X, d.Y, r, d.Color, d.Mat, false, 1);
            Mark(d.L, d.T, d.Rt, d.B, false);
        }

        DrawBalls(f);

        // отражения в металле всё время ползут; чем больше металла, тем реже обновляем
        time += f / 60f; int metalTiles = 0; glassTiles = 0;
        for (int i = 0; i < shiny.Length; i++) { if (shiny[i]) metalTiles++; if (glassy[i]) glassTiles++; }
        if (metalTiles > 0 && frame % (2 + metalTiles / 200) == 0)
            for (int i = 0; i < shiny.Length; i++) if (shiny[i]) dirty[i] = true;

        MoveBits(f);
        work.Clear();
        for (int i = 0; i < dirty.Length; i++)
        {
            if (!dirty[i]) continue;
            dirty[i] = false; work.Add(i);
            int x = i % tw * TS, y = i / tw * TS;
            if (x < dl) dl = x; if (y < dt) dt = y;
            if (x + TS > dr) dr = Math.Min(W, x + TS); if (y + TS > db) db = Math.Min(H, y + TS);
        }
        if (work.Count > 8) Parallel.For(0, work.Count, delegate(int i) { ShadeTile(work[i]); });
        else for (int i = 0; i < work.Count; i++) ShadeTile(work[i]);

        DrawBits();
        LiftBalls();
        for (int i = drips.Count - 1; i >= 0; i--) Restore(drips[i]);
    }

    public void Present(IntPtr hwnd, int x, int y)
    {
        if (full) { full = false; dl = dt = 0; dr = W; db = H; }
        if (dr <= dl || db <= dt) return;
        Native.PT dst = new Native.PT(), size = new Native.PT(), src = new Native.PT();
        dst.X = x; dst.Y = y; size.X = W; size.Y = H;
        Native.RC rc = new Native.RC(); rc.L = dl; rc.T = dt; rc.R = dr; rc.B = db;
        Native.BLEND bl = new Native.BLEND(); bl.Alpha = 255; bl.Format = 1;
        Native.ULWINFO u = new Native.ULWINFO();
        IntPtr screen = Native.GetDC(IntPtr.Zero);
        u.cbSize = Marshal.SizeOf(typeof(Native.ULWINFO));
        u.hdcDst = screen; u.pptDst = &dst; u.psize = &size; u.hdcSrc = memDc; u.pptSrc = &src;
        u.pblend = &bl; u.dwFlags = 2; u.prcDirty = &rc;
        Native.UpdateLayeredWindowIndirect(hwnd, ref u);
        Native.ReleaseDC(IntPtr.Zero, screen);
        dl = dt = int.MaxValue; dr = db = -1;
    }
}
