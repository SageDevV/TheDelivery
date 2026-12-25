using System.Collections.Generic;
using System.Linq;
using TheDelivery.FX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// A aparelhagem da ordem (2026-12-24, pedido: "encher a sala de cabos", conceitos tecnológicos): quatro transmissores nas pontas do Receptor,
    /// cabos que saem de cada pilha de TV e se juntam em troncos até os terminais, uma antena de quadro pendurada sobre o símbolo, antenas nas
    /// TVs, cornetas e a marca nas colunas. Coordenadas do centro: u lado, z para o fundo, y altura.
    /// </summary>
    static partial class NightmareWakeSetup
    {
        static readonly Vector2[] RackAt = { new(4.66f, -1.5f), new(-4.66f, -1.5f), new(2.65f, 4.55f), new(-2.65f, 4.55f) };
        static readonly Vector2[] TermAt = { new(3.27f, -1.06f), new(-3.27f, -1.06f), new(2.23f, 3.86f), new(-2.23f, 3.86f) };
        static readonly List<(float u, float z, float y, float yaw, float span, float r, bool upright)> tops = new();
        static bool Clear4Rack(float u, float z) { var q = new Vector2(u, z); foreach (var c in RackAt) { var e = c.normalized; float t = Mathf.Clamp(Vector2.Dot(q, e), 3.5f, c.magnitude + .2f); if ((q - e * t).magnitude < (t > c.magnitude - .4f ? .72f : .56f)) return false; } return true; }

        sealed class Rig
        {
            public readonly List<Vector3> pts = new(); public readonly List<(int from, int count, float r, float flat, int kind, int group, float seed)> w = new(); public System.Random rs = new(41); public readonly List<(Vector2 p, float r)> stay = new();
            readonly Dictionary<(int, int), List<(Vector2 p, float y, float r)>> grid = new();
            public float R(float a, float b) => a + (float)rs.NextDouble() * (b - a);
            public int Kind() { double q = rs.NextDouble(); return q < .46 ? 0 : q < .62 ? 9 : q < .76 ? 1 : q < .89 ? 2 : 3; }
            /// <summary>Os cabos do chão são traçados do aparelho para o símbolo, mas a luz corre para o FIM do cabo: com isto ligado eles entram ao contrário e a consciência da vítima sai do símbolo para as TVs. Dali os do alto a levam à antena, e os do casulo, da antena para dentro dele.</summary>
            public bool back;
            public void Add(List<Vector3> p, float r, int kind, int group, float flat = 1f, float seed = -1f) { if (back) { p = new List<Vector3>(p); p.Reverse(); } w.Add((pts.Count, p.Count, r, flat, kind, group, seed < 0 ? (float)rs.NextDouble() : seed)); foreach (var q in p) pts.Add(new Vector3(Mathf.Round(q.x * 2000f) / 2000f, Mathf.Round(q.y * 2000f) / 2000f, -Mathf.Round(q.z * 2000f) / 2000f)); }

            /// <summary>Curva suave pelos pontos dados, com passo fixo.</summary>
            public static List<Vector3> Curve(IList<Vector3> k, float step)
            {
                var o = new List<Vector3>(); for (int i = 0; i < k.Count - 1; i++) { Vector3 a = k[Mathf.Max(i - 1, 0)], b = k[i], c = k[i + 1], d = k[Mathf.Min(i + 2, k.Count - 1)]; int n = Mathf.Max(2, Mathf.CeilToInt((c - b).magnitude / step)); for (int j = 0; j < n; j++) { float t = j / (float)n; o.Add(.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t)); } } o.Add(k[k.Count - 1]); return o;
            }

            /// <summary>Assenta no chão: desvia das velas e dos aparelhos e passa por cima dos cabos que já estão lá. y = altura mínima pedida em cada ponto.</summary>
            public List<Vector3> Floor(List<Vector3> p, float r, bool avoid = true, int freeEnds = 4)
            {
                int n = p.Count; if (avoid) for (int it = 0; it < 26; it++) { for (int i = freeEnds; i < n - freeEnds; i++) { var q = new Vector2(p[i].x, p[i].z); foreach (var (c, cr) in stay) { var d = q - c; float m = d.magnitude, need = cr + r; if (m < need) q = c + (m < 1e-4f ? Vector2.right : d / m) * need; } p[i] = new Vector3(q.x, p[i].y, q.y); } if (it < 23) for (int i = freeEnds; i < n - freeEnds; i++) { var a = (p[i - 1] + p[i + 1]) * .5f; p[i] = new Vector3(Mathf.Lerp(p[i].x, a.x, .45f), p[i].y, Mathf.Lerp(p[i].z, a.z, .45f)); } }
                var y = new float[n]; for (int i = 0; i < n; i++) { float lo = Mathf.Max(r + .001f, p[i].y); y[i] = lo; var q = new Vector2(p[i].x, p[i].z); int gx = Mathf.FloorToInt(q.x / .1f), gz = Mathf.FloorToInt(q.y / .1f); for (int a = -1; a <= 1; a++) for (int b = -1; b <= 1; b++) if (grid.TryGetValue((gx + a, gz + b), out var l)) foreach (var e in l) { float d = (e.p - q).magnitude, m = (e.r + r) * 1.02f; if (d < m) { float up = e.y + Mathf.Sqrt(m * m - d * d); if (up < .16f) y[i] = Mathf.Max(y[i], up); } } y[i] -= lo; }
                for (int i = 1; i < n; i++) y[i] = Mathf.Max(y[i], y[i - 1] - .38f * Flat(p[i], p[i - 1])); for (int i = n - 2; i >= 0; i--) y[i] = Mathf.Max(y[i], y[i + 1] - .38f * Flat(p[i], p[i + 1])); for (int k = 0; k < 2; k++) for (int i = 1; i < n - 1; i++) y[i] = Mathf.Max(y[i], (y[i - 1] + 2 * y[i] + y[i + 1]) * .25f);
                for (int i = 0; i < n; i++) { y[i] += Mathf.Max(r + .001f, p[i].y); p[i] = new Vector3(p[i].x, y[i], p[i].z); var key = (Mathf.FloorToInt(p[i].x / .1f), Mathf.FloorToInt(p[i].z / .1f)); if (!grid.TryGetValue(key, out var l)) grid[key] = l = new(); l.Add((new Vector2(p[i].x, p[i].z), y[i], r)); } return p;
            }
            static float Flat(Vector3 a, Vector3 b) => new Vector2(a.x - b.x, a.z - b.z).magnitude;

            /// <summary>Tronco: n cabos torcidos em volta de um miolo, com amarras de barbante.</summary>
            public void Trunk(List<Vector3> c, int n, float r, int group, float tie, bool floor, float seed)
            {
                float rb = n > 4 ? 3f * r : 2.3f * r; if (floor) c = Floor(c, rb, true, 3); float len = 0f; var at = new float[c.Count]; for (int i = 1; i < c.Count; i++) at[i] = len += (c[i] - c[i - 1]).magnitude; float tw = R(1.5f, 2.3f), ph = R(0, 6f); int rim = n > 4 ? n - 1 : n; float ro = n > 4 ? 2.02f * r : 1.42f * r;
                for (int k = 0; k < n; k++)
                {
                    var o = new List<Vector3>(); float wob = R(0, 9f); for (int i = 0; i < c.Count; i++) { Vector3 f = (c[Mathf.Min(i + 1, c.Count - 1)] - c[Mathf.Max(i - 1, 0)]).normalized, x = Vector3.Cross(Mathf.Abs(f.y) > .85f ? Vector3.forward : Vector3.up, f).normalized, u = Vector3.Cross(f, x); if (k >= rim) { o.Add(c[i]); continue; } float a = k * Mathf.PI * 2 / rim + at[i] * tw + ph, rr = ro * (1f + .10f * Mathf.Sin(at[i] * 5f + wob)); o.Add(c[i] + (x * Mathf.Cos(a) + u * Mathf.Sin(a)) * rr); }
                    Add(o, r * (k >= rim ? 1f : R(.86f, 1.04f)), Kind(), group, 1f, Mathf.Repeat(seed + k * .031f, 1f));
                }
                for (float s = R(.15f, .4f); s < len - .1f; s += tie * R(.8f, 1.2f)) { int i = System.Array.FindIndex(at, q => q >= s); if (i < 1 || i > c.Count - 2) continue; Vector3 f = (c[i + 1] - c[i - 1]).normalized; for (int q = 0; q < 3; q++) { var m = c[i] + f * ((q - 1) * .009f); Add(new List<Vector3> { m - f * .0045f, m - f * .002f, m + f * .002f, m + f * .0045f }, rb * (q == 1 ? 1.06f : 1.03f), 8, group); } }
            }
            /// <summary>Tapa o símbolo visto pelas câmeras de cima do ritual, ou cruza o caminho dela na altura do corpo?</summary>
            public static bool Blocks(List<Vector3> p)
            {
                for (int i = 0; i < p.Count; i++) for (int s = 0; s < 4; s++) { var q = i + 1 < p.Count ? Vector3.Lerp(p[i], p[i + 1], s / 4f) : p[i]; float r = new Vector2(q.x, q.z - .05f).magnitude; foreach (float h in new[] { 6.40f, 5.9f, 5.3f, 4.7f, 3.3f, 2.4f }) if (q.y > .25f && q.y < h && r * h / (h - q.y) < 4.15f) return true; if (Mathf.Abs(q.x) < 1.25f && q.y > .12f && q.y < 2.5f && q.z > -11f && q.z < 13.6f) return true; }
                return false;
            }
            /// <summary>As câmeras do ritual que olham de cima para a Clear (NightmareRitual.Above; o lado do ritual é o contrário de u): passa um cabo entre elas e o meio do símbolo?</summary>
            static readonly (Vector3 at, Vector3[] see)[] Cams = { (new(2.15f, 6.0f, -2.0f), All), (new(1.95f, 5.5f, -2.2f), All), (new(1.75f, 5.1f, -2.35f), All), (new(-.42f, 4.6f, -1.5f), new Vector3[] { new(0, 0, 0), new(0, .1f, -.3f), new(0, 1.5f, 0) }), (new(-.75f, 3.05f, -3.05f), Body), (new(-.35f, 3.35f, -2.6f), Body) };
            static Vector3[] All => new Vector3[] { new(0, 0, 0), new(.9f, 0, 0), new(-.9f, 0, 0), new(0, 0, .9f), new(0, 0, -.7f), new(0, 3.6f, 0), new(0, 4.5f, 0) }; static Vector3[] Body => new Vector3[] { new(0, 3.4f, 0), new(0, 4.0f, 0), new(0, 4.6f, 0), new(0, 5.2f, 0), new(0, 5.8f, 0) };
            public static bool Sees(List<Vector3> p)
            {
                for (int i = 0; i < p.Count; i++) for (int s = 0; s < 4; s++) { var q = i + 1 < p.Count ? Vector3.Lerp(p[i], p[i + 1], s / 4f) : p[i]; foreach (var (c, see) in Cams) { var d = q - c; float m = d.magnitude; if (m < .55f) return true; foreach (var t in see) { var e = t - c; if (m < e.magnitude - .75f && Vector3.Angle(d, e) < 8f) return true; } } }
                return false;
            }
            /// <summary>Pendurado entre dois pontos, com barriga.</summary>
            public static List<Vector3> Hang(Vector3 a, Vector3 b, float sag, int n, float side = 0f) { var o = new List<Vector3>(); var s = Vector3.Cross(Vector3.up, b - a).normalized; for (int i = 0; i <= n; i++) { float t = i / (float)n, e = 4 * t * (1 - t); o.Add(Vector3.Lerp(a, b, t) + Vector3.down * (sag * e) + s * (side * e)); } return o; }
        }

        static NightmareRitualTech Tech(Transform cen, Transform wall, Transform candles, NightmareCocoon cocoon)
        {
            var mark = Sigil(); var t = G("Aparelhagem"); t.position = cen.position; var tech = t.gameObject.AddComponent<NightmareRitualTech>(); var rig = new Rig(); float R(float a, float b) => rig.R(a, b); Vector3 V(Vector2 q, float y) => new(q.x, y, q.y);
            // ---------------- os materiais
            var bodies = Enumerable.Range(0, 3).Select(i => Prop("RitualTech" + i, 4096, .42f, 0f)).ToArray(); var body = bodies[0]; Material Dial(int k, string n, float gain) { var m = new Material(Shader.Find("TheDelivery/RitualDial")); m.SetFloat("_Kind", k); m.SetFloat("_Gain", gain); m.SetTexture("_Sigil", mark); return Keep(m, Dir + n + ".mat"); }
            var dial = new Dictionary<string, Material> { { "TechValve", Dial(0, "RitualValve", 1.7f) }, { "TechScope", Dial(1, "RitualScope", 1.25f) }, { "TechMeter", Dial(2, "RitualMeter", 1f) }, { "TechPilot", Dial(3, "RitualPilot", 1.6f) } };
            Material[] Mat(string part) => Model("RitualTech").GetComponentsInChildren<MeshRenderer>(true).First(x => x.name == part).sharedMaterials.Select(m => m && dial.TryGetValue(m.name.Split('.')[0].Split(' ')[0], out var d) ? d : m && m.name.StartsWith("TechBaked") ? bodies[m.name["TechBaked".Length] - '0'] : body).ToArray();
            Transform Put(string part, Transform p, Vector3 at, Quaternion q, float s = 1f) { var g = G(part, p); g.localPosition = new Vector3(at.x, at.y, -at.z); g.rotation = q * PartTurn("RitualTech", part); g.localScale = Vector3.one * s; g.gameObject.AddComponent<MeshFilter>().sharedMesh = Part("RitualTech", part); var r = g.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterials = Mat(part); r.shadowCastingMode = ShadowCastingMode.Off; return g; }
            Quaternion Face(Vector2 d) => Quaternion.LookRotation(new Vector3(d.x, 0, -d.y));   // direção no plano (u, z)

            // ---------------- os quatro transmissores, de frente para o símbolo
            var reels = new List<Object>(); var warm = new List<Object>(); var bb = Part("RitualTech", "Rack_A").bounds; log.AppendLine($"rack {bb.size:F2}, centro {bb.center:F2}, giro {PartTurn("RitualTech", "Rack_A").eulerAngles:F0}");
            for (int i = 0; i < 4; i++)
            {
                var c = RackAt[i]; var q = Face(-c.normalized) * Quaternion.Euler(0, R(-5f, 5f), 0); bool b = i == 1 || i == 2; string n = b ? "Rack_B" : "Rack_A"; var g = G("Transmissor" + i, t); g.localPosition = new Vector3(c.x, 0, -c.y); g.rotation = q; var o = Put(n, g, Vector3.zero, q); var bx = g.gameObject.AddComponent<BoxCollider>(); bx.center = new Vector3(0, .99f, 0); bx.size = new Vector3(.62f, 1.98f, .56f);
                o.localPosition = new Vector3(0, 0, .26f); var sh = G("Sombra", g); sh.localPosition = new Vector3(0, .99f, 0); sh.localScale = new Vector3(.58f, 1.96f, .50f); sh.gameObject.AddComponent<MeshFilter>().sharedMesh = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var sr = sh.gameObject.AddComponent<MeshRenderer>(); sr.sharedMaterial = body; sr.shadowCastingMode = ShadowCastingMode.ShadowsOnly;
                foreach (float s in new[] { -1f, 1f }) { var rl = Put("Rolo", g, Vector3.zero, q); rl.localPosition = new Vector3(s * .118f, b ? 1.538f : .678f, .26f + .041f); reels.Add(rl); }
                var l = Lamp(g, "Valvulas", LightType.Point, new Color(1f, .56f, .22f), .30f, 1.8f); l.transform.localPosition = new Vector3(0, b ? .62f : 1.21f, .52f); warm.Add(l);
                rig.stay.Add((c, .44f)); { var st = Quad("Marca", g, .30f); st.localPosition = new Vector3((i % 2 == 0 ? -1f : 1f) * .3035f, 1.32f, 0); st.localRotation = Quaternion.LookRotation(new Vector3(i % 2 == 0 ? 1f : -1f, 0, 0)); }
            }
            // ---------------- os terminais de porcelana nas pontas do símbolo
            for (int i = 0; i < 4; i++) { Put("Terminal", t, V(TermAt[i], 0f), Quaternion.Euler(0, R(0, 90), 0)); rig.stay.Add((TermAt[i], .11f)); }
            foreach (Transform c in candles) { var q = t.InverseTransformPoint(c.position); rig.stay.Add((new Vector2(q.x, -q.z), .085f * c.localScale.x)); }
            foreach (var c in new[] { new Vector2(-1.30f, -2.45f), new Vector2(-2.72f, -2.25f) }) rig.stay.Add((c, .30f));   // de onde as câmeras do ritual olham
            foreach (var p in LoosePts) rig.stay.Add((new Vector2(p.x, p.y), .40f));

            // ---------------- os troncos: dos transmissores aos terminais, da entrada até as pontas
            Vector3 Lug(int i, float a, float y = .131f) => V(TermAt[i], 0f) + new Vector3(Mathf.Sin(a) * .055f, y, Mathf.Cos(a) * .055f);
            rig.back = true;
            for (int i = 0; i < 4; i++)
            {
                Vector2 c = RackAt[i], d = -c.normalized, s = new(-d.y, d.x), e = TermAt[i]; float w = i % 2 == 0 ? 1f : -1f; var a = c + d * .24f; float A = Mathf.Atan2(-d.x, -d.y);
                rig.Trunk(Rig.Curve(new[] { V(a + s * .12f * w, .10f), V(a + d * .10f + s * .13f * w, .034f), V(Vector2.Lerp(a, e, .42f) + s * .20f * w, .034f), V(Vector2.Lerp(a, e, .72f) + s * .10f * w, .034f), V(e - d * .15f + s * .02f * w, .06f), Lug(i, A) }, .05f), 5, .0105f, 0, .45f, true, .10f + i * .21f);
                for (int k = 0; k < 3; k++) { float aa = A + (k - 1) * .8f + .3f; var p = Rig.Curve(new[] { V(a - s * (.05f + .07f * k) * w, .09f), V(a + d * .12f - s * (.08f + .10f * k) * w, .01f), V(Vector2.Lerp(a, e, .5f) - s * (.16f + .11f * k) * w, .01f), V(e - d * .12f - s * (.06f + .05f * k) * w, .02f), Lug(i, aa) }, .05f); rig.Add(rig.Floor(p, .008f, true, 3), .008f, 2 + k % 2, 0); }
            }
            rig.back = false; foreach (float s in new[] { 1f, -1f })
            {   // as veias que levam o olhar da porta até o símbolo
                int i = s > 0 ? 0 : 1; for (int k = 0; k < 2; k++) { float o = k * .19f; var p = Rig.Curve(new[] { new Vector3(s * (2.02f + o), 3.4f, -11.40f), new Vector3(s * (2.00f + o), .55f, -11.38f), new Vector3(s * (1.98f + o), .05f, -11.10f), new Vector3(s * (1.72f + o + .12f * k), .04f, -9.6f), new Vector3(s * (2.02f + o), .04f, -7.9f), new Vector3(s * (1.66f + o * 1.4f), .04f, -6.1f), new Vector3(s * (1.98f + o), .04f, -4.7f), new Vector3(s * (2.72f + o * .6f), .04f, -3.55f), new Vector3(s * (3.32f + o * .4f), .04f, -2.35f), new Vector3(s * (3.40f + o * .3f), .05f, -1.45f), Lug(i, s * (2.4f + .7f * k)) }, .07f); rig.Trunk(p, k == 0 ? 7 : 4, k == 0 ? .0125f : .0100f, 0, .95f, true, .33f + s * .11f + k * .4f); }
                // o terra: do traço de baixo do símbolo, malha de cobre
                var g = Rig.Curve(new[] { new Vector3(s * .30f, .012f, -3.86f), new Vector3(s * .62f, .012f, -4.12f), new Vector3(s * 1.4f, .012f, -4.22f), new Vector3(s * 2.3f, .012f, -3.75f), new Vector3(s * 3.1f, .012f, -2.6f), new Vector3(s * 3.45f, .012f, -1.6f), Lug(i, s * 1.7f, .128f) }, .06f); rig.Add(rig.Floor(g, .010f, true, 3), .010f, 4, 0);
            }
            // ---------------- um cabo (ou dois) de cada pilha: sai de trás, passa pelo vão, corre em volta do círculo e se prende na ponta mais perto
            int fromTvs = 0; var near = tops.Where(q => q.r < 6.6f).OrderBy(q => q.r).ToList(); var solid = tops.Where(q => q.r < 6.6f).Select(q => (new Vector2(q.u, q.z), q.span * .5f)).ToList(); int st0 = rig.stay.Count;
            rig.back = true; foreach (var s in near) for (int k = 0; k < (s.r < 5f ? 2 : 1); k++)
            {
                float a = Mathf.Atan2(s.u, s.z), sg = (k == 0 ? 1f : -1f) * (Mathf.Repeat(s.yaw * 7f, 1f) < .5f ? 1f : -1f); int best = 0; float bd = 99f; for (int i = 0; i < 4; i++) { if (TermAt[i].x * s.u < 0) continue; float d = Mathf.Abs(Mathf.DeltaAngle(a * Mathf.Rad2Deg, Mathf.Atan2(TermAt[i].x, TermAt[i].y) * Mathf.Rad2Deg)); if (d < bd) { bd = d; best = i; } } if (rig.rs.NextDouble() < .22) best = (best + 2) % 4;
                float ta = Mathf.Atan2(TermAt[best].x, TermAt[best].y), da = Mathf.DeltaAngle(a * Mathf.Rad2Deg, ta * Mathf.Rad2Deg) * Mathf.Deg2Rad, side = a + sg * (s.span * .5f + .07f) / s.r; Vector2 Pol(float r, float an) => new(Mathf.Sin(an) * r, Mathf.Cos(an) * r); var c = new Vector2(s.u, s.z); float run = R(3.38f, 3.86f), rad = R(.0052f, .0088f); var ks = new List<Vector3> { V(Pol(s.r + .22f, a + sg * s.span * .3f / s.r), R(.22f, .42f)), V(Pol(s.r + .20f, side), .05f), V(Pol(s.r - .30f, side), .01f) };
                int m = Mathf.Max(2, Mathf.CeilToInt(Mathf.Abs(da) * 3.6f / .42f)); for (int j = 1; j < m; j++) { float f = j / (float)m; ks.Add(V(Pol(Mathf.Lerp(run, TermAt[best].magnitude - (best < 2 ? -.12f : .15f), f * f) + R(-.13f, .13f), side + (ta - side + Mathf.Round((side - ta) / (2 * Mathf.PI)) * 2 * Mathf.PI) * f), .01f)); }
                float la = R(0, 6.28f); ks.Add(V(TermAt[best], 0) + new Vector3(Mathf.Sin(la) * .17f, .02f, Mathf.Cos(la) * .17f)); ks.Add(Lug(best, la)); rig.stay.RemoveRange(st0, rig.stay.Count - st0); foreach (var q in solid) if ((q.Item1 - c).sqrMagnitude > .01f) rig.stay.Add((q.Item1, q.Item2 + .01f)); rig.Add(rig.Floor(Rig.Curve(ks, .06f), rad, true, 4), rad, rig.Kind(), 0); fromTvs++;
            } rig.back = false;
            rig.stay.RemoveRange(st0, rig.stay.Count - st0);
            // ---------------- fita magnética derramada ao pé dos gravadores
            for (int i = 0; i < 4; i++) { Vector2 c = RackAt[i] - RackAt[i].normalized * .47f; var sd = new Vector2(-c.y, c.x).normalized * (i % 2 == 0 ? -.27f : .27f); c += sd; var p = new List<Vector3>(); float a = R(0, 6), rr = .1f, f1 = R(1.7f, 2.9f), f2 = R(3.1f, 4.7f); for (int k = 0; k < 420; k++) { a += .15f; rr = .13f + .075f * Mathf.Sin(a * .37f + f1) + .055f * Mathf.Sin(a * 1.13f * f2); p.Add(V(c + new Vector2(Mathf.Sin(a + Mathf.Sin(a * .21f)) * rr, Mathf.Cos(a) * rr), .004f + .055f * Mathf.Pow(.5f + .5f * Mathf.Sin(a * f1), 2) * Mathf.Exp(-rr * 4f) + k * .00006f)); } rig.Add(p, .0032f, 7, 0, .12f); }

            // ---------------- a antena de quadro: cinco lados, como a estrela, pendurada sobre ela; o fio de cobre dá nove voltas
            const float CR = 3.12f, CY = 6.62f; Vector3 Post(int i, float y, float r = CR) { float a = (180f + 72f * i) * Mathf.Deg2Rad; return new Vector3(Mathf.Sin(a) * r, y, Mathf.Cos(a) * r); }
            for (int j = 0; j < 9; j++) { var p = new List<Vector3>(); for (int i = 0; i <= 5; i++) { var a = Post(i % 5, CY + (j - 4) * .042f); if (i > 0) { var b = p[p.Count - 1]; for (int q = 1; q < 6; q++) p.Add(Vector3.Lerp(b, a, q / 6f) + Vector3.down * (.012f * Mathf.Sin(Mathf.PI * q / 6f))); } p.Add(a); } rig.Add(p, .0066f, 4, 1); }
            for (int i = 0; i < 5; i++) { rig.Add(new List<Vector3> { Post(i, CY - .27f, CR - .012f), Post(i, CY, CR - .012f), Post(i, CY + .30f, CR - .012f) }, .026f, 6, 1); rig.Add(new List<Vector3> { Post(i, CY + .30f), Post(i, CY + 1.2f, 2.98f), Post(i, SalaH - .02f, 2.85f) }, .0055f, 5, 1); rig.Add(Rig.Hang(Post(i, CY + .02f), Post((i + 2) % 5, CY + .02f), .05f, 10), .0058f, 4, 1); }   // por dentro, a estrela em fio
            Feed(rig, (i, y, r) => Post(i, y, r), CR, CY);
            int drapes = 0, vetoed = 0; int AirKind() { double q = rig.rs.NextDouble(); return q < .34 ? 0 : q < .62 ? 1 : q < .80 ? 2 : 3; }
            int Near(Vector2 c) => Enumerable.Range(0, 5).OrderBy(i => (new Vector2(Post(i, 0).x, Post(i, 0).z) - c).sqrMagnitude).First();
            for (int i = 0; i < 4; i++) { var c = RackAt[i]; var e = c.normalized; int n = Near(c); var b = Post(n, CY - .22f); var a = V(c + e * .06f, 1.99f); rig.Trunk(Rig.Curve(new[] { a, a + V(e * .16f, .26f), Vector3.Lerp(a, b, .45f) + V(e * .62f, -.10f), Vector3.Lerp(a, b, .8f) + V(e * .30f, -.12f), b }, .09f), 5, .0100f, 1, 1.1f, false, .17f * i); }
            // troncos grossos do alto da parede da entrada, das colunas e do forro até a antena: passam por cima de quem chega, contra o facho
            foreach (var (u, z, y, post) in new[] { (-5.2f, -11.4f, 7.4f, 4), (-2.6f, -11.4f, 7.9f, 0), (-.7f, -11.4f, 7.1f, 0), (1.5f, -11.4f, 8.0f, 0), (3.4f, -11.4f, 7.3f, 1), (6.4f, -11.4f, 7.8f, 1), (-12.4f, -3f, 6.2f, 4), (12.4f, -4f, 6.6f, 1), (-12.4f, 5f, 6.8f, 3), (12.4f, 4f, 6.1f, 2), (-7.05f, -7.3f, 5.4f, 4), (7.05f, -7.3f, 5.9f, 1), (-7.05f, 0f, 5.9f, 4), (7.05f, 0f, 5.3f, 1), (-7.05f, 8f, 5.8f, 3), (7.05f, 8f, 5.4f, 2) })
            {
                var a = new Vector3(u, y, z); var b = Post(post, CY + R(-.18f, .10f)); int nn = rig.rs.NextDouble() < .5 ? 7 : 5; float sag = (a - b).magnitude * R(.13f, .24f); var c = Rig.Hang(a, b, sag, 60, R(-.5f, .5f)); for (int t2 = 0; t2 < 12 && (Rig.Blocks(c) || Rig.Sees(c)); t2++) c = Rig.Hang(a, b, sag *= .85f, 60, R(-.5f, .5f)); if (Rig.Blocks(c) || Rig.Sees(c)) { vetoed++; continue; } rig.Trunk(c, nn, R(.0105f, .0150f), 1, 1.3f, false, R(0, 1)); for (int k = 0; k < 2; k++) { var p = Rig.Hang(a + new Vector3(R(-.3f, .3f), R(-.2f, .2f), 0), Post(post, CY + R(-.24f, .24f)), sag * R(.7f, 1.35f), 28, R(-.9f, .9f)); if (Rig.Blocks(p) || Rig.Sees(p)) { vetoed++; continue; } rig.Add(p, R(.009f, .015f), AirKind(), 1); drapes++; }
            }
            for (int i = 0; i < 26; i++) { float u = R(-6.5f, 6.5f), z = R(-10.8f, -4.2f), w = R(.8f, 2.6f), an = R(0, 6.28f); var a = new Vector3(u, SalaH - .01f, z); rig.Add(Rig.Hang(a, new Vector3(Mathf.Clamp(u + Mathf.Sin(an) * w, -12, 12), SalaH - .01f, Mathf.Clamp(z + Mathf.Cos(an) * w, -11.3f, -3.6f)), R(.7f, 3.4f), 22), R(.009f, .017f), AirKind(), 1); drapes++; }   // alças que despencam do forro, sempre acima da cabeça
            // escorrem do alto das pilhas por cima das telas até o chão
            foreach (var s in tops.Where(q => q.r < 9.2f && q.y > .7f)) { if (rig.rs.NextDouble() < .34) continue; int nn = rig.rs.Next(1, 3); for (int k = 0; k < nn; k++) { var c = new Vector2(s.u, s.z); var dn = -c.normalized; var sd = new Vector2(-dn.y, dn.x); float o = R(-.42f, .42f) * s.span, o2 = o + R(-.30f, .30f), rr = R(.006f, .0115f), fr = .27f + rr; var ks = new List<Vector3> { V(c - dn * .16f + sd * o * .6f, s.y + rr + .012f), V(c + dn * .17f + sd * o, s.y + rr + .016f), V(c + dn * (fr + .02f) + sd * Mathf.Lerp(o, o2, .1f), s.y - .05f) }; int m = Mathf.Max(2, Mathf.RoundToInt(s.y / .5f)); for (int j = 1; j < m; j++) { float f = j / (float)m; ks.Add(V(c + dn * (fr + .035f + .03f * Mathf.Sin(j * 2.3f + o * 9)) + sd * (Mathf.Lerp(o, o2, f) + .035f * Mathf.Sin(j * 1.9f)), Mathf.Lerp(s.y, 0, f))); } ks.Add(V(c + dn * (fr + .05f) + sd * o2, rr + .03f)); ks.Add(V(c + dn * (fr + .20f) + sd * (o2 + .06f), rr + .001f)); ks.Add(V(c + dn * (fr + .24f) + sd * (o2 + R(-.6f, .6f)), rr + .001f)); var p = Rig.Curve(ks, .09f); if (Rig.Blocks(p) || Rig.Sees(p)) { vetoed++; continue; } rig.Add(p, rr, rig.rs.NextDouble() < .6 ? 0 : AirKind(), 1); drapes++; } }
            // da antena às pilhas altas, em barrigas; entre pilhas vizinhas; do forro
            var tall = tops.Where(q => q.r > 8.5f && q.y > 2.2f).OrderBy(_ => rig.rs.Next()).ToList();
            // a tenda: dos cantos da antena às pilhas da frente, em leque; é o que se vê de longe contra as telas
            foreach (var s in tops.Where(q => q.r > 4.9f && q.r < 8.2f && q.y > .8f).OrderBy(_ => rig.rs.Next()).Take(46)) { var c = new Vector2(s.u, s.z); int n = Near(c); if (rig.rs.NextDouble() < .35) n = (n + (rig.rs.Next(2) == 0 ? 1 : 4)) % 5; var b = Post(n, CY + R(-.26f, .20f)); var a = V(c + c.normalized * R(0f, .15f), s.y + .01f); float r = R(.010f, .019f); var p = Rig.Hang(a, b, R(.15f, .95f), 24, R(-.35f, .35f)); if (Rig.Blocks(p) || Rig.Sees(p)) { vetoed++; continue; } rig.Add(p, r, AirKind(), 1); drapes++; }
            foreach (var s in tall.Take(60)) { var a = V(new Vector2(s.u, s.z), s.y + .01f); int n = Near(new Vector2(s.u, s.z)); if (rig.rs.NextDouble() < .3) n = (n + (rig.rs.Next(2) == 0 ? 1 : 4)) % 5; var b = Post(n, CY + R(-.24f, .26f)); float r = R(.008f, .0145f); var p = Rig.Hang(a, b, R(.35f, 1.45f), 24, R(-.5f, .5f)); if (Rig.Blocks(p) || Rig.Sees(p)) { vetoed++; continue; } rig.Add(p, r, AirKind(), 1); drapes++; }
            for (int i = 0; i < tops.Count && drapes < 420; i++) { var s = tops[i]; if (s.r < 5.2f || rig.rs.NextDouble() < .45) continue; var o = tops.Where(q => (q.u != s.u || q.z != s.z) && Mathf.Abs(q.y - s.y) < 1.1f).OrderBy(q => new Vector2(q.u - s.u, q.z - s.z).sqrMagnitude).Skip(rig.rs.Next(1, 5)).First(); float d = new Vector2(o.u - s.u, o.z - s.z).magnitude; if (d > 3.2f || s.z * o.z < 0 && Mathf.Abs(s.u) < 3f || s.u * o.u < 0) continue; var p = Rig.Hang(V(new Vector2(s.u, s.z), s.y + .01f), V(new Vector2(o.u, o.z), o.y + .01f), R(.12f, .30f) * d, 14, R(-.2f, .2f)); if (Rig.Blocks(p) || Rig.Sees(p)) { vetoed++; continue; } rig.Add(p, R(.006f, .0105f), AirKind(), 1); drapes++; }
            // colunas: feixe que sobe com braçadeiras, cornetas e a marca
            foreach (float s in new[] { -1f, 1f }) foreach (float z in new[] { -7.3f, 0f, 8f })
            {
                float x = s * (7.4f - .35f); for (int k = 0; k < 6; k++) { float o = -.27f + .034f * k, w = R(0, 9), rr = R(.007f, .012f); var p = new List<Vector3>(); for (float y = .02f; y < SalaH; y += .22f) p.Add(new Vector3(x - s * (rr + .003f + .006f * Mathf.Abs(Mathf.Sin(y * 2.1f + w))), y, z + o + .010f * Mathf.Sin(y * 1.3f + w))); p.Reverse(); rig.Add(p, rr, rig.Kind(), 1); }
                for (float y = 1.1f; y < 8f; y += 1.35f) rig.Add(new List<Vector3> { new(x - s * .002f, y, z - .31f), new(x - s * .030f, y, z - .285f), new(x - s * .030f, y, z - .06f), new(x - s * .002f, y, z - .03f) }, .011f, 5, 1, .35f);
                foreach (var (dy, yaw) in new[] { (4.05f, 24f), (4.52f, -30f) }) { var dir = Quaternion.Euler(0, yaw, 0) * new Vector3(-s, 0, 0); var h = Put("Corneta", t, new Vector3(x - s * .22f, dy, z + (yaw > 0 ? .20f : .06f)), Quaternion.LookRotation(dir + Vector3.down * .22f)); rig.Add(Rig.Hang(new Vector3(x - s * .14f, dy - .02f, z + .10f), new Vector3(x - s * .02f, dy - .55f, z - .16f), .16f, 10), .0055f, 0, 1); }
                var q = Quad("Marca", t, .62f); q.localPosition = new Vector3(x - s * .004f, 3.02f, -(z + .02f)); q.rotation = Quaternion.LookRotation(new Vector3(s, 0, 0)) * Quaternion.Euler(0, 0, R(-3f, 3f));
            }
            // ---------------- antenas nas TVs: o V da ordem, e espinhas de peixe nas mais altas
            var props = new List<(int m, Vector3 at, Quaternion q, float s)>(); var tv = PartTurn("RitualTech", "Antena_V"); var tf = PartTurn("RitualTech", "Antena_F"); int fish = 0; foreach (var s in tops) { if (!s.upright || s.r > 11.5f) continue; if (s.r > 7f && fish < 12 && rig.rs.NextDouble() < .13) { fish++; props.Add((1, new Vector3(s.u, s.y - .01f, -s.z), Quaternion.Euler(R(-7, 7), R(0, 360), R(-7, 7)) * tf, R(.85f, 1.15f))); continue; } if (rig.rs.NextDouble() < (s.r < 5f ? .62 : .42)) props.Add((0, new Vector3(s.u, s.y, -s.z), Face(-new Vector2(s.u, s.z).normalized) * Quaternion.Euler(R(-12, 4), R(-22, 22), R(-5, 5)) * tv, R(.62f, 1.05f))); }

            var wr = G("Cabos", t).gameObject.AddComponent<NightmareWires>(); wr.enabled = false; var cable = Keep(new Material(Shader.Find("TheDelivery/RitualCable")), Dir + "RitualCable.mat");
            Set(wr, (one, many, so) =>
            {
                one("cable", cable); one("prop", body); many("propMeshes", new Object[] { Part("RitualTech", "Antena_V"), Part("RitualTech", "Antena_F") }); var p = so.FindProperty("points"); p.arraySize = rig.pts.Count; for (int i = 0; i < rig.pts.Count; i++) p.GetArrayElementAtIndex(i).vector3Value = rig.pts[i];
                p = so.FindProperty("wires"); p.arraySize = rig.w.Count; for (int i = 0; i < rig.w.Count; i++) { var e = p.GetArrayElementAtIndex(i); var x = rig.w[i]; e.FindPropertyRelative("from").intValue = x.from; e.FindPropertyRelative("count").intValue = x.count; e.FindPropertyRelative("r").floatValue = x.r; e.FindPropertyRelative("flat").floatValue = x.flat; e.FindPropertyRelative("kind").intValue = x.kind; e.FindPropertyRelative("group").intValue = x.group; e.FindPropertyRelative("seed").floatValue = x.seed; }
                p = so.FindProperty("props"); p.arraySize = props.Count; for (int i = 0; i < props.Count; i++) { var e = p.GetArrayElementAtIndex(i); e.FindPropertyRelative("mesh").intValue = props[i].m; e.FindPropertyRelative("at").vector3Value = props[i].at; e.FindPropertyRelative("turn").quaternionValue = props[i].q; e.FindPropertyRelative("scale").floatValue = props[i].s; }
            }); wr.enabled = true;
            Set(tech, (one, many, so) => { many("reels", reels); many("warm", warm); one("cocoon", cocoon); });
            float total = 0f; foreach (var x in rig.w) for (int i = 1; i < x.count; i++) total += (rig.pts[x.from + i] - rig.pts[x.from + i - 1]).magnitude; int high = rig.w.Count(x => { var l = Enumerable.Range(x.from, x.count).Select(i => new Vector3(rig.pts[i].x, rig.pts[i].y, -rig.pts[i].z)).ToList(); bool bad = Rig.Blocks(l); if (bad) log.AppendLine($"  tapa: grupo {x.group}, tipo {x.kind}, raio {x.r:F3}, de {l[0]:F1} a {l[l.Count - 1]:F1}"); return bad; });
            log.AppendLine($"aparelhagem: {rig.w.Count} cabos ({fromTvs} das TVs, {drapes} no alto), {total:F0} m, {rig.pts.Count} pontos, {wr.Triangles} triângulos com {props.Count} antenas; {vetoed} recusados por tapar câmera ou caminho, {high} ainda tapando"); return tech;
        }

        static Texture2D Sigil() { string p = Dir + "OrderSigil_Mark.png"; var im = (TextureImporter)AssetImporter.GetAtPath(p); if (im.wrapMode != TextureWrapMode.Clamp || im.mipMapsPreserveCoverage || im.streamingMipmaps) { im.wrapMode = TextureWrapMode.Clamp; im.sRGBTexture = false; im.mipMapsPreserveCoverage = false; im.streamingMipmaps = false; im.mipmapEnabled = true; im.maxTextureSize = 1024; im.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(p); }
        static Mesh quadMesh; static Material stencil;
        /// <summary>A marca estampada com molde, tinta vermelha falhada.</summary>
        static Transform Quad(string n, Transform p, float size)
        {
            if (!quadMesh) quadMesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            if (!stencil) { string tp = Dir + "OrderSigil_Stencil.png"; var im = (TextureImporter)AssetImporter.GetAtPath(tp); if (!im.alphaIsTransparency || im.wrapMode != TextureWrapMode.Clamp) { im.alphaIsTransparency = true; im.mipMapsPreserveCoverage = true; im.alphaTestReferenceValue = .4f; im.wrapMode = TextureWrapMode.Clamp; im.maxTextureSize = 1024; im.textureCompression = TextureImporterCompression.CompressedHQ; im.SaveAndReimport(); } var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); var b = AssetDatabase.LoadAssetAtPath<Texture2D>(tp); m.SetTexture("_BaseMap", b); m.SetTexture("_MainTex", b); m.SetFloat("_Smoothness", .28f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", .4f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; stencil = Keep(m, Dir + "OrderStencil.mat"); }
            var g = G(n, p); g.localScale = Vector3.one * size; g.gameObject.AddComponent<MeshFilter>().sharedMesh = quadMesh; var r = g.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = stencil; r.shadowCastingMode = ShadowCastingMode.Off; return g;
        }
    }
}
