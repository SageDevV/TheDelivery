using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// A NÉVOA DO PRÓLOGO NOS ATOS 5, 6 E 7, COM MENOS INTENSIDADE (pedido de 18/12/2026, branch neblina-volumetrica:
    /// "utilize a mesma lógica de neblina porém com menos intensidade no ato 7, 6, 5"). Por cena, uma raiz
    /// "ActVolumetricFog" com:
    /// <list type="bullet">
    /// <item>Volume global (prioridade 4) com URP Volumetric Fog próprio do ato, mais ralo que o do pesadelo. Nos atos ao
    /// ar livre (6 e 7) a LUA também acende a névoa. Na delegacia (Ato 7) o volume local do interior baixa a densidade.</item>
    /// <item>A rastejante (Pure Volumetric Fog) sobre um terreno INVISÍVEL feito por raios para baixo: segue o chão
    /// andável (rua, cais, convés, estrada, vila), passa por baixo de carro/caixote e some dentro da delegacia.</item>
    /// <item>CreepingFogLightFollow em modo automático (a bruma clareia perto de postes, lanterna, isqueiro, faróis).</item>
    /// <item>O rastro (FogWakeField + FogWakeSource na Clear, no Lenin e, no Ato 6, no carro).</item>
    /// <item><see cref="FX.ActFogRuntime"/>: põe as luzes do mundo na névoa (também as criadas em jogo), segue a altura
    /// do chão da câmera e acompanha a densidade da névoa de distância (a tempestade do Ato 6 engrossa as duas).</item>
    /// </list>
    /// Como no Prólogo, a névoa de PARTÍCULAS antiga de cada ato é desativada (Maresia no 5, Act6Mist no 6 e no 7).
    /// A névoa de distância (RenderSettings) de cada ato fica como estava.
    /// Marcador Temp/ActVolumetricFog.pending (conteúdo: "5 6 7", vazio = todos) → Temp/ActVolumetricFog.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class ActVolumetricFogSetup
    {
        private const string Marker = "Temp/ActVolumetricFog.pending";
        private const string Root = "ActVolumetricFog";
        private const string DataDir = "Assets/_Project/Settings/ActFog";

        internal static readonly string[] FillLightNames =
        {
            "Orientation", "Orientacao", "LuzCorpo", "LuzRegiao", "ScreenGlow", "BrilhoDaTela", "painel", "PanelLed", "LedLight",
            "refrigerator", "DialogueFaceLight", "Capture key", "Brilho", "Fill", "Glow",
        };

        private sealed class Act
        {
            public string id, scene, label;
            // névoa iluminada (URP Volumetric Fog)
            public float distance, density, attenuation, mainScatter, mainAniso; public bool mainLight;
            public float pointScatter = 1f, spotScatter = 0.9f;
            // rastejante (Pure)
            public float creepDensity, creepHeight, creepWind, creepDistance, sunStrength;
            public Color dark, lit; public float lightColor;
            // terreno invisível
            public bool followRealTerrain; public float cell = 1f;
            public string[] oldFog; public bool maskLocalVolumes;
        }

        // 18/12 (2ª rodada, "diminua a intensidade um pouco"): as duas camadas a ~70% da 1ª versão
        private static readonly Act[] Acts =
        {
            new Act { id = "5", scene = "Assets/Scenes/Escape.unity", label = "Ato 5 (navio)",
                distance = 40f, density = 0.18f, attenuation = 15f, mainLight = false,
                pointScatter = 0.5f, spotScatter = 0.5f,
                creepDensity = 0.21f, creepHeight = 0.9f, creepWind = 0.45f, creepDistance = 26f, sunStrength = 0f,
                dark = new Color(0.012f, 0.014f, 0.018f), lit = new Color(0.20f, 0.21f, 0.24f), lightColor = 0.5f,
                cell = 0.5f, oldFog = new[] { "Maresia" } },
            new Act { id = "6", scene = "Assets/Scenes/Highway.unity", label = "Ato 6 (estrada)",
                distance = 90f, density = 0.13f, attenuation = 36f, mainLight = true, mainScatter = 0.55f, mainAniso = 0.4f,
                pointScatter = 0.6f, spotScatter = 0.5f,
                creepDensity = 0.11f, creepHeight = 1.0f, creepWind = 0.8f, creepDistance = 45f, sunStrength = 0.35f,
                dark = new Color(0.035f, 0.04f, 0.05f), lit = new Color(0.22f, 0.22f, 0.22f), lightColor = 0.5f,
                followRealTerrain = true, cell = 2.4f, oldFog = new[] { "Neblina" } },
            new Act { id = "7", scene = "Assets/Scenes/Finale.unity", label = "Ato 7 (cidade)",
                // 2026-12-20 ("muita luz mesmo sendo noite"): luar na névoa 0,5→0,38, luzes 0,6/0,5→0,45/0,4, rasteira mais escura
                distance = 70f, density = 0.16f, attenuation = 24f, mainLight = true, mainScatter = 0.38f, mainAniso = 0.4f,
                pointScatter = 0.45f, spotScatter = 0.4f,
                creepDensity = 0.19f, creepHeight = 1f, creepWind = 0.6f, creepDistance = 40f, sunStrength = 0.42f,
                dark = new Color(0.04f, 0.046f, 0.06f), lit = new Color(0.28f, 0.28f, 0.30f), lightColor = 0.55f,
                cell = 0.7f, oldFog = new[] { "NeblinaUrbana" }, maskLocalVolumes = true },
        };

        static ActVolumetricFogSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string which = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            var log = new StringBuilder();
            foreach (var a in Acts)
            {
                if (which.Length > 0 && !which.Split(' ', ',').Contains(a.id)) continue;
                try { Run(a, log); } catch (System.Exception e) { log.AppendLine($"ERRO {a.label}: {e}"); }
            }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/ActVolumetricFog.txt", log.ToString());
        }

        private static void Run(Act a, StringBuilder log)
        {
            log.AppendLine($"######## {a.label}");
            if (!AssetDatabase.IsValidFolder(DataDir)) AssetDatabase.CreateFolder("Assets/_Project/Settings", "ActFog");
            Scene scene = SceneManager.GetSceneByPath(a.scene);
            bool openedHere = !(scene.IsValid() && scene.isLoaded);
            if (openedHere) scene = EditorSceneManager.OpenScene(a.scene, OpenSceneMode.Additive);
            try
            {
                var roots = scene.GetRootGameObjects();
                foreach (var g in roots) if (g.name == Root) Object.DestroyImmediate(g);
                roots = scene.GetRootGameObjects();
                Physics.SyncTransforms();

                var player = roots.SelectMany(g => g.GetComponentsInChildren<Player.PlayerController>(true)).FirstOrDefault();
                float refY = player != null ? player.transform.position.y : 0f;
                var prev = SceneManager.GetActiveScene(); SceneManager.SetActiveScene(scene);
                float sceneFog = RenderSettings.fogDensity;
                if (prev.IsValid() && prev.isLoaded && prev != scene) SceneManager.SetActiveScene(prev);

                var rootGo = new GameObject(Root); SceneManager.MoveGameObjectToScene(rootGo, scene);

                // ---- névoa de partículas antiga sai (como no Prólogo)
                foreach (var name in a.oldFog)
                    foreach (var t in roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name == name).ToList())
                    {
                        t.gameObject.SetActive(false);
                        log.AppendLine($"névoa de partículas antiga desativada: {t.name} ({string.Join(",", t.GetComponents<MonoBehaviour>().Where(m => m != null).Select(m => m.GetType().Name))})");
                    }

                // ---- névoa iluminada
                var profile = BuildProfile(a, refY, log);
                var vol = rootGo.AddComponent<Volume>();
                vol.isGlobal = true; vol.priority = 4f; vol.weight = 1f; vol.sharedProfile = profile;

                // ---- terreno invisível + rastejante
                Terrain realTerrain = a.followRealTerrain ? roots.SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).FirstOrDefault(t => t.gameObject.activeInHierarchy) : null;
                var masks = new List<Bounds>();
                if (a.maskLocalVolumes)
                    foreach (var lv in roots.SelectMany(g => g.GetComponentsInChildren<Volume>(true)).Where(v => !v.isGlobal && v.gameObject != rootGo))
                    {
                        var cols = lv.GetComponentsInChildren<Collider>(true);
                        foreach (var c in cols) { var b = c.bounds; b.Expand(new Vector3(0.6f, 0f, 0.6f)); masks.Add(b); }
                        log.AppendLine($"interior (volume local) {lv.name}: {cols.Length} colisor(es) → sem rastejante; névoa iluminada a 30% lá dentro");
                        AddInteriorFog(lv, a.density * 0.3f, log);
                    }
                var creepFog = BuildCreep(a, scene, roots, rootGo.transform, refY, realTerrain, masks, log);

                // ---- a rastejante obedece às luzes em volta
                var follow = creepFog.gameObject.AddComponent<FX.CreepingFogLightFollow>();
                var fso = new SerializedObject(follow);
                fso.FindProperty("autoCollect").boolValue = true;
                fso.FindProperty("collectRadius").floatValue = 32f;
                var ex = fso.FindProperty("excludeNames"); ex.arraySize = FillLightNames.Length;
                for (int i = 0; i < FillLightNames.Length; i++) ex.GetArrayElementAtIndex(i).stringValue = FillLightNames[i];
                fso.FindProperty("lightColorAmount").floatValue = a.lightColor;
                fso.FindProperty("darkAmbient").colorValue = a.dark;
                fso.FindProperty("litAmbient").colorValue = a.lit;
                fso.FindProperty("fullLight").floatValue = 0.6f;
                fso.ApplyModifiedPropertiesWithoutUndo();

                // ---- o rastro
                var field = rootGo.AddComponent<FX.FogWakeField>();
                var wso = new SerializedObject(field);
                wso.FindProperty("mapShader").objectReferenceValue = Shader.Find("Hidden/TheDelivery/FogWakeMap");
                wso.ApplyModifiedPropertiesWithoutUndo();
                void Source(GameObject go, float radius, float strength, float fullSpeed, string what)
                {
                    var src = go.GetComponent<FX.FogWakeSource>();
                    if (src == null) src = go.AddComponent<FX.FogWakeSource>();
                    src.radius = radius; src.strength = strength; src.fullSpeed = fullSpeed;
                    EditorUtility.SetDirty(src);
                    log.AppendLine($"rastro: {what} ({go.name})");
                }
                if (player != null) Source(player.gameObject, 0.85f, 1f, 2.6f, "Clear");
                foreach (var k in roots.SelectMany(g => g.GetComponentsInChildren<AI.KillerCapture>(true))) Source(k.gameObject, 1.15f, 1.15f, 3.6f, "Lenin");
                foreach (var car in roots.SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).Where(m => m != null && m.GetType().Name == "DrivableCar"))
                    Source(car.gameObject, 1.7f, 1f, 14f, "carro");
                log.AppendLine($"rastro: mapa {(Shader.Find("Hidden/TheDelivery/FogWakeMap") != null ? "ok" : "SHADER AUSENTE")}");

                // ---- em jogo: luzes na névoa, altura pelo chão da câmera, densidade pela névoa de distância
                var rt = rootGo.AddComponent<FX.ActFogRuntime>();
                var rso = new SerializedObject(rt);
                rso.FindProperty("volume").objectReferenceValue = vol;
                rso.FindProperty("creep").objectReferenceValue = creepFog;
                rso.FindProperty("authoredSceneFog").floatValue = sceneFog;
                rso.FindProperty("densityScaleRange").vector2Value = new Vector2(0.3f, 1.5f);   // a tempestade do Ato 6 (×1,82) engrossa, mas não estoura
                rso.FindProperty("pointScattering").floatValue = a.pointScatter;
                rso.FindProperty("spotScattering").floatValue = a.spotScatter;
                rso.FindProperty("anisotropy").floatValue = 0.35f;
                rso.FindProperty("lightRadius").floatValue = 0.3f;
                rso.FindProperty("maxLightRange").floatValue = 120f;
                var rex = rso.FindProperty("excludeNames"); rex.arraySize = FillLightNames.Length;
                for (int i = 0; i < FillLightNames.Length; i++) rex.GetArrayElementAtIndex(i).stringValue = FillLightNames[i];
                rso.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"em jogo: densidade segue a névoa de distância ({sceneFog}), faixa de altura segue a câmera, luzes postas sozinhas");

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena salva");
            }
            finally { if (openedHere) EditorSceneManager.CloseScene(scene, true); }
        }

        private static VolumeProfile BuildProfile(Act a, float refY, StringBuilder log)
        {
            string path = $"{DataDir}/Act{a.id}VolumetricFog.asset";
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(path);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, path); }
            if (!profile.TryGet(out VolumetricFogVolumeComponent fog))
            {
                fog = profile.Add<VolumetricFogVolumeComponent>(true);
                fog.name = "VolumetricFog";
                AssetDatabase.AddObjectToAsset(fog, profile);
            }
            fog.SetAllOverridesTo(true);
            fog.enabled.value = true;
            fog.distance.value = a.distance;
            fog.baseHeight.value = refY - 2f;
            fog.maximumHeight.value = refY + 12f;
            fog.enableGround.value = false;
            fog.density.value = a.density;
            fog.attenuationDistance.value = a.attenuation;
            fog.enableAPVContribution.value = false;
            fog.enableMainLightContribution.value = a.mainLight;
            fog.anisotropy.value = a.mainAniso;
            fog.scattering.value = a.mainScatter;
            fog.tint.value = Color.white;
            fog.enableAdditionalLightsContribution.value = true;
            fog.maxSteps.value = 96;
            fog.blurIterations.value = 2;
            EditorUtility.SetDirty(fog); EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            log.AppendLine($"névoa iluminada {path}: distância {a.distance}, densidade {a.density}, atenuação {a.attenuation} m, lua {(a.mainLight ? "sim" : "não")}");
            return profile;
        }

        private static void AddInteriorFog(Volume lv, float density, StringBuilder log)
        {
            var p = lv.sharedProfile;
            if (p == null) { log.AppendLine($"  {lv.name}: sem perfil"); return; }
            if (!p.TryGet(out VolumetricFogVolumeComponent fog))
            {
                fog = p.Add<VolumetricFogVolumeComponent>(false);
                fog.name = "VolumetricFog";
                if (AssetDatabase.Contains(p)) AssetDatabase.AddObjectToAsset(fog, p);
            }
            fog.SetAllOverridesTo(false);
            fog.density.overrideState = true; fog.density.value = density;
            EditorUtility.SetDirty(fog); EditorUtility.SetDirty(p);
            log.AppendLine($"  {p.name}: densidade {density:0.###} lá dentro");
        }

        // ---------------------------------------------------------------- rastejante sobre terreno invisível

        private static readonly Dictionary<Collider, bool> DynCache = new Dictionary<Collider, bool>();

        private static bool Dynamic(Collider c)
        {
            if (DynCache.TryGetValue(c, out bool d)) return d;
            d = DynamicUncached(c); DynCache[c] = d; return d;
        }

        private static bool DynamicUncached(Collider c)
        {
            if (c.attachedRigidbody != null && !c.attachedRigidbody.isKinematic) return true;
            if (c is CharacterController) return true;
            var an = c.GetComponentInParent<Animator>();
            if (an != null && an.isHuman) return true;   // gente, Lenin
            if (c.GetComponentInParent<Player.PlayerController>() != null) return true;
            var mb = c.GetComponentsInParent<MonoBehaviour>(true);
            return mb.Any(m => m != null && m.GetType().Name == "DrivableCar");
        }

        private static BKPureNature.PureVolumetricFog BuildCreep(Act a, Scene scene, GameObject[] roots, Transform root, float refY, Terrain real, List<Bounds> masks, StringBuilder log)
        {
            // área: o terreno real (Ato 6) ou tudo o que tem colisor no chão (Atos 5 e 7)
            Bounds area;
            if (real != null)
                area = new Bounds(real.transform.position + real.terrainData.size * 0.5f, real.terrainData.size);
            else
            {
                var cols = roots.SelectMany(g => g.GetComponentsInChildren<Collider>(true))
                    .Where(c => c.enabled && c.gameObject.activeInHierarchy && !c.isTrigger && c.bounds.min.y < refY + 0.6f && c.bounds.max.y > refY - 1.6f).ToList();
                area = cols[0].bounds; foreach (var c in cols) area.Encapsulate(c.bounds);
            }
            float sx = area.size.x, sz = area.size.z;
            int res = 33; while (res < 4097 && (res - 1) * a.cell < Mathf.Max(sx, sz)) res = (res - 1) * 2 + 1;
            float baseY = real != null ? real.transform.position.y - 3f : refY - 3f;
            float spanY = real != null ? real.terrainData.size.y + 6f : 5f;

            DynCache.Clear();
            var phys = scene.GetPhysicsScene();
            var hits = new RaycastHit[24];
            var h = new float[res, res];
            int nHit = 0, nMask = 0, nNone = 0;
            for (int iz = 0; iz < res; iz++)
                for (int ix = 0; ix < res; ix++)
                {
                    float x = area.min.x + sx * ix / (res - 1f), z = area.min.z + sz * iz / (res - 1f);
                    float floorRef = real != null ? real.SampleHeight(new Vector3(x, 0f, z)) + real.transform.position.y : refY;
                    float lo = floorRef - (real != null ? 3f : 1.6f), hi = floorRef + (real != null ? 1.3f : 0.6f);
                    float y = float.NegativeInfinity;
                    bool masked = false;
                    foreach (var m in masks) if (x >= m.min.x && x <= m.max.x && z >= m.min.z && z <= m.max.z) { masked = true; break; }
                    if (!masked)
                    {
                        Vector3 o = new Vector3(x, floorRef + 2.4f, z);
                        int n = phys.Raycast(o, Vector3.down, hits, 6f, ~0, QueryTriggerInteraction.Ignore);
                        for (int k = 0; k < n; k++)
                        {
                            var hc = hits[k];
                            if (hc.collider == null || hc.collider.gameObject.scene != scene) continue;
                            float hy = hc.point.y;
                            if (hy < lo || hy > hi || hy <= y) continue;
                            if (Dynamic(hc.collider)) continue;
                            y = hy;
                        }
                        if (float.IsNegativeInfinity(y) && real != null) y = floorRef;   // sem malha: o próprio terreno
                    }
                    if (float.IsNegativeInfinity(y)) { if (masked) nMask++; else nNone++; h[iz, ix] = 0f; }
                    else { nHit++; h[iz, ix] = Mathf.Clamp01((y - baseY) / spanY); }
                }

            string tpath = $"{DataDir}/Act{a.id}CreepTerrain.asset";
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(tpath);
            if (td == null) { td = new TerrainData(); AssetDatabase.CreateAsset(td, tpath); }
            td.heightmapResolution = res;
            td.size = new Vector3(sx, spanY, sz);
            td.SetHeights(0, 0, h);
            EditorUtility.SetDirty(td);
            var tgo = Terrain.CreateTerrainGameObject(td);
            tgo.name = "RasteiraTerrainInvisivel";
            var tc = tgo.GetComponent<TerrainCollider>(); if (tc != null) Object.DestroyImmediate(tc);
            tgo.transform.SetParent(root, false);
            tgo.transform.position = new Vector3(area.min.x, baseY, area.min.z);
            var terrain = tgo.GetComponent<Terrain>();
            terrain.drawHeightmap = false; terrain.drawTreesAndFoliage = false;
            terrain.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; terrain.drawInstanced = false;
            GameObjectUtility.SetStaticEditorFlags(tgo, 0);
            log.AppendLine($"terreno invisível {res}² ({sx:0}×{sz:0} m, {sx / (res - 1):0.00} m/ponto) em {tgo.transform.position}: chão {nHit}, interior {nMask}, vazio {nNone}");

            var fogGo = new GameObject("RasteiraPure");
            fogGo.transform.SetParent(root, false);
            var fog = fogGo.AddComponent<BKPureNature.PureVolumetricFog>();
            var so = new SerializedObject(fog);
            void F(string n, float v) { var p = so.FindProperty(n); if (p == null) log.AppendLine($"campo ausente: {n}"); else if (p.propertyType == SerializedPropertyType.Integer) p.intValue = Mathf.RoundToInt(v); else p.floatValue = v; }
            void B(string n, bool v) { var p = so.FindProperty(n); if (p == null) log.AppendLine($"campo ausente: {n}"); else p.boolValue = v; }
            void C(string n, Color v) { var p = so.FindProperty(n); if (p == null) log.AppendLine($"campo ausente: {n}"); else p.colorValue = v; }
            var tl = so.FindProperty("terrains"); tl.arraySize = 1; tl.GetArrayElementAtIndex(0).objectReferenceValue = terrain;
            B("findActiveTerrainsAutomatically", false);
            F("horizontalPadding", 0.5f); F("bottomPadding", 0.5f); F("topPadding", 1.2f); F("terrainEdgeFade", 1f); F("terrainFollow", 1f);
            F("density", a.creepDensity); F("groundFogHeight", a.creepHeight); F("topSoftness", 0.12f);
            // mesmo ruído do Prólogo (fiapos nítidos, buracos onde o ruído passa da cobertura)
            F("noiseTextureResolution", 64); F("largeNoiseScale", 4.5f); F("detailNoiseScale", 1.8f);
            F("noiseAmount", 1f); F("noiseFloor", 0.4f); F("noiseContrast", 2.0f); F("noiseStrength", 3f); F("noiseCoverage", 0.42f);
            F("noiseHeightDistortion", 0.7f); F("verticalNoiseShear", 0.035f);
            F("noiseFilterScale", 0.25f); F("noiseMipBias", -1f);
            so.FindProperty("windDirection").vector2Value = new Vector2(0.6f, -0.8f);
            F("windSpeed", a.creepWind);
            B("useSceneDepth", true);
            F("maximumRaySteps", 128); F("minimumRaySteps", 64); F("targetStepLength", 2f);
            F("maximumFogDistance", a.creepDistance); F("nearFadeDistance", 0.3f); F("farFadeStart", 0.6f);
            B("followSceneFogColor", false); C("fogColor", new Color(0.70f, 0.73f, 0.80f));
            B("followSceneAmbientColor", false); C("ambientColor", a.dark);
            F("ambientStrength", 1f); F("ambientShadowStrength", 0f);
            F("sunStrength", a.sunStrength); F("sunScattering", a.sunStrength > 0f ? 0.4f : 0f);
            B("enableVolumetricShadows", false); B("terrainCastsFogShadows", false); B("useUnityRealtimeShadows", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"rasteira (Pure): altura {a.creepHeight} m, densidade {a.creepDensity}, alcance {a.creepDistance} m, lua {a.sunStrength}");
            return fog;
        }
    }
}
