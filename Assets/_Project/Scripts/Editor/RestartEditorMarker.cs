using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>Temp/RestartEditor.pending → salva cenas/assets e reabre o projeto (libera a memória
    /// acumulada pelo Editor depois de muitos Play/rebuilds). Fora do Play apenas.</summary>
    [InitializeOnLoad]
    public static class RestartEditorMarker
    {
        const string Marker = "Temp/RestartEditor.pending";

        static RestartEditorMarker() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker)) return;
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                EditorApplication.isPlaying = false;   // tenta de novo no próximo update, já fora do Play
                return;
            }
            if (EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            AssetDatabase.SaveAssets();
            EditorSceneManager.SaveOpenScenes();
            UnityEngine.Debug.Log("[RestartEditor] reabrindo o projeto");
            EditorApplication.OpenProject(Directory.GetCurrentDirectory());
        };
    }
}
