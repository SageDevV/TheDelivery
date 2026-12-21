using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-19: estrutura da delegacia (Act7_PrecinctFacade) SEM atlas. O prédio de 28 × 16 × 12,6 m num único 2048
    /// dava 13 px/m — cada pixel ~8 cm, reboco borrado e caixilhos sumindo (Act7TexelProbe). Agora vem de
    /// Blender/build_act7_assets.py modo "precinct_tiled": UV em metros e uma malha por material
    /// (Act7_PrecinctFacade__&lt;chave&gt;); aqui cada chave ganha foto repetida de alta resolução (parede pintada 4K a cada 3 m,
    /// granito em placas de 60 cm) + a sujeira macro do Act7TextureRealism (MacroPeriod) por cima.
    /// </summary>
    public static class Act7PrecinctTiled
    {
        public const string Fbx = "Assets/_Project/Models/Act7/Act7PrecinctTiled.fbx";
        private const string MatDir = "Assets/_Project/Materials/Act7/Precinct";
        private const string Wall = "Assets/_Project/Textures/BuildingWall";
        private const string Photo = "Assets/_Project/Materials/Highway/Photo";
        private const string Granite = "Assets/_Project/Materials/Surfaces/CorridorGranite";

        public static bool Available => File.Exists(Fbx);

        /// <summary>Monta o prédio (um filho por material) no lugar do antigo Act7_PrecinctFacade em atlas.</summary>
        public static GameObject Place(Transform parent, Vector3 worldPos, float yaw, string name, StringBuilder log)
        {
            if (AssetImporter.GetAtPath(Fbx) is ModelImporter mi)
            {
                bool dirty = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }
            var meshes = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<Mesh>().ToList();
            if (meshes.Count == 0) return null;
            var mats = Materials();
            var root = new GameObject(name);
            root.transform.SetParent(parent, false);
            root.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
            GameObjectUtility.SetStaticEditorFlags(root, StaticEditorFlags.BatchingStatic);
            var report = new List<string>();
            foreach (var mesh in meshes.OrderBy(m => m.name))
            {
                int k = mesh.name.IndexOf("__", System.StringComparison.Ordinal);
                string key = k >= 0 ? mesh.name.Substring(k + 2) : mesh.name;
                if (!mats.TryGetValue(key, out var mat)) { log?.AppendLine($"  Delegacia: sem material para '{key}'"); mat = mats["concrete_clean"]; }
                var go = new GameObject(mesh.name);
                go.transform.SetParent(root.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                bool emissive = key == "lamp_warm" || key == "sign_glow" || key == "led_red" || key == "glass_office";
                mr.shadowCastingMode = emissive ? ShadowCastingMode.Off : ShadowCastingMode.On;
                mr.receiveShadows = true;
                if (key != "ink" && key != "led_red" && key != "lamp_warm") go.AddComponent<MeshCollider>().sharedMesh = mesh;
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                report.Add($"{key}({mesh.triangles.Length / 3})");
            }
            log?.AppendLine("Delegacia sem atlas (texturas repetidas): " + string.Join(", ", report));
            return root;
        }

        private static Texture2D T(string p) => AssetDatabase.LoadAssetAtPath<Texture2D>(p);

        /// <summary>Materiais por chave do build_act7_assets.py (UV em metros: tiling = 1 / período em metros).</summary>
        public static Dictionary<string, Material> Materials()
        {
            if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder("Assets/_Project/Materials/Act7", "Precinct");
            var d = new Dictionary<string, Material>();

            // reboco/concreto pintado institucional cinza-claro: parede pintada 4K com manchas suaves, a cada 3 m
            d["concrete_clean"] = Photo3("Act7Precinct_Concrete", $"{Wall}/BuildingWall_BaseColor.jpg", $"{Wall}/BuildingWall_NormalGL.exr",
                new Color(0.86f, 0.86f, 0.85f), 0.30f, 0.9f, 3.0f);
            // faixa institucional azul Polícia Civil: a mesma parede pintada, azul-marinho e um pouco mais lisa
            d["police_blue"] = Photo3("Act7Precinct_Blue", $"{Wall}/BuildingWall_BaseColor.jpg", $"{Wall}/BuildingWall_NormalGL.exr",
                new Color(0.17f, 0.29f, 0.62f), 0.46f, 0.6f, 2.6f);
            // granito da base, degraus, peitoris e pés das colunas: placas de 60 cm com junta
            d["granite"] = Photo3("Act7Precinct_Granite", $"{Granite}/base_color.png", $"{Granite}/normal.png",
                new Color(0.66f, 0.67f, 0.70f), 0.58f, 0.8f, 1.2f);

            d["alu"] = Flat("Act7Precinct_Alu", new Color(0.66f, 0.68f, 0.70f), 0.52f, 0.92f);
            d["chrome"] = Flat("Act7Precinct_Chrome", new Color(0.80f, 0.81f, 0.83f), 0.80f, 1.0f);
            d["galv"] = Flat("Act7Precinct_Galv", new Color(0.60f, 0.62f, 0.63f), 0.42f, 0.9f);
            d["glass_dark"] = Flat("Act7Precinct_GlassDark", new Color(0.035f, 0.045f, 0.055f), 0.93f, 0.2f);
            d["ink"] = Flat("Act7Precinct_SignInk", new Color(0.05f, 0.06f, 0.09f), 0.38f, 0f);
            d["glass_office"] = Flat("Act7Precinct_GlassOffice", new Color(0.55f, 0.62f, 0.70f), 0.88f, 0f, new Color(0.56f, 0.68f, 0.82f) * 0.95f);
            d["lamp_warm"] = Flat("Act7Precinct_Lamp", new Color(1f, 0.90f, 0.72f), 0.3f, 0f, new Color(1.0f, 0.80f, 0.48f) * 1.6f);
            d["sign_glow"] = Flat("Act7Precinct_SignGlow", new Color(0.88f, 0.94f, 1f), 0.3f, 0f, new Color(0.78f, 0.88f, 1.0f) * 1.45f);
            d["led_red"] = Flat("Act7Precinct_LedRed", new Color(0.95f, 0.12f, 0.08f), 0.3f, 0f, new Color(1.0f, 0.12f, 0.08f) * 2.2f);
            AssetDatabase.SaveAssets();
            return d;
        }

        private static Material Get(string name)
        {
            string path = $"{MatDir}/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Lit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            return m;
        }

        private static Material Photo3(string name, string basePath, string normalPath, Color tint, float smooth, float bump, float periodM)
        {
            var m = Get(name);
            m.SetTexture("_BaseMap", T(basePath));
            m.SetTextureScale("_BaseMap", Vector2.one / periodM);
            m.SetColor("_BaseColor", tint);
            var n = T(normalPath);
            if (n != null) { m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", bump); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", smooth);
            m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material Flat(string name, Color c, float smooth, float metal, Color? emission = null)
        {
            var m = Get(name);
            m.SetTexture("_BaseMap", null);
            m.SetColor("_BaseColor", c);
            m.SetFloat("_Metallic", metal);
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
            }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }
    }
}
