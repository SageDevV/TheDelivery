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
    /// LAMBE-LAMBE NA PAREDE LISA (Interlúdio, 2026-11-30). O RoadStreetFinishSetup encostava o bloco de cartazes
    /// (PosterWall, ~2,2 x 1,2 m) onde achava fachada, e vários ficaram por cima de janelas, vãos e quinas de tijolo —
    /// papel colado no vidro/no ar. Aqui cada bloco é testado com uma grade de raios (vindo da rua): todos têm que bater
    /// numa superfície contínua a ~0 cm do papel. Se não, ele desliza pela parede (até 6 m para cada lado) até achar
    /// um trecho liso que não encoste em loja/porta/pichação; sem trecho, o bloco é desligado. Só mexe nos PosterWall.
    /// Marcador Temp/RoadPosterFix.pending → Temp/RoadPosterFix.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class RoadPosterFix
    {
        private const string ScenePath = "Assets/Scenes/Road.unity";
        private static double next;
        static RoadPosterFix() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/RoadPosterFix.pending")) return;
            File.Delete("Temp/RoadPosterFix.pending"); Run();
        };

        // área de papel do PosterWall, no espaço local (x = ao longo da parede, y = altura); medida da malha
        /// <summary>Parede lisa atrás da área do papel? Mede o plano pela grade de raios (todos acertam, normais
        /// alinhadas, variação de profundidade ≤ 2,5 cm). <paramref name="offset"/> = quanto a parede está atrás (+) ou
        /// na frente (−) da origem do bloco — para assentar o papel nela.</summary>
        private static bool Flat(Transform t, Vector3 pos, Bounds local, List<Collider> ignore, out float offset)
        {
            offset = 0f;
            Vector3 n = t.forward, right = t.right;
            var ds = new List<float>();
            for (int ix = 0; ix < 7; ix++)
                for (int iy = 0; iy < 4; iy++)
                {
                    float lx = Mathf.Lerp(local.min.x + 0.05f, local.max.x - 0.05f, ix / 6f);
                    float ly = Mathf.Lerp(local.min.y + 0.05f, local.max.y - 0.05f, iy / 3f);
                    Vector3 p = pos + right * lx + Vector3.up * ly;
                    var rh = Physics.RaycastAll(p + n * 0.6f, -n, 1.4f, 1 << ProbeLayer, QueryTriggerInteraction.Ignore)
                        .OrderBy(h => h.distance).ToArray();
                    if (rh.Length == 0) return false;
                    if (Vector3.Dot(rh[0].normal, n) < 0.95f) return false;
                    ds.Add(rh[0].distance - 0.6f);
                }
            float mn = ds.Min(), mx = ds.Max();
            if (mx - mn > 0.025f) return false;
            if (Mathf.Abs(mx) > 0.35f) return false;     // parede longe demais (vão, recuo de porta)
            ds.Sort(); offset = ds[ds.Count / 2];
            return true;
        }

        // a geometria VISÍVEL (não os colisores-caixa dos prédios, que passam reto por cima das janelas): colisores de
        // malha temporários numa camada só deles, removidos no fim
        private const int ProbeLayer = 31;

        public static void Run()
        {
            var sb = new StringBuilder();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var posters = all.Where(t => t.name == "PosterWall" && t.GetComponent<MeshFilter>() != null).ToArray();
                var others = all.Where(t => t.parent != null && t.parent.name == "Facades" && t.name != "PosterWall" && t.GetComponent<MeshRenderer>() != null)
                                .Select(t => t.GetComponent<MeshRenderer>().bounds).ToList();
                var temp = new List<GameObject>();
                foreach (var mr in all.Select(t => t.GetComponent<MeshRenderer>()).Where(r => r != null && r.enabled))
                {
                    if (mr.transform.name == "PosterWall") continue;
                    if (!posters.Any(pw => Vector3.Distance(pw.position, mr.bounds.ClosestPoint(pw.position)) < 8f)) continue;
                    var mf = mr.GetComponent<MeshFilter>(); if (mf == null || mf.sharedMesh == null) continue;
                    var go = new GameObject("_probe"); go.layer = ProbeLayer; go.hideFlags = HideFlags.HideAndDontSave;
                    go.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation); go.transform.localScale = mr.transform.lossyScale;
                    go.AddComponent<MeshCollider>().sharedMesh = mf.sharedMesh;
                    temp.Add(go);
                }
                Physics.SyncTransforms();
                foreach (var t in posters) if (!t.gameObject.activeSelf) t.gameObject.SetActive(true);
                int ok = 0, moved = 0, off = 0;
                foreach (var t in posters)
                {
                    var mesh = t.GetComponent<MeshFilter>().sharedMesh;
                    Bounds local = mesh.bounds;   // x ao longo, y altura, z espessura
                    var ignore = t.GetComponentsInChildren<Collider>(true).ToList();
                    Vector3 start = t.position;
                    if (Flat(t, start, local, ignore, out float off0))
                    {
                        t.position = start - t.forward * (off0 - 0.004f); ok++;
                        sb.AppendLine($"ok    {start:F1} (assentado {off0 * 100f:0.0} cm)"); continue;
                    }
                    bool found = false;
                    for (float step = 0.25f; step <= 6f && !found; step += 0.25f)
                        foreach (int sgn in new[] { 1, -1 })
                        {
                            Vector3 p = start + t.right * step * sgn;
                            var wb = new Bounds(p + t.rotation * local.center, t.rotation * local.size);
                            wb.size = new Vector3(Mathf.Abs(wb.size.x), Mathf.Abs(wb.size.y), Mathf.Abs(wb.size.z)) + Vector3.one * 0.3f;
                            if (others.Any(o => o.Intersects(wb))) continue;
                            if (!Flat(t, p, local, ignore, out float off1)) continue;
                            Undo.RecordObject(t, "poster");
                            t.position = p - t.forward * (off1 - 0.004f); found = true; moved++;
                            sb.AppendLine($"moveu {start:F1} -> {p:F1} ({step * sgn:+0.00;-0.00} m)");
                            break;
                        }
                    if (!found) { t.gameObject.SetActive(false); off++; sb.AppendLine($"DESLIGADO {start:F1} (sem parede lisa por perto)"); }
                }
                foreach (var g in temp) Object.DestroyImmediate(g);
                sb.Insert(0, $"(geometria visível: {temp.Count} malhas) ");
                sb.Insert(0, $"PosterWall: {posters.Length} — {ok} já em parede lisa, {moved} movidos, {off} desligados\n");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/RoadPosterFix.txt", sb.ToString());
                Debug.Log("[RoadPosterFix] " + sb);
            }
        }
    }
}
