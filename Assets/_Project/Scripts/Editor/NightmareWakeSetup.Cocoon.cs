using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using TheDelivery.FX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// O Casulo (2026-12-25): o receptáculo do Deus da ordem, pendurado na antena de cinco pontas, em cima do Receptor. Modelo: Blender/build_ritual_cocoon.py. Não há corpo dentro. Os cabos que entram nele vêm do mesmo sistema dos outros (NightmareWires), com o traçado escrito pelo script do modelo.
    /// </summary>
    static partial class NightmareWakeSetup
    {
        /// <summary>Altura do nó de cima. O casulo tem 3,1 m: a ponta fica a 3,2 m do chão.</summary>
        internal const float NoY = 6.35f;
        static readonly List<(float r, List<Vector3> p)> veins = new();
        static void ImportCocoon()
        {
            Import("RitualCocoon", false);
            Map("RitualCocoon_Cover.png", Kind.Data, 2048, false, TextureWrapMode.Repeat);
        }

        /// <summary>Do espaço do Blender (frente em -Y, Z para cima) para o da sala (u lado, y altura, z para o fundo), a partir do nó.</summary>
        static Vector3 Rig3(Vector3 b) => new(-b.x, NoY + b.z, b.y);

        static NightmareCocoon Cocoon(Transform cen)
        {
            var t = G("Casulo"); t.position = cen.position + Vector3.up * NoY; var co = t.gameObject.AddComponent<NightmareCocoon>(); var m = new Material(Find("RitualCocoon")); m.SetTexture("_Cover", Map("RitualCocoon_Cover.png", Kind.Data, 2048, false, TextureWrapMode.Repeat)); m = Keep(m, Dir + "RitualCocoon.mat");
            var b = G("Corpo", t); var src = Model("RitualCocoon").GetComponentInChildren<MeshFilter>(true); b.localRotation = src.transform.rotation; var mesh = src.sharedMesh; b.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh; var r = b.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.TwoSided;
            veins.Clear(); float N(string s) => float.Parse(s, CultureInfo.InvariantCulture); Vector3 lo = default, hi = default;
            foreach (var l in File.ReadAllLines(Dir + "RitualCocoon_Veins.txt"))
            {
                var w = l.Split(' '); if (w[0] == "caixa") { lo = new(N(w[1]), N(w[2]), N(w[3])); hi = new(N(w[4]), N(w[5]), N(w[6])); }
                else if (w[0] == "veia") { var p = new List<Vector3>(); for (int i = 2; i + 2 < w.Length; i += 3) p.Add(new Vector3(N(w[i]), N(w[i + 1]), N(w[i + 2]))); veins.Add((N(w[1]), p)); }
            }
            // confere que o modelo entrou na Unity com os eixos que os cabos supõem
            var want = new Bounds(); want.SetMinMax(Vector3.Min(new(-lo.x, lo.z, -lo.y), new(-hi.x, hi.z, -hi.y)), Vector3.Max(new(-lo.x, lo.z, -lo.y), new(-hi.x, hi.z, -hi.y))); var got = r.bounds; got.center -= t.position; float off = (want.center - got.center).magnitude + (want.size - got.size).magnitude; log.AppendLine((off > .02f ? "ERRO " : "") + $"casulo: {mesh.triangles.Length / 3} triângulos, {veins.Count} cabos, caixa {got.size:F2} no centro {got.center:F2}, diferença {off * 100f:F1} cm");
            // o clarão: um ponto dentro do fundo do casulo (acende o chão, a Clear e a névoa) e outro no meio, que tinge os cabos e a antena
            var red = new Color(1f, .27f, .20f); var low = Lamp(t, "ClaraoNoChao", LightType.Point, red, 30f, 10f); low.transform.localPosition = new Vector3(0, -2.55f, 0); { var va = low.gameObject.AddComponent<VolumetricAdditionalLight>(); va.Scattering = .10f; va.Anisotropy = .1f; va.Radius = .45f; } var high = Lamp(t, "ClaraoNoAlto", LightType.Point, red, 6.5f, 5.5f); high.transform.localPosition = new Vector3(0, -.95f, 0);
            var body = Src(G("Som", t), null, 1f, 4f, 60f, false); body.transform.localPosition = new Vector3(0, -1.6f, 0); var soul = Src(G("Consciencia", t), null, .5f, 3f, 45f, false);
            Object[] Clips(string n) => Enumerable.Range(1, 2).Select(i => (Object)Clip($"Nightmare_Cocoon{n}_0{i}")).Where(c => c).ToArray(); Set(co, (one, many, so) => { one("low", low); one("high", high); one("body", body); one("soul", soul); one("surge", Clip("Nightmare_CocoonSurge")); many("pulses", Clips("Pulse")); many("creaks", Clips("Tape")); many("souls", Clips("Souls")); }); return co;
        }

        /// <summary>Os cabos do casulo: do canto da antena mais perto, em barriga, até onde cada um encosta no corpo; dali o traçado é do modelo. E o que o segura.</summary>
        static void Feed(Rig rig, System.Func<int, float, float, Vector3> post, float cr, float cy)
        {
            float R(float a, float b) => rig.R(a, b); int bad = 0; float len = 0f; Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z).normalized;
            foreach (var (r, pts) in veins)
            {
                var p = pts.Select(Rig3).ToList(); var o = Flat(p[0]); int n = Enumerable.Range(0, 5).OrderBy(i => Vector3.Angle(Flat(post(i, 0, 1)), o)).First(); var a = post(n, cy + R(-.20f, .24f), cr - .01f); var near = p[0] + o * .16f + Vector3.up * .15f; var c = Rig.Hang(a, near, R(.10f, .42f), 16, R(-.22f, .22f)); for (int t = 0; t < 14 && Rig.Sees(c); t++) c = Rig.Hang(post((n + (t < 5 ? 0 : t % 2 == 0 ? 1 : 4)) % 5, cy + R(-.20f, .24f), cr - .01f), near, R(.02f, .42f), 16, R(-.4f, .4f)); c.AddRange(p); int kind = r > .0115f ? (rig.rs.NextDouble() < .7 ? 0 : 9) : (rig.rs.NextDouble() < .5 ? 2 : rig.rs.NextDouble() < .5 ? 3 : 0); rig.Add(c, r, kind, 0); if (Rig.Sees(c)) bad++; for (int i = 1; i < c.Count; i++) len += (c[i] - c[i - 1]).magnitude;
            }
            for (int i = 0; i < 5; i++) { var a = post(i, cy + .27f, cr - .02f); var o = Flat(a); var b = new Vector3(0, NoY + .032f, 0) + o * .086f; rig.Add(Rig.Hang(a, b, .035f, 14), .0062f, 5, 0); rig.Add(new List<Vector3> { b - o * .02f, b + o * .02f, b + o * .06f + Vector3.up * .006f, b + o * .10f + Vector3.up * .012f }, .0125f, 5, 0); }   // cinco cabos de aço, um de cada ponta da antena
            // a fita: sai dos rolos dos transmissores, esticada, e entra no corpo; é dela que ele é feito
            int tapes = 0; for (int i = 0; i < 4; i++)
            {
                Vector2 c = RackAt[i], d = -c.normalized, s = new(-d.y, d.x); bool b = i == 1 || i == 2; foreach (float k in new[] { -1f, 1f, .15f })
                {
                    bool top = Mathf.Abs(k) < .5f; float y0 = top ? 2.0f : b ? 1.538f : .678f, a0 = Mathf.Atan2(c.x, c.y) + k * .55f, y1 = NoY - R(1.55f, 2.45f); var from = new Vector3(c.x, 0, c.y) + new Vector3(d.x, 0, d.y) * (top ? .05f : .315f) + new Vector3(s.x, 0, s.y) * (k * (top ? 1f : .118f + .05f)) + Vector3.up * (y0 + (top ? 0f : .03f)); var to = new Vector3(Mathf.Sin(a0) * .40f, y1, Mathf.Cos(a0) * .40f); var p = Rig.Hang(from, to, R(.05f, .16f), 26); for (int q = 0; q < 14 && Rig.Sees(p); q++) { a0 += R(-.3f, .3f); to = new Vector3(Mathf.Sin(a0) * .40f, NoY - R(1.3f, 2.5f), Mathf.Cos(a0) * .40f); p = Rig.Hang(from, to, R(.03f, .3f), 26); } if (Rig.Sees(p)) { bad++; continue; } rig.Add(p, k > .5f ? .0127f : .0085f, 7, 0, .05f); tapes++;
                }
            }
            log.AppendLine($"energia do casulo: {veins.Count} cabos ({len:F0} m), 5 de aço, {tapes} fitas dos rolos; {bad} na frente das câmeras");
        }
    }
}
