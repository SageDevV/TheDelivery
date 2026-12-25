using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-18 (branch neblina-volumetrica, TESTE só no Prólogo): neblina volumétrica ILUMINADA no corredor do
    /// pesadelo, com o pacote gratuito "URP Volumetric Fog" (Cristian Qiu, MIT, embutido em
    /// Packages/com.cqf.urpvolumetricfog). Substituiu o teste com o Pure Volumetric Fog, que só fazia névoa rasteira e
    /// ignorava as lâmpadas (o usuário achou longe do Silent Hill: Townfall).
    /// <list type="bullet">
    /// <item>Renderer feature "VolumetricFog" no PC_Renderer (desligada em todo lugar: só liga onde um Volume a
    /// habilita).</item>
    /// <item>Volume global "NightmareVolumetricFog" (prioridade 20) com perfil próprio
    /// (Settings/NightmareFog/NightmareVolumetricFog.asset): névoa no corredor inteiro, mais densa no piso; sem luz
    /// ambiente — onde não há lâmpada ela só ESCURECE; as calhas acendem halos.</item>
    /// <item>VolumetricAdditionalLight nas luzes pontuais do NightmareFinish (as calhas): quando o diretor apaga uma
    /// calha atrás da Clear, o halo some junto.</item>
    /// <item>Por baixo, a névoa RASTEJANTE do Pure Volumetric Fog (pedido do usuário: "combine com aquele plugin"):
    /// filhos RasteiraPure + RasteiraTerrainInvisivel (ver <see cref="BuildCreepingLayer"/>).</item>
    /// <item>Raiz no fallHideObjects do diretor (some na queda com o corredor).</item>
    /// </list>
    /// Marcador Temp/NightmareVolumetricFog.pending → Temp/NightmareVolumetricFog.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareVolumetricFogSetup
    {
        private const string Marker = "Temp/NightmareVolumetricFog.pending";
        private const string ScenePath = "Assets/Scenes/Nightmare.unity";
        private const string Root = "NightmareVolumetricFog";
        private const string DataDir = "Assets/_Project/Settings/NightmareFog";
        private const string ProfilePath = DataDir + "/NightmareVolumetricFog.asset";
        private const string OldTerrainPath = DataDir + "/NightmareFogTerrain.asset";   // do 1º teste com o Pure (sozinho)
        private const string CreepTerrainPath = DataDir + "/NightmareCreepTerrain.asset";
        private const string RendererPath = "Assets/Settings/PC_Renderer.asset";

        // ---- parâmetros (corredor: piso 180,88, teto 186,18)
        private const float Distance = 42f, Density = 0.8f, AttenuationDistance = 9f, AboveCeiling = 4f;
        // névoa de distância do RenderSettings: era azul-escura (0,0015; 0; 0,2) Exp² 0,041 — agora cinza e mais densa
        // (pedido 18/12: "mais densa e mais cinzenta"); o mundo vermelho do agarrão guarda e restaura esses valores
        private static readonly Color DistanceFogColor = new Color(0.0014844656f, 0f, 0.2f);   // cor original (o cinza foi desfeito a pedido); a densidade maior fica
        private const float DistanceFogDensity = 0.055f;
        private const int MaxSteps = 112, Blur = 2;
        private const float LightScattering = 1.6f, LightAnisotropy = 0.35f, LightRadius = 0.35f;
        // camada rastejante (Pure): até a canela (era 1,3 m; pedido de 23/12/2026: "mais rasteira", para o piso aparecer)
        internal const float CreepHeight = 0.5f, CreepDensity = 0.6f, CreepWind = 0.9f, CreepDistance = 28f;   // o plugin cortava em 0,3; patch "TheDelivery" libera até 1,5

        // 256 = ruído suave (patch no compute do plugin): com 64 as falhas da névoa saíam retangulares
        internal const int CreepNoise = 256;

        static NightmareVolumetricFogSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NightmareVolumetricFog.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Nightmare - Neblina volumétrica (teste)")]
        public static void RunMenu() { var log = new StringBuilder(); Run(log); Debug.Log(log.ToString()); }

        public static void Run(StringBuilder log)
        {
            EnsureRendererFeature(log);
            var profile = BuildProfile(log, out var fog);

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !(scene.IsValid() && scene.isLoaded);
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var g in scene.GetRootGameObjects()) if (g.name == Root) Object.DestroyImmediate(g);
                if (AssetDatabase.LoadAssetAtPath<Object>(OldTerrainPath) != null) { AssetDatabase.DeleteAsset(OldTerrainPath); log.AppendLine("terreno do teste com o Pure apagado"); }

                // ---- altura do corredor pelas faces "Path" (piso/teto)
                var faces = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                    .Where(r => r.name == "Path" && r.transform.parent != null && r.transform.parent.name == "Corridor").ToList();
                var flat = faces.Where(r => r.bounds.size.y < 0.5f && Mathf.Max(r.bounds.size.x, r.bounds.size.z) > 3f).OrderBy(r => r.bounds.center.y).ToList();
                if (flat.Count < 2) { log.AppendLine($"piso/teto do corredor não encontrados ({flat.Count})"); return; }
                float fy = flat.First().bounds.max.y, cy = flat.Last().bounds.min.y;
                fog.baseHeight.value = fy;
                fog.maximumHeight.value = cy + AboveCeiling;
                EditorUtility.SetDirty(fog); EditorUtility.SetDirty(profile);
                log.AppendLine($"corredor piso {fy:0.00} teto {cy:0.00} → névoa cheia no piso, some a {cy + AboveCeiling:0.0}");

                // ---- o Volume
                var rootGo = new GameObject(Root); SceneManager.MoveGameObjectToScene(rootGo, scene);
                var vol = rootGo.AddComponent<Volume>();
                vol.isGlobal = true; vol.priority = 20f; vol.weight = 1f; vol.sharedProfile = profile;

                // ---- a neblina de partículas antiga (DreamFog) sai: com a névoa volumétrica ela ficou redundante e os
                // cartões dela cortavam duro no piso/paredes (retângulos). Pedido do usuário em 18/12/2026. Só DESATIVA
                // (o DreamParticle segue lendo as peças do corredor guardadas nela; o agarrão já ignora névoa inativa).
                foreach (var df in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<FX.DreamFog>(true)))
                {
                    df.gameObject.SetActive(false);
                    log.AppendLine($"neblina de partículas antiga desativada: {df.name}");
                }

                // ---- camada RASTEJANTE (Pure Volumetric Fog) por baixo da névoa iluminada
                var floorB = flat.First().bounds;
                BuildCreepingLayer(rootGo.transform, floorB.min.x, floorB.max.x, fy, floorB.min.z, floorB.max.z, log);

                // ---- as calhas: luzes pontuais do acabamento do corredor
                var finish = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "NightmareFinish");
                int nl = 0;
                if (finish != null)
                    foreach (var lg in finish.GetComponentsInChildren<Light>(true).Where(l => !l.name.StartsWith("Fill_") && (l.type == LightType.Point || l.type == LightType.Spot)))
                    {
                        var va = lg.GetComponent<VolumetricAdditionalLight>();
                        if (va == null) va = lg.gameObject.AddComponent<VolumetricAdditionalLight>();
                        var so = new SerializedObject(va);
                        so.FindProperty("scattering").floatValue = LightScattering;
                        so.FindProperty("anisotropy").floatValue = LightAnisotropy;
                        so.FindProperty("radius").floatValue = LightRadius;
                        so.ApplyModifiedPropertiesWithoutUndo();
                        nl++;
                    }
                log.AppendLine($"calhas com VolumetricAdditionalLight: {nl}" + (finish == null ? " (NightmareFinish não encontrado)" : ""));

                // ---- a bruma rastejante acompanha a luz dessas mesmas calhas (o Pure sozinho as ignora)
                var creep = rootGo.transform.Find("RasteiraPure");
                if (creep != null && finish != null)
                {
                    var follow = creep.gameObject.AddComponent<FX.CreepingFogLightFollow>();
                    var fso = new SerializedObject(follow);
                    var arr = fso.FindProperty("lights");
                    var ls = finish.GetComponentsInChildren<Light>(true).Where(l => !l.name.StartsWith("Fill_") && (l.type == LightType.Point || l.type == LightType.Spot)).ToArray();
                    arr.arraySize = ls.Length;
                    for (int i = 0; i < ls.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = ls[i];
                    // cores originais (o cinza de 18/12 foi desfeito a pedido: "deixe a névoa na cor anterior")
                    fso.FindProperty("darkAmbient").colorValue = new Color(0.05f, 0.055f, 0.07f);
                    fso.FindProperty("litAmbient").colorValue = new Color(0.62f, 0.66f, 0.74f);
                    fso.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"rasteira acompanha {ls.Length} calhas (CreepingFogLightFollow)");
                }

                // ---- névoa de distância da cena (RenderSettings é da cena ATIVA: ativa o pesadelo só para gravar)
                var prevActive = SceneManager.GetActiveScene();
                SceneManager.SetActiveScene(scene);
                log.AppendLine($"névoa de distância: {RenderSettings.fogColor} {RenderSettings.fogMode} {RenderSettings.fogDensity} → {DistanceFogColor} {DistanceFogDensity}");
                RenderSettings.fog = true;
                RenderSettings.fogMode = FogMode.ExponentialSquared;
                RenderSettings.fogColor = DistanceFogColor;
                RenderSettings.fogDensity = DistanceFogDensity;
                if (prevActive.IsValid() && prevActive.isLoaded && prevActive != scene) SceneManager.SetActiveScene(prevActive);

                // ---- some na queda junto com o corredor (e limpa a entrada morta do teste anterior)
                var director = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).FirstOrDefault();
                if (director != null)
                {
                    var dso = new SerializedObject(director);
                    var fh = dso.FindProperty("fallHideObjects");
                    bool has = false;
                    for (int i = fh.arraySize - 1; i >= 0; i--)
                    {
                        var o = fh.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (o == null) { fh.DeleteArrayElementAtIndex(i); continue; }
                        if (o == rootGo) has = true;
                    }
                    if (!has) { fh.arraySize++; fh.GetArrayElementAtIndex(fh.arraySize - 1).objectReferenceValue = rootGo; }
                    dso.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"diretor: raiz no fallHideObjects ({fh.arraySize} itens)");
                }
                else log.AppendLine("diretor não encontrado (a névoa não some na queda)");

                // ---- RASTRO: a rastejante reage a quem passa (pedido de 18/12/2026). O campo fica na camada; as fontes na
                // Clear (pivô nos pés) e na criatura. Fontes de execuções anteriores são reaproveitadas.
                if (creep != null)
                {
                    var wf = creep.gameObject.AddComponent<FX.FogWakeField>();
                    var wso = new SerializedObject(wf);
                    wso.FindProperty("mapShader").objectReferenceValue = Shader.Find("Hidden/TheDelivery/FogWakeMap");
                    wso.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"rastro: mapa {(wso.FindProperty("mapShader").objectReferenceValue != null ? "ok" : "SEM SHADER")}");
                    void Source(GameObject go, float radius, float strength, float fullSpeed, string what)
                    {
                        var src = go.GetComponent<FX.FogWakeSource>();
                        if (src == null) src = go.AddComponent<FX.FogWakeSource>();
                        src.radius = radius; src.strength = strength; src.fullSpeed = fullSpeed;
                        EditorUtility.SetDirty(src);
                        log.AppendLine($"rastro: fonte em {what} ({go.name}, raio {radius} m)");
                    }
                    var player = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Player.PlayerController>(true)).FirstOrDefault();
                    if (player != null) Source(player.gameObject, 0.85f, 1f, 2.6f, "Clear");
                    else log.AppendLine("rastro: PlayerController não encontrado");
                    var creature = director != null ? new SerializedObject(director).FindProperty("creatureObject").objectReferenceValue as GameObject : null;
                    if (creature != null && creature.scene == scene) Source(creature, 1.15f, 1.15f, 3.6f, "criatura");
                    else log.AppendLine("rastro: criatura fora da cena (sem fonte)");
                }

                // ---- VERMELHO DO KILLER (pedido de 18/12/2026): quando ele aparece, névoa e luzes vão ao vermelho aos poucos
                {
                    var killer = director != null ? new SerializedObject(director).FindProperty("creatureObject").objectReferenceValue as GameObject : null;
                    var red = rootGo.AddComponent<NightmareKillerRed>();
                    var rso = new SerializedObject(red);
                    rso.FindProperty("director").objectReferenceValue = director;
                    rso.FindProperty("killer").objectReferenceValue = killer;
                    var cl = finish != null ? finish.GetComponentsInChildren<Light>(true).Where(l => !l.name.StartsWith("Fill_") && (l.type == LightType.Point || l.type == LightType.Spot)).ToArray() : new Light[0];
                    var moons = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)).Where(l => l.type == LightType.Directional).ToArray();
                    void Fill(string prop, Light[] ls)
                    {
                        var p = rso.FindProperty(prop); p.arraySize = ls.Length;
                        for (int i = 0; i < ls.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = ls[i];
                    }
                    Fill("lights", cl);
                    Fill("moonLights", moons);
                    rso.FindProperty("creep").objectReferenceValue = creep != null ? creep.GetComponent<FX.CreepingFogLightFollow>() : null;
                    rso.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"vermelho do killer: killer {(killer != null ? killer.name : "AUSENTE")}, {cl.Length} calhas, {moons.Length} lua(s), " +
                                   $"rastejante {(rso.FindProperty("creep").objectReferenceValue != null ? "ok" : "AUSENTE")}");
                }

                AssetDatabase.SaveAssets();
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena salva");
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        /// <summary>
        /// A névoa rastejante: o Pure Volumetric Fog (BK) só como camada baixa (até ~1,1 m, cheia nos tornozelos), com
        /// ruído na escala do corredor e vento descendo rumo à beira. O plugin exige um Terrain: entra um PLANO e
        /// INVISÍVEL (sem colisor, sem desenho) no nível do piso, só como fonte de altura/limites. Ele não recebe as
        /// calhas (só sol/ambiente): ambiente baixo, para ela ser uma bruma escura que a névoa iluminada (desenhada
        /// depois, antes do pós) clareia perto das lâmpadas e engole longe delas.
        /// </summary>
        private static void BuildCreepingLayer(Transform root, float x0, float x1, float fy, float za, float zb, StringBuilder log)
        {
            var td = AssetDatabase.LoadAssetAtPath<TerrainData>(CreepTerrainPath);
            if (td == null) { td = new TerrainData(); AssetDatabase.CreateAsset(td, CreepTerrainPath); }
            const float pad = 0.3f, side = 1.4f;   // side: passa das paredes, para o esmaecer da borda ficar escondido atrás delas
            td.heightmapResolution = 33;
            td.size = new Vector3((x1 - x0) + 2f * side, 1f, (zb - za) + 2f * pad);
            td.SetHeights(0, 0, new float[td.heightmapResolution, td.heightmapResolution]);
            EditorUtility.SetDirty(td);
            var tgo = Terrain.CreateTerrainGameObject(td);
            tgo.name = "RasteiraTerrainInvisivel";
            var tc = tgo.GetComponent<TerrainCollider>(); if (tc != null) Object.DestroyImmediate(tc);
            tgo.transform.SetParent(root, false);
            tgo.transform.position = new Vector3(x0 - side, fy, za - pad);
            var terrain = tgo.GetComponent<Terrain>();
            terrain.drawHeightmap = false; terrain.drawTreesAndFoliage = false;
            terrain.shadowCastingMode = ShadowCastingMode.Off; terrain.drawInstanced = false;
            GameObjectUtility.SetStaticEditorFlags(tgo, 0);

            var fogGo = new GameObject("RasteiraPure");
            fogGo.transform.SetParent(root, false);
            var fog = fogGo.AddComponent<BKPureNature.PureVolumetricFog>();
            var so = new SerializedObject(fog);
            void F(string n, float v) { var p = so.FindProperty(n); if (p == null) log.AppendLine($"campo ausente: {n}"); else if (p.propertyType == SerializedPropertyType.Integer) p.intValue = Mathf.RoundToInt(v); else p.floatValue = v; }
            void B(string n, bool v) { var p = so.FindProperty(n); if (p == null) log.AppendLine($"campo ausente: {n}"); else p.boolValue = v; }
            void C(string n, Color v) { var p = so.FindProperty(n); if (p == null) log.AppendLine($"campo ausente: {n}"); else p.colorValue = v; }
            var tl = so.FindProperty("terrains"); tl.arraySize = 1; tl.GetArrayElementAtIndex(0).objectReferenceValue = terrain;
            B("findActiveTerrainsAutomatically", false);
            F("horizontalPadding", 0.3f); F("bottomPadding", 0.3f); F("topPadding", 0.8f); F("terrainEdgeFade", 0.35f); F("terrainFollow", 0f);
            F("density", CreepDensity); F("groundFogHeight", CreepHeight); F("topSoftness", 0.1f);
            // O shader trava o passo do raio em >= 2 m e borra o ruído pelo tamanho do passo (feito para paisagem): com
            // poucos passos os fiapos viram uma mancha lisa e parada. Por isso: alcance curto + MUITOS passos (passo
            // ~0,45 m) + filtro de ruído mínimo e mip bias negativo — o ruído fica nítido e o vento mostra ela rastejando.
            // cobertura baixa: o ruído ABRE buracos onde passa da cobertura (sonda NoisePattern com 0,55: quase nenhum
            // buraco, véu liso); com 0,3 cerca de metade vira vão e sobram fiapos
            F("noiseTextureResolution", CreepNoise); F("largeNoiseScale", 4.5f); F("detailNoiseScale", 1.8f);
            F("noiseAmount", 1f); F("noiseFloor", 0.4f); F("noiseContrast", 2.0f); F("noiseStrength", 3f); F("noiseCoverage", 0.42f);
            F("noiseHeightDistortion", 0.7f); F("verticalNoiseShear", 0.035f);
            F("noiseFilterScale", 0.25f); F("noiseMipBias", -1f);
            so.FindProperty("windDirection").vector2Value = new Vector2(0.15f, -0.99f);
            F("windSpeed", CreepWind);
            B("useSceneDepth", true);
            F("maximumRaySteps", 128); F("minimumRaySteps", 64); F("targetStepLength", 2f);
            F("maximumFogDistance", CreepDistance); F("nearFadeDistance", 0.3f); F("farFadeStart", 0.6f);
            B("followSceneFogColor", false); C("fogColor", new Color(0.70f, 0.73f, 0.80f));   // cor original (o cinza 0,68 de 18/12 foi desfeito a pedido)
            B("followSceneAmbientColor", false); C("ambientColor", new Color(0.25f, 0.26f, 0.31f));
            F("ambientStrength", 1f); F("ambientShadowStrength", 0f);
            F("sunStrength", 0f); F("sunScattering", 0f);
            B("enableVolumetricShadows", false); B("terrainCastsFogShadows", false); B("useUnityRealtimeShadows", false);
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"rasteira (Pure): terrain {td.size} em {tgo.transform.position}, altura {CreepHeight} m, densidade {CreepDensity}, vento {CreepWind} m/s");
        }

        private static void EnsureRendererFeature(StringBuilder log)
        {
            var data = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RendererPath);
            if (data == null) { log.AppendLine("PC_Renderer não encontrado"); return; }
            var existing = data.rendererFeatures.OfType<VolumetricFogRendererFeature>().FirstOrDefault();
            if (existing != null) { existing.Create(); EditorUtility.SetDirty(existing); AssetDatabase.SaveAssets(); log.AppendLine("renderer feature já existia no PC_Renderer"); return; }

            var feature = ScriptableObject.CreateInstance<VolumetricFogRendererFeature>();
            feature.name = "VolumetricFog";
            AssetDatabase.AddObjectToAsset(feature, data);
            AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out _, out long localId);
            var so = new SerializedObject(data);
            var list = so.FindProperty("m_RendererFeatures");
            var map = so.FindProperty("m_RendererFeatureMap");
            list.arraySize++; list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = feature;
            map.arraySize++; map.GetArrayElementAtIndex(map.arraySize - 1).longValue = localId;
            so.ApplyModifiedPropertiesWithoutUndo();
            feature.Create();                       // acha os shaders (Hidden/DownsampleDepth, Hidden/VolumetricFog) e guarda
            EditorUtility.SetDirty(feature); EditorUtility.SetDirty(data);
            AssetDatabase.SaveAssets();
            log.AppendLine($"renderer feature VolumetricFog adicionada ao PC_Renderer (id {localId})");
        }

        private static VolumeProfile BuildProfile(StringBuilder log, out VolumetricFogVolumeComponent fog)
        {
            if (!AssetDatabase.IsValidFolder(DataDir)) AssetDatabase.CreateFolder("Assets/_Project/Settings", "NightmareFog");
            var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(ProfilePath);
            if (profile == null) { profile = ScriptableObject.CreateInstance<VolumeProfile>(); AssetDatabase.CreateAsset(profile, ProfilePath); }
            if (!profile.TryGet(out fog))
            {
                fog = profile.Add<VolumetricFogVolumeComponent>(true);
                fog.name = "VolumetricFog";
                AssetDatabase.AddObjectToAsset(fog, profile);
            }
            fog.SetAllOverridesTo(true);
            fog.enabled.value = true;
            fog.distance.value = Distance;
            fog.enableGround.value = false;
            fog.density.value = Density;
            fog.attenuationDistance.value = AttenuationDistance;
            fog.enableAPVContribution.value = false;
            fog.enableMainLightContribution.value = false;     // a direcional é a lua do abismo: não entra no corredor
            fog.enableAdditionalLightsContribution.value = true;
            fog.maxSteps.value = MaxSteps;
            fog.blurIterations.value = Blur;
            EditorUtility.SetDirty(fog); EditorUtility.SetDirty(profile);
            AssetDatabase.SaveAssets();
            log.AppendLine($"perfil {ProfilePath}: distância {Distance}, densidade {Density}, atenuação {AttenuationDistance} m, {MaxSteps} passos");
            return profile;
        }
    }
}
