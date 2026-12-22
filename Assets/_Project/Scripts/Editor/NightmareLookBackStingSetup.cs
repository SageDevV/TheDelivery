using System.IO;
using System.Text;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo (2026-12-22): liga o SUSTO DA VIRADA — o som que toca quando a Clear se vira e vê a criatura — no
    /// <see cref="NightmareDirector"/> da cena Nightmare. Clipe escolhido pelo usuário: o candidato A2 do ElevenLabs
    /// (violinos dissonantes sobre grave profundo), em <c>SoundEffects/NightmareLookBackSting.wav</c>, golpe aos 0 s.
    /// Marcador Temp/NightmareLookBackSting.pending → Temp/NightmareLookBackSting.txt. Idempotente.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareLookBackStingSetup
    {
        private const string Marker = "Temp/NightmareLookBackSting.pending";
        private const string ScenePath = "Assets/Scenes/Nightmare.unity";
        private const string ClipPath = "Assets/_Project/SoundEffects/NightmareLookBackSting.wav";
        private const float HitTime = 0f;
        private const float DuckTo = 0.5f;

        static NightmareLookBackStingSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NightmareLookBackSting.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Prólogo - Susto da virada (ver a criatura)")]
        private static void Menu() { File.WriteAllText(Marker, ""); }

        private static void Run(StringBuilder log)
        {
            // 1) clipe: carregado com a cena (o golpe não pode esperar o arquivo no quadro da revelação)
            if (AssetImporter.GetAtPath(ClipPath) is AudioImporter ai)
            {
                var ss = ai.defaultSampleSettings;
                if (!ss.preloadAudioData || ss.loadType != AudioClipLoadType.DecompressOnLoad)
                {
                    ss.preloadAudioData = true;
                    ss.loadType = AudioClipLoadType.DecompressOnLoad;
                    ai.defaultSampleSettings = ss;
                    ai.SaveAndReimport();
                    log.AppendLine("import: preload ligado, DecompressOnLoad");
                }
            }
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (clip == null) { log.AppendLine("clipe não encontrado: " + ClipPath); return; }
            log.AppendLine($"clipe {clip.name}: {clip.length:0.00}s, {clip.frequency} Hz, {clip.channels} canais");

            // 2) cena
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (wasLoaded && scene.isDirty) { log.AppendLine("PULEI: Nightmare aberta com mudanças não salvas"); return; }
            try
            {
                NightmareDirector director = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    director = root.GetComponentInChildren<NightmareDirector>(true);
                    if (director != null) break;
                }
                if (director == null) { log.AppendLine("NightmareDirector não encontrado na cena"); return; }

                var so = new SerializedObject(director);
                so.FindProperty("lookBackStingSound").objectReferenceValue = clip;
                so.FindProperty("lookBackStingHitTime").floatValue = HitTime;
                so.FindProperty("lookBackStingVolume").floatValue = 1f;
                so.FindProperty("lookBackStingDuckTo").floatValue = DuckTo;
                so.FindProperty("lookBackStingEdgeMargin").floatValue = 10f;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"{director.name}: susto da virada = {clip.name} | golpe aos {HitTime:0.00}s | volume 1 | resto abaixa para {DuckTo:0.00} | margem 10°");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena Nightmare salva");
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
