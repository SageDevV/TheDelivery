using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Characters;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Monta o <see cref="CupFaceGuard"/> do senhor da Cafeteria (2026-12-21): mapa de profundidade do rosto (vértices da malha
    /// presos à cabeça, no espaço da cabeça) + pontos da xícara (no espaço do 'Hand'). A malha só pode ser lida aqui no Editor
    /// (no Play ela não é legível). Marcador Temp/CupFaceGuard.pending → Temp/CupFaceGuard.txt. Idempotente.
    /// </summary>
    [InitializeOnLoad]
    public static class CupFaceGuardSetup
    {
        private const string Marker = "Temp/CupFaceGuard.pending";
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";
        private const float Cell = 0.008f;

        static CupFaceGuardSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/CupFaceGuard.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Ato 1 - Xícara não entra no rosto do senhor")]
        private static void Menu() { File.WriteAllText(Marker, ""); }

        private static string V(Vector3 v) => $"({v.x:0.000}, {v.y:0.000}, {v.z:0.000})";

        private static void Run(StringBuilder log)
        {
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (wasLoaded && scene.isDirty) { log.AppendLine("PULEI: Cafeteria aberta com mudanças não salvas"); return; }
            try
            {
                var att = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BoneAttachment>(true)).FirstOrDefault();
                if (att == null || att.Bone == null) { log.AppendLine("sem BoneAttachment com bone"); return; }
                var root = att.GetComponentInParent<Animator>(true)?.transform ?? att.transform.parent;
                var bones = root.GetComponentsInChildren<Transform>(true);
                Transform Bone(string n) => bones.FirstOrDefault(b => b.name == "mixamorig:" + n) ?? bones.FirstOrDefault(b => b.name.EndsWith(n));
                var head = Bone("Head");
                var arm = att.Bone.parent != null ? att.Bone.parent.parent : null;   // LeftHand → LeftForeArm → LeftArm
                log.AppendLine($"senhor {root.name} | xícara presa a {att.Bone.name} | cabeça {head?.name} | braço que gira {arm?.name}");
                if (head == null || arm == null) { log.AppendLine("faltou osso"); return; }

                // pose de repouso: a do Editor. O BoneAttachment (ExecuteAlways) põe o 'Hand' no bone antes de medir
                var hand = att.transform;
                att.Predict(out var hp0, out var hr0);
                hand.SetPositionAndRotation(hp0, hr0);

                // para onde o rosto olha: dos calcanhares para os dedos dos pés (a raiz do FBX vem girada)
                var lt = Bone("LeftToeBase"); var rt = Bone("RightToeBase"); var lf = Bone("LeftFoot"); var rf = Bone("RightFoot");
                Vector3 fwd = lt != null && rt != null && lf != null && rf != null
                    ? Vector3.ProjectOnPlane((lt.position + rt.position - lf.position - rf.position) * 0.5f, Vector3.up).normalized
                    : Vector3.ProjectOnPlane(root.forward, Vector3.up).normalized;
                log.AppendLine($"frente do corpo (pés) {V(fwd)} | raiz.forward {V(root.forward)}");

                // vértices presos à cabeça (e filhos dela), no mundo
                var headFamily = new HashSet<Transform>(head.GetComponentsInChildren<Transform>(true));
                var pts = new List<Vector3>();
                foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    var mesh = smr.sharedMesh;
                    if (mesh == null) continue;
                    var bw = mesh.boneWeights; var sb = smr.bones;
                    if (bw == null || bw.Length != mesh.vertexCount) { log.AppendLine($"  {smr.name}: sem pesos legíveis"); continue; }
                    bool[] isHead = sb.Select(b => b != null && headFamily.Contains(b)).ToArray();
                    float W(int i, float w) => i >= 0 && i < isHead.Length && isHead[i] ? w : 0f;
                    var baked = new Mesh();
                    smr.BakeMesh(baked, true);
                    var vs = baked.vertices;
                    // o BakeMesh devolve no espaço do renderer; testo as duas leituras e fico com a que põe a cabeça em volta do osso
                    var sel = Enumerable.Range(0, vs.Length).Where(i => W(bw[i].boneIndex0, bw[i].weight0) + W(bw[i].boneIndex1, bw[i].weight1) + W(bw[i].boneIndex2, bw[i].weight2) + W(bw[i].boneIndex3, bw[i].weight3) >= 0.6f).ToList();
                    if (sel.Count == 0) { Object.DestroyImmediate(baked); continue; }
                    var mA = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                    var mB = smr.transform.localToWorldMatrix;
                    Vector3 cA = sel.Aggregate(Vector3.zero, (a, i) => a + mA.MultiplyPoint3x4(vs[i])) / sel.Count;
                    Vector3 cB = sel.Aggregate(Vector3.zero, (a, i) => a + mB.MultiplyPoint3x4(vs[i])) / sel.Count;
                    float dA = Vector3.Distance(cA, head.position), dB = Vector3.Distance(cB, head.position);
                    var m = dA <= dB ? mA : mB;
                    log.AppendLine($"  {smr.name}: {sel.Count} vértices na cabeça | centro a {Mathf.Min(dA, dB) * 100f:0.0} cm do osso (leitura {(dA <= dB ? "sem escala" : "com escala")}; a outra {Mathf.Max(dA, dB) * 100f:0} cm)");
                    foreach (var i in sel) pts.Add(m.MultiplyPoint3x4(vs[i]));
                    Object.DestroyImmediate(baked);
                }
                if (pts.Count < 50) { log.AppendLine("poucos vértices do rosto"); return; }

                Quaternion ih = Quaternion.Inverse(head.rotation);
                Vector3 fL = (ih * fwd).normalized;
                Vector3 uL = Vector3.ProjectOnPlane(ih * Vector3.up, fL).normalized;
                Vector3 rL = Vector3.Cross(uL, fL);
                var loc = pts.Select(p => ih * (p - head.position)).Select(l => new Vector3(Vector3.Dot(l, rL), Vector3.Dot(l, uL), Vector3.Dot(l, fL))).ToList();
                float fMin = loc.Min(l => l.z), fMax = loc.Max(l => l.z);
                var front = loc.Where(l => l.z > (fMin + fMax) * 0.5f).ToList();
                float rMin = front.Min(l => l.x) - Cell, rMax = front.Max(l => l.x) + Cell;
                float uMin = front.Min(l => l.y) - Cell, uMax = front.Max(l => l.y) + Cell;
                int nx = Mathf.CeilToInt((rMax - rMin) / Cell), ny = Mathf.CeilToInt((uMax - uMin) / Cell);
                var depth = Enumerable.Repeat(-1f, nx * ny).ToArray();
                foreach (var l in front)
                {
                    int ix = Mathf.Clamp(Mathf.FloorToInt((l.x - rMin) / Cell), 0, nx - 1), iy = Mathf.Clamp(Mathf.FloorToInt((l.y - uMin) / Cell), 0, ny - 1);
                    int k = iy * nx + ix;
                    if (l.z > depth[k]) depth[k] = l.z;
                }
                // tapa buracos entre vértices (malha esparsa no rosto): vizinho mais alto
                var filled = (float[])depth.Clone();
                for (int y = 0; y < ny; y++)
                    for (int x = 0; x < nx; x++)
                    {
                        if (depth[y * nx + x] > -0.5f) continue;
                        float best = -1f; int n = 0;
                        for (int dy = -1; dy <= 1; dy++)
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int xx = x + dx, yy = y + dy;
                                if (xx < 0 || yy < 0 || xx >= nx || yy >= ny) continue;
                                float v = depth[yy * nx + xx];
                                if (v > -0.5f) { n++; if (v > best) best = v; }
                            }
                        if (n >= 3) filled[y * nx + x] = best;
                    }
                int cells = filled.Count(v => v > -0.5f);
                var nose = front.OrderByDescending(l => l.z).First();
                // perfil do meio do rosto (r = nariz ± 1 cm), de cima para baixo: acha lábios e boca
                {
                    int cx = Mathf.Clamp(Mathf.FloorToInt((nose.x - rMin) / Cell), 0, nx - 1);
                    var sb = new StringBuilder("perfil (u cm: f cm): ");
                    for (int y = ny - 1; y >= 0; y--)
                    {
                        float best = -1f;
                        for (int dx = -1; dx <= 1; dx++) { int xx = cx + dx; if (xx >= 0 && xx < nx) best = Mathf.Max(best, filled[y * nx + xx]); }
                        float u = uMin + (y + 0.5f) * Cell;
                        if (best > -0.5f && u < nose.y + 0.03f && u > nose.y - 0.12f) sb.Append($"{u * 100f:0.0}:{best * 100f:0.0}  ");
                    }
                    log.AppendLine(sb.ToString());
                }
                log.AppendLine($"rosto: {pts.Count} vértices, frente de {fMin * 100f:0.0} a {fMax * 100f:0.0} cm do osso | ponta do nariz r={nose.x * 100f:0.0} u={nose.y * 100f:0.0} f={nose.z * 100f:0.0} cm | mapa {nx}×{ny} de {Cell * 1000f:0} mm, {cells} células com pele");

                // xícara no espaço do 'Hand'
                var mf = hand.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.sharedMesh != null);
                if (mf == null) { log.AppendLine("sem malha da xícara"); return; }
                var cv = mf.sharedMesh.vertices;
                int step = Mathf.Max(1, cv.Length / 600);
                Quaternion ihand = Quaternion.Inverse(hand.rotation);
                var cup = new List<Vector3>();
                for (int i = 0; i < cv.Length; i += step) cup.Add(ihand * (mf.transform.TransformPoint(cv[i]) - hand.position));
                var cb = mf.GetComponent<Renderer>().bounds;
                log.AppendLine($"xícara: {mf.sharedMesh.name}, {cv.Length} vértices → {cup.Count} pontos | tamanho no mundo {V(cb.size * 100f)} cm");

                var guard = root.GetComponent<CupFaceGuard>();
                bool added = guard == null;
                if (added) guard = Undo.AddComponent<CupFaceGuard>(root.gameObject);
                guard.Configure(att, head, arm, fL, uL, new Vector2(rMin, uMin), Cell, nx, ny, filled, cup.ToArray());
                EditorUtility.SetDirty(guard);
                log.AppendLine($"{(added ? "+" : "=")} CupFaceGuard em {root.name} | entrada na pose do Editor: {guard.Penetration() * 100f:0.0} cm");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena Cafeteria salva");
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
