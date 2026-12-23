using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo, abertura no elevador (2026-12-23): abre o vão na parede do fundo do spawn, monta a cabine (Blender/build_nightmare_elevator.py) atrás
    /// dela e liga o beat Elevator do NightmareDirector (startBeat). Raiz própria "NightmareElevator"; idempotente.
    /// Ordem: NightmareFinishSetup → NightmareVolumetricFogSetup → NightmareRealismSetup → este (o de realismo reacende a parede inteira do fundo).
    /// Marcador Temp/NightmareElevatorSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareElevatorSetup
    {
        const string Marker = "Temp/NightmareElevatorSetup.pending", ScenePath = "Assets/Scenes/Nightmare.unity", Dir = "Assets/_Project/Models/Nightmare/", Fbx = Dir + "NightmareElevator.fbx", Mats = Dir + "NightmareElevator_materials/", Sfx = "Assets/_Project/SoundEffects/";
        const float DoorW = 1.10f, DoorH = 2.10f, CabX = 0.95f, CabY0 = 0.23f, CabY1 = 2.05f, CabH = 2.42f;     // iguais às do script do Blender
        static StringBuilder log;
        static NightmareElevatorSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return; File.Delete(Marker); Menu(); File.WriteAllText("Temp/NightmareElevatorSetup.txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Nightmare - Elevador (abertura)")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        static readonly HashSet<string> Grimed = new HashSet<string> { "NmElSteel", "NmElSteelOut", "NmElWood", "NmElLam", "NmElFloor", "NmElBlack", "NmElButton", "NmElPlate", "NmElPaper", "NmElInk", "NmElAlarm" };
        static readonly HashSet<string> HasGrimeUv = new HashSet<string> { "ElFrame", "ElLandP", "ElLandN", "ElCabP", "ElCabN", "ElCabin", "ElPanel" };
        static Material Mat(string n)
        {
            // "Plain": a mesma superfície em peças sem a UV2 do mapa de desgaste (alçapão, cacos, casca)
            bool plain = n.EndsWith("Plain"); string file = n; if (plain) n = n.Substring(0, n.Length - 5);
            var m = CafePhotorealSetup.Create(Mats + file + ".mat", Shader.Find(Grimed.Contains(n) ? "TheDelivery/LitGrime" : "Universal Render Pipeline/Lit"));
            if (Grimed.Contains(n))
            {
                m.SetTexture("_GrimeMap", plain ? null : NightmareRealismSetup.T("NmElGrime", 4096, false, true)); bool metal = n.StartsWith("NmElSteel");
                m.SetColor("_DirtColor", metal ? new Color(0.24f, 0.21f, 0.16f, 0.62f) : n == "NmElFloor" ? new Color(0.30f, 0.27f, 0.22f) : new Color(0.23f, 0.18f, 0.12f)); m.SetColor("_WearColor", metal ? new Color(0.80f, 0.80f, 0.78f, 0.80f) : n == "NmElWood" ? new Color(0.62f, 0.50f, 0.36f, 0.45f) : n == "NmElFloor" ? new Color(0.36f, 0.35f, 0.33f, 0.55f) : new Color(0.60f, 0.56f, 0.46f, 0.4f));
                m.SetVector("_GrimeAmount", n == "NmElFloor" ? new Vector4(0.75f, 0.8f, 0.5f, 0.6f) : metal ? new Vector4(0.45f, 0.9f, 0.9f, 0.4f) : new Vector4(1.25f, 0.9f, 1.6f, 0.7f));
            }
            m.SetColor("_BaseColor", Color.white); m.SetFloat("_Metallic", 0f); m.SetFloat("_Smoothness", 0.4f);
            void Tex(string k = null) { k ??= n; var c = NightmareRealismSetup.T(k + "_BaseColor", 2048, false, false); m.SetTexture("_BaseMap", c); m.SetTexture("_MainTex", c); if (!c) log.AppendLine("SEM COR " + n); var nm = NightmareRealismSetup.T(k + "_Normal", 2048, true, true); if (nm) { m.SetTexture("_BumpMap", nm); m.EnableKeyword("_NORMALMAP"); } var s = NightmareRealismSetup.T(k + "_MS", 1024, false, true); if (s) { m.SetTexture("_MetallicGlossMap", s); m.SetFloat("_Smoothness", 1f); m.EnableKeyword("_METALLICSPECGLOSSMAP"); } }
            void Glow(Color c) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", c); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.BakedEmissive; }
            void P(Color c, float met, float sm) { m.SetColor("_BaseColor", c); m.SetFloat("_Metallic", met); m.SetFloat("_Smoothness", sm); }
            switch (n)
            {
                case "NmElSteel": Tex(); m.SetFloat("_Smoothness", 0.70f); break;
                case "NmElSteelOut": Tex("NmElSteel"); m.SetColor("_BaseColor", new Color(1f, 0.99f, 0.96f)); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetTexture("_MetallicGlossMap", null); m.DisableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Metallic", 0.35f); m.SetFloat("_Smoothness", 0.52f); break;
                case "NmElWood": case "NmElLam": Tex(); break;
                case "NmElFloor": Tex(); m.SetTextureScale("_BaseMap", Vector2.one / 0.512f); break;
                case "NmElShaft": Tex(); m.SetTexture("_EmissionMap", NightmareRealismSetup.T("NmElShaft_Emission", 1024, false, false)); m.SetTextureScale("_BaseMap", new Vector2(1.16f / 1.5f, 2.16f / 3f)); m.SetTextureOffset("_BaseMap", new Vector2(0.17f / 1.5f, 0f)); m.SetFloat("_Smoothness", 0.1f); Glow(new Color(1f, 0.88f, 0.70f) * 1.5f); break;
                case "NmElLed": { var c = NightmareRealismSetup.T("NmElLed_BaseColor", 1024, false, false); m.SetTexture("_BaseMap", c); m.SetColor("_BaseColor", Color.black); m.SetTexture("_EmissionMap", c); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); Glow(Color.white * 3.5f); break; }
                case "NmElDiffuser": P(new Color(0.82f, 0.81f, 0.76f), 0f, 0.35f); Glow(new Color(1f, 0.93f, 0.80f) * 2.4f); break;
                case "NmElTube": P(Color.white, 0f, 0.6f); Glow(new Color(1f, 0.95f, 0.86f) * 6f); break;
                case "NmElGlass":
                    P(new Color(0.55f, 0.62f, 0.60f, 0.16f), 0f, 0.92f); m.SetFloat("_Surface", 1f); m.SetFloat("_SrcBlend", 1f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_BlendModePreserveSpecular", 1f); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetShaderPassEnabled("ShadowCaster", false); break;
                case "NmElButton": P(new Color(0.80f, 0.77f, 0.68f), 0f, 0.55f); Glow(new Color(1f, 0.8f, 0.5f) * 0.10f); break;
                case "NmElPlate": P(new Color(0.72f, 0.68f, 0.56f), 0.4f, 0.5f); break;
                case "NmElPaper": P(new Color(0.74f, 0.70f, 0.58f), 0f, 0.18f); break;
                case "NmElInk": P(new Color(0.11f, 0.10f, 0.10f), 0f, 0.15f); break;
                case "NmElAlarm": P(new Color(0.55f, 0.05f, 0.04f), 0f, 0.55f); break;
                case "NmElCable": P(new Color(0.34f, 0.32f, 0.29f), 0.85f, 0.45f); break;
                case "NmElWire": P(new Color(0.42f, 0.05f, 0.04f), 0f, 0.4f); break;
                case "NmElEmerg": P(new Color(0.16f, 0.12f, 0.08f), 0f, 0.6f); Glow(new Color(1f, 0.66f, 0.36f) * 1.5f); break;
                case "NmElShard": P(new Color(0.78f, 0.77f, 0.72f), 0f, 0.6f); break;
                case "NmRubble": P(new Color(0.52f, 0.49f, 0.44f), 0f, 0.06f); break;
                default: P(new Color(0.035f, 0.035f, 0.037f), 0f, 0.35f); break;
            }
            EditorUtility.SetDirty(m); return m;
        }
        static Material Particle(string n, Texture2D tex, Color c, bool add)
        {
            var m = CafePhotorealSetup.Create(Mats + n + ".mat", Shader.Find("Universal Render Pipeline/Particles/Unlit")); m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", c); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", add ? 2f : 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", add ? 1f : 10f); m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); EditorUtility.SetDirty(m); return m;
        }

        static void Run()
        {
            AssetDatabase.Refresh(); Directory.CreateDirectory(Mats); AssetDatabase.Refresh();
            var a = (ModelImporter)AssetImporter.GetAtPath(Dir + "NightmareArch.fbx"); var b = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (b.importNormals != ModelImporterNormals.Import || b.importAnimation || b.bakeAxisConversion != a.bakeAxisConversion || !Mathf.Approximately(b.globalScale, a.globalScale)) { b.globalScale = a.globalScale; b.useFileScale = a.useFileScale; b.useFileUnits = a.useFileUnits; b.bakeAxisConversion = a.bakeAxisConversion; b.importNormals = ModelImporterNormals.Import; b.importTangents = ModelImporterTangents.CalculateMikk; b.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; b.importAnimation = b.importCameras = b.importLights = false; b.SaveAndReimport(); }
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name);
            var mats = fbx.Values.SelectMany(r => r.sharedMaterials).Select(m => m.name).Concat(new[] { "NmElShaft", "NmElLed", "NmElSteelOut", "NmElSteelPlain", "NmElBlackPlain" }).Distinct().ToDictionary(n => n, Mat); AssetDatabase.SaveAssets();

            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            var roots = sc.GetRootGameObjects(); var fin = roots.First(o => o.name == "NightmareFinish").transform; foreach (var o in roots) if (o.name == "NightmareElevator") Object.DestroyImmediate(o); roots = sc.GetRootGameObjects();
            var fl = fin.Find("Surfaces/Floor_Clean").GetComponent<Renderer>().bounds; var ce = fin.Find("Surfaces/Ceiling").GetComponent<Renderer>().bounds; float X0 = fl.min.x, X1 = fl.max.x, FY = fl.max.y, CY = ce.min.y, ZE = fl.max.z, XC = (X0 + X1) / 2f;
            // a parede original do fundo: sai (malha e colisor); três colisores deixam o vão
            var end = roots.SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => r.transform.parent && r.transform.parent.name == "Corridor" && r.bounds.size.z < 0.5f && r.bounds.size.x > 2.5f && r.bounds.size.y > 2.5f && Mathf.Abs(r.bounds.min.z - ZE) < 0.6f).ToList();
            if (end.Count == 0) throw new System.Exception("parede do fundo não encontrada"); int layer = end[0].gameObject.layer; foreach (var r in end) { r.enabled = false; foreach (var c in r.GetComponents<Collider>()) c.enabled = false; EditorUtility.SetDirty(r); PrefabUtility.RecordPrefabInstancePropertyModifications(r); log.AppendLine($"parede do fundo desligada: {r.name} {r.bounds.min:F2}..{r.bounds.max:F2}"); }

            var root = new GameObject("NightmareElevator").transform; root.SetPositionAndRotation(new Vector3(XC, FY, ZE), Quaternion.LookRotation(Vector3.back));
            Transform G(string n, Transform p = null) { var t = new GameObject(n).transform; t.SetParent(p ? p : root, false); return t; }
            GameObject Go(string n, Mesh m, Material[] ms, Transform p, bool shadow) { var g = G(n, p).gameObject; g.layer = layer; g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = ms; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; return g; }
            GameObject Put(string n, bool shadow = true, Transform p = null) => Go(n, fbx[n].GetComponent<MeshFilter>().sharedMesh, fbx[n].sharedMaterials.Select(m => mats[!HasGrimeUv.Contains(n) && Grimed.Contains(m.name) ? m.name + "Plain" : m.name]).ToArray(), p, shadow);
            Vector3 P(float bx, float by, float bz) => new Vector3(-bx, bz, -by);      // Blender → local
            void Box(Transform p, float x0, float x1, float y0, float y1, float z0, float z1) { var c = p.gameObject.AddComponent<BoxCollider>(); var u = P(x0, y0, z0); var v = P(x1, y1, z1); c.center = (u + v) / 2; c.size = new Vector3(Mathf.Abs(u.x - v.x), Mathf.Abs(u.y - v.y), Mathf.Abs(u.z - v.z)); }

            // ---------------- a parede do fundo em volta do vão
            var wall = G("EndWall"); wall.gameObject.layer = layer; float half = (X1 - X0) / 2f, H = CY - FY, o0 = DoorW / 2 + 0.10f, oh = DoorH + 0.10f;
            var plaster = AssetDatabase.LoadAssetAtPath<Material>(Dir + "NightmareArch_materials/NmPlaster.mat"); var petrol = AssetDatabase.LoadAssetAtPath<Material>(Dir + "NightmareArch_materials/NmPetrol.mat"); var wood = AssetDatabase.LoadAssetAtPath<Material>(Dir + "NightmareArch_materials/NmWood.mat");
            void Q(string n, float x0, float x1, float y0, float y1, float div, Material m)
            {   // visto do corredor; UV contínuo com a altura
                const float g = 0.002f; var A = new Vector3(x0, y0, g); var B = new Vector3(x0, y1, g); var C = new Vector3(x1, y1, g); var D = new Vector3(x1, y0, g); if (Vector3.Dot(Vector3.Cross(B - A, C - A), Vector3.forward) < 0) (A, B, C, D) = (D, C, B, A);
                var yb = y0 >= 1.2f ? 1.2f : 0f; Go(n, NightmareRealismSetup.Quad("NE_" + n, A, B, C, D, new Vector2(A.x / div, (y0 - yb) / div), new Vector2(D.x / div, (y1 - yb) / div)), new[] { m }, wall, false);
            }
            foreach (int s in new[] { -1, 1 })
            {
                float i = s * o0, e = s * half; string k = s < 0 ? "N" : "P"; Q("Low" + k, i, e, 0f, 1.2f, 1.2f, petrol); Q("Up" + k, i, e, 1.2f, oh, 2f, plaster);
                foreach (var (n, y, h, d) in new[] { ("Base", 0.05f, 0.10f, 0.018f), ("Rail", 1.2f, 0.06f, 0.024f) }) { var c = GameObject.CreatePrimitive(PrimitiveType.Cube); Object.DestroyImmediate(c.GetComponent<Collider>()); c.name = n + k; c.layer = layer; c.transform.SetParent(wall, false); float xi = s * (o0 + 0.01f); c.transform.localPosition = new Vector3((xi + e) / 2, y, d / 2); c.transform.localScale = new Vector3(Mathf.Abs(e - xi), h, d); c.GetComponent<Renderer>().sharedMaterial = wood; }
                var w = wall.gameObject.AddComponent<BoxCollider>(); w.center = new Vector3((s * DoorW / 2 + e) / 2, H / 2, -0.05f); w.size = new Vector3(half - DoorW / 2, H, 0.1f);
            }
            Q("Top", -half, half, oh, H, 2f, plaster); { var w = wall.gameObject.AddComponent<BoxCollider>(); w.center = new Vector3(0, (DoorH + H) / 2, -0.05f); w.size = new Vector3(DoorW, H - DoorH, 0.1f); }
            foreach (var n in new[] { "Paint_End", "Wainscot_End", "Baseboard_End", "ChairRail_End" }) { var t = fin.Find("Surfaces/" + n); if (t) { t.GetComponent<Renderer>().enabled = false; EditorUtility.SetDirty(t.GetComponent<Renderer>()); } }
            foreach (var t in fin.GetComponentsInChildren<Transform>(true).Where(t => t.name == "ElevatorFront").ToList()) { t.gameObject.SetActive(false); EditorUtility.SetDirty(t.gameObject); }

            // ---------------- cabine
            void Out(GameObject g) { var r = g.GetComponent<Renderer>(); r.sharedMaterials = r.sharedMaterials.Select(m => m.name == "NmElSteel" ? mats["NmElSteelOut"] : m).ToArray(); }   // lado do corredor: sem o reflexo do céu
            var frame = Put("ElFrame"); Out(frame); var hatch = Put("ElHatch"); hatch.transform.localPosition = P(0, 1.285f, CabH - 0.012f); var cable = Put("ElCable"); var emLens = Put("ElEmerg", false); var cab = Put("ElCabin"); Put("ElPanel"); var shell = Put("ElShell"); shell.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.TwoSided;
            var lampA = Put("ElLampA", false); var lampB = Put("ElLampB", false); lampB.transform.localPosition = P(0, 0.89f, CabH - 0.030f); var tubes = Put("ElTubes", false); var debris = Put("ElDebris", false);
            Box(cab.transform, -1.0f, 1.0f, -0.03f, CabY1 + 0.05f, -0.25f, 0.004f); Box(cab.transform, -1.0f, 1.0f, CabY1 - 0.08f, CabY1 + 0.1f, 0f, CabH); Box(cab.transform, CabX - 0.08f, CabX + 0.1f, CabY0, CabY1, 0f, CabH); Box(cab.transform, -CabX - 0.1f, -CabX + 0.08f, CabY0, CabY1, 0f, CabH); Box(cab.transform, DoorW / 2, 1.05f, 0f, CabY0, 0f, CabH); Box(cab.transform, -1.05f, -DoorW / 2, 0f, CabY0, 0f, CabH); Box(cab.transform, -1f, 1f, 0f, CabY1, CabH, CabH + 0.1f); Box(cab.transform, -0.6f, 0.6f, 0f, CabY0, DoorH, CabH);
            var leaves = new List<Transform>(); foreach (var n in new[] { "ElCab", "ElLand" }) { var pr = new[] { Put(n + "P"), Put(n + "N") }.OrderByDescending(g => g.GetComponent<MeshFilter>().sharedMesh.bounds.center.x).ToArray(); if (n == "ElLand") foreach (var g in pr) Out(g); foreach (var g in pr) { g.AddComponent<BoxCollider>(); leaves.Add(g.transform); } }
            var shaft = Go("Shaft", NightmareRealismSetup.Quad("NE_Shaft", new Vector3(-0.58f, -0.03f, 0), new Vector3(-0.58f, 2.13f, 0), new Vector3(0.58f, 2.13f, 0), new Vector3(0.58f, -0.03f, 0), Vector2.zero, Vector2.one), new[] { mats["NmElShaft"] }, null, false); shaft.transform.localPosition = P(0, 0.10f, 0);
            var cellMesh = NightmareRealismSetup.Quad("NE_Cell", new Vector3(-0.33f, -0.5f, 0), new Vector3(-0.33f, 0.5f, 0), new Vector3(0.33f, 0.5f, 0), new Vector3(0.33f, -0.5f, 0), new Vector2(0.17f, 0), new Vector2(0.83f, 1));
            Renderer Digit(string n, Vector3 at, float size, Quaternion q) { var g = Go(n, cellMesh, new[] { mats["NmElLed"] }, null, false); g.transform.localPosition = at; g.transform.localRotation = q; g.transform.localScale = Vector3.one * size; return g.GetComponent<Renderer>(); }
            var pc = P((DoorW / 2 + CabX) / 2, CabY0 + 0.0165f, 1.71f); var digits = new[] { Digit("Led_Seta", pc + Vector3.left * 0.056f, 0.085f, Quaternion.identity), Digit("Led_Dezena", pc, 0.085f, Quaternion.identity), Digit("Led_Unidade", pc + Vector3.right * 0.056f, 0.085f, Quaternion.identity) };
            // o "3" do lado do corredor: material próprio (a célula é fixa)
            var three = CafePhotorealSetup.Create(Mats + "NmElLed3.mat", Shader.Find("Universal Render Pipeline/Lit")); three.CopyPropertiesFromMaterial(mats["NmElLed"]); three.shaderKeywords = mats["NmElLed"].shaderKeywords; three.SetTextureScale("_BaseMap", Vector2.one * 0.25f); three.SetTextureOffset("_BaseMap", new Vector2(0.75f, 0.75f)); EditorUtility.SetDirty(three); Digit("Led_Corredor", P(0, -0.0575f, DoorH + 0.25f), 0.11f, Quaternion.Euler(0, 180, 0)).sharedMaterial = three;

            // ---------------- luzes
            Light L(string n, Vector3 at, LightType ty, float range, float inten, Color c, bool shadow) { var l = G(n).gameObject.AddComponent<Light>(); l.transform.localPosition = at; l.type = ty; l.range = range; l.intensity = inten; l.color = c; l.shadows = shadow ? LightShadows.Soft : LightShadows.None; l.lightmapBakeType = LightmapBakeType.Realtime; var u = l.GetUniversalAdditionalLightData(); u.renderingLayers = 5u; EditorUtility.SetDirty(u); return l; }
            var warm = new Color(0.95f, 1f, 0.86f);   // fluorescente velha, um fio esverdeada
             var lamp = L("Lamp", P(0, 1.12f, CabH - 0.05f), LightType.Spot, 6f, 3.8f, warm, true); lamp.transform.localRotation = Quaternion.Euler(90, 0, 0); lamp.spotAngle = 146f; lamp.innerSpotAngle = 50f; lamp.shadowNearPlane = 0.1f; var fill = L("Fill", P(0, 1.25f, 1.95f), LightType.Point, 2.8f, 0.45f, warm, false); var pass = L("PassingFloor", P(0, -0.55f, 1f), LightType.Spot, 5f, 16f, new Color(1f, 0.80f, 0.52f), true); pass.spotAngle = 95f; pass.innerSpotAngle = 60f; pass.shadowNearPlane = 0.1f; pass.shadowBias = 0.02f; pass.shadowNormalBias = 0.1f;
            var emerg = L("Emergency", P(0, 0.62f, 2.14f), LightType.Point, 3.2f, 0.85f, new Color(1f, 0.50f, 0.16f), false); var spark = L("SparkGlow", P(0, 0.55f, 1.1f), LightType.Point, 3f, 1.3f, new Color(1f, 0.55f, 0.18f), false); emerg.enabled = spark.enabled = false;

            var probe = G("Probe").gameObject.AddComponent<ReflectionProbe>(); probe.transform.localPosition = P(0, 1.12f, 1.25f); probe.mode = ReflectionProbeMode.Baked; probe.hdr = true; probe.resolution = 256; probe.size = new Vector3(2.1f, 2.7f, 2.4f); probe.boxProjection = true; probe.importance = 10; probe.nearClipPlane = 0.05f; probe.farClipPlane = 8f; probe.clearFlags = ReflectionProbeClearFlags.SolidColor; probe.backgroundColor = Color.black; probe.blendDistance = 0f;

            // reflexo da cabine gravado em arquivo (reflexos em tempo real estão desligados no projeto)
            const string ProbePath = Dir + "NightmareElevator_materials/NmElProbe.exr"; foreach (var r in root.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.ReflectionProbeStatic); pass.enabled = false; debris.SetActive(false); cable.SetActive(false);
            log.AppendLine("reflexo " + Lightmapping.BakeReflectionProbe(probe, ProbePath)); probe.mode = ReflectionProbeMode.Custom; probe.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(ProbePath); if (!probe.customBakedTexture) log.AppendLine("SEM REFLEXO"); debris.SetActive(true); cable.SetActive(true); pass.enabled = true; foreach (var r in root.GetComponentsInChildren<Renderer>()) GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);

            // ---------------- partículas
            var dot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd"); var ms = Particle("NmElSpark", dot, new Color(4f, 2.1f, 0.7f), true); var md = Particle("NmElDust", dot, new Color(0.30f, 0.30f, 0.29f, 0.10f), false);
            ParticleSystem PS(string n, Vector3 at, Vector3 box, Material m) { var p = G(n).gameObject.AddComponent<ParticleSystem>(); p.transform.localPosition = at; p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box; p.GetComponent<ParticleSystemRenderer>().sharedMaterial = m; return p; }
            var sp = PS("Sparks", P(0, 0.26f, 1.15f), new Vector3(1.1f, 1.9f, 0.02f), ms); { var mn = sp.main; mn.playOnAwake = false; mn.loop = false; mn.startLifetime = new ParticleSystem.MinMaxCurve(0.15f, 0.55f); mn.startSpeed = new ParticleSystem.MinMaxCurve(0.6f, 3.6f); mn.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.013f); mn.gravityModifier = -1.6f; mn.maxParticles = 500; var em = sp.emission; em.enabled = false; var v = sp.shape; v.rotation = new Vector3(0, 180, 0); v.randomDirectionAmount = 0.6f; var r = sp.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 2f; }
            var du = PS("Dust", P(0, 1.0f, 1.0f), new Vector3(1.6f, 1.9f, 1.6f), md); { var mn = du.main; mn.playOnAwake = false; mn.loop = false; mn.duration = 2f; mn.startLifetime = new ParticleSystem.MinMaxCurve(6f, 11f); mn.startSpeed = 0.03f; mn.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.8f); mn.gravityModifier = 0.004f; mn.startRotation = new ParticleSystem.MinMaxCurve(0, 6.28f); var em = du.emission; em.rateOverTime = 0; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 34) }); var col = du.colorOverLifetime; col.enabled = true; var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0.7f, 0.4f), new GradientAlphaKey(0, 1) }); col.color = gr; }

            // a queda: poeira que sobe em risco, cacos sem peso, difusor que estoura, fachos nas janelas
            var mst = Particle("NmElStreak", dot, new Color(0.85f, 0.82f, 0.74f, 0.55f), true);
            var st = PS("Streaks", P(0, 1.12f, -0.25f), new Vector3(1.7f, 0.05f, 1.6f), mst); { var mn = st.main; mn.playOnAwake = false; mn.loop = true; mn.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.40f); mn.startSpeed = 8f; mn.startSize = new ParticleSystem.MinMaxCurve(0.004f, 0.011f); mn.maxParticles = 200; var em = st.emission; em.rateOverTime = 0f; var v = st.shape; v.rotation = new Vector3(-90f, 0f, 0f); v.scale = new Vector3(1.7f, 1.6f, 0.05f); var r = st.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.022f; r.lengthScale = 1f; }
            var chip = fbx["ElChip"].GetComponent<MeshFilter>().sharedMesh;
            ParticleSystem Chips(string n, Vector3 at, Vector3 box, float s0, float s1, float v0, float v1, float g) { var p = PS(n, at, box, mats["NmElShard"]); var mn = p.main; mn.playOnAwake = false; mn.loop = false; mn.startLifetime = 6f; mn.startSpeed = new ParticleSystem.MinMaxCurve(v0, v1); mn.startSize = new ParticleSystem.MinMaxCurve(s0, s1); mn.gravityModifier = g; mn.startRotation3D = true; mn.startRotationX = mn.startRotationY = mn.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f); mn.maxParticles = 300; var em = p.emission; em.enabled = false; var ro = p.rotationOverLifetime; ro.enabled = true; ro.separateAxes = true; ro.x = ro.y = ro.z = new ParticleSystem.MinMaxCurve(-3f, 3f); var r = p.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = chip; r.shadowCastingMode = ShadowCastingMode.On; return p; }
            var fo = Chips("Floaters", P(0, 0.95f, 0.10f), new Vector3(1.6f, 1.2f, 0.05f), 0.008f, 0.045f, 0.25f, 0.95f, -0.02f); { var v = fo.shape; v.rotation = new Vector3(-90f, 0f, 0f); v.randomDirectionAmount = 0.25f; }
            var sd = Chips("Shards", P(0, 0.72f, CabH - 0.08f), new Vector3(1.2f, 0.35f, 0.03f), 0.01f, 0.07f, 1.5f, 5f, 1f); { var v = sd.shape; v.rotation = new Vector3(90f, 0f, 0f); v.randomDirectionAmount = 0.35f; }
            var bl = PS("Blast", P(0, 1.0f, 0.12f), new Vector3(1.7f, 1.7f, 0.05f), Particle("NmElBlast", dot, new Color(0.46f, 0.41f, 0.35f, 0.20f), false)); { var gb = new Gradient(); gb.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.06f), new GradientAlphaKey(0.6f, 0.5f), new GradientAlphaKey(0, 1) }); var cb = bl.colorOverLifetime; cb.enabled = true; cb.color = gb; var sb2 = bl.sizeOverLifetime; sb2.enabled = true; sb2.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.EaseInOut(0f, 0.35f, 1f, 1.6f)); var mn = bl.main; mn.playOnAwake = false; mn.loop = false; mn.duration = 1f; mn.startLifetime = new ParticleSystem.MinMaxCurve(0.9f, 2.6f); mn.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 3.4f); mn.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.75f); mn.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); mn.maxParticles = 140; var em = bl.emission; em.rateOverTime = 0f; em.SetBursts(new[] { new ParticleSystem.Burst(0f, 70), new ParticleSystem.Burst(0.60f, 35) }); var v = bl.shape; v.rotation = new Vector3(-90f, 0f, 0f); v.randomDirectionAmount = 0.35f; var lv = bl.limitVelocityOverLifetime; lv.enabled = true; lv.limit = 0.25f; lv.dampen = 0.16f; }
            var beamMat = Particle("NmElBeam", Texture2D.whiteTexture, new Color(1f, 0.80f, 0.52f, 1f), true); beamMat.SetTexture("_BaseMap", null); beamMat.SetFloat("_Cull", 0f); EditorUtility.SetDirty(beamMat);
            var beams = Go("Beams", null, new[] { beamMat }, null, false);
            var fx = root.gameObject.AddComponent<NightmareElevatorFallFx>(); { var fo2 = new SerializedObject(fx); foreach (var (k, v) in new (string, Object)[] { ("emergency", emerg), ("emergencyLens", emLens.GetComponent<Renderer>()), ("sparkGlow", spark), ("hatch", hatch.transform), ("cable", cable), ("streaks", st), ("floaters", fo), ("shards", sd), ("beams", beams.GetComponent<MeshFilter>()), ("blast", bl) }) { var p = fo2.FindProperty(k); if (p == null || !v) log.AppendLine("ERRO campo " + k); else p.objectReferenceValue = v; } fo2.ApplyModifiedPropertiesWithoutUndo(); }

            // ---------------- a névoa rasteira ganha o chão da cabine (o portão no shader decide quando ela entra)
            var ter = roots.Where(o => o).SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).FirstOrDefault(t => t.name == "RasteiraTerrainInvisivel");
            if (ter) { var td = ter.terrainData; float z = ZE + CabY1 + 1.4f - ter.transform.position.z; td.size = new Vector3(td.size.x, td.size.y, z); EditorUtility.SetDirty(td); log.AppendLine($"névoa: terreno até z {ter.transform.position.z + z:F1}"); } else log.AppendLine("ERRO terreno da névoa rasteira não encontrado");

            // ---------------- componente e diretor
            var stand = G("StandPoint"); stand.localPosition = P(0, 1.25f, 0.01f);
            AudioClip New(string n, string old) { foreach (var x in new[] { ".wav", ".mp3" }) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "Elevator/" + n + x); if (c) return c; } log.AppendLine("som novo ainda não existe: " + n); return old == null ? null : Clip(old); }
            AudioClip Clip(string n) { foreach (var x in new[] { ".wav", ".mp3", ".ogg" }) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + n + x); if (c) return c; } log.AppendLine("SEM SOM " + n); return null; }
            var el = root.gameObject.AddComponent<NightmareElevator>(); var so = new SerializedObject(el);
            void O(SerializedObject s, string f, Object v) { var p = s.FindProperty(f); if (p == null) log.AppendLine("ERRO campo " + f); else p.objectReferenceValue = v; }
            void Arr(SerializedObject s, string f, IEnumerable<Object> vs) { var p = s.FindProperty(f); if (p == null) { log.AppendLine("ERRO campo " + f); return; } var l = vs.ToList(); p.arraySize = l.Count; for (int i = 0; i < l.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = l[i]; }
            Arr(so, "leaves", leaves); Arr(so, "outer", new Object[] { frame.GetComponent<Renderer>(), leaves[2].GetComponent<Renderer>(), leaves[3].GetComponent<Renderer>() }); O(so, "fx", fx); O(so, "floorPass", New("Elevator_FloorPass", null)); O(so, "lampFailLoop", New("Elevator_LampFail", null)); O(so, "hangingLamp", lampB.transform); O(so, "debris", debris); O(so, "shaft", shaft.GetComponent<Renderer>()); Arr(so, "digits", digits); Arr(so, "glowing", new[] { lampA, lampB, tubes }.Select(g => (Object)g.GetComponent<Renderer>())); O(so, "lamp", lamp); O(so, "fill", fill); O(so, "passing", pass); O(so, "probe", probe); O(so, "dust", du); O(so, "sparks", sp); O(so, "standPoint", stand);
            O(so, "rideLoop", New("Elevator_RideLoop", "ReceptionElevatorRide")); Arr(so, "buzz", Enumerable.Range(1, 4).Select(i => (Object)Clip($"FlickerBuzz_0{i}"))); O(so, "lampDies", Clip("Act4PowerOut")); so.ApplyModifiedPropertiesWithoutUndo();
            var dir = roots.Where(o => o).SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).First(); var ds = new SerializedObject(dir); O(ds, "elevator", el); ds.FindProperty("startBeat").intValue = (int)NightmareBeat.Elevator; log.AppendLine("startBeat " + ds.FindProperty("startBeat").intValue);
            foreach (var (f, n) in new[] { ("elevatorFallSound", "Elevator_FreeFall"), ("elevatorSettleSound", "Elevator_Settle"), ("elevatorFogSound", "Elevator_FogCreep") }) O(ds, f, New(n, null));
            foreach (var (f, nw, n) in new[] { ("elevatorStallSound", "Elevator_Jolt", "LightsRestoreThunk"), ("elevatorGroanSound", "Elevator_CableGroan", "ShipHullGroan_01"), ("elevatorSnapSound", "Elevator_CableSnap", "Act7/Act7_CarCrash_HeavyChassisLayer"), ("elevatorScrapeSound", "Elevator_RailScrape", "Act7/Act7_MetalSkid_Rollover"), ("elevatorCrashSound", "Elevator_Crash", "Act7/Act7_CarCrash_SideImpact"), ("elevatorCrashGlass", "Elevator_Debris", "Act7/Act7_GlassShatter_Interior"), ("elevatorDoorsSound", "Elevator_DoorsBroken", "ReceptionElevatorDoorsOpen") }) O(ds, f, New(nw, n));
            O(ds, "elevatorRingSound", Clip("Act7/Act7_Tinnitus_EarRing"));
            // voz da Clear só deste momento: nenhuma toca em outro lugar do jogo
            foreach (var (f, n) in new[] { ("elevatorGaspSound", "Elevator_ClearGasp"), ("elevatorScreamSound", "Elevator_ClearFallScream"), ("elevatorBreathSound", "Elevator_ClearDazedBreath"), ("elevatorGetUpSound", "Elevator_ClearGetUp") }) O(ds, f, New(n, null));
            Arr(ds, "elevatorRiseCloth", Enumerable.Range(1, 3).Select(i => (Object)Clip($"ClearClothRustle_0{i}"))); ds.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(dir); PrefabUtility.RecordPrefabInstancePropertyModifications(dir);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine("cena salva");
        }
    }
}
