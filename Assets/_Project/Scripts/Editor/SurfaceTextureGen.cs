using System;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Texturas SEM EMENDA (o ruído é periódico) para pisos e revestimentos do prédio (2026-11-24): azulejo, porcelanato,
    /// laminado, granito, cerâmica de área externa, pintura de rodameio, asfalto e piso de concreto. Cada uma sai como
    /// base_color + normal + metallic_smoothness (R metal, A suavidade) e vira um material URP Lit.
    /// Uma textura cobre <c>meters</c> metros (as malhas de revestimento usam UV em metros / meters).
    /// </summary>
    public static class SurfaceTextureGen
    {
        public const string Dir = "Assets/_Project/Materials/Surfaces";

        public enum Kind { SquareTile, Subway, Planks, Granite, Wainscot, Asphalt, Pavers, Marble, Concrete, Plaster, HullPlate, DeckPlate, Gravel }

        public sealed class Spec
        {
            public string name; public Kind kind; public int size = 1024; public float meters = 1f;
            public float tile = 0.2f, tileH = 0.2f;     // medidas da peça (m)
            public float grout = 0.003f;                // junta (m)
            public Color a, b, groutColor;              // tons da peça (sorteados entre a e b) e da junta
            public float smooth = 0.6f, groutSmooth = 0.15f, variation = 0.06f, speckle = 0f, bump = 1f;
            public int seed = 1;
            // chapas de aço do navio (Ato 5): metálico (canal R) e ferrugem/escorridos
            public float metal = 0f, rust = 0f, streaks = 0f;
            public Color rustColor = new Color(0.32f, 0.15f, 0.07f, 1f);
        }

        // ------------------------------------------------------------------ ruído periódico
        private static float Hash(int x, int y, int seed)
        {
            unchecked
            {
                uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
                h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
                return (h & 0xffffff) / 16777215f;
            }
        }
        private static float Smooth(float t) => t * t * (3f - 2f * t);
        private static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Smooth(x - x0), fy = Smooth(y - y0);
            int Wrap(int v) => ((v % period) + period) % period;
            float h00 = Hash(Wrap(x0), Wrap(y0), seed), h10 = Hash(Wrap(x0 + 1), Wrap(y0), seed);
            float h01 = Hash(Wrap(x0), Wrap(y0 + 1), seed), h11 = Hash(Wrap(x0 + 1), Wrap(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fy);
        }
        /// <summary>fBm periódico: u,v em [0,1) da textura; baseCells = células na 1ª oitava (inteiro).</summary>
        public static float Fbm(float u, float v, int baseCells, int octaves, int seed, float stretchU = 1f, float stretchV = 1f)
        {
            float sum = 0f, amp = 0.5f, norm = 0f;
            int cu = Mathf.Max(1, Mathf.RoundToInt(baseCells * stretchU)), cv = Mathf.Max(1, Mathf.RoundToInt(baseCells * stretchV));
            for (int o = 0; o < octaves; o++)
            {
                int pu = cu << o, pv = cv << o;
                // usa o período do eixo U para os dois (grade quadrada) quando iguais; senão, duas grades
                float n = pu == pv ? Value(u * pu, v * pv, pu, seed + o * 31) : Value2(u * pu, v * pv, pu, pv, seed + o * 31);
                sum += n * amp; norm += amp; amp *= 0.5f;
            }
            return sum / norm;
        }
        private static float Value2(float x, float y, int pu, int pv, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = Smooth(x - x0), fy = Smooth(y - y0);
            int Wu(int v) => ((v % pu) + pu) % pu; int Wv(int v) => ((v % pv) + pv) % pv;
            float h00 = Hash(Wu(x0), Wv(y0), seed), h10 = Hash(Wu(x0 + 1), Wv(y0), seed);
            float h01 = Hash(Wu(x0), Wv(y0 + 1), seed), h11 = Hash(Wu(x0 + 1), Wv(y0 + 1), seed);
            return Mathf.Lerp(Mathf.Lerp(h00, h10, fx), Mathf.Lerp(h01, h11, fx), fy);
        }

        /// <summary>Só regrava a textura se mudou: regravar um PNG idêntico que o Unity mantém mapeado dava IOException 1224.</summary>
        private static void WriteIfChanged(string path, byte[] bytes)
        {
            if (File.Exists(path))
            {
                var old = File.ReadAllBytes(path);
                if (old.Length == bytes.Length && System.Linq.Enumerable.SequenceEqual(old, bytes)) return;
            }
            File.WriteAllBytes(path, bytes);
        }

        // ------------------------------------------------------------------ geração
        public static Material Build(Spec s)
        {
            Directory.CreateDirectory(Dir);
            int N = s.size;
            var col = new Color[N * N]; var height = new float[N * N]; var gloss = new float[N * N];
            float[] metalMap = s.metal > 0f ? new float[N * N] : null; float curMetal = s.metal;
            float m = s.meters;
            int cellsU = Mathf.Max(1, Mathf.RoundToInt(m / s.tile)), cellsV = Mathf.Max(1, Mathf.RoundToInt(m / s.tileH));
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float u = (x + 0.5f) / N, v = (y + 0.5f) / N;           // 0..1 na textura
                float pu = u * m, pv = v * m;                            // metros
                Color c; float h, g;
                switch (s.kind)
                {
                    case Kind.SquareTile:
                    case Kind.Subway:
                    case Kind.Planks:
                    {
                        // grade de peças; Subway/Planks: fileiras alternadas deslocadas
                        float tw = m / cellsU, th = m / cellsV;
                        int row = Mathf.FloorToInt(pv / th);
                        float off = s.kind == Kind.SquareTile ? 0f : (s.kind == Kind.Subway ? (row % 2) * 0.5f * tw : ((row * 37) % 5) / 5f * tw);
                        float px = pu + off; int colIx = Mathf.FloorToInt(px / tw);
                        float lx = px - colIx * tw, ly = pv - row * th;
                        int ci = ((colIx % cellsU) + cellsU) % cellsU;
                        float rnd = Hash(ci, row, s.seed), rnd2 = Hash(ci + 17, row + 5, s.seed);
                        float edge = Mathf.Min(Mathf.Min(lx, tw - lx), Mathf.Min(ly, th - ly));
                        bool groutPix = edge < s.grout * 0.5f;
                        float bevel = Mathf.Clamp01((edge - s.grout * 0.5f) / 0.004f);
                        Color baseC = Color.Lerp(s.a, s.b, rnd);
                        float fine = Fbm(u, v, Mathf.RoundToInt(m * 40), 4, s.seed + 3);
                        if (s.kind == Kind.Planks)
                        {
                            // veio do laminado: ruído esticado ao longo da tábua (u)
                            float grain = Fbm(u, v, Mathf.RoundToInt(m * 3), 5, s.seed + 7, 1f, 14f);
                            float streak = Fbm(u, v, Mathf.RoundToInt(m * 2), 4, s.seed + 9, 1f, 60f);
                            baseC = Color.Lerp(baseC * 0.82f, baseC * 1.12f, grain * 0.6f + streak * 0.4f);
                            baseC *= 1f + (rnd2 - 0.5f) * 0.12f;
                        }
                        else
                        {
                            baseC *= 1f + (fine - 0.5f) * s.variation * 2f;
                            if (s.speckle > 0f) { float sp = Hash(x * 3 + 1, y * 3 + 2, s.seed); if (sp > 1f - s.speckle) baseC *= 0.75f; }
                        }
                        c = groutPix ? s.groutColor * (0.9f + 0.2f * fine) : baseC;
                        h = groutPix ? 0f : 0.6f + 0.4f * bevel + (fine - 0.5f) * 0.05f;
                        g = groutPix ? s.groutSmooth : s.smooth * (0.92f + 0.16f * fine);
                        break;
                    }
                    case Kind.Granite:
                    {
                        float tw = m / cellsU; int cx = Mathf.FloorToInt(pu / tw), cy = Mathf.FloorToInt(pv / tw);
                        float lx = pu - cx * tw, ly = pv - cy * tw;
                        float edge = Mathf.Min(Mathf.Min(lx, tw - lx), Mathf.Min(ly, tw - ly));
                        bool groutPix = edge < s.grout * 0.5f;
                        float big = Fbm(u, v, Mathf.RoundToInt(m * 6), 5, s.seed);
                        float sp = Hash(x, y, s.seed + 11), sp2 = Hash(x / 2, y / 2, s.seed + 13);
                        Color cc = Color.Lerp(s.a, s.b, big);
                        if (sp > 0.93f) cc = Color.Lerp(cc, Color.black, 0.65f);
                        else if (sp2 > 0.90f) cc = Color.Lerp(cc, Color.white, 0.45f);
                        c = groutPix ? s.groutColor : cc;
                        h = groutPix ? 0f : 0.8f;
                        g = groutPix ? s.groutSmooth : s.smooth;
                        break;
                    }
                    case Kind.Wainscot:
                    {
                        // rodameio pintado: v 0..1 = 0..altura; friso de madeira no topo (7%), rodapé em baixo (8%)
                        float roller = Fbm(u, v, Mathf.RoundToInt(m * 8), 4, s.seed, 1f, 0.5f);
                        c = s.a * (0.94f + roller * 0.1f); h = 0.5f; g = s.smooth;
                        if (v > 0.93f) { float t = (v - 0.93f) / 0.07f; c = s.b * (0.85f + 0.25f * Mathf.Sin(t * Mathf.PI)); h = 0.6f + 0.4f * Mathf.Sin(t * Mathf.PI); g = 0.45f; }
                        else if (v < 0.08f) { c = s.groutColor; h = 0.9f; g = 0.35f; }
                        break;
                    }
                    case Kind.Asphalt:
                    {
                        float big = Fbm(u, v, Mathf.RoundToInt(m * 0.75f), 4, s.seed);
                        float mid = Fbm(u, v, Mathf.RoundToInt(m * 6), 4, s.seed + 5);
                        float agg = Hash(x, y, s.seed + 21);
                        c = Color.Lerp(s.a, s.b, big * 0.6f + mid * 0.4f);
                        if (agg > 0.86f) c *= 1.35f; else if (agg < 0.08f) c *= 0.7f;
                        h = mid * 0.6f + (agg > 0.86f ? 0.4f : 0f); g = s.smooth * (0.6f + 0.8f * (1f - big));   // poças: partes mais lisas
                        break;
                    }
                    case Kind.Marble:
                    {
                        // porcelanato "mármore": peças grandes, veios largos por fBm deformado (cada peça desloca o
                        // veio, como placas cortadas de blocos diferentes) + veios finos; a = fundo, b = veio
                        float tw = m / cellsU; int cx = Mathf.FloorToInt(pu / tw), cy = Mathf.FloorToInt(pv / tw);
                        float lx = pu - cx * tw, ly = pv - cy * tw;
                        float edge = Mathf.Min(Mathf.Min(lx, tw - lx), Mathf.Min(ly, tw - ly));
                        bool groutPix = edge < s.grout * 0.5f;
                        int cix = ((cx % cellsU) + cellsU) % cellsU, ciy = ((cy % cellsU) + cellsU) % cellsU;
                        float rnd = Hash(cix, ciy, s.seed);
                        float w = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 2)), 5, s.seed + 1);
                        float w2 = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 6)), 4, s.seed + 5);
                        float t1 = (u * 2f + v) * cellsU + w * 3.2f + rnd * 4f;
                        float vein = Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(t1 * Mathf.PI)), 14f) * (0.45f + w2);
                        float t2 = (u * 3f - v * 2f) * cellsU * 2f + w2 * 5f + rnd * 7f;
                        vein += Mathf.Pow(1f - Mathf.Abs(Mathf.Sin(t2 * Mathf.PI)), 40f) * 0.45f;
                        Color cc = s.a * (0.95f + 0.1f * w) * (1f + (rnd - 0.5f) * s.variation);
                        cc = Color.Lerp(cc, s.b, Mathf.Clamp01(vein) * 0.75f);
                        float bevel = Mathf.Clamp01((edge - s.grout * 0.5f) / 0.003f);
                        c = groutPix ? s.groutColor : cc;
                        h = groutPix ? 0f : 0.7f + 0.3f * bevel;
                        g = groutPix ? s.groutSmooth : s.smooth * (0.95f + 0.05f * w2);
                        break;
                    }
                    case Kind.Concrete:
                    {
                        // cimento queimado / concreto: nuvens largas, manchas escuras, pontinhos de agregado
                        float big = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 1.5f)), 5, s.seed);
                        float mid = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 10)), 4, s.seed + 3);
                        float stain = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 3)), 4, s.seed + 7);
                        float sp = Hash(x, y, s.seed + 9);
                        c = Color.Lerp(s.a, s.b, big * 0.7f + mid * 0.3f);
                        if (stain > 0.62f) c *= Mathf.Lerp(1f, 0.82f, (stain - 0.62f) / 0.38f);
                        if (sp > 0.985f) c *= 0.7f; else if (sp < 0.01f) c *= 1.2f;
                        h = mid * 0.35f; g = s.smooth * (0.65f + 0.7f * (1f - stain));
                        break;
                    }
                    case Kind.Plaster:
                    {
                        // massa corrida pintada: quase lisa, rolo de tinta bem leve
                        float fine = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 30)), 4, s.seed);
                        float roller = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 4)), 3, s.seed + 2, 1f, 0.4f);
                        c = s.a * (0.965f + 0.04f * roller + 0.03f * fine);
                        h = fine * 0.25f; g = s.smooth * (0.9f + 0.2f * fine);
                        break;
                    }
                    case Kind.HullPlate:
                    case Kind.DeckPlate:
                    {
                        // chapas de aço soldadas (tile x tileH m) com rebites junto às emendas; ferrugem em manchas e
                        // escorrendo para baixo a partir das emendas; DeckPlate = chapa antiderrapante (losangos a 45°)
                        float tw = m / cellsU, th = m / cellsV;
                        int cx = Mathf.FloorToInt(pu / tw), cy = Mathf.FloorToInt(pv / th);
                        float lx = pu - cx * tw, ly = pv - cy * th;
                        int cix = ((cx % cellsU) + cellsU) % cellsU, ciy = ((cy % cellsV) + cellsV) % cellsV;
                        float rnd = Hash(cix, ciy, s.seed);
                        float edge = Mathf.Min(Mathf.Min(lx, tw - lx), Mathf.Min(ly, th - ly));
                        bool seam = edge < s.grout * 0.5f;
                        float weld = Mathf.Clamp01(1f - Mathf.Abs(edge - s.grout) / s.grout);        // cordão de solda
                        // rebites: fileira a 4 cm da emenda, a cada 12 cm
                        float rv = 0f;
                        if (s.kind == Kind.HullPlate)
                        {
                            const float rowOff = 0.04f, pitch = 0.12f, rr = 0.011f;
                            float dxe = Mathf.Min(lx, tw - lx), dye = Mathf.Min(ly, th - ly);
                            if (Mathf.Abs(dye - rowOff) < rr * 1.2f) { float q = Mathf.Repeat(lx, pitch) - pitch / 2; float d = Mathf.Sqrt(q * q + (dye - rowOff) * (dye - rowOff)); rv = Mathf.Max(rv, Mathf.Clamp01(1f - d / rr)); }
                            if (Mathf.Abs(dxe - rowOff) < rr * 1.2f) { float q = Mathf.Repeat(ly, pitch) - pitch / 2; float d = Mathf.Sqrt(q * q + (dxe - rowOff) * (dxe - rowOff)); rv = Mathf.Max(rv, Mathf.Clamp01(1f - d / rr)); }
                        }
                        float tread = 0f;
                        if (s.kind == Kind.DeckPlate)
                        {
                            const float cell = 0.04f;
                            int tx = Mathf.FloorToInt(pu / cell), ty = Mathf.FloorToInt(pv / cell);
                            float ux = pu / cell - tx - 0.5f, uy = pv / cell - ty - 0.5f;
                            float sgn = ((tx + ty) & 1) == 0 ? 1f : -1f;
                            float a = (ux + sgn * uy) * 0.7071f, b = (ux - sgn * uy) * 0.7071f;      // eixo do losango
                            float e = (a * a) / (0.36f * 0.36f) + (b * b) / (0.09f * 0.09f);
                            tread = Mathf.Clamp01(1f - e);
                            tread = Mathf.Sqrt(tread);
                        }
                        float big = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 1.5f)), 5, s.seed + 1);
                        float mid = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 8)), 4, s.seed + 2);
                        float fine = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 40)), 3, s.seed + 3);
                        // escorridos: ruído esticado na vertical, mais forte logo abaixo de uma emenda horizontal
                        float strk = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 3)), 4, s.seed + 4, 18f, 1f);
                        float belowSeam = Mathf.Clamp01(1f - (th - ly) / (th * 0.8f));               // v cresce para cima: perto do topo da chapa
                        float streak = Mathf.Clamp01((strk - 0.5f) * 4f) * s.streaks * (0.35f + 0.65f * belowSeam);
                        float rustM = Mathf.Clamp01((big * 0.6f + mid * 0.4f - (1f - s.rust * 0.55f)) * 4f);
                        rustM = Mathf.Max(rustM, Mathf.Clamp01(rv * 1.5f) * s.rust);                    // rebite enferrujado
                        rustM = Mathf.Max(rustM, weld * s.rust * 0.6f * mid);
                        Color paint = Color.Lerp(s.a, s.b, rnd * 0.5f + mid * 0.5f) * (0.92f + fine * 0.16f);
                        Color rustC = s.rustColor * (0.75f + fine * 0.5f);
                        c = Color.Lerp(paint, rustC, rustM);
                        c = Color.Lerp(c, s.rustColor * 0.55f, streak * 0.8f);
                        if (s.kind == Kind.DeckPlate) c = Color.Lerp(c, s.b * 1.25f, tread * 0.35f * (1f - rustM));  // topos gastos
                        if (seam) c = s.groutColor;
                        h = seam ? 0f : 0.55f + weld * 0.25f + rv * 0.4f + tread * 0.45f + (fine - 0.5f) * 0.06f + rustM * (mid - 0.5f) * 0.15f;
                        g = seam ? s.groutSmooth : Mathf.Lerp(s.smooth, 0.08f, rustM) + tread * 0.12f;
                        curMetal = s.metal * (1f - rustM * 0.85f) * (seam ? 0.3f : 1f);
                        break;
                    }
                    case Kind.Gravel:
                    {
                        // (2026-12-03, estação do Ato 6) BRITA: pedrinhas angulosas (células de Voronoi periódicas de ~tile m),
                        // cada uma com um tom entre a e b, bordas escuras, terra (groutColor) aparecendo entre elas e em
                        // manchas largas onde a brita rareou
                        float gx = pu / s.tile, gy = pv / s.tile; int ix = Mathf.FloorToInt(gx), iy = Mathf.FloorToInt(gy);
                        float f1 = 9f, f2 = 9f; int bx = 0, by = 0;
                        for (int oy = -1; oy <= 1; oy++)
                            for (int ox = -1; ox <= 1; ox++)
                            {
                                int cx = ix + ox, cy = iy + oy, wx = ((cx % cellsU) + cellsU) % cellsU, wy = ((cy % cellsU) + cellsU) % cellsU;
                                float jx = cx + 0.1f + 0.8f * Hash(wx, wy, s.seed), jy = cy + 0.1f + 0.8f * Hash(wx + 7, wy + 3, s.seed);
                                // distância "chebyshev + euclidiana" = pedras com faces (anguloso)
                                float dx = Mathf.Abs(gx - jx), dy = Mathf.Abs(gy - jy);
                                float d = Mathf.Lerp(Mathf.Sqrt(dx * dx + dy * dy), Mathf.Max(dx, dy) + 0.35f * Mathf.Min(dx, dy), 0.55f);
                                if (d < f1) { f2 = f1; f1 = d; bx = wx; by = wy; } else if (d < f2) f2 = d;
                            }
                        float gap = f2 - f1;
                        float soilPatch = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 0.5f)), 5, s.seed + 5);
                        float thin = Mathf.Clamp01((soilPatch - 0.56f) * 5f);               // onde a brita rareou
                        float rs = Hash(bx, by, s.seed + 1), rs2 = Hash(bx + 3, by + 9, s.seed + 2);
                        bool missing = rs2 < thin * 0.85f;
                        float stone = missing ? 0f : Mathf.Clamp01((gap - 0.03f) / 0.08f);
                        float fine = Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 60)), 3, s.seed + 3);
                        Color st = Color.Lerp(s.a, s.b, rs) * (0.85f + 0.3f * fine) * (rs2 > 0.93f ? 1.25f : 1f);
                        Color soil = s.groutColor * (0.8f + 0.4f * Fbm(u, v, Mathf.Max(1, Mathf.RoundToInt(m * 12)), 4, s.seed + 6));
                        c = Color.Lerp(soil, st, stone) * Mathf.Lerp(0.8f, 1f, Mathf.Clamp01(gap * 6f));
                        h = stone * (0.45f + 0.55f * Mathf.Sqrt(Mathf.Clamp01(gap * 2.2f))) + (fine - 0.5f) * 0.08f;
                        g = Mathf.Lerp(s.groutSmooth, s.smooth, stone) * (0.85f + 0.3f * fine);
                        break;
                    }
                    default: // Pavers: blocos de concreto com junta de areia
                    {
                        float tw = m / cellsU; int cx = Mathf.FloorToInt(pu / tw), cy = Mathf.FloorToInt(pv / tw);
                        float lx = pu - cx * tw, ly = pv - cy * tw;
                        float edge = Mathf.Min(Mathf.Min(lx, tw - lx), Mathf.Min(ly, tw - ly));
                        bool joint = edge < s.grout * 0.5f;
                        int cix = ((cx % cellsU) + cellsU) % cellsU, ciy = ((cy % cellsU) + cellsU) % cellsU;
                        float rnd = Hash(cix, ciy, s.seed);
                        float grain = Fbm(u, v, Mathf.RoundToInt(m * 25), 4, s.seed + 2);
                        float stain = Fbm(u, v, Mathf.RoundToInt(m * 2), 4, s.seed + 4);
                        c = joint ? s.groutColor : Color.Lerp(s.a, s.b, rnd) * (0.9f + grain * 0.2f) * (0.85f + stain * 0.2f);
                        h = joint ? 0f : 0.6f + 0.4f * Mathf.Clamp01((edge - s.grout * 0.5f) / 0.01f) + grain * 0.1f;
                        g = joint ? s.groutSmooth : s.smooth;
                        break;
                    }
                }
                int i = y * N + x; col[i] = c; height[i] = h; gloss[i] = Mathf.Clamp01(g);
                if (metalMap != null) metalMap[i] = curMetal;
            }

            string td = $"{Dir}/{s.name}";
            Directory.CreateDirectory(td);
            var baseT = new Texture2D(N, N, TextureFormat.RGBA32, true);
            baseT.SetPixels(col); baseT.Apply();
            WriteIfChanged($"{td}/base_color.png", baseT.EncodeToPNG());
            var nrm = new Color[N * N]; var ms = new Color[N * N];
            float k = s.bump * N / (s.meters * 300f);
            for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float hl = height[y * N + (x + N - 1) % N], hr = height[y * N + (x + 1) % N];
                float hd = height[((y + N - 1) % N) * N + x], hu = height[((y + 1) % N) * N + x];
                var n = new Vector3((hl - hr) * k, (hd - hu) * k, 1f).normalized;
                nrm[y * N + x] = new Color(n.x * 0.5f + 0.5f, n.y * 0.5f + 0.5f, n.z * 0.5f + 0.5f, 1f);
                float mtl = metalMap != null ? metalMap[y * N + x] : 0f;
                ms[y * N + x] = new Color(mtl, mtl, mtl, gloss[y * N + x]);
            }
            var nT = new Texture2D(N, N, TextureFormat.RGBA32, false, true); nT.SetPixels(nrm); nT.Apply();
            WriteIfChanged($"{td}/normal.png", nT.EncodeToPNG());
            var mT = new Texture2D(N, N, TextureFormat.RGBA32, false, true); mT.SetPixels(ms); mT.Apply();
            WriteIfChanged($"{td}/metallic_smoothness.png", mT.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(baseT); UnityEngine.Object.DestroyImmediate(nT); UnityEngine.Object.DestroyImmediate(mT);

            AssetDatabase.ImportAsset($"{td}/base_color.png");
            AssetDatabase.ImportAsset($"{td}/normal.png");
            AssetDatabase.ImportAsset($"{td}/metallic_smoothness.png");
            Setup($"{td}/base_color.png", TextureImporterType.Default, true);
            Setup($"{td}/normal.png", TextureImporterType.NormalMap, false);
            Setup($"{td}/metallic_smoothness.png", TextureImporterType.Default, false);

            string mp = $"{Dir}/{s.name}.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{td}/base_color.png"));
            mat.SetColor("_BaseColor", Color.white);
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{td}/normal.png")); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{td}/metallic_smoothness.png")); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Metallic", 1f); mat.SetFloat("_Smoothness", 1f);
            EditorUtility.SetDirty(mat);
            return mat;
        }

        private static void Setup(string path, TextureImporterType type, bool srgb)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) return;
            ti.textureType = type; ti.sRGBTexture = srgb; ti.wrapMode = TextureWrapMode.Repeat;
            ti.mipmapEnabled = true; ti.anisoLevel = 8; ti.maxTextureSize = 2048;
            ti.SaveAndReimport();
        }

        public static Color C(float r, float g, float b) => new Color(r, g, b, 1f);
    }
}
