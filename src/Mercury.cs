using System;
using System.Collections.Generic;

class Ball : Drip { public float VY, Age, Rest; }

// Ртуть: тяжёлые шарики падают, разбиваются, катаются по низу экрана и снова сливаются
unsafe partial class Canvas
{
    public float MouseX = -9999, MouseY = -9999, Floor;
    readonly List<Ball> balls = new List<Ball>(); readonly List<Drip> stamps = new List<Drip>();
    const int MaxBalls = 150; const float MaxR = 62;

    public void AddMercury(float x, float y, float r, int color, int count)
    {
        for (int i = 0; i < count; i++) AddBall(x + Rnd(-r, r) * .6f, y + Rnd(-r, r) * .6f, r * Rnd(.35f, .85f) + 2, Rnd(-1.2f, 1.2f), Rnd(-1, .5f), color);
    }
    void AddBall(float x, float y, float r, float vx, float vy, int color)
    {
        if (balls.Count >= MaxBalls) return;
        Ball b = new Ball(); b.X = x; b.Y = y; b.R = Math.Min(MaxR, r); b.VX = vx; b.VY = vy; b.Color = color; balls.Add(b);
    }
    void EraseBalls(float x, float y, float r)
    {
        balls.RemoveAll(delegate(Ball b) { return (b.X - x) * (b.X - x) + (b.Y - y) * (b.Y - y) < (r + b.R * .5f) * (r + b.R * .5f); });
    }
    void ClearBalls() { balls.Clear(); stamps.Clear(); }

    void MoveBalls(float f)
    {
        float floor = Floor > 0 ? Floor : H;
        for (int i = balls.Count - 1; i >= 0; i--)
        {
            Ball b = balls[i]; b.Age += f;
            b.VY += .2f * f;

            float mx = b.X - MouseX, my = b.Y - MouseY, reach = b.R + 55, md = mx * mx + my * my;
            if (b.Age > 25 && md < reach * reach && md > .01f)       // мышка расталкивает шарики
            {
                md = (float)Math.Sqrt(md); float p = (1 - md / reach) * 1.5f * f / (.6f + b.R / 40);
                b.VX += mx / md * p; b.VY += my / md * p;
            }
            b.VX *= (float)Math.Pow(b.Rest > .5f ? .985f : .996f, f);
            float sp = (float)Math.Sqrt(b.VX * b.VX + b.VY * b.VY); if (sp > 22) { b.VX *= 22 / sp; b.VY *= 22 / sp; }
            bool lies = Glide(b, f);

            if (b.X < b.R) { b.X = b.R; b.VX = Math.Abs(b.VX) * .5f; }
            if (b.X > W - b.R) { b.X = W - b.R; b.VX = -Math.Abs(b.VX) * .5f; }
            bool ground = b.Y > floor - b.R * .8f;
            if (ground)
            {
                float hit = b.VY; b.Y = floor - b.R * .8f;
                if (hit > 6 && b.R > 9 && balls.Count < MaxBalls - 3)        // сильный удар разбивает каплю на брызги
                {
                    int n = 2 + rnd.Next(2); float old = b.R; b.R *= .8f; float small = (float)Math.Sqrt((old * old - b.R * b.R) / n);
                    for (int k = 0; k < n; k++) AddBall(b.X + Rnd(-old, old) * .6f, b.Y - old * .3f, small, Rnd(-1, 1) * hit * .45f, -hit * Rnd(.2f, .5f), b.Color);
                }
                b.VY = hit > 1.2f ? -hit * .28f : 0;
            }
            b.Rest += ((ground || lies ? 1 : 0) - b.Rest) * Math.Min(1, .18f * f);
        }

        for (int i = balls.Count - 1; i > 0; i--)
            for (int j = 0; j < i; j++)
            {
                Ball a = balls[j], b = balls[i]; float dx = b.X - a.X, dy = b.Y - a.Y, sum = a.R + b.R, d2 = dx * dx + dy * dy;
                if (d2 > sum * sum * 1.7f) continue;
                float d = (float)Math.Sqrt(d2) + .01f, ma = a.R * a.R, mb = b.R * b.R, tot = ma + mb;
                bool young = a.Age < 22 || b.Age < 22, big = tot > MaxR * MaxR;
                dx /= d; dy /= d;
                if (!young && !big && d < sum * .72f)
                {
                    a.X = (a.X * ma + b.X * mb) / tot; a.Y = (a.Y * ma + b.Y * mb) / tot;
                    a.VX = (a.VX * ma + b.VX * mb) / tot; a.VY = (a.VY * ma + b.VY * mb) / tot;
                    a.Color = Lerp(a.Color, b.Color, mb / tot) & 0xFFFFFF; a.R = (float)Math.Sqrt(tot); a.Rest = Math.Max(a.Rest, b.Rest);
                    balls.RemoveAt(i); break;
                }
                // издалека тянутся друг к другу, а слишком большие лужи отталкиваются
                float pull = big ? (d < sum * .95f ? -.25f * (1 - d / (sum * .95f)) - .02f : 0) : young ? 0 : .05f;
                a.VX += dx * pull * f * mb / tot * 2; a.VY += dy * pull * f * mb / tot * 2;
                b.VX -= dx * pull * f * ma / tot * 2; b.VY -= dy * pull * f * ma / tot * 2;
            }
    }

    void Stamp(float x0, float y0, float r0, float x1, float y1, float r1, int color)
    {
        Drip s = new Drip();
        if (!Bounds(x0, y0, x1, y1, Math.Max(r0, r1), out s.L, out s.T, out s.Rt, out s.B)) return;
        Save(s); stamps.Add(s);
        Raw(s.L, s.T, s.Rt, s.B, x0, y0, r0, x1, y1, r1, color, Mat.Metal, false, .8f);
        Mark(s.L, s.T, s.Rt, s.B, false);
    }

    void DrawBalls(float f)
    {
        foreach (Drip s in stamps) Mark(s.L, s.T, s.Rt, s.B, false);
        stamps.Clear();
        MoveBalls(f);
        DrawPreview();
        foreach (Ball b in balls)
        {
            // лёжа капля сплющивается, на лету вытягивается
            float sp = (float)Math.Sqrt(b.VX * b.VX + b.VY * b.VY), air = 1 - b.Rest, st = Math.Min(.5f, sp * .035f) * b.R * air;
            float ux = sp > .1f ? b.VX / sp * st : 0, uy = sp > .1f ? b.VY / sp * st : 0;
            ux = Math.Abs(ux) + b.R * .45f * b.Rest; if (b.VX < 0) uy = -uy;
            float r = b.R * (1 - .2f * b.Rest) - st * .25f;
            Stamp(b.X - ux, b.Y - uy, r, b.X + ux, b.Y + uy, r, b.Color);
        }
        for (int i = 1; i < balls.Count; i++)       // перемычки между близкими каплями
            for (int j = 0; j < i; j++)
            {
                Ball a = balls[i], b = balls[j]; float dx = a.X - b.X, dy = a.Y - b.Y, sum = a.R + b.R, d2 = dx * dx + dy * dy;
                if (d2 > sum * sum * 1.21f || a.Age < 22 || b.Age < 22) continue;
                float k = 1.1f - (float)Math.Sqrt(d2) / sum, w = Math.Min(a.R, b.R) * Math.Min(.75f, k * 2.2f);
                if (w > 1) Stamp(a.X, a.Y, w, b.X, b.Y, w, a.R > b.R ? a.Color : b.Color);
            }
    }
    void LiftBalls() { for (int i = stamps.Count - 1; i >= 0; i--) Restore(stamps[i]); }
}
