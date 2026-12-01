using System.IO;
using System.Text;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>Auditoria de altura da Clear (2026-11-30): CharacterController, olhos, e a altura real dos corpos
    /// (FirstPersonBody: corpo + sombra; Clear.prefab) medida pelos ossos da cabeça e pelos bounds da malha.
    /// Marcador Temp/HeightAudit.pending; relatório em Temp/HeightAudit.txt.</summary>
    [InitializeOnLoad]
    public static class HeightAudit
    {
        private static double next;
        static HeightAudit() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists("Temp/HeightAudit.pending")) return;
            File.Delete("Temp/HeightAudit.pending"); Run();
        };

        private static void Measure(StringBuilder sb, string label, Transform root, Transform reference)
        {
            if (root == null) { sb.AppendLine(label + ": (nada)"); return; }
            var anim = root.GetComponentInChildren<Animator>(true);
            Transform head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) foreach (var t in root.GetComponentsInChildren<Transform>(true)) if (t.name.ToLower().Contains("head") && !t.name.ToLower().Contains("end")) { head = t; break; }
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true)) { minY = Mathf.Min(minY, r.bounds.min.y); maxY = Mathf.Max(maxY, r.bounds.max.y); }
            float baseY = reference != null ? reference.position.y : 0f;
            float vMin = float.MaxValue, vMax = float.MinValue;
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = new Mesh(); smr.BakeMesh(m, true);
                foreach (var v in m.vertices) { float y = smr.transform.TransformPoint(v).y; vMin = Mathf.Min(vMin, y); vMax = Mathf.Max(vMax, y); }
            }
            sb.AppendLine($"{label}: VERTICES assados y=[{vMin - baseY:0.000} .. {vMax - baseY:0.000}] altura_real={vMax - vMin:0.000}");
            sb.AppendLine($"{label}: escala_local={root.localScale.x:0.###} escala_global={root.lossyScale.x:0.###} malha_y=[{minY - baseY:0.000} .. {maxY - baseY:0.000}] altura_malha={maxY - minY:0.000} cabeca_osso={(head != null ? (head.position.y - baseY).ToString("0.000") : "?")} ({head?.name})");
        }

        [MenuItem("Tools/The Delivery/Auditoria - Altura da Clear")]
        public static void Run()
        {
            var sb = new StringBuilder();
            var root = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Player.prefab");
            try
            {
                root.transform.position = Vector3.zero;
                var cc = root.GetComponent<CharacterController>();
                var pc = root.GetComponent<PlayerController>();
                var so = new SerializedObject(pc);
                sb.AppendLine($"CharacterController: height={cc.height} center={cc.center} radius={cc.radius} step={cc.stepOffset}");
                foreach (var n in new[] { "standHeight", "crouchHeight", "standEyeHeight", "crouchEyeHeight" })
                    sb.AppendLine($"  {n}={so.FindProperty(n)?.floatValue}");
                var fpb = root.GetComponentInChildren<FirstPersonBody>(true);
                if (fpb != null)
                {
                    sb.AppendLine($"FirstPersonBody em {fpb.transform.name} localPos={fpb.transform.localPosition}");
                    Measure(sb, "  corpo", fpb.BodyAnimator != null ? fpb.BodyAnimator.transform : null, root.transform);
                    Measure(sb, "  sombra", fpb.ShadowAnimator != null ? fpb.ShadowAnimator.transform : null, root.transform);
                }
                foreach (Transform c in root.transform) sb.AppendLine($"  filho {c.name} localPos={c.localPosition}");
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            var clear = PrefabUtility.LoadPrefabContents("Assets/_Project/Prefabs/Clear.prefab");
            try { clear.transform.position = Vector3.zero; Measure(sb, "Clear.prefab", clear.transform, clear.transform); }
            finally { PrefabUtility.UnloadPrefabContents(clear); }
            File.WriteAllText("Temp/HeightAudit.txt", sb.ToString());
            Debug.Log("[HeightAudit]\n" + sb);
        }
    }
}
