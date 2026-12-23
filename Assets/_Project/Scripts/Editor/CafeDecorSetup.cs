using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Cafeteria, 3ª rodada (2026-12-23): janela com caixilho, sanca, porta com vidro, tapete trançado, prateleira, plantas, cabideiro, bolo
    /// (Blender/build_cafe_decor.py, modelos/fotos CC0 da Poly Haven), teto de lambri e níveis de detalhe nos modelos pesados.
    /// Idempotente; ordem: CafeteriaFinishSetup → CafePhotorealSetup → CafeDecorSetup → CafeLightingSetup. Marcador Temp/CafeDecorSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeDecorSetup
    {
        const string Marker = "Temp/CafeDecorSetup.pending", ScenePath = "Assets/Scenes/Cafeteria.unity", Cafe = "Assets/_Project/Models/Cafe/", Tx = Cafe + "CafeDecor_textures/", Mats = Cafe + "CafeDecor_materials/";
        static StringBuilder log;
        static CafeDecorSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker); Menu(); File.WriteAllText("Temp/CafeDecorSetup.txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Cafeteria - Peças novas (janela, porta, tapete, plantas)")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine(CafePhotorealSetup.log.ToString()); CafePhotorealSetup.log.Clear(); log.AppendLine("FIM"); Debug.Log(log); }

        static readonly Dictionary<string, (Color c, float m, float s)> Plain = new Dictionary<string, (Color, float, float)>
        {
            ["PlasticBlack"] = (new Color(0.16f, 0.16f, 0.17f), 0f, 0.45f), ["Chrome"] = (new Color(0.86f, 0.86f, 0.87f), 1f, 0.86f), ["Red"] = (new Color(0.75f, 0.10f, 0.08f), 0f, 0.5f), ["Paper"] = (new Color(0.86f, 0.84f, 0.79f), 0f, 0.05f),
            ["Beans"] = (new Color(0.26f, 0.15f, 0.09f), 0f, 0.55f), ["Lcd"] = (new Color(0.55f, 0.66f, 0.58f), 0f, 0.8f), ["Key"] = (new Color(0.60f, 0.60f, 0.61f), 0f, 0.4f), ["KeyRed"] = (new Color(0.78f, 0.20f, 0.17f), 0f, 0.4f), ["KeyYellow"] = (new Color(0.86f, 0.74f, 0.20f), 0f, 0.4f), ["KeyGreen"] = (new Color(0.22f, 0.66f, 0.32f), 0f, 0.4f),
            ["LampInside"] = (new Color(0.92f, 0.86f, 0.74f), 0f, 0.35f), ["Bulb"] = (new Color(1f, 0.90f, 0.72f), 0f, 0.6f), ["Card"] = (new Color(0.20f, 0.34f, 0.62f), 0f, 0.6f), ["NoteBlue"] = (new Color(0.50f, 0.66f, 0.75f), 0f, 0.1f), ["NoteGreen"] = (new Color(0.62f, 0.70f, 0.50f), 0f, 0.1f), ["NotePink"] = (new Color(0.76f, 0.60f, 0.58f), 0f, 0.1f),
            ["SmokeGlass"] = (new Color(0.22f, 0.17f, 0.13f, 0.28f), 0f, 0.94f), ["JarGlass"] = (new Color(0.80f, 0.86f, 0.86f, 0.10f), 0f, 0.96f),
        };

        static Texture2D Tex(string n, int max, bool normal, bool linear, bool alpha = false)
        {
            string p = Tx + n + ".png"; if (!File.Exists(p)) return null;
            var t = CafeRealismSetup.Import(p, max, normal, linear, true);
            if (alpha) { var i = (TextureImporter)AssetImporter.GetAtPath(p); if (!i.alphaIsTransparency || !i.mipMapsPreserveCoverage) { i.alphaSource = TextureImporterAlphaSource.FromInput; i.alphaIsTransparency = true; i.mipMapsPreserveCoverage = true; i.alphaTestReferenceValue = 0.4f; i.SaveAndReimport(); t = AssetDatabase.LoadAssetAtPath<Texture2D>(p); } }
            return t;
        }

        static Material Mat(string n)
        {
            var m = CafePhotorealSetup.Create(Mats + n + ".mat", Shader.Find("Universal Render Pipeline/Lit"));
            string b = n.StartsWith("S_") ? n.Substring(2) : n, shared = b.StartsWith("book") ? b.Substring(0, 17) : b is "Rope" or "Scarf" or "Umbrella" ? "Cloth" : b;
            bool cut = b is "Fern" or "LeavesBig"; m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.12f);
            if (b == "CafeGlass") { Glass(m); return m; }
            if (b == "MetalBlack") { m.SetColor("_BaseColor", new Color(0.055f, 0.055f, 0.06f)); m.SetFloat("_Metallic", 0.6f); m.SetFloat("_Smoothness", 0.42f); }
            else if (b == "Brass") { m.SetColor("_BaseColor", new Color(0.62f, 0.47f, 0.24f)); m.SetFloat("_Metallic", 1f); m.SetFloat("_Smoothness", 0.62f); }
            else if (Plain.TryGetValue(b, out var q)) { m.SetColor("_BaseColor", q.c); m.SetFloat("_Metallic", q.m); m.SetFloat("_Smoothness", q.s); if (b.EndsWith("Glass")) { Glass(m); m.SetColor("_BaseColor", q.c); } if (b == "Lcd") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", q.c * 0.35f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; } }
            else if (b == "Ceramic") { m.SetColor("_BaseColor", new Color(0.80f, 0.78f, 0.73f)); m.SetFloat("_Smoothness", 0.72f); }
            else
            {
                var c = Tex(b + "_BaseColor", b.StartsWith("book") ? 512 : b == "Rug" ? 4096 : 2048, false, false, cut); if (c == null) log.AppendLine("SEM COR " + b); m.SetTexture("_BaseMap", c); m.SetTexture("_MainTex", c);
                var nm = Tex(shared + "_Normal", shared.StartsWith("book") ? 512 : 2048, true, true); if (nm) { m.SetTexture("_BumpMap", nm); m.EnableKeyword("_NORMALMAP"); }
                var s = Tex(shared + "_MS", 1024, false, true); if (s) { m.SetTexture("_MetallicGlossMap", s); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                var o = Tex(b + "_Occlusion", 1024, false, true); if (o) { m.SetTexture("_OcclusionMap", o); m.EnableKeyword("_OCCLUSIONMAP"); }
            }
            if (b == "Bulb") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.72f, 0.40f) * 5f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            if (b == "LampInside") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(1f, 0.68f, 0.38f) * 0.55f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            if (b == "Screen") { m.EnableKeyword("_EMISSION"); m.SetTexture("_EmissionMap", m.GetTexture("_BaseMap")); m.SetColor("_EmissionColor", Color.white * 1.1f); m.SetFloat("_Smoothness", 0.8f); }
            if (cut) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.SetFloat("_Cull", 0f); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = 2450; m.doubleSidedGI = true; m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_Smoothness", 0.35f); }
            if (b == "WoodDark") m.SetFloat("_Smoothness", 0.7f);
            EditorUtility.SetDirty(m); return m;
        }

        static void Glass(Material m)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_BlendModePreserveSpecular", 1f);
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
            m.SetColor("_BaseColor", new Color(0.72f, 0.80f, 0.78f, 0.06f)); m.SetFloat("_Smoothness", 0.96f); EditorUtility.SetDirty(m);
        }

        static void Run()
        {
            if (!AssetDatabase.IsValidFolder(Cafe + "CafeDecor_materials")) AssetDatabase.CreateFolder(Cafe.TrimEnd('/'), "CafeDecor_materials");
            AssetDatabase.ImportAsset(Cafe + "CafeDecor.fbx");
            // níveis de detalhe automáticos: de perto é a malha original; de longe (e na sombra) cai o número de triângulos
            foreach (var n in new[] { "Laptop", "CafeteriaShelf_Vertical", "CafeteriaCounter", "CafeteriaTable", "Sofa", "Blender", "FoodDisplay", "CafeteriaShelf_Horizontal", "CafeteriaShelf_VerticalSmall", "CafeteriaLamp", "CoffeeCup", "Cafe/TableProps", "Cafe/CafeDecor" })
                if (AssetImporter.GetAtPath($"Assets/_Project/Models/{n}.fbx") is ModelImporter mi && !mi.generateMeshLods) { mi.generateMeshLods = true; mi.SaveAndReimport(); log.AppendLine("níveis de detalhe: " + n); }
            var a = (ModelImporter)AssetImporter.GetAtPath(Cafe + "Tables.fbx"); var b = (ModelImporter)AssetImporter.GetAtPath(Cafe + "CafeDecor.fbx");
            b.globalScale = a.globalScale; b.useFileScale = a.useFileScale; b.useFileUnits = a.useFileUnits; b.bakeAxisConversion = a.bakeAxisConversion; b.importNormals = ModelImporterNormals.Import; b.importTangents = ModelImporterTangents.CalculateMikk;
            b.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; b.importAnimation = b.importCameras = b.importLights = false; b.generateSecondaryUV = true; b.SaveAndReimport();
            foreach (var id in b.GetExternalObjectMap().Keys.ToList()) b.RemoveRemap(id);
            foreach (var n in AssetDatabase.LoadAllAssetsAtPath(Cafe + "CafeDecor.fbx").OfType<GameObject>().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).SelectMany(r => r.sharedMaterials).Where(m => m).Select(m => m.name).Distinct().ToList()) b.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), n), Mat(n));
            b.SaveAndReimport();
            var ceil = CafePhotorealSetup.Wire(AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/CafeteriaCeiling.mat"), "Assets/_Project/Textures/CafeteriaCeiling/CafeteriaCeiling", "Photo", 4096, true); CafePhotorealSetup.Tile(ceil, 1f / 1.13f);
            AssetDatabase.SaveAssets();
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Cafe + "CafeDecor.fbx").GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name);
            foreach (var r in fbx.Values) { var bd = r.GetComponent<MeshFilter>().sharedMesh.bounds; log.AppendLine($"{r.name} centro {bd.center:F3} tam {bd.size:F3} lods {r.GetComponent<MeshFilter>().sharedMesh.lodCount} rot {r.transform.localEulerAngles:F0} esc {r.transform.localScale:F2} [{string.Join("+", r.sharedMaterials.Select(m => m.name))}]"); }

            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            foreach (var o in sc.GetRootGameObjects().Where(o => o.name == "CafeDecor").ToList()) Object.DestroyImmediate(o);
            var root = new GameObject("CafeDecor").transform;
            Transform Put(string n, Vector3 p, Quaternion q, Transform parent = null) { var src = fbx[n]; var g = new GameObject(n); g.transform.SetParent(parent ? parent : root, false); g.transform.SetPositionAndRotation(p, q); g.AddComponent<MeshFilter>().sharedMesh = src.GetComponent<MeshFilter>().sharedMesh; g.AddComponent<MeshRenderer>().sharedMaterials = src.sharedMaterials; return g.transform; }
            var all = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            Transform F(string n) => all.First(t => t.name == n);

            Put("CafeWindow", new Vector3(212.298f, 1.325f, 94.373f), Quaternion.LookRotation(Vector3.right));
            Put("CafeCrown", new Vector3((212.298f + 219.623f) / 2f, 2.885f, (90.456f + 101.459f) / 2f), Quaternion.identity);
            var rug = F("CafeteriaRug"); Put("CafeRug", new Vector3(rug.GetComponent<Renderer>() ? 215.60f : rug.position.x, 0.1145f, 99.06f), Quaternion.Euler(0, 25f, 0)); rug.gameObject.SetActive(false);
            var win = F("Window").GetComponent<MeshRenderer>(); win.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Mats + "CafeGlass.mat"); win.shadowCastingMode = ShadowCastingMode.Off;
            // cortina e varão saem 7 e 11 cm da parede para dar lugar à guarnição e ao peitoril
            foreach (var t in all.Where(t => t.name == "Curtain01")) { var p = t.position; t.position = new Vector3(212.427f, p.y, p.z); }
            { var t = F("Curtain_P"); var p = t.position; t.position = new Vector3(212.420f, p.y, p.z); }
            // porta: folha nova no pivô da antiga (o vão, a guarnição e o colisor ficam)
            var door = F("Door"); foreach (var t in all.Where(t => t.name.StartsWith("SimpleDoor_MainDoor"))) t.gameObject.SetActive(false);
            foreach (var t in all.Where(t => t && t.name == "CafeDoorLeaf").ToList()) Object.DestroyImmediate(t.gameObject);
            var piv = F("SimpleDoor_MainDoor_LOD0"); Put("CafeDoorLeaf", piv.position, piv.rotation);

            { var c = F("Light_Inner_02"); var p = c.position; c.position = new Vector3(p.x, 2.50f, p.z); }     // mais alto: o pendente não tapa o letreiro
            // pendentes no lugar dos globos (o globo era uma peça só, sem vidro nem lâmpada separados)
            foreach (var l in all.Where(t => t && t.name.StartsWith("Light_Inner_0") && t.name.Length == 14).ToList()) { var c = Put("CafePendant", l.position, Quaternion.identity).GetComponent<MeshRenderer>(); c.shadowCastingMode = ShadowCastingMode.Off; c.transform.localScale = new Vector3(1f, (2.885f - l.position.y) / 0.518f, 1f); }
            foreach (var t in all.Where(t => t && t.name == "CafeteriaLamp")) if (t.TryGetComponent<MeshRenderer>(out var lr)) lr.enabled = false;

            foreach (var n in new[] { "HangingPlant", "FloorPlant", "CoatRack", "WallShelf", "CarrotCake", "CupStack", "EspressoMachine", "Grinder", "PosTerminal", "TipCan", "NapkinBox", "MilkPitcher", "PaoDeQueijo" })
                foreach (var t in all.Where(t => t && t.name == n && t.parent && t.parent.parent && t.parent.parent.name == "CafeteriaFinish"))
                { t.GetComponent<MeshFilter>().sharedMesh = fbx[n].GetComponent<MeshFilter>().sharedMesh; t.GetComponent<MeshRenderer>().sharedMaterials = fbx[n].sharedMaterials; if (n == "FloorPlant") { if (t.TryGetComponent<CapsuleCollider>(out var c)) c.radius = 0.29f; t.position = new Vector3(213.02f, t.position.y, 100.92f); } EditorUtility.SetDirty(t.gameObject); log.AppendLine($"trocado {n} em {t.position:F2} limites {t.GetComponent<Renderer>().bounds.min:F2}..{t.GetComponent<Renderer>().bounds.max:F2}"); }
            foreach (Transform t in root) log.AppendLine($"novo {t.name} limites {t.GetComponent<Renderer>().bounds.min:F2}..{t.GetComponent<Renderer>().bounds.max:F2}");
            EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine("cena salva");
        }
    }
}
