using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Modelos da vitrine de item novo do Ato 5 (2026-12-17): barra de ferro, arame e gancho improvisado
    /// (Blender/build_act5_items.py → Models/Ship/Items/&lt;Nome&gt;). Monta o material URP Lit de cada um
    /// (metallic_smoothness = R metal, A 1−rugosidade) e salva o prefab em Resources/ItemShowcase/&lt;id&gt;,
    /// que o <c>PuzzleInteractable</c> e o <c>Act5Director</c> carregam pelo id do item (rod, wire, hook).
    /// Menu "Tools/The Delivery/Vitrine de itens - modelos do Ato 5"; marcador <c>Temp/ItemShowcaseAssets.pending</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class ItemShowcaseAssetsSetup
    {
        private const string MarkerPath = "Temp/ItemShowcaseAssets.pending";
        private const string ModelRoot = "Assets/_Project/Models/Ship/Items";
        private const string PrefabDir = "Assets/_Project/Resources/ItemShowcase";
        private static readonly (string model, string id)[] Items = { ("Act5Rod", "rod"), ("Act5Wire", "wire"), ("Act5Hook", "hook") };
        private static double nextPoll;

        static ItemShowcaseAssetsSetup() => EditorApplication.update += AutoRun;

        private static void AutoRun()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(MarkerPath) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(MarkerPath);
            Run();
        }

        [MenuItem("Tools/The Delivery/Vitrine de itens - modelos do Ato 5")]
        public static void Run()
        {
            var log = new StringBuilder();
            Directory.CreateDirectory(PrefabDir);
            foreach (var (name, id) in Items)
            {
                string dir = $"{ModelRoot}/{name}";
                string fbx = $"{dir}/{name}.fbx";
                if (!File.Exists(fbx)) { log.AppendLine($"[{name}] FBX ausente"); continue; }

                // metallic_smoothness a partir dos mapas do bake
                string msPath = $"{dir}/metallic_smoothness.png";
                var met = Load($"{dir}/metallic.png");
                var rough = Load($"{dir}/roughness.png");
                if (met != null && rough != null && met.width == rough.width)
                {
                    var a = met.GetPixels(); var r = rough.GetPixels();
                    var o = new Color[a.Length];
                    for (int i = 0; i < a.Length; i++) o[i] = new Color(a[i].r, a[i].r, a[i].r, 1f - r[i].r);
                    var t = new Texture2D(met.width, met.height, TextureFormat.RGBA32, false, true);
                    t.SetPixels(o); t.Apply();
                    File.WriteAllBytes(msPath, t.EncodeToPNG());
                    Object.DestroyImmediate(t);
                }
                if (met != null) Object.DestroyImmediate(met);
                if (rough != null) Object.DestroyImmediate(rough);
                AssetDatabase.ImportAsset(msPath);
                AssetDatabase.ImportAsset(fbx);
                Setup($"{dir}/base_color.png", TextureImporterType.Default, true);
                Setup($"{dir}/normal.png", TextureImporterType.NormalMap, false);
                Setup(msPath, TextureImporterType.Default, false);

                if (AssetImporter.GetAtPath(fbx) is ModelImporter mi && mi.materialImportMode != ModelImporterMaterialImportMode.None)
                {
                    mi.materialImportMode = ModelImporterMaterialImportMode.None;
                    mi.SaveAndReimport();
                }

                string matPath = $"{dir}/{name}_Mat.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/base_color.png"));
                mat.SetColor("_BaseColor", Color.white);
                mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/normal.png")); mat.EnableKeyword("_NORMALMAP");
                mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(msPath)); mat.EnableKeyword("_METALLICSPECGLOSSMAP");
                mat.SetFloat("_Metallic", 1f); mat.SetFloat("_Smoothness", 1f);
                EditorUtility.SetDirty(mat);

                var src = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(src);
                inst.name = name;
                int n = 0;
                foreach (var mr in inst.GetComponentsInChildren<MeshRenderer>(true))
                {
                    var mats = mr.sharedMaterials;
                    for (int k = 0; k < mats.Length; k++) mats[k] = mat;
                    mr.sharedMaterials = mats; n++;
                }
                var bounds = new Bounds(); bool any = false;
                foreach (var r in inst.GetComponentsInChildren<Renderer>()) { if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds); }
                PrefabUtility.SaveAsPrefabAsset(inst, $"{PrefabDir}/{id}.prefab");
                Object.DestroyImmediate(inst);
                log.AppendLine($"[{name}] prefab {PrefabDir}/{id}.prefab — {n} renderers, tamanho {bounds.size.x:0.000} x {bounds.size.y:0.000} x {bounds.size.z:0.000} m");
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Temp/ItemShowcaseAssets.log", log.ToString());
            Debug.Log("[ItemShowcaseAssets]\n" + log);
        }

        private static Texture2D Load(string p)
        {
            if (!File.Exists(p)) return null;
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false, true);
            t.LoadImage(File.ReadAllBytes(p));
            return t;
        }

        private static void Setup(string p, TextureImporterType type, bool srgb)
        {
            if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) return;
            bool ch = false;
            if (ti.textureType != type) { ti.textureType = type; ch = true; }
            if (type == TextureImporterType.Default && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; ch = true; }
            if (ti.anisoLevel != 4) { ti.anisoLevel = 4; ch = true; }
            if (ch) ti.SaveAndReimport();
        }
    }
}
