using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo, realismo (2026-12-23): revestimentos de fotos escaneadas (Blender/nightmare_photoreal.py), relevo do corredor
    /// (Blender/build_nightmare_arch.py: pilares, vigas, canos, luminária de dois tubos, entulho, móveis), poças e escorridos,
    /// luminárias com SOMBRA (spot + claridade no teto), penumbra neutra, suavização de bordas e foco do sonho mais aberto.
    /// Cria NightmareFinish/Realism; idempotente. Ordem: NightmareFinishSetup → NightmareVolumetricFogSetup → este.
    /// Marcador Temp/NightmareRealismSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareRealismSetup
    {
        const string Marker = "Temp/NightmareRealismSetup.pending", ScenePath = "Assets/Scenes/Nightmare.unity", Dir = "Assets/_Project/Models/Nightmare/", Fbx = Dir + "NightmareArch.fbx",
            Tx = "Assets/_Project/Textures/Nightmare/", Mats = Dir + "NightmareArch_materials/", Meshes = "Assets/_Project/Models/Generated/Nightmare/", Blur = "Assets/_Project/Settings/NightmareBlurryVision.asset";
        // foco do sonho: era 0 → 1,6 m (tudo borrado além de um braço). Vinheta era 0,55 e aberração 0,35.
        const float DofStart = 5f, DofEnd = 26f, DofRadius = 0.7f, Vig = 0.42f, Aberration = 0.12f;
        const float LampK = 9f, LampRange = 17f, FillK = 0.34f, Scatter = 0.6f;   // Scatter: claridade da névoa em volta da lâmpada (era 1,6: virava uma bola branca)
        internal const float LampPower = LampK;
        static StringBuilder log; static System.Random rng;
        static float R(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        static NightmareRealismSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker); Menu(); File.WriteAllText("Temp/NightmareRealismSetup.txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Nightmare - Realismo (materiais, relevo e luz)")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        static readonly Dictionary<string, (Color c, float m, float s)> Plain = new Dictionary<string, (Color, float, float)>
        {
            ["NmEnamel"] = (new Color(0.62f, 0.63f, 0.60f), 0f, 0.5f), ["NmBlack"] = (new Color(0.10f, 0.10f, 0.105f), 0f, 0.45f), ["NmSteel"] = (new Color(0.55f, 0.55f, 0.56f), 1f, 0.55f), ["NmRed"] = (new Color(0.42f, 0.08f, 0.06f), 0f, 0.4f),
            ["NmCopper"] = (new Color(0.80f, 0.45f, 0.28f), 1f, 0.6f), ["NmRubble"] = (new Color(0.52f, 0.49f, 0.44f), 0f, 0.06f), ["NmRust"] = (new Color(0.30f, 0.17f, 0.11f), 0.3f, 0.22f), ["NmTube"] = (new Color(0.75f, 0.77f, 0.78f), 0f, 0.7f),
        };
        const string Hd = Tx + "HD/";
        /// <summary>Mapas 4K (nightmare_hd_textures.py). Reboco e petróleo dividem o relevo; o que era cor lisa ganha foto.</summary>
        static readonly Dictionary<string, (string color, string normal, string height)> Hi = new Dictionary<string, (string, string, string)>
        {
            ["NmPlaster"] = ("NhPlaster", "NhWall", "NhWall"), ["NmPetrol"] = ("NhPetrol", "NhWall", "NhWall"), ["NmPlasterPeel"] = ("NhPlasterPeel", "NhPeel", "NhPeel"), ["NmPetrolPeel"] = ("NhPetrolPeel", "NhPeel", "NhPeel"), ["NmFloor"] = ("NhFloor", "NhFloor", "NhFloor"), ["NmFloorDirty"] = ("NhFloorDirty", "NhFloor", "NhFloor"),
        };
        /// <summary>Material simples → foto (tinge a foto com a cor; repetições por metro).</summary>
        internal static readonly Dictionary<string, (string tex, Color tint, float tile)> Photo = new Dictionary<string, (string, Color, float)>
        {
            ["NmEnamel"] = ("NhEnamel", new Color(0.95f, 0.95f, 0.92f), 1f), ["NmBlack"] = ("NhBlack", Color.white, 2f), ["NmSteel"] = ("NhSteel", Color.white, 2f), ["NmRed"] = ("NhRed", Color.white, 1.5f), ["NmCopper"] = ("NhSteel", new Color(0.95f, 0.52f, 0.32f), 3f), ["NmRubble"] = ("NhRubble", new Color(0.66f, 0.64f, 0.60f), 1.2f), ["NmRust"] = ("NhRust", Color.white, 1.3f), ["NmGilt"] = ("NhGilt", Color.white, 1.6f), ["NmDoor"] = ("NhDoor", Color.white, 1f), ["NmFrame"] = ("NhFrame", Color.white, 1f), ["NmBrass"] = ("NhBrass", Color.white, 2f),
        };
        internal static Texture2D THd(string n, int max, bool normal, bool linear) { foreach (var e in new[] { ".jpg", ".png" }) if (File.Exists(Hd + n + e)) return CafeRealismSetup.Import(Hd + n + e, max, normal, linear, true); log?.AppendLine("SEM HD " + n); return null; }
        /// <summary>A mesma tinta com relevo em polígonos (TheDelivery/LitTess), para paredes, piso e teto em grade.</summary>
        internal static Material TessMat(string n)
        {
            var src = Mat(n); string p = Mats + n + "Tess.mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, p); }
            var sh = Shader.Find("TheDelivery/LitTess"); if (!sh) throw new System.Exception("falta o shader LitTess"); m.shader = src.shader; m.CopyPropertiesFromMaterial(src); m.shader = sh; m.SetTexture("_ParallaxMap", THd(Hi[n].height + "_Height", 2048, false, true)); m.SetFloat("_Parallax", n.StartsWith("NmFloor") ? 0.0055f : n.EndsWith("Peel") ? 0.012f : 0.010f); EditorUtility.SetDirty(m); return m;
        }
        internal static Texture2D T(string n, int max, bool normal, bool linear)
        {
            foreach (var p in new[] { Tx + n + ".png", Dir + "NightmareArch_textures/" + n + ".png", Dir + "NightmareArch_textures/" + n + ".jpg" }) if (File.Exists(p)) return CafeRealismSetup.Import(p, max, normal, linear, true);
            return null;
        }
        internal static Material Mat(string n)
        {
            var m = CafePhotorealSetup.Create(Mats + n + ".mat", Shader.Find("Universal Render Pipeline/Lit")); m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f);
            // corredor escuro e fechado: o reflexo do céu da cena não pode acender o piso molhado; quem brilha são as luminárias
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (Photo.TryGetValue(n, out var f)) { var fc = THd(f.tex + "_BaseColor", 2048, false, false); m.SetTexture("_BaseMap", fc); m.SetTexture("_MainTex", fc); m.SetTexture("_BumpMap", THd(f.tex + "_Normal", 2048, true, true)); m.SetFloat("_BumpScale", n == "NmRubble" ? 0.55f : 1f); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", THd(f.tex + "_MS", 1024, false, true)); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetColor("_BaseColor", f.tint); }
            else if (Plain.TryGetValue(n, out var q)) { m.SetColor("_BaseColor", q.c); m.SetFloat("_Metallic", q.m); m.SetFloat("_Smoothness", q.s); }
            else if (n == "NmWood")
            {
                const string W = "Assets/_Project/Models/Cafe/CafeDecor_textures/WoodDark_"; m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(W + "BaseColor.png")); m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(W + "Normal.png")); m.EnableKeyword("_NORMALMAP");
                m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(W + "MS.png")); m.SetFloat("_Smoothness", 0.8f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetColor("_BaseColor", new Color(0.8f, 0.78f, 0.76f));
            }
            else
            {
                bool hd = Hi.TryGetValue(n, out var hi); var c = hd ? THd(hi.color + "_BaseColor", 4096, false, false) : T(n + "_BaseColor", n.StartsWith("Nm_") ? 4096 : 2048, false, false); if (!c) log.AppendLine("SEM COR " + n); m.SetTexture("_BaseMap", c); m.SetTexture("_MainTex", c);
                var nm = hd ? THd(hi.normal + "_Normal", 4096, true, true) : T(n + "_Normal", n.StartsWith("Nm_") ? 4096 : 2048, true, true); if (nm) { m.SetTexture("_BumpMap", nm); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP"); }
                var s = T(n + "_MS", 2048, false, true); if (s) { m.SetTexture("_MetallicGlossMap", s); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                var o = T(n + "_Occlusion", 1024, false, true); if (o) { m.SetTexture("_OcclusionMap", o); m.EnableKeyword("_OCCLUSIONMAP"); }
            }
            float tile = n switch { "NmPlaster" => 1f, "NmPlasterPeel" => 2f / 1.8f, "NmPetrol" => 0.6f, "NmPetrolPeel" => 1.2f / 1.8f, "NmFloor" => 0.5f, "NmFloorDirty" => 0.5f, "NmWood" => 0.55f, "NmPipe" => 0.8f, _ => Photo.TryGetValue(n, out var ft) ? ft.tile : 1f }; m.SetTextureScale("_BaseMap", Vector2.one * tile);
            if (n.StartsWith("NmPl") || n.StartsWith("NmPet") || n.StartsWith("NmFloor"))
            {
                var mc = T(n.StartsWith("NmFloor") ? "NmFloor_Macro" : "NmWall_Macro", 1024, false, true); m.SetTexture("_DetailAlbedoMap", mc); m.SetTextureScale("_DetailAlbedoMap", Vector2.one * (n.StartsWith("NmFloor") ? 0.17f : n.StartsWith("NmPl") ? 0.31f : 0.19f)); m.SetFloat("_DetailAlbedoMapScale", 1f); m.EnableKeyword("_DETAIL_MULX2");
            }
            if (n.StartsWith("NmPuddle") || n.StartsWith("NmDrip"))
            {
                m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_BlendModePreserveSpecular", 1f);
                m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000 - 200; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON");
                /* sem brilho preservado: sob luz forte (o luar da beira) o plano inteiro da poça refletia, como um quadrado */ m.SetFloat("_BlendModePreserveSpecular", 0f); m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetFloat("_SrcBlend", 5f);
            }
            if (n == "NmTube") { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", new Color(0.82f, 0.92f, 1f) * 7f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
            EditorUtility.SetDirty(m); return m;
        }
        internal static Mesh Quad(string name, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector2 uv0, Vector2 uv1)      // a,b,c,d em volta; u de a→d, v de a→b
        {
            var m = new Mesh { name = name, vertices = new[] { a, b, c, d }, uv = new[] { uv0, new Vector2(uv0.x, uv1.y), uv1, new Vector2(uv1.x, uv0.y) }, triangles = new[] { 0, 1, 2, 0, 2, 3 } }; m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            string p = Meshes + name + ".asset"; var ex = AssetDatabase.LoadAssetAtPath<Mesh>(p); if (ex) { ex.Clear(); EditorUtility.CopySerialized(m, ex); EditorUtility.SetDirty(ex); return ex; } AssetDatabase.CreateAsset(m, p); return m;
        }

        static void Run()
        {
            rng = new System.Random(2312); AssetDatabase.Refresh(); Directory.CreateDirectory(Mats); AssetDatabase.Refresh();
            var a = (ModelImporter)AssetImporter.GetAtPath("Assets/_Project/Models/Cafe/CafeDecor.fbx"); var b = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (!b.generateMeshLods) { b.globalScale = a.globalScale; b.useFileScale = a.useFileScale; b.useFileUnits = a.useFileUnits; b.bakeAxisConversion = a.bakeAxisConversion; b.importNormals = ModelImporterNormals.Import; b.importTangents = ModelImporterTangents.CalculateMikk; b.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; b.importAnimation = b.importCameras = b.importLights = false; b.generateMeshLods = true; b.SaveAndReimport(); }
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name); var mats = fbx.Values.SelectMany(r => r.sharedMaterials).Select(m => m.name).Concat(new[] { "NmPlaster", "NmPlasterPeel", "NmPetrol", "NmPetrolPeel", "NmFloor", "NmFloorDirty", "NmPuddle0", "NmPuddle1", "NmPuddle2", "NmDrip0", "NmDrip1", "NmDrip2" }).Distinct().ToDictionary(n => n, Mat);
            AssetDatabase.SaveAssets();
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            var fin = sc.GetRootGameObjects().First(o => o.name == "NightmareFinish").transform; var old = fin.Find("Realism"); if (old) Object.DestroyImmediate(old.gameObject);
            var root = new GameObject("Realism").transform; root.SetParent(fin, false); int layer = fin.Find("Surfaces").GetChild(0).gameObject.layer;

            var fl = fin.Find("Surfaces/Floor_Clean").GetComponent<Renderer>().bounds; var fd = fin.Find("Surfaces/Floor_Dirty").GetComponent<Renderer>().bounds; var ce = fin.Find("Surfaces/Ceiling").GetComponent<Renderer>().bounds;
            float X0 = fl.min.x, X1 = fl.max.x, FY = fl.max.y, CY = ce.min.y, ZE = fl.max.z, ZA = fd.min.z, XC = (X0 + X1) / 2f, Len = ZE - ZA, H = CY - FY; float Z(float d) => ZE - d; log.AppendLine($"corredor x {X0:F2}..{X1:F2}, pé-direito {H:F2}, {Len:F0} m");
            Vector3 N(int s) => s < 0 ? Vector3.right : Vector3.left; Vector3 W(int s, float d, float y, float gap = 0f) => new Vector3(s < 0 ? X0 : X1, FY + y, Z(d)) + N(s) * gap; Quaternion Q(int s) => Quaternion.LookRotation(N(s));
            GameObject Go(string name, Mesh m, Material[] ms, Vector3 p, Quaternion q, Transform par, bool shadow) { var g = new GameObject(name); g.transform.SetParent(par, false); g.transform.SetPositionAndRotation(p, q); g.layer = layer; g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic); return g; }
            GameObject Put(string n, Vector3 p, Quaternion q, Transform par, bool shadow = true) { var s = fbx[n]; return Go(n, s.GetComponent<MeshFilter>().sharedMesh, s.sharedMaterials.Select(m => mats[m.name]).ToArray(), p, q, par, shadow); }
            Transform G(string n) { var t = new GameObject(n).transform; t.SetParent(root, false); return t; }

            // ---------------- revestimentos: limpo até 50 m, descascado dali em diante
            var su = G("Surfaces");
            foreach (Transform t in fin.Find("Surfaces")) { var r = t.GetComponent<MeshRenderer>(); if (t.name.StartsWith("Wainscot_") || t.name.StartsWith("Paint_")) r.enabled = t.name.EndsWith("_End"); if (t.name == "Floor_Clean") r.sharedMaterial = mats["NmFloor"]; if (t.name == "Floor_Dirty") r.sharedMaterial = mats["NmFloorDirty"]; if (t.name == "Ceiling") r.sharedMaterial = mats["NmPlasterPeel"]; if (t.name == "Paint_End") r.sharedMaterial = mats["NmPlaster"]; if (t.name == "Wainscot_End") r.sharedMaterial = mats["NmPetrol"]; if (t.name.StartsWith("Baseboard") || t.name.StartsWith("ChairRail")) r.sharedMaterial = mats["NmWood"]; }
            foreach (int s in new[] { -1, 1 }) foreach (var (n, d0, d1, up, lo) in new[] { ("A", 0f, 50f, "NmPlaster", "NmPetrol"), ("B", 50f, Len, "NmPlasterPeel", "NmPetrolPeel") }) foreach (var (part, y0, y1, div, mt) in new[] { ("Low", 0f, 1.2f, 1.2f, lo), ("Up", 1.2f, H, 2f, up) })
            {
                float g = 0.004f, da = s < 0 ? d0 : d1, db = s < 0 ? d1 : d0;     // olhando para a parede, u cresce para a direita
                // face para dentro: ordem horária vista do corredor
                var A = W(s, da, y0, g); var B = W(s, da, y1, g); var C = W(s, db, y1, g); var D = W(s, db, y0, g); if (Vector3.Dot(Vector3.Cross(B - A, C - A), N(s)) < 0) (A, B, C, D) = (D, C, B, A);
                float L = d1 - d0; Go($"Wall_{(s < 0 ? "L" : "R")}{n}_{part}", Quad($"NR_{(s < 0 ? "L" : "R")}{n}{part}", A, B, C, D, new Vector2(s * 0.37f, 0f), new Vector2(s * 0.37f + L / div, (y1 - y0) / div)), new[] { mats[mt] }, Vector3.zero, Quaternion.identity, su, false);
            }

            // ---------------- o que já está na parede (portas, cartazes, quadros...): nada novo por cima
            var busy = new List<(int s, float a, float b, bool door)>();
            foreach (Transform grp in fin) { if (grp == root || grp.name == "Surfaces" || grp.name == "Lights") continue; foreach (Transform t in grp) { var rs = t.GetComponentsInChildren<Renderer>(); if (rs.Length == 0) continue; var bd = rs[0].bounds; foreach (var r in rs) bd.Encapsulate(r.bounds); if (bd.center.y < FY + 0.2f || bd.center.z < ZA) continue; busy.Add((bd.center.x < XC ? -1 : 1, ZE - bd.max.z, ZE - bd.min.z, grp.name == "Doors")); } }
            bool Free(int s, float d, float half) => !busy.Any(x => x.s == s && x.a < d + half && x.b > d - half); void Take(int s, float d, float half) => busy.Add((s, d - half, d + half, false));

            // ---------------- pilares e vigas (~10 m), fora da beira (a câmera do agarrão)
            var rel = G("Relief"); int nb = 0; var beams = new List<float>();
            for (float d0 = 10f; d0 < Len - 32f; d0 += 10f)
            {
                float best = -1f; for (float o = 0f; o < 3.6f && best < 0f; o += 0.2f) foreach (float d in new[] { d0 + o, d0 - o }) if (Free(-1, d, 0.36f) && Free(1, d, 0.36f)) { best = d; break; }
                if (best < 0f) { log.AppendLine($"viga {d0:F0} m sem lugar"); continue; }
                string v = best < 50f ? "A" : "B"; Put("NmBeam" + v, new Vector3(XC, CY + 0.004f, Z(best)), Quaternion.identity, rel); foreach (int s in new[] { -1, 1 }) { Put("NmPilaster" + v, W(s, best, 0f), Q(s), rel); Take(s, best, 0.28f); } beams.Add(best); nb++;
            }
            // canos no alto da parede direita; descidas com registro na esquerda; grelhas; cabos soltos
            for (float d = 5f; d < Len - 20f; d += 10f) Put("NmPipes", W(1, d, H - 0.62f), Q(1), rel);
            int nr = 0, nv = 0, nc = 0; for (float d0 = 17f; d0 < Len - 40f; d0 += 47f) for (float o = 0; o < 5f; o += 0.25f) if (Free(-1, d0 + o, 0.2f)) { Put("NmRiser", W(-1, d0 + o, 0f), Q(-1), rel); Take(-1, d0 + o, 0.2f); nr++; break; }
            for (float d0 = 28f; d0 < Len - 30f; d0 += 31f) { int s = nv % 2 == 0 ? 1 : -1; for (float o = 0; o < 5f; o += 0.25f) if (beams.All(q => Mathf.Abs(q - d0 - o) > 0.7f)) { Put("NmVent", W(s, d0 + o, s > 0 ? 3.55f : 4.1f), Q(s), rel); nv++; break; } }
            for (float d0 = 112f; d0 < Len - 40f; d0 += d0 < 300f ? 53f : 24f) { Put("NmCables", new Vector3(XC, CY, Z(d0 + R(-1.5f, 1.5f))), Quaternion.Euler(0, R(-22f, 22f), 0), rel); nc++; }
            // entulho e sujeira do chão
            var gr = G("Ground"); int ne = 0; for (float d = 66f; d < Len - 2f; d += d < 300f ? 17f : 7.5f) { int s = R(0, 1) < 0.5f ? -1 : 1; Put("NmRubble" + "ABC"[ne % 3], W(s, d + R(-2f, 2f), 0.004f, 0.02f), Q(s), gr); ne++; }
            var flat = Quad("NR_Flat", new Vector3(-0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f), new Vector3(0.5f, 0, -0.5f), Vector2.zero, Vector2.one); int np = 0;
            for (float d = 21f; d < Len - 3f; d += d < 70f ? 13f : R(6f, 11f)) { float w = R(1.3f, 2.6f); var g = Go("Puddle", flat, new[] { mats["NmPuddle" + np % 3] }, new Vector3(XC + R(-0.55f, 0.55f), FY + 0.006f, Z(d)), Quaternion.Euler(0, R(0, 4) < 2 ? 0 : 180, 0), gr, false); g.transform.localScale = new Vector3(w, 1f, w * R(1.0f, 1.9f)); np++; }
            var wallQ = Quad("NR_Drip", new Vector3(0.5f, -1f, 0), new Vector3(0.5f, 0f, 0), new Vector3(-0.5f, 0f, 0), new Vector3(-0.5f, -1f, 0), Vector2.zero, Vector2.one); int nd = 0;     // frente +Z
            for (float d = 31f; d < Len - 4f; d += d < 70f ? 12f : R(4f, 7f)) { int s = nd % 2 == 0 ? 1 : -1; bool under = R(0, 1) < 0.35f; float top = under ? 1.17f : s > 0 ? H - 0.95f : H - 0.02f; var g = Go("Drip", wallQ, new[] { mats["NmDrip" + nd % 3] }, W(s, d, top, 0.0055f + 0.0003f * (nd % 4)), Q(s), gr, false); g.transform.localScale = new Vector3(R(1.1f, 2.2f) * (R(0, 1) < 0.5f ? 1 : 1), under ? 1.1f : R(1.6f, 3.0f), 1f); nd++; }
            // móveis largados: só ANTES do trecho da fuga (rosnado a 75 m), com colisor
            var fur = G("Furniture"); void Fur(string n, int s, float d, float gap, float yaw) { for (float o = 0; o < 4f; o += 0.25f) foreach (float dd in new[] { d + o, d - o }) if (Free(s, dd, 0.62f)) { var g = Put(n, W(s, dd, 0.004f, gap), Q(s) * Quaternion.Euler(0, yaw, 0), fur); g.AddComponent<BoxCollider>(); Take(s, dd, 0.62f); log.AppendLine($"{n} a {dd:F1} m, {g.GetComponent<Renderer>().bounds.size:F2}"); return; } log.AppendLine("sem lugar: " + n); }
            Fur("Nm_painted_wooden_bench", 1, 11f, 0.03f, 0f); Fur("Nm_painted_wooden_cabinet_02", -1, 30f, 0.02f, 0f); Fur("Nm_painted_wooden_chair_02", 1, 44f, 0.45f, 24f); Fur("Nm_painted_wooden_chair_02", -1, 55f, 0.42f, 197f);
            log.AppendLine($"{nb} vigas, {nr} descidas, {nv} grelhas, {nc} cabos, {ne} entulhos, {np} poças, {nd} escorridos");

            // ---------------- luminárias: corpo novo, dois tubos; as sem luz ficam APAGADAS (antes brilhavam sem iluminar nada)
            var tubes = fbx["NmTubes"].GetComponent<MeshFilter>().sharedMesh; int nl = 0, off = 0;
            foreach (Transform fx in fin.Find("Lights"))
            {
                foreach (var n in new[] { "Body" }) { var o = fx.Find(n); if (o) Object.DestroyImmediate(o.gameObject); }
                fx.GetComponent<MeshFilter>().sharedMesh = tubes; var tr = fx.GetComponent<MeshRenderer>(); tr.sharedMaterials = new[] { mats["NmTube"] }; tr.shadowCastingMode = ShadowCastingMode.Off;
                var body = Put("NmFixture", fx.position, fx.rotation, fx, false); body.name = "Body"; GameObjectUtility.SetStaticEditorFlags(body, 0);
                var l = fx.GetComponentsInChildren<Light>(true).FirstOrDefault(x => !x.name.StartsWith("Fill_")); var gl = fx.GetComponent<FixtureGlow>(); if (l == null) { gl.Configure(null, true); off++; EditorUtility.SetDirty(gl); continue; }
                l.type = LightType.Spot; l.transform.SetPositionAndRotation(new Vector3(fx.position.x, fx.position.y - 2.15f, fx.position.z), Quaternion.Euler(90f, 0f, 0f)); l.spotAngle = 162f; l.innerSpotAngle = 120f; l.intensity = LampK; l.range = LampRange; l.shadows = LightShadows.Soft; l.shadowStrength = 1f; l.shadowNearPlane = 0.12f; l.shapeRadius = 0.08f; l.lightmapBakeType = LightmapBakeType.Realtime; EditorUtility.SetDirty(l);
                var so = new SerializedObject(l.GetUniversalAdditionalLightData()); foreach (var (p, v) in new[] { ("m_AdditionalLightsShadowResolutionTier", 2), ("m_SoftShadowQuality", 1) }) { var q = so.FindProperty(p); if (q != null) q.intValue = v; } so.ApplyModifiedPropertiesWithoutUndo();
                var ft = fx.GetComponentsInChildren<Light>(true).FirstOrDefault(x => x.name.StartsWith("Fill_")); if (ft) Object.DestroyImmediate(ft.gameObject);
                var f = new GameObject("Fill_" + l.name).AddComponent<Light>(); f.transform.SetParent(fx, false); f.transform.position = fx.position + Vector3.down * 1.75f; f.type = LightType.Point; f.range = 9f; f.intensity = LampK * FillK; f.color = l.color; f.shadows = LightShadows.None; f.renderMode = LightRenderMode.Auto;
                var cl = l.GetComponent<CorridorLamp>(); if (!cl) cl = l.gameObject.AddComponent<CorridorLamp>(); cl.Configure(f, FillK); { var cs = new SerializedObject(cl); cs.FindProperty("shadowDistance").floatValue = 26f; cs.ApplyModifiedPropertiesWithoutUndo(); } foreach (var x in new[] { l, f }) { var u = x.GetUniversalAdditionalLightData(); u.renderingLayers = 3u; EditorUtility.SetDirty(u); EditorUtility.SetDirty(x); }
                var va = l.GetComponent("VolumetricAdditionalLight"); if (va) { var vs = new SerializedObject(va); vs.FindProperty("scattering").floatValue = Scatter; vs.FindProperty("radius").floatValue = 0.6f; vs.ApplyModifiedPropertiesWithoutUndo(); } EditorUtility.SetDirty(cl); nl++;
            }
            log.AppendLine($"{nl} luminárias com sombra, {off} apagadas");

            // portas, quadros e cartazes: cópia do material sem o reflexo do céu (azulava as portas no mundo vermelho); o original é dos Atos 3/4
            foreach (var r in fin.GetComponentsInChildren<MeshRenderer>(true)) { var ms = r.sharedMaterials; bool ch = false; for (int i = 0; i < ms.Length; i++) { var m0 = ms[i]; if (!m0 || m0.name.StartsWith("Nm") || !m0.HasProperty("_EnvironmentReflections")) continue; string p = Mats + "NmCopy_" + m0.name + ".mat"; var c = AssetDatabase.LoadAssetAtPath<Material>(p); if (!c) { c = new Material(m0); AssetDatabase.CreateAsset(c, p); } c.SetFloat("_EnvironmentReflections", 0f); c.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); ms[i] = c; ch = true; } if (ch) { r.sharedMaterials = ms; EditorUtility.SetDirty(r); } }
            foreach (var pf in sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BKPureNature.PureVolumetricFog>(true)).Where(p => p.name == "RasteiraPure")) { var ps = new SerializedObject(pf); var gh = ps.FindProperty("groundFogHeight"); log.AppendLine($"rasteira: altura {gh.floatValue} → {NightmareVolumetricFogSetup.CreepHeight} m"); gh.floatValue = NightmareVolumetricFogSetup.CreepHeight; ps.FindProperty("noiseTextureResolution").intValue = NightmareVolumetricFogSetup.CreepNoise; ps.ApplyModifiedPropertiesWithoutUndo(); }
            var amb = new SerializedObject(fin.GetComponent<NightmareCorridorAmbient>()); amb.FindProperty("useCorridorColor").boolValue = true; amb.FindProperty("shutMoonOut").boolValue = true; amb.FindProperty("corridorColor").colorValue = new Color(0.065f, 0.08f, 0.105f); amb.ApplyModifiedPropertiesWithoutUndo();
            foreach (var c in sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true))) { var d = c.GetUniversalAdditionalCameraData(); d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; d.antialiasingQuality = AntialiasingQuality.High; EditorUtility.SetDirty(d); PrefabUtility.RecordPrefabInstancePropertyModifications(d); }
            // passos da névoa: 112 → 72 (é o item mais caro da cena; a diferença some no desfoque dela)
            var fp = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Settings/NightmareFog/NightmareVolumetricFog.asset").First(o => o.name == "VolumetricFog"); { var fs = new SerializedObject(fp); fs.FindProperty("maxSteps.m_Value").intValue = 72; fs.ApplyModifiedPropertiesWithoutUndo(); }
            var prof = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Blur); if (prof.TryGet(out DepthOfField dof)) { log.AppendLine($"foco era {dof.gaussianStart.value}→{dof.gaussianEnd.value}"); dof.gaussianStart.Override(DofStart); dof.gaussianEnd.Override(DofEnd); dof.gaussianMaxRadius.Override(DofRadius); EditorUtility.SetDirty(dof); }
            if (prof.TryGet(out Vignette vg)) { vg.intensity.Override(Vig); EditorUtility.SetDirty(vg); } if (prof.TryGet(out ChromaticAberration ca)) { ca.intensity.Override(Aberration); EditorUtility.SetDirty(ca); } EditorUtility.SetDirty(prof);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine("cena salva");
        }
    }
}
