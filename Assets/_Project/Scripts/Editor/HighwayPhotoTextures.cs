using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheDelivery.Act6;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 6 — TEXTURAS FOTOGRÁFICAS (2026-12-01). Pedido: "Melhore o realismo das texturas de forma geral desse ato".
    /// Fotos geradas na Meshy (text-to-image), deixadas contínuas e com normal/suavidade por Blender/make_photo_textures.py
    /// em Materials/Highway/Photo. Aqui: troca as texturas procedurais dos materiais do ato (asfalto, reboco, cal, taipa,
    /// tijolo, telha, zinco, tábua, piso, bloquete, concreto, trilhas) e pinta o terreno com 3 camadas (capim, folhiço da
    /// mata e terra) pela distância da estrada/trilhas/lugares.
    /// Marcador Temp/HighwayTextures.pending → Temp/HighwayTextures.txt. O HighwaySetup também chama (depois da vegetação).
    /// </summary>
    [InitializeOnLoad]
    public static class HighwayPhotoTextures
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private const string PhotoDir = "Assets/_Project/Materials/Highway/Photo";
        private static double next;

        static HighwayPhotoTextures() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/HighwayTextures.pending")) return;
            File.Delete("Temp/HighwayTextures.pending"); Run();
        };

        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            var open = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false; Scene scene = open;
            if (!(open.IsValid() && open.isLoaded)) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            var previousActive = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                Apply(scene, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                log.AppendLine("Cena salva: " + ScenePath);
            }
            catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded && previousActive != scene) SceneManager.SetActiveScene(previousActive);
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/HighwayTextures.txt", log.ToString());
                Debug.Log("[HighwayTextures] " + log);
            }
        }

        private static Texture2D Tex(string n) => AssetDatabase.LoadAssetAtPath<Texture2D>($"{PhotoDir}/{n}.png");

        private static void ImportSettings()
        {
            foreach (var path in Directory.GetFiles(PhotoDir, "*.png"))
            {
                var p = path.Replace('\\', '/');
                var ti = (TextureImporter)AssetImporter.GetAtPath(p); if (ti == null) continue;
                bool normal = p.EndsWith("_normal.png"), mask = p.EndsWith("_mask.png");
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (mask && ti.sRGBTexture) { ti.sRGBTexture = false; dirty = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; dirty = true; }
                if (ti.maxTextureSize != 1024) { ti.maxTextureSize = 1024; dirty = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
        }

        private static string EnsureMat(string matPath)
        {
            if (AssetDatabase.LoadAssetAtPath<Material>(matPath) == null)
            {
                var m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            return matPath;
        }

        /// <summary>(2026-12-05) Gera base + normal PBR contínuos para tecidos/lonas/estopa combinando foto real (manchas e
        /// desgaste orgânico) com trama tecida de fios cruzados e relevo normal.</summary>
        private static void DressWoven(string matPath, string texBaseName, string photo, Color tint, float weaveFreq, float weaveAmp, Vector2 tiling, float smoothness, System.Text.StringBuilder log)
        {
            EnsureMat(matPath);
            string basePath = $"Assets/_Project/Materials/Highway/{texBaseName}_base.png";
            string nrmPath = $"Assets/_Project/Materials/Highway/{texBaseName}_normal.png";
            string srcPhoto = $"{PhotoDir}/{photo}_base.png";
            if ((!File.Exists(basePath) || !File.Exists(nrmPath)) && File.Exists(srcPhoto))
            {
                const int S = 512;
                var src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(srcPhoto));
                var bt = new Texture2D(S, S, TextureFormat.RGB24, false);
                var nt = new Texture2D(S, S, TextureFormat.RGB24, false);
                var h = new float[S * S];
                var bc = new Color32[S * S];
                int sw = src.width, sh = src.height;
                Color[] spx = src.GetPixels();
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)S, v = y / (float)S;
                        int sx = (int)(u * sw) % sw, sy = (int)(v * sh) % sh;
                        Color sc = spx[sy * sw + sx];
                        float lum = sc.r * 0.299f + sc.g * 0.587f + sc.b * 0.114f;
                        // Trama periódica (warp/weft cruzado + leve ondulação de dobras)
                        float wx = Mathf.Sin(u * weaveFreq * Mathf.PI * 2f);
                        float wy = Mathf.Sin(v * weaveFreq * Mathf.PI * 2f);
                        float alt = Mathf.Sin((u + v) * weaveFreq * Mathf.PI) * 0.5f + 0.5f;
                        float thread = Mathf.Lerp(wx, wy, alt) * 0.5f + 0.5f;
                        float fold = Mathf.Sin((u * 3f + v * 2f) * Mathf.PI * 2f) * 0.08f
                                   + Mathf.Sin((u * 5f - v * 4f) * Mathf.PI * 2f) * 0.05f;
                        float detail = Mathf.Clamp(0.55f + lum * 0.72f, 0.35f, 1.35f) * (1f - weaveAmp * 0.5f + thread * weaveAmp) + fold;
                        Color c = new Color(
                            Mathf.Clamp01(tint.r * detail * (0.85f + 0.30f * sc.r)),
                            Mathf.Clamp01(tint.g * detail * (0.85f + 0.30f * sc.g)),
                            Mathf.Clamp01(tint.b * detail * (0.85f + 0.30f * sc.b)));
                        bc[y * S + x] = c;
                        h[y * S + x] = thread * 0.55f + lum * 0.35f + fold * 1.4f;
                    }
                bt.SetPixels32(bc); bt.Apply(); File.WriteAllBytes(basePath, bt.EncodeToPNG());
                var nc = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float hl = h[y * S + ((x - 1 + S) % S)], hr = h[y * S + ((x + 1) % S)];
                        float hd = h[((y - 1 + S) % S) * S + x], hu = h[((y + 1) % S) * S + x];
                        Vector3 n = new Vector3((hl - hr) * 2.6f, (hd - hu) * 2.6f, 1f).normalized;
                        nc[y * S + x] = new Color32((byte)((n.x * 0.5f + 0.5f) * 255), (byte)((n.y * 0.5f + 0.5f) * 255), (byte)((n.z * 0.5f + 0.5f) * 255), 255);
                    }
                nt.SetPixels32(nc); nt.Apply(); File.WriteAllBytes(nrmPath, nt.EncodeToPNG());
                Object.DestroyImmediate(src); Object.DestroyImmediate(bt); Object.DestroyImmediate(nt);
                AssetDatabase.ImportAsset(basePath); AssetDatabase.ImportAsset(nrmPath);
                if (AssetImporter.GetAtPath(basePath) is TextureImporter tiB) { tiB.wrapMode = TextureWrapMode.Repeat; tiB.anisoLevel = 8; tiB.SaveAndReimport(); }
                if (AssetImporter.GetAtPath(nrmPath) is TextureImporter tiN) { tiN.textureType = TextureImporterType.NormalMap; tiN.wrapMode = TextureWrapMode.Repeat; tiN.anisoLevel = 8; tiN.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) return;
            var bTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
            var nTex = AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath);
            m.SetTexture("_BaseMap", bTex); m.SetTextureScale("_BaseMap", tiling); m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", nTex); m.SetFloat("_BumpScale", 1.15f); m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", smoothness);
            EditorUtility.SetDirty(m);
            log.AppendLine($"  {Path.GetFileNameWithoutExtension(matPath)} ← tecido {texBaseName} ×{tiling.x:0.##}");
        }

        /// <summary>(2026-12-06) Pátio de brita fotográfico para a Estação Repetidora: combina foto contínua de asfalto
        /// grosso + terra + cascalho com manchas orgânicas de umidade e normal map forte (substitui o ruído cinza chapado).</summary>
        private static void DressPhotoGravel(string matPath, System.Text.StringBuilder log)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { log.AppendLine("MATERIAL? " + matPath); return; }
            const string basePath = "Assets/_Project/Materials/Highway/HwyPhotoGravel_base.png";
            const string srcAsph = "Assets/_Project/Materials/Highway/Photo/asphalt_base.png";
            const string srcDirt = "Assets/_Project/Materials/Highway/Photo/dirt_base.png";
            if (!File.Exists(basePath) && File.Exists(srcAsph) && File.Exists(srcDirt))
            {
                const int S = 1024;
                var aTex = new Texture2D(2, 2); aTex.LoadImage(File.ReadAllBytes(srcAsph));
                var dTex = new Texture2D(2, 2); dTex.LoadImage(File.ReadAllBytes(srcDirt));
                Color[] apx = aTex.GetPixels(), dpx = dTex.GetPixels();
                int aw = aTex.width, ah = aTex.height, dw = dTex.width, dh = dTex.height;
                var bt = new Texture2D(S, S, TextureFormat.RGB24, false);
                var bc = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)S, v = y / (float)S;
                        // Tiling periódico exato (2×2 de brita/asfalto + 1×1 de terra)
                        int ax = (int)(Mathf.Repeat(u * 2f, 1f) * aw) % aw, ay = (int)(Mathf.Repeat(v * 2f, 1f) * ah) % ah;
                        int dx = (int)(u * dw) % dw, dy = (int)(v * dh) % dh;
                        Color stone = apx[ay * aw + ax] * 1.48f;
                        Color earth = dpx[dy * dw + dx] * 1.05f;
                        // Mistura periódica de manchas de terra entre a brita (tiling contínuo usando seno/cosseno)
                        float m1 = Mathf.Sin(u * Mathf.PI * 2f + 0.7f) * Mathf.Cos(v * Mathf.PI * 2f - 0.4f) * 0.5f + 0.5f;
                        float m2 = Mathf.Sin((u * 2f - v) * Mathf.PI * 2f) * 0.5f + 0.5f;
                        float dirtMix = Mathf.Clamp01(0.24f + 0.34f * (m1 * 0.65f + m2 * 0.35f));
                        Color c = Color.Lerp(stone, earth, dirtMix);
                        bc[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
                    }
                bt.SetPixels32(bc); bt.Apply(); File.WriteAllBytes(basePath, bt.EncodeToPNG());
                Object.DestroyImmediate(aTex); Object.DestroyImmediate(dTex); Object.DestroyImmediate(bt);
                AssetDatabase.ImportAsset(basePath);
                if (AssetImporter.GetAtPath(basePath) is TextureImporter ti) { ti.wrapMode = TextureWrapMode.Repeat; ti.anisoLevel = 8; ti.maxTextureSize = 1024; ti.SaveAndReimport(); }
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
            m.SetTextureScale("_BaseMap", Vector2.one * 0.85f); m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", new Color(0.88f, 0.86f, 0.83f));
            m.SetTexture("_BumpMap", Tex("asphalt_normal")); m.SetTextureScale("_BumpMap", Vector2.one * 1.7f);
            m.SetFloat("_BumpScale", 1.15f); m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", Tex("asphalt_mask")); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Smoothness", 0.55f); m.SetFloat("_SmoothnessTextureChannel", 0f);
            m.SetTexture("_OcclusionMap", null); m.DisableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(m);
            log.AppendLine("  HwyGravelYard ← brita fotográfica (asphalt + dirt + normal)");
        }

        /// <summary>Troca as texturas de um material existente (mantém o material e as referências na cena).</summary>
        private static void Dress(string matPath, string photo, Vector2 tiling, Color tint, float smoothScale, System.Text.StringBuilder log, float metallic = -1f)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { log.AppendLine("MATERIAL? " + matPath); return; }
            var b = Tex(photo + "_base"); if (b == null) { log.AppendLine("FOTO? " + photo); return; }
            m.SetTexture("_BaseMap", b); m.SetTextureScale("_BaseMap", tiling); m.SetTextureOffset("_BaseMap", Vector2.zero);
            m.SetColor("_BaseColor", tint);
            m.SetTexture("_BumpMap", Tex(photo + "_normal")); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            if (metallic < 0f)
            {
                m.SetTexture("_MetallicGlossMap", Tex(photo + "_mask")); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Smoothness", smoothScale); m.SetFloat("_SmoothnessTextureChannel", 0f);
            }
            else
            {
                m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP");
                m.SetFloat("_Metallic", metallic); m.SetFloat("_Smoothness", smoothScale);
            }
            m.SetTexture("_OcclusionMap", null); m.DisableKeyword("_OCCLUSIONMAP");
            m.SetTexture("_ParallaxMap", null); m.DisableKeyword("_PARALLAXMAP");
            EditorUtility.SetDirty(m);
            log.AppendLine($"  {Path.GetFileNameWithoutExtension(matPath)} ← {photo} ×{tiling.x:0.##}/{tiling.y:0.##}");
        }

        public static void Apply(Scene scene, System.Text.StringBuilder log)
        {
            AssetDatabase.Refresh();
            ImportSettings();
            const string S = "Assets/_Project/Materials/Surfaces/", H = "Assets/_Project/Materials/Highway/";
            // as caixas do HighwayLocations têm 1 UV = 2 m; o tamanho real de cada foto define a repetição
            Dress(S + "HwyCondoWallA.mat", "plaster", Vector2.one, new Color(0.98f, 0.91f, 0.78f), 1f, log);
            Dress(S + "HwyCondoWallB.mat", "plaster", Vector2.one * 1.1f, new Color(0.78f, 0.88f, 0.83f), 1f, log);
            Dress(S + "HwyCondoWallC.mat", "plaster", Vector2.one * 0.9f, new Color(0.96f, 0.78f, 0.72f), 1f, log);
            Dress(S + "HwyWhitewash.mat", "whitewash", Vector2.one, Color.white, 1f, log);
            Dress(S + "HwyTaipa.mat", "taipa", Vector2.one * 1.2f, Color.white, 1f, log);
            Dress(S + "HwyConcrete.mat", "concrete", Vector2.one * 0.8f, Color.white, 1f, log);
            Dress(S + "HwyBrickRaw.mat", "brick", Vector2.one, Color.white, 1f, log);
            Dress(S + "HwyRoofTile.mat", "rooftile", new Vector2(0.8f, 0.7f), Color.white, 1f, log);
            Dress(S + "HwyTinRoof.mat", "tin", new Vector2(1.8f, 1.8f), Color.white, 0.42f, log, 0.55f);
            Dress(S + "HwyWoodBoards.mat", "wood", Vector2.one * 1.2f, Color.white, 1f, log);
            Dress(S + "HwyDarkWood.mat", "wood", Vector2.one * 1.2f, new Color(0.52f, 0.46f, 0.40f), 0.7f, log);
            Dress(S + "HwyFloorTerracotta.mat", "floortile", Vector2.one * 0.75f, Color.white, 1f, log);
            Dress(S + "HwyCondoPaving.mat", "pavers", Vector2.one * 1.25f, Color.white, 1f, log);
            Dress(S + "HwyDirtPath.mat", "dirt", Vector2.one * 1.6f, Color.white, 1f, log);       // trilhas: 1 UV = 4 m
            // (2026-12-03) paredes da VILA: mesmas fotos, cor apagada de sol/tempo (o tijolo saturado e os pastéis pareciam novos)
            Dress(H + "VilaBrick.mat", "brick", Vector2.one, new Color(0.6f, 0.5f, 0.46f), 0.8f, log);
            Dress(H + "VilaPlasterOchre.mat", "plaster", Vector2.one * 0.9f, new Color(0.86f, 0.75f, 0.58f), 0.8f, log);
            Dress(H + "VilaPlasterBlue.mat", "plaster", Vector2.one * 1.1f, new Color(0.66f, 0.74f, 0.77f), 0.8f, log);
            Dress(H + "VilaWhitewash.mat", "whitewash", Vector2.one, new Color(0.86f, 0.84f, 0.78f), 0.8f, log);
            // (2026-12-05) acabamento fotográfico em materiais antes chapados (igrejinha, ferragens, caixilhos, estrada, pátio e overrides Pier)
            DressWoven(H + "HwyAltarCloth.mat", "HwyAltarClothTex", "whitewash", new Color(0.80f, 0.74f, 0.62f), 64f, 0.22f, new Vector2(2.2f, 2.2f), 0.14f, log);
            Dress(H + "HwyCandleWax.mat", "plaster", Vector2.one * 2.6f, new Color(0.84f, 0.78f, 0.64f), 0.36f, log, 0.0f);
            Dress(H + "HwySteelDark.mat", "concrete", Vector2.one * 1.8f, new Color(0.28f, 0.30f, 0.32f), 0.42f, log, 0.58f);
            Dress(H + "HwyFrameWhite.mat", "whitewash", Vector2.one * 2.0f, new Color(0.76f, 0.74f, 0.70f), 0.25f, log);
            Dress(H + "HwyHazardYellow.mat", "concrete", Vector2.one * 1.8f, new Color(0.80f, 0.60f, 0.14f), 0.36f, log, 0.22f);
            // Overrides fotográficos EXCLUSIVOS dos props Pier usados no Ato 6 (Condomínio, Vila, Estação — não altera o Ato 5 / Navio)
            DressWoven(H + "HwyVillageTarp.mat", "HwyVillageTarpV2Tex", "plaster", new Color(0.23f, 0.30f, 0.21f), 115f, 0.14f, new Vector2(2.4f, 2.4f), 0.24f, log);
            DressWoven(H + "HwyVillageBurlap.mat", "HwyVillageBurlapTex", "taipa", new Color(0.68f, 0.58f, 0.44f), 38f, 0.36f, new Vector2(2.4f, 2.4f), 0.12f, log);
            Dress(EnsureMat(H + "HwyVillageRustBarrel.mat"), "tin", Vector2.one * 1.5f, new Color(0.46f, 0.30f, 0.22f), 0.34f, log, 0.48f);
            Dress(EnsureMat(H + "HwyVillageRope.mat"), "bark", Vector2.one * 3.0f, new Color(0.76f, 0.64f, 0.46f), 0.14f, log, 0.0f);
            // Beat 1 (Estrada & Ponte) e Beat 3 (Pátio de brita da Estação): acaba com acostamento, faixas, balizadores e brita chapados
            Dress(H + "RoadShoulder.mat", "dirt", new Vector2(1.4f, 1.4f), new Color(0.78f, 0.72f, 0.64f), 0.55f, log);
            Dress(H + "RoadLineYellow.mat", "whitewash", new Vector2(0.35f, 3.5f), new Color(0.92f, 0.74f, 0.22f), 0.35f, log, 0.0f);
            Dress(H + "RoadLineWhite.mat", "whitewash", new Vector2(0.35f, 3.5f), new Color(0.86f, 0.86f, 0.82f), 0.35f, log, 0.0f);
            Dress(H + "PostWhite.mat", "whitewash", Vector2.one * 2.2f, new Color(0.86f, 0.85f, 0.80f), 0.25f, log);
            Dress(H + "SignPost.mat", "concrete", Vector2.one * 2.0f, new Color(0.52f, 0.54f, 0.54f), 0.42f, log, 0.65f);
            Dress(H + "SignRim.mat", "concrete", Vector2.one * 2.0f, new Color(0.66f, 0.66f, 0.62f), 0.40f, log, 0.50f);
            DressPhotoGravel(S + "HwyGravelYard.mat", log);
            // estrada: u 0..1 atravessa os 7,6 m; v = metros/4
            Dress(H + "AsphaltWet.mat", "asphalt", new Vector2(7.6f / 2.6f, 4f / 2.6f), new Color(0.78f, 0.78f, 0.8f), 1.25f, log);
            Dress(H + "ConcreteOld.mat", "concrete", Vector2.one, new Color(0.85f, 0.85f, 0.83f), 1f, log);
            Dress(H + "FarGround.mat", "forest", Vector2.one * 300f, new Color(0.55f, 0.55f, 0.5f), 0.5f, log);
            Terrain(scene, log);
            // final às 4h (ainda noite): a cidade sobe acima da copa e as janelas brilham mais, para aparecer do mirante
            var city = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "LuzesDaCidade");
            if (city != null) { var p = city.position; p.y = 2f; city.position = p; city.localScale = Vector3.one * 2.5f; }   // a 1 km, janelas de 1,6 m sumiam
            var cityLit = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyCityLights.mat");
            if (cityLit != null) { cityLit.SetColor("_EmissionColor", new Color(16f, 11f, 5.4f)); EditorUtility.SetDirty(cityLit); }
            log.AppendLine("Cidade: y=2, janelas mais fortes" + (city == null ? " (LuzesDaCidade?)" : ""));
            AssetDatabase.SaveAssets();
        }

        // ------------------------------------------------------------------ terreno: capim / folhiço / terra
        private static void Terrain(Scene scene, System.Text.StringBuilder log)
        {
            var roots = scene.GetRootGameObjects();
            var terrain = roots.SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).First();
            var td = terrain.terrainData; Vector3 to = terrain.transform.position, size = td.size;
            TerrainLayer Layer(string name, string photo, float tile)
            {
                string p = $"Assets/_Project/Materials/Highway/{name}.terrainlayer";
                var l = AssetDatabase.LoadAssetAtPath<TerrainLayer>(p);
                if (l == null) { l = new TerrainLayer(); AssetDatabase.CreateAsset(l, p); }
                l.diffuseTexture = Tex(photo + "_terrain"); l.normalMapTexture = Tex(photo + "_normal"); l.normalScale = 1f;
                l.tileSize = new Vector2(tile, tile); l.smoothness = 0f; l.metallic = 0f;
                EditorUtility.SetDirty(l); return l;
            }
            td.terrainLayers = new[] { Layer("HighwayGround", "grass", 3.5f), Layer("HighwayForestFloor", "forest", 3f), Layer("HighwayDirt", "dirt", 2.6f) };

            // distâncias (grade de 4 m)
            var road = roots.SelectMany(g => g.GetComponentsInChildren<RoadPath>(true)).First().points;
            float cell = 4f; int n = Mathf.CeilToInt(size.x / cell) + 1;
            var dRoad = new float[n, n]; var dTrail = new float[n, n];
            for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) { dRoad[z, x] = 1e6f; dTrail[z, x] = 1e6f; }
            void Stamp(float[,] f, Vector3 p, float r)
            {
                int cx = Mathf.RoundToInt((p.x - to.x) / cell), cz = Mathf.RoundToInt((p.z - to.z) / cell), k = Mathf.CeilToInt(r / cell);
                for (int dz = -k; dz <= k; dz++) for (int dx = -k; dx <= k; dx++)
                {
                    int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= n || z >= n) continue;
                    float d = Vector2.Distance(new Vector2(to.x + x * cell, to.z + z * cell), new Vector2(p.x, p.z));
                    if (d < f[z, x]) f[z, x] = d;
                }
            }
            for (int i = 0; i < road.Length; i++) Stamp(dRoad, road[i], 40f);
            var trails = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == "Trilhas");
            if (trails != null)
                foreach (var mf in trails.GetComponentsInChildren<MeshFilter>(true))
                    foreach (var v in mf.sharedMesh.vertices) Stamp(dTrail, mf.transform.TransformPoint(v), 12f);
            float At(float[,] f, float wx, float wz)
            {
                int x = Mathf.Clamp(Mathf.RoundToInt((wx - to.x) / cell), 0, n - 1), z = Mathf.Clamp(Mathf.RoundToInt((wz - to.z) / cell), 0, n - 1);
                return f[z, x];
            }
            var sites = new List<(Vector3 c, float r, int kind)>();   // 0 gramado, 1 terra batida
            void Site(string name, float r, int kind) { var t = roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(x => x.name == name); if (t != null) sites.Add((t.position, r, kind)); }
            Site("Condominio_Mirante", 46f, 0); Site("Vila_SaoBento", 45f, 1); Site("Estacao_MorroDoFacho", 30f, 1);

            int res = 1024; td.alphamapResolution = res;
            var map = new float[res, res, 3];
            float ac = size.x / res;
            for (int z = 0; z < res; z++)
                for (int x = 0; x < res; x++)
                {
                    float wx = to.x + (x + 0.5f) * ac, wz = to.z + (z + 0.5f) * ac;
                    float rd = At(dRoad, wx, wz), tr = At(dTrail, wx, wz);
                    float noise = Mathf.PerlinNoise(wx * 0.045f + 3.3f, wz * 0.045f + 1.7f), fine = Mathf.PerlinNoise(wx * 0.21f, wz * 0.21f);
                    // mata fechada = folhiço; perto da estrada capim; acostamento de terra; manchas de terra no capim
                    float forest = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(14f, 34f, rd)) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(4f, 14f, tr));
                    float dirt = Mathf.Max(1f - Mathf.InverseLerp(4.5f, 7.5f, rd), 1f - Mathf.InverseLerp(2.6f, 5.2f, tr));   // (rodada 3) acostamento de terra mais largo nas trilhas
                    dirt = Mathf.Max(dirt, Mathf.Clamp01((noise - 0.68f) * 3f) * (1f - forest) * 0.8f);
                    forest = Mathf.Clamp01(forest + (fine - 0.5f) * 0.35f);
                    foreach (var s in sites)
                    {
                        float d = Vector2.Distance(new Vector2(wx, wz), new Vector2(s.c.x, s.c.z));
                        float inside = 1f - Mathf.InverseLerp(s.r, s.r + 12f, d);
                        if (inside <= 0f) continue;
                        forest *= 1f - inside;
                        if (s.kind == 1) dirt = Mathf.Max(dirt, inside * Mathf.Clamp01(0.3f + 0.6f * noise));
                    }
                    float h = td.GetInterpolatedHeight((wx - to.x) / size.x, (wz - to.z) / size.z) + to.y;
                    if (h < 3f) dirt = Mathf.Max(dirt, Mathf.InverseLerp(3f, 1f, h));     // areia/terra junto ao mar
                    float grass = Mathf.Max(0f, 1f - forest);
                    float sum = grass * (1f - dirt) + forest * (1f - dirt) + dirt;
                    map[z, x, 0] = grass * (1f - dirt) / sum; map[z, x, 1] = forest * (1f - dirt) / sum; map[z, x, 2] = dirt / sum;
                }
            td.SetAlphamaps(0, 0, map);
            EditorUtility.SetDirty(td);
            log.AppendLine("Terreno: 3 camadas fotográficas (capim 3,5 m, folhiço 3 m, terra 2,6 m), mapa 1024²");
        }
    }
}
