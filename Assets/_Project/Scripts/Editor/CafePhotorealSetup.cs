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
    /// 2026-12-23 (2ª rodada, pedido do usuário): Cafeteria com materiais ESCANEADOS (Poly Haven, CC0).
    /// Piso, parede, mesa e cortina: Blender/cafe_photoreal.py. Utensílios das mesas remodelados: Blender/build_tableprops.py.
    /// Também RETIRA a mochila da Clear da cena. Idempotente; rodar DEPOIS do CafeteriaFinishSetup (que recria as peças antigas).
    /// Marcador Temp/CafePhotorealSetup.pending → Temp/CafePhotorealSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CafePhotorealSetup
    {
        private const string Marker = "Temp/CafePhotorealSetup.pending", ScenePath = "Assets/Scenes/Cafeteria.unity";
        private const string Tex = "Assets/_Project/Textures/", Mats = "Assets/_Project/Materials/", Cafe = "Assets/_Project/Models/Cafe/", Props = Cafe + "TableProps";
        internal static StringBuilder log = new StringBuilder();

        static CafePhotorealSetup() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker); log = new StringBuilder();
            try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM"); File.WriteAllText("Temp/CafePhotorealSetup.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Cafeteria - Materiais escaneados e utensílios")]
        private static void Menu() { log = new StringBuilder(); Run(); Debug.Log(log); }

        private static void Run()
        {
            // piso: foto de 1,7 m (UV em metros: CafeLightingSetup); parede: 2 m. A mancha grande (~6 m) esconde a repetição.
            var floor = Wire(Load(Mats + "CafeteriaFloor.mat"), Tex + "CafeteriaFloor/CafeteriaFloor", "Photo", 4096, true); Tile(floor, 1f / 1.7f); Macro(floor, Tex + "CafeteriaFloor/CafeteriaFloor_Macro.png", 1f / 5.7f);
            var wall = Wire(Load(Mats + "CafeteriaWall.mat"), Tex + "CafeteriaWall/CafeteriaWall", "Photo", 4096, true); Tile(wall, 0.5f); Macro(wall, Tex + "CafeteriaWall/CafeteriaWall_Macro.png", 1f / 5.3f);

            var table = Wire(Load(Mats + "CafeteriaTable.mat"), Tex + "CafeteriaTable/CafeteriaTable", "Photo", 4096, false);
            table.SetTexture("_EmissionMap", null); table.SetColor("_EmissionColor", Color.black); table.DisableKeyword("_EMISSION");     // o mapa era todo preto

            // cortina: material PRÓPRIO do café (o CurtainB_mat é do pacote Bedroom_Set e fica como está)
            var src = Load("Assets/GeniusCrate_Games/Bedroom_Set/Material/Bedroom_Set/CurtainB_mat.mat");
            var cur = Create(Mats + "CafeCurtain.mat", src.shader);
            string c = Tex + "CafeCurtain/";
            Set(cur, "_BaseMap", Import(c + "CafeCurtain_BaseColor.png", 4096, false, false, false)); cur.SetTexture("_MainTex", cur.GetTexture("_BaseMap")); cur.SetColor("_BaseColor", Color.white);
            Set(cur, "_BumpMap", src.GetTexture("_BumpMap")); cur.SetFloat("_BumpScale", 1f); cur.EnableKeyword("_NORMALMAP");
            Set(cur, "_MetallicGlossMap", Import(c + "CafeCurtain_MS.png", 1024, false, true, false)); cur.SetFloat("_Smoothness", 1f); cur.EnableKeyword("_METALLICSPECGLOSSMAP");
            Set(cur, "_OcclusionMap", Import(c + "CafeCurtain_Occlusion.png", 1024, false, true, false)); cur.EnableKeyword("_OCCLUSIONMAP");
            Set(cur, "_DetailNormalMap", Import(c + "Linen_DetailNormal.png", 1024, true, true, true)); cur.SetTextureScale("_DetailAlbedoMap", Vector2.one * 4f); cur.SetFloat("_DetailNormalMapScale", 1f); cur.EnableKeyword("_DETAIL_MULX2");
            cur.SetFloat("_Cull", 0f); cur.doubleSidedGI = true; EditorUtility.SetDirty(cur);

            // utensílios: dois atlas + vidro do açucareiro
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var mats = new Dictionary<string, Material>();
            foreach (var (n, col) in new[] { ("Paper", 4096), ("Ware", 4096) })
            {
                var m = Create($"{Cafe}TableProps_{n}.mat", lit); string d = $"{Props}_textures/{n}/";
                Set(m, "_BaseMap", Import(d + "base_color.png", col, false, false, false)); m.SetTexture("_MainTex", m.GetTexture("_BaseMap")); m.SetColor("_BaseColor", Color.white);
                Set(m, "_BumpMap", Import(d + "normal.png", 2048, true, true, false)); m.EnableKeyword("_NORMALMAP");
                Set(m, "_MetallicGlossMap", Import(d + "metallic_smoothness.png", 2048, false, true, false)); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP");
                Set(m, "_OcclusionMap", Import(d + "occlusion.png", 1024, false, true, false)); m.EnableKeyword("_OCCLUSIONMAP");
                EditorUtility.SetDirty(m); mats[n] = m;
            }
            var g = Create(Cafe + "TableProps_Glass.mat", lit);
            g.SetFloat("_Surface", 1f); g.SetFloat("_Blend", 0f); g.SetFloat("_SrcBlend", 1f); g.SetFloat("_DstBlend", 10f); g.SetFloat("_SrcBlendAlpha", 1f); g.SetFloat("_DstBlendAlpha", 10f); g.SetFloat("_ZWrite", 0f); g.SetFloat("_BlendModePreserveSpecular", 1f);
            g.SetOverrideTag("RenderType", "Transparent"); g.renderQueue = 3000; g.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); g.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            g.SetColor("_BaseColor", new Color(0.80f, 0.86f, 0.84f, 0.10f)); g.SetFloat("_Smoothness", 0.95f); g.SetFloat("_Metallic", 0f); EditorUtility.SetDirty(g); mats["Glass"] = g;

            var a = (ModelImporter)AssetImporter.GetAtPath(Cafe + "Tables.fbx"); AssetDatabase.ImportAsset(Props + ".fbx");
            var b = (ModelImporter)AssetImporter.GetAtPath(Props + ".fbx");
            b.globalScale = a.globalScale; b.useFileScale = a.useFileScale; b.useFileUnits = a.useFileUnits; b.bakeAxisConversion = a.bakeAxisConversion; b.importNormals = ModelImporterNormals.Import;
            b.importTangents = ModelImporterTangents.CalculateMikk; b.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; b.importAnimation = false; b.importCameras = false; b.importLights = false; b.SaveAndReimport();
            foreach (var id in b.GetExternalObjectMap().Keys.ToList()) b.RemoveRemap(id);
            foreach (var kv in mats) b.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), kv.Key), kv.Value);
            b.SaveAndReimport(); AssetDatabase.SaveAssets();
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Props + ".fbx").GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name);
            log.AppendLine("fbx: " + string.Join(", ", fbx.Values.Select(r => $"{r.name} {r.GetComponent<MeshFilter>().sharedMesh.bounds.size:F3} [{string.Join("+", r.sharedMaterials.Select(m => m.name))}] rot {r.transform.localEulerAngles:F0} esc {r.transform.localScale:F2}")));

            Scene(fbx, src, cur);
        }

        private static void Scene(Dictionary<string, MeshRenderer> fbx, Material oldCurtain, Material cur)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath); bool opened = !scene.isLoaded;
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
                foreach (var t in all.Where(t => t.name == "Backpack").ToList())
                { log.AppendLine($"mochila retirada: {t.parent.name}/{t.name} em {t.position:F2}"); Object.DestroyImmediate(t.gameObject); }
                int curtains = 0;
                foreach (var t in all)
                {
                    if (t == null || !t.TryGetComponent<MeshRenderer>(out var r)) continue;
                    var ms = r.sharedMaterials;
                    if (ms.Contains(oldCurtain)) { r.sharedMaterials = ms.Select(m => m == oldCurtain ? cur : m).ToArray(); PrefabUtility.RecordPrefabInstancePropertyModifications(r); curtains++; }
                    if (!fbx.TryGetValue(t.name, out var n) || t.parent == null || t.parent.name != "Tables" || !t.TryGetComponent<MeshFilter>(out var mf)) continue;
                    var old = mf.sharedMesh ? mf.sharedMesh.bounds.size : Vector3.zero; var nm = n.GetComponent<MeshFilter>().sharedMesh;
                    mf.sharedMesh = nm; r.sharedMaterials = n.sharedMaterials; EditorUtility.SetDirty(mf); EditorUtility.SetDirty(r);
                    log.AppendLine($"{t.name} em {t.position:F2}: {old:F3} -> {nm.bounds.size:F3} colisor {(t.TryGetComponent<Collider>(out var col) ? col.GetType().Name : "-")}");
                }
                log.AppendLine($"cortinas: {curtains}");
                LightBlocker(scene);
                long bytes = 0; int cnt = 0;
                foreach (var tx in EditorUtility.CollectDependencies(scene.GetRootGameObjects()).OfType<Texture>().Distinct()) { long gpu = StorageBytes(tx); bytes += gpu; cnt++; if (gpu > 5 << 20) log.AppendLine($"   {gpu / 1048576f:F0} MB {tx.width}x{tx.height} {(tx is Texture2D t2 ? t2.format.ToString() : tx.GetType().Name)} {AssetDatabase.GetAssetPath(tx)}"); }
                log.AppendLine($"texturas da cena: {cnt}, {bytes / 1048576f:F0} MB carregados no Editor");
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); log.AppendLine("cena salva");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        /// <summary>A luz vermelha da rua atravessava a borda do teto (risco vermelho no alto das paredes).
        /// Uma laje invisível por cima do teto, com 30 cm de sobra, só faz sombra. A janela fica bem abaixo dela.</summary>
        private static void LightBlocker(UnityEngine.SceneManagement.Scene scene)
        {
            const float XS = 219.623f, XN = 212.298f, ZW = 101.459f, ZE = 90.456f, CY = 2.889f, th = 0.30f, h = 0.40f;
            foreach (var o in scene.GetRootGameObjects().Where(o => o.name == "CafeLightBlocker").ToList()) Object.DestroyImmediate(o);
            var root = new GameObject("CafeLightBlocker"); UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(root, scene);
            void Slab(float x0, float x1, float z0, float z1)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(c.GetComponent<Collider>()); c.name = "Slab"; c.transform.SetParent(root.transform, false);
                c.transform.position = new Vector3((x0 + x1) / 2f, CY + 0.02f + h / 2f, (z0 + z1) / 2f); c.transform.localScale = new Vector3(x1 - x0, h, z1 - z0);
                c.GetComponent<MeshRenderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly;
            }
            Slab(XN - th, XS + th, ZE - th, ZW + th);
            log.AppendLine("bloqueio de luz no topo das paredes");
        }

        private static readonly System.Reflection.MethodInfo Storage = typeof(Editor).Assembly.GetType("UnityEditor.TextureUtil")?.GetMethod("GetStorageMemorySizeLong", System.Reflection.BindingFlags.Static | System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.NonPublic);
        private static long StorageBytes(Texture t) => Storage != null ? (long)Storage.Invoke(null, new object[] { t }) : UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(t);
        private static Material Load(string p) => AssetDatabase.LoadAssetAtPath<Material>(p);
        internal static Material Create(string p, Shader s) { var m = Load(p); if (m == null) { m = new Material(s); AssetDatabase.CreateAsset(m, p); } else m.shader = s; return m; }
        internal static void Set(Material m, string prop, Texture t) { if (t == null) log.AppendLine($"(sem textura) {m.name} {prop}"); m.SetTexture(prop, t); }
        internal static void Tile(Material m, float t) { m.SetTextureScale("_BaseMap", Vector2.one * t); m.SetTextureScale("_MainTex", Vector2.one * t); EditorUtility.SetDirty(m); }

        private static void Macro(Material m, string tex, float tiling)
        {
            Set(m, "_DetailAlbedoMap", Import(tex, 1024, false, true, true)); m.SetTextureScale("_DetailAlbedoMap", Vector2.one * tiling); m.SetFloat("_DetailAlbedoMapScale", 1f); m.SetTexture("_DetailNormalMap", null);
            m.EnableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(m);
        }

        internal static Material Wire(Material m, string prefix, string suf, int size, bool repeat)
        {
            Set(m, "_BaseMap", Import($"{prefix}_BaseColor{suf}.png", size, false, false, repeat)); m.SetTexture("_MainTex", m.GetTexture("_BaseMap")); m.SetColor("_BaseColor", Color.white);
            Set(m, "_BumpMap", Import($"{prefix}_Normal{suf}.png", repeat ? 4096 : 2048, true, true, repeat)); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
            Set(m, "_MetallicGlossMap", Import($"{prefix}_MS{suf}.png", 2048, false, true, repeat)); m.SetFloat("_Smoothness", 1f); m.SetFloat("_SmoothnessTextureChannel", 0f); m.EnableKeyword("_METALLICSPECGLOSSMAP");
            Set(m, "_OcclusionMap", Import($"{prefix}_Occlusion{suf}.png", 1024, false, true, repeat)); m.SetFloat("_OcclusionStrength", 1f); m.EnableKeyword("_OCCLUSIONMAP");
            EditorUtility.SetDirty(m); log.AppendLine(m.name + " OK"); return m;
        }

        private static Texture2D Import(string path, int max, bool normal, bool linear, bool repeat) => CafeRealismSetup.Import(path, max, normal, linear, repeat);
    }
}
