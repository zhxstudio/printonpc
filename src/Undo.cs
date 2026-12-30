using System;
using System.Collections.Generic;

// Отмена: перед каждым штрихом запоминаем холст, хранятся последние 4 состояния
unsafe partial class Canvas
{
    class Shot { public float[] H, C; public int[] K; public byte[] S; }
    readonly List<Shot> past = new List<Shot>(), spare = new List<Shot>();

    public void Remember()
    {
        Shot s;
        if (past.Count >= 4) { s = past[0]; past.RemoveAt(0); }
        else if (spare.Count > 0) { s = spare[spare.Count - 1]; spare.RemoveAt(spare.Count - 1); }
        else { s = new Shot(); s.H = new float[W * H]; s.C = new float[W * H]; s.K = new int[W * H]; s.S = new byte[W * H]; }
        Buffer.BlockCopy(hgt, 0, s.H, 0, W * H * 4); Buffer.BlockCopy(cov, 0, s.C, 0, W * H * 4);
        Buffer.BlockCopy(col, 0, s.K, 0, W * H * 4); Buffer.BlockCopy(solid, 0, s.S, 0, W * H);
        past.Add(s);
    }

    public void Undo()
    {
        if (past.Count == 0) return;
        Shot s = past[past.Count - 1]; past.RemoveAt(past.Count - 1); spare.Add(s);
        Buffer.BlockCopy(s.H, 0, hgt, 0, W * H * 4); Buffer.BlockCopy(s.C, 0, cov, 0, W * H * 4);
        Buffer.BlockCopy(s.K, 0, col, 0, W * H * 4); Buffer.BlockCopy(s.S, 0, solid, 0, W * H);
        drips.Clear(); Array.Clear(wet, 0, wet.Length);
        for (int i = 0; i < dirty.Length; i++) dirty[i] = true;
    }
}
