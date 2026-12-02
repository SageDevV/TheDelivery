using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act6;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 6 — AUDITORIA DE ASSENTAMENTO (2026-12-01). Pedido: "nenhum asset flutuando ou enterrado no terreno" na estrada e
    /// no condomínio. Para cada objeto (prop, poste, placa, muro, NPC) mede a base real (bounds; NPC pelos vértices da pose)
    /// contra o chão logo abaixo (raio de cima para baixo em 5 pontos, ignorando o próprio objeto e gatilhos).
    /// FLUTUA = a base inteira acima do chão (> 3 cm); ENTERRADO = a base inteira abaixo do chão (> 12 cm, fora postes/muros
    /// que afundam de propósito). Casas: piso e fundação contra o chão nas 4 quinas.
    /// Marcador Temp/HighwayGroundAudit.pending → Temp/HighwayGroundAudit.txt. Só lê: não salva a cena.
    /// </summary>
    [InitializeOnLoad]
    public static class HighwayGroundAudit
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private static double next;

        static HighwayGroundAudit() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/HighwayGroundAudit.pending")) return;
            File.Delete("Temp/HighwayGroundAudit.pending"); Run();
        };

        // partes da arquitetura da casa que não são "objetos apoiados"
        private static readonly HashSet<string> HouseArch = new HashSet<string> {
            "Piso", "Fundacao", "Paredes", "Laje", "TelhadoA", "TelhadoB", "Oitao", "TelhadoZinco", "Empena", "Numero",
            "LuzDaSala", "LuzDaVaranda", "MoradorConversa", "AltoFalante", "Varanda", "Arquitetura", "Lote", "Cumeeira" };
        // presos na parede / no alto de propósito
        private static readonly HashSet<string> Mounted = new HashSet<string> { "ACUnit", "Capa", "CondoSign", "WallOutlet", "Charger", "Lampada", "Refletor", "Calha", "Grade", "Arandela", "Medidor", "Camera",
            "CameraSeguranca", "NoticeBoard", "CaixaDeCorreio", "NumeroLote", "CapaMureta", "CapaPilar", "CapaBloco", "CapaDivisa", "SatelliteDish", "HoseReel", "PorchLamp" };

        public static void Run()
        {
            var sb = new StringBuilder();
            var open = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false; Scene scene = open;
            if (!(open.IsValid() && open.isLoaded)) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            try
            {
                Physics.SyncTransforms();
                var roots = scene.GetRootGameObjects();
                var all = roots.SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                Transform Find(string n) => all.FirstOrDefault(t => t.name == n);
                var units = new List<(Transform t, string kind)>();

                var condo = Find("Condominio_Mirante");
                if (condo != null)
                    foreach (Transform c in condo)
                    {
                        if (c.name == "Casas")
                            foreach (Transform h in c)
                            {
                                units.Add((h, "casa"));
                                foreach (Transform p in h) if (!HouseArch.Contains(p.name) && !Mounted.Contains(p.name)) units.Add((p, "prop"));
                                var lote = h.Find("Lote");
                                if (lote != null) foreach (Transform p in lote) if (!Mounted.Contains(p.name)) units.Add((p, p.name.StartsWith("Portao") ? "prop" : "muro"));
                                var vr = h.Find("Varanda");
                                if (vr != null) foreach (Transform p in vr) if (p.name == "Doormat") units.Add((p, "prop"));
                            }
                        else if (c.name == "Detalhes" || c.name == "Muro" || c.name == "Divisas" || c.name == "RuaInterna")
                            foreach (Transform p in c) { if (!Mounted.Contains(p.name)) units.Add((p, c.name == "Detalhes" || p.name == "TrafficSign10" ? "prop" : "muro")); }
                        else if (c.name == "Guarita")
                            foreach (Transform p in c) { if (p.name == "Cadeira" || p.name == "FiltroDeBarro" || p.name == "Bancada") units.Add((p, "prop")); }
                        else units.Add((c, c.name.StartsWith("Poste") ? "poste" : "prop"));
                    }
                var roadRoot = Object.FindObjectsByType<RoadPath>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(r => r.gameObject.scene == scene);
                if (roadRoot != null)
                    foreach (var gname in new[] { "Placas", "Balizadores" })
                    {
                        var g = roadRoot.transform.Find(gname); if (g == null) continue;
                        foreach (Transform p in g) if (!Mounted.Contains(p.name)) units.Add((p, gname == "Placas" ? "placa" : "poste"));
                    }

                int flo = 0, bur = 0, ok = 0;
                var rows = new List<(float sev, string line)>();
                foreach (var (t, kind) in units)
                {
                    if (kind == "casa") { var r = House(t); if (r.sev > 0f) rows.Add(r); else ok++; continue; }
                    if (!BaseOf(t, out float bottom, out Bounds b)) continue;
                    var own = new HashSet<Collider>(t.GetComponentsInChildren<Collider>(true));
                    var gaps = new List<float>();
                    foreach (var o in new[] { Vector2.zero, new Vector2(-.35f, -.35f), new Vector2(.35f, -.35f), new Vector2(-.35f, .35f), new Vector2(.35f, .35f) })
                    {
                        var start = new Vector3(b.center.x + o.x * b.size.x, b.max.y + 0.3f, b.center.z + o.y * b.size.z);
                        var hits = Physics.RaycastAll(start, Vector3.down, b.size.y + 30f, ~0, QueryTriggerInteraction.Ignore).OrderBy(h => h.distance);
                        foreach (var h in hits) { if (own.Contains(h.collider)) continue; gaps.Add(bottom - h.point.y); break; }
                    }
                    if (gaps.Count == 0) { rows.Add((0.5f, $"SEM CHÃO  {Path(t)}")); continue; }
                    float mn = gaps.Min(), mx = gaps.Max();
                    // vegetação nasce com a base afundada de propósito (encosta); NPCs sempre listados
                    bool sinkOk = kind == "poste" || kind == "muro" || kind == "placa" || t.name.StartsWith("Veg_");
                    if (t.name.StartsWith("Morador") || t.name.StartsWith("Moradora"))
                        rows.Add((9f, $"NPC      {t.name}: base {mn * 100f:0}..{mx * 100f:0} cm do chão (ativo={t.gameObject.activeInHierarchy})  @{(Vector3)b.center:F1}"));
                    if (mn > 0.03f) { flo++; rows.Add((mn, $"FLUTUA   {mn * 100f,6:0} cm (base {mn * 100f:0}..{mx * 100f:0} cm)  {Path(t)}  @{(Vector3)b.center:F1}")); }
                    else if (!sinkOk && mx < -0.12f) { bur++; rows.Add((-mx, $"ENTERRADO {-mx * 100f,5:0} cm (base {mn * 100f:0}..{mx * 100f:0} cm)  {Path(t)}  @{(Vector3)b.center:F1}")); }
                    else ok++;
                }
                sb.AppendLine($"Objetos medidos: {units.Count}  ok: {ok}  flutuando: {flo}  enterrados: {bur}  casas com problema: {rows.Count(r => r.line.StartsWith("CASA"))}");
                foreach (var r in rows.OrderByDescending(r => r.sev)) sb.AppendLine(r.line);
            }
            catch (System.Exception e) { sb.AppendLine("ERRO " + e); }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/HighwayGroundAudit.txt", sb.ToString());
                Debug.Log("[HighwayGroundAudit] " + sb.ToString().Split('\n')[0]);
            }
        }

        /// <summary>Base do objeto: o menor y dos vértices da pose atual (personagem) ou dos bounds dos renderers.</summary>
        private static bool BaseOf(Transform t, out float bottom, out Bounds b)
        {
            var rs = t.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled && !(r is ParticleSystemRenderer) && !(r is LineRenderer)).ToArray();
            bottom = 0f; b = default;
            if (rs.Length == 0) return false;
            b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            bottom = b.min.y;
            var smrs = t.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length > 0)
            {
                float vmin = float.MaxValue;
                foreach (var smr in smrs)
                {
                    var m = new Mesh(); smr.BakeMesh(m, true);
                    foreach (var v in m.vertices) vmin = Mathf.Min(vmin, smr.transform.TransformPoint(v).y);
                    Object.DestroyImmediate(m);
                }
                if (vmin < float.MaxValue) bottom = vmin;
            }
            return true;
        }

        private static (float sev, string line) House(Transform h)
        {
            var piso = h.Find("Piso"); if (piso == null) return (0f, null);
            var mf = piso.GetComponent<MeshFilter>(); if (mf == null) return (0f, null);
            var ext = mf.sharedMesh.bounds.extents;
            float floorTop = piso.position.y + ext.y, footBottom = h.position.y - 1.2f;
            var terrain = Terrain.activeTerrains.FirstOrDefault(tr => tr.gameObject.scene == h.gameObject.scene);
            if (terrain == null) return (0f, null);
            float worst = 0f; string what = null;
            foreach (var c in new[] { new Vector3(-ext.x, 0, -ext.z), new Vector3(ext.x, 0, -ext.z), new Vector3(-ext.x, 0, ext.z), new Vector3(ext.x, 0, ext.z) })
            {
                Vector3 w = piso.TransformPoint(c);
                float gy = terrain.SampleHeight(w) + terrain.transform.position.y;
                if (gy < footBottom - 0.02f && footBottom - gy > worst) { worst = footBottom - gy; what = $"fundação no ar {(footBottom - gy) * 100f:0} cm"; }
                if (gy > floorTop + 0.02f && gy - floorTop > worst) { worst = gy - floorTop; what = $"piso enterrado {(gy - floorTop) * 100f:0} cm"; }
            }
            return worst > 0f ? (worst, $"CASA     {what}  {Path(h)}") : (0f, null);
        }

        private static string Path(Transform t) { var s = t.name; int n = 0; while (t.parent != null && n++ < 3) { t = t.parent; s = t.name + "/" + s; } return s; }
    }
}
