using System.IO;
using System.Linq;
using TheDelivery.FX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ANOITECER MAIS LONGO NO INTERLÚDIO (2026-11-30, pedido do usuário). Era 120 s; o trajeto inteiro (A..E, ~750 m)
    /// leva ~5 min andando (2,5 m/s), então a noite fechava antes da metade. Agora 270 s — um pouco MENOS que a caminhada,
    /// como pede o próprio NightfallController. Postes, trânsito, figurantes (NightfallCurfew) e o som da rua seguem o
    /// progresso e esticam junto. Marcador Temp/RoadNightfallLength.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class RoadNightfallLength
    {
        public const float Seconds = 270f;
        private static double next;
        static RoadNightfallLength() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/RoadNightfallLength.pending")) return;
            File.Delete("Temp/RoadNightfallLength.pending"); Run();
        };

        public static void Run()
        {
            const string path = "Assets/Scenes/Road.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            string r;
            try
            {
                var nf = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NightfallController>(true)).FirstOrDefault();
                if (nf == null) r = "SEM NightfallController";
                else
                {
                    var so = new SerializedObject(nf); var p = so.FindProperty("duration");
                    float old = p.floatValue; p.floatValue = Seconds; so.ApplyModifiedPropertiesWithoutUndo();
                    EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                    r = $"Anoitecer: {old} s -> {Seconds} s";
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            File.WriteAllText("Temp/RoadNightfallLength.txt", r);
            Debug.Log("[RoadNightfallLength] " + r);
        }
    }
}
