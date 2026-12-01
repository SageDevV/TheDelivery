using System.IO;
using TheDelivery.FX;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>Granulado do medo (2026-11-30): põe o <see cref="FearGrain"/> no Player.prefab, no mesmo objeto do
    /// ProximityHeartbeat, com o shader referenciado (entra no build). Marcador Temp/FearGrainSetup.pending.</summary>
    [InitializeOnLoad]
    public static class FearGrainSetup
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private static double next;

        static FearGrainSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/FearGrainSetup.pending")) return;
            File.Delete("Temp/FearGrainSetup.pending"); Run();
        };

        [MenuItem("Tools/The Delivery/Granulado do medo no Player")]
        public static void Run()
        {
            string report;
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var hb = root.GetComponentInChildren<ProximityHeartbeat>(true);
                var host = hb != null ? hb.gameObject : root;
                var fg = host.GetComponent<FearGrain>() ?? host.AddComponent<FearGrain>();
                var so = new SerializedObject(fg);
                var sh = AssetDatabase.LoadAssetAtPath<Shader>("Assets/_Project/Shaders/FearGrain.shader");
                so.FindProperty("shader").objectReferenceValue = sh;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                report = $"FearGrain em {host.name} (shader {(sh != null ? "ok" : "FALTANDO")}).";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            File.WriteAllText("Temp/FearGrainSetup.txt", report);
            Debug.Log("[FearGrainSetup] " + report);
        }
    }
}
