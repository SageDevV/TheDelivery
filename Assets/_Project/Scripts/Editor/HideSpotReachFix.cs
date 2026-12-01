using System.IO;
using System.Linq;
using TheDelivery.AI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ESCONDERIJO ATRÁS DO SOFÁ ALCANÇÁVEL (2026-11-30). O teste "hidereach" mostrou o HideSpot_BehindSofa alcançável
    /// em só 6 de 18 posições: agachada, o raio da interação passava por baixo da zona (que começava no piso) ou batia no
    /// sofá ("Sentar") antes. A zona (gatilho) passa a ir de 2 cm acima do piso até 1,25 m, um pouco mais funda para trás
    /// do sofá, e assim aparece antes do "Sentar". Marcador Temp/HideSpotReachFix.pending → Temp/HideSpotReachFix.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class HideSpotReachFix
    {
        private static double next;
        static HideSpotReachFix() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/HideSpotReachFix.pending")) return;
            File.Delete("Temp/HideSpotReachFix.pending"); Run();
        };

        public static void Run()
        {
            const string path = "Assets/Scenes/Apartment.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            string r = "SEM HideSpot_BehindSofa";
            try
            {
                var spot = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<HideSpot>(true)).FirstOrDefault(h => h.name == "HideSpot_BehindSofa");
                var box = spot != null ? spot.GetComponent<BoxCollider>() : null;
                if (box != null)
                {
                    Physics.SyncTransforms();
                    var b = box.bounds;
                    float floor = Physics.Raycast(b.center + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore) ? hit.point.y : b.min.y;
                    // altura do mundo desejada: piso+0,02 .. piso+1,25; mantém x/z
                    Vector3 lossy = box.transform.lossyScale;
                    float worldH = 1.23f;
                    Vector3 worldCenter = new Vector3(b.center.x, floor + 0.02f + worldH / 2f, b.center.z);
                    Undo.RecordObject(box, "hide box");
                    Vector3 size = box.size;
                    size.y = worldH / Mathf.Abs(lossy.y);
                    // a dimensão mais curta no plano (a profundidade atrás do sofá) cresce 30%
                    if (Mathf.Abs(size.x * lossy.x) < Mathf.Abs(size.z * lossy.z)) size.x *= 1.3f; else size.z *= 1.3f;
                    box.size = size;
                    box.center = box.transform.InverseTransformPoint(worldCenter);
                    EditorUtility.SetDirty(box);
                    r = $"HideSpot_BehindSofa: zona {b.min.y:0.00}..{b.max.y:0.00} -> {floor + 0.02f:0.00}..{floor + 1.25f:0.00} (piso {floor:0.00}), profundidade +30%";
                    EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            File.WriteAllText("Temp/HideSpotReachFix.txt", r);
            Debug.Log("[HideSpotReachFix] " + r);
        }
    }
}
