using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 6 — AUDITORIA DO CHÃO (2026-12-03). Pedido: "parece que existem itens flutuantes na cena; precisa fazer o
    /// alinhamento correto". Para cada objeto com malha perto do chão, lança raios para baixo da BASE (centro + 4 cantos
    /// recolhidos): se TODOS caem direto no terreno (nada embaixo segurando) e a folga fica entre 6 cm e 1 m, está
    /// flutuando. <see cref="Fix"/> desce o objeto (a raiz do prefab, se for prefab) até a base encostar no ponto mais
    /// baixo do chão sob ele. Coisas de parede/poste ficam fora (folga > 1 m ou algo embaixo).
    /// Marcador Temp/GroundAudit.pending ("fix" corrige; vazio só relata) → Temp/GroundAudit.txt.
    /// O HighwaySetup chama <see cref="Fix"/> no fim da montagem.
    /// </summary>
    [InitializeOnLoad]
    public static class HighwayGroundAudit
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private static double next;

        static HighwayGroundAudit() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists("Temp/GroundAudit.pending")) return;
            string mode = File.ReadAllText("Temp/GroundAudit.pending").Trim(); bool fix = mode == "fix"; File.Delete("Temp/GroundAudit.pending");
            var scene = SceneManager.GetSceneByPath(ScenePath); bool opened = false;
            if (!(scene.IsValid() && scene.isLoaded)) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); opened = true; }
            var log = new StringBuilder();
            try
            {
                int n = mode == "air" ? Air(scene, log) : Run(scene, fix, log);
                if (fix && n > 0) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); log.AppendLine("cena salva"); }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); File.WriteAllText("Temp/GroundAudit.txt", log.ToString()); }
        };

        public static int Fix(Scene scene, StringBuilder log) => Run(scene, true, log);

        private static int Run(Scene scene, bool fix, StringBuilder log)
        {
            Physics.SyncTransforms();
            var roots = scene.GetRootGameObjects();
            var terrain = roots.SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).FirstOrDefault();
            if (terrain == null) { log.AppendLine("sem terreno"); return 0; }
            var tcol = terrain.GetComponent<TerrainCollider>();
            float G(float x, float z) => terrain.SampleHeight(new Vector3(x, 0, z)) + terrain.transform.position.y;
            // fora: o próprio terreno, céu/cidade, estrada, água, partículas, a torre, a câmera do jogador
            string[] skipNames = { "LuzesDaCidade", "Rio", "ChaoDistante", "Estrada", "Road", "Player", "Torre", "TorreEscalavel", "Lua", "GalaoNoCarro", "CamioneteDoLenin", "PosteDeMadeira" };   // (veículos e postes ficam como o montador pôs)   // (o galão do carro vai com o carro: assentado no jogo)
            var targets = new Dictionary<Transform, Bounds>();
            foreach (var r in roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)))
            {
                if (r is null || !r.enabled) continue;
                var t = r.transform; bool skip = false;
                for (var p = t; p != null; p = p.parent) if (skipNames.Contains(p.name)) { skip = true; break; }
                if (skip) continue;
                // alvo: a raiz do prefab (vegetação, carros) ou o próprio objeto da malha
                var root = PrefabUtility.GetOutermostPrefabInstanceRoot(r.gameObject);
                var tr = root != null ? root.transform : t;
                if (root != null && root.GetComponentsInChildren<Renderer>().Length > 40) continue;   // prefabs grandes (cena inteira)
                var b = r.bounds;
                if (targets.TryGetValue(tr, out var prev)) { prev.Encapsulate(b); targets[tr] = prev; } else targets[tr] = b;
            }
            // apoio por MALHA (postes, mesas sem colisor): bounds de todos os renderers
            var allB = targets.Select(kv => (t: kv.Key, b: kv.Value)).ToList();
            var rendB = roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)).Where(r => r.enabled).Select(r => (t: r.transform, b: r.bounds)).ToList();
            int found = 0;
            var lines = new List<(float gap, string s)>();
            foreach (var kv in targets)
            {
                var tr = kv.Key; var b = kv.Value;
                if (b.size.y > 12f || b.size.x > 25f || b.size.z > 25f) continue;               // estruturas grandes (casas têm fundação)
                float minG = float.MaxValue, maxGap = 0f, minGap = float.MaxValue, sumGap = 0f; bool supported = false;
                var gs = new float[5]; int gi = 0;
                float sx = b.extents.x * 0.7f, sz = b.extents.z * 0.7f;
                foreach (var (dx, dz) in new[] { (0f, 0f), (sx, sz), (-sx, sz), (sx, -sz), (-sx, -sz) })
                {
                    float x = b.center.x + dx, z = b.center.z + dz, g = G(x, z);
                    minG = Mathf.Min(minG, g);
                    // o que está embaixo da base (ignorando o próprio objeto)
                    var hits = Physics.RaycastAll(new Vector3(x, b.min.y + 0.02f, z), Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore)
                        .Where(h => !h.collider.transform.IsChildOf(tr) && h.collider != tcol).OrderBy(h => h.distance).ToList();
                    if (hits.Count > 0 && hits[0].point.y > g + 0.02f && b.min.y - hits[0].point.y < 0.08f) supported = true;
                    float gap = b.min.y - g; maxGap = Mathf.Max(maxGap, gap); minGap = Mathf.Min(minGap, gap); sumGap += gap; gs[gi++] = g;
                }
                if (!supported)
                    foreach (var (ot, ob) in rendB)
                    {
                        if (ot.IsChildOf(tr) || tr.IsChildOf(ot)) continue;
                        if (ob.max.y < b.min.y - 0.12f || ob.max.y > b.min.y + 0.3f || ob.min.y > b.min.y - 0.02f) continue;
                        if (ob.max.x < b.center.x - b.extents.x * 0.5f || ob.min.x > b.center.x + b.extents.x * 0.5f) continue;
                        if (ob.max.z < b.center.z - b.extents.z * 0.5f || ob.min.z > b.center.z + b.extents.z * 0.5f) continue;
                        if (ob.size.y > 40f || ob.size.x > 10f || ob.size.z > 10f || ot.name.StartsWith("Rua_") || ot.name.StartsWith("Trilha") || ot.name == "ChaoSujo" || ot.name.StartsWith("Patio") || ot.name.StartsWith("Brita") || ot.name.StartsWith("Acesso") || ot.name.StartsWith("Beco")) continue;   // malhas de chão não seguram nada
                        supported = true; break;
                    }
                if (supported) continue;
                float meanGap = sumGap / 5f;
                // flutua se ALGUM canto fica a mais de 8 cm do chão (no declive: encosta no lado alto e fica no ar no baixo)
                if (maxGap < 0.08f || minGap > 1.0f || b.size.x > 6f || b.size.z > 6f) continue;
                if (meanGap > 0.25f && Physics.OverlapBox(b.center, b.extents + new Vector3(0.15f, 0f, 0.15f), Quaternion.identity, ~0, QueryTriggerInteraction.Ignore)
                        .Any(c => !c.transform.IsChildOf(tr) && c != tcol)) continue;               // preso na parede/num poste
                found++;
                lines.Add((maxGap, $"canto {maxGap:0.00} / média {meanGap:0.00} m  {Path(tr)}"));
                if (fix)
                {
                    bool vehicle = Mathf.Max(b.size.x, b.size.z) > 3f && b.size.y < 2.4f && tr.GetComponentsInChildren<Renderer>().Length > 1;
                    bool flat = vehicle || (b.size.y < 0.45f * Mathf.Max(b.size.x, b.size.z) && b.size.y < 0.6f);
                    if (flat)
                    {
                        // peça chata (tábua, telha, pneu, lixo, pedra): inclina com o terreno (plano pelos 4 cantos)
                        Vector3 ex = new Vector3(2f * sx, ((gs[1] + gs[3]) - (gs[2] + gs[4])) / 2f, 0f), ez = new Vector3(0f, ((gs[1] + gs[2]) - (gs[3] + gs[4])) / 2f, 2f * sz);
                        if (sx > 0.01f && sz > 0.01f)
                        {
                            Vector3 nrm = Vector3.Cross(ez, ex).normalized; if (nrm.y < 0) nrm = -nrm;
                            tr.rotation = Quaternion.FromToRotation(Vector3.up, nrm) * tr.rotation;
                        }
                        Physics.SyncTransforms();
                        var nb = tr.GetComponentsInChildren<Renderer>().Select(r => r.bounds).Aggregate((a, c) => { a.Encapsulate(c); return a; });
                        tr.position += Vector3.down * (nb.min.y - minG + 0.02f);
                    }
                    else tr.position += Vector3.down * (Mathf.Max(0f, meanGap) + 0.02f);     // em pé: só desce (até a média do chão sob ela)
                }
            }
            // resumo por tipo (pai/nome) e depois os casos
            foreach (var gname in lines.GroupBy(q => string.Join("/", q.s.Split('/').Skip(1).Take(2)) + " … " + q.s.Split('/').Last()).OrderByDescending(gq => gq.Count()))
                log.AppendLine($"[{gname.Count()}×, folga até {gname.Max(q => q.gap):0.00} m] {gname.Key}");
            log.AppendLine("----");
            foreach (var l in lines.OrderByDescending(q => q.gap).Take(120)) log.AppendLine(l.s);
            log.AppendLine($"{(fix ? "CORRIGIDOS" : "flutuando")}: {found} de {targets.Count} objetos");
            if (fix) Physics.SyncTransforms();
            return found;
        }

        /// <summary>Relatório: peças PENDURADAS NO AR (base > 30 cm do chão, nada embaixo, nada encostado dos lados) nos
        /// três lugares — placa sem poste, coisa de parede longe da parede.</summary>
        private static int Air(Scene scene, StringBuilder log)
        {
            Physics.SyncTransforms();
            var roots = scene.GetRootGameObjects();
            var terrain = roots.SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).First();
            float G(float x, float z) => terrain.SampleHeight(new Vector3(x, 0, z)) + terrain.transform.position.y;
            var sites = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "Estacao_MorroDoFacho" || t.name == "Vila_SaoBento" || t.name == "Condominio_Mirante").ToList();
            var all = roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(false)).Where(r => r.enabled).Select(r => (t: r.transform, b: r.bounds)).ToList();
            int n = 0;
            foreach (var site in sites)
                foreach (var r in site.GetComponentsInChildren<MeshRenderer>(false))
                {
                    var b = r.bounds; float g = G(b.center.x, b.center.z);
                    if (b.min.y - g < 0.3f || b.min.y - g > 6f || b.size.y > 4f) continue;
                    var e = new Bounds(b.center, b.size + Vector3.one * 0.16f);
                    bool touch = all.Any(o => o.t != r.transform && !o.t.IsChildOf(r.transform) && !r.transform.IsChildOf(o.t) && o.b.Intersects(e) && o.b.size.x < 30f && o.b.size.z < 30f);
                    if (touch) continue;
                    if (Physics.OverlapBox(e.center, e.extents, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore).Any(c => !c.transform.IsChildOf(r.transform))) continue;
                    n++; log.AppendLine($"NO AR {b.min.y - g:0.00} m  {Path(r.transform)}");
                }
            log.AppendLine($"pendurados no ar: {n}");
            return 0;
        }

        private static string Path(Transform t)
        {
            var parts = new List<string>(); for (var p = t; p != null && parts.Count < 5; p = p.parent) parts.Add(p.name);
            parts.Reverse(); return string.Join("/", parts);
        }
    }
}
