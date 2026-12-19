using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Sonda de diagnóstico (2026-12-18, teste da névoa no Prólogo): no modo de edição, renderiza o corredor do
    /// pesadelo de um ponto fixo com a camada rastejante (Pure) em cada modo de depuração (Fog, NoisePattern,
    /// SolidVolume) e salva PNGs em Temp/FogProbe_*.png. Não salva a cena (o modo de depuração volta ao valor original).
    /// Marcador Temp/NightmareFogProbe.pending → Temp/NightmareFogProbe.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareFogProbe
    {
        private const string Marker = "Temp/NightmareFogProbe.pending";
        private const string ScenePath = "Assets/Scenes/Nightmare.unity";

        static NightmareFogProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NightmareFogProbe.txt", log.ToString());
        }

        private static void Run(StringBuilder log)
        {
            var active = SceneManager.GetActiveScene();
            if (active.path != ScenePath)
            {
                if (active.isDirty) { log.AppendLine($"cena ativa {active.path} tem alterações: abortado"); return; }
                EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            }
            var fogGo = GameObject.Find("NightmareVolumetricFog/RasteiraPure");
            var fog = fogGo != null ? fogGo.GetComponent<BKPureNature.PureVolumetricFog>() : null;
            if (fog == null) { log.AppendLine("RasteiraPure não encontrada"); return; }
            var so = new SerializedObject(fog);
            var dv = so.FindProperty("debugView");
            int original = dv.enumValueIndex;

            var camGo = new GameObject("FogProbeCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.transform.position = new Vector3(106.68f, 182.5f, 733f);
            cam.transform.rotation = Quaternion.Euler(26f, 180f, 0f);
            cam.fieldOfView = 60f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 300f;
            var rt = new RenderTexture(960, 540, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            try
            {
                foreach (var (name, idx) in new[] { ("Fog", 0), ("NoisePattern", 3), ("SolidVolume", 2) })
                {
                    dv.enumValueIndex = idx; so.ApplyModifiedPropertiesWithoutUndo();
                    fog.Refresh();
                    for (int i = 0; i < 3; i++) cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    File.WriteAllBytes($"Temp/FogProbe_{name}.png", tex.EncodeToPNG());
                    Object.DestroyImmediate(tex);
                    log.AppendLine($"Temp/FogProbe_{name}.png");
                }
            }
            finally
            {
                dv.enumValueIndex = original; so.ApplyModifiedPropertiesWithoutUndo();
                cam.targetTexture = null; rt.Release(); Object.DestroyImmediate(rt); Object.DestroyImmediate(camGo);
            }
        }
    }
}
