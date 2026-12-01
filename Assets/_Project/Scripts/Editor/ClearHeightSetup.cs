using System.IO;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ALTURA DA CLEAR ~1,56 m (2026-11-30). Antes o corpo de colisão tinha 1,80 m e os olhos ficavam a 1,65 m — acima da
    /// cabeça do próprio modelo (1,58 m medidos nos vértices). Agora: corpo 1,56 m, olhos 1,45 m, agachada 0,90 m com
    /// olhos a 0,76 m; o corpo em 1ª pessoa e a sombra levemente reduzidos (1,58 → 1,56). Marcador
    /// Temp/ClearHeightSetup.pending; relatório em Temp/ClearHeightSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class ClearHeightSetup
    {
        public const float Height = 1.56f, Eye = 1.45f, CrouchHeight = 0.9f, CrouchEye = 0.76f;
        private const float ModelHeight = 1.581f;   // medido (HeightAudit, vértices assados)
        private const string PrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private static double next;

        static ClearHeightSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/ClearHeightSetup.pending")) return;
            File.Delete("Temp/ClearHeightSetup.pending"); Run();
        };

        [MenuItem("Tools/The Delivery/Clear - Altura 1,56 m")]
        public static void Run()
        {
            string report;
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var pc = root.GetComponent<PlayerController>();
                var so = new SerializedObject(pc);
                so.FindProperty("standHeight").floatValue = Height;
                so.FindProperty("crouchHeight").floatValue = CrouchHeight;
                so.FindProperty("standEyeHeight").floatValue = Eye;
                so.FindProperty("crouchEyeHeight").floatValue = CrouchEye;
                so.ApplyModifiedPropertiesWithoutUndo();

                var cc = root.GetComponent<CharacterController>();
                cc.height = Height;
                cc.center = new Vector3(0f, Height * 0.5f + cc.skinWidth, 0f);

                var holder = root.transform.Find("CameraHolder");
                if (holder != null) holder.localPosition = new Vector3(holder.localPosition.x, Eye, holder.localPosition.z);

                float s = Height / ModelHeight;
                var fpb = root.GetComponentInChildren<FirstPersonBody>(true);
                if (fpb != null)
                    foreach (var a in new[] { fpb.BodyAnimator, fpb.ShadowAnimator })
                        if (a != null) a.transform.localScale = Vector3.one * s;

                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                report = $"Clear: corpo {Height} m, olhos {Eye} m, agachada {CrouchHeight}/{CrouchEye} m; CC center {cc.center.y:0.000}; " +
                         $"CameraHolder {(holder != null ? "ok" : "FALTANDO")}; corpo/sombra escala {s:0.000}.";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            File.WriteAllText("Temp/ClearHeightSetup.txt", report);
            Debug.Log("[ClearHeightSetup] " + report);
        }
    }
}
