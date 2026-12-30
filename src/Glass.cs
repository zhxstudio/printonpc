using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Windows.Forms;

// Стеклянная панель: фон размыт в середине и преломляется у краёв
static class PanelGlass
{
    public static Bitmap Current;

    public static void Under(Graphics g, Control c)
    {
        if (Current != null) g.DrawImage(Current, new Rectangle(-c.Left, -c.Top, Current.Width, Current.Height));
        else g.Clear(Color.FromArgb(28, 29, 37));
    }

    static int At(int[] s, int w, int h, float x, float y, int sh)
    {
        int ix = (int)(x + .5f), iy = (int)(y + .5f);
        if (ix < 0) ix = 0; else if (ix >= w) ix = w - 1;
        if (iy < 0) iy = 0; else if (iy >= h) iy = h - 1;
        return (s[iy * w + ix] >> sh) & 255;
    }

    static void Blur(int[] a, int[] o, int n, int step, int lines, int lstep, int r)
    {
        int div = 2 * r + 1;
        for (int l = 0; l < lines; l++)
        {
            int p = l * lstep, sr = 0, sg = 0, sb = 0;
            for (int k = -r; k <= r; k++) { int c = a[p + Math.Max(0, Math.Min(n - 1, k)) * step]; sr += (c >> 16) & 255; sg += (c >> 8) & 255; sb += c & 255; }
            for (int i = 0; i < n; i++)
            {
                o[p + i * step] = (sr / div << 16) | (sg / div << 8) | sb / div;
                int q = a[p + Math.Min(n - 1, i + r + 1) * step], z = a[p + Math.Max(0, i - r) * step];
                sr += ((q >> 16) & 255) - ((z >> 16) & 255); sg += ((q >> 8) & 255) - ((z >> 8) & 255); sb += (q & 255) - (z & 255);
            }
        }
    }

    public static void Build(int[] shot, int W, int H, int left, int top, int w, int h, float S)
    {
        int[] crop = new int[w * h], tmp = new int[w * h], soft = new int[w * h], res = new int[w * h];
        for (int y = 0; y < h; y++)
        {
            int sy = Math.Max(0, Math.Min(H - 1, y + top)) * W;
            for (int x = 0; x < w; x++) crop[y * w + x] = shot[sy + Math.Max(0, Math.Min(W - 1, x + left))];
        }
        int r = Math.Max(3, (int)(7 * S));
        Blur(crop, tmp, w, 1, h, w, r); Blur(tmp, soft, h, w, w, 1, r);
        Blur(soft, tmp, w, 1, h, w, r); Blur(tmp, soft, h, w, w, 1, r);

        float R = 20 * S, bev = 15 * S;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float px = x + .5f - w / 2f, py = y + .5f - h / 2f, qx = Math.Abs(px) - (w / 2f - R), qy = Math.Abs(py) - (h / 2f - R), nx, ny, d;
                if (qx > 0 && qy > 0) { float len = (float)Math.Sqrt(qx * qx + qy * qy); nx = qx / len; ny = qy / len; d = R - len; }
                else if (qx > qy) { nx = 1; ny = 0; d = R - qx; }
                else { nx = 0; ny = 1; d = R - qy; }
                if (px < 0) nx = -nx; if (py < 0) ny = -ny;
                float e = Math.Max(0, Math.Min(1, 1 - d / bev)), k = e * e * 26 * S;
                float line = Math.Max(0, 1 - Math.Abs(d - 1.2f * S) / (1.3f * S)) * (.18f + .75f * Math.Abs(nx * .55f + ny * .83f));
                int v = 0;
                for (int c = 0; c < 3; c++)
                {
                    int sh = 16 - c * 8; float kk = k * (.85f + .15f * c);      // красный, зелёный, синий гнутся по-разному
                    float sx = x - nx * kk, sy = y - ny * kk;
                    float m = At(soft, w, h, sx, sy, sh) * (1 - e) + At(crop, w, h, sx, sy, sh) * e;
                    m = m * (.46f + .3f * e) + (c == 2 ? 22 : 14) + 20 * (1 - y / (float)h) + line * 170;
                    v |= Math.Min(255, (int)m) << sh;
                }
                res[y * w + x] = v;
            }

        Bitmap b = new Bitmap(w, h, PixelFormat.Format32bppRgb);
        BitmapData bd = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppRgb);
        Marshal.Copy(res, 0, bd.Scan0, res.Length); b.UnlockBits(bd);
        Bitmap old = Current; Current = b; if (old != null) old.Dispose();
    }
}
