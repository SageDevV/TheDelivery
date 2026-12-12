using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 7 (2026-12-10) — O pátio do Cortiço deixou de ser uma praça aberta de 60×66 m e virou uma malha de becos:
    /// quadras de barracos colados (1 ou 2 andares, alturas, recuos e cores variando a cada 3–5,5 m, como casa que foi
    /// crescendo por conta própria), separadas por vielas de 3–4 m que se cruzam, com esquinas, um largo na frente do bar
    /// e o quarteirão central antigo como quintal. Nada de labirinto: todo beco liga dois outros, e as rotas da moradora,
    /// do pé-de-cabra, do bar e da patrulha do Lenin continuam abertas (conferidas em Act7CityInfill.VerifyRoutes).
    ///
    /// v2 (2026-12-10, "assets sem suporte e flutuando"): tudo tem onde se apoiar, por construção.
    ///   - Esquinas são casas próprias (antes dois barracos se atravessavam na quina e as peças da fachada de um ficavam
    ///     enterradas no outro ou penduradas no ar além da quina).
    ///   - Peça de fachada só entra se couber INTEIRA na parede dela (largura dentro do lote, topo abaixo do teto ou da
    ///     cinta do 1º andar) e sem encostar em outra peça; ar-condicionado não passa mais do telhado, medidor não sobra
    ///     na quina.
    ///   - Parabólica do kit é de parede (chapa atrás): vai na fachada, perto do teto — não mais solta no meio da laje.
    ///   - Caixa d'água, vergalhão e mureta só em laje; telhado de zinco reto sobre a parede, com pneu velho segurando.
    ///   - Cano de descida do chão até o teto (escalado à altura da casa).
    ///   - Fios de "gato": só entre suportes chumbados na parede (ServiceBracket) — atravessando o beco ou correndo pela
    ///     fachada — e do topo dos postes até o suporte mais perto; cada fio é testado com Linecast (não atravessa casa).
    /// Sobrado de 2 andares: térreo rebocado/pintado, cinta de concreto e 1º andar muitas vezes no tijolo.
    /// </summary>
    public static class Act7CorticoAlleys
    {
        /// <summary>Quadras (x0, x1, z0, z1) — as vielas são o espaço entre elas (ver comentário no SlumsBuilder).</summary>
        public static readonly (float x0, float x1, float z0, float z1)[] Blocks =
        {
            (24.0f, 33.0f, 152.0f, 167.5f),   // B1  sudoeste
            (36.5f, 48.0f, 152.0f, 167.5f),   // B2a sul
            (51.0f, 62.0f, 152.0f, 167.5f),   // B2b sul
            (65.5f, 75.5f, 152.0f, 167.5f),   // B3  sudeste
            (24.0f, 33.0f, 171.0f, 186.0f),   // B4a oeste
            (24.0f, 33.0f, 189.5f, 205.0f),   // B4b noroeste
            (36.5f, 48.0f, 196.5f, 205.0f),   // B5  norte (oeste)
            (51.0f, 62.0f, 196.5f, 205.0f),   // B5  norte (leste)
            (65.5f, 73.8f, 171.0f, 186.0f),   // B6a leste (recuo do pé-de-cabra fica livre)
            (65.5f, 75.5f, 189.5f, 205.0f),   // B6b nordeste
        };

        /// <summary>Topo dos postes do Cortiço (onde a fiação sai para as casas).</summary>
        public static readonly Vector3[] LampHeads =
        {
            new Vector3(40.0f, 6.7f, 148.75f), new Vector3(62.5f, 6.7f, 206.0f), new Vector3(79.25f, 6.7f, 160.0f),
        };

        /// <summary>Uma fachada de um lote: plano da parede, até onde vai, e o que já está pendurado nela.</summary>
        private sealed class Face
        {
            public Vector3 center;     // centro da face no chão (y = 0)
            public Vector3 n, t;       // normal para o beco, direção ao longo da face
            public float L;            // largura da face
            public float h;            // altura da parede (topo)
            public float h1;           // cinta do 1º andar (0 = casa térrea)
            public bool laje;
            public readonly List<Rect> used = new List<Rect>();   // (lateral, y) ocupados
            public float Yaw => Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
            /// <summary>Topo livre para peça do térreo (sem bater na cinta nem passar do teto).</summary>
            public float GroundTop => h1 > 0f ? h1 - 0.04f : h - 0.06f;
            public float UpperBottom => h1 + 0.16f;
        }

        private struct Anchor { public Vector3 p; public Vector3 n; public int block; public int uses; }

        private static Transform root;
        private static int details;

        public static void Build(Transform zone2, Act7PbrFactory.MaterialPalette pal, StringBuilder log)
        {
            root = Act7SceneSetup.Group(zone2, "BecosCortico");
            details = 0;
            var rng = new System.Random(4127);
            var paints = new List<Material> { pal.ochrePlaster, pal.taipaPlaster, pal.whitewash, pal.rawConcrete };
            foreach (var nm in new[] { "Amarelo", "Azul", "Rosa", "Salmao", "Verde", "Caiado" })
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/Act7/Pbr_FavelaPaint_{nm}.mat");
                if (m != null) paints.Add(m);
            }
            paints.RemoveAll(m => m == null);
            var anchors = new List<Anchor>();
            int lots = 0, lights = 0;

            for (int i = 0; i < Blocks.Length; i++)
            {
                var b = Blocks[i];
                var bt = Act7SceneSetup.Group(root, $"Quadra_{i:00}");
                float wx = b.x1 - b.x0, wz = b.z1 - b.z0;
                float cx = (b.x0 + b.x1) * 0.5f, cz = (b.z0 + b.z1) * 0.5f;
                // miolo: enche o meio da quadra (sem vão para ver o vazio por cima dos barracos baixos)
                Vector3 core = new Vector3(Mathf.Max(0.5f, wx - 5.0f), 3.1f, Mathf.Max(0.5f, wz - 5.0f));
                Act7PbrFactory.TiledBox(bt, "Miolo", new Vector3(cx, core.y * 0.5f, cz), core, pal.rawConcrete, 0.4f);
                Act7PbrFactory.TiledBox(bt, "MioloLaje", new Vector3(cx, core.y + 0.07f, cz), new Vector3(core.x + 0.1f, 0.14f, core.z + 0.1f), pal.rawConcrete, 0.4f, collider: false);

                // casas de esquina: ocupam a quina inteira (cmX ao longo de x, cmZ ao longo de z)
                float cmX = wx - 7.6f < 2.0f ? wx * 0.5f : 3.8f;
                float cmZ = wz - 7.6f < 2.0f ? wz * 0.5f : 3.8f;
                bool litBlock = false;

                // lados: 0 sul (n -z), 1 leste (n +x), 2 norte (n +z), 3 oeste (n -x); a = início, c = fim
                var sides = new (Vector3 a, Vector3 c, Vector3 n, float cm, float cmOther)[]
                {
                    (new Vector3(b.x0, 0f, b.z0), new Vector3(b.x1, 0f, b.z0), Vector3.back, cmX, cmZ),
                    (new Vector3(b.x1, 0f, b.z0), new Vector3(b.x1, 0f, b.z1), Vector3.right, cmZ, cmX),
                    (new Vector3(b.x1, 0f, b.z1), new Vector3(b.x0, 0f, b.z1), Vector3.forward, cmX, cmZ),
                    (new Vector3(b.x0, 0f, b.z1), new Vector3(b.x0, 0f, b.z0), Vector3.left, cmZ, cmX),
                };
                for (int si = 0; si < 4; si++)
                {
                    var s = sides[si];
                    float len = Vector3.Distance(s.a, s.c);
                    Vector3 t = (s.c - s.a) / len;
                    bool ownsCorners = si == 0 || si == 2;   // sul/norte ficam com as quinas
                    // trechos do lado: [quina] meio [quina]
                    var spans = new List<(float u0, float u1, bool corner)>();
                    if (ownsCorners) spans.Add((0f, s.cm, true));
                    float m1 = len - s.cm;
                    float u = s.cm;
                    while (m1 - u > 0.5f)
                    {
                        float L = Mathf.Min(m1 - u, Rand(rng, 3.0f, 5.5f));
                        if (m1 - u - L < 2.0f) L = m1 - u;
                        spans.Add((u, u + L, false));
                        u += L;
                    }
                    if (ownsCorners) spans.Add((len - s.cm, len, true));

                    foreach (var sp in spans)
                    {
                        float L = sp.u1 - sp.u0;
                        float setback = sp.corner ? 0f : Rand(rng, 0f, 0.35f);
                        float depth = sp.corner ? s.cmOther : Rand(rng, 2.8f, 3.6f);
                        bool two = rng.NextDouble() < (sp.corner ? 0.5 : 0.36);
                        float h1 = two ? Rand(rng, 2.85f, 3.05f) : 0f;
                        float h = two ? h1 + Rand(rng, 2.75f, 3.1f) : Rand(rng, 2.9f, 3.5f);
                        bool laje = two || rng.NextDouble() < 0.45;
                        var mat = paints[rng.Next(paints.Count)];
                        Vector3 mid = s.a + t * ((sp.u0 + sp.u1) * 0.5f);
                        var f = new Face { center = mid - s.n * setback, n = s.n, t = t, L = L, h = h, h1 = h1, laje = laje };
                        BuildLot(bt, f, depth, mat, pal, rng, two);
                        lots++;
                        DecorateFace(bt, f, rng, pal, anchors, i, ref litBlock, ref lights, main: true);
                        TopDetails(bt, f, depth, rng, pal);

                        if (sp.corner)
                        {
                            // a outra face da casa de esquina (no lado leste/oeste): começa exatamente na quina
                            bool atStart = sp.u0 < 0.01f;
                            int perp = si == 0 ? (atStart ? 3 : 1) : (atStart ? 1 : 3);
                            var ps = sides[perp];
                            Vector3 pt = (ps.c - ps.a).normalized;
                            Vector3 corner = s.a + t * (atStart ? 0f : len);
                            var g = new Face { center = corner - s.n * (depth * 0.5f), n = ps.n, t = pt, L = depth, h = h, h1 = h1, laje = laje };
                            DecorateFace(bt, g, rng, pal, anchors, i, ref litBlock, ref lights, main: false);
                        }
                    }
                }
            }

            int cables = Cables(anchors, rng, pal);
            log.AppendLine($"Becos do Cortiço v2: {Blocks.Length} quadras, {lots} casas (esquinas próprias), {details} peças apoiadas, {cables} fios entre {anchors.Count} suportes, {lights} luzes de porta");
        }

        // ------------------------------------------------------------------ casa

        private static void BuildLot(Transform bt, Face f, float depth, Material mat, Act7PbrFactory.MaterialPalette pal, System.Random rng, bool two)
        {
            Vector3 foot = Abs(f.t * f.L + f.n * depth);
            Vector3 c0 = f.center - f.n * (depth * 0.5f);
            if (!two)
                Act7PbrFactory.TiledBox(bt, "Barraco", c0 + Vector3.up * (f.h * 0.5f), foot + Vector3.up * f.h, mat, 0.45f);
            else
            {
                // térreo rebocado, cinta de concreto saindo 4 cm, 1º andar no tijolo (55%) ou na mesma pintura
                Act7PbrFactory.TiledBox(bt, "Sobrado_Terreo", c0 + Vector3.up * (f.h1 * 0.5f), foot + Vector3.up * f.h1, mat, 0.45f);
                Act7PbrFactory.TiledBox(bt, "Sobrado_Cinta", c0 + f.n * 0.02f + Vector3.up * (f.h1 + 0.07f), Abs(f.t * f.L + f.n * (depth + 0.04f)) + Vector3.up * 0.14f, pal.rawConcrete, 0.6f, collider: false);
                float up0 = f.h1 + 0.14f;
                var upMat = rng.NextDouble() < 0.55 ? pal.brick : mat;
                Act7PbrFactory.TiledBox(bt, "Sobrado_Andar", c0 + Vector3.up * ((up0 + f.h) * 0.5f), foot + Vector3.up * (f.h - up0), upMat, 0.45f);
            }
            // barra de cimento na base (casa pintada)
            if (rng.NextDouble() < 0.3)
                Act7PbrFactory.TiledBox(bt, "BarraCimento", f.center + f.n * 0.012f + Vector3.up * 0.42f, Abs(f.t * f.L + f.n * 0.024f) + Vector3.up * 0.84f, pal.rawConcrete, 0.6f, collider: false);

            if (f.laje)
                // laje batida: placa 14 cm sobre a parede, beiral de 5 cm no beco
                Act7PbrFactory.TiledBox(bt, "LajeBatida", c0 + f.n * 0.025f + Vector3.up * (f.h + 0.07f), Abs(f.t * (f.L + 0.02f) + f.n * (depth + 0.05f)) + Vector3.up * 0.14f, pal.rawConcrete, 0.55f, collider: false);
            else
            {
                // telhado de zinco reto apoiado na parede, beiral de 30 cm sobre o beco
                Vector3 rc = f.center - f.n * (depth * 0.5f - 0.15f) + Vector3.up * (f.h + 0.03f);
                Act7PbrFactory.TiledBox(bt, "TelhaZinco", rc, Abs(f.t * (f.L + 0.02f) + f.n * (depth + 0.3f)) + Vector3.up * 0.06f, pal.corrugatedTin, 0.55f, collider: false);
            }
        }

        // ------------------------------------------------------------------ fachada

        private static void DecorateFace(Transform bt, Face f, System.Random rng, Act7PbrFactory.MaterialPalette pal, List<Anchor> anchors, int block, ref bool litBlock, ref int lights, bool main)
        {
            float half = f.L * 0.5f;
            if (f.L < 1.2f) return;
            // porta (na face principal; na lateral da esquina, às vezes)
            float doorU = float.NaN;
            if (f.L > 2.4f && rng.NextDouble() < (main ? 0.62 : 0.3))
            {
                float du = Rand(rng, -half + 0.75f, half - 0.75f);
                if (OnFace(bt, f, rng.NextDouble() < 0.5 ? "FV_DoorWood" : "FV_DoorSteel", du, 0f) != null)
                {
                    doorU = du;
                    if (rng.NextDouble() < 0.45)   // degrau de cimento na soleira
                        Act7PbrFactory.TiledBox(bt, "Degrau", f.center + f.t * du + f.n * 0.17f + Vector3.up * 0.07f, Abs(f.t * 1.25f + f.n * 0.34f) + Vector3.up * 0.14f, pal.rawConcrete, 0.6f, collider: false);
                    float side = du > 0 ? -1f : 1f;
                    if (rng.NextDouble() < 0.5) OnFace(bt, f, "FV_MeterBox", du + side * 0.92f, 0.85f);
                    if (rng.NextDouble() < 0.22) OnFace(bt, f, "FV_GasCylinder", du - side * 0.88f, 0f, collider: true);
                    else if (rng.NextDouble() < 0.25) OnFace(bt, f, rng.NextDouble() < 0.5 ? "PlantPot" : "PotCluster", du - side * 0.95f, 0f, collider: true);
                    if (!litBlock && rng.NextDouble() < 0.55 && OnFace(bt, f, "PorchLamp", du, 2.3f) != null)
                    {
                        MakeLight(bt, "LuzPortaBeco", f.center + f.t * du + f.n * 0.45f + Vector3.up * 2.45f,
                                  rng.NextDouble() < 0.5 ? new Color(1f, 0.76f, 0.45f) : new Color(0.75f, 0.85f, 1f));
                        litBlock = true; lights++;
                    }
                }
            }
            // janela do térreo (longe da porta)
            for (int tries = 0; tries < 2; tries++)
            {
                float wu = Rand(rng, -half + 0.75f, half - 0.75f);
                if (!float.IsNaN(doorU) && Mathf.Abs(wu - doorU) < 1.3f) continue;
                string[] wins = { "FV_WinGrate", "FV_WinShutter", "FV_WinGrate", "FV_WinVent", "FV_WinGrateLit" };
                string w = wins[rng.Next(rng.NextDouble() < 0.12 ? wins.Length : wins.Length - 1)];
                if (OnFace(bt, f, w, wu, w == "FV_WinVent" ? 1.75f : 1.0f) != null) break;
            }
            // ar-condicionado no térreo (cabe abaixo do teto/cinta)
            if (rng.NextDouble() < 0.2) OnFace(bt, f, "FV_ACUnit", Rand(rng, -half + 0.5f, half - 0.5f), 1.4f);
            // 1º andar
            if (f.h1 > 0f)
            {
                OnFace(bt, f, rng.NextDouble() < 0.7 ? "FV_WinGrate" : "FV_WinShutter", Rand(rng, -half + 0.8f, half - 0.8f), f.UpperBottom + 0.85f);
                if (rng.NextDouble() < 0.35) OnFace(bt, f, "FV_ACUnit", Rand(rng, -half + 0.5f, half - 0.5f), f.UpperBottom + 0.45f);
            }
            // parabólica de parede, logo abaixo do teto
            if (rng.NextDouble() < 0.14) OnFace(bt, f, "FV_SatDish", Rand(rng, -half + 0.45f, half - 0.45f), f.h - 1.04f, allowUpper: true);
            // cano de descida do chão até o teto, numa ponta do lote
            if (rng.NextDouble() < 0.3)
                OnFace(bt, f, "FV_Downpipe", (rng.NextDouble() < 0.5 ? 1f : -1f) * (half - 0.12f), 0f, scale: (f.h - 0.05f) / 4.47f, allowUpper: true);
            // maço de fios pendurado do teto
            if (rng.NextDouble() < 0.16) OnFace(bt, f, "FV_WireBundle", Rand(rng, -half + 0.45f, half - 0.45f), f.h - 1.72f, allowUpper: true);
            // suporte chumbado na parede para a fiação (âncora dos fios de "gato")
            if (rng.NextDouble() < (main ? 0.7 : 0.5))
            {
                float yb = f.h1 > 0f ? Rand(rng, f.UpperBottom + 0.3f, f.h - 0.8f) : Rand(rng, 2.25f, f.h - 0.75f);
                float au = Rand(rng, -half + 0.4f, half - 0.4f);
                if (OnFace(bt, f, "ServiceBracket", au, yb, allowUpper: true) != null)
                    anchors.Add(new Anchor { p = f.center + f.t * au + f.n * 0.19f + Vector3.up * (yb + 0.62f), n = f.n, block = block });
            }
        }

        private static void TopDetails(Transform bt, Face f, float depth, System.Random rng, Act7PbrFactory.MaterialPalette pal)
        {
            float half = f.L * 0.5f;
            if (f.laje)
            {
                float top = f.h + 0.14f;
                bool parapet = rng.NextDouble() < 0.55;
                if (parapet)   // mureta de bloco na beira da laje (lado do beco)
                    Act7PbrFactory.TiledBox(bt, "MuretaLaje", f.center - f.n * 0.06f + Vector3.up * (top + 0.21f), Abs(f.t * f.L + f.n * 0.12f) + Vector3.up * 0.42f, pal.rawConcrete, 0.6f, collider: false);
                if (rng.NextDouble() < 0.4 && f.L >= 2.2f && depth >= 2.0f)
                {
                    // caixa d'água no meio da laje, longe da beira
                    float lat = Rand(rng, -half + 0.95f, half - 0.95f);
                    Vector3 at = f.center + f.t * lat - f.n * Mathf.Min(depth * 0.55f, depth - 0.85f) + Vector3.up * top;
                    PlaceOnTop(bt, "FV_WaterTank", at, f.Yaw + rng.Next(4) * 90f);
                }
                // laje por terminar: vergalhão esperando o próximo andar (nas pontas da mureta ou da laje)
                if (rng.NextDouble() < 0.4)
                {
                    float ry = parapet ? top + 0.42f : top;
                    foreach (float k in new[] { -1f, 1f })
                        PlaceOnTop(bt, "FV_Rebar", f.center + f.t * (k * (half - 0.12f)) - f.n * 0.06f + Vector3.up * ry, rng.Next(360));
                }
            }
            else if (rng.NextDouble() < 0.3)
            {
                // pneu velho segurando o zinco contra o vento
                PlaceOnTop(bt, "OldTire", f.center + f.t * Rand(rng, -half + 0.5f, half - 0.5f) - f.n * Rand(rng, 0.6f, depth - 0.6f) + Vector3.up * (f.h + 0.06f), rng.Next(360));
            }
        }

        // ------------------------------------------------------------------ fios

        private static int Cables(List<Anchor> anchors, System.Random rng, Act7PbrFactory.MaterialPalette pal)
        {
            Physics.SyncTransforms();
            int made = 0;
            var g = Act7SceneSetup.Group(root, "FiosGato");
            bool Clear(Vector3 a, Vector3 b)
            {
                Vector3 d = b - a; float len = d.magnitude;
                if (len < 0.5f) return false;
                Vector3 u = d / len;
                // começa/termina 25 cm afastado das pontas (o suporte e a parede dele não contam); segundo raio ~ a barriga do fio
                return !Physics.Linecast(a + u * 0.25f, b - u * 0.25f, ~0, QueryTriggerInteraction.Ignore) && !Physics.Linecast(a + u * 0.25f + Vector3.down * 0.35f, b - u * 0.25f + Vector3.down * 0.35f, ~0, QueryTriggerInteraction.Ignore);
            }
            // 1) atravessando o beco: suportes em faces opostas
            for (int i = 0; i < anchors.Count; i++)
                for (int j = i + 1; j < anchors.Count; j++)
                {
                    var A = anchors[i]; var B = anchors[j];
                    if (A.uses >= 2 || B.uses >= 2 || A.block == B.block) continue;
                    if (Vector3.Dot(A.n, B.n) > -0.95f) continue;
                    Vector3 d = B.p - A.p;
                    float across = Mathf.Abs(Vector3.Dot(d, A.n)), along = (d - A.n * Vector3.Dot(d, A.n)).magnitude;
                    if (across < 2.4f || across > 5.5f || along > 7.0f || rng.NextDouble() < 0.1) continue;
                    if (!Clear(A.p, B.p)) continue;
                    Act7PbrFactory.OverheadCable(g, $"FioBeco_{made:00}", A.p, B.p, Rand(rng, 0.18f, 0.42f), pal.wireCable);
                    A.uses++; B.uses++; anchors[i] = A; anchors[j] = B; made++;
                }
            // 1b) suporte que ficou sem par: o fio atravessa o beco até a parede da frente, onde se chumba outro suporte
            var bracket = Act7BakedKit.GetMesh("ServiceBracket");
            for (int i = 0; i < anchors.Count && bracket != null; i++)
            {
                var A = anchors[i];
                if (A.uses > 0 || rng.NextDouble() < 0.25) continue;
                Vector3 side = Vector3.Cross(Vector3.up, A.n);
                Vector3 dir = (A.n + side * Rand(rng, -0.7f, 0.7f)).normalized;
                if (!Physics.Raycast(A.p, dir, out var hit, 7f, ~0, QueryTriggerInteraction.Ignore)) continue;
                Vector3 hn = new Vector3(hit.normal.x, 0f, hit.normal.z);
                if (hit.distance < 2.2f || Mathf.Abs(hit.normal.y) > 0.2f || Vector3.Dot(hn.normalized, A.n) > -0.9f) continue;
                hn.Normalize();
                float yaw = Mathf.Atan2(hn.x, hn.z) * Mathf.Rad2Deg;
                var bb = bracket.bounds;
                Vector3 pos = hit.point + hn * 0.005f + Vector3.down * 0.62f - Quaternion.Euler(0f, yaw, 0f) * new Vector3(bb.center.x, bb.min.y, bb.min.z);
                Vector3 B = hit.point + hn * 0.19f;
                if (!Clear(A.p, B)) continue;
                Act7BakedKit.Place(g, "ServiceBracket", pos, yaw, 1f, collider: false, customName: "ServiceBracket_Frente");
                Act7PbrFactory.OverheadCable(g, $"FioBeco_{made:00}", A.p, B, Rand(rng, 0.18f, 0.42f), pal.wireCable);
                A.uses++; anchors[i] = A; made++; details++;
            }
            // 2) correndo pela fachada: suportes na mesma face da quadra, mesmo recuo, 3–9 m
            int run = 0;
            for (int i = 0; i < anchors.Count && run < 16; i++)
                for (int j = i + 1; j < anchors.Count && run < 16; j++)
                {
                    var A = anchors[i]; var B = anchors[j];
                    if (A.uses >= 3 || B.uses >= 3 || A.block != B.block || Vector3.Dot(A.n, B.n) < 0.99f) continue;
                    Vector3 d = B.p - A.p;
                    if (Mathf.Abs(Vector3.Dot(d, A.n)) > 0.05f) continue;
                    float along = d.magnitude;
                    if (along < 3f || along > 9f) continue;
                    if (!Clear(A.p, B.p)) continue;
                    Act7PbrFactory.OverheadCable(g, $"FioFachada_{run:00}", A.p, B.p, Rand(rng, 0.1f, 0.22f), pal.wireCable);
                    A.uses++; B.uses++; anchors[i] = A; anchors[j] = B; made++; run++;
                }
            // 3) do topo de cada poste para os dois suportes mais perto
            foreach (var head in LampHeads)
            {
                var near = new List<(float d, int i)>();
                for (int i = 0; i < anchors.Count; i++) { float d = Vector3.Distance(head, anchors[i].p); if (d < 15f) near.Add((d, i)); }
                near.Sort((a, b) => a.d.CompareTo(b.d));
                int k = 0;
                foreach (var nb in near)
                {
                    if (k >= 2) break;
                    if (!Clear(head, anchors[nb.i].p)) continue;
                    Act7PbrFactory.OverheadCable(g, $"FioPoste_{made:00}", head, anchors[nb.i].p, Rand(rng, 0.35f, 0.7f), pal.wireCable);
                    k++; made++;
                }
            }
            return made;
        }

        // ------------------------------------------------------------------ utilidades

        private static float Rand(System.Random r, float a, float b) => b <= a ? a : a + (float)r.NextDouble() * (b - a);
        private static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));

        /// <summary>
        /// Peça do kit encostada na face (verso rente à parede), centrada em <paramref name="lateral"/>, base em
        /// <paramref name="bottomY"/>. Só entra se couber INTEIRA: dentro da largura do lote, entre o chão e a cinta (ou o
        /// teto, com <paramref name="allowUpper"/> ou no 1º andar) e sem encostar noutra peça da mesma face.
        /// </summary>
        private static GameObject OnFace(Transform parent, Face f, string mesh, float lateral, float bottomY, float scale = 1f, bool allowUpper = false, bool collider = false)
        {
            var m = Act7BakedKit.GetMesh(mesh);
            if (m == null || float.IsNaN(lateral)) return null;
            var b = m.bounds;
            var rot = Quaternion.Euler(0f, f.Yaw, 0f);
            Vector3 target = f.center + f.t * lateral + Vector3.up * bottomY + f.n * 0.005f;
            Vector3 pos = target - rot * (new Vector3(b.center.x, b.min.y, b.min.z) * scale);
            float a0 = float.MaxValue, a1 = float.MinValue;
            for (int k = 0; k < 8; k++)
            {
                Vector3 c = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z) * scale;
                float a = Vector3.Dot(pos + rot * c - f.center, f.t);
                a0 = Mathf.Min(a0, a); a1 = Mathf.Max(a1, a);
            }
            float y0 = bottomY, y1 = bottomY + b.size.y * scale;
            float half = f.L * 0.5f;
            if (a0 < -half + 0.06f || a1 > half - 0.06f) return null;          // sobraria além da quina / do lote
            if (y0 < -0.01f) return null;
            bool upperBand = f.h1 > 0f && y0 >= f.UpperBottom - 0.01f;
            float top = allowUpper || upperBand ? f.h - 0.04f : f.GroundTop;
            if (y1 > top + 0.001f) return null;                                 // passaria do teto / bateria na cinta
            if (f.h1 > 0f && mesh != "FV_Downpipe" && y0 < f.h1 + 0.15f && y1 > f.h1 - 0.02f) return null;   // atravessaria a cinta
            var r = new Rect(a0 - 0.06f, y0 - 0.06f, (a1 - a0) + 0.12f, (y1 - y0) + 0.12f);
            foreach (var u in f.used) if (u.Overlaps(r)) return null;
            var go = Act7BakedKit.Place(parent, mesh, pos, f.Yaw, scale, collider: collider);
            if (go == null) return null;
            f.used.Add(new Rect(a0, y0, a1 - a0, y1 - y0));
            details++;
            return go;
        }

        /// <summary>Peça pousada (base da malha em <paramref name="at"/>.y, centrada no xz).</summary>
        private static void PlaceOnTop(Transform parent, string mesh, Vector3 at, float yaw)
        {
            var m = Act7BakedKit.GetMesh(mesh);
            if (m == null) return;
            var b = m.bounds;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            Vector3 pos = at - rot * new Vector3(b.center.x, b.min.y, b.center.z);
            if (Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: false) != null) details++;
        }

        private static void MakeLight(Transform parent, string name, Vector3 p, Color c)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = 8f; l.intensity = 5.5f; l.shadows = LightShadows.None;
        }

        /// <summary>
        /// Luz de beco COM luminária: procura a parede a partir de <paramref name="from"/> na direção
        /// <paramref name="dir"/>, chumba uma arandela (PorchLamp) nela e acende a luz 45 cm à frente. Sem parede no
        /// caminho, não cria nada (antes eram pontos de luz soltos no ar, sem luminária).
        /// </summary>
        public static bool WallLamp(Transform parent, string name, Vector3 from, Vector3 dir, Color color, float range, float intensity)
        {
            Physics.SyncTransforms();
            if (!Physics.Raycast(from, dir.normalized, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) || Mathf.Abs(hit.normal.y) > 0.3f) return false;
            Vector3 n = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;
            float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
            var m = Act7BakedKit.GetMesh("PorchLamp");
            if (m != null)
            {
                var b = m.bounds;
                Vector3 pos = new Vector3(hit.point.x, from.y, hit.point.z) + n * 0.005f - Quaternion.Euler(0f, yaw, 0f) * new Vector3(b.center.x, b.min.y, b.min.z);
                Act7BakedKit.Place(parent, "PorchLamp", pos, yaw, 1f, collider: false, customName: name + "_Arandela");
            }
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = new Vector3(hit.point.x, from.y + 0.15f, hit.point.z) + n * 0.45f;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = color; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return true;
        }
    }
}
