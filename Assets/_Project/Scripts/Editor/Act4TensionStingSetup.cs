using System.IO;
using System.Text;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Ato 4 (2026-12-22): a tensão que toca enquanto o vulto (o killer) atravessa o corredor passa a ser o A2 do
    /// pesadelo — <c>SoundEffects/NightmareLookBackSting.wav</c>, violinos dissonantes sobre grave —, tocado UMA vez
    /// (<c>Act4Director.tensionStingOneShot</c>). Só mexe nesses dois campos do <see cref="Act4Director"/> da cena
    /// Apartment. Marcador Temp/Act4TensionSting.pending → Temp/Act4TensionSting.txt. Idempotente.
    /// </summary>
    [InitializeOnLoad]
    public static class Act4TensionStingSetup
    {
        private const string Marker = "Temp/Act4TensionSting.pending";
        private const string ScenePath = "Assets/Scenes/Apartment.unity";
        private const string ClipPath = "Assets/_Project/SoundEffects/NightmareLookBackSting.wav";

        static Act4TensionStingSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act4TensionSting.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Ato 4 - Tensão do vulto = violinos (A2)")]
        private static void Menu() { File.WriteAllText(Marker, ""); }

        private static void Run(StringBuilder log)
        {
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(ClipPath);
            if (clip == null) { log.AppendLine("clipe não encontrado: " + ClipPath); return; }

            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (wasLoaded && scene.isDirty) { log.AppendLine("PULEI: Apartment aberta com mudanças não salvas"); return; }
            try
            {
                Act4Director director = null;
                foreach (var root in scene.GetRootGameObjects())
                {
                    director = root.GetComponentInChildren<Act4Director>(true);
                    if (director != null) break;
                }
                if (director == null) { log.AppendLine("Act4Director não encontrado na cena"); return; }

                var so = new SerializedObject(director);
                var pClip = so.FindProperty("tensionStingSound");
                log.AppendLine($"antes: tensionStingSound = {(pClip.objectReferenceValue != null ? pClip.objectReferenceValue.name : "vazio")}");
                pClip.objectReferenceValue = clip;
                so.FindProperty("tensionStingOneShot").boolValue = true;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"{director.name}: tensionStingSound = {clip.name} | tocado uma vez, sem fade-in");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena Apartment salva");
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
