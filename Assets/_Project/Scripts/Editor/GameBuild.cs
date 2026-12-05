using System;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// BUILD DO JOGO (2026-12-03). Pedido: "gere uma build do jogo com todos os atos disponíveis".
    /// Windows 64 bits, as cenas das Build Settings (Boot → Menu → todos os atos), com o símbolo THEDELIVERY_ALL_ACTS só nesta
    /// build: a Seleção de Atos libera tudo sem ser Development Build (ver SaveManager.AllActsBuild).
    /// Marcador Temp/Build.pending (conteúdo opcional: pasta de saída) → Temp/Build.txt com o resultado.
    /// Menu: The Delivery/Build/Windows (todos os atos).
    /// </summary>
    [InitializeOnLoad]
    public static class GameBuild
    {
        private const string DefaultDir = "Builds/Windows_TodosOsAtos";
        private static double next;

        static GameBuild() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/Build.pending")) return;
            string dir = File.ReadAllText("Temp/Build.pending").Trim(); File.Delete("Temp/Build.pending");
            Run(string.IsNullOrEmpty(dir) ? DefaultDir : dir);
        };

        [MenuItem("The Delivery/Build/Windows (todos os atos)")]
        public static void Menu() => Run(DefaultDir);

        public static void Run(string dir)
        {
            var log = new StringBuilder();
            var t0 = DateTime.Now;
            try
            {
                var scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
                log.AppendLine("Cenas: " + string.Join(", ", scenes.Select(Path.GetFileNameWithoutExtension)));
                Directory.CreateDirectory(dir);
                string exe = Path.Combine(dir, PlayerSettings.productName + ".exe");
                var opt = new BuildPlayerOptions
                {
                    scenes = scenes,
                    locationPathName = exe,
                    target = BuildTarget.StandaloneWindows64,
                    targetGroup = BuildTargetGroup.Standalone,
                    options = BuildOptions.None,
                    extraScriptingDefines = new[] { "THEDELIVERY_ALL_ACTS" },
                };
                var report = BuildPipeline.BuildPlayer(opt);
                var sum = report.summary;
                log.AppendLine($"Resultado: {sum.result} | erros {sum.totalErrors} | avisos {sum.totalWarnings} | {sum.totalSize / (1024f * 1024f):0} MB | {(DateTime.Now - t0).TotalMinutes:0.0} min");
                log.AppendLine("Saída: " + Path.GetFullPath(exe));
                foreach (var st in report.steps)
                    foreach (var m in st.messages.Where(m => m.type == LogType.Error || m.type == LogType.Exception).Take(20))
                        log.AppendLine("ERRO: " + m.content);
            }
            catch (Exception e) { log.AppendLine("EXCEÇÃO: " + e); }
            File.WriteAllText("Temp/Build.txt", log.ToString());
            Debug.Log("[GameBuild] " + log);
        }
    }
}
