using System.IO;
using TheDelivery.FX;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ÁUDIO DOS ESCONDERIJOS EM QUALQUER ATO (2026-11-30): a respiração ofegante (HidingBreath) passa a ficar no
    /// Player.prefab — antes só existia na cena do apartamento, e no navio (Ato 5) ela se escondia em silêncio. O microfone
    /// (MicrophoneNoiseSensor) já está no Player e agora escuta sozinho com um caçador ativo. Marcador
    /// Temp/HideAudioSetup.pending; relatório em Temp/HideAudioSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class HideAudioSetup
    {
        private const string PrefabPath = "Assets/_Project/Prefabs/Player.prefab";
        private static double next;

        static HideAudioSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/HideAudioSetup.pending")) return;
            File.Delete("Temp/HideAudioSetup.pending"); Run();
        };

        [MenuItem("Tools/The Delivery/Esconderijos - Respiração no Player")]
        public static void Run()
        {
            string report;
            var root = PrefabUtility.LoadPrefabContents(PrefabPath);
            try
            {
                var hb = root.GetComponentInChildren<HidingBreath>(true);
                if (hb == null)
                {
                    var go = new GameObject("HidingBreath");
                    go.transform.SetParent(root.transform, false);
                    go.AddComponent<AudioSource>();
                    hb = go.AddComponent<HidingBreath>();
                }
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/HidingPanting.wav");
                var so = new SerializedObject(hb);
                so.FindProperty("breathLoop").objectReferenceValue = clip;
                so.FindProperty("volume").floatValue = 0.35f;
                so.ApplyModifiedPropertiesWithoutUndo();
                PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
                report = $"HidingBreath no Player.prefab (clip {(clip != null ? clip.name : "FALTANDO")}).";
            }
            finally { PrefabUtility.UnloadPrefabContents(root); }
            File.WriteAllText("Temp/HideAudioSetup.txt", report);
            Debug.Log("[HideAudioSetup] " + report);
        }
    }
}
