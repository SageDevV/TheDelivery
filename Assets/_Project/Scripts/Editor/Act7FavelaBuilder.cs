using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// CASAS DE FAVELA PROCEDURAIS (Ato 7) — corpo em volumes com material PBR em escala real (tijolo baiano cru nos
    /// andares de cima, reboco pintado no térreo, lajes de concreto aparentes) + peças do kit <c>Act7FavelaParts</c>
    /// (janelas com grade, venezianas, portas, caixa d'água, ar-condicionado, parabólica, relógio de luz, botijão,
    /// vergalhões, guarda-corpo, calha, telhado de zinco, gatos de fiação). Fachada nos quatro lados.
    /// A casa é montada em espaço local (origem no centro da base, +Z = frente para a rua) e devolvida como lista de
    /// peças (malha + material + matriz) para o <see cref="Act7CityInfill"/> juntar por trecho.
    /// </summary>
    public static class Act7FavelaBuilder
    {
        public struct Piece { public Mesh mesh; public Material mat; public Matrix4x4 m; }

        public sealed class Materials
        {
            public Material brick, concrete, tin, rooftile, grime;
            public Material[] paints;
        }

        private const float FloorH = 2.85f;
        private static readonly Dictionary<Vector3Int, Mesh> BoxCache = new Dictionary<Vector3Int, Mesh>();
        public static readonly List<Mesh> CreatedMeshes = new List<Mesh>();

        public static void ResetCache() { BoxCache.Clear(); CreatedMeshes.Clear(); }

        /// <summary>Caixa unitária com UV em metros (tiles por metro), centrada na origem.</summary>
        public static Mesh UnitBox(Vector3 size, float tiles)
        {
            var key = new Vector3Int(Mathf.RoundToInt(size.x * 20f), Mathf.RoundToInt(size.y * 20f), Mathf.RoundToInt(size.z * 20f) + Mathf.RoundToInt(tiles * 1000f) * 100000);
            if (BoxCache.TryGetValue(key, out var cached)) return cached;
            var mesh = new Mesh { name = $"FVBox_{size.x:F2}x{size.y:F2}x{size.z:F2}" };
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var t = new List<int>();
            Vector3 h = size * 0.5f;
            void Face(Vector3 normal, Vector3 u, Vector3 w, float su, float sw)
            {
                int b = v.Count;
                Vector3 c = Vector3.Scale(normal, h);
                Vector3 hu = u * (su * 0.5f), hw = w * (sw * 0.5f);
                v.Add(c - hu - hw); v.Add(c + hu - hw); v.Add(c + hu + hw); v.Add(c - hu + hw);
                for (int i = 0; i < 4; i++) n.Add(normal);
                uv.Add(new Vector2(0, 0)); uv.Add(new Vector2(su * tiles, 0)); uv.Add(new Vector2(su * tiles, sw * tiles)); uv.Add(new Vector2(0, sw * tiles));
                t.Add(b); t.Add(b + 2); t.Add(b + 1); t.Add(b); t.Add(b + 3); t.Add(b + 2);
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, size.x, size.y);
            Face(Vector3.back, Vector3.right, Vector3.up, size.x, size.y);
            Face(Vector3.right, Vector3.forward, Vector3.up, size.z, size.y);
            Face(Vector3.left, Vector3.back, Vector3.up, size.z, size.y);
            Face(Vector3.up, Vector3.right, Vector3.forward, size.x, size.z);
            Face(Vector3.down, Vector3.left, Vector3.forward, size.x, size.z);
            mesh.SetVertices(v); mesh.SetNormals(n); mesh.SetUVs(0, uv); mesh.SetTriangles(t, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();
            BoxCache[key] = mesh; CreatedMeshes.Add(mesh);
            return mesh;
        }

        public sealed class House
        {
            public readonly List<Piece> pieces = new List<Piece>();
            public Vector3 colliderSize; public Vector3 colliderCenter;
        }

        /// <summary>Monta uma casa num lote w (largura da frente) × d (fundo), com <paramref name="floors"/> andares.</summary>
        public static House Build(float w, float d, int floors, System.Random rng, Materials mats, bool frontRow)
        {
            var H = new House();
            void Box(Vector3 center, Vector3 size, Material m, float tiles = 0.5f)
                => H.pieces.Add(new Piece { mesh = UnitBox(size, tiles), mat = m, m = Matrix4x4.Translate(center) });
            void Part(string name, Vector3 pos, Quaternion rot, Vector3? scale = null)
            {
                var mesh = Act7BakedKit.GetMesh(name);
                if (mesh == null) return;
                H.pieces.Add(new Piece { mesh = mesh, mat = Act7BakedKit.GetMaterial(name), m = Matrix4x4.TRS(pos, rot, scale ?? Vector3.one) });
            }
            double R() => rng.NextDouble();

            Material paint = mats.paints[rng.Next(mats.paints.Length)];
            // térreo pintado (às vezes), andares de cima no tijolo cru — a casa que foi crescendo
            Material groundMat = R() < 0.75 ? paint : mats.brick;
            bool rawUpper = R() < 0.7;
            float plinth = 0.35f;
            Box(new Vector3(0f, plinth * 0.5f, 0f), new Vector3(w + 0.10f, plinth, d + 0.10f), mats.concrete, 0.6f);
            float y = plinth;
            float topW = w, topD = d, topZ = 0f;
            for (int f = 0; f < floors; f++)
            {
                bool last = f == floors - 1;
                // último andar às vezes recuado na frente (vira laje/varanda)
                float setback = last && floors > 1 && R() < 0.35 ? Mathf.Min(2.2f, d * 0.35f) : 0f;
                float fd = d - setback, fz = -setback * 0.5f;
                Material wm = f == 0 ? groundMat : (rawUpper ? mats.brick : paint);
                Box(new Vector3(0f, y + FloorH * 0.5f, fz), new Vector3(w, FloorH, fd), wm, wm == mats.brick ? 0.55f : 0.45f);
                // laje aparente (cinta de concreto) saindo um pouco
                Box(new Vector3(0f, y + FloorH + 0.11f, 0f), new Vector3(w + 0.16f, 0.22f, d + 0.16f), mats.concrete, 0.6f);
                if (setback > 0f)
                {
                    // varanda na laje recuada: guarda-corpo de ferro na frente
                    for (float x = -w / 2f + 1.5f; x <= w / 2f - 1.5f + 0.01f; x += 3f)
                        Part("FV_Railing", new Vector3(x, y + FloorH + 0.22f, d / 2f - 0.05f), Quaternion.identity);
                }
                Facades(H, w, fd, fz, y, f, floors, frontRow, rng, Part);
                y += FloorH + 0.22f;
                topW = w; topD = d; topZ = 0f;
            }

            // cobertura
            double roof = R();
            if (roof < 0.45)
            {
                // laje com platibanda baixa + caixa d'água + vergalhões + parabólica (a laje "esperando o próximo andar")
                float ph = 0.55f + (float)R() * 0.45f;
                Box(new Vector3(0f, y + ph / 2f, topD / 2f - 0.08f), new Vector3(topW, ph, 0.16f), mats.brick, 0.55f);
                Box(new Vector3(0f, y + ph / 2f, -topD / 2f + 0.08f), new Vector3(topW, ph, 0.16f), mats.brick, 0.55f);
                Box(new Vector3(topW / 2f - 0.08f, y + ph / 2f, 0f), new Vector3(0.16f, ph, topD), mats.brick, 0.55f);
                Box(new Vector3(-topW / 2f + 0.08f, y + ph / 2f, 0f), new Vector3(0.16f, ph, topD), mats.brick, 0.55f);
                Part("FV_WaterTank", new Vector3((float)(R() - 0.5) * topW * 0.4f, y, -topD * 0.2f), Quaternion.Euler(0f, rng.Next(4) * 90f, 0f));
                foreach (var cx in new[] { -1, 1 })
                    foreach (var cz in new[] { -1, 1 })
                        if (R() < 0.6) Part("FV_Rebar", new Vector3(cx * (topW / 2f - 0.2f), y, cz * (topD / 2f - 0.2f)), Quaternion.Euler(0f, (float)R() * 360f, 0f));
                if (R() < 0.45) Part("FV_SatDish", new Vector3((float)(R() - 0.5) * topW * 0.6f, y, topD / 2f - 0.6f), Quaternion.Euler(0f, 180f + (float)(R() - 0.5) * 60f, 0f));
            }
            else if (roof < 0.85)
            {
                // telhado de zinco caindo para trás, sobre caibros (beiral na frente)
                float pitch = 7f + (float)R() * 5f;
                var rot = Quaternion.Euler(-pitch, 0f, 0f);
                Part("FV_TinRoof", new Vector3(0f, y + 0.25f, 0.1f), rot, new Vector3((topW + 0.5f) / 4f, 1f, (topD + 0.6f) / 3.2f));
                // empena de tijolo que segura a inclinação
                float rise = Mathf.Tan(pitch * Mathf.Deg2Rad) * topD * 0.5f;
                Box(new Vector3(-topW / 2f + 0.08f, y + 0.12f + rise * 0.5f, 0f), new Vector3(0.16f, 0.24f + rise, topD), mats.brick, 0.55f);
                Box(new Vector3(topW / 2f - 0.08f, y + 0.12f + rise * 0.5f, 0f), new Vector3(0.16f, 0.24f + rise, topD), mats.brick, 0.55f);
                if (R() < 0.5) Part("FV_WaterTank", new Vector3((float)(R() - 0.5) * topW * 0.4f, y + 0.25f + rise, -topD * 0.15f), Quaternion.identity);
            }
            else
            {
                // telhado de telha cerâmica em duas águas (cumeeira paralela à frente)
                float rise = Mathf.Min(1.4f, topD * 0.22f);
                float half = topD / 2f + 0.35f;
                float slope = Mathf.Sqrt(half * half + rise * rise);
                float ang = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
                H.pieces.Add(new Piece { mesh = UnitBox(new Vector3(topW + 0.6f, 0.14f, slope), 0.5f), mat = mats.rooftile, m = Matrix4x4.TRS(new Vector3(0f, y + rise * 0.5f, half * 0.5f - 0.17f), Quaternion.Euler(ang, 0f, 0f), Vector3.one) });
                H.pieces.Add(new Piece { mesh = UnitBox(new Vector3(topW + 0.6f, 0.14f, slope), 0.5f), mat = mats.rooftile, m = Matrix4x4.TRS(new Vector3(0f, y + rise * 0.5f, -half * 0.5f + 0.17f), Quaternion.Euler(-ang, 0f, 0f), Vector3.one) });
                // empenas em tijolo (escalonadas)
                for (int k = 0; k < 3; k++)
                {
                    float hk = rise * (k + 1) / 3f, dk = topD * (1f - (k + 0.5f) / 3.2f);
                    Box(new Vector3(-topW / 2f + 0.08f, y + hk - rise / 6f, 0f), new Vector3(0.16f, rise / 3f, dk), mats.brick, 0.55f);
                    Box(new Vector3(topW / 2f - 0.08f, y + hk - rise / 6f, 0f), new Vector3(0.16f, rise / 3f, dk), mats.brick, 0.55f);
                }
                y += rise;
            }

            H.colliderSize = new Vector3(w, y, d);
            H.colliderCenter = new Vector3(0f, y * 0.5f, 0f);
            return H;
        }

        private static void Facades(House H, float w, float d, float zc, float y0, int floor, int floors, bool frontRow,
                                    System.Random rng, System.Action<string, Vector3, Quaternion, Vector3?> part)
        {
            double R() => rng.NextDouble();
            void P(string n, Vector3 p, Quaternion q) => part(n, p, q, null);
            // quatro faces: (normal, largura da face, centro da face)
            var faces = new (Vector3 n, float len, Vector3 c, bool front)[]
            {
                (Vector3.forward, w, new Vector3(0f, 0f, zc + d / 2f), true),
                (Vector3.back, w, new Vector3(0f, 0f, zc - d / 2f), false),
                (Vector3.right, d, new Vector3(w / 2f, 0f, zc), false),
                (Vector3.left, d, new Vector3(-w / 2f, 0f, zc), false),
            };
            foreach (var f in faces)
            {
                var rot = Quaternion.LookRotation(f.n);
                Vector3 along = rot * Vector3.right;
                int slots = Mathf.Max(1, Mathf.FloorToInt(f.len / 2.4f));
                float step = f.len / slots;
                int doorSlot = f.front && floor == 0 ? rng.Next(slots) : -1;
                bool shopFront = f.front && floor == 0 && frontRow && f.len >= 5f && R() < 0.22 && Act7BakedKit.Has("Shutter");
                for (int s = 0; s < slots; s++)
                {
                    float a = -f.len / 2f + step * (s + 0.5f);
                    Vector3 basePt = f.c + along * a + Vector3.up * y0;
                    if (shopFront)
                    {
                        if (s == 0) P("Shutter", f.c + Vector3.up * y0 + f.n * 0.02f, rot);
                        continue;
                    }
                    if (s == doorSlot)
                    {
                        P(R() < 0.5 ? "FV_DoorWood" : "FV_DoorSteel", basePt + f.n * 0.0f, rot);
                        if (R() < 0.8) P("FV_MeterBox", basePt + along * 0.9f + Vector3.up * 1.2f, rot);
                        if (R() < 0.35) P("FV_GasCylinder", basePt + along * -0.85f + f.n * 0.35f, rot);
                        continue;
                    }
                    // fundos e laterais têm menos janelas (e mais basculantes)
                    double fill = f.front ? 0.92 : 0.55;
                    if (R() > fill) continue;
                    string win;
                    double r = R();
                    if (!f.front && r < 0.35) win = "FV_WinVent";
                    else if (r < 0.20) win = "FV_WinShutter";
                    else win = R() < 0.16 ? "FV_WinGrateLit" : "FV_WinGrate";
                    float sill = win == "FV_WinVent" ? 1.75f : 1.0f;
                    P(win, basePt + Vector3.up * sill, rot);
                    if (floor > 0 && R() < 0.12) P("FV_ACUnit", basePt + along * (step * 0.32f) + Vector3.up * 1.9f, rot);
                }
                if (floor == floors - 1 && !f.front && R() < 0.5)
                    P("FV_Downpipe", f.c + along * (f.len / 2f - 0.25f) + Vector3.up * 0.0f, rot);
                if (floor == floors - 1 && f.front && R() < 0.4)
                    P("FV_WireBundle", f.c + along * ((float)(R() - 0.5) * f.len * 0.7f) + Vector3.up * (y0 + FloorH - 0.1f), rot);
            }
        }
    }
}
