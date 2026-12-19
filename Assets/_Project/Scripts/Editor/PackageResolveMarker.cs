using System.IO;
using UnityEditor;
using UnityEditor.PackageManager;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Marcador <c>Temp/PackageResolve.pending</c>: força o Package Manager a reler o <c>Packages/manifest.json</c>
    /// (o Editor fica sempre aberto e nem sempre percebe a mudança sozinho). Escreve <c>Temp/PackageResolve.txt</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class PackageResolveMarker
    {
        private const string Marker = "Temp/PackageResolve.pending";

        static PackageResolveMarker() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(Marker);
            Client.Resolve();
            File.WriteAllText("Temp/PackageResolve.txt", "Client.Resolve() chamado");
        }
    }
}
