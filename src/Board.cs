using System;

// Деревянные доски: твёрдые, ртуть от них отскакивает и скатывается по наклону
unsafe partial class Canvas
{
    readonly byte[] solid;
    public bool Preview; public float PX0, PY0, PX1, PY1, PHalf;     // доска, которую сейчас тянут мышкой

    static bool BoardBox(ref float x0, ref float x1, float half)
    {
        if (Math.Abs(x1 - x0) > 12) return false;
        float m = (x0 + x1) / 2; x0 = m - half * 9; x1 = m + half * 9; return true;      // просто клик: готовая горизонтальная доска
    }

    public void AddBoard(float x0, float y0, float x1, float y1, float half)
    {
        if (Math.Abs(y1 - y0) <= 12 && BoardBox(ref x0, ref x1, half)) y1 = y0;
        int l, t, r, b; if (!Bounds(x0, y0, x1, y1, half + 2, out l, out t, out r, out b)) return;
        Wood(l, t, r, b, x0, y0, x1, y1, half, true);
        Mark(l, t, r, b, false);
    }

    void DrawPreview()
    {
        if (!Preview) return;
        float x0 = PX0, y0 = PY0, x1 = PX1, y1 = PY1;
        if (Math.Abs(y1 - y0) <= 12 && BoardBox(ref x0, ref x1, PHalf)) y1 = y0;
        Drip s = new Drip(); if (!Bounds(x0, y0, x1, y1, PHalf + 2, out s.L, out s.T, out s.Rt, out s.B)) return;
        Save(s); stamps.Add(s);
        Wood(s.L, s.T, s.Rt, s.B, x0, y0, x1, y1, PHalf, false);
        Mark(s.L, s.T, s.Rt, s.B, false);
    }

    void Wood(int l, int t, int r, int b, float x0, float y0, float x1, float y1, float half, bool real)
    {
        float dx = x1 - x0, dy = y1 - y0, len = Math.Max(1, (float)Math.Sqrt(dx * dx + dy * dy)); dx /= len; dy /= len;
        float seed = x0 * .37f + y0 * .11f, nail = Math.Max(2.2f, half * .22f);
        for (int y = t; y < b; y++)
        {
            int i = y * W + l;
            for (int x = l; x < r; x++, i++)
            {
                float u = (x - x0) * dx + (y - y0) * dy, v = (y - y0) * dx - (x - x0) * dy;      // вдоль и поперёк доски
                float side = half - Math.Abs(v), end = Math.Min(u, len - u) + half * .5f, d = Math.Min(side, end);
                if (d <= -.5f) continue;
                float a = Math.Min(1, d + .5f);

                // годовые кольца вытянуты вдоль доски, плюс мелкие волокна
                float w = Noise(u * .012f + seed, v * .09f + seed), ring = .5f + .5f * (float)Math.Sin((v * .32f + w * 9) * 2.2f);
                float fib = Noise(u * .05f + seed, v * 1.6f), k = .62f + .25f * ring + .22f * (fib - .5f);
                float cr = .8f * k, cg = .53f * k, cb = .3f * k, h = Math.Min(4.5f, Math.Max(0, d)) + fib * .5f;
                float nu = Math.Min(Math.Abs(u - half * .5f), Math.Abs(u - len + half * .5f)), nd = (float)Math.Sqrt(nu * nu + v * v);
                if (nd < nail) { cr = cg = .62f; cb = .66f; h += (nail - nd) * .6f; }          // гвозди по краям

                int c = (Mat.Board << 24) | ((int)(Math.Min(1, cr) * 255) << 16) | ((int)(Math.Min(1, cg) * 255) << 8) | (int)(Math.Min(1, cb) * 255);
                col[i] = cov[i] <= 0 || a >= .5f ? c : col[i];
                hgt[i] = a >= .5f ? h : Math.Max(h, hgt[i]);
                if (a > cov[i]) cov[i] = a;
                if (real && a >= .5f) solid[i] = 1;
            }
        }
    }

    // Щупаем вокруг шарика 24 направления: где доска, туда нельзя
    bool Touching(Ball b, out float nx, out float ny, out float depth)
    {
        float reach = b.R * .8f; nx = ny = depth = 0; bool inside = false;
        for (int k = 0; k < 24; k++)
        {
            float cx = Circle[k * 2], cy = Circle[k * 2 + 1];
            for (float t = 0; t <= reach; t += 2)
            {
                int x = (int)(b.X + cx * t), y = (int)(b.Y + cy * t);
                if (x < 0 || y < 0 || x >= W || y >= H) break;
                if (solid[y * W + x] == 0) continue;
                if (t == 0) inside = true;
                float d = reach - t + 1; nx -= cx * d; ny -= cy * d; if (d > depth) depth = d;
                break;
            }
            if (inside) break;
        }
        if (inside)     // центр попал внутрь доски: выталкиваем туда, откуда прилетел
        {
            float s = (float)Math.Sqrt(b.VX * b.VX + b.VY * b.VY);
            if (s > .5f) { nx = -b.VX / s; ny = -b.VY / s; } else { nx = 0; ny = -1; }
            depth = 4; return true;
        }
        float len = (float)Math.Sqrt(nx * nx + ny * ny);
        if (depth <= 0) return false;
        if (len < .001f) { nx = 0; ny = -1; } else { nx /= len; ny /= len; }
        return true;
    }
    static readonly float[] Circle = MakeCircle();
    static float[] MakeCircle()
    {
        float[] c = new float[48];
        for (int k = 0; k < 24; k++) { c[k * 2] = (float)Math.Cos(k * Math.PI / 12); c[k * 2 + 1] = (float)Math.Sin(k * Math.PI / 12); }
        return c;
    }

    // Двигаем маленькими шагами, чтобы быстрый шарик не пролетел сквозь доску. true: лежит на доске
    bool Glide(Ball b, float f)
    {
        float sp = (float)Math.Sqrt(b.VX * b.VX + b.VY * b.VY); int n = Math.Max(1, (int)Math.Ceiling(sp * f / 5)); bool lies = false;
        for (int s = 0; s < n; s++)
        {
            b.X += b.VX * f / n; b.Y += b.VY * f / n;
            float nx, ny, depth; if (!Touching(b, out nx, out ny, out depth)) continue;
            b.X += nx * Math.Max(0, depth - 1); b.Y += ny * Math.Max(0, depth - 1);
            float vn = b.VX * nx + b.VY * ny;
            if (vn < 0)
            {
                float k = vn < -1.2f ? 1.62f : 1;       // отскок; совсем слабый удар просто гасим
                b.VX -= nx * vn * k; b.VY -= ny * vn * k;
                if (vn < -8 && b.R > 9 && balls.Count < MaxBalls - 2)
                {
                    float old = b.R; b.R *= .84f; float small = (float)Math.Sqrt((old * old - b.R * b.R) / 2);
                    for (int q = -1; q <= 1; q += 2)
                        AddBall(b.X + nx * old * .5f - ny * q * old * .6f, b.Y + ny * old * .5f + nx * q * old * .6f, small, b.VX * .7f - ny * q * 2.5f, b.VY * .7f + nx * q * 2.5f, b.Color);
                }
            }
            if (ny < -.95f) lies = true;
        }
        return lies;
    }
}
