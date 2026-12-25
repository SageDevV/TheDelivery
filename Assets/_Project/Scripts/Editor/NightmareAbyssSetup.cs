using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo, a beira do abismo (2026-12-23): corredor arrebentado em camadas (Blender/build_nightmare_abyss.py), pedaços
    /// dele à deriva no escuro, luar frio e névoa caindo pela borda. Cria a raiz NightmareAbyss (some na queda); tira a laje
    /// antiga (BrokenEdge). Idempotente. Ordem: ... → NightmareRealismSetup → este → NightmareElevatorSetup.
    /// Marcador Temp/NightmareAbyssSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareAbyssSetup
    {
        const string Marker = "Temp/NightmareAbyssSetup.pending", ScenePath = "Assets/Scenes/Nightmare.unity", Dir = "Assets/_Project/Models/Nightmare/", Fbx = Dir + "NightmareAbyss.fbx", Mats = Dir + "NightmareArch_materials/";
        const uint Own = 8u;                    // camada de luz só do abismo: o sol roxo da cena não entra
        const float MoonK = 640f, LampK = 48f;
        static readonly Color MoonC = new Color(0.60f, 0.74f, 1f), LampC = new Color(0.84f, 0.93f, 1f);
        static StringBuilder log;
        static NightmareAbyssSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker); Menu(); File.WriteAllText("Temp/NightmareAbyssSetup.txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Nightmare - Beira do abismo")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        // modelo, à frente, lado, altura, giro a mais (a abertura já nasce virada para os olhos dela), claridade da lâmpada (0 = apagada), falha
        static readonly (string m, float ahead, float x, float y, Vector3 r, float lamp, float flick)[] Layout =
        {
            ("NmAbRoomA", 11f, -4.4f, -4.4f, new Vector3(3f, 6f, 13f), 1f, 0f),
            ("NmAbRoomB", 17f, 6.2f, 0.4f, new Vector3(4f, -7f, -17f), 1.3f, 0.6f),
            ("NmAbRoomA", 8.5f, 3.4f, -11.5f, new Vector3(5f, -6f, -24f), 1f, 0.25f),
            ("NmAbRoomC", 9.5f, -7.5f, 3.4f, new Vector3(-22f, 40f, 28f), 0f, 0f),
            ("NmAbRoomB", 25f, -7f, 5f, new Vector3(-3f, 5f, 30f), 1.8f, 0f),
            ("NmAbRoomA", 13f, -3.4f, -20f, new Vector3(4f, 6f, 38f), 1.6f, 0f),
            ("NmAbRoomC", 5.6f, -4.4f, -8.5f, new Vector3(20f, 60f, -30f), 0f, 0f),
            ("NmAbRoomC", 20f, 0.8f, -5.5f, new Vector3(20f, -50f, 50f), 0f, 0f),
            ("NmAbRoomB", 9f, 1.5f, -30f, new Vector3(3f, 4f, -48f), 2.4f, 0.4f),
        };

        static void Run()
        {
            AssetDatabase.Refresh();
            var a = (ModelImporter)AssetImporter.GetAtPath(Dir + "NightmareArch.fbx"); var b = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (!b.generateMeshLods) { b.globalScale = a.globalScale; b.useFileScale = a.useFileScale; b.useFileUnits = a.useFileUnits; b.bakeAxisConversion = a.bakeAxisConversion; b.importNormals = ModelImporterNormals.Import; b.importTangents = ModelImporterTangents.CalculateMikk; b.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; b.importAnimation = b.importCameras = b.importLights = false; b.generateMeshLods = true; b.SaveAndReimport(); }
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name);
            foreach (var r in AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "NightmareArch.fbx").GetComponentsInChildren<MeshRenderer>(true)) if (r.name == "NmFixture" || r.name == "NmTubes") fbx[r.name] = r;
            // os materiais do corredor já existem (e não se mexe neles); só os três novos são criados aqui
            var mats = new Dictionary<string, Material>();
            foreach (var n in fbx.Values.SelectMany(r => r.sharedMaterials).Select(m => m.name).Distinct())
                mats[n] = n == "NmConcrete" || n == "NmBrick" || n == "NmRust" ? NightmareRealismSetup.Mat(n) : AssetDatabase.LoadAssetAtPath<Material>(Mats + n + ".mat") ?? throw new System.Exception("material ausente: " + n);
            mats["NmConcrete"].SetColor("_BaseColor", new Color(0.72f, 0.72f, 0.72f)); mats["NmBrick"].SetColor("_BaseColor", new Color(0.44f, 0.22f, 0.16f)); mats["NmBrick"].SetFloat("_BumpScale", 1.4f);

            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            var roots = sc.GetRootGameObjects(); foreach (var g in roots.Where(o => o.name == "NightmareAbyss")) Object.DestroyImmediate(g);
            var fin = sc.GetRootGameObjects().First(o => o.name == "NightmareFinish").transform;
            foreach (var t in fin.GetComponentsInChildren<Transform>(true).Where(t => t.name == "BrokenEdge").ToArray()) { Object.DestroyImmediate(t.gameObject); log.AppendLine("laje antiga retirada"); }
            var fl = fin.Find("Surfaces/Floor_Clean").GetComponent<Renderer>().bounds; var fd = fin.Find("Surfaces/Floor_Dirty").GetComponent<Renderer>().bounds; var ce = fin.Find("Surfaces/Ceiling").GetComponent<Renderer>().bounds;
            float XC = (fl.min.x + fl.max.x) / 2f, FY = fl.max.y, ZA = fd.min.z, Wd = fl.size.x, H = ce.min.y - FY; int layer = fin.Find("Surfaces").GetChild(0).gameObject.layer;
            log.AppendLine($"beira em x {XC:F2} y {FY:F2} z {ZA:F2}, largura {Wd:F2}, pé-direito {H:F2}");

            var root = new GameObject("NightmareAbyss"); root.transform.position = new Vector3(XC, FY, ZA); root.layer = layer;
            GameObject Go(string n, Transform par, bool shadow, uint lay) { var s = fbx[n]; var g = new GameObject(n); g.transform.SetParent(par, false); g.layer = layer; g.AddComponent<MeshFilter>().sharedMesh = s.GetComponent<MeshFilter>().sharedMesh; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterials = s.sharedMaterials.Select(m => mats[m.name]).ToArray(); r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.renderingLayerMask = lay; return g; }
            // a beira: sempre presente (o fim do corredor aparece de longe); recebe também a luz do corredor (2)
            var edge = new GameObject("Edge").transform; edge.SetParent(root.transform, false); edge.localScale = new Vector3(Wd / 3.40f, H / 5.30f, 1f);
            foreach (var n in new[] { "NmAbFloor", "NmAbCeil", "NmAbWallL", "NmAbWallR" }) Go(n, edge, true, Own | 2u);

            var content = new GameObject("Content"); content.transform.SetParent(root.transform, false);
            Light L(string n, Transform par, LightType ty, Vector3 p, Color c, float k, float range) { var l = new GameObject(n).AddComponent<Light>(); l.transform.SetParent(par, false); l.transform.localPosition = p; l.type = ty; l.color = c; l.intensity = k; l.range = range; l.lightmapBakeType = LightmapBakeType.Realtime; l.shadows = LightShadows.None; l.GetUniversalAdditionalLightData().renderingLayers = Own; return l; }
            var moon = L("Moon", content.transform, LightType.Spot, new Vector3(7f, 13f, -15f), MoonC, MoonK, 46f); moon.transform.LookAt(root.transform.position + new Vector3(0f, 1.6f, 1.5f)); moon.spotAngle = 52f; moon.innerSpotAngle = 26f; moon.shadows = LightShadows.Soft; moon.shadowNearPlane = 1f;
            { var u = moon.GetUniversalAdditionalLightData(); u.renderingLayers = Own | 3u; var so = new SerializedObject(u); var q = so.FindProperty("m_AdditionalLightsShadowResolutionTier"); if (q != null) q.intValue = 2; so.ApplyModifiedPropertiesWithoutUndo(); }
            var va = moon.gameObject.AddComponent<VolumetricAdditionalLight>(); { var so = new SerializedObject(va); so.FindProperty("scattering").floatValue = 0.05f; so.FindProperty("anisotropy").floatValue = 0.3f; so.FindProperty("radius").floatValue = 0.6f; so.ApplyModifiedPropertiesWithoutUndo(); }
            // claridade fria vinda do fundo: desenha a face quebrada e a barriga dos pedaços
            L("Deep", content.transform, LightType.Point, new Vector3(1f, -17f, -13f), new Color(0.42f, 0.55f, 0.80f), 130f, 38f);

            var parts = new List<(Transform t, Light l, Renderer r, float f)>(); int k0 = 0;
            foreach (var p in Layout)
            {
                var g = Go(p.m, content.transform, false, Own); g.name = $"Drift_{k0++}_{p.m}"; g.transform.localPosition = new Vector3(p.x, p.y, -p.ahead); { var eye = new Vector3(0f, 1.65f, 0.3f); var q = Quaternion.identity; for (int i = 0; i < 6; i++) q = Quaternion.LookRotation(eye - g.transform.localPosition - q * new Vector3(0f, 2.4f, 0f), Vector3.up) * Quaternion.Euler(p.r); g.transform.localRotation = q; } /* o MEIO do vão aponta para os olhos dela */ Light l = null; Renderer tr = null;
                if (p.lamp > 0f) { var f = Go("NmFixture", g.transform, false, Own); f.transform.localPosition = new Vector3(0, 5.3f, 0); var t = Go("NmTubes", g.transform, false, Own); t.transform.localPosition = f.transform.localPosition; tr = t.GetComponent<Renderer>(); l = L("Lamp", g.transform, LightType.Point, new Vector3(0, 2.9f, 0), LampC, LampK * p.lamp, 9f); }
                parts.Add((g.transform, l, tr, p.flick));
            }

            var dot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            Material Mist(string n, Color c) { var m = CafePhotorealSetup.Create(Mats + n + ".mat", Shader.Find("Universal Render Pipeline/Particles/Unlit")); m.SetTexture("_BaseMap", dot); m.SetColor("_BaseColor", c); m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f); m.SetFloat("_ZWrite", 0f); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000; m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetFloat("_SoftParticlesEnabled", 1f); m.SetFloat("_SoftParticlesFarFadeDistance", 0.2f); m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 5f, 0, 0)); m.SetFloat("_CameraFadingEnabled", 1f); m.SetFloat("_CameraNearFadeDistance", 0.2f); m.SetFloat("_CameraFarFadeDistance", 1.4f); m.SetVector("_CameraFadeParams", new Vector4(0.2f, 1f / 1.2f, 0, 0)); m.EnableKeyword("_FADING_ON"); m.EnableKeyword("_SOFTPARTICLES_ON"); EditorUtility.SetDirty(m); return m; }
            ParticleSystem PS(string n, Vector3 at, Vector3 box, Material m, float life0, float life1, float s0, float s1, float rate, int max)
            {
                var p = new GameObject(n).AddComponent<ParticleSystem>(); p.transform.SetParent(content.transform, false); p.transform.localPosition = at; p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); p.gameObject.layer = layer;
                var sh = p.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = box; var mn = p.main; mn.loop = true; mn.prewarm = true; mn.playOnAwake = true; mn.duration = life1; mn.startLifetime = new ParticleSystem.MinMaxCurve(life0, life1); mn.startSpeed = 0f; mn.startSize = new ParticleSystem.MinMaxCurve(s0, s1); mn.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f); mn.maxParticles = max; mn.simulationSpace = ParticleSystemSimulationSpace.World;
                var em = p.emission; em.rateOverTime = rate; var col = p.colorOverLifetime; col.enabled = true; var g = new Gradient(); g.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0, 0), new GradientAlphaKey(1, 0.2f), new GradientAlphaKey(0.7f, 0.6f), new GradientAlphaKey(0, 1) }); col.color = g;
                var ro = p.rotationOverLifetime; ro.enabled = true; ro.z = new ParticleSystem.MinMaxCurve(-0.15f, 0.15f); var r = p.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; r.maxParticleSize = 3f; return p;
            }
            // a névoa rasteira passa da borda e despenca
            var spill = PS("Spill", new Vector3(0, 0.16f, 0.35f), new Vector3(Wd * 0.95f, 0.16f, 0.5f), Mist("NmAbMistSpill", new Color(0.66f, 0.74f, 0.88f, 0.17f)), 4.5f, 7f, 0.5f, 1.3f, 34f, 260);
            { var v = spill.velocityOverLifetime; v.enabled = true; v.space = ParticleSystemSimulationSpace.World; v.x = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0, 1, -0.05f), AnimationCurve.Constant(0, 1, 0.05f)); v.y = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.25f, 0), new Keyframe(0.45f, -0.5f), new Keyframe(1, -1.6f)), new AnimationCurve(new Keyframe(0, 0), new Keyframe(0.3f, 0), new Keyframe(0.5f, -0.35f), new Keyframe(1, -1.1f))); v.z = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Constant(0, 1, -0.75f), AnimationCurve.Constant(0, 1, -0.45f)); var so = spill.sizeOverLifetime; so.enabled = true; so.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.7f, 1, 2.2f)); }
            // bancos de névoa no fundo: dão a profundidade
            var deep = PS("DeepMist", new Vector3(0, -21f, -16f), new Vector3(34f, 16f, 22f), Mist("NmAbMistDeep", new Color(0.10f, 0.14f, 0.21f, 0.085f)), 16f, 24f, 9f, 17f, 2.2f, 60); { var v = deep.velocityOverLifetime; v.enabled = true; v.x = 0.18f; v.y = 0.05f; v.z = 0f; }
            var dust = PS("Dust", new Vector3(0, 0f, -6f), new Vector3(16f, 14f, 14f), Mist("NmAbDust", new Color(0.9f, 0.95f, 1f, 0.8f)), 9f, 15f, 0.012f, 0.035f, 16f, 240); { var v = dust.velocityOverLifetime; v.enabled = true; v.x = 0.03f; v.y = 0.10f; v.z = 0f; }

            var dir = sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).First();
            var fx = root.AddComponent<NightmareAbyss>(); var fs = new SerializedObject(fx); fs.FindProperty("director").objectReferenceValue = dir; fs.FindProperty("content").objectReferenceValue = content; fs.FindProperty("moon").objectReferenceValue = moon;
            var ar = fs.FindProperty("pieces"); ar.arraySize = parts.Count; for (int i = 0; i < parts.Count; i++) { var e = ar.GetArrayElementAtIndex(i); e.FindPropertyRelative("body").objectReferenceValue = parts[i].t; e.FindPropertyRelative("lamp").objectReferenceValue = parts[i].l; e.FindPropertyRelative("tubes").objectReferenceValue = parts[i].r; e.FindPropertyRelative("flicker").floatValue = parts[i].f; } fs.ApplyModifiedPropertiesWithoutUndo();
            var ds = new SerializedObject(dir); var fh = ds.FindProperty("fallHideObjects"); var keep = new List<Object>(); for (int i = 0; i < fh.arraySize; i++) { var o = fh.GetArrayElementAtIndex(i).objectReferenceValue; if (o) keep.Add(o); } keep.Add(root); fh.arraySize = keep.Count; for (int i = 0; i < keep.Count; i++) fh.GetArrayElementAtIndex(i).objectReferenceValue = keep[i]; ds.ApplyModifiedPropertiesWithoutUndo();
            foreach (var pf in sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<BKPureNature.PureVolumetricFog>(true)).Where(p => p.name == "RasteiraPure")) { var ps = new SerializedObject(pf); ps.FindProperty("noiseTextureResolution").intValue = NightmareVolumetricFogSetup.CreepNoise; ps.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(pf); log.AppendLine("rasteira com ruído de " + NightmareVolumetricFogSetup.CreepNoise); }
            foreach (var m in mats.Values) EditorUtility.SetDirty(m); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine($"{parts.Count} pedaços, {parts.Count(p => p.l)} com lâmpada; fallHide {keep.Count}; cena salva");
        }
    }
}
