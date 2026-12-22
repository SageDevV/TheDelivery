using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Sonda (só leitura) do espaço em volta da porta do vizinho (Ato 3), no referencial da porta FECHADA
    /// (x para dentro do apartamento, z ao longo da folha, origem na dobradiça). Mapa ASCII de onde cabe um corpo
    /// (cápsula r 15 cm) e de onde há NavMesh, para coreografar a animação nova de fechar a porta.
    /// Marcador Temp/NeighborSpaceProbe.pending → Temp/NeighborSpaceProbe.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NeighborSpaceProbe
    {
        private const string Marker = "Temp/NeighborSpaceProbe.pending";
        private const string ScenePath = "Assets/Scenes/Apartment.unity";

        static NeighborSpaceProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NeighborSpaceProbe.txt", log.ToString());
        }

        private static string V(Vector3 v) => $"({v.x:0.00}, {v.y:0.00}, {v.z:0.00})";

        private static void Run(StringBuilder log)
        {
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var director = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Act3Director>(true)).FirstOrDefault();
                var so = new SerializedObject(director);
                var door = so.FindProperty("neighborDoor").objectReferenceValue as Door;
                var neighbor = so.FindProperty("neighbor").objectReferenceValue as GameObject;
                var spawn = so.FindProperty("neighborSpawn").objectReferenceValue as Transform;
                var zone = so.FindProperty("neighborDoorZone").objectReferenceValue as Transform;
                Quaternion rot = door.transform.rotation; Vector3 hinge = door.transform.position;
                float floorY = spawn.position.y;
                var ignore = new HashSet<Collider>(door.GetComponentsInChildren<Collider>(true));
                if (neighbor != null) foreach (var c in neighbor.GetComponentsInChildren<Collider>(true)) ignore.Add(c);
                foreach (var cc in Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include)) ignore.Add(cc);
                log.AppendLine($"dobradiça {V(hinge)} | chão do vizinho y {floorY:0.000} | surgir local {V(Quaternion.Inverse(rot) * (spawn.position - hinge))} | zona Clear local {V(Quaternion.Inverse(rot) * (zone.position - hinge))}");
                log.AppendLine("ignorados: " + string.Join(", ", ignore.Select(c => c.name).Distinct()));

                // colisores da porta (folha e batente), para saber o que é parede
                var names = new Dictionary<string, int>();
                var sb = new StringBuilder();
                log.AppendLine("mapa (linhas = x para dentro, de -0,4 a 2,2; colunas = z de -1,0 a 2,4, passo 0,1)  .=livre  n=livre sem NavMesh  #=bate  D=dobradiça  B=borda fechada");
                var header = new StringBuilder("        ");
                for (int iz = 0; iz <= 34; iz++) { float z = -1.0f + iz * 0.1f; header.Append(Mathf.Abs(z - Mathf.Round(z)) < 0.01f ? (Mathf.RoundToInt(z) >= 0 ? Mathf.RoundToInt(z).ToString()[0] : '-') : ' '); }
                log.AppendLine(header.ToString());
                for (int ix = 0; ix <= 26; ix++)
                {
                    float x = -0.4f + ix * 0.1f;
                    var row = new StringBuilder($"x {x,5:0.0} ");
                    for (int iz = 0; iz <= 34; iz++)
                    {
                        float z = -1.0f + iz * 0.1f;
                        if (Mathf.Abs(x) < 0.05f && Mathf.Abs(z) < 0.05f) { row.Append('D'); continue; }
                        if (Mathf.Abs(x) < 0.05f && Mathf.Abs(z - 0.97f) < 0.05f) { row.Append('B'); continue; }
                        Vector3 p = hinge + rot * new Vector3(x, 0f, z); p.y = floorY;
                        var hits = Physics.OverlapCapsule(p + Vector3.up * 0.30f, p + Vector3.up * 1.70f, 0.15f, ~0, QueryTriggerInteraction.Ignore)
                            .Where(c => !ignore.Contains(c)).ToArray();
                        if (hits.Length > 0)
                        {
                            row.Append('#');
                            foreach (var h in hits) { names.TryGetValue(h.name, out int k); names[h.name] = k + 1; }
                            continue;
                        }
                        bool nav = UnityEngine.AI.NavMesh.SamplePosition(p, out var nh, 0.12f, UnityEngine.AI.NavMesh.AllAreas);
                        row.Append(nav ? '.' : 'n');
                    }
                    log.AppendLine(row.ToString());
                }
                log.AppendLine("bloqueios: " + string.Join(", ", names.OrderByDescending(k => k.Value).Take(25).Select(k => $"{k.Key}×{k.Value}")));

                if (neighbor != null)
                {
                    log.AppendLine($"vizinho: raiz y {neighbor.transform.position.y:0.000} | componentes: " + string.Join(", ", neighbor.GetComponents<Component>().Select(c => c.GetType().Name)));
                    var anim = neighbor.GetComponentInChildren<Animator>(true);
                    if (anim != null) log.AppendLine($"  Animator em {anim.name}: applyRootMotion {anim.applyRootMotion}, avatar {(anim.avatar != null ? anim.avatar.name : "-")}, escala {anim.transform.lossyScale.y:0.000}");
                    foreach (var t in neighbor.GetComponentsInChildren<Transform>(true).Where(t => t.name.EndsWith("LeftToeBase") || t.name.EndsWith("LeftFoot") || t.name.EndsWith("Hips")))
                        log.AppendLine($"  {t.name} y {t.position.y:0.000}");
                }
                var pl = Object.FindObjectsByType<CharacterController>(FindObjectsInactive.Include).FirstOrDefault();
                if (pl != null)
                {
                    var pcam = pl.GetComponentsInChildren<Camera>(true).FirstOrDefault();
                    log.AppendLine($"Clear: raiz y {pl.transform.position.y:0.000}, altura cc {pl.height:0.00}, centro {pl.center.y:0.00} | câmera y {(pcam != null ? pcam.transform.position.y.ToString("0.000") + " (" + pcam.name + ")" : "-")}");
                }

                // alguns pontos-chave do lado da fechadura, com o que bate
                foreach (var q in new[] { new Vector2(0.25f, 1.10f), new Vector2(0.30f, 1.20f), new Vector2(0.40f, 1.15f), new Vector2(0.55f, 1.15f), new Vector2(0.70f, 1.05f), new Vector2(0.90f, 0.85f), new Vector2(0.35f, 0.62f) })
                {
                    Vector3 p = hinge + rot * new Vector3(q.x, 0f, q.y); p.y = floorY;
                    var hits = Physics.OverlapCapsule(p + Vector3.up * 0.30f, p + Vector3.up * 1.70f, 0.18f, ~0, QueryTriggerInteraction.Ignore).Where(c => !ignore.Contains(c)).ToArray();
                    Physics.Raycast(p + Vector3.up * 1.0f, Vector3.down, out var fh, 3f, ~0, QueryTriggerInteraction.Ignore);
                    log.AppendLine($"ponto ({q.x:0.00}, {q.y:0.00}): {(hits.Length == 0 ? "livre" : "bate em " + string.Join(", ", hits.Select(h => h.name)))} | chão {fh.point.y:0.000} ({(fh.collider != null ? fh.collider.name : "-")})");
                }
                // paredes: raios horizontais a 1,2 m saindo da dobradiça e da borda
                foreach (var dir in new[] { new Vector3(1, 0, 0), new Vector3(0, 0, 1), new Vector3(0, 0, -1), new Vector3(1, 0, 1).normalized })
                {
                    foreach (var o in new[] { new Vector3(0.15f, 0, 1.1f), new Vector3(0.15f, 0, -0.15f), new Vector3(0.6f, 0, 0.5f) })
                    {
                        Vector3 p = hinge + rot * o; p.y = floorY + 1.2f;
                        Vector3 d = rot * dir;
                        string r = Physics.Raycast(p, d, out var h, 4f, ~0, QueryTriggerInteraction.Ignore) && !ignore.Contains(h.collider) ? $"{h.distance:0.00} m ({h.collider.name})" : "nada até 4 m";
                        log.AppendLine($"raio de {V(o)} para {V(dir)}: {r}");
                    }
                }
            }
            finally { if (!wasLoaded) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
