using System;
using System.IO;
using System.Reflection;

// Панорама настоящей фотостудии (Poly Haven, Studio Small 09, CC0), вшита в exe
class Studio
{
    int w, h; float[] px;       // линейный RGB
    float turn, gain; readonly float[] white = new float[3];

    public static Studio Load()
    {
        try
        {
            using (Stream s = Assembly.GetExecutingAssembly().GetManifestResourceStream("studio.hdr"))
            {
                if (s == null) return null;
                byte[] d = new byte[s.Length]; int n = 0, k;
                while (n < d.Length && (k = s.Read(d, n, d.Length - n)) > 0) n += k;
                Studio st = new Studio(); st.Parse(d); st.Tune(); return st;
            }
        }
        catch (Exception) { return null; }     // не прочиталась: останется нарисованная студия
    }

    static string Line(byte[] d, ref int p)
    {
        int a = p; while (d[p] != 10) p++;
        return System.Text.Encoding.ASCII.GetString(d, a, p++ - a).Trim();
    }

    void Parse(byte[] d)
    {
        int p = 0; while (Line(d, ref p).Length > 0) { }
        string[] size = Line(d, ref p).Split(' ');
        if (size[0] != "-Y" || size[2] != "+X") throw new InvalidDataException();
        h = int.Parse(size[1]); w = int.Parse(size[3]); px = new float[w * h * 3];
        byte[] row = new byte[w * 4];
        for (int y = 0; y < h; y++)
        {
            if (d[p] != 2 || d[p + 1] != 2 || (d[p + 2] << 8 | d[p + 3]) != w) throw new InvalidDataException();
            p += 4;
            for (int c = 0; c < 4; c++)
                for (int x = 0; x < w; )
                {
                    int n = d[p++];
                    if (n > 128) { byte v = d[p++]; for (n -= 128; n > 0; n--) row[c * w + x++] = v; }
                    else { if (n == 0) throw new InvalidDataException(); for (; n > 0; n--) row[c * w + x++] = d[p++]; }
                }
            for (int x = 0; x < w; x++)
            {
                int e = row[3 * w + x]; if (e == 0) continue;
                float f = (float)Math.Pow(2, e - 136);
                for (int c = 0; c < 3; c++) px[(y * w + x) * 3 + c] = row[c * w + x] * f;
            }
        }
    }

    float Lum(int i) { return px[i] * .3f + px[i + 1] * .59f + px[i + 2] * .11f; }

    // Разворачиваем студию главной лампой влево-вперёд, выравниваем яркость и слишком жёлтый свет
    void Tune()
    {
        float[] lum = new float[w * h]; double[] colSum = new double[w]; double r = 0, g = 0, b = 0;
        for (int y = 0; y < h; y++)
        {
            double area = Math.Sin((y + .5) / h * Math.PI);
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 3; lum[y * w + x] = Lum(i);
                r += px[i] * area; g += px[i + 1] * area; b += px[i + 2] * area;
                if (y > h / 8 && y < h / 2) colSum[x] += lum[y * w + x] * area;
            }
        }
        int best = 0; double top = -1; int win = w / 16;
        for (int x = 0; x < w; x++)
        {
            double s = 0; for (int k = -win; k <= win; k++) s += colSum[(x + k + w) % w];
            if (s > top) { top = s; best = x; }
        }
        turn = best / (float)w + .1f;          // лампа окажется примерно на 36 градусов левее взгляда
        Array.Sort(lum);
        gain = .2f / Math.Max(1e-5f, lum[lum.Length / 2]);
        double avg = (r + g + b) / 3;
        white[0] = (float)Math.Pow(avg / Math.Max(1e-9, r), .8); white[1] = (float)Math.Pow(avg / Math.Max(1e-9, g), .8); white[2] = (float)Math.Pow(avg / Math.Max(1e-9, b), .8);
    }

    // rx вправо, up вверх, rz к зрителю
    public void Sample(float rx, float up, float rz, float[] o)
    {
        double len = Math.Sqrt(rx * rx + up * up + rz * rz);
        double u = turn + Math.Atan2(rx, rz) / (2 * Math.PI), v = Math.Acos(Math.Max(-1, Math.Min(1, up / len))) / Math.PI;
        u -= Math.Floor(u);
        float fx = (float)(u * w - .5), fy = (float)(v * h - .5); if (fy < 0) fy = 0;
        int x = (int)Math.Floor(fx), y = Math.Min(h - 1, (int)fy); fx -= x; fy -= y;
        int x0 = (x + w) % w, x1 = (x + 1) % w, y1 = Math.Min(h - 1, y + 1);
        for (int c = 0; c < 3; c++)
        {
            float a = px[(y * w + x0) * 3 + c], b = px[(y * w + x1) * 3 + c], e = px[(y1 * w + x0) * 3 + c], f = px[(y1 * w + x1) * 3 + c];
            a += (b - a) * fx; e += (f - e) * fx;
            o[c] = (a + (e - a) * fy) * gain * white[c];
        }
    }
}
