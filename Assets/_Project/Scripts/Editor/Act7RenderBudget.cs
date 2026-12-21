using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-19: o Ato 7 estourava a memória da placa de vídeo (build medido numa RTX 3050 Laptop de 4 GB:
    /// 2,9 GB dedicados + ~800 MB transbordando para a memória compartilhada). Este passe:
    ///  1. liga o Mipmap Streaming na qualidade PC, com orçamento de texturas;
    ///  2. marca as texturas da Finale para streaming;
    ///  3. tira o canal alfa das cores-base que nunca usam alfa (DXT5 → DXT1, metade da memória);
    ///  4. limita a 2048 os mapas que não são cor-base (normal, metal, emissão) acima disso;
    ///  5. recalcula as métricas de UV das malhas geradas por script (sem isso o streaming erra o mip).
    /// Marcador Temp/Act7RenderBudget.pending (conteúdo "dry" = só relatório) → Temp/Act7RenderBudget.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7RenderBudget
    {
        private const string Marker = "Temp/Act7RenderBudget.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";
        public const int BudgetMB = 1280;

        private static readonly HashSet<string> BaseProps = new HashSet<string> { "_BaseMap", "_MainTex", "_BaseColorMap", "_Albedo" };

        static Act7RenderBudget() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            bool dry = File.ReadAllText(Marker).Trim() == "dry";
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log, dry); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7RenderBudget.txt", log.ToString());
        }

        private static bool AlphaSafe(Material m, string prop)
        {
            if (m == null || m.shader == null) return false;
            if (!BaseProps.Contains(prop)) return false;
            string sh = m.shader.name;
            if (!sh.StartsWith("Universal Render Pipeline/")) return false;
            if (sh.Contains("Particles") || sh.Contains("Sprite") || sh.Contains("Decal") || sh.Contains("Terrain")) return false;
            if (m.HasProperty("_Surface") && m.GetFloat("_Surface") != 0f) return false;
            if (m.HasProperty("_AlphaClip") && m.GetFloat("_AlphaClip") != 0f) return false;
            if (m.IsKeywordEnabled("_ALPHATEST_ON") || m.IsKeywordEnabled("_SURFACE_TYPE_TRANSPARENT") || m.IsKeywordEnabled("_ALPHAPREMULTIPLY_ON")) return false;
            if (m.HasProperty("_SmoothnessTextureChannel") && m.GetFloat("_SmoothnessTextureChannel") != 0f) return false;
            if (m.HasProperty("_SmoothnessSource") && m.GetFloat("_SmoothnessSource") != 0f) return false;
            if (m.renderQueue >= 2450) return false;
            return true;
        }

        public static void Run(StringBuilder log, bool dry)
        {
            // Uso de cada textura em TODOS os materiais do projeto (alfa só sai se nenhum uso precisar dele).
            var uses = new Dictionary<string, List<(Material m, string prop)>>();
            void AddUse(Material m)
            {
                if (m == null || m.shader == null) return;
                foreach (var id in m.GetTexturePropertyNames())
                {
                    var t = m.GetTexture(id);
                    if (t == null) continue;
                    var p = AssetDatabase.GetAssetPath(t);
                    if (string.IsNullOrEmpty(p)) continue;
                    if (!uses.TryGetValue(p, out var l)) uses[p] = l = new List<(Material, string)>();
                    l.Add((m, id));
                }
            }
            var seenMats = new HashSet<Material>();
            foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets" }))
            {
                var path = AssetDatabase.GUIDToAssetPath(guid);
                IEnumerable<Material> mats = path.EndsWith(".mat")
                    ? new[] { AssetDatabase.LoadAssetAtPath<Material>(path) }
                    : AssetDatabase.LoadAllAssetsAtPath(path).OfType<Material>();
                foreach (var m in mats) if (m != null && seenMats.Add(m)) AddUse(m);
            }

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var sceneTex = new HashSet<string>();
            var meshes = new HashSet<Mesh>();
            bool sceneMeshTouched = false;
            try
            {
                foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)))
                {
                    foreach (var m in r.sharedMaterials)
                    {
                        if (m == null) continue;
                        if (seenMats.Add(m)) AddUse(m);
                        foreach (var id in m.GetTexturePropertyNames())
                        {
                            var t = m.GetTexture(id);
                            if (t is Texture2D) { var p = AssetDatabase.GetAssetPath(t); if (!string.IsNullOrEmpty(p)) sceneTex.Add(p); }
                        }
                    }
                    Mesh mesh = r is SkinnedMeshRenderer s ? s.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);
                    if (mesh != null) meshes.Add(mesh);
                }

                int nStream = 0, nAlpha = 0, nCap = 0, nSkip = 0, nTag = 0; long savedAlpha = 0, savedCap = 0;
                var changed = new List<TextureImporter>();
                foreach (var p in sceneTex.OrderBy(x => x))
                {
                    var imp = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (imp == null) { nSkip++; continue; }
                    var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(p);
                    bool dirty = false;
                    if (imp.mipmapEnabled && !imp.streamingMipmaps && imp.textureType != TextureImporterType.Sprite && imp.textureType != TextureImporterType.GUI)
                    { if (!dry) imp.streamingMipmaps = true; nStream++; dirty = true; }

                    var u = uses.TryGetValue(p, out var l) ? l : new List<(Material m, string prop)>();
                    bool allBase = u.Count > 0 && u.All(x => BaseProps.Contains(x.prop));
                    bool alphaOk = u.Count > 0 && u.All(x => AlphaSafe(x.m, x.prop));
                    if (!alphaOk && dry && tex != null && tex.format == TextureFormat.DXT5 && imp.textureType == TextureImporterType.Default)
                    { var bad = u.FirstOrDefault(x => !AlphaSafe(x.m, x.prop)); log.AppendLine($"  DXT5 mantido: {p} | usos {u.Count} | {(bad.m != null ? bad.m.name + " / " + bad.m.shader.name + " / " + bad.prop + " / " + AssetDatabase.GetAssetPath(bad.m) : "sem uso")}"); }
                    if (alphaOk && imp.textureType == TextureImporterType.Default && imp.alphaSource != TextureImporterAlphaSource.None && imp.DoesSourceTextureHaveAlpha())
                    {
                        if (!dry) { imp.alphaSource = TextureImporterAlphaSource.None; imp.alphaIsTransparency = false; }
                        nAlpha++; dirty = true;
                        if (tex != null) savedAlpha += (long)(tex.width * (long)tex.height * 0.5f * 1.333f);
                        log.AppendLine($"  alfa fora: {p}");
                    }
                    // Cor-base fica como está (o streaming cuida dela). Normal: até 2048. Metal/brilho, oclusão,
                    // emissão e afins: até 1024 — são mapas de baixa frequência e eram 130 de 2048 só no Ato 7.
                    bool usedAsBase = u.Any(x => BaseProps.Contains(x.prop)) || u.Count == 0;
                    bool usedAsNormal = imp.textureType == TextureImporterType.NormalMap || u.Any(x => x.prop == "_BumpMap" || x.prop == "_DetailNormalMap");
                    int limit = usedAsBase ? int.MaxValue : (usedAsNormal ? 2048 : 1024);
                    var ps = imp.GetPlatformTextureSettings("Standalone");
                    int eff = ps.overridden ? ps.maxTextureSize : imp.maxTextureSize;
                    if (eff > limit && tex != null && Mathf.Max(tex.width, tex.height) > limit)
                    {
                        float bpp = tex.format == TextureFormat.DXT1 || tex.format == TextureFormat.BC4 ? 4f : tex.format == TextureFormat.RGBA32 ? 32f : 8f;
                        float k = 1f - (float)limit * limit / ((float)Mathf.Max(tex.width, tex.height) * Mathf.Max(tex.width, tex.height));
                        savedCap += (long)(tex.width * (long)tex.height * bpp / 8f * 1.333f * k);
                        if (!dry) imp.maxTextureSize = Mathf.Min(imp.maxTextureSize, limit);
                        if (!dry) imp.userData = "budgetCap:" + limit;   // RoadCarModelsSetup.SetupTexture respeita
                        if (!dry && ps.overridden) { ps.maxTextureSize = Mathf.Min(ps.maxTextureSize, limit); imp.SetPlatformTextureSettings(ps); }
                        nCap++; dirty = true;
                        log.AppendLine($"  limite {limit}: {p}");
                    }
                    else if (limit != int.MaxValue && imp.userData != "budgetCap:" + limit)
                    {
                        // já limitada numa rodada anterior: grava a marca para RoadCarModelsSetup.SetupTexture não desfazer
                        imp.GetSourceTextureWidthAndHeight(out int sw, out int sh);
                        if (Mathf.Max(sw, sh) > limit && eff <= limit) { if (!dry) imp.userData = "budgetCap:" + limit; nTag++; dirty = true; }
                    }
                    if (dirty) changed.Add(imp);
                }
                log.AppendLine($"texturas na Finale {sceneTex.Count}: streaming +{nStream}, alfa fora {nAlpha} (~{savedAlpha / 1048576f:F0} MB), limitadas (normal 2048, metal/emissão 1024) {nCap} (~{savedCap / 1048576f:F0} MB), sem importador {nSkip}, marcadas {nTag}");

                // Malhas geradas por script: métrica de UV (m_MeshMetrics) fica 1 e o streaming escolhe o mip errado.
                int nMesh = 0;
                foreach (var mesh in meshes)
                {
                    var mp = AssetDatabase.GetAssetPath(mesh);
                    bool sceneOwned = string.IsNullOrEmpty(mp);
                    if (!sceneOwned && !mp.EndsWith(".asset")) continue;   // FBX/GLB já calculam na importação
                    if (!mesh.isReadable) continue;
                    if (!dry) { mesh.RecalculateUVDistributionMetrics(); if (sceneOwned) sceneMeshTouched = true; else EditorUtility.SetDirty(mesh); }
                    nMesh++;
                }
                log.AppendLine($"malhas com métrica de UV recalculada: {nMesh}");

                if (!dry)
                {
                    AssetDatabase.SaveAssets();
                    if (sceneMeshTouched) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
                    AssetDatabase.StartAssetEditing();
                    try { foreach (var imp in changed) imp.SaveAndReimport(); }
                    finally { AssetDatabase.StopAssetEditing(); }
                    SetQuality(log);
                    AssetDatabase.SaveAssets();
                }
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }

        private static void SetQuality(StringBuilder log)
        {
            int cur = QualitySettings.GetQualityLevel();
            var names = QualitySettings.names;
            for (int i = 0; i < names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.streamingMipmapsActive = true;
                QualitySettings.streamingMipmapsMemoryBudget = BudgetMB;
                QualitySettings.streamingMipmapsMaxLevelReduction = 3;
                QualitySettings.streamingMipmapsAddAllCameras = true;
                QualitySettings.streamingMipmapsRenderersPerFrame = 512;
                QualitySettings.streamingMipmapsMaxFileIORequests = 1024;
                log.AppendLine($"qualidade {names[i]}: mipmap streaming ligado, orçamento {BudgetMB} MB, redução máx 3");
            }
            QualitySettings.SetQualityLevel(cur, false);
        }
    }
}
