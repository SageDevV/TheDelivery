using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-23: realismo das texturas do Ato 1 (Cafeteria) e da criatura do pesadelo. Liga nos materiais os mapas
    /// gerados por Blender/cafe_realism.py e Blender/stalker_realism.py (*_BaseColorReal, *_NormalReal, *_MSReal,
    /// *_Occlusion). Os materiais continuam os mesmos (GUID), só ganham mapas; as texturas originais ficam na pasta.
    /// Também coloca uma sonda de reflexo na sala (metal e verniz refletiam o céu vermelho de fora). Idempotente.
    /// Marcador Temp/CafeRealismSetup.pending → Temp/CafeRealismSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeRealismSetup
    {
        private const string Marker = "Temp/CafeRealismSetup.pending";
        private const string Tex = "Assets/_Project/Textures/", Mats = "Assets/_Project/Materials/", Cafe = "Assets/_Project/Models/Cafe/";
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";
        private static StringBuilder log;

        static CafeRealismSetup() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            log = new StringBuilder();
            try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/CafeRealismSetup.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Cafeteria - Texturas realistas")]
        private static void Menu() { log = new StringBuilder(); Run(); Debug.Log(log); }

        private static void Run()
        {
            // peças da Meshy (material, pasta/prefixo, tamanho da cor)
            foreach (var (n, size) in new[] { ("CafeteriaCounter", 4096), ("CafeteriaChair", 2048), ("CafeteriaLamp", 2048), ("CafeteriaRug", 4096),
                ("CafeteriaShelf_Horizontal", 2048), ("CafeteriaShelf_Vertical", 4096), ("CafeteriaShelf_VerticalSmall", 2048), ("FoodDisplay", 4096), ("Sofa", 4096),
                ("Laptop", 2048), ("Blender", 2048), ("CoffeeCup", 2048), ("CoffeeCup_02", 1024) })
                Wire(Mats + n + ".mat", $"{Tex}{n}/{n}", size);
            foreach (var g in new[] { "Counter", "Tables", "Walls", "Study" })
                Wire($"{Cafe}{g}_Mat.mat", $"{Cafe}{g}_textures/Cafe{g}", 4096);

            // a cadeira era importada facetada (assento quadriculado): normais recalculadas com quina a 60°
            if (AssetImporter.GetAtPath("Assets/_Project/Models/CafeteriaChair.fbx") is ModelImporter chair && (chair.importNormals != ModelImporterNormals.Calculate || chair.normalSmoothingAngle != 60f))
            { chair.importNormals = ModelImporterNormals.Calculate; chair.normalSmoothingAngle = 60f; chair.SaveAndReimport(); log.AppendLine("cadeira: normais lisas"); }

            // piso, parede e mesa: CafePhotorealSetup (fotos escaneadas, 2ª rodada)
            Wire(Mats + "CafeteriaCeiling.mat", Tex + "CafeteriaCeiling/CafeteriaCeiling", 1024, repeat: true, normal: Tex + "CafeteriaCeiling/CafeteriaCeiling_NormalGL.jpg", ao: Tex + "CafeteriaCeiling/CafeteriaCeiling_AO.jpg");

            // quadros: trama de tela; fliperama e botões: plástico com microrriscos
            for (int i = 1; i <= 7; i++) Detail(Mats + $"Paint_0{i}.mat", Tex + "CafeDetail/Canvas_DetailNormal.png", 9f, 0.55f, 0.22f, 0f);
            Detail(Mats + "Arcade.mat", Tex + "CafeDetail/Micro_DetailNormal.png", 7f, 0.7f, 0.62f, 0f);
            Detail(Mats + "ArcadeBlackTrim.mat", Tex + "CafeDetail/Micro_DetailNormal.png", 7f, 0.7f, 0.5f, 0f);
            Detail(Mats + "ArcadeMetal.mat", Tex + "CafeDetail/Micro_DetailNormal.png", 7f, 0.7f, 0.66f, 0.9f);
            Detail(Mats + "CoinInsertPanel_01.mat", Tex + "CafeDetail/Micro_DetailNormal.png", 3f, 0.8f, 0.6f, 0.9f);
            foreach (var c in new[] { "Blue", "Green", "Red", "Yellow" }) Detail(Mats + $"ControlsColour_{c}.mat", null, 1f, 0f, 0.78f, 0f);

            // criatura do pesadelo
            var s = Wire(Mats + "Stalker.mat", "Assets/_Project/Models/Stalker/Textures/Stalker", 4096, normalSize: 4096);
            AssetDatabase.SaveAssets();
            Probe();
        }

        private static Material Wire(string matPath, string prefix, int size, bool repeat = false, string normal = null, string ao = null, int normalSize = 2048)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { log.AppendLine("(sem material) " + matPath); return null; }
            string note = m.name + ":";
            var c = Import(prefix + "_BaseColorReal.png", size, false, false, repeat);
            if (c != null) { m.SetTexture("_BaseMap", c); m.SetTexture("_MainTex", c); m.SetColor("_BaseColor", Color.white); note += $" cor {c.width}"; }
            var n = Import(normal ?? prefix + "_NormalReal.png", normalSize, true, true, repeat);
            if (n != null) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); note += $" | normal {n.width}"; }
            var ms = Import(prefix + "_MSReal.png", 2048, false, true, repeat);
            if (ms != null)
            {
                m.SetTexture("_MetallicGlossMap", ms); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A"); note += $" | metal/brilho {ms.width}";
            }
            var o = Import(ao ?? prefix + "_Occlusion.png", 1024, false, true, repeat);
            if (o != null) { m.SetTexture("_OcclusionMap", o); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP"); note += $" | AO {o.width}"; }
            EditorUtility.SetDirty(m); log.AppendLine(note);
            return m;
        }

        private static void Detail(string matPath, string tex, float tiling, float scale, float smooth, float metal)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { log.AppendLine("(sem material) " + matPath); return; }
            m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", metal);
            var t = tex != null ? Import(tex, 512, true, true, true) : null;
            if (t != null)
            {
                m.SetTexture("_DetailNormalMap", t); m.SetTextureScale("_DetailAlbedoMap", new Vector2(tiling, tiling)); m.SetFloat("_DetailNormalMapScale", scale);
                m.SetFloat("_DetailAlbedoMapScale", 1f); m.EnableKeyword("_DETAIL_MULX2"); m.EnableKeyword("_NORMALMAP");
            }
            EditorUtility.SetDirty(m); log.AppendLine($"{m.name}: detalhe {(t ? t.name : "-")} liso {smooth} metal {metal}");
        }

        internal static Texture2D Import(string path, int max, bool normal, bool linear, bool repeat)
        {
            if (!File.Exists(path)) { log?.AppendLine("   (falta) " + path); return null; }
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { AssetDatabase.ImportAsset(path); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
            bool d = false;
            void Set<T>(T cur, T want, System.Action a) { if (!Equals(cur, want)) { a(); d = true; } }
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            Set(ti.textureType, type, () => ti.textureType = type);
            if (!normal) Set(ti.sRGBTexture, !linear, () => ti.sRGBTexture = !linear);
            Set(ti.maxTextureSize, max, () => ti.maxTextureSize = max);
            Set(ti.textureCompression, TextureImporterCompression.CompressedHQ, () => ti.textureCompression = TextureImporterCompression.CompressedHQ);
            Set(ti.mipmapEnabled, true, () => ti.mipmapEnabled = true);
            Set(ti.streamingMipmaps, true, () => ti.streamingMipmaps = true);
            Set(ti.anisoLevel, repeat ? 8 : 4, () => ti.anisoLevel = repeat ? 8 : 4);
            Set(ti.wrapMode, repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp, () => ti.wrapMode = repeat ? TextureWrapMode.Repeat : TextureWrapMode.Clamp);
            if (!normal) Set(ti.alphaIsTransparency, false, () => ti.alphaIsTransparency = false);
            if (d) ti.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        /// <summary>Sonda da sala, uma captura ao abrir a cena (custo só no primeiro quadro).</summary>
        private static void Probe()
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var go = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "CafeReflectionProbe");
                if (go == null) { go = new GameObject("CafeReflectionProbe"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(go, scene); }
                go.transform.position = new Vector3(215.96f, 1.55f, 95.96f);
                if (!go.TryGetComponent<ReflectionProbe>(out var p)) p = go.AddComponent<ReflectionProbe>();
                p.mode = ReflectionProbeMode.Realtime; p.refreshMode = ReflectionProbeRefreshMode.OnAwake; p.timeSlicingMode = ReflectionProbeTimeSlicingMode.NoTimeSlicing;
                p.resolution = 256; p.hdr = true; p.boxProjection = true; p.size = new Vector3(7.6f, 3.0f, 11.3f); p.center = Vector3.zero; p.nearClipPlane = 0.05f; p.farClipPlane = 60f; p.intensity = 1f;
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
                log.AppendLine("sonda de reflexo OK");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
