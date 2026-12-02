using System.IO;
using UnityEditor;

namespace TheDelivery.EditorTools
{
    /// <summary>Temp/ExitPlay.pending → sai do Play (automação: uma recompilação no meio do Play deixa o
    /// GameScreenshotTool sem o próprio cronômetro e o Editor fica preso no Play).</summary>
    [InitializeOnLoad]
    public static class ExitPlayMarker
    {
        static ExitPlayMarker() => EditorApplication.update += () =>
        {
            if (!File.Exists("Temp/ExitPlay.pending")) return;
            File.Delete("Temp/ExitPlay.pending");
            if (EditorApplication.isPlaying) EditorApplication.isPlaying = false;
            UnityEngine.Debug.Log("[ExitPlay] saiu do Play");
        };
    }
}
