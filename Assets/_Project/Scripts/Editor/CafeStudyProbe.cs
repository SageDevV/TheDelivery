using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Narrative;
using TheDelivery.Interaction;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Diagnóstico do ESTUDO na Cafeteria (2026-12-22): onde ficam a cadeira e a câmera da Clear, o assento da Marina,
    /// a mesa (tampo), o caderno, o livro, as canetas, o relógio e as luzes — tudo no mundo E no referencial do assento
    /// de cada uma (x = direita, y = cima, z = frente), para montar as animações de estudo no Blender.
    /// Marcador Temp/CafeStudyProbe.pending → Temp/CafeStudyProbe.txt. Só lê; não salva nada.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeStudyProbe
    {
        private const string Marker = "Temp/CafeStudyProbe.pending";
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";

        static CafeStudyProbe() => EditorApplication.update += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Marker)) return;
            File.Delete(Marker);
            var sb = new StringBuilder();
            try { Run(sb); } catch (System.Exception e) { sb.AppendLine("ERRO " + e); }
            sb.AppendLine("FIM");
            File.WriteAllText("Temp/CafeStudyProbe.txt", sb.ToString());
        };

        private static string V(Vector3 v) => $"({v.x:0.000}, {v.y:0.000}, {v.z:0.000})";
        private static string Path(Transform t) => t.parent == null ? t.name : Path(t.parent) + "/" + t.name;

        private static void Run(StringBuilder sb)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                var dir = all.Select(t => t.GetComponent<Act1Director>()).FirstOrDefault(d => d != null);
                if (dir == null) { sb.AppendLine("sem Act1Director"); return; }
                var so = new SerializedObject(dir);
                Transform T(string f) { var o = so.FindProperty(f)?.objectReferenceValue; return o is Component c ? c.transform : o is GameObject g ? g.transform : null; }

                var chair = T("clearChair");
                var marinaSit = T("marinaSitPoint");
                var marina = T("marina");
                var phone = T("marinaCallPhone");
                Transform seatCam = null;
                if (chair != null) { var cso = new SerializedObject(chair.GetComponent<SittableChair>()); seatCam = (cso.FindProperty("seatCameraPoint")?.objectReferenceValue as Transform); }

                void Dump(string label, Transform t)
                {
                    if (t == null) { sb.AppendLine($"{label}: VAZIO"); return; }
                    sb.AppendLine($"{label}: {Path(t)} pos {V(t.position)} rot {V(t.eulerAngles)} escala {V(t.lossyScale)} static {t.gameObject.isStatic} ativo {t.gameObject.activeInHierarchy}");
                    var r = t.GetComponentInChildren<Renderer>(true);
                    if (r != null) sb.AppendLine($"   bounds centro {V(r.bounds.center)} tam {V(r.bounds.size)}");
                }
                Dump("cadeira da Clear", chair);
                Dump("câmera sentada (seatCameraPoint)", seatCam);
                Dump("assento da Marina (marinaSitPoint)", marinaSit);
                Dump("Marina", marina);
                if (marina != null)
                {
                    var an = marina.GetComponentInChildren<Animator>(true);
                    if (an != null) sb.AppendLine($"   animator em {Path(an.transform)} local {V(an.transform.localPosition)} rot {V(an.transform.localEulerAngles)} escala {V(an.transform.localScale)} avatar {(an.avatar != null ? an.avatar.name : "-")} humano {(an.avatar != null && an.avatar.isHuman)} controller {(an.runtimeAnimatorController != null ? an.runtimeAnimatorController.name : "-")}");
                    foreach (var smr in marina.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        sb.AppendLine($"   pele {smr.name} malha {(smr.sharedMesh != null ? smr.sharedMesh.name : "-")} vértices {(smr.sharedMesh != null ? smr.sharedMesh.vertexCount : 0)} raiz {(smr.rootBone != null ? smr.rootBone.name : "-")}");
                }
                Dump("celular da mesa", phone);

                foreach (var n in new[] { "StudyNotes", "Textbook", "Pens", "Phone", "WallClock" })
                    foreach (var t in all.Where(t => t.name == n)) Dump(n, t);

                // a mesa da Clear: o CafeteriaTable sob o caderno
                var notes = all.FirstOrDefault(t => t.name == "StudyNotes");
                foreach (var t in all.Where(t => t.name.Contains("CafeteriaTable")))
                {
                    var r = t.GetComponent<Renderer>();
                    if (r == null || notes == null) continue;
                    var b = r.bounds; var p = notes.position;
                    if (p.x < b.min.x - 0.3f || p.x > b.max.x + 0.3f || p.z < b.min.z - 0.3f || p.z > b.max.z + 0.3f) continue;
                    sb.AppendLine($"MESA da Clear: {Path(t)} bounds min {V(b.min)} max {V(b.max)}");
                    // altura do tampo por raio (MeshCollider temporário)
                    var mc = t.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = t.GetComponent<MeshFilter>()?.sharedMesh;
                    Physics.SyncTransforms();
                    foreach (var q in new[] { b.center, notes.position })
                        if (mc.Raycast(new Ray(new Vector3(q.x, b.max.y + 1f, q.z), Vector3.down), out var hit, 3f))
                            sb.AppendLine($"   tampo em {V(new Vector3(q.x, 0, q.z))}: y {hit.point.y:0.000}");
                    Object.DestroyImmediate(mc);
                }

                // tudo no referencial de cada assento (x direita, y cima, z frente)
                void Local(string label, Transform frame)
                {
                    if (frame == null) return;
                    sb.AppendLine($"--- no referencial de {label} (frente {V(frame.forward)}):");
                    foreach (var n in new[] { "StudyNotes", "Textbook", "Pens", "Phone", "WallClock" })
                        foreach (var t in all.Where(t => t.name == n))
                        {
                            var r = t.GetComponent<Renderer>();
                            sb.AppendLine($"   {n}: {V(frame.InverseTransformPoint(t.position))}" + (r != null ? $" bounds {V(frame.InverseTransformPoint(r.bounds.min))}..{V(frame.InverseTransformPoint(r.bounds.max))}" : ""));
                        }
                    if (seatCam != null) sb.AppendLine($"   câmera da Clear: {V(frame.InverseTransformPoint(seatCam.position))}");
                    if (marinaSit != null) sb.AppendLine($"   assento da Marina: {V(frame.InverseTransformPoint(marinaSit.position))}");
                }
                Local("assento da Marina", marinaSit);
                Local("câmera da Clear", seatCam);

                foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(l => l.gameObject.scene == scene))
                    sb.AppendLine($"luz {Path(l.transform)} {l.type} int {l.intensity:0.00} cor {l.color} ativo {l.isActiveAndEnabled} modo {l.lightmapBakeType}");
                sb.AppendLine($"ambiente {RenderSettings.ambientMode} cor {RenderSettings.ambientLight} int {RenderSettings.ambientIntensity:0.00} céu {(RenderSettings.skybox != null ? RenderSettings.skybox.name : "-")}");
                foreach (var v in Object.FindObjectsByType<UnityEngine.Rendering.Volume>(FindObjectsInactive.Include, FindObjectsSortMode.None).Where(v => v.gameObject.scene == scene))
                    sb.AppendLine($"volume {Path(v.transform)} global {v.isGlobal} perfil {(v.sharedProfile != null ? v.sharedProfile.name : "-")}");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
