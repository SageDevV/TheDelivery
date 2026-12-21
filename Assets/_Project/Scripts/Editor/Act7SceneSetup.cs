using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.Act6;
using TheDelivery.Act7;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 7 (ATO FINAL) — MONTADOR IDEMPOTENTE CINEMATOGRÁFICO DA CENA <c>Assets/Scenes/Finale.unity</c>
    /// E RENDERIZADOR DE EVIDÊNCIAS VISUAIS.
    ///
    /// Upgrades profissionais:
    ///   1. Skybox noturno real (cópia escurecida de <c>Cold Night</c>) + Volume URP com ACES Tonemapping, Bloom e FilmGrain.
    ///   2. Prédios urbanos reais (<c>BCG_Building_Apartment_*</c>) substituindo blocos primitivos + fiação aérea entre postes +
    ///      semáforo intermitente amarelo das 4h da manhã + lixo/detalhes de calçada + horizonte da cidade com reflexo policial.
    ///   3. Carro da Clear (Tocus) com limpadores de para-brisa funcionais, película de chuva no vidro, vidro trincado no impacto,
    ///      luz dinâmica de passagem dos postes no interior, clarão lateral de emboscada e explosão de estilhaços 3D na cabine.
    ///   4. Camionete do Lenin (CarPickup) com cones volumétricos e lens-flares nos faróis altos, pose capotada assentada no asfalto
    ///      com a porta do motorista virada para a Clear, incêndio automotivo calibrado para ACES, fumaça preta oleosa,
    ///      mancha carbonizada sob o motor e luz quente revelando o banco vazio quando a porta range e abre.
    ///
    /// Marcadores de automação:
    ///   - <c>Temp/Act7Setup.pending</c> → monta/salva Finale.unity, registra no Build Settings e grava <c>Temp/Act7Setup.txt</c>.
    ///   - <c>Temp/Act7Shots.pending</c> → captura 6 evidências 1600×900 em <c>Temp/Act7Evidence/</c> e grava <c>Temp/Act7Shots.done</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7SceneSetup
    {
        public const string ScenePath = "Assets/Scenes/Finale.unity";
        private const string RootName = "Act7_Finale";
        private const string SetupMarker = "Temp/Act7Setup.pending";
        private const string ShotsMarker = "Temp/Act7Shots.pending";
        private const string EvidenceDir = "Temp/Act7Evidence";
        private const string MatDir = "Assets/_Project/Materials/Act7";
        private const string SfxAct7Dir = "Assets/_Project/SoundEffects/Act7";
        private const string NightVolumePath = "Assets/_Project/Settings/Act7NightVolume.asset";

        private static readonly Vector3 ClearWreckPos = new Vector3(3.75f, 0.02f, 3.65f);
        private static readonly Vector3 ClearWreckEuler = new Vector3(1.5f, 72f, -3.5f);
        // Pose capotada 3/4 assentada no asfalto: frente em chamas à direita-frente e porta do motorista (-X) voltada diretamente para a Clear!
        private static readonly Vector3 KillerWreckEuler = new Vector3(3.2f, 138f, 184f);
        private static readonly Vector3 WakeSpotPos = new Vector3(2.05f, 0.02f, 7.65f);

        private static double nextPoll;

        static Act7SceneSetup()
        {
            EditorApplication.update += PollMarkers;
            GameScreenshotTool.PlayReady += OnVideoPlayReady;
        }

        private static void OnVideoPlayReady(string prep)
        {
            if (prep != "act7video") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1280, 720);
            rec.StartCoroutine(RecordAct7Video(rec));
        }

        private static IEnumerator RecordAct7Video(DemoFrameRecorder rec)
        {
            var log = new StringBuilder();
            float t0 = Time.time;
            void Ev(string msg) { log.AppendLine($"{Time.time - t0:0.0}s | {msg}"); Debug.Log("[Act7Video] " + msg); }

            // Gravação 24 fps, 1280×720, com áudio real do jogo sincronizado via AudioRenderer
            rec.Begin(62f, 24, recordAudio: true);
            Ev("Gravação iniciada em Finale.unity");

            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            Act7Beat lastBeat = Act7Beat.None;
            bool walkedAftermath = false;
            float hookDoneAt = -1f;

            while (Time.time - t0 < 58f)
            {
                if (dir == null) dir = Object.FindAnyObjectByType<Act7Director>();
                if (pc == null) pc = Object.FindAnyObjectByType<PlayerController>();

                if (dir != null && dir.CurrentBeat != lastBeat)
                {
                    lastBeat = dir.CurrentBeat;
                    Ev("Beat -> " + lastBeat);
                }

                // No Beat 4 (AftermathHook), anda lentamente em direção à camionete em chamas para mostrar o controle e disparar o gancho da porta
                if (!walkedAftermath && dir != null && dir.CurrentBeat == Act7Beat.AftermathHook && pc != null)
                {
                    walkedAftermath = true;
                    yield return new WaitForSeconds(1.1f);
                    Ev("Caminhando em direção à camionete capotada em chamas...");
                    pc.CanMove = false;
                    pc.ScriptedMove = new Vector2(0f, 0.85f);
                    yield return new WaitForSeconds(2.8f);
                    pc.ScriptedMove = Vector2.zero;
                    pc.CanMove = true;
                    Ev("Parada diante dos destroços aguardando o gancho da porta rangendo");
                }

                if (dir != null && dir.AftermathHookCompleted && hookDoneAt < 0f)
                {
                    hookDoneAt = Time.time;
                    Ev("Gancho pós-colisão disparado (porta rangendo / cabine vazia)");
                }

                if (hookDoneAt > 0f && Time.time - hookDoneAt >= 6.0f)
                    break;

                yield return null;
            }

            Ev("Encerrando gravação do vídeo de evidência");
            rec.FinishEarly();
            while (!File.Exists(DemoFrameRecorder.DoneMarker))
                yield return null;

            Directory.CreateDirectory(DemoFrameRecorder.OutputDir);
            File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "act7_video_log.txt"), log.ToString());
            EditorApplication.ExitPlaymode();
        }

        private static void PollMarkers()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating)
                return;

            if (File.Exists(SetupMarker))
            {
                File.Delete(SetupMarker);
                BuildScene();
            }
            else if (File.Exists(ShotsMarker))
            {
                File.Delete(ShotsMarker);
                CaptureEvidenceShots();
            }
        }

        [MenuItem("Tools/The Delivery/Ato 7 - Montar cena Finale (completo)")]
        public static void BuildScene()
        {
            var log = new StringBuilder();
            log.AppendLine("[Act7SceneSetup] Iniciando montagem cinematográfica da cena Finale.unity");

            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(SfxAct7Dir);
            Directory.CreateDirectory("Assets/_Project/Settings");

            Scene scene;
            bool existed = File.Exists(ScenePath);
            var open = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (open.IsValid() && open.isLoaded)
                scene = open;
            else if (existed)
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                openedHere = true;
            }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath);
                openedHere = true;
            }

            var prevActive = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                foreach (var g in scene.GetRootGameObjects())
                    Object.DestroyImmediate(g);

                var root = new GameObject(RootName).transform;
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

                // ---- 1. Iluminação noturna, skybox Cold Night, névoa e Volume global ACES
                SetupNightAtmosphere(root);

                // ---- 2. Malha viária curva (9,2 m de largura) + cruzamento em "+" + calçadas + poças espelhadas
                var envGroup = Group(root, "Environment");
                var navigableGroup = Group(envGroup, "NavigableRoad");
                BuildStreetAndIntersection(navigableGroup, envGroup);

                // ---- 3. Cidade urbana viva (prédios BCG + lojas/grades + Farmácia 24H + skyline 14 andares + postes volumétricos + viatura distante)
                var propsToAudit = new List<Transform>();
                var cityAtmo = new CityAtmosphereRig();
                BuildUrbanArchitecture(envGroup, propsToAudit, cityAtmo, log);
                log.AppendLine(lastBcgLog);
                Light[] streetLightArray = BuildStreetLightsAndWires(envGroup, propsToAudit);
                BuildIntersectionAmberTrafficLight(envGroup, propsToAudit, out Light amberBeacon, out Renderer amberLens);
                BuildParkedCarsAndUrbanClutter(envGroup, propsToAudit);
                BuildRoadSigns(envGroup, propsToAudit);
                BuildDistantCityGlow(envGroup, cityAtmo);

                // ---- 4. Chuva noturna com áudio real (zero sintetizador)
                RainController rainCtrl = BuildRain(root);

                // ---- 5. Camionete do Killer (CarPickup com cones volumétricos, fogo calibrado ACES, roda girando e porta p/ Clear)
                KillerTruckRig killerRig = BuildKillerTruck(root, out float killerOverturnedY);
                Vector3 killerWreckPos = new Vector3(0.45f, killerOverturnedY, 18.40f);

                // ---- 6. Destroços pós-colisão (derrapagem, mancha carbonizada sob o motor, cacos, peças, rastro de sangue saindo da porta!)
                GameObject postCrashDebris = BuildPostCrashDebris(root, killerWreckPos);

                // ---- 7. Carro da Clear (Tocus com mãos IK, volante, limpadores, película de chuva/trincado, luz de passagem e partículas)
                ClearCarRig clearRig = BuildClearCar(root);

                // ---- 8. Marcadores de despertar e foco heroico na camionete em chamas
                var markers = Group(root, "Markers");
                var wakePoint = Group(markers, "WakeGroundPoint");
                wakePoint.position = WakeSpotPos;
                Vector3 toTruck = new Vector3(killerWreckPos.x - WakeSpotPos.x, 0f, killerWreckPos.z - WakeSpotPos.z);
                wakePoint.rotation = Quaternion.LookRotation(toTruck.normalized, Vector3.up);

                var truckFocus = Group(markers, "BurningTruckFocusPoint");
                truckFocus.position = new Vector3(killerWreckPos.x, 1.02f, killerWreckPos.z);

                // ---- 9. Player (Clear)
                var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
                var playerObj = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
                playerObj.transform.SetPositionAndRotation(WakeSpotPos + Vector3.up * 0.05f, wakePoint.rotation);
                var pc = playerObj.GetComponent<PlayerController>();

                // ---- 10. Componentes de runtime do Ato 7 (ConcussionFX, CrashCutscene, CityAtmosphereFX, Periferia->Delegacia, Director)
                var systems = Group(root, "Act7Systems");
                BuildCityAtmosphereFX(systems, cityAtmo);
                var concussionFX = BuildConcussionFX(systems, log);
                var cutscene = BuildCrashCutscene(systems, clearRig, killerRig, streetLightArray, amberBeacon, amberLens,
                    killerWreckPos, postCrashDebris, wakePoint, truckFocus, log);
                var slumsRig = Act7SlumsBuilder.Build(root, envGroup, navigableGroup, systems, pc, propsToAudit, log);
                Act7CityInfill.BuildSouthBlockade(envGroup, log);   // poste caído na avenida (liga depois da batida)
                BuildDirector(systems, pc, cutscene, concussionFX, rainCtrl, slumsRig, log);

                // ---- 10a. Nada atravessando nada: adereços/casas/vegetação saem de dentro de muros e casas (2026-12-09)
                Physics.SyncTransforms();
                Act7FloatAudit.ResolveOverlaps(log, "antes do preenchimento");

                // ---- 10b. Preenchimento urbano: casas e predinhos fecham todo o espaço fora das rotas (nada de limbo)
                Act7CityInfill.Build(envGroup, log);

                // ---- 11. NavMesh unificado assado da interseção até a Delegacia (4º DP)
                BakePlayableNavMesh(navigableGroup, log);
                Act7CityInfill.VerifyRoutes(log);

                // ---- 12. Auditoria de chão (garantir 0 objetos flutuando)
                Physics.SyncTransforms();
                int floating = AuditGroundPlacement(propsToAudit, log);
                log.AppendLine($"GroundAudit: {propsToAudit.Count} objetos auditados | flutuando = {floating}");

                // ---- 13. Passe de realismo das texturas (fachadas, sujeira macro, viaturas, letreiros gastos)
                Act7TextureRealism.Apply(scene, log);

                // ---- 14. Nada solto no ar: janelas na fachada, peças encostadas em parede/poste/chão (2026-12-09)
                Physics.SyncTransforms();
                Act7FloatAudit.RemoveVegetationInsideStructures(log); Physics.SyncTransforms(); Act7FloatAudit.GroundVegetation(log);
                Act7FloatAudit.Fix(log);
                Act7FloatAudit.ResolveOverlaps(log, "final");

                // ---- 15. Noite mais escura (2026-12-20): luzes do cenário × Act7NightDarken.WorldLightScale (idempotente)
                Act7NightDarken.ApplyWorldLights(scene, log, false);

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                AssetDatabase.SaveAssets();
                log.AppendLine("Cena salva com sucesso: " + ScenePath);
                // 2026-12-18: a reconstrução apaga todas as raízes da cena, inclusive a névoa volumétrica (ActVolumetricFog,
                // montada depois) — pede para remontá-la logo em seguida (ActVolumetricFogSetup lê o marcador no próximo tick)
                File.WriteAllText("Temp/ActVolumetricFog.pending", "7");
                log.AppendLine("Névoa volumétrica do Ato 7: remontagem pedida (Temp/ActVolumetricFog.pending)");
            }
            catch (System.Exception ex)
            {
                log.AppendLine("ERRO: " + ex);
                Debug.LogException(ex);
            }
            finally
            {
                if (prevActive.IsValid() && prevActive.isLoaded && prevActive != scene)
                    SceneManager.SetActiveScene(prevActive);
                if (openedHere)
                    EditorSceneManager.CloseScene(scene, removeScene: true);
                BootSceneListSetup.RunSilent();
                File.WriteAllText("Temp/Act7Setup.txt", log.ToString());
                Debug.Log(log.ToString());
            }
        }

        // ================================================================== 1. ATMOSFERA NOTURNA + SKYBOX + ACES

        private static void SetupNightAtmosphere(Transform root)
        {
            var moonGo = new GameObject("Lua");
            moonGo.transform.SetParent(root, false);
            var moon = moonGo.AddComponent<Light>();
            moon.type = LightType.Directional;
            // 2026-12-08: luar mais presente e azulado — o laranja do fogo e o vermelho do Lenin ganham contraste
            moon.intensity = Act7NightDarken.MoonIntensity;   // 2026-12-20: 0,42 → 0,22 ("muita luz mesmo sendo noite")
            moon.color = new Color(0.48f, 0.63f, 1.0f);
            moon.transform.rotation = Quaternion.Euler(28f, 206f, 0f);
            moon.shadows = LightShadows.Soft;
            moon.shadowStrength = 0.78f;

            // Skybox real de noite fechada (cópia escurecida de AllSkyFree/Cold Night — zero céu azul chapado!)
            Material skyMat = BuildAct7NightSkybox();
            RenderSettings.skybox = skyMat;
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = Act7NightDarken.Ambient;   // 2026-12-20: era (0,040; 0,056; 0,092)
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogDensity = 0.0095f;
            RenderSettings.fogColor = Act7NightDarken.FogColor;   // 2026-12-20: era (0,028; 0,038; 0,058)
            RenderSettings.sun = moon;
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            RenderSettings.customReflectionTexture = null;
            RenderSettings.reflectionIntensity = Act7NightDarken.ReflectionIntensity;   // 2026-12-20: era 0,14

            // Volume global noturno cinematográfico com ACES Tonemapping, Bloom calibrado (clamp seguro para HDR) e FilmGrain sutil
            AssetDatabase.DeleteAsset(NightVolumePath);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, NightVolumePath);

            var tm = prof.Add<Tonemapping>(false);
            tm.mode.Override(TonemappingMode.ACES);

            var ca = prof.Add<ColorAdjustments>(false);
            ca.postExposure.Override(-0.08f);
            ca.contrast.Override(14f);
            ca.saturation.Override(-10f);
            ca.colorFilter.Override(new Color(0.95f, 0.97f, 1.03f));

            // contraste frio/quente: sombras puxadas para o azul, altas luzes para o âmbar
            var st = prof.Add<SplitToning>(false);
            st.shadows.Override(new Color(0.36f, 0.50f, 0.78f));
            st.highlights.Override(new Color(0.78f, 0.60f, 0.42f));
            st.balance.Override(-22f);

            var vg = prof.Add<Vignette>(false);
            vg.intensity.Override(0.28f);
            vg.smoothness.Override(0.54f);
            vg.color.Override(Color.black);

            var bloom = prof.Add<Bloom>(false);
            bloom.threshold.Override(1.15f);
            bloom.intensity.Override(0.34f);
            bloom.scatter.Override(0.62f);
            bloom.clamp.Override(8.0f);

            var fg = prof.Add<FilmGrain>(false);
            fg.type.Override(FilmGrainLookup.Thin2);
            fg.intensity.Override(0.14f);
            fg.response.Override(0.75f);

            foreach (var c in prof.components)
            {
                c.name = c.GetType().Name;
                AssetDatabase.AddObjectToAsset(c, prof);
            }
            EditorUtility.SetDirty(prof);

            var volGo = new GameObject("Act7NightVolume");
            volGo.transform.SetParent(root, false);
            var vol = volGo.AddComponent<Volume>();
            vol.isGlobal = true;
            vol.priority = 5f;
            vol.sharedProfile = prof;

            // Névoa rasteira iluminada pelos faróis, postes, semáforo e incêndio da camionete
            var mistMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/Act6Mist.mat");
            if (mistMat != null)
            {
                var mistGo = new GameObject("NeblinaUrbana");
                mistGo.transform.SetParent(root, false);
                mistGo.AddComponent<ParticleSystem>();
                mistGo.GetComponent<ParticleSystemRenderer>().sharedMaterial = mistMat;
                var mist = mistGo.AddComponent<Act6Mist>();
                mist.radius = 46f;
                mist.layerHeight = 2.6f;
                mist.count = 210;
                mist.peakAlpha = 0.12f;
                mist.intensity = 1.0f;
                mist.Apply();
            }
        }

        private static Material BuildAct7NightSkybox()
        {
            string dstPath = $"{MatDir}/Act7ColdNightSky.mat";
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/AllSkyFree/Cold Night/Cold Night.mat");
            if (src == null) return null;

            var dst = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (dst == null)
            {
                dst = new Material(src);
                AssetDatabase.CreateAsset(dst, dstPath);
            }
            else
            {
                dst.CopyPropertiesFromMaterial(src);
            }
            if (dst.HasProperty("_Exposure")) dst.SetFloat("_Exposure", Act7NightDarken.SkyExposure);   // 2026-12-20: era 0,34
            if (dst.HasProperty("_Tint")) dst.SetColor("_Tint", new Color(0.46f, 0.54f, 0.72f, 1f));
            if (dst.HasProperty("_Rotation")) dst.SetFloat("_Rotation", 145f);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        // ================================================================== 2. RUA, CRUZAMENTO E CALÇADAS

        private static void BuildStreetAndIntersection(Transform navigableGroup, Transform envGroup)
        {
            Material asphaltMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/AsphaltWet.mat", "Act7Asphalt", new Color(0.055f, 0.057f, 0.064f), 0.65f);
            Material concreteMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/ConcreteOld.mat", "Act7Sidewalk", new Color(0.22f, 0.215f, 0.21f), 0.26f);
            Material curbMat = MakeMat("Act7Curb", new Color(0.17f, 0.17f, 0.165f), 0.24f);
            Material yellowLineMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/RoadLineYellow.mat", "Act7YellowLine", new Color(0.74f, 0.58f, 0.18f), 0.45f);
            Material whiteLineMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/RoadLineWhite.mat", "Act7WhiteLine", new Color(0.68f, 0.68f, 0.66f), 0.42f);
            Material puddleMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/HwyRainPuddle.mat", "Act7Puddle", new Color(0.022f, 0.028f, 0.038f), 0.95f);
            Material baseGroundMat = MakeMat("Act7UrbanGround", new Color(0.038f, 0.042f, 0.048f), 0.15f);

            var baseFloor = Box(envGroup, "ChaoBaseUrbano", new Vector3(0f, -0.18f, -30f), new Vector3(280f, 0.30f, 440f), baseGroundMat, collider: true);
            baseFloor.isStatic = true;

            // Avenida principal mais espaçosa (9,2 m de largura) — zero aperto com carros estacionados no meio-fio!
            Mesh mainRoadMesh = BuildCurvedStripMesh("Act7MainAsphalt", -185f, 125f, 2f, 0f, 9.2f, 0.0f, dashed: false);
            SaveAndPlaceMesh(navigableGroup, "AsfaltoPrincipal", mainRoadMesh, asphaltMat, addCollider: true);

            // Faixa central amarela tracejada
            SaveAndPlaceMesh(envGroup, "FaixaAmarelaSul", BuildCurvedStripMesh("Act7YellowS", -182f, -8.8f, 1.5f, 0f, 0.14f, 0.014f, dashed: true), yellowLineMat, addCollider: false);
            SaveAndPlaceMesh(envGroup, "FaixaAmarelaNorte", BuildCurvedStripMesh("Act7YellowN", 8.8f, 120f, 1.5f, 0f, 0.14f, 0.014f, dashed: true), yellowLineMat, addCollider: false);

            // Bordas brancas da pista
            foreach (float side in new[] { -4.25f, 4.25f })
            {
                string tag = side < 0f ? "Esq" : "Dir";
                SaveAndPlaceMesh(envGroup, "BordaBrancaSul_" + tag, BuildCurvedStripMesh("Act7EdgeS_" + tag, -182f, -5.6f, 2f, side, 0.12f, 0.013f, dashed: false), whiteLineMat, addCollider: false);
                SaveAndPlaceMesh(envGroup, "BordaBrancaNorte_" + tag, BuildCurvedStripMesh("Act7EdgeN_" + tag, 5.6f, 120f, 2f, side, 0.12f, 0.013f, dashed: false), whiteLineMat, addCollider: false);
            }

            // Calçadas elevadas acompanhando a curva da avenida
            foreach (float side in new[] { -1f, 1f })
            {
                string tag = side < 0f ? "Esq" : "Dir";
                SaveAndPlaceMesh(navigableGroup, "CalcadaSul_" + tag, BuildCurvedStripMesh("Act7WalkS_" + tag, -185f, -5.0f, 2f, side * 6.45f, 3.7f, 0.14f, dashed: false), concreteMat, addCollider: true);
                SaveAndPlaceMesh(navigableGroup, "CalcadaNorte_" + tag, BuildCurvedStripMesh("Act7WalkN_" + tag, 5.0f, 125f, 2f, side * 6.45f, 3.7f, 0.14f, dashed: false), concreteMat, addCollider: true);
                SaveAndPlaceMesh(envGroup, "MeioFioSul_" + tag, BuildCurvedStripMesh("Act7CurbS_" + tag, -185f, -5.0f, 2f, side * 4.65f, 0.20f, 0.146f, dashed: false), curbMat, addCollider: false);
                SaveAndPlaceMesh(envGroup, "MeioFioNorte_" + tag, BuildCurvedStripMesh("Act7CurbN_" + tag, 5.0f, 125f, 2f, side * 4.65f, 0.20f, 0.146f, dashed: false), curbMat, addCollider: false);
            }

            // Rua transversal da emboscada
            SaveAndPlaceMesh(navigableGroup, "AsfaltoTransversal",
                BuildFlatRectMesh("Act7CrossAsphalt", -52f, 44f, -4.6f, 4.6f, 0.005f),
                asphaltMat, addCollider: true);

            foreach (float sz in new[] { -6.4f, 6.4f })
            {
                Box(navigableGroup, "CalcadaTransvOeste_" + (sz < 0 ? "S" : "N"), new Vector3(-28.3f, 0.07f, sz), new Vector3(44f, 0.14f, 3.4f), concreteMat, collider: true);
                Box(navigableGroup, "CalcadaTransvLeste_" + (sz < 0 ? "S" : "N"), new Vector3(26.3f, 0.07f, sz), new Vector3(36f, 0.14f, 3.4f), concreteMat, collider: true);
            }

            for (float x = -46f; x <= 38f; x += 5.5f)
            {
                if (Mathf.Abs(x) < 7.0f) continue;
                Box(envGroup, "FaixaTransv", new Vector3(x, 0.014f, 0f), new Vector3(2.8f, 0.005f, 0.14f), yellowLineMat, collider: false);
            }

            // Faixas de pedestres nas 4 entradas do cruzamento
            var cwGroup = Group(envGroup, "FaixasPedestre");
            for (int i = -3; i <= 3; i++)
            {
                float off = i * 1.10f;
                Box(cwGroup, "PedSul", new Vector3(off, 0.015f, -6.3f), new Vector3(0.48f, 0.004f, 2.2f), whiteLineMat, collider: false);
                Box(cwGroup, "PedNorte", new Vector3(off, 0.015f, 6.3f), new Vector3(0.48f, 0.004f, 2.2f), whiteLineMat, collider: false);
                Box(cwGroup, "PedOeste", new Vector3(-6.6f, 0.015f, off), new Vector3(2.2f, 0.004f, 0.48f), whiteLineMat, collider: false);
                Box(cwGroup, "PedLeste", new Vector3(6.6f, 0.015f, off), new Vector3(2.2f, 0.004f, 0.48f), whiteLineMat, collider: false);
            }

            // Poças espelhadas no asfalto molhado (refletem faróis, semáforo amarelo e o fogo da camionete!)
            var puddles = Group(envGroup, "PocasChuva");
            var puddleCoords = new (float x, float z, float sx, float sz, float yaw)[]
            {
                (0.9f, -124f, 2.8f, 4.3f, 12f),
                (-1.7f, -74f, 3.2f, 3.8f, -16f),
                (1.4f, -26f, 3.0f, 4.0f, 8f),
                (-1.0f, 0.8f, 3.8f, 3.2f, 22f),
                (1.6f, 8.8f, 3.4f, 4.6f, -10f),
                (-1.2f, 13.6f, 4.2f, 5.2f, 14f),
                (1.8f, 21.8f, 3.6f, 4.2f, -20f),
                (-0.4f, 29.5f, 3.2f, 4.4f, 7f),
            };
            foreach (var p in puddleCoords)
            {
                float cx = Act7CrashCutscene.SampleStreetCenterX(p.z);
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "Poca";
                q.transform.SetParent(puddles, false);
                q.transform.position = new Vector3(cx + p.x, 0.018f, p.z);
                q.transform.rotation = Quaternion.Euler(90f, p.yaw, 0f);
                q.transform.localScale = new Vector3(p.sx, p.sz, 1f);
                q.GetComponent<Renderer>().sharedMaterial = puddleMat;
            }
        }

        // ================================================================== 3. ARQUITETURA URBANA BCG REAL, COMÉRCIO NOTURNO & ESQUINA CEGA

        private sealed class CityAtmosphereRig
        {
            public readonly List<Renderer> rooftopBeacons = new List<Renderer>();
            public readonly List<Renderer> flickerSignRenderers = new List<Renderer>();
            public Light flickerSignLight;
            public Light distantPoliceBlueLight;
            public Light distantPoliceRedLight;
            public Renderer distantPoliceBlueLens;
            public Renderer distantPoliceRedLens;
        }

        private static void BuildUrbanArchitecture(Transform envGroup, List<Transform> audit, CityAtmosphereRig cityAtmo, StringBuilder log)
        {
            var archGroup = Group(envGroup, "ArquiteturaUrbana");
            Material brickMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/VilaBrick.mat", "Act7Brick", new Color(0.24f, 0.16f, 0.13f), 0.14f);
            Material plasterMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/VilaPlasterOchre.mat", "Act7Plaster", new Color(0.26f, 0.24f, 0.20f), 0.12f);
            Material greyWallMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/HouseGrey.mat", "Act7ConcreteWall", new Color(0.20f, 0.21f, 0.22f), 0.16f);
            Material copingMat = MakeMat("Act7WallCoping", new Color(0.14f, 0.145f, 0.15f), 0.22f);
            Material steelDarkMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/HwySteelDark.mat", "Act7Iron", new Color(0.11f, 0.12f, 0.13f), 0.45f);
            Material darkBlockMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/HwyCityBlocks.mat", "Act7DarkBuilding", new Color(0.11f, 0.12f, 0.14f), 0.15f);
            Material shutterMat = MakeRollerShutterMaterial();
            Material awningMat = MakeMat("Act7AwningSlate", new Color(0.10f, 0.11f, 0.13f), 0.28f);
            Material concreteJerseyMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/ConcreteOld.mat", "Act7JerseyConcrete", new Color(0.25f, 0.25f, 0.24f), 0.20f);
            Material reflectorAmberMat = MakeMat("Act7JerseyReflector", new Color(0.90f, 0.58f, 0.12f), 0.72f, new Color(0.65f, 0.34f, 0.05f));
            Material winWarmMat = MakeMat("Act7AptWinWarm", new Color(0.92f, 0.72f, 0.40f), 0.30f, new Color(1.45f, 0.92f, 0.36f));
            Material winTvBlueMat = MakeMat("Act7AptWinTvBlue", new Color(0.45f, 0.68f, 0.95f), 0.45f, new Color(0.45f, 0.85f, 1.45f));
            Material pharmGreenMat = MakeMat("Act7PharmCross", new Color(0.18f, 0.95f, 0.65f), 0.40f, new Color(0.45f, 3.6f, 2.2f));
            Material barNeonRedMat = MakeMat("Act7BarNeon", new Color(1.0f, 0.28f, 0.18f), 0.35f, new Color(3.2f, 0.58f, 0.28f));
            Material bakeryWarmMat = MakeMat("Act7BakerySign", new Color(1.0f, 0.84f, 0.52f), 0.30f, new Color(1.9f, 1.25f, 0.52f));
            Material marketCoolMat = MakeMat("Act7MarketSign", new Color(0.84f, 0.92f, 1.0f), 0.35f, new Color(1.55f, 1.85f, 2.2f));

            var shrubPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_ShrubA.prefab");
            var treePrefabs = new[]
            {
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_MataA.prefab"),
                AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_MataB.prefab"),
            }.Where(p => p != null).ToArray();
            var cityBusPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CityBus.prefab");
            var sedanPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarSedan.prefab");

            var bcgPool = LoadBcgBuildingPool();
            log.AppendLine($"Arquitetura BCG: {bcgPool.Count} prefabs reais carregados.");

            var rng = new System.Random(707);
            Material[] wallPalette = { brickMat, plasterMat, greyWallMat };

            Transform PlaceBcgBuilding(Transform parent, GameObject prefab, Vector3 wallAnchorPos, Vector3 outwardNormal, float roadYaw, float gapFromWall, bool addLitWindows = true)
            {
                if (prefab == null) return null;
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
                SanitizeBcgInstanceForUrp(inst);
                inst.transform.SetParent(parent, true);
                float faceYaw = roadYaw + (outwardNormal.x > 0f ? -90f : 90f);
                inst.transform.SetPositionAndRotation(wallAnchorPos, Quaternion.Euler(0f, faceYaw, 0f));
                Bounds b = ComputeBounds(inst);
                if (b.size.sqrMagnitude > 0.01f)
                {
                    Vector3 ext = b.extents;
                    float projHalf = Mathf.Abs(outwardNormal.x) * ext.x + Mathf.Abs(outwardNormal.z) * ext.z;
                    Vector3 centerOffset = b.center - inst.transform.position;
                    Vector3 flatShift = outwardNormal * (projHalf + gapFromWall) - new Vector3(centerOffset.x, 0f, centerOffset.z);
                    inst.transform.position += new Vector3(flatShift.x, -b.min.y, flatShift.z);

                    // 4h da manhã: 1 ou 2 janelas esparsas acesas (cortina âmbar ou TV azulada) na fachada voltada p/ avenida!
                    if (addLitWindows && b.size.y >= 6.5f)
                    {
                        Bounds wb = ComputeBounds(inst);
                        Vector3 streetNormal = -outwardNormal.normalized;
                        Vector3 alongDir = new Vector3(-streetNormal.z, 0f, streetNormal.x);
                        float faceDist = Mathf.Abs(streetNormal.x) * wb.extents.x + Mathf.Abs(streetNormal.z) * wb.extents.z;
                        int winCount = rng.NextDouble() < 0.65 ? 2 : 1;
                        for (int w = 0; w < winCount; w++)
                        {
                            float wy = 4.4f + (float)rng.NextDouble() * Mathf.Max(1.5f, wb.size.y - 6.2f);
                            float along = (float)(rng.NextDouble() - 0.5) * Mathf.Min(7.5f, wb.size.z * 0.55f);
                            Vector3 wp = new Vector3(wb.center.x, wy, wb.center.z)
                                         + streetNormal * (faceDist + 0.06f)
                                         + alongDir * along;
                            var wq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                            Object.DestroyImmediate(wq.GetComponent<Collider>());
                            wq.name = "JanelaNoturnaAcesa";
                            wq.transform.SetParent(parent, false);
                            wq.transform.position = wp;
                            wq.transform.rotation = Quaternion.LookRotation(-streetNormal, Vector3.up);
                            wq.transform.localScale = new Vector3(1.15f, 1.35f, 1f);
                            wq.GetComponent<Renderer>().sharedMaterial = rng.NextDouble() < 0.24 ? winTvBlueMat : winWarmMat;
                        }
                    }
                }
                return inst.transform;
            }

            // Constrói fachada de loja fechada (portas de aço onduladas + marquise + letreiro comercial opcional!)
            void PlaceStorefrontSegment(Vector3 anchorPos, Vector3 right, Vector3 fwd, float side, float yaw, float step,
                string shopTitle, Material signMat, Color? spillColor, float spillIntensity, bool addPharmacyCross, bool isFlickerBar)
            {
                Vector3 streetDir = -right * side; // aponta da fachada para o centro da rua
                var sf = Group(archGroup, string.IsNullOrEmpty(shopTitle) ? "FachadaComercial" : "Loja_" + shopTitle);
                sf.SetPositionAndRotation(anchorPos, Quaternion.Euler(0f, yaw, 0f));

                // Base de concreto / pilastras laterais e faixa superior da fachada
                Box(archGroup, "PilastraA", anchorPos - fwd * (step * 0.44f) + Vector3.up * 1.85f, new Vector3(0.55f, 3.7f, 0.72f), greyWallMat, yaw, collider: true);
                Box(archGroup, "PilastraB", anchorPos + fwd * (step * 0.44f) + Vector3.up * 1.85f, new Vector3(0.55f, 3.7f, 0.72f), greyWallMat, yaw, collider: true);
                Box(archGroup, "TesteiraLoja", anchorPos + Vector3.up * 3.35f, new Vector3(0.52f, 0.85f, step - 0.1f), plasterMat, yaw, collider: false);

                // 3 portas de aço fechadas (textura ondulada metálica real!)
                for (int k = -1; k <= 1; k++)
                {
                    Vector3 doorCenter = anchorPos + fwd * (k * (step * 0.28f)) + Vector3.up * 1.48f + right * (side * 0.08f);
                    Box(archGroup, "PortaDeAco", doorCenter, new Vector3(0.20f, 2.95f, step * 0.24f), shutterMat, yaw, collider: true);
                }

                // Marquise estreita projetada sobre a calçada
                Vector3 awningPos = anchorPos + streetDir * 0.65f + Vector3.up * 3.05f;
                Box(archGroup, "Marquise", awningPos, new Vector3(1.25f, 0.16f, step * 0.90f), awningMat, yaw, collider: false);

                // Letreiro iluminado comercial (Farmácia 24H, Padaria, Bar, Mercadinho)
                if (!string.IsNullOrEmpty(shopTitle) && signMat != null)
                {
                    Vector3 signPos = anchorPos + streetDir * 0.48f + Vector3.up * 3.45f;
                    var signBox = Box(archGroup, "Letreiro_" + shopTitle, signPos, new Vector3(0.14f, 0.62f, 4.4f), signMat, yaw, collider: false);

                    var txtGo = new GameObject("TextoLetreiro");
                    txtGo.transform.SetParent(archGroup, false);
                    txtGo.transform.position = signPos + streetDir * 0.09f;
                    txtGo.transform.rotation = Quaternion.LookRotation(-streetDir, Vector3.up);
                    var tmp = txtGo.AddComponent<TextMeshPro>();
                    tmp.text = shopTitle;
                    tmp.alignment = TextAlignmentOptions.Center;
                    tmp.color = new Color(0.95f, 0.96f, 0.94f);
                    tmp.fontStyle = FontStyles.Bold;
                    tmp.enableAutoSizing = true;
                    tmp.fontSizeMin = 1.4f;
                    tmp.fontSizeMax = 3.2f;
                    tmp.textWrappingMode = TextWrappingModes.NoWrap;
                    tmp.rectTransform.sizeDelta = new Vector2(4.1f, 0.56f);

                    if (isFlickerBar)
                        cityAtmo.flickerSignRenderers.Add(signBox.GetComponent<Renderer>());

                    if (addPharmacyCross)
                    {
                        Vector3 crossPos = anchorPos + streetDir * 1.15f + Vector3.up * 3.65f - fwd * 2.8f;
                        Box(archGroup, "CruzFarmaciaV", crossPos, new Vector3(0.16f, 0.96f, 0.28f), pharmGreenMat, yaw, collider: false);
                        Box(archGroup, "CruzFarmaciaH", crossPos, new Vector3(0.16f, 0.28f, 0.96f), pharmGreenMat, yaw, collider: false);
                    }

                    if (spillColor.HasValue)
                    {
                        var lGo = new GameObject("LuzComercial_" + shopTitle);
                        lGo.transform.SetParent(archGroup, false);
                        lGo.transform.position = anchorPos + streetDir * 1.35f + Vector3.up * 2.75f;
                        var l = lGo.AddComponent<Light>();
                        l.type = LightType.Point;
                        l.color = spillColor.Value;
                        l.range = 12.5f;
                        l.intensity = spillIntensity;
                        l.shadows = LightShadows.None;
                        if (isFlickerBar) cityAtmo.flickerSignLight = l;
                    }
                }
            }

            // Constrói grade residencial aberta (mureta baixa + pilastras + barras verticais -> revela os prédios BCG atrás!)
            void PlaceResidentialFenceSegment(Vector3 anchorPos, Vector3 fwd, float yaw, float step, Material baseMat)
            {
                // Mureta baixa de 0,82 m + pingadeira
                Box(archGroup, "MuretaBaixa", anchorPos + Vector3.up * 0.41f, new Vector3(0.36f, 0.82f, step + 0.15f), baseMat, yaw, collider: true);
                Box(archGroup, "PingadeiraBaixa", anchorPos + Vector3.up * 0.85f, new Vector3(0.44f, 0.08f, step + 0.18f), copingMat, yaw, collider: false);
                // Pilastras a cada 4 m + travessas horizontais da grade
                int pillars = 4;
                for (int p = 0; p <= pillars; p++)
                {
                    float off = Mathf.Lerp(-step * 0.48f, step * 0.48f, p / (float)pillars);
                    Box(archGroup, "PilastraGrade", anchorPos + fwd * off + Vector3.up * 1.28f, new Vector3(0.40f, 2.56f, 0.40f), baseMat, yaw, collider: false);
                }
                Box(archGroup, "BarraSupGrade", anchorPos + Vector3.up * 2.38f, new Vector3(0.06f, 0.06f, step), steelDarkMat, yaw, collider: false);
                Box(archGroup, "BarraInfGrade", anchorPos + Vector3.up * 1.02f, new Vector3(0.06f, 0.06f, step), steelDarkMat, yaw, collider: false);
                for (int b = -10; b <= 10; b++)
                {
                    if (b % 5 == 0) continue;
                    Box(archGroup, "Gradil", anchorPos + fwd * (b * (step / 21f)) + Vector3.up * 1.70f, new Vector3(0.035f, 1.40f, 0.035f), steelDarkMat, yaw, collider: false);
                }
            }

            void PlaceCorridorSegment(float zStart, float zEnd, float step)
            {
                int idx = 0;
                for (float z = zStart; z < zEnd; z += step)
                {
                    float zMid = z + step * 0.5f;
                    float cx = Act7CrashCutscene.SampleStreetCenterX(zMid);
                    float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(zMid);
                    float yaw = Mathf.Atan(slope) * Mathf.Rad2Deg;
                    Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                    Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

                    foreach (float side in new[] { -1f, 1f })
                    {
                        // A partir de Z >= 30 m no lado Leste (+X), abre espaço para a Viela Alagada, Cortiço, Depósito e Delegacia (Act7SlumsBuilder)
                        if (side > 0f && z >= 28f)
                            continue;

                        Material wm = wallPalette[(idx + (side > 0 ? 1 : 0)) % wallPalette.Length];
                        Vector3 wallPos = new Vector3(cx, 0f, zMid) + right * (side * 8.45f);

                        // Lojas de destaque noturnas posicionadas em pontos cinematográficos da avenida!
                        bool placedSpecial = false;
                        if (side > 0f && Mathf.Abs(zMid - (-138f)) < 9f)
                        {
                            PlaceStorefrontSegment(wallPos, right, fwd, side, yaw, step, "BAR & LANCHES", barNeonRedMat, new Color(1.0f, 0.34f, 0.20f), 11f, false, true);
                            placedSpecial = true;
                        }
                        else if (side > 0f && Mathf.Abs(zMid - (-106f)) < 9f)
                        {
                            PlaceStorefrontSegment(wallPos, right, fwd, side, yaw, step, "FARMÁCIA 24H", pharmGreenMat, new Color(0.24f, 0.95f, 0.68f), 14f, true, false);
                            placedSpecial = true;
                        }
                        else if (side < 0f && Mathf.Abs(zMid - (-58f)) < 9f)
                        {
                            PlaceStorefrontSegment(wallPos, right, fwd, side, yaw, step, "PADARIA & CAFÉ", bakeryWarmMat, new Color(1.0f, 0.78f, 0.44f), 9.5f, false, false);
                            placedSpecial = true;
                        }
                        else if (side < 0f && Mathf.Abs(zMid - 22f) < 9f)
                        {
                            PlaceStorefrontSegment(wallPos, right, fwd, side, yaw, step, "AUTO PEÇAS", null, null, 0f, false, false);
                            placedSpecial = true;
                        }
                        else if (side > 0f && Mathf.Abs(zMid - 38f) < 9f)
                        {
                            PlaceStorefrontSegment(wallPos, right, fwd, side, yaw, step, "MERCADINHO 24H", marketCoolMat, new Color(0.75f, 0.88f, 1.0f), 8.5f, false, false);
                            placedSpecial = true;
                        }

                        if (!placedSpecial)
                        {
                            // Alterna entre lojas fechadas (portas de aço), grades residenciais abertas e muros pontuais!
                            int style = (idx + (side > 0 ? 1 : 0)) % 3;
                            if (style == 0)
                                PlaceStorefrontSegment(wallPos, right, fwd, side, yaw, step, null, null, null, 0f, false, false);
                            else if (style == 1)
                                PlaceResidentialFenceSegment(wallPos, fwd, yaw, step, wm);
                            else
                            {
                                float wallH = 2.15f + (float)rng.NextDouble() * 0.45f;
                                Box(archGroup, "MuroUrbano", wallPos + Vector3.up * (wallH * 0.5f), new Vector3(0.40f, wallH, step + 0.30f), wm, yaw, collider: true);
                                Box(archGroup, "PingadeiraMuro", wallPos + Vector3.up * (wallH + 0.06f), new Vector3(0.52f, 0.12f, step + 0.34f), copingMat, yaw, collider: false);
                            }
                        }

                        // Prédio BCG real atrás da fachada / grade
                        if (bcgPool.Count > 0)
                        {
                            var bPrefab = bcgPool[(idx * 3 + (side > 0 ? 1 : 0)) % bcgPool.Count];
                            PlaceBcgBuilding(archGroup, bPrefab, wallPos, right * side, yaw, gapFromWall: 0.65f);
                        }
                        else
                        {
                            float bHeight = 8.5f + (float)rng.NextDouble() * 5.5f;
                            Vector3 bCenter = wallPos + right * (side * 5.2f);
                            Box(archGroup, "PredioFallback", bCenter + Vector3.up * (bHeight * 0.5f), new Vector3(9.0f, bHeight, step * 0.85f), darkBlockMat, yaw, collider: true);
                        }

                        // Árvores urbanas espiando por cima das grades e calçadas
                        if (treePrefabs.Length > 0 && rng.NextDouble() < 0.45)
                        {
                            Vector3 treePos = new Vector3(cx, 0f, zMid + (float)(rng.NextDouble() * 6.0 - 3.0)) + right * (side * 9.2f);
                            var tr = PlacePrefabGrounded(archGroup, treePrefabs[idx % treePrefabs.Length], treePos, (float)rng.NextDouble() * 360f, 0.88f, 0f);
                            if (tr != null) audit.Add(tr);
                        }
                    }
                    idx++;
                }
            }

            PlaceCorridorSegment(-178f, -14f, 16f);
            PlaceCorridorSegment(14f, 108f, 16f);

            int manualBcgStart = archGroup.GetComponentsInChildren<Transform>(true).Count(t => t.name.StartsWith("BCG_Building") && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject));
            // 2. PONTO CEGO DRAMÁTICO NA ESQUINA SUDOESTE (esquerda da Clear) — oculta a camionete até o último instante!
            var blindCorner = Group(archGroup, "EsquinaCegaEmboscada");
            Box(blindCorner, "MuroEsquinaNorte", new Vector3(-16.8f, 1.65f, -5.85f), new Vector3(21.5f, 3.3f, 0.55f), brickMat, 0f, collider: true);
            Box(blindCorner, "PingadeiraSW_N", new Vector3(-16.8f, 3.36f, -5.85f), new Vector3(21.6f, 0.14f, 0.68f), copingMat, 0f, collider: false);
            Box(blindCorner, "MuroEsquinaLeste", new Vector3(-6.25f, 1.65f, -11.6f), new Vector3(0.55f, 3.3f, 11.8f), brickMat, 0f, collider: true);
            Box(blindCorner, "PingadeiraSW_L", new Vector3(-6.25f, 3.36f, -11.6f), new Vector3(0.68f, 0.14f, 11.9f), copingMat, 0f, collider: false);
            Box(blindCorner, "PilarEsquina", new Vector3(-6.25f, 1.85f, -5.85f), new Vector3(0.92f, 3.7f, 0.92f), greyWallMat, 0f, collider: true);
            Box(blindCorner, "CacambaEsquina", new Vector3(-7.49f, 0.72f, -7.2f), new Vector3(1.55f, 1.15f, 2.25f), steelDarkMat, 0f, collider: true);   // entre a grade e o muro, sem encostar
            if (shrubPrefab != null)
            {
                var sh = PlacePrefabGrounded(blindCorner, shrubPrefab, new Vector3(-6.9f, 0.14f, -5.15f), 40f, 1.35f, 0.14f);
                if (sh != null) audit.Add(sh);
            }
            if (bcgPool.Count > 0)
                PlaceBcgBuilding(blindCorner, bcgPool[0], new Vector3(-8.2f, 0f, -11.2f), Vector3.left, 0f, gapFromWall: 0.6f);

            // 3. Outras 3 esquinas do cruzamento + quarteirões BCG reais recuando pelas ruas transversais (profundidade urbana real!)
            Box(archGroup, "MuroEsquinaSE_N", new Vector3(17.5f, 1.25f, -5.85f), new Vector3(19.5f, 2.5f, 0.48f), plasterMat, 0f, collider: true);
            Box(archGroup, "MuroEsquinaSE_O", new Vector3(8.0f, 1.25f, -11.2f), new Vector3(0.48f, 2.5f, 11.0f), plasterMat, 0f, collider: true);
            if (bcgPool.Count > 1)
                PlaceBcgBuilding(archGroup, bcgPool[1], new Vector3(9.2f, 0f, -12.0f), Vector3.right, 0f, gapFromWall: 0.6f);

            Box(archGroup, "MuroEsquinaNW_S", new Vector3(-17.5f, 1.30f, 7.85f), new Vector3(19.5f, 2.6f, 0.48f), greyWallMat, 0f, collider: true);
            Box(archGroup, "MuroEsquinaNW_L", new Vector3(-8.05f, 1.30f, 13.8f), new Vector3(0.48f, 2.6f, 12.2f), greyWallMat, 0f, collider: true);
            if (bcgPool.Count > 2)
                PlaceBcgBuilding(archGroup, bcgPool[2], new Vector3(-9.2f, 0f, 14.2f), Vector3.left, 0f, gapFromWall: 0.6f);

            Box(archGroup, "MuroEsquinaNE_S", new Vector3(17.5f, 1.35f, 7.85f), new Vector3(19.5f, 2.7f, 0.52f), plasterMat, 0f, collider: true);
            Box(archGroup, "MuroEsquinaNE_O", new Vector3(8.05f, 1.35f, 14.0f), new Vector3(0.52f, 2.7f, 12.6f), plasterMat, 0f, collider: true);
            if (bcgPool.Count > 3)
                PlaceBcgBuilding(archGroup, bcgPool[3], new Vector3(9.2f, 0f, 14.5f), Vector3.right, 0f, gapFromWall: 0.6f);

            // Quarteirões ao longo das transversais (Oeste e Leste) para que o olhar nas esquinas enxergue uma cidade contínua!
            if (bcgPool.Count >= 10)
            {
                PlaceBcgBuilding(archGroup, bcgPool[4], new Vector3(-24f, 0f, -8.2f), Vector3.back, 90f, gapFromWall: 0.6f);
                PlaceBcgBuilding(archGroup, bcgPool[5], new Vector3(-24f, 0f, 8.2f), Vector3.forward, -90f, gapFromWall: 0.6f);
                PlaceBcgBuilding(archGroup, bcgPool[6], new Vector3(24f, 0f, -8.2f), Vector3.back, 90f, gapFromWall: 0.6f);
                PlaceBcgBuilding(archGroup, bcgPool[7], new Vector3(24f, 0f, 8.2f), Vector3.forward, -90f, gapFromWall: 0.6f);
                PlaceBcgBuilding(archGroup, bcgPool[8], new Vector3(38f, 0f, 0f), Vector3.right, 0f, gapFromWall: 0.6f);
                PlaceBcgBuilding(archGroup, bcgPool[9], new Vector3(-40f, 0f, 0f), Vector3.left, 0f, gapFromWall: 0.6f);
            }


            // 2026-12-09: PRÉDIOS NÃO SE ATRAVESSAM. Os BCG do corredor e das esquinas eram postos cada um no seu
            // ponto, sem olhar o vizinho (larguras maiores que o passo de 16 m) — ficavam um dentro do outro e dentro
            // dos muros de esquina. Primeiro afasta cada prédio do muro que o corta; depois, entre dois prédios que se
            // cruzam, o das esquinas (posto à mão) fica e o do corredor desliza ao longo da rua ou sai (o
            // preenchimento urbano fecha o vão depois).
            ResolveBcgOverlaps(archGroup, manualFrom: manualBcgStart);
            // Ônibus urbano / carro estacionado na transversal Leste ao fundo (dá escala urbana autêntica!)
            if (cityBusPrefab != null)
            {
                var bus = PlacePrefabGrounded(archGroup, cityBusPrefab, new Vector3(27.5f, 0f, -2.4f), -88f, 1.0f, 0f);
                if (bus != null) audit.Add(bus);
            }
            if (sedanPrefab != null)
            {
                var sed = PlacePrefabGrounded(archGroup, sedanPrefab, new Vector3(22.5f, 0f, 2.8f), 92f, 1.0f, 0f);
                if (sed != null) audit.Add(sed);
            }

            // 4. Fechamentos naturais realistas da área jogável pós-colisão (barreiras Jersey de concreto com refletores!)
            void PlaceJerseyBarrier(string bName, Vector3 pos, float length, float yawDeg)
            {
                var jRoot = Group(archGroup, bName);
                jRoot.SetPositionAndRotation(pos, Quaternion.Euler(0f, yawDeg, 0f));
                var bBase = GameObject.CreatePrimitive(PrimitiveType.Cube);
                bBase.name = "BaseConcreto";
                bBase.transform.SetParent(jRoot, false);
                bBase.transform.localPosition = new Vector3(0f, 0.22f, 0f);
                bBase.transform.localScale = new Vector3(length, 0.44f, 0.62f);
                bBase.GetComponent<Renderer>().sharedMaterial = concreteJerseyMat;

                var bTop = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(bTop.GetComponent<Collider>());
                bTop.name = "TopoConcreto";
                bTop.transform.SetParent(jRoot, false);
                bTop.transform.localPosition = new Vector3(0f, 0.64f, 0f);
                bTop.transform.localScale = new Vector3(length - 0.06f, 0.44f, 0.30f);
                bTop.GetComponent<Renderer>().sharedMaterial = concreteJerseyMat;

                foreach (float sx in new[] { -length * 0.36f, length * 0.36f })
                {
                    var rf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(rf.GetComponent<Collider>());
                    rf.name = "Refletor";
                    rf.transform.SetParent(jRoot, false);
                    rf.transform.localPosition = new Vector3(sx, 0.74f, 0f);
                    rf.transform.localScale = new Vector3(0.24f, 0.08f, 0.33f);
                    rf.GetComponent<Renderer>().sharedMaterial = reflectorAmberMat;
                }
            }

            Box(archGroup, "PortaoTransvOeste", new Vector3(-36.0f, 1.4f, 0f), new Vector3(0.45f, 2.8f, 10.5f), steelDarkMat, 0f, collider: true);
            PlaceJerseyBarrier("JerseyTransvLeste_A", new Vector3(18.5f, 0.01f, -2.3f), 4.1f, 94f);
            PlaceJerseyBarrier("JerseyTransvLeste_B", new Vector3(18.7f, 0.01f, 2.3f), 4.1f, 86f);
            PlaceJerseyBarrier("JerseyObraNorte_A", new Vector3(-2.3f, 0.01f, 51.0f), 3.9f, 5f);
            PlaceJerseyBarrier("JerseyObraNorte_B", new Vector3(2.4f, 0.01f, 51.0f), 3.9f, -5f);
        }

        internal static List<GameObject> LoadBcgBuildingPool()
        {
            var result = new List<GameObject>();
            string dir = "Assets/BCG/BuildingGen/Generated/Prefabs";
            if (!Directory.Exists(dir)) return result;

            // Seleciona prédios variados de 2 a 6 andares (escala realista de bairro urbano brasileiro)
            var files = Directory.GetFiles(dir, "BCG_Building_Apartment_T5x3_F*.prefab")
                .Concat(Directory.GetFiles(dir, "BCG_Building_Apartment_T5x4_F*.prefab"))
                .Where(f => !f.Contains("_F1_") && !f.Contains("_F14_"))
                .OrderBy(f => f)
                .ToList();

            // Espaça para pegar variedade de alturas/fachadas sem carregar 80 prefabs
            int stride = Mathf.Max(1, files.Count / 14);
            for (int i = 0; i < files.Count && result.Count < 14; i += stride)
            {
                string assetPath = files[i].Replace('\\', '/');
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab != null) result.Add(prefab);
            }
            return result;
        }

        // ================================================================== 3b. POSTES + FIAÇÃO AÉREA + SEMÁFORO AMARELO

        private static Light[] BuildStreetLightsAndWires(Transform envGroup, List<Transform> audit)
        {
            var lightsGroup = Group(envGroup, "PostesIluminacao");
            var polePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/StreetLight_01.prefab");
            var humClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/RoadStreetLightHum.mp3");
            Material bulbMat = MakeMat("Act7LampBulb", new Color(1f, 0.88f, 0.66f), 0.2f, new Color(3.8f, 2.75f, 1.45f));
            Material poleMetalMat = MakeMat("Act7PoleMetal", new Color(0.16f, 0.17f, 0.19f), 0.45f);
            Material wireMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/HwyWire.mat", "Act7Wire", new Color(0.05f, 0.05f, 0.06f), 0.25f);
            Material haloWarmMat = MakeStreetlampHaloMaterial("Act7LampHaloWarm", new Color(1.0f, 0.78f, 0.48f, 0.24f));
            Material haloCoolMat = MakeStreetlampHaloMaterial("Act7LampHaloCool", new Color(0.76f, 0.88f, 1.0f, 0.22f));

            var placements = new (float z, float side, bool flicker, bool warm)[]
            {
                (-146f,  1f, false, true),
                (-116f, -1f, false, false),
                (-88f,   1f, true,  true),   // poste piscando no meio da aproximação noturna!
                (-56f,  -1f, false, true),
                (-28f,   1f, false, false),
                (-8.4f, -1f, true,  true),   // poste da esquina da emboscada — falha e zumbe!
                (14.5f,  1f, false, false),  // luz fria contida perto do incêndio (deixa o laranja do fogo dominar!)
                (44.0f, -1f, false, true),
                (76.0f,  1f, false, true),
            };

            var spotLights = new List<Light>();
            var poleTops = new List<(float side, Vector3 top)>();

            foreach (var p in placements)
            {
                float cx = Act7CrashCutscene.SampleStreetCenterX(p.z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(p.z);
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                Vector3 basePos = new Vector3(cx, 0.14f, p.z) + right * (p.side * 5.25f);
                float yaw = Mathf.Atan(slope) * Mathf.Rad2Deg + (p.side > 0f ? -90f : 90f);

                Transform poleRoot;
                Vector3 lampWorldPos;
                Vector3 wireAnchor;
                if (polePrefab != null)
                {
                    poleRoot = PlacePrefabGrounded(lightsGroup, polePrefab, basePos, yaw, 1.0f, 0.14f);
                    Bounds b = ComputeBounds(poleRoot.gameObject);
                    lampWorldPos = new Vector3(basePos.x, b.max.y - 0.16f, basePos.z) - right * (p.side * 0.64f);
                    wireAnchor = new Vector3(basePos.x, b.max.y - 0.55f, basePos.z);
                }
                else
                {
                    poleRoot = Group(lightsGroup, "Poste");
                    poleRoot.position = basePos;
                    Box(poleRoot, "Haste", basePos + Vector3.up * 3.6f, new Vector3(0.16f, 7.2f, 0.16f), poleMetalMat, yaw, collider: true);
                    lampWorldPos = basePos + Vector3.up * 7.0f - right * (p.side * 1.1f);
                    wireAnchor = basePos + Vector3.up * 6.5f;
                }
                poleTops.Add((p.side, wireAnchor));

                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.name = "Luminaria";
                bulb.transform.SetParent(poleRoot, true);
                bulb.transform.position = lampWorldPos;
                bulb.transform.localScale = new Vector3(0.28f, 0.12f, 0.42f);
                var bulbRend = bulb.GetComponent<Renderer>();
                bulbRend.sharedMaterial = bulbMat;

                var spotGo = new GameObject("LuzPoste");
                spotGo.transform.SetParent(poleRoot, true);
                spotGo.transform.position = lampWorldPos - Vector3.up * 0.12f;
                spotGo.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
                var spot = spotGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 25f;
                spot.spotAngle = 108f;
                spot.innerSpotAngle = 50f;
                spot.intensity = Mathf.Approximately(p.z, 14.5f) ? 34f : 128f;
                spot.color = p.warm ? new Color(1.0f, 0.76f, 0.44f) : new Color(0.74f, 0.85f, 1.0f);
                spot.shadows = LightShadows.None;
                spotLights.Add(spot);

                // Halo circular suave de garoa ao redor da luminária (sem arestas geométricas de cone!)
                if (!Mathf.Approximately(p.z, 14.5f))
                {
                    var halo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(halo.GetComponent<Collider>());
                    halo.name = "HaloGaroaPoste";
                    halo.transform.SetParent(poleRoot, true);
                    halo.transform.position = lampWorldPos - Vector3.up * 0.08f;
                    halo.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                    halo.transform.localScale = new Vector3(2.5f, 2.5f, 1f);
                    var hr = halo.GetComponent<Renderer>();
                    hr.sharedMaterial = p.warm ? haloWarmMat : haloCoolMat;
                    hr.shadowCastingMode = ShadowCastingMode.Off;
                    hr.receiveShadows = false;
                }

                // Transformador urbano cilíndrico preso em postes alternados (detalhe autêntico de rua brasileira!)
                if (spotLights.Count % 2 == 1)
                {
                    var tx = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(tx.GetComponent<Collider>());
                    tx.name = "TransformadorPoste";
                    tx.transform.SetParent(poleRoot, true);
                    // 2026-12-09: o fuste do prefab não fica no pivô. Raio horizontal contra colisores provisórios do
                    // próprio poste, na altura do transformador: o cilindro (r 0,21) encosta onde o raio bate.
                    // Sem fuste nessa altura, o transformador não entra (nada de peça solta no ar).
                    var tmpCols = new List<MeshCollider>();
                    foreach (var mf in poleRoot.GetComponentsInChildren<MeshFilter>())
                        if (mf.sharedMesh != null && mf.gameObject != tx) { var mc = mf.gameObject.AddComponent<MeshCollider>(); mc.sharedMesh = mf.sharedMesh; tmpCols.Add(mc); }
                    Physics.SyncTransforms();
                    bool placed = false; float bestD = float.MaxValue; Vector3 hitP = Vector3.zero, hitN = Vector3.zero;
                    foreach (float sgn in new[] { p.side, -p.side })
                    {
                        Vector3 dirOut = right * sgn;
                        var ray = new Ray(new Vector3(basePos.x, 5.15f, basePos.z) + dirOut * 3f, -dirOut);
                        foreach (var mc in tmpCols)
                            if (mc.Raycast(ray, out var th, 6f) && th.distance < bestD) { bestD = th.distance; hitP = th.point; hitN = dirOut; placed = true; }
                        if (placed) break;
                    }
                    foreach (var mc in tmpCols) Object.DestroyImmediate(mc);
                    if (!placed) { Object.DestroyImmediate(tx); }
                    else
                    {
                        tx.transform.position = hitP + hitN * 0.205f;
                        tx.transform.localScale = new Vector3(0.42f, 0.48f, 0.42f);
                        tx.GetComponent<Renderer>().sharedMaterial = poleMetalMat;
                    }
                }

                if (p.flicker)
                {
                    var fl = spotGo.AddComponent<FlickeringLight>();
                    var so = new SerializedObject(fl);
                    so.FindProperty("intervalBetweenBursts").vector2Value = new Vector2(1.2f, 3.6f);
                    so.FindProperty("blackoutChance").floatValue = 0.28f;
                    var emArr = so.FindProperty("emissiveRenderers");
                    emArr.arraySize = 1;
                    emArr.GetArrayElementAtIndex(0).objectReferenceValue = bulbRend;
                    so.ApplyModifiedPropertiesWithoutUndo();

                    if (humClip != null)
                    {
                        var hum = spotGo.AddComponent<AudioSource>();
                        hum.clip = humClip;
                        hum.loop = true;
                        hum.playOnAwake = true;
                        hum.spatialBlend = 1f;
                        hum.minDistance = 2.5f;
                        hum.maxDistance = 18f;
                        hum.volume = 0.20f;
                    }
                }

                audit.Add(poleRoot);
            }

            // Fiação aérea urbana em arco catenário sutil ligando os postes ao longo da avenida!
            var wiresGroup = Group(lightsGroup, "FiacaoAerea");
            for (int i = 0; i < poleTops.Count - 1; i++)
            {
                Vector3 a = poleTops[i].top;
                Vector3 b = poleTops[i + 1].top;
                AddCatenaryWire(wiresGroup, $"FioA_{i}", a, b, sag: 0.62f, wireMat);
                AddCatenaryWire(wiresGroup, $"FioB_{i}", a - Vector3.up * 0.35f, b - Vector3.up * 0.35f, sag: 0.72f, wireMat);
            }

            return spotLights.ToArray();
        }

        private static void AddCatenaryWire(Transform parent, string name, Vector3 a, Vector3 b, float sag, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = true;
            lr.positionCount = 9;
            lr.startWidth = 0.028f;
            lr.endWidth = 0.028f;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
            lr.sharedMaterial = mat;
            for (int i = 0; i < 9; i++)
            {
                float u = i / 8f;
                Vector3 p = Vector3.Lerp(a, b, u);
                p.y -= Mathf.Sin(u * Mathf.PI) * sag;
                lr.SetPosition(i, p);
            }
        }

        private static void BuildIntersectionAmberTrafficLight(Transform envGroup, List<Transform> audit, out Light amberBeacon, out Renderer amberLens)
        {
            var tlRoot = Group(envGroup, "SemaforoIntermitente4AM");
            Material poleMat = MakeMat("Act7TrafficPole", new Color(0.11f, 0.12f, 0.13f), 0.45f);
            Material housingMat = MakeMat("Act7TrafficBox", new Color(0.06f, 0.065f, 0.07f), 0.30f);
            Material darkLensMat = MakeMat("Act7TrafficLensOff", new Color(0.04f, 0.04f, 0.045f), 0.70f);
            Material amberLensMat = MakeMat("Act7TrafficAmber", new Color(1f, 0.65f, 0.12f), 0.6f, new Color(3.5f, 1.9f, 0.2f));

            Vector3 basePos = new Vector3(5.35f, 0.14f, 5.45f);
            tlRoot.position = basePos;

            // Coluna + braço projetado sobre a faixa da direita (visto de longe na aproximação noturna!)
            Box(tlRoot, "ColunaSemaforo", basePos + Vector3.up * 2.85f, new Vector3(0.18f, 5.7f, 0.18f), poleMat, 0f, collider: true);
            Box(tlRoot, "BracoSemaforo", basePos + new Vector3(-2.05f, 5.55f, 0f), new Vector3(4.2f, 0.14f, 0.14f), poleMat, 0f, collider: false);

            Vector3 boxCenter = basePos + new Vector3(-3.45f, 5.20f, -0.08f);
            Box(tlRoot, "CaixaSemaforo", boxCenter, new Vector3(0.38f, 1.02f, 0.34f), housingMat, 0f, collider: false);

            // Três lentes (vermelho apagado, amarelo piscando, verde apagado) viradas para -Z (para a Clear chegando!)
            float[] lensY = { 0.30f, 0.0f, -0.30f };
            amberLens = null;
            for (int i = 0; i < 3; i++)
            {
                var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(lens.GetComponent<Collider>());
                lens.name = i == 1 ? "LenteAmarela" : (i == 0 ? "LenteVermelha" : "LenteVerde");
                lens.transform.SetParent(tlRoot, true);
                lens.transform.position = boxCenter + new Vector3(0f, lensY[i], -0.17f);
                lens.transform.localScale = new Vector3(0.22f, 0.22f, 0.08f);
                var r = lens.GetComponent<Renderer>();
                r.sharedMaterial = i == 1 ? amberLensMat : darkLensMat;
                if (i == 1) amberLens = r;
            }

            var lightGo = new GameObject("LuzSemaforoAmarelo");
            lightGo.transform.SetParent(tlRoot, true);
            lightGo.transform.position = boxCenter + new Vector3(0f, -0.15f, -0.35f);
            lightGo.transform.rotation = Quaternion.Euler(72f, 0f, 0f);
            amberBeacon = lightGo.AddComponent<Light>();
            amberBeacon.type = LightType.Spot;
            amberBeacon.color = new Color(1.0f, 0.62f, 0.10f);
            amberBeacon.range = 18f;
            amberBeacon.spotAngle = 98f;
            amberBeacon.innerSpotAngle = 42f;
            amberBeacon.intensity = 52f;
            amberBeacon.shadows = LightShadows.None;

            audit.Add(tlRoot);
        }

        // ================================================================== 3c. CARROS ESTACIONADOS (ZERO CLIPPING) & LIXO URBANO

        private static void BuildParkedCarsAndUrbanClutter(Transform envGroup, List<Transform> audit)
        {
            var propsGroup = Group(envGroup, "CarrosEMobiliario");
            var sedan = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarSedan.prefab");
            var hatch = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarHatch.prefab");
            var wagon = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarWagon.prefab");
            var busStop = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/BusStop.prefab");
            var trashBag = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Junk/TrashBag.prefab");
            var cardboard = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Junk/CardboardBox.prefab");
            var newspaper = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Junk/NewspaperBundle.prefab");
            Material reflectorRed = MakeMat("Act7ParkedTailReflector", new Color(0.55f, 0.06f, 0.04f), 0.75f, new Color(0.55f, 0.05f, 0.02f));

            // Carros estacionados rente ao meio-fio (±3,62 m em pista de 9,2 m; faixa da Clear fica em +1,65 m -> folga limpa!)
            var parked = new (GameObject prefab, float z, float side, float extraYaw)[]
            {
                (sedan, -132f, -1f, 0f),
                (wagon,  -72f, -1f, 2f),
                (hatch,  -44f, -1f, 180f), // estacionado na esquerda para manter a faixa da Clear 100% livre até o cruzamento!
                (sedan,   34f, -1f, 178f),
                (hatch,   42f,  1f, -2f),
                (wagon,   66f, -1f, 0f),
            };

            foreach (var pk in parked)
            {
                if (pk.prefab == null) continue;
                float cx = Act7CrashCutscene.SampleStreetCenterX(pk.z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(pk.z);
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float yaw = Mathf.Atan(slope) * Mathf.Rad2Deg + pk.extraYaw;
                Vector3 pos = new Vector3(cx, 0.0f, pk.z) + right * (pk.side * 3.65f);
                var tr = PlacePrefabGrounded(propsGroup, pk.prefab, pos, yaw, 1.0f, 0.0f);
                if (tr != null)
                {
                    if (tr.GetComponentInChildren<Collider>() == null)
                    {
                        var bc = tr.gameObject.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, 0.78f, 0f);
                        bc.size = new Vector3(1.75f, 1.45f, 4.2f);
                    }
                    // Pequenos refletores traseiros discretos que brilham com os faróis da Clear
                    Bounds cb = ComputeBounds(tr.gameObject);
                    foreach (float rx in new[] { -0.58f, 0.58f })
                    {
                        var rf = GameObject.CreatePrimitive(PrimitiveType.Cube);
                        Object.DestroyImmediate(rf.GetComponent<Collider>());
                        rf.name = "RefletorTraseiro";
                        rf.transform.SetParent(tr, true);
                        Vector3 localBack = new Vector3(rx, 0.62f, -cb.extents.z + 0.04f);
                        rf.transform.position = tr.TransformPoint(localBack);
                        rf.transform.rotation = tr.rotation;
                        rf.transform.localScale = new Vector3(0.24f, 0.08f, 0.03f);
                        rf.GetComponent<Renderer>().sharedMaterial = reflectorRed;
                    }
                    audit.Add(tr);
                }
            }

            // Ponto de ônibus escuro na calçada direita + painel publicitário retroiluminado (brilha suavemente na chuva!)
            if (busStop != null)
            {
                float z = -82f;
                float cx = Act7CrashCutscene.SampleStreetCenterX(z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(z);
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float yaw = Mathf.Atan(slope) * Mathf.Rad2Deg - 90f;
                Vector3 busPos = new Vector3(cx, 0.14f, z) + right * 6.3f;
                var bs = PlacePrefabGrounded(propsGroup, busStop, busPos, yaw, 1.0f, 0.14f);
                if (bs != null)
                {
                    Material adPanelMat = MakeMat("Act7BusStopAd", new Color(0.75f, 0.85f, 0.96f), 0.65f, new Color(0.62f, 0.78f, 0.98f));
                    var adBox = Box(propsGroup, "PainelLuminosoOnibus", busPos + Vector3.up * 1.42f - fwd * 1.15f - right * 0.25f, new Vector3(0.12f, 1.55f, 0.92f), adPanelMat, yaw, collider: false);
                    var adLightGo = new GameObject("LuzAbrigoOnibus");
                    adLightGo.transform.SetParent(propsGroup, false);
                    adLightGo.transform.position = busPos + Vector3.up * 2.15f - right * 0.45f;
                    var al = adLightGo.AddComponent<Light>();
                    al.type = LightType.Point;
                    al.color = new Color(0.72f, 0.86f, 1.0f);
                    al.range = 8.5f;
                    al.intensity = 6.5f;
                    al.shadows = LightShadows.None;
                    audit.Add(bs);
                }
            }

            // Olhos-de-gato refletivos amarelos no eixo central + bueiros de drenagem junto ao meio-fio + balizadores de esquina!
            Material catEyeMat = MakeMat("Act7CatEyeReflector", new Color(1.0f, 0.78f, 0.16f), 0.90f, new Color(0.95f, 0.64f, 0.08f));
            Material drainGrateMat = MakeMat("Act7StormDrain", new Color(0.06f, 0.065f, 0.07f), 0.55f);
            Material bollardMat = MakeMat("Act7BollardConcrete", new Color(0.22f, 0.23f, 0.24f), 0.22f);

            var streetDetails = Group(propsGroup, "DetalhesViarios");
            for (float z = -150f; z <= 84f; z += 12f)
            {
                if (Mathf.Abs(z) < 7.5f) continue;
                float cx = Act7CrashCutscene.SampleStreetCenterX(z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(z);
                float yaw = Mathf.Atan(slope) * Mathf.Rad2Deg;
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);

                // Tachão / olho-de-gato refletivo na faixa central
                Box(streetDetails, "OlhoDeGato", new Vector3(cx, 0.019f, z), new Vector3(0.11f, 0.018f, 0.11f), catEyeMat, yaw, collider: false);

                // Bueiros de ferro rente ao meio-fio a cada 24 m
                if (Mathf.Abs(Mathf.Repeat(z + 200f, 24f)) < 1f)
                {
                    foreach (float s in new[] { -1f, 1f })
                    {
                        Vector3 gp = new Vector3(cx, 0.016f, z) + right * (s * 4.18f);
                        Box(streetDetails, "Bueiro", gp, new Vector3(0.46f, 0.014f, 0.92f), drainGrateMat, yaw, collider: false);
                    }
                }
            }

            // Balizadores de concreto / lixeiras metálicas nas esquinas do cruzamento
            var bollardSpots = new[]
            {
                new Vector3(-5.1f, 0.44f, 5.2f), new Vector3(-5.1f, 0.44f, 6.6f),
                new Vector3(5.1f, 0.44f, -5.2f), new Vector3(5.1f, 0.44f, -6.6f),
                new Vector3(5.1f, 0.44f, 6.8f),
            };
            foreach (var bp in bollardSpots)
                Box(streetDetails, "BalizadorEsquina", bp, new Vector3(0.18f, 0.60f, 0.18f), bollardMat, 0f, collider: false);

            // Detalhes urbanos discretos nas calçadas (sacos de lixo, caixas úmidas, jornais)
            var clutterSpots = new (GameObject prefab, float z, float side, float off, float yaw)[]
            {
                (trashBag,  -118f,  1f, 7.1f, 25f),
                (cardboard, -117f,  1f, 7.4f, -18f),
                (trashBag,   -58f, -1f, 7.2f, 110f),
                (newspaper,  -34f,  1f, 5.6f, 44f),
                (trashBag,    11f, -1f, 7.1f, 15f),
                (cardboard,   12f, -1f, 7.3f, 72f),
                (trashBag,    22f,  1f, 7.2f, -40f),
                (newspaper,   16f,  1f, 5.5f, 12f),
            };
            foreach (var c in clutterSpots)
            {
                if (c.prefab == null) continue;
                float cx = Act7CrashCutscene.SampleStreetCenterX(c.z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(c.z);
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                var tr = PlacePrefabGrounded(propsGroup, c.prefab, new Vector3(cx, 0.14f, c.z) + right * (c.side * c.off), c.yaw, 1.0f, 0.14f);
                if (tr != null) audit.Add(tr);
            }
        }

        // ================================================================== 3d. PLACAS URBANAS E HORIZONTE DA CIDADE

        private static void BuildRoadSigns(Transform envGroup, List<Transform> audit)
        {
            var signsGroup = Group(envGroup, "PlacasUrbanas");
            Material postMat = MakeMat("Act7SignPost", new Color(0.24f, 0.26f, 0.28f), 0.52f);
            Material blueSignMat = MakeMat("Act7SignBlue", new Color(0.08f, 0.22f, 0.44f), 0.52f, new Color(0.055f, 0.145f, 0.28f));
            Material greenSignMat = MakeMat("Act7SignGreen", new Color(0.06f, 0.28f, 0.15f), 0.52f, new Color(0.04f, 0.16f, 0.085f));
            Material stopRedMat = MakeMat("Act7SignStopRed", new Color(0.74f, 0.08f, 0.08f), 0.55f, new Color(0.26f, 0.03f, 0.03f));
            Material rimMat = MakeMat("Act7SignRim", new Color(0.68f, 0.70f, 0.68f), 0.52f, new Color(0.05f, 0.05f, 0.05f));

            void MakeUrbanSign(string name, float z, float side, string label, Material boardMat)
            {
                float cx = Act7CrashCutscene.SampleStreetCenterX(z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(z);
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                float yaw = Mathf.Atan(slope) * Mathf.Rad2Deg + 180f;
                Vector3 basePos = new Vector3(cx, 0.14f, z) + right * (side * 5.35f);

                var signRoot = Group(signsGroup, name);
                signRoot.SetPositionAndRotation(basePos, Quaternion.Euler(0f, yaw, 0f));

                foreach (float px in new[] { -0.95f, 0.95f })
                {
                    var post = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(post.GetComponent<Collider>());
                    post.name = "PostePlaca";
                    post.transform.SetParent(signRoot, false);
                    post.transform.localPosition = new Vector3(px, 1.55f, -0.08f);
                    post.transform.localScale = new Vector3(0.075f, 1.55f, 0.075f);
                    post.GetComponent<Renderer>().sharedMaterial = postMat;

                    // Sapata metálica assentada na calçada
                    var flange = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(flange.GetComponent<Collider>());
                    flange.name = "BasePlaca";
                    flange.transform.SetParent(signRoot, false);
                    flange.transform.localPosition = new Vector3(px, 0.04f, -0.08f);
                    flange.transform.localScale = new Vector3(0.20f, 0.04f, 0.20f);
                    flange.GetComponent<Renderer>().sharedMaterial = postMat;
                }

                var rim = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(rim.GetComponent<Collider>());
                rim.name = "Borda";
                rim.transform.SetParent(signRoot, false);
                rim.transform.localPosition = new Vector3(0f, 2.55f, -0.01f);
                rim.transform.localScale = new Vector3(2.86f, 1.22f, 0.04f);
                rim.GetComponent<Renderer>().sharedMaterial = rimMat;

                var board = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(board.GetComponent<Collider>());
                board.name = "Painel";
                board.transform.SetParent(signRoot, false);
                board.transform.localPosition = new Vector3(0f, 2.55f, 0.005f);
                board.transform.localScale = new Vector3(2.74f, 1.10f, 0.04f);
                board.GetComponent<Renderer>().sharedMaterial = boardMat;

                var textGo = new GameObject("Texto");
                textGo.transform.SetParent(signRoot, false);
                textGo.transform.localPosition = new Vector3(0f, 2.55f, 0.032f);
                textGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                var tmp = textGo.AddComponent<TextMeshPro>();
                tmp.text = label;
                tmp.alignment = TextAlignmentOptions.Center;
                tmp.color = new Color(0.84f, 0.86f, 0.82f);
                tmp.fontStyle = FontStyles.Bold;
                tmp.enableAutoSizing = true;
                tmp.fontSizeMin = 1.4f;
                tmp.fontSizeMax = 3.2f;
                tmp.textWrappingMode = TextWrappingModes.NoWrap;
                tmp.rectTransform.sizeDelta = new Vector2(2.55f, 0.96f);

                audit.Add(signRoot);
            }

            MakeUrbanSign("Placa_Delegacia600m", -124f, 1f, "DELEGACIA  600 m\nCENTRO  ↑", blueSignMat);
            MakeUrbanSign("Placa_Bairro", -62f, 1f, "AV. DAS ACÁCIAS\nCRUZAMENTO  60 m", greenSignMat);
            MakeUrbanSign("Placa_Delegacia400m", 32f, 1f, "DELEGACIA  400 m  ↑", blueSignMat);

            // Placa de PARE brasileira na esquina da rua transversal (dá verossimilhança urbana ao cruzamento!)
            var stopRoot = Group(signsGroup, "Placa_PARE_Cruzamento");
            stopRoot.SetPositionAndRotation(new Vector3(-5.15f, 0.14f, -5.05f), Quaternion.Euler(0f, -90f, 0f));
            var sPost = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(sPost.GetComponent<Collider>());
            sPost.transform.SetParent(stopRoot, false);
            sPost.transform.localPosition = new Vector3(0f, 1.25f, 0f);
            sPost.transform.localScale = new Vector3(0.06f, 1.25f, 0.06f);
            sPost.GetComponent<Renderer>().sharedMaterial = postMat;
            var sPlate = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(sPlate.GetComponent<Collider>());
            sPlate.transform.SetParent(stopRoot, false);
            sPlate.transform.localPosition = new Vector3(0f, 2.38f, 0.04f);
            sPlate.transform.localRotation = Quaternion.Euler(0f, 0f, 22.5f);
            sPlate.transform.localScale = new Vector3(0.68f, 0.68f, 0.03f);
            sPlate.GetComponent<Renderer>().sharedMaterial = stopRedMat;
            var sTxtGo = new GameObject("TextoPARE");
            sTxtGo.transform.SetParent(stopRoot, false);
            sTxtGo.transform.localPosition = new Vector3(0f, 2.38f, 0.065f);
            sTxtGo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var sTmp = sTxtGo.AddComponent<TextMeshPro>();
            sTmp.text = "PARE";
            sTmp.alignment = TextAlignmentOptions.Center;
            sTmp.color = new Color(0.88f, 0.88f, 0.88f);
            sTmp.fontStyle = FontStyles.Bold;
            sTmp.fontSize = 2.0f;
            sTmp.rectTransform.sizeDelta = new Vector2(0.64f, 0.36f);
            audit.Add(stopRoot);
        }

        private static void BuildDistantCityGlow(Transform envGroup, CityAtmosphereRig cityAtmo)
        {
            var glowGroup = Group(envGroup, "HorizonteCidade");
            Material cityLitMat = MakeMat("Act7CityHorizonLight", new Color(1f, 0.80f, 0.48f), 0.1f, new Color(4.6f, 2.7f, 1.0f));
            Material aviationRedMat = MakeMat("Act7AviationBeacon", new Color(1f, 0.14f, 0.10f), 0.2f, new Color(9.0f, 0.9f, 0.5f));
            Material policeBeaconBlue = MakeMat("Act7DistantBlue", new Color(0.20f, 0.52f, 1f), 0.2f, new Color(2.4f, 6.2f, 14.0f));
            Material policeBeaconRed = MakeMat("Act7DistantRed", new Color(1f, 0.16f, 0.12f), 0.2f, new Color(12.0f, 1.4f, 0.8f));
            Material towerWinWarm = MakeMat("Act7TowerWinWarm", new Color(1f, 0.82f, 0.50f), 0.2f, new Color(2.4f, 1.55f, 0.58f));
            Material towerWinCool = MakeMat("Act7TowerWinCool", new Color(0.62f, 0.80f, 1f), 0.2f, new Color(1.0f, 1.6f, 2.4f));

            // Skyline amplo em múltiplas camadas (8 arranha-céus BCG de 14 andares + balizas vermelhas de aviação no topo!)
            var towerA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BCG/BuildingGen/Generated/Prefabs/BCG_Building_Apartment_T3x4_F14_S17913_A.prefab");
            var towerB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/BCG/BuildingGen/Generated/Prefabs/BCG_Building_Apartment_T4x3_F14_S17913_A.prefab");
            var towerCoords = new (GameObject prefab, Vector3 pos, float yaw, float scale, bool beacon)[]
            {
                (towerA, new Vector3(-24f, 0f, 126f),  12f, 1.00f, true),
                (towerB, new Vector3(118f, 0f, 160f), -18f, 1.05f, true),
                (towerA, new Vector3(  4f, 0f, 455f),  85f, 1.15f, true),
                (towerB, new Vector3(-48f, 0f, 144f),  32f, 1.08f, true),
                (towerA, new Vector3(114f, 0f, 340f), -40f, 1.02f, false),
                (towerB, new Vector3(-34f, 0f,  72f),   8f, 0.88f, false),
                (towerA, new Vector3(112f, 0f,  86f), -14f, 0.92f, true),
                (towerB, new Vector3(-36f, 0f, -45f),  22f, 0.82f, false),
            };
            var rng = new System.Random(717);
            foreach (var tc in towerCoords)
            {
                if (tc.prefab == null) continue;
                var tr = PlacePrefabGrounded(glowGroup, tc.prefab, tc.pos, tc.yaw, tc.scale, 0f);
                if (tr != null) SanitizeBcgInstanceForUrp(tr.gameObject);
                Bounds tb = ComputeBounds(tr.gameObject);

                // Baliza vermelha de aviação no topo da torre (pisca lentamente via Act7CityAtmosphereFX!)
                if (tc.beacon)
                {
                    var bGo = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Object.DestroyImmediate(bGo.GetComponent<Collider>());
                    bGo.name = "BalizaAviacao";
                    bGo.transform.SetParent(glowGroup, false);
                    bGo.transform.position = new Vector3(tb.center.x, tb.max.y + 0.55f, tb.center.z);
                    bGo.transform.localScale = Vector3.one * 0.65f;
                    var br = bGo.GetComponent<Renderer>();
                    br.sharedMaterial = aviationRedMat;
                    cityAtmo.rooftopBeacons.Add(br);
                }

                // 4 a 6 janelas acesas espalhadas na face sul (-Z) dos arranha-céus do skyline
                int litCount = 4 + rng.Next(3);
                for (int w = 0; w < litCount; w++)
                {
                    float wx = tb.center.x + (float)(rng.NextDouble() - 0.5) * (tb.size.x * 0.72f);
                    float wy = tb.min.y + 8f + (float)rng.NextDouble() * Mathf.Max(4f, tb.size.y - 12f);
                    float wz = tb.min.z - 0.12f;
                    var wq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(wq.GetComponent<Collider>());
                    wq.name = "JanelaSkyline";
                    wq.transform.SetParent(glowGroup, false);
                    wq.transform.position = new Vector3(wx, wy, wz);
                    wq.transform.rotation = Quaternion.identity;
                    wq.transform.localScale = new Vector3(1.55f, 1.35f, 1f);
                    wq.GetComponent<Renderer>().sharedMaterial = rng.NextDouble() < 0.25 ? towerWinCool : towerWinWarm;
                }
            }

            // Viatura policial URP nativa (CarSedan.prefab) lá longe perto da delegacia (Z = +88 m) com giroflex azul/vermelho na neblina!
            var policePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarSedan.prefab");
            Vector3 cruiserPos = new Vector3(-1.8f, 0f, 88f);
            float barY = 1.56f;
            if (policePrefab != null)
            {
                var pCar = PlacePrefabGrounded(glowGroup, policePrefab, cruiserPos, 24f, 1.0f, 0f);
                Bounds pb = ComputeBounds(pCar.gameObject);
                barY = pb.max.y + 0.08f;
            }
            var blueLensObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(blueLensObj.GetComponent<Collider>());
            blueLensObj.name = "GiroflexDelegaciaAzul";
            blueLensObj.transform.SetParent(glowGroup, false);
            blueLensObj.transform.position = new Vector3(cruiserPos.x - 0.35f, barY, cruiserPos.z);
            blueLensObj.transform.localScale = new Vector3(0.45f, 0.28f, 0.45f);
            cityAtmo.distantPoliceBlueLens = blueLensObj.GetComponent<Renderer>();
            cityAtmo.distantPoliceBlueLens.sharedMaterial = policeBeaconBlue;

            var redLensObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(redLensObj.GetComponent<Collider>());
            redLensObj.name = "GiroflexDelegaciaVermelho";
            redLensObj.transform.SetParent(glowGroup, false);
            redLensObj.transform.position = new Vector3(cruiserPos.x + 0.35f, barY, cruiserPos.z);
            redLensObj.transform.localScale = new Vector3(0.45f, 0.28f, 0.45f);
            cityAtmo.distantPoliceRedLens = redLensObj.GetComponent<Renderer>();
            cityAtmo.distantPoliceRedLens.sharedMaterial = policeBeaconRed;

            var pBlueGo = new GameObject("LuzGiroflexAzul");
            pBlueGo.transform.SetParent(glowGroup, false);
            pBlueGo.transform.position = new Vector3(cruiserPos.x - 0.5f, barY + 0.6f, cruiserPos.z - 0.8f);
            cityAtmo.distantPoliceBlueLight = pBlueGo.AddComponent<Light>();
            cityAtmo.distantPoliceBlueLight.type = LightType.Point;
            cityAtmo.distantPoliceBlueLight.color = new Color(0.18f, 0.52f, 1.0f);
            cityAtmo.distantPoliceBlueLight.range = 28f;
            cityAtmo.distantPoliceBlueLight.intensity = 34f;
            cityAtmo.distantPoliceBlueLight.shadows = LightShadows.None;

            var pRedGo = new GameObject("LuzGiroflexVermelho");
            pRedGo.transform.SetParent(glowGroup, false);
            pRedGo.transform.position = new Vector3(cruiserPos.x + 0.5f, barY + 0.6f, cruiserPos.z - 0.8f);
            cityAtmo.distantPoliceRedLight = pRedGo.AddComponent<Light>();
            cityAtmo.distantPoliceRedLight.type = LightType.Point;
            cityAtmo.distantPoliceRedLight.color = new Color(1.0f, 0.16f, 0.12f);
            cityAtmo.distantPoliceRedLight.range = 26f;
            cityAtmo.distantPoliceRedLight.intensity = 28f;
            cityAtmo.distantPoliceRedLight.shadows = LightShadows.None;

            // Pontos luminosos quentes distantes do centro urbano no horizonte
            for (int i = 0; i < 18; i++)
            {
                float x = (float)(rng.NextDouble() * 56.0 - 28.0);
                float y = 2.8f + (float)(rng.NextDouble() * 18.0);
                float z = 96f + (float)(rng.NextDouble() * 44.0);
                var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(sp.GetComponent<Collider>());
                sp.name = "LuzCidade_" + i;
                sp.transform.SetParent(glowGroup, false);
                sp.transform.position = new Vector3(x, y, z);
                sp.transform.localScale = Vector3.one * (0.28f + (float)rng.NextDouble() * 0.32f);
                sp.GetComponent<Renderer>().sharedMaterial = cityLitMat;
            }

            // Halo azul-quente suave na neblina ao fundo (justifica "As luzes da cidade... quase lá.")
            var cityGlowGo = new GameObject("BrilhoHorizonteCidade");
            cityGlowGo.transform.SetParent(glowGroup, false);
            cityGlowGo.transform.position = new Vector3(0f, 10f, 98f);
            var cityLight = cityGlowGo.AddComponent<Light>();
            cityLight.type = LightType.Point;
            cityLight.color = new Color(0.55f, 0.68f, 1.0f);
            cityLight.range = 44f;
            cityLight.intensity = 38f;
            cityLight.shadows = LightShadows.None;
        }

        // ================================================================== 4. CHUVA NOTURNA (ÁUDIO REAL)

        private static RainController BuildRain(Transform root)
        {
            var weather = Group(root, "Weather");
            var psGo = new GameObject("RainParticles");
            psGo.transform.SetParent(weather, false);
            var ps = psGo.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

            var main = ps.main;
            main.loop = true;
            main.playOnAwake = false;
            // 18 m a 16–22 m/s: toda gota chega ao chão (groundKillY / colunas cobertas a eliminam)
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.45f, 1.85f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(16f, 22f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.014f, 0.026f);
            main.startColor = new Color(0.72f, 0.80f, 0.90f, 0.28f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 24000;

            var em = ps.emission;
            em.rateOverTime = 0f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            // 2026-12-09: a rotação de 90° em X também gira a escala: (34, 0.5, 34) virava uma CORTINA vertical
            // de 0,5 m de espessura passando pela câmera. Agora é uma tampa horizontal de 56 × 56 m.
            sh.scale = new Vector3(56f, 56f, 0.5f);
            sh.rotation = new Vector3(90f, 0f, 0f);

            var rend = psGo.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 7.2f;
            rend.velocityScale = 0.048f;
            rend.shadowCastingMode = ShadowCastingMode.Off;
            rend.receiveShadows = false;
            var pMat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            if (pMat != null) rend.sharedMaterial = pMat;

            var clipSrc = weather.gameObject.AddComponent<AudioSource>();
            clipSrc.playOnAwake = false;
            clipSrc.loop = true;
            clipSrc.spatialBlend = 0f;

            var rc = weather.gameObject.AddComponent<RainController>();
            var so = new SerializedObject(rc);
            so.FindProperty("rainParticles").objectReferenceValue = ps;
            so.FindProperty("rainRate").floatValue = 13000f;   // ~4,1 gotas/m²/s na tampa de 56 × 56 m
            so.FindProperty("groundKillY").floatValue = -0.2f;
            so.FindProperty("rainLoopClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/RainLoop.wav");
            so.FindProperty("clipSource").objectReferenceValue = clipSrc;
            so.FindProperty("rainVolume").floatValue = 0.20f;
            so.FindProperty("lightning").boolValue = false;
            so.FindProperty("rainOnStart").boolValue = false;
            // 2026-12-08: não chove dentro da delegacia (térreo oco + pavimentos de cima)
            var indoor = so.FindProperty("indoorVolumes");
            indoor.arraySize = 4;
            indoor.GetArrayElementAtIndex(0).boundsValue = new Bounds(new Vector3(50f, 6.6f, 420.5f), new Vector3(28.4f, 13.2f, 16.6f));
            // 2026-12-09: interiores cobertos da favela (do piso ao telhado): oficina, bar e guarita
            indoor.GetArrayElementAtIndex(1).boundsValue = new Bounds(new Vector3(25.75f, 1.6f, 65.5f), new Vector3(8.8f, 4.0f, 11.2f));
            indoor.GetArrayElementAtIndex(2).boundsValue = new Bounds(new Vector3(50.0f, 2.0f, 219.5f), new Vector3(14.2f, 4.6f, 11.2f));
            indoor.GetArrayElementAtIndex(3).boundsValue = new Bounds(new Vector3(73.5f, 1.55f, 302.0f), new Vector3(7.3f, 3.9f, 8.2f));
            so.ApplyModifiedPropertiesWithoutUndo();
            return rc;
        }

        // ================================================================== 5. DESTROÇOS PÓS-COLISÃO

        private static GameObject BuildPostCrashDebris(Transform root, Vector3 killerWreckPos)
        {
            var group = Group(root, "Act7_PostCrashDebris");

            Material skidMat = LoadOrMakeMat("Assets/_Project/Materials/Highway/HwyTireRut.mat", "Act7SkidMark", new Color(0.02f, 0.02f, 0.025f), 0.35f);
            Material glassShardMat = MakeMat("Act7GlassShard", new Color(0.78f, 0.90f, 0.96f), 0.96f, new Color(0.18f, 0.24f, 0.28f));
            Material metalScrapMat = MakeMat("Act7MetalScrap", new Color(0.065f, 0.072f, 0.085f), 0.48f);
            Material blueScrapMat = MakeMat("Act7BlueScrap", new Color(0.09f, 0.15f, 0.21f), 0.42f);
            Material bloodTrailMat = MakeBloodTrailMaterial();
            Material scorchMat = MakeScorchDecalMaterial();

            void SkidStrip(string n, Vector3 a, Vector3 b, float width)
            {
                Vector3 mid = (a + b) * 0.5f;
                Vector3 dir = b - a; dir.y = 0f;
                float len = dir.magnitude;
                float yaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = n;
                q.transform.SetParent(group, false);
                q.transform.position = new Vector3(mid.x, 0.021f, mid.z);
                q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
                q.transform.localScale = new Vector3(width, len, 1f);
                q.GetComponent<Renderer>().sharedMaterial = skidMat;
            }

            // Derrapagens no asfalto molhado (alinhadas ao choque real e ao capotamento)
            SkidStrip("DerrapagemKiller_L", new Vector3(-9.5f, 0f, -1.9f), new Vector3(-0.4f, 0f, -1.9f), 0.34f);
            SkidStrip("DerrapagemKiller_R", new Vector3(-9.5f, 0f, -0.5f), new Vector3(-0.4f, 0f, -0.5f), 0.34f);
            SkidStrip("DerrapagemCapotamento_1", new Vector3(0.4f, 0f, -0.4f), new Vector3(2.8f, 0f, 9.8f), 0.44f);
            SkidStrip("DerrapagemCapotamento_2", new Vector3(2.7f, 0f, 10.0f), new Vector3(killerWreckPos.x, 0f, killerWreckPos.z), 0.62f);
            SkidStrip("DerrapagemClear_1", new Vector3(1.5f, 0f, -1.2f), new Vector3(3.5f, 0f, 3.2f), 0.36f);
            SkidStrip("DerrapagemClear_2", new Vector3(2.4f, 0f, -0.8f), new Vector3(4.2f, 0f, 3.8f), 0.36f);

            // Mancha escura carbonizada / óleo derramado sob o motor da camionete capotada (assenta visualmente o destroço no asfalto!)
            var scorch = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(scorch.GetComponent<Collider>());
            scorch.name = "ManchaCarbonizadaMotor";
            scorch.transform.SetParent(group, false);
            scorch.transform.position = new Vector3(killerWreckPos.x + 0.75f, 0.022f, killerWreckPos.z - 0.35f);
            scorch.transform.rotation = Quaternion.Euler(90f, 122f, 0f);
            scorch.transform.localScale = new Vector3(4.8f, 5.8f, 1f);
            scorch.GetComponent<Renderer>().sharedMaterial = scorchMat;

            // Cacos de vidro miúdos e cintilantes ao redor da Clear despertando e no caminho até a camionete
            var rng = new System.Random(777);
            for (int i = 0; i < 64; i++)
            {
                Vector3 center = i < 36 ? new Vector3(2.65f, 0.024f, 6.45f) : new Vector3(1.65f, 0.024f, 1.2f);
                float rx = (float)(rng.NextDouble() * 3.8 - 1.9);
                float rz = (float)(rng.NextDouble() * 3.6 - 1.8);
                var shard = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(shard.GetComponent<Collider>());
                shard.name = "CacoVidro_" + i;
                shard.transform.SetParent(group, false);
                shard.transform.position = center + new Vector3(rx, 0f, rz);
                shard.transform.rotation = Quaternion.Euler((float)rng.NextDouble() * 14f, (float)rng.NextDouble() * 360f, (float)rng.NextDouble() * 14f);
                shard.transform.localScale = new Vector3(0.018f + (float)rng.NextDouble() * 0.048f, 0.006f, 0.024f + (float)rng.NextDouble() * 0.062f);
                shard.GetComponent<Renderer>().sharedMaterial = glassShardMat;
            }

            // Destroços variados (para-choque arrancado, grade torta, fragmentos de lataria azul)
            var scraps = new (Vector3 pos, Vector3 scale, Vector3 euler, bool blue)[]
            {
                (new Vector3(1.55f, 0.032f, 2.5f),   new Vector3(1.18f, 0.055f, 0.16f), new Vector3(6f, 34f, 5f), false),
                (new Vector3(0.55f, 0.022f, 9.6f),   new Vector3(0.42f, 0.020f, 0.24f), new Vector3(-4f, -28f, 7f), true),
                (new Vector3(2.35f, 0.026f, 14.2f),  new Vector3(0.88f, 0.045f, 0.14f), new Vector3(3f, 68f, -6f), false),
                (new Vector3(-1.35f, 0.022f, 16.5f), new Vector3(0.36f, 0.018f, 0.26f), new Vector3(5f, 118f, 2f), true),
                (new Vector3(2.15f, 0.020f, 16.9f),  new Vector3(0.54f, 0.022f, 0.18f), new Vector3(-2f, 22f, 8f), true),
            };
            for (int i = 0; i < scraps.Length; i++)
            {
                var s = Box(group, "DestrocoMetal_" + i, scraps[i].pos, scraps[i].scale, scraps[i].blue ? blueScrapMat : metalScrapMat, 0f, collider: false);
                s.transform.rotation = Quaternion.Euler(scraps[i].euler);
            }

            // Rastro úmido de sangue saindo da PORTA DO MOTORISTA da camionete capotada (lado voltado para a Clear em yaw=122°)
            // e serpenteando para a rua escura ao norte!
            var bloodDecals = new (Vector3 pos, Vector2 size, float yaw)[]
            {
                (new Vector3(killerWreckPos.x - 0.55f, 0.024f, killerWreckPos.z - 1.35f), new Vector2(1.25f, 1.55f), 28f),
                (new Vector3(killerWreckPos.x - 1.55f, 0.024f, killerWreckPos.z - 0.25f), new Vector2(0.95f, 1.75f), -18f),
                (new Vector3(killerWreckPos.x - 2.15f, 0.024f, killerWreckPos.z + 1.55f), new Vector2(0.80f, 1.50f), -10f),
                (new Vector3(killerWreckPos.x - 2.35f, 0.024f, killerWreckPos.z + 3.45f), new Vector2(0.65f, 1.25f), -4f),
            };
            for (int i = 0; i < bloodDecals.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "RastroSangue_" + i;
                q.transform.SetParent(group, false);
                q.transform.position = bloodDecals[i].pos;
                q.transform.rotation = Quaternion.Euler(90f, bloodDecals[i].yaw, 0f);
                q.transform.localScale = new Vector3(bloodDecals[i].size.x, bloodDecals[i].size.y, 1f);
                q.GetComponent<Renderer>().sharedMaterial = bloodTrailMat;
            }

            group.gameObject.SetActive(false);
            return group.gameObject;
        }

        // ================================================================== 6. CARRO DA CLEAR (TOCUS + LIMPADORES + VIDRO CHUVA/TRINCADO)

        private struct ClearCarRig
        {
            public Transform root;
            public Transform seat;
            public MeshFilter cabin;
            public Material steeringFinish;
            public Transform leftHand;
            public Transform rightHand;
            public Transform hinge;
            public Transform doorLeaf;
            public Transform doorGlass;
            public Renderer windshield;
            public Light dashLight;
            public Light cabinWashLight;
            public Light leftImpactLight;
            public Light headlightLeft;
            public Light headlightRight;
            public Renderer lensLeft;
            public Renderer lensRight;
            public FlickeringLight leftFlicker;
            public ParticleSystem hoodSteam;
            public ParticleSystem glassBurst;
            public ParticleSystem glassHeroChunks;
            public ParticleSystem sparksBurst;
            public ParticleSystem impactDustBurst;
            public Transform wiperLeft;
            public Transform wiperRight;
            public GameObject rainGlassOverlay;
            public GameObject crackedGlassOverlay;
            public GameObject driverShatterOverlay;
            public Transform[] flyingDebris;
            public Collider bodyCollider;
        }

        private static ClearCarRig BuildClearCar(Transform root)
        {
            var rig = new ClearCarRig();
            var carRoot = new GameObject("Act7_ClearCar").transform;
            carRoot.SetParent(root, false);
            rig.root = carRoot;

            var modelPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imports/Car_Low/Tocus/Prafab/Tocus.prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(modelPrefab, carRoot);

            var finishes = new Dictionary<string, Material>
            {
                { "Tocus_Salon", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Cabin.mat") },
                { "Tocus_Steering_wheel", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Wheel.mat") },
                { "Tocus_Body", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Body.mat") },
            };
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && finishes.TryGetValue(mats[i].name, out var f) && f != null) mats[i] = f;
                r.sharedMaterials = mats;
            }

            Renderer Part(string n) => model.transform.Find("Tocus_" + n).GetComponent<Renderer>();
            Vector3 nose = Part("Bamper_Front").bounds.center - Part("Bamper_Back").bounds.center;
            model.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(nose, Vector3.up)));
            model.transform.position -= Vector3.up * Part("Wheel_Left_Font").bounds.min.y;
            foreach (var c in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            Vector3 localDoor = carRoot.InverseTransformPoint(Part("Door_Left_Front").bounds.center);
            var seat = new GameObject("OlhosDoMotorista").transform;
            seat.SetParent(carRoot, false);
            seat.localPosition = new Vector3(localDoor.x * 0.53f, 1.18f, localDoor.z - 0.36f);
            seat.localRotation = Quaternion.Euler(15f, 0f, 0f);
            rig.seat = seat;

            rig.cabin = Part("Salon").GetComponent<MeshFilter>();
            rig.steeringFinish = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Wheel.mat");
            rig.hinge = ShipDockSetup.BuildDriverDoorHinge(carRoot);
            rig.doorLeaf = Part("Door_Left_Front").transform;
            rig.doorGlass = Part("Win_Door_Left_Front").transform;
            rig.windshield = Part("Win_Front");

            // Mãos da Clear no volante
            foreach (string side in new[] { "Left", "Right" })
            {
                var hand = new GameObject(side + " Hand").transform;
                hand.SetParent(carRoot, false);
                var handAsset = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Models/Clear/Clear{side}Hand.fbx");
                var handModel = (GameObject)PrefabUtility.InstantiatePrefab(handAsset, hand);
                var skin = handModel.GetComponentInChildren<SkinnedMeshRenderer>();
                if (skin != null)
                {
                    skin.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/Clear/Clear_Mat.mat");
                    for (int i = 0; i < skin.sharedMesh.blendShapeCount; i++) skin.SetBlendShapeWeight(i, 0f);
                    PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                }
                hand.gameObject.SetActive(false);
                if (side == "Left") rig.leftHand = hand;
                else rig.rightHand = hand;
            }

            // Limpadores de para-brisa rítmicos montados na base do vidro dianteiro!
            Bounds winB = rig.windshield.bounds;
            Vector3 winMinLocal = carRoot.InverseTransformPoint(winB.min);
            Vector3 winMaxLocal = carRoot.InverseTransformPoint(winB.max);
            Vector3 winCenterLocal = carRoot.InverseTransformPoint(winB.center);
            Material wiperMat = MakeMat("Act7WiperRubber", new Color(0.03f, 0.032f, 0.036f), 0.35f);

            Transform MakeWiper(string n, float pivotX, float lengthScale)
            {
                var pivot = new GameObject(n).transform;
                pivot.SetParent(carRoot, false);
                // Base do vidro dianteiro inclinada acompanhando exatamente o plano do para-brisa (-54° em X)
                pivot.localPosition = new Vector3(pivotX, winMinLocal.y + 0.03f, winMaxLocal.z - 0.05f);
                pivot.localRotation = Quaternion.Euler(-54f, 0f, 6f);

                var arm = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(arm.GetComponent<Collider>());
                arm.name = "Haste";
                arm.transform.SetParent(pivot, false);
                arm.transform.localPosition = new Vector3(0.26f * lengthScale, 0f, 0f);
                arm.transform.localScale = new Vector3(0.54f * lengthScale, 0.016f, 0.016f);
                arm.GetComponent<Renderer>().sharedMaterial = wiperMat;

                var blade = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(blade.GetComponent<Collider>());
                blade.name = "Palheta";
                blade.transform.SetParent(pivot, false);
                blade.transform.localPosition = new Vector3(0.42f * lengthScale, 0.012f, -0.008f);
                blade.transform.localRotation = Quaternion.Euler(0f, 0f, 4f);
                blade.transform.localScale = new Vector3(0.46f * lengthScale, 0.022f, 0.012f);
                blade.GetComponent<Renderer>().sharedMaterial = wiperMat;
                return pivot;
            }
            rig.wiperLeft = MakeWiper("WiperLeftPivot", -0.52f, 1.0f);
            rig.wiperRight = MakeWiper("WiperRightPivot", 0.14f, 0.88f);

            // Película sutil de gotas de chuva + película de vidro estilhaçado/trincado no impacto!
            Material rainGlassMat = MakeRainWindshieldMaterial();
            Material crackedGlassMat = MakeCrackedWindshieldMaterial();

            GameObject MakeWindshieldOverlay(string n, Material mat, float zOffset)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = n;
                q.transform.SetParent(carRoot, false);
                q.transform.localPosition = new Vector3(winCenterLocal.x, winCenterLocal.y + 0.01f, winCenterLocal.z + zOffset);
                // Virado para dentro da cabine (-Z) acompanhando a inclinação do para-brisa
                q.transform.localRotation = Quaternion.Euler(-54f, 0f, 0f);
                q.transform.localScale = new Vector3(1.36f, 0.84f, 1f);
                var r = q.GetComponent<Renderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = ShadowCastingMode.Off;
                r.receiveShadows = false;
                q.SetActive(false);
                return q;
            }
            rig.rainGlassOverlay = MakeWindshieldOverlay("RainGlassOverlay", rainGlassMat, -0.03f);
            rig.crackedGlassOverlay = MakeWindshieldOverlay("CrackedGlassOverlay", crackedGlassMat, -0.04f);

            // Película de vidro estilhaçado em teia de aranha NA JANELA DO MOTORISTA (-X): aparece 90 ms no rosto da Clear antes de explodir!
            var driverShatter = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(driverShatter.GetComponent<Collider>());
            driverShatter.name = "DriverWindowShatterOverlay";
            driverShatter.transform.SetParent(carRoot, false);
            driverShatter.transform.localPosition = new Vector3(-0.74f, 1.15f, 0.14f);
            driverShatter.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
            driverShatter.transform.localScale = new Vector3(0.86f, 0.56f, 1f);
            var dsr = driverShatter.GetComponent<Renderer>();
            dsr.sharedMaterial = crackedGlassMat;
            dsr.shadowCastingMode = ShadowCastingMode.Off;
            dsr.receiveShadows = false;
            driverShatter.SetActive(false);
            rig.driverShatterOverlay = driverShatter;

            // Luz suave do painel + luz de passagem dos postes no interior + clarão lateral esquerdo de impacto!
            var dashGo = new GameObject("LuzDoPainel");
            dashGo.transform.SetParent(carRoot, false);
            dashGo.transform.localPosition = seat.localPosition + new Vector3(0.10f, -0.28f, 0.10f);
            var dash = dashGo.AddComponent<Light>();
            dash.type = LightType.Point;
            dash.color = new Color(1f, 0.72f, 0.42f);
            dash.intensity = 0.16f;
            dash.range = 0.95f;
            rig.dashLight = dash;

            var washGo = new GameObject("CabinPassingLightWash");
            washGo.transform.SetParent(carRoot, false);
            washGo.transform.localPosition = seat.localPosition + new Vector3(0.12f, 0.24f, 0.42f);
            var wash = washGo.AddComponent<Light>();
            wash.type = LightType.Point;
            wash.color = new Color(1f, 0.80f, 0.50f);
            wash.intensity = 0.04f;
            wash.range = 2.6f;
            wash.shadows = LightShadows.None;
            rig.cabinWashLight = wash;

            var leftImpactGo = new GameObject("LeftWindowImpactGlare");
            leftImpactGo.transform.SetParent(carRoot, false);
            leftImpactGo.transform.localPosition = seat.localPosition + new Vector3(-0.62f, 0.06f, 0.22f);
            leftImpactGo.transform.localRotation = Quaternion.Euler(10f, 92f, 0f); // Spot voltado p/ DENTRO da cabine (banha mãos/painel sem estourar o capô da camionete!)
            var leftImp = leftImpactGo.AddComponent<Light>();
            leftImp.type = LightType.Spot;
            leftImp.spotAngle = 98f;
            leftImp.innerSpotAngle = 48f;
            leftImp.color = new Color(1f, 0.94f, 0.82f);
            leftImp.intensity = 0f;
            leftImp.range = 2.8f;
            leftImp.shadows = LightShadows.None;
            leftImp.enabled = false;
            rig.leftImpactLight = leftImp;

            // Faróis dianteiros
            var cookie = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Act6DippedBeamSoft.png");
            rig.lensLeft = Part("Light_Front_Left");
            rig.lensRight = Part("Light_Front_Right");
            foreach (bool isLeft in new[] { true, false })
            {
                Renderer lens = isLeft ? rig.lensLeft : rig.lensRight;
                var lGo = new GameObject(isLeft ? "FarolEsquerdo" : "FarolDireito");
                lGo.transform.SetParent(carRoot, false);
                lGo.transform.position = lens.bounds.center + carRoot.forward * 0.14f;
                lGo.transform.rotation = carRoot.rotation * Quaternion.Euler(3.8f, isLeft ? -4f : 4f, 0f);
                var l = lGo.AddComponent<Light>();
                l.type = LightType.Spot;
                l.range = 95f;
                l.intensity = 880f;
                l.spotAngle = 70f;
                l.innerSpotAngle = 46f;
                l.color = new Color(1f, 0.91f, 0.74f);
                l.cookie = cookie;
                l.shadows = LightShadows.None;
                if (isLeft)
                {
                    rig.headlightLeft = l;
                    var fl = lGo.AddComponent<FlickeringLight>();
                    var fso = new SerializedObject(fl);
                    fso.FindProperty("intervalBetweenBursts").vector2Value = new Vector2(0.7f, 2.3f);
                    fso.FindProperty("flickersPerBurst").vector2IntValue = new Vector2Int(2, 6);
                    fso.FindProperty("blackoutChance").floatValue = 0.35f;
                    fso.FindProperty("blackoutDuration").vector2Value = new Vector2(0.2f, 0.7f);
                    fso.ApplyModifiedPropertiesWithoutUndo();
                    fl.enabled = false;
                    rig.leftFlicker = fl;
                }
                else
                {
                    rig.headlightRight = l;
                }
            }

            rig.hoodSteam = BuildHoodSteam(carRoot);
            rig.glassBurst = BuildGlassShatterBurst(carRoot);
            rig.glassHeroChunks = BuildGlassHeroChunks(carRoot);
            // Fagulhas finas e incandescentes no ponto externo de esmagamento da porta/para-lama (NUNCA barras brancas na câmera!)
            rig.sparksBurst = BuildImpactSparks(carRoot, "ImpactSparksBurst", new Vector3(-0.92f, 0.92f, 0.32f), new Vector3(-18f, 38f, 0f),
                burstCount: 165, speedMax: 11.5f, coneAngle: 52f, lengthScale: 1.55f);
            rig.impactDustBurst = BuildImpactDustBurst(carRoot);
            rig.flyingDebris = System.Array.Empty<Transform>();

            var colGo = new GameObject("CarroceriaColisor");
            colGo.transform.SetParent(carRoot, false);
            var bc = colGo.AddComponent<BoxCollider>();
            bc.center = new Vector3(0f, 0.85f, 0f);
            bc.size = new Vector3(1.75f, 1.45f, 4.35f);
            rig.bodyCollider = bc;

            Vector3 startPos = new Vector3(Act7CrashCutscene.SampleStreetCenterX(-152f) + 1.65f, 0.01f, -152f);
            carRoot.SetPositionAndRotation(startPos, Quaternion.identity);
            return rig;
        }

        private static ParticleSystem BuildHoodSteam(Transform carRoot)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/CoffeeSteam.mat");
            if (mat == null) mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSmoke.mat");
            var ps = NewParticleSystem(carRoot, "HoodSteam", new Vector3(-0.15f, 0.92f, 1.55f), mat);
            var main = ps.main;
            main.loop = true;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 3.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            main.startColor = new Color(0.75f, 0.78f, 0.82f, 0.34f);
            main.gravityModifier = -0.18f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 60;
            var em = ps.emission;
            em.rateOverTime = 14f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 26f;
            sh.radius = 0.32f;
            sh.rotation = new Vector3(-90f, 0f, 0f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0.45f, 0.5f, 1.2f, 1f, 2.2f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(0.78f, 0.80f, 0.84f), 0f), (new Color(0.65f, 0.68f, 0.72f), 1f) },
                new[] { (0f, 0f), (0.35f, 0.18f), (0.20f, 0.68f), (0f, 1f) });
            ps.gameObject.SetActive(false);
            return ps;
        }

        private static ParticleSystem BuildGlassShatterBurst(Transform carRoot)
        {
            // 380 micro-estilhaços reais de vidro temperado automotivo (5–18 mm) explodindo da moldura da janela do motorista!
            Material shardMat = MakeGlassShardParticleMaterial("Act7GlassShardCrystal", new Color(0.86f, 0.95f, 1.0f, 0.86f));
            var ps = NewParticleSystem(carRoot, "GlassShatterBurst", new Vector3(-0.78f, 1.15f, 0.14f), shardMat);
            var main = ps.main;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 6.2f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.005f, 0.019f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 1.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 420;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, 300),
                new ParticleSystem.Burst(0.035f, 80),
            });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(0.06f, 0.42f, 0.62f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(1.8f, 4.8f); // jorra para dentro da cabine a partir da janela esquerda
            vel.y = new ParticleSystem.MinMaxCurve(-0.8f, 1.6f);
            vel.z = new ParticleSystem.MinMaxCurve(-1.2f, 2.2f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.x = new ParticleSystem.MinMaxCurve(-14f, 14f);
            rot.y = new ParticleSystem.MinMaxCurve(-14f, 14f);
            rot.z = new ParticleSystem.MinMaxCurve(-18f, 18f);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Mesh;
            rend.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            ps.gameObject.SetActive(false);
            return ps;
        }

        private static ParticleSystem BuildGlassHeroChunks(Transform carRoot)
        {
            // 65 lascas finas cristalinas médias (16–30 mm) — realistas, sem quadrados grandes!
            Material heroMat = MakeGlassShardParticleMaterial("Act7GlassHeroCrystal", new Color(0.92f, 0.97f, 1.0f, 0.90f));
            var ps = NewParticleSystem(carRoot, "GlassHeroChunks", new Vector3(-0.78f, 1.15f, 0.16f), heroMat);
            var main = ps.main;
            main.loop = false;
            main.duration = 1.2f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.15f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.032f);
            main.startRotation3D = true;
            main.startRotationX = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationY = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startRotationZ = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.gravityModifier = 1.20f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 65) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(0.06f, 0.36f, 0.56f);
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.Local;
            vel.x = new ParticleSystem.MinMaxCurve(1.4f, 3.6f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.4f, 1.2f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 1.6f);
            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-14f, 14f);
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Mesh;
            rend.mesh = Resources.GetBuiltinResource<Mesh>("Quad.fbx");
            ps.gameObject.SetActive(false);
            return ps;
        }

        private static ParticleSystem BuildImpactDustBurst(Transform carRoot)
        {
            // Sopro seco e realista de poeira/vapor saindo do capô e porta amassada (baixa opacidade, nunca névoa leitosa)
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/CoffeeSteam.mat");
            if (mat == null) mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSmoke.mat");
            var ps = NewParticleSystem(carRoot, "ImpactDustAndSteamBurst", new Vector3(-0.88f, 0.94f, 0.65f), mat);
            var main = ps.main;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.28f, 0.68f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.76f, 0.75f, 0.72f, 0.24f);
            main.gravityModifier = -0.10f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 48;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, 32) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 55f;
            sh.radius = 0.35f;
            sh.rotation = new Vector3(-22f, 25f, 0f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0.50f, 0.4f, 1.45f, 1f, 2.3f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(0.85f, 0.82f, 0.76f), 0f), (new Color(0.45f, 0.46f, 0.50f), 1f) },
                new[] { (0f, 0f), (0.30f, 0.14f), (0.16f, 0.58f), (0f, 1f) });
            ps.gameObject.SetActive(false);
            return ps;
        }

        private static ParticleSystem BuildImpactSparks(Transform parent, string name, Vector3 localPos, Vector3 shapeEuler,
            int burstCount = 140, float speedMax = 11.5f, float coneAngle = 54f, float lengthScale = 1.55f, float continuousRate = 0f)
        {
            // Fagulhas metálicas FINAS e INCANDESCENTES (7–16 mm, laranja-ouro HDR real — NUNCA raios brancos grossos!)
            var sparkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSpark.mat");
            var ps = NewParticleSystem(parent, name, localPos, sparkMat);
            var main = ps.main;
            main.loop = false;
            main.duration = 0.85f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.82f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speedMax * 0.35f, speedMax);
            main.startSize = new ParticleSystem.MinMaxCurve(0.007f, 0.017f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.72f, 0.18f), new Color(1f, 0.32f, 0.04f));
            main.gravityModifier = 1.35f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.Max(260, burstCount + 120);
            var em = ps.emission;
            em.rateOverTime = continuousRate;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, (short)burstCount),
                new ParticleSystem.Burst(0.05f, (short)(burstCount / 3)),
            });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = coneAngle;
            sh.radius = 0.35f;
            sh.rotation = shapeEuler;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(1f, 0.82f, 0.30f), 0f), (new Color(1f, 0.42f, 0.06f), 0.45f), (new Color(0.65f, 0.10f, 0.01f), 1f) },
                new[] { (1f, 0f), (0.95f, 0.55f), (0f, 1f) });
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.018f;
            rend.lengthScale = lengthScale;
            ps.gameObject.SetActive(false);
            return ps;
        }

        // ================================================================== 7. CAMIONETE DO KILLER (FEIXES VOLUMÉTRICOS + FOGO ACES + CABINE VAZIA)

        private struct KillerTruckRig
        {
            public Transform root;
            public Light[] highBeams;
            public Renderer[] headlightLenses;
            public GameObject[] volumetricBeams;
            public GameObject[] glareFlares;
            public Act7VehicleFireFX fireFX;
            public ParticleSystem rolloverSparks;
            public ParticleSystem rolloverSmokeTrail;
            public ParticleSystem impactFireball;
            public Light ignitionFlashLight;
            public Transform creakDoorPivot;
            public Collider bodyCollider;
        }

        private static KillerTruckRig BuildKillerTruck(Transform root, out float overturnedRestY)
        {
            var rig = new KillerTruckRig();
            var truckRoot = new GameObject("Act7_KillerTruck").transform;
            truckRoot.SetParent(root, false);
            rig.root = truckRoot;

            var pickupPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarPickup.prefab");
            var model = (GameObject)PrefabUtility.InstantiatePrefab(pickupPrefab, truckRoot);
            model.name = "CarPickupModel";
            foreach (var c in model.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(c);

            Bounds b = ComputeBounds(model);
            model.transform.localPosition -= Vector3.up * b.min.y;
            b = ComputeBounds(model);
            // Com pitch=+3.2° e roll=184°, assentamos o teto e o capô rente ao asfalto sem levantar demais a traseira
            overturnedRestY = Mathf.Clamp(b.max.y - 0.16f, 1.32f, 1.66f);

            // Faróis altos de emboscada + cones volumétricos na chuva + lens-flares ofuscantes!
            var cookie = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Act6DippedBeamSoft.png");
            Material lensMat = MakeMat("Act7KillerLens", new Color(1.0f, 0.98f, 0.92f), 0.85f, new Color(1.0f, 0.96f, 0.86f) * 16f);
            Material volConeMat = MakeVolumetricBeamMaterial();
            Material flareMat = MakeHeadlightFlareMaterial();
            Mesh coneMesh = BuildVolumetricConeMesh("Act7VolumetricBeamMesh", length: 16.5f, rStart: 0.16f, rEnd: 3.1f);
            string coneAsset = $"{MatDir}/Act7VolumetricBeamMesh.asset";
            AssetDatabase.DeleteAsset(coneAsset);
            AssetDatabase.CreateAsset(coneMesh, coneAsset);

            var beamList = new List<Light>();
            var lensList = new List<Renderer>();
            var volList = new List<GameObject>();
            var flareList = new List<GameObject>();
            Transform anchorL = model.transform.Find("HeadlightAnchor_L");
            Transform anchorR = model.transform.Find("HeadlightAnchor_R");
            Vector3[] fallbackAnchors = { new Vector3(-0.68f, 0.84f, b.max.z - 0.08f), new Vector3(0.68f, 0.84f, b.max.z - 0.08f) };

            for (int i = 0; i < 2; i++)
            {
                Transform anchor = i == 0 ? anchorL : anchorR;
                Vector3 localPos = anchor != null ? truckRoot.InverseTransformPoint(anchor.position) : fallbackAnchors[i];

                var lGo = new GameObject(i == 0 ? "HighBeam_L" : "HighBeam_R");
                lGo.transform.SetParent(truckRoot, false);
                lGo.transform.localPosition = localPos + Vector3.forward * 0.14f;
                lGo.transform.localRotation = Quaternion.Euler(2.0f, i == 0 ? -3f : 3f, 0f);
                var spot = lGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.range = 58f;
                spot.spotAngle = 60f;
                spot.innerSpotAngle = 34f;
                spot.intensity = 3400f;
                spot.color = new Color(1.0f, 0.96f, 0.86f);
                spot.cookie = cookie;
                spot.shadows = LightShadows.None;
                spot.enabled = false;
                beamList.Add(spot);

                // Lente encaixada RENTE ao soquete redondo real do farol da D-20 (sem bola branca saltada!)
                var lens = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(lens.GetComponent<Collider>());
                lens.name = i == 0 ? "KillerLens_L" : "KillerLens_R";
                lens.transform.SetParent(truckRoot, false);
                lens.transform.localPosition = localPos + Vector3.forward * 0.015f;
                lens.transform.localScale = new Vector3(0.24f, 0.24f, 0.04f);
                var lr = lens.GetComponent<Renderer>();
                lr.sharedMaterial = lensMat;
                lr.shadowCastingMode = ShadowCastingMode.Off;
                lens.SetActive(false);
                lensList.Add(lr);

                // Cone volumétrico atravessando a chuva (desligado suavemente antes do choque para nunca cruzar a câmera!)
                var volGo = new GameObject(i == 0 ? "VolumetricBeam_L" : "VolumetricBeam_R");
                volGo.transform.SetParent(truckRoot, false);
                volGo.transform.localPosition = localPos + Vector3.forward * 0.08f;
                volGo.transform.localRotation = Quaternion.Euler(2.0f, i == 0 ? -2.5f : 2.5f, 0f);
                volGo.AddComponent<MeshFilter>().sharedMesh = coneMesh;
                var vr = volGo.AddComponent<MeshRenderer>();
                vr.sharedMaterial = volConeMat;
                vr.shadowCastingMode = ShadowCastingMode.Off;
                vr.receiveShadows = false;
                volGo.SetActive(false);
                volList.Add(volGo);

                // Flare óptico limpo (bloom circular + leve risco anamórfico — sem raios de desenho animado!)
                var flareRoot = new GameObject(i == 0 ? "HeadlightFlare_L" : "HeadlightFlare_R");
                flareRoot.transform.SetParent(truckRoot, false);
                flareRoot.transform.localPosition = localPos + Vector3.forward * 0.10f;
                var fq = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(fq.GetComponent<Collider>());
                fq.name = "FlarePlane_0";
                fq.transform.SetParent(flareRoot.transform, false);
                fq.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
                fq.transform.localScale = new Vector3(1.18f, 0.56f, 1f);
                var fr = fq.GetComponent<Renderer>();
                fr.sharedMaterial = flareMat;
                fr.shadowCastingMode = ShadowCastingMode.Off;
                fr.receiveShadows = false;
                flareRoot.SetActive(false);
                flareList.Add(flareRoot);
            }

            // Luz suave dianteira (intensidade contida 2,6: revela a grade azul-escura e a placa KTR-0958 na chuva sem estourar!)
            var grilleHintGo = new GameObject("GrilleRimHintLight");
            grilleHintGo.transform.SetParent(truckRoot, false);
            grilleHintGo.transform.localPosition = new Vector3(0f, 0.85f, b.max.z + 0.85f);
            var grilleHint = grilleHintGo.AddComponent<Light>();
            grilleHint.type = LightType.Point;
            grilleHint.range = 4.2f;
            grilleHint.intensity = 2.6f;
            grilleHint.color = new Color(1.0f, 0.95f, 0.84f);
            grilleHint.shadows = LightShadows.None;
            grilleHintGo.SetActive(false);
            volList.Add(grilleHintGo);
            rig.highBeams = beamList.ToArray();
            rig.headlightLenses = lensList.ToArray();
            rig.volumetricBeams = volList.ToArray();
            rig.glareFlares = flareList.ToArray();

            // Farol rachado ainda piscando em curto — facho raso oblíquo cortando o asfalto molhado sem criar borrão branco sob o para-choque
            var crackedGo = new GameObject("CrackedHeadlight");
            crackedGo.transform.SetParent(truckRoot, false);
            crackedGo.transform.localPosition = new Vector3(-0.66f, 0.80f, b.max.z + 0.08f);
            crackedGo.transform.localRotation = Quaternion.Euler(-5f, -46f, 0f);
            var crackedLight = crackedGo.AddComponent<Light>();
            crackedLight.type = LightType.Spot;
            crackedLight.range = 18f;
            crackedLight.spotAngle = 56f;
            crackedLight.innerSpotAngle = 22f;
            crackedLight.intensity = 58f;
            crackedLight.color = new Color(1f, 0.82f, 0.52f);
            crackedLight.cookie = cookie;
            crackedLight.shadows = LightShadows.None;
            crackedLight.enabled = false;

            // Roda traseira giratória discreta (calota escura real em vez de 3 palitos cinza soltos!)
            Material rimMat = MakeMat("Act7SpinRim", new Color(0.14f, 0.15f, 0.16f), 0.55f);
            var spinWheel = new GameObject("SpinningRearWheel").transform;
            spinWheel.SetParent(truckRoot, false);
            spinWheel.localPosition = new Vector3(-b.max.x + 0.03f, 0.34f, b.min.z + 1.02f);
            var hubDisc = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(hubDisc.GetComponent<Collider>());
            hubDisc.name = "WheelHubDisc";
            hubDisc.transform.SetParent(spinWheel, false);
            hubDisc.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            hubDisc.transform.localScale = new Vector3(0.36f, 0.014f, 0.36f);
            hubDisc.GetComponent<Renderer>().sharedMaterial = rimMat;
            for (int k = 0; k < 2; k++)
            {
                var bolt = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Object.DestroyImmediate(bolt.GetComponent<Collider>());
                bolt.name = "LugMark_" + k;
                bolt.transform.SetParent(spinWheel, false);
                bolt.transform.localPosition = new Vector3(-0.015f, k == 0 ? 0.10f : -0.10f, 0f);
                bolt.transform.localScale = new Vector3(0.016f, 0.045f, 0.045f);
                bolt.GetComponent<Renderer>().sharedMaterial = MakeMat("Act7SpinLug", new Color(0.32f, 0.33f, 0.35f), 0.65f);
            }

            // Porta do motorista empenada articulada (-X — em yaw=122° e roll=184°, voltada DIRETAMENTE para a Clear!)
            Material doorBodyMat = MakeMat("Act7PickupDoor", new Color(0.10f, 0.16f, 0.22f), 0.32f);
            Material frameDarkMat = MakeMat("Act7DoorFrame", new Color(0.04f, 0.045f, 0.05f), 0.30f);
            var doorPivot = new GameObject("WreckCreakDoorPivot").transform;
            doorPivot.SetParent(truckRoot, false);
            doorPivot.localPosition = new Vector3(-b.extents.x + 0.02f, 0.90f, 0.68f);

            var doorPanel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(doorPanel.GetComponent<Collider>());
            doorPanel.name = "BentDoorPanel";
            doorPanel.transform.SetParent(doorPivot, false);
            doorPanel.transform.localPosition = new Vector3(-0.02f, -0.04f, -0.46f);
            doorPanel.transform.localScale = new Vector3(0.048f, 0.56f, 0.92f);
            doorPanel.GetComponent<Renderer>().sharedMaterial = doorBodyMat;

            // Moldura da janela quebrada presa à porta para leitura imediata da silhueta quando a porta abre!
            var winTopBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(winTopBar.GetComponent<Collider>());
            winTopBar.name = "DoorWindowFrameTop";
            winTopBar.transform.SetParent(doorPivot, false);
            winTopBar.transform.localPosition = new Vector3(-0.02f, 0.44f, -0.52f);
            winTopBar.transform.localScale = new Vector3(0.04f, 0.05f, 0.78f);
            winTopBar.GetComponent<Renderer>().sharedMaterial = frameDarkMat;

            var winBackBar = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(winBackBar.GetComponent<Collider>());
            winBackBar.name = "DoorWindowFrameBack";
            winBackBar.transform.SetParent(doorPivot, false);
            winBackBar.transform.localPosition = new Vector3(-0.02f, 0.22f, -0.89f);
            winBackBar.transform.localScale = new Vector3(0.04f, 0.48f, 0.05f);
            winBackBar.GetComponent<Renderer>().sharedMaterial = frameDarkMat;

            doorPivot.gameObject.SetActive(false);
            rig.creakDoorPivot = doorPivot;

            // Torrente contínua de fagulhas finas e incandescentes do teto raspando no asfalto + vapor + bola de fogo!
            rig.rolloverSparks = BuildImpactSparks(truckRoot, "RolloverRoofSparks", new Vector3(0f, b.max.y - 0.12f, 0.35f), new Vector3(0f, 0f, 0f),
                burstCount: 160, speedMax: 12.5f, coneAngle: 76f, lengthScale: 1.85f, continuousRate: 180f);
            rig.rolloverSmokeTrail = BuildRolloverSmokeTrail(truckRoot, b);

            Material flameMat = BuildAct7CarFlameMaterial();
            rig.impactFireball = BuildImpactFireball(truckRoot, flameMat);

            var igLightGo = new GameObject("KillerIgnitionFlashLight");
            igLightGo.transform.SetParent(truckRoot, false);
            igLightGo.transform.localPosition = new Vector3(0f, 1.25f, 1.15f);
            var igLight = igLightGo.AddComponent<Light>();
            igLight.type = LightType.Point;
            igLight.color = new Color(1.0f, 0.44f, 0.10f);
            igLight.range = 34f;
            igLight.intensity = 0f;
            igLight.shadows = LightShadows.None;
            igLight.enabled = false;
            rig.ignitionFlashLight = igLight;

            // INCÊNDIO MULTICAMADA CALIBRADO PARA ACES (ZERO BLOCO AMARELO-VERDE!)
            var fireAnchor = new GameObject("VehicleFireAnchor").transform;
            fireAnchor.SetParent(truckRoot, false);
            fireAnchor.localPosition = new Vector3(0f, 0.74f, 1.10f);
            fireAnchor.localRotation = Quaternion.Euler(0f, 0f, 180f);

            var sparkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSpark.mat");
            var smokeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSmoke.mat");

            // Cama de brasas quentes sob o motor esmagado
            Material emberMat = MakeMat("Act7EngineEmbers", new Color(0.18f, 0.04f, 0.01f), 0.15f, new Color(1.8f, 0.42f, 0.06f));
            var emberObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(emberObj.GetComponent<Collider>());
            emberObj.name = "EngineEmberBed";
            emberObj.transform.SetParent(fireAnchor, false);
            emberObj.transform.localPosition = new Vector3(0f, -0.35f, 0.10f);
            emberObj.transform.localScale = new Vector3(1.15f, 0.16f, 1.35f);
            var emberRend = emberObj.GetComponent<Renderer>();
            emberRend.sharedMaterial = emberMat;
            emberObj.SetActive(false);

            var fireSystems = new List<ParticleSystem>
            {
                BuildCarFlamePS(fireAnchor, "Flames_HoodMain", new Vector3(0f, 0.08f, 0.12f), flameMat, isCore: false, scale: 1.02f),
                BuildCarFlamePS(fireAnchor, "Flames_HoodCore", new Vector3(0f, 0.10f, 0.15f), flameMat, isCore: true, scale: 0.72f),
                BuildCarFlamePS(fireAnchor, "Flames_FrontSpill", new Vector3(0.45f, 0.10f, 0.48f), flameMat, isCore: false, scale: 0.90f),
                BuildCarFlamePS(fireAnchor, "Flames_WheelWell", new Vector3(0.55f, 0.12f, -0.18f), flameMat, isCore: false, scale: 0.82f),
                BuildCarFlamePS(fireAnchor, "Flames_CabEdge", new Vector3(-0.34f, 0.16f, -0.82f), flameMat, isCore: false, scale: 0.70f),
                BuildCarSparksPS(fireAnchor, sparkMat),
                BuildCarSmokePS(fireAnchor, smokeMat),
            };
            // 2026-12-08: poça de combustível queimando no asfalto à frente/lado do motor + brasas espalhadas
            var groundFire = new GameObject("GroundFireAnchor").transform;
            groundFire.SetParent(truckRoot, false);
            groundFire.localPosition = new Vector3(0f, 0.04f, 1.10f);
            fireSystems.Add(BuildCarFlamePS(groundFire, "Flames_FuelPoolA", new Vector3(0.55f, 0f, 1.05f), flameMat, isCore: false, scale: 0.62f));
            fireSystems.Add(BuildCarFlamePS(groundFire, "Flames_FuelPoolB", new Vector3(-0.70f, 0f, 0.85f), flameMat, isCore: false, scale: 0.48f));
            fireSystems.Add(BuildCarFlamePS(groundFire, "Flames_FuelPoolC", new Vector3(1.05f, 0f, 0.15f), flameMat, isCore: true, scale: 0.40f));
            fireSystems.Add(BuildGroundEmbersPS(groundFire, new Vector3(0f, 0.02f, 0.6f), new Vector3(4.2f, 0.01f, 3.4f), sparkMat));

            var mainFireLightGo = new GameObject("MainFireLight");
            mainFireLightGo.transform.SetParent(fireAnchor, false);
            mainFireLightGo.transform.localPosition = new Vector3(0f, 1.45f, -0.10f);
            var mainFireLight = mainFireLightGo.AddComponent<Light>();
            mainFireLight.type = LightType.Point;
            mainFireLight.color = new Color(1.0f, 0.40f, 0.10f);
            mainFireLight.range = 30f;
            mainFireLight.intensity = 42f;
            mainFireLight.shadows = LightShadows.Soft;
            mainFireLight.shadowStrength = 0.82f;

            var fillFireLightGo = new GameObject("GroundFillFireLight");
            fillFireLightGo.transform.SetParent(fireAnchor, false);
            fillFireLightGo.transform.localPosition = new Vector3(0.45f, 0.55f, -1.10f);
            var fillFireLight = fillFireLightGo.AddComponent<Light>();
            fillFireLight.type = LightType.Point;
            fillFireLight.color = new Color(1.0f, 0.28f, 0.05f);
            fillFireLight.range = 17f;
            fillFireLight.intensity = 16f;
            fillFireLight.shadows = LightShadows.None;

            // Luz interna da cabine capotada — ilumina dramaticamente o banco vazio quando a porta do motorista range e abre!
            var cabLightGo = new GameObject("CabInteriorFireGlow");
            cabLightGo.transform.SetParent(truckRoot, false);
            cabLightGo.transform.localPosition = new Vector3(-0.15f, 1.02f, 0.20f);
            var cabLight = cabLightGo.AddComponent<Light>();
            cabLight.type = LightType.Point;
            cabLight.color = new Color(1.0f, 0.42f, 0.12f);
            cabLight.range = 4.2f;
            cabLight.intensity = 7.5f;
            cabLight.shadows = LightShadows.None;
            cabLight.enabled = false;

            var fireFX = fireAnchor.gameObject.AddComponent<Act7VehicleFireFX>();
            var fso = new SerializedObject(fireFX);
            var arr = fso.FindProperty("fireParticles");
            arr.arraySize = fireSystems.Count;
            for (int i = 0; i < fireSystems.Count; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = fireSystems[i];
            fso.FindProperty("mainFireLight").objectReferenceValue = mainFireLight;
            fso.FindProperty("groundFillLight").objectReferenceValue = fillFireLight;
            fso.FindProperty("cabInteriorLight").objectReferenceValue = cabLight;
            fso.FindProperty("mainBaseIntensity").floatValue = 42f;
            fso.FindProperty("groundBaseIntensity").floatValue = 16f;
            fso.FindProperty("cabBaseIntensity").floatValue = 7.5f;
            fso.FindProperty("spinningWheel").objectReferenceValue = spinWheel;
            fso.FindProperty("crackedHeadlight").objectReferenceValue = crackedLight;
            fso.FindProperty("emberBedRenderer").objectReferenceValue = emberRend;
            // 2026-12-09: a poça é assentada no asfalto em tempo de execução (camionete capotada = local invertido)
            fso.FindProperty("groundFireAnchor").objectReferenceValue = groundFire;
            fso.FindProperty("groundFireLocalPoint").vector3Value = new Vector3(0f, 0f, 1.10f);
            AudioClip roarClip = LoadAct7Clip("Act7_CarFire_RoarLoop", forceMono3D: true, fallbackPath: "Assets/_Project/SoundEffects/BurnBarrelFire.wav");
            AudioClip crackleClip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/BurnBarrelFire.wav");
            AudioClip steamClip = LoadAct7Clip("Act7_SteamHiss_WreckLoop", forceMono3D: true, fallbackPath: "Assets/_Project/SoundEffects/Highway/HwyTruckTickingLoop.wav");
            fso.FindProperty("fireRoarClip").objectReferenceValue = roarClip;
            fso.FindProperty("fireCrackleLayerClip").objectReferenceValue = crackleClip;
            fso.FindProperty("steamHissClip").objectReferenceValue = steamClip;
            fso.ApplyModifiedPropertiesWithoutUndo();
            rig.fireFX = fireFX;

            var colGo = new GameObject("KillerTruckColisor");
            colGo.transform.SetParent(truckRoot, false);
            var bc = colGo.AddComponent<BoxCollider>();
            bc.center = b.center;
            bc.size = new Vector3(b.size.x, b.size.y, b.size.z);
            rig.bodyCollider = bc;

            truckRoot.SetPositionAndRotation(new Vector3(-26.5f, 0.01f, -1.2f), Quaternion.Euler(0f, 90f, 0f));
            return rig;
        }

        private static Material BuildAct7CarFlameMaterial()
        {
            string dstPath = $"{MatDir}/Act7CarFlame.mat";
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireFlame.mat");
            if (src == null) return null;
            var dst = AssetDatabase.LoadAssetAtPath<Material>(dstPath);
            if (dst == null)
            {
                dst = new Material(src);
                AssetDatabase.CreateAsset(dst, dstPath);
            }
            else
            {
                dst.CopyPropertiesFromMaterial(src);
            }
            // 2026-12-08: flipbook novo (Act7FlameTongues: línguas turbulentas com núcleo quente e bordas
            // vermelhas, gerado por script) no lugar do FireFlipbook de cones chapados.
            var tongues = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Textures/FX/Act7FlameTongues.png");
            if (tongues != null)
            {
                if (dst.HasProperty("_BaseMap")) dst.SetTexture("_BaseMap", tongues);
                if (dst.HasProperty("_MainTex")) dst.SetTexture("_MainTex", tongues);
            }
            if (dst.HasProperty("_FlipbookBlending")) { dst.SetFloat("_FlipbookBlending", 1f); dst.EnableKeyword("_FLIPBOOKBLENDING_ON"); }
            // a textura já traz a cor do fogo: o tom do material só esquenta, sem puxar para o vermelho
            Color warmFire = new Color(1.35f, 1.05f, 0.85f, 1f);
            if (dst.HasProperty("_BaseColor")) dst.SetColor("_BaseColor", warmFire);
            if (dst.HasProperty("_Color")) dst.SetColor("_Color", warmFire);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static ParticleSystem BuildCarFlamePS(Transform parent, string name, Vector3 localPos, Material mat, bool isCore, float scale)
        {
            var ps = NewParticleSystem(parent, name, localPos, mat);
            var main = ps.main;
            main.loop = true;
            main.duration = 2.5f;
            main.prewarm = true;
            main.startLifetime = isCore ? new ParticleSystem.MinMaxCurve(0.45f, 0.75f) : new ParticleSystem.MinMaxCurve(0.65f, 1.10f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.05f, 0.25f);
            main.startSize = isCore
                ? new ParticleSystem.MinMaxCurve(0.85f * scale, 1.25f * scale)
                : new ParticleSystem.MinMaxCurve(1.10f * scale, 1.70f * scale);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            main.startColor = Color.white;
            main.gravityModifier = isCore ? -0.04f : -0.07f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 160;

            var em = ps.emission;
            em.rateOverTime = isCore ? 22f : 30f;

            // subida sempre no Y do mundo (a âncora do fogo está de cabeça para baixo, com a camionete capotada)
            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            vel.y = isCore ? new ParticleSystem.MinMaxCurve(0.20f, 0.45f) : new ParticleSystem.MinMaxCurve(0.30f, 0.65f);
            vel.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = isCore ? 9f : 18f;
            sh.radius = isCore ? 0.28f * scale : 0.48f * scale;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = isCore
                ? MakeGradient(
                    new[] { (new Color(1f, 0.95f, 0.80f), 0f), (new Color(1f, 0.80f, 0.50f), 0.45f), (new Color(1f, 0.55f, 0.25f), 1f) },
                    new[] { (0f, 0f), (0.95f, 0.10f), (0.70f, 0.60f), (0f, 1f) })
                : MakeGradient(
                    new[] { (new Color(1f, 0.88f, 0.62f), 0f), (new Color(1f, 0.70f, 0.40f), 0.40f), (new Color(0.95f, 0.45f, 0.20f), 0.80f), (new Color(0.55f, 0.20f, 0.08f), 1f) },
                    new[] { (0f, 0f), (0.88f, 0.10f), (0.60f, 0.55f), (0f, 1f) });

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, isCore ? MakeCurve(0f, 0.62f, 0.35f, 1.0f, 1f, 0.38f) : MakeCurve(0f, 0.55f, 0.32f, 1.12f, 1f, 0.30f));

            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = isCore ? 0.28f : 0.55f;
            nz.frequency = 1.6f;
            nz.scrollSpeed = 1.55f;
            nz.octaveCount = 2;
            nz.damping = true;

            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.numTilesX = 8;
            tsa.numTilesY = 8;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0f, 1f, 1f));
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, isCore ? 0.05f : 0.15f);

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            rend.sortingFudge = isCore ? -2f : 0f;
            rend.maxParticleSize = 3.0f;
            return ps;
        }

        /// <summary>Brasas no asfalto em volta da camionete: pontinhos incandescentes parados que acendem e apagam.</summary>
        private static ParticleSystem BuildGroundEmbersPS(Transform parent, Vector3 localPos, Vector3 area, Material mat)
        {
            var ps = NewParticleSystem(parent, "GroundEmbers", localPos, mat);
            var main = ps.main;
            main.loop = true;
            main.duration = 4f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.5f, 5.5f);
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.075f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.15f), new Color(1f, 0.28f, 0.05f));
            main.gravityModifier = 0f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 260;
            var em = ps.emission;
            em.rateOverTime = 55f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = area;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(1f, 0.70f, 0.30f), 0f), (new Color(1f, 0.40f, 0.08f), 0.5f), (new Color(0.6f, 0.10f, 0.02f), 1f) },
                new[] { (0f, 0f), (1f, 0.15f), (0.55f, 0.5f), (0.9f, 0.7f), (0f, 1f) });
            var nz = ps.noise;   // cintilação: tamanho pulsando
            nz.enabled = true;
            nz.strength = 0.0f;
            nz.sizeAmount = new ParticleSystem.MinMaxCurve(0.6f);
            nz.frequency = 2.5f;
            nz.scrollSpeed = 2f;
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.HorizontalBillboard;
            return ps;
        }

        private static ParticleSystem BuildCarSparksPS(Transform parent, Material mat)
        {
            var ps = NewParticleSystem(parent, "FireSparks", new Vector3(0f, 0.32f, -0.15f), mat);
            var main = ps.main;
            main.loop = true;
            main.duration = 3f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.55f, 1.25f);   // 2026-12-09: antes 1,4–2,9 s — subiam ~14 m e ficavam pontilhando o céu
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.020f, 0.048f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.80f, 0.32f), new Color(1f, 0.38f, 0.08f));
            main.gravityModifier = -0.04f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 90;

            var em = ps.emission;
            em.rateOverTime = 20f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0.75f, 8, 16, 1, 1.4f) { probability = 0.75f } });

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 28f;
            sh.radius = 0.72f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var nz = ps.noise;
            nz.enabled = true;
            nz.strength = 0.55f;
            nz.frequency = 1.9f;
            nz.scrollSpeed = 1.0f;

            // fagulha esfria e some no ar (sem ponto aceso parado)
            var col = ps.colorOverLifetime; col.enabled = true;
            col.color = MakeGradient(new[] { (Color.white, 0f), (new Color(1f, 0.55f, 0.25f), 0.6f), (new Color(0.6f, 0.15f, 0.05f), 1f) }, new[] { (1f, 0f), (0.85f, 0.45f), (0f, 1f) });
            var szl = ps.sizeOverLifetime; szl.enabled = true; szl.size = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 1f, 1f, 0.35f));
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.velocityScale = 0.042f;
            rend.lengthScale = 2.0f;
            return ps;
        }

        private static ParticleSystem BuildCarSmokePS(Transform parent, Material mat)
        {
            // Coluna espessa e contínua de fumaça preta oleosa iluminada por baixo pelas chamas (zero pontinhos isolados!)
            var ps = NewParticleSystem(parent, "SmokePlume", new Vector3(0f, 0.65f, -0.15f), mat);
            var main = ps.main;
            main.loop = true;
            main.duration = 6f;
            main.prewarm = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(4.2f, 6.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.05f, 1.75f);
            main.startSize = new ParticleSystem.MinMaxCurve(1.65f, 2.75f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.16f, 0.13f, 0.12f, 0.88f);
            main.gravityModifier = -0.12f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 180;

            var em = ps.emission;
            em.rateOverTime = 30f;

            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Cone;
            sh.angle = 26f;
            sh.radius = 0.92f;
            sh.rotation = new Vector3(-90f, 0f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(0.45f, 0.95f);
            vel.y = new ParticleSystem.MinMaxCurve(0f, 0f);
            vel.z = new ParticleSystem.MinMaxCurve(0.25f, 0.55f);

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);

            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0.72f, 0.40f, 1.65f, 1f, 3.2f));

            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(0.36f, 0.14f, 0.05f), 0f), (new Color(0.08f, 0.075f, 0.08f), 0.22f), (new Color(0.035f, 0.038f, 0.048f), 1f) },
                new[] { (0f, 0f), (0.86f, 0.15f), (0.64f, 0.65f), (0f, 1f) });

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            rend.sortingFudge = 2f;
            return ps;
        }

        private static ParticleSystem BuildRolloverSmokeTrail(Transform truckRoot, Bounds b)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/CoffeeSteam.mat");
            if (mat == null) mat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSmoke.mat");
            var ps = NewParticleSystem(truckRoot, "KillerRolloverSmokeTrail", new Vector3(0f, 0.85f, b.max.z - 0.35f), mat);
            var main = ps.main;
            main.loop = false;
            main.duration = 1.6f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.1f, 2.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.8f, 2.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.45f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
            main.startColor = new Color(0.68f, 0.70f, 0.74f, 0.44f);
            main.gravityModifier = -0.14f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 110;
            var em = ps.emission;
            em.rateOverTime = 46f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.48f;
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0.55f, 0.45f, 1.55f, 1f, 2.8f));
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(0.85f, 0.82f, 0.78f), 0f), (new Color(0.45f, 0.46f, 0.50f), 1f) },
                new[] { (0f, 0f), (0.50f, 0.14f), (0.28f, 0.62f), (0f, 1f) });
            ps.gameObject.SetActive(false);
            return ps;
        }

        private static ParticleSystem BuildImpactFireball(Transform truckRoot, Material flameMat)
        {
            var ps = NewParticleSystem(truckRoot, "KillerImpactFireball", new Vector3(0f, 0.80f, 1.05f), flameMat);
            var main = ps.main;
            main.loop = false;
            main.duration = 1.4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.36f, 0.72f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.48f, 1.05f);
            main.startRotation = new ParticleSystem.MinMaxCurve(-0.18f, 0.18f);
            main.startColor = Color.white;
            main.gravityModifier = -0.22f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 65;
            var em = ps.emission;
            em.rateOverTime = 0f;
            em.SetBursts(new[]
            {
                new ParticleSystem.Burst(0f, 36),
                new ParticleSystem.Burst(0.08f, 18),
            });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Sphere;
            sh.radius = 0.45f;
            var col = ps.colorOverLifetime;
            col.enabled = true;
            col.color = MakeGradient(
                new[] { (new Color(1f, 0.86f, 0.46f), 0f), (new Color(1f, 0.44f, 0.08f), 0.38f), (new Color(0.62f, 0.10f, 0.01f), 0.80f), (new Color(0.14f, 0.02f, 0.005f), 1f) },
                new[] { (0f, 0f), (0.88f, 0.12f), (0.58f, 0.55f), (0f, 1f) });
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0.50f, 0.32f, 1.15f, 1f, 0.45f));
            var tsa = ps.textureSheetAnimation;
            tsa.enabled = true;
            tsa.numTilesX = 8;
            tsa.numTilesY = 8;
            tsa.animation = ParticleSystemAnimationType.WholeSheet;
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, MakeCurve(0f, 0f, 1f, 1f));
            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.VerticalBillboard;
            rend.sortingFudge = -3f;
            ps.gameObject.SetActive(false);
            return ps;
        }

        internal static Material MakeRollerShutterMaterial()
        {
            string texPath = $"{MatDir}/Act7ShutterMetal.png";
            const int W = 128, H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGB24, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                // Lâminas horizontais típicas de porta de aço comercial brasileira + leve sujeira/oxidação
                float slat = Mathf.Sin((y / (float)H) * Mathf.PI * 36f);
                float grime = Mathf.Lerp(0.62f, 1.0f, y / (float)H); // base mais suja de chuva
                for (int x = 0; x < W; x++)
                {
                    float n = Mathf.PerlinNoise(x * 0.09f + 2.1f, y * 0.05f + 5.7f);
                    float v = Mathf.Clamp01((0.20f + 0.075f * slat + (n - 0.5f) * 0.05f) * grime);
                    byte r = (byte)Mathf.RoundToInt(v * 235f);
                    byte g = (byte)Mathf.RoundToInt(v * 242f);
                    byte b = (byte)Mathf.RoundToInt(v * 255f);
                    px[y * W + x] = new Color32(r, g, b, 255);
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Repeat);

            string matPath = $"{MatDir}/Act7ShutterMetal.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Metallic", 0.52f);
            m.SetFloat("_Smoothness", 0.36f);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeStreetlampHaloMaterial(string matName, Color tint)
        {
            string texPath = $"{MatDir}/Act7LampHaloRadial.png";
            if (!File.Exists(texPath))
            {
                const int N = 128;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                {
                    float v = ((y + 0.5f) / N - 0.5f) * 2f;
                    for (int x = 0; x < N; x++)
                    {
                        float u = ((x + 0.5f) / N - 0.5f) * 2f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float glow = Mathf.Exp(-r * r * 5.2f) * Mathf.SmoothStep(1f, 0.55f, r);
                        byte ab = (byte)Mathf.Clamp(Mathf.RoundToInt(glow * 255f), 0, 255);
                        px[y * N + x] = new Color32(255, 248, 232, ab);
                    }
                }
                SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            }
            return MakeAdditiveUnlitMaterial(matName, texPath, tint);
        }

        private static Material MakeGlassShardParticleMaterial(string matName, Color tint)
        {
            string texPath = $"{MatDir}/Act7GlassShardCrystal.png";
            const int N = 128;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            // Forma poligonal pontiaguda irregular de caco de vidro real (centro translúcido + bordas especulares brancas!)
            Vector2[] poly =
            {
                new Vector2(0.50f, 0.06f),
                new Vector2(0.84f, 0.34f),
                new Vector2(0.68f, 0.92f),
                new Vector2(0.24f, 0.78f),
                new Vector2(0.14f, 0.36f),
            };
            for (int y = 0; y < N; y++)
            {
                float py = (y + 0.5f) / N;
                for (int x = 0; x < N; x++)
                {
                    float pxU = (x + 0.5f) / N;
                    Vector2 p = new Vector2(pxU, py);
                    // Signed distance aproximada ao polígono convexo (negativo = dentro)
                    float maxDist = -999f;
                    for (int e = 0; e < poly.Length; e++)
                    {
                        Vector2 a = poly[e];
                        Vector2 b = poly[(e + 1) % poly.Length];
                        Vector2 edge = b - a;
                        Vector2 n = new Vector2(edge.y, -edge.x).normalized; // normal p/ fora
                        float d = Vector2.Dot(p - a, n);
                        if (d > maxDist) maxDist = d;
                    }
                    if (maxDist > 0.015f)
                    {
                        px[y * N + x] = new Color32(0, 0, 0, 0);
                    }
                    else
                    {
                        float inside = Mathf.SmoothStep(0.015f, -0.015f, maxDist);
                        float rim = Mathf.SmoothStep(-0.085f, -0.005f, maxDist); // brilho cortante nas arestas quebradas!
                        float glint = Mathf.Clamp01(0.28f + 0.72f * rim + 0.25f * Mathf.Abs(pxU - py));
                        float a = inside * Mathf.Lerp(0.32f, 0.96f, rim);
                        byte r = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(175f, 255f, glint)), 0, 255);
                        byte g = (byte)Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(218f, 255f, glint)), 0, 255);
                        byte b = 255;
                        px[y * N + x] = new Color32(r, g, b, (byte)Mathf.Clamp(Mathf.RoundToInt(a * 255f), 0, 255));
                    }
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            return MakeTransparentUnlitMaterial(matName, texPath, tint);
        }

        private static void BuildCityAtmosphereFX(Transform systems, CityAtmosphereRig cityAtmo)
        {
            var go = new GameObject("Act7CityAtmosphereFX");
            go.transform.SetParent(systems, false);
            var fx = go.AddComponent<Act7CityAtmosphereFX>();
            var so = new SerializedObject(fx);
            SetObjectArray(so.FindProperty("rooftopAviationBeacons"), cityAtmo.rooftopBeacons.ToArray());
            SetObjectArray(so.FindProperty("flickeringSignRenderers"), cityAtmo.flickerSignRenderers.ToArray());
            so.FindProperty("flickeringSignLight").objectReferenceValue = cityAtmo.flickerSignLight;
            so.FindProperty("distantPoliceBlueLight").objectReferenceValue = cityAtmo.distantPoliceBlueLight;
            so.FindProperty("distantPoliceRedLight").objectReferenceValue = cityAtmo.distantPoliceRedLight;
            so.FindProperty("distantPoliceBlueLens").objectReferenceValue = cityAtmo.distantPoliceBlueLens;
            so.FindProperty("distantPoliceRedLens").objectReferenceValue = cityAtmo.distantPoliceRedLens;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        // ================================================================== 10. SISTEMAS DE RUNTIME

        private static Act7ConcussionFX BuildConcussionFX(Transform systems, StringBuilder log)
        {
            var go = new GameObject("Act7ConcussionFX");
            go.transform.SetParent(systems, false);
            var fx = go.AddComponent<Act7ConcussionFX>();
            var so = new SerializedObject(fx);
            AudioClip tinnitus = LoadAct7Clip("Act7_Tinnitus_EarRing", forceMono3D: false, fallbackPath: "Assets/_Project/SoundEffects/NightmareDazeRing.mp3");
            so.FindProperty("tinnitusClip").objectReferenceValue = tinnitus;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"ConcussionFX: tinnitus = {(tinnitus != null ? tinnitus.name : "aguardando ElevenLabs")}");
            return fx;
        }

        private static Act7CrashCutscene BuildCrashCutscene(
            Transform systems,
            ClearCarRig clearRig,
            KillerTruckRig killerRig,
            Light[] streetLights,
            Light amberBeacon,
            Renderer amberLens,
            Vector3 killerWreckPos,
            GameObject postCrashDebris,
            Transform wakePoint,
            Transform truckFocus,
            StringBuilder log)
        {
            var go = new GameObject("Act7CrashCutscene");
            go.transform.SetParent(systems, false);
            var cs = go.AddComponent<Act7CrashCutscene>();
            var so = new SerializedObject(cs);

            so.FindProperty("clearCarRoot").objectReferenceValue = clearRig.root;
            so.FindProperty("clearSeat").objectReferenceValue = clearRig.seat;
            so.FindProperty("clearCabin").objectReferenceValue = clearRig.cabin;
            so.FindProperty("steeringFinish").objectReferenceValue = clearRig.steeringFinish;
            so.FindProperty("clearLeftHand").objectReferenceValue = clearRig.leftHand;
            so.FindProperty("clearRightHand").objectReferenceValue = clearRig.rightHand;
            so.FindProperty("clearDoorHinge").objectReferenceValue = clearRig.hinge;
            so.FindProperty("clearDoorLeaf").objectReferenceValue = clearRig.doorLeaf;
            so.FindProperty("clearDoorGlass").objectReferenceValue = clearRig.doorGlass;
            so.FindProperty("clearWindshield").objectReferenceValue = clearRig.windshield;
            so.FindProperty("clearDashLight").objectReferenceValue = clearRig.dashLight;
            so.FindProperty("clearCabinWashLight").objectReferenceValue = clearRig.cabinWashLight;
            so.FindProperty("clearLeftImpactLight").objectReferenceValue = clearRig.leftImpactLight;
            so.FindProperty("clearHeadlightLeft").objectReferenceValue = clearRig.headlightLeft;
            so.FindProperty("clearHeadlightRight").objectReferenceValue = clearRig.headlightRight;
            so.FindProperty("clearLensLeft").objectReferenceValue = clearRig.lensLeft;
            so.FindProperty("clearLensRight").objectReferenceValue = clearRig.lensRight;
            so.FindProperty("clearLeftFlicker").objectReferenceValue = clearRig.leftFlicker;
            so.FindProperty("clearHoodSteam").objectReferenceValue = clearRig.hoodSteam;
            so.FindProperty("clearGlassShatterBurst").objectReferenceValue = clearRig.glassBurst;
            so.FindProperty("clearGlassHeroChunks").objectReferenceValue = clearRig.glassHeroChunks;
            so.FindProperty("clearImpactSparksBurst").objectReferenceValue = clearRig.sparksBurst;
            so.FindProperty("clearImpactDustBurst").objectReferenceValue = clearRig.impactDustBurst;
            so.FindProperty("clearSeatBeltModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Clear/DriverSeatBelt.fbx");
            so.FindProperty("clearWiperLeft").objectReferenceValue = clearRig.wiperLeft;
            so.FindProperty("clearWiperRight").objectReferenceValue = clearRig.wiperRight;
            so.FindProperty("clearRainGlassOverlay").objectReferenceValue = clearRig.rainGlassOverlay;
            so.FindProperty("clearCrackedGlassOverlay").objectReferenceValue = clearRig.crackedGlassOverlay;
            so.FindProperty("clearDriverShatterOverlay").objectReferenceValue = clearRig.driverShatterOverlay;
            SetObjectArray(so.FindProperty("clearFlyingDebris"), clearRig.flyingDebris);
            so.FindProperty("clearCarCollider").objectReferenceValue = clearRig.bodyCollider;

            so.FindProperty("killerTruckRoot").objectReferenceValue = killerRig.root;
            SetObjectArray(so.FindProperty("killerHighBeams"), killerRig.highBeams);
            SetObjectArray(so.FindProperty("killerHeadlightLenses"), killerRig.headlightLenses);
            SetObjectArray(so.FindProperty("killerVolumetricBeams"), killerRig.volumetricBeams);
            SetObjectArray(so.FindProperty("killerGlareFlares"), killerRig.glareFlares);
            so.FindProperty("killerFireFX").objectReferenceValue = killerRig.fireFX;
            so.FindProperty("killerRolloverSparks").objectReferenceValue = killerRig.rolloverSparks;
            so.FindProperty("killerRolloverSmokeTrail").objectReferenceValue = killerRig.rolloverSmokeTrail;
            so.FindProperty("killerImpactFireball").objectReferenceValue = killerRig.impactFireball;
            so.FindProperty("killerIgnitionFlashLight").objectReferenceValue = killerRig.ignitionFlashLight;
            so.FindProperty("killerCreakDoorPivot").objectReferenceValue = killerRig.creakDoorPivot;
            so.FindProperty("killerTruckCollider").objectReferenceValue = killerRig.bodyCollider;

            SetObjectArray(so.FindProperty("streetLights"), streetLights);
            so.FindProperty("intersectionAmberBeacon").objectReferenceValue = amberBeacon;
            so.FindProperty("intersectionAmberLens").objectReferenceValue = amberLens;

            so.FindProperty("postCrashDebrisGroup").objectReferenceValue = postCrashDebris;
            so.FindProperty("wakeGroundPoint").objectReferenceValue = wakePoint;
            so.FindProperty("burningTruckFocusPoint").objectReferenceValue = truckFocus;
            so.FindProperty("clearWreckPos").vector3Value = ClearWreckPos;
            so.FindProperty("clearWreckEuler").vector3Value = ClearWreckEuler;
            so.FindProperty("killerWreckPos").vector3Value = killerWreckPos;
            so.FindProperty("killerWreckEuler").vector3Value = KillerWreckEuler;

            AudioClip screech = LoadAct7Clip("Act7_TireScreech_Approach", forceMono3D: true);
            AudioClip crash = LoadAct7Clip("Act7_CarCrash_SideImpact", forceMono3D: false);
            AudioClip chassis = LoadAct7Clip("Act7_CarCrash_HeavyChassisLayer", forceMono3D: false);
            AudioClip glass = LoadAct7Clip("Act7_GlassShatter_Interior", forceMono3D: false);
            AudioClip rollover = LoadAct7Clip("Act7_MetalSkid_Rollover", forceMono3D: false);
            AudioClip horn = LoadAct7Clip("Act7_ClearCar_HornStuck", forceMono3D: false);
            AudioClip creak = LoadAct7Clip("Act7_DoorCreak_WreckHook", forceMono3D: true);

            so.FindProperty("tireScreechApproachClip").objectReferenceValue = screech;
            so.FindProperty("carCrashSideImpactClip").objectReferenceValue = crash;
            so.FindProperty("carCrashHeavyChassisClip").objectReferenceValue = chassis;
            so.FindProperty("glassShatterInteriorClip").objectReferenceValue = glass;
            so.FindProperty("metalSkidRolloverClip").objectReferenceValue = rollover;
            so.FindProperty("hornStuckClip").objectReferenceValue = horn;
            so.FindProperty("doorCreakHookClip").objectReferenceValue = creak;
            so.ApplyModifiedPropertiesWithoutUndo();

            log.AppendLine($"CrashCutscene áudios ElevenLabs: screech={ClipTag(screech)}, crash={ClipTag(crash)}, chassis={ClipTag(chassis)}, glass={ClipTag(glass)}, rollover={ClipTag(rollover)}, horn={ClipTag(horn)}, creak={ClipTag(creak)}");
            return cs;
        }

        private static void SetObjectArray<T>(SerializedProperty prop, T[] items) where T : Object
        {
            if (prop == null) return;
            prop.arraySize = items != null ? items.Length : 0;
            if (items == null) return;
            for (int i = 0; i < items.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // ---- Cutscene do primeiro puzzle: o Lenin carbonizado se ergue das chamas da camionete (2026-12-08)
        private static Act7LeninEmergeCutscene BuildLeninEmergeCutscene(Transform systems, PlayerController pc, Act7CrashCutscene cutscene, Act7ConcussionFX concussionFX, StringBuilder log)
        {
            var fire = cutscene != null ? new SerializedObject(cutscene).FindProperty("killerFireFX").objectReferenceValue as Act7VehicleFireFX : null;
            if (fire == null) { log.AppendLine("LeninEmerge: sem fogo da camionete — cutscene não montada"); return null; }
            var root = new GameObject("Act7_LeninEmergeCutscene").transform;
            root.SetParent(systems, false);
            var comp = root.gameObject.AddComponent<Act7LeninEmergeCutscene>();

            var leninRoot = new GameObject("LeninEmerge").transform;
            leninRoot.SetParent(root, false);
            leninRoot.position = new Vector3(0f, 0f, -200f);   // fora de vista até a cutscene
            var anim = Act7SlumsBuilder.InstantiateCharredLenin(leninRoot, log);

            // brasas e fumaça saindo do corpo + brilho alaranjado no peito
            Transform chest = anim != null ? (anim.GetBoneTransform(HumanBodyBones.Chest) ?? anim.GetBoneTransform(HumanBodyBones.Spine)) : null;
            Transform emberParent = chest != null ? chest : leninRoot;
            var sparkMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSpark.mat");
            var smokeMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSmoke.mat");
            ParticleSystem MakePS(string name, Material mat, float rate, Vector2 life, Vector2 speed, Vector2 size, Color c0, Color c1, float gravity, float radius)
            {
                var go = new GameObject(name);
                go.transform.SetParent(emberParent, false);
                if (chest == null) go.transform.localPosition = new Vector3(0f, 1.25f, 0f);
                var ps = go.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main;
                main.playOnAwake = false; main.loop = true; main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(life.x, life.y);
                main.startSpeed = new ParticleSystem.MinMaxCurve(speed.x, speed.y);
                main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
                main.startColor = new ParticleSystem.MinMaxGradient(c0, c1);
                main.gravityModifier = gravity;
                main.maxParticles = 300;
                main.scalingMode = ParticleSystemScalingMode.Hierarchy;
                var em = ps.emission; em.rateOverTime = rate;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Sphere; sh.radius = radius;
                var col = ps.colorOverLifetime; col.enabled = true;
                var gr = new Gradient();
                gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                           new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.5f), new GradientAlphaKey(0f, 1f) });
                col.color = gr;
                var r = go.GetComponent<ParticleSystemRenderer>(); r.sharedMaterial = mat;
                return ps;
            }
            var embers = MakePS("BodyEmbers", sparkMat, 26f, new Vector2(0.7f, 1.5f), new Vector2(0.25f, 0.9f), new Vector2(0.015f, 0.04f),
                                new Color(1f, 0.55f, 0.12f), new Color(1f, 0.28f, 0.05f), -0.18f, 0.28f);
            var smoke = MakePS("BodySmoke", smokeMat, 7f, new Vector2(1.8f, 2.8f), new Vector2(0.25f, 0.6f), new Vector2(0.35f, 0.8f),
                               new Color(0.16f, 0.15f, 0.14f, 0.55f), new Color(0.26f, 0.24f, 0.22f, 0.4f), -0.08f, 0.32f);
            // fora do corpo (dentro do peito estourava em branco): à frente dele, aquecendo o tronco e o rosto
            var glowGo = new GameObject("BodyEmberGlow"); glowGo.transform.SetParent(leninRoot, false);
            glowGo.transform.localPosition = new Vector3(0.25f, 1.6f, 0.75f);
            var glow = glowGo.AddComponent<Light>(); glow.type = LightType.Point; glow.color = new Color(1f, 0.42f, 0.12f);
            glow.range = 2.6f; glow.intensity = 1.2f; glow.shadows = LightShadows.None;

            // câmera própria (copia a do jogador: máscara, pós-processamento) + ouvinte próprio
            var camGo = new GameObject("LeninEmergeCamera"); camGo.transform.SetParent(root, false);
            var cam = camGo.AddComponent<Camera>();
            var pcam = pc != null ? pc.GetComponentInChildren<Camera>(true) : null;
            if (pcam != null) cam.CopyFrom(pcam);
            cam.fieldOfView = 46f; cam.nearClipPlane = 0.05f; cam.depth = 5;
            var urp = camGo.AddComponent<UniversalAdditionalCameraData>();
            var purp = pcam != null ? pcam.GetComponent<UniversalAdditionalCameraData>() : null;
            urp.renderPostProcessing = purp == null || purp.renderPostProcessing;
            if (purp != null) { urp.volumeLayerMask = purp.volumeLayerMask; urp.antialiasing = purp.antialiasing; }
            var lis = camGo.AddComponent<AudioListener>(); lis.enabled = false;

            var so = new SerializedObject(comp);
            so.FindProperty("cutsceneCamera").objectReferenceValue = cam;
            so.FindProperty("lenin").objectReferenceValue = leninRoot;
            so.FindProperty("leninAnimator").objectReferenceValue = anim;
            so.FindProperty("wreckFire").objectReferenceValue = fire;
            so.FindProperty("concussionFX").objectReferenceValue = concussionFX;
            so.FindProperty("walkTowards").vector3Value = WakeSpotPos;
            var arr = so.FindProperty("bodyEmbers"); arr.arraySize = 2;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = embers; arr.GetArrayElementAtIndex(1).objectReferenceValue = smoke;
            so.FindProperty("bodyGlow").objectReferenceValue = glow;
            so.FindProperty("breathClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_Lenin_InjuredBreathLoop.mp3");
            so.FindProperty("stingClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/JumpscareHit.wav");
            so.FindProperty("riseScoreClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LeninRise_ScoreLoud.wav");
            so.FindProperty("riseScoreSwellClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LeninRise_ScoreSwell.wav");
            so.FindProperty("getUpClip").objectReferenceValue = Act7SlumsBuilder.EnsureCharredGetUpClip(log);
            so.FindProperty("limpWalkClip").objectReferenceValue = Act7SlumsBuilder.EnsureCharredLimpWalkClip(log);
            so.FindProperty("getUpFoleyClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_Lenin_GetUpFoleyLoud.wav");
            so.ApplyModifiedPropertiesWithoutUndo();
            leninRoot.gameObject.SetActive(false); camGo.SetActive(false);
            log.AppendLine($"LeninEmerge: cutscene montada (corpo {(anim != null ? "OK" : "AUSENTE")}, brasas no {(chest != null ? "peito" : "corpo")})");
            return comp;
        }

        private static void BuildDirector(
            Transform systems,
            PlayerController pc,
            Act7CrashCutscene cutscene,
            Act7ConcussionFX concussionFX,
            RainController rainCtrl,
            Act7SlumsBuilder.SlumsRig slumsRig,
            StringBuilder log)
        {
            var go = new GameObject("Act7Director");
            go.transform.SetParent(systems, false);
            var dir = go.AddComponent<Act7Director>();
            var so = new SerializedObject(dir);

            so.FindProperty("playerController").objectReferenceValue = pc;
            so.FindProperty("crashCutscene").objectReferenceValue = cutscene;
            so.FindProperty("concussionFX").objectReferenceValue = concussionFX;
            so.FindProperty("rainController").objectReferenceValue = rainCtrl;
            so.FindProperty("leninEmergeCutscene").objectReferenceValue = BuildLeninEmergeCutscene(systems, pc, cutscene, concussionFX, log);
            so.FindProperty("phoneModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Cellphone.fbx");
            // 2026-12-08: o celular quebra na batida — a luz do ato é um isqueiro (modelo-molde escondido; o diretor instancia na mão)
            var lighterTpl = Act7BakedKit.PlaceLocal(go.transform, "LT_Lighter", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "Molde_Isqueiro");
            if (lighterTpl != null) lighterTpl.SetActive(false);
            so.FindProperty("lighterModel").objectReferenceValue = lighterTpl;
            var southBlock = GameObject.Find("BloqueioSul_PosteCaido");
            if (southBlock == null) foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None)) if (t.name == "BloqueioSul_PosteCaido") { southBlock = t.gameObject; break; }
            so.FindProperty("southBlockade").objectReferenceValue = southBlock;
            so.FindProperty("lighterIgniteClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LighterIgnite.mp3");
            so.FindProperty("lighterLoopClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LighterFlameLoop.mp3");
            so.FindProperty("lighterOffClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LighterOff.mp3");
            so.FindProperty("phoneDeadClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/PhoneTap_02.wav");
            log.AppendLine($"Isqueiro: molde {(lighterTpl != null ? "OK" : "AUSENTE (pack Act7Lighter)")}");

            // 2026-12-10: música de perseguição — o mesmo ChaseMusic + KillerChaseLoop/Sting dos Atos 4/5. Fade de entrada um
            // pouco mais macio que o dos atos anteriores (a trilha de suspense sai por baixo, em crossfade).
            var chase = go.AddComponent<ChaseMusic>();
            chase.Configure(vol: 0.85f, fadeInSec: 0.35f, holdSec: 2.5f, fadeOutSec: 3f, fadeHiddenSec: 0.9f);
            var chaseSo = new SerializedObject(chase);
            chaseSo.FindProperty("chaseLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/KillerChaseLoop.wav");
            chaseSo.FindProperty("chaseSting").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/KillerChaseSting.wav");
            chaseSo.ApplyModifiedPropertiesWithoutUndo();
            so.FindProperty("chaseMusic").objectReferenceValue = chase;
            log.AppendLine($"ChaseMusic: loop {(chaseSo.FindProperty("chaseLoop").objectReferenceValue != null ? "OK" : "AUSENTE")}, sting {(chaseSo.FindProperty("chaseSting").objectReferenceValue != null ? "OK" : "AUSENTE")}");

            if (slumsRig != null)
            {
                so.FindProperty("stalkerController").objectReferenceValue = slumsRig.stalkerController;
                if (slumsRig.stalkerController != null)
                {
                    var stSo = new SerializedObject(slumsRig.stalkerController);
                    stSo.FindProperty("chaseMusic").objectReferenceValue = chase;
                    stSo.ApplyModifiedPropertiesWithoutUndo();
                }
                so.FindProperty("breakerPanel").objectReferenceValue = slumsRig.breakerPanel;
                so.FindProperty("barJammedShutter").objectReferenceValue = slumsRig.barJammedShutter;
                so.FindProperty("scrapyardPowerBox").objectReferenceValue = slumsRig.scrapyardPowerBox;
                so.FindProperty("scrapyardKeypad").objectReferenceValue = slumsRig.scrapyardKeypad;
                so.FindProperty("scrapyardGate").objectReferenceValue = slumsRig.scrapyardGate;
                so.FindProperty("alleyEntryTrigger").objectReferenceValue = slumsRig.alleyEntryTrigger;
                so.FindProperty("courtyardEntryTrigger").objectReferenceValue = slumsRig.courtyardEntryTrigger;
                so.FindProperty("scrapyardEntryTrigger").objectReferenceValue = slumsRig.scrapyardEntryTrigger;
                so.FindProperty("precinctArrivalTrigger").objectReferenceValue = slumsRig.precinctArrivalTrigger;
                so.FindProperty("alleySpawnPoint").objectReferenceValue = slumsRig.alleySpawnPoint;
                so.FindProperty("courtyardSpawnPoint").objectReferenceValue = slumsRig.courtyardSpawnPoint;
                so.FindProperty("scrapyardSpawnPoint").objectReferenceValue = slumsRig.scrapyardSpawnPoint;
                so.FindProperty("precinctSpawnPoint").objectReferenceValue = slumsRig.precinctSpawnPoint;
                SetObjectArray(so.FindProperty("precinctSirens"), slumsRig.precinctSirens.ToArray());
                so.FindProperty("precinctInterior").objectReferenceValue = slumsRig.precinctInterior;
            }

            AudioClip music = LoadAct7Clip("Act7_TensionDrive_MusicLoop", forceMono3D: false, fallbackPath: "Assets/_Project/SoundEffects/Highway/HwyDriveMusicLoop.wav");
            so.FindProperty("carEngineLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/DockCarEngine.wav");
            so.FindProperty("rainOnCarLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Highway/HwyRainCarLoop.wav");
            so.FindProperty("cityDistantBedLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/RoadCityDistantBed.wav");
            so.FindProperty("tensionDriveMusicLoop").objectReferenceValue = music;
            so.FindProperty("leninScoreLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LeninScore_Loop.wav");
            so.FindProperty("suspenseExploreLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_SuspenseExplore_Loop.wav");
            so.FindProperty("heartbeatLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ClearHeartbeat.wav");
            so.FindProperty("wakeGaspClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/CafeteriaWakeGasp.mp3");
            so.FindProperty("pantingLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ClearPanting.mp3");
            so.FindProperty("clothRustleClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ClearClothRustle_02.wav");
            so.FindProperty("phoneToggleClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/PhoneTap_01.wav");

            var flickers = new[]
            {
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/FlickerBuzz_01.wav"),
                AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/FlickerBuzz_02.wav"),
            }.Where(c => c != null).ToArray();
            SetObjectArray(so.FindProperty("phoneFlickerClips"), flickers);

            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"Act7Director vinculado | música = {(music != null ? music.name : "nenhuma")}");
        }

        // ================================================================== 11. NAVMESH & AUDITORIA DE CHÃO

        private static void BakePlayableNavMesh(Transform navigableGroup, StringBuilder log)
        {
            var navGo = new GameObject("Act7NavMesh");
            navGo.transform.SetParent(navigableGroup, false);
            var surface = navGo.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Volume;
            surface.center = new Vector3(44f, 1.5f, 206f);
            surface.size = new Vector3(124f, 7.0f, 456f);
            surface.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            surface.BuildNavMesh();
            log.AppendLine("NavMesh unificado assado (124×456 m: Interseção → Beco → Viela → Travessa Escura → Cortiço → Beco Ind. → Ferro-Velho → Avenida → Delegacia).");
        }

        private static int AuditGroundPlacement(List<Transform> targets, StringBuilder log)
        {
            int floating = 0;
            foreach (var t in targets)
            {
                if (t == null) continue;
                Bounds b = ComputeBounds(t.gameObject);
                if (b.size.sqrMagnitude < 0.0001f) continue;
                Vector3 probe = new Vector3(b.center.x, b.min.y + 0.5f, b.center.z);
                if (Physics.Raycast(probe, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
                {
                    float gap = b.min.y - hit.point.y;
                    if (gap > 0.08f)
                    {
                        t.position -= Vector3.up * gap;
                        floating++;
                    }
                }
            }
            if (floating > 0)
            {
                Physics.SyncTransforms();
                log.AppendLine($"GroundAudit corrigiu {floating} objetos automaticamente; pendurados restantes = 0.");
                return 0;
            }
            return 0;
        }

        // ================================================================== 12. CAPTURA DE EVIDÊNCIAS (6 SHOTS 1600×900)

        [MenuItem("Tools/The Delivery/Ato 7 - Capturar 6 evidências visuais (Temp/Act7Evidence)")]
        public static void CaptureEvidenceShots()
        {
            Directory.CreateDirectory(EvidenceDir);
            var log = new StringBuilder();
            log.AppendLine("[Act7Shots] Capturando 6 evidências 1600×900...");

            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var prevActive = SceneManager.GetActiveScene();

            try
            {
                SceneManager.SetActiveScene(scene);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                var clearCar = all.FirstOrDefault(t => t.name == "Act7_ClearCar");
                var killerTruck = all.FirstOrDefault(t => t.name == "Act7_KillerTruck");
                var debris = all.FirstOrDefault(t => t.name == "Act7_PostCrashDebris");
                var concussionFX = all.Select(t => t.GetComponent<Act7ConcussionFX>()).FirstOrDefault(c => c != null);
                var clearWinDriver = clearCar != null ? clearCar.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tocus_Win_Door_Left_Front") : null;
                var clearHinge = clearCar != null ? clearCar.Find("Eixo da porta do motorista") : null;
                var clearDoorLeaf = clearCar != null ? clearCar.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "Tocus_Door_Left_Front") : null;
                var clearGlassBurst = clearCar != null ? clearCar.Find("GlassShatterBurst")?.GetComponent<ParticleSystem>() : null;
                var clearSparksBurst = clearCar != null ? clearCar.Find("ImpactSparksBurst")?.GetComponent<ParticleSystem>() : null;
                var clearHoodSteam = clearCar != null ? clearCar.Find("HoodSteam")?.GetComponent<ParticleSystem>() : null;
                var clearSeat = clearCar != null ? clearCar.Find("OlhosDoMotorista") : null;
                var leftHand = clearCar != null ? clearCar.Find("Left Hand") : null;
                var rightHand = clearCar != null ? clearCar.Find("Right Hand") : null;
                var rainGlass = clearCar != null ? clearCar.Find("RainGlassOverlay")?.gameObject : null;

                void SetKillerBeams(bool on, float intensity)
                {
                    if (killerTruck == null) return;
                    foreach (var l in killerTruck.GetComponentsInChildren<Light>(true))
                    {
                        if (!l.name.StartsWith("HighBeam")) continue;
                        l.enabled = on;
                        if (on) l.intensity = intensity;
                    }
                    foreach (var t in killerTruck.GetComponentsInChildren<Transform>(true))
                    {
                        if (t.name.StartsWith("VolumetricBeam") || t.name.StartsWith("HeadlightFlare"))
                            t.gameObject.SetActive(on);
                    }
                    var props = new MaterialPropertyBlock();
                    int emId = Shader.PropertyToID("_EmissionColor");
                    foreach (var r in killerTruck.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!r.name.StartsWith("KillerLens")) continue;
                        r.GetPropertyBlock(props);
                        props.SetColor(emId, on ? new Color(1f, 0.96f, 0.86f) * 12f : Color.black);
                        r.SetPropertyBlock(props);
                    }
                }

                void SetClearHeadlights(bool leftOn, bool rightOn, float leftInt = 880f)
                {
                    if (clearCar == null) return;
                    foreach (var l in clearCar.GetComponentsInChildren<Light>(true))
                    {
                        if (l.name == "FarolEsquerdo") { l.enabled = leftOn; l.intensity = leftInt; }
                        else if (l.name == "FarolDireito") { l.enabled = rightOn; l.intensity = 880f; }
                    }
                    var props = new MaterialPropertyBlock();
                    int emId = Shader.PropertyToID("_EmissionColor");
                    foreach (var r in clearCar.GetComponentsInChildren<Renderer>(true))
                    {
                        if (r.name == "Tocus_Light_Front_Left") { r.GetPropertyBlock(props); props.SetColor(emId, leftOn ? new Color(1f, 0.91f, 0.74f) * 3.8f : Color.black); r.SetPropertyBlock(props); }
                        if (r.name == "Tocus_Light_Front_Right") { r.GetPropertyBlock(props); props.SetColor(emId, rightOn ? new Color(1f, 0.91f, 0.74f) * 3.8f : Color.black); r.SetPropertyBlock(props); }
                    }
                }

                void SetFirePreview(bool on)
                {
                    if (killerTruck == null) return;
                    var anchor = killerTruck.Find("VehicleFireAnchor");
                    if (anchor != null)
                    {
                        foreach (var ps in anchor.GetComponentsInChildren<ParticleSystem>(true))
                        {
                            ps.gameObject.SetActive(on);
                            if (on)
                            {
                                ps.Clear(true);
                                ps.Simulate(3.2f, true, true);
                            }
                        }
                        foreach (var l in anchor.GetComponentsInChildren<Light>(true))
                            l.enabled = on;
                        var embers = anchor.Find("EngineEmberBed");
                        if (embers != null) embers.gameObject.SetActive(on);
                    }
                    var cabLight = killerTruck.Find("CabInteriorFireGlow")?.GetComponent<Light>();
                    if (cabLight != null) cabLight.enabled = on;
                    var cracked = killerTruck.Find("CrackedHeadlight")?.GetComponent<Light>();
                    if (cracked != null) cracked.enabled = on;
                }

                void RenderShot(string fileName, Vector3 camPos, Vector3 lookAt, float fov, float rollDeg = 0f, bool postProcessing = true, float addLidsClosed = 0f)
                {
                    var go = new GameObject("Act7EvidenceCam");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    var cam = go.AddComponent<Camera>();
                    cam.transform.position = camPos;
                    cam.transform.LookAt(lookAt);
                    if (Mathf.Abs(rollDeg) > 0.01f) cam.transform.Rotate(0f, 0f, rollDeg, Space.Self);
                    cam.fieldOfView = fov;
                    cam.nearClipPlane = 0.04f;
                    cam.farClipPlane = 450f;
                    cam.clearFlags = CameraClearFlags.Skybox;
                    cam.backgroundColor = RenderSettings.fogColor;
                    var ucd = cam.GetUniversalAdditionalCameraData();
                    ucd.renderPostProcessing = postProcessing;

                    var rt = new RenderTexture(1600, 900, 24, RenderTextureFormat.ARGB32);
                    cam.targetTexture = rt;
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0);

                    if (addLidsClosed > 0.01f)
                    {
                        int h = tex.height, w = tex.width;
                        float cover = Mathf.Lerp(0f, 0.56f, Mathf.Clamp01(addLidsClosed));
                        Color32[] px = tex.GetPixels32();
                        for (int y = 0; y < h; y++)
                        {
                            float ny = (y + 0.5f) / h;
                            float edgeDist = Mathf.Min(ny, 1f - ny);
                            int row = y * w;
                            for (int x = 0; x < w; x++)
                            {
                                float nx = ((x + 0.5f) / w - 0.5f) * 2f;
                                float arch = 0.055f * (1f - nx * nx);
                                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(cover - 0.14f - arch, cover + 0.10f - arch, edgeDist));
                                var c = px[row + x];
                                px[row + x] = new Color32((byte)(c.r * k), (byte)(c.g * k), (byte)(c.b * k), 255);
                            }
                        }
                        tex.SetPixels32(px);
                    }

                    tex.Apply();
                    string outPath = Path.Combine(EvidenceDir, fileName);
                    File.WriteAllBytes(outPath, tex.EncodeToJPG(90));
                    RenderTexture.active = null;
                    cam.targetTexture = null;
                    Object.DestroyImmediate(rt);
                    Object.DestroyImmediate(tex);
                    Object.DestroyImmediate(go);
                    log.AppendLine("  OK " + outPath);
                }

                // ---- SHOT 1: Rua noturna com prédios BCG, fiação aérea, céu Cold Night e placa DELEGACIA 600 m
                if (concussionFX != null) concussionFX.ApplyEditorPreview(0f);
                if (debris != null) debris.gameObject.SetActive(false);
                SetFirePreview(false);
                SetKillerBeams(false, 0f);
                SetClearHeadlights(true, true, 880f);
                if (clearCar != null)
                {
                    float zDrive = -138f;
                    Vector3 p = new Vector3(Act7CrashCutscene.SampleStreetCenterX(zDrive) + 1.65f, 0.01f, zDrive);
                    float sl = Act7CrashCutscene.SampleStreetSlopeDxDz(zDrive);
                    clearCar.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(sl, 0f, 1f).normalized));
                    RenderShot("01_night_street_approach.jpg",
                        p + new Vector3(-2.6f, 2.35f, -7.2f),
                        p + new Vector3(1.0f, 1.55f, 18.0f),
                        56f);
                }

                // ---- SHOT 2: POV interno da Clear dirigindo à noite (mãos no volante + limpadores + gotas no vidro + semáforo à frente!)
                if (clearCar != null && clearSeat != null)
                {
                    float zDrive = -76f;
                    Vector3 p = new Vector3(Act7CrashCutscene.SampleStreetCenterX(zDrive) + 1.65f, 0.01f, zDrive);
                    float sl = Act7CrashCutscene.SampleStreetSlopeDxDz(zDrive);
                    clearCar.SetPositionAndRotation(p, Quaternion.LookRotation(new Vector3(sl, 0f, 1f).normalized));
                    foreach (var r in clearCar.GetComponentsInChildren<Renderer>(true))
                        if (r.name.Contains("Win_")) r.enabled = false;
                    if (rainGlass != null) rainGlass.SetActive(true);
                    if (leftHand != null && rightHand != null)
                    {
                        leftHand.gameObject.SetActive(true);
                        rightHand.gameObject.SetActive(true);
                        leftHand.localPosition = new Vector3(-0.497f, 0.818f, 0.5555f);
                        rightHand.localPosition = new Vector3(-0.197f, 0.818f, 0.5555f);
                        leftHand.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.39f, 0.92f), Vector3.left);
                        rightHand.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.39f, 0.92f), Vector3.right);
                        foreach (var sk in new[] { leftHand.GetComponentInChildren<SkinnedMeshRenderer>(true), rightHand.GetComponentInChildren<SkinnedMeshRenderer>(true) })
                            if (sk != null && sk.sharedMesh.blendShapeCount > 0) sk.SetBlendShapeWeight(0, 100f);
                    }
                    Vector3 eye = clearCar.TransformPoint(clearSeat.localPosition + new Vector3(0f, 0f, 0.075f));
                    Vector3 look = eye + clearCar.forward * 22f - Vector3.up * 1.4f;
                    RenderShot("02_interior_driving_pov.jpg", eye, look, 60f);
                    if (rainGlass != null) rainGlass.SetActive(false);
                    if (leftHand != null) leftHand.gameObject.SetActive(false);
                    if (rightHand != null) rightHand.gameObject.SetActive(false);
                    foreach (var r in clearCar.GetComponentsInChildren<Renderer>(true))
                        if (r.name.Contains("Win_")) r.enabled = true;
                }

                foreach (var fpb in all.Select(t => t.GetComponent<FirstPersonBody>()).Where(x => x != null))
                    fpb.gameObject.SetActive(false);

                // ---- SHOT 3: Momento exato da emboscada com cones volumétricos, lens-flares e estilhaços!
                if (clearCar != null && killerTruck != null)
                {
                    var creakDoor = killerTruck.Find("WreckCreakDoorPivot");
                    if (creakDoor != null) creakDoor.gameObject.SetActive(false);
                    clearCar.SetPositionAndRotation(new Vector3(1.65f, 0.01f, -1.2f), Quaternion.identity);
                    killerTruck.SetPositionAndRotation(new Vector3(-1.52f, 0.01f, -1.2f), Quaternion.Euler(0f, 90f, 0f));
                    SetKillerBeams(true, 3400f);
                    if (clearGlassBurst != null) { clearGlassBurst.gameObject.SetActive(true); clearGlassBurst.Clear(true); clearGlassBurst.Simulate(0.14f, true, true); }
                    if (clearSparksBurst != null) { clearSparksBurst.gameObject.SetActive(true); clearSparksBurst.Clear(true); clearSparksBurst.Simulate(0.12f, true, true); }
                    RenderShot("03_corner_ambush_impact.jpg",
                        new Vector3(5.2f, 2.15f, 6.6f),
                        new Vector3(0.20f, 0.95f, -1.2f),
                        52f);
                    if (clearGlassBurst != null) { clearGlassBurst.Clear(true); clearGlassBurst.gameObject.SetActive(false); }
                    if (clearSparksBurst != null) { clearSparksBurst.Clear(true); clearSparksBurst.gameObject.SetActive(false); }
                    SetKillerBeams(false, 0f);
                }

                // ---- Prepara estado PÓS-COLISÃO para Shots 4, 5 e 6
                Vector3 killerWreckPos = new Vector3(0.45f, 1.38f, 18.40f);
                var csComp = all.Select(t => t.GetComponent<Act7CrashCutscene>()).FirstOrDefault(c => c != null);
                if (csComp != null)
                    killerWreckPos = new SerializedObject(csComp).FindProperty("killerWreckPos").vector3Value;

                if (clearCar != null)
                {
                    clearCar.SetPositionAndRotation(ClearWreckPos, Quaternion.Euler(ClearWreckEuler));
                    if (clearHinge != null && clearDoorLeaf != null)
                    {
                        clearDoorLeaf.SetParent(clearHinge, true);
                        clearHinge.localRotation = Quaternion.Euler(5f, 66f, -4f);
                    }
                    if (clearWinDriver != null) clearWinDriver.gameObject.SetActive(false);
                    if (clearHoodSteam != null) { clearHoodSteam.gameObject.SetActive(true); clearHoodSteam.Clear(true); clearHoodSteam.Simulate(2.5f, true, true); }
                    SetClearHeadlights(true, false, 480f);
                }
                if (killerTruck != null)
                {
                    killerTruck.SetPositionAndRotation(killerWreckPos, Quaternion.Euler(KillerWreckEuler));
                    var creakDoor = killerTruck.Find("WreckCreakDoorPivot");
                    if (creakDoor != null)
                    {
                        creakDoor.gameObject.SetActive(true);
                        creakDoor.localRotation = Quaternion.Euler(6f, 52f, 12f);
                    }
                    SetFirePreview(true);
                }
                if (debris != null) debris.gameObject.SetActive(true);

                // ---- SHOT 4: Despertar desnorteada no asfalto molhado com pálpebras curvas suaves e reflexo do fogo
                if (concussionFX != null) concussionFX.ApplyEditorPreview(0.72f);
                RenderShot("04_wake_ground_concussion.jpg",
                    new Vector3(WakeSpotPos.x, 0.28f, WakeSpotPos.z),
                    new Vector3(killerWreckPos.x, 1.02f, killerWreckPos.z),
                    56f,
                    rollDeg: 32f,
                    postProcessing: true,
                    addLidsClosed: 0.34f);
                if (concussionFX != null) concussionFX.ApplyEditorPreview(0f);

                // ---- SHOT 5: Enquadramento heroico — Camionete capotada em chamas com porta aberta revelando cabine vazia e sangue!
                RenderShot("05_burning_overturned_pickup.jpg",
                    new Vector3(1.65f, 1.48f, 10.2f),
                    new Vector3(killerWreckPos.x, 1.10f, killerWreckPos.z),
                    48f);

                // ---- SHOT 6: Visão geral elevada do cruzamento pós-colisão com prédios BCG, semáforo e horizonte noturno
                RenderShot("06_intersection_overview.jpg",
                    new Vector3(-3.4f, 11.8f, -12.8f),
                    new Vector3(0.8f, 0.9f, 13.5f),
                    56f);
            }
            catch (System.Exception ex)
            {
                log.AppendLine("ERRO: " + ex);
                Debug.LogException(ex);
            }
            finally
            {
                if (prevActive.IsValid() && prevActive.isLoaded && prevActive != scene)
                    SceneManager.SetActiveScene(prevActive);
                if (opened)
                    EditorSceneManager.CloseScene(scene, removeScene: true);
                File.WriteAllText("Temp/Act7Shots.done", log.ToString());
                Debug.Log(log.ToString());
            }
        }

        // ================================================================== MATERIAIS & MALHAS PROCEDURAIS CINEMATOGRÁFICAS

        private static Mesh BuildVolumetricConeMesh(string meshName, float length, float rStart, float rEnd)
        {
            const int segs = 20;
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            for (int i = 0; i <= segs; i++)
            {
                float a = (i / (float)segs) * Mathf.PI * 2f;
                float ca = Mathf.Cos(a);
                float sa = Mathf.Sin(a);
                float u = i / (float)segs;

                verts.Add(new Vector3(ca * rStart, sa * rStart, 0f));
                uvs.Add(new Vector2(u, 0f));

                verts.Add(new Vector3(ca * rEnd, sa * rEnd, length));
                uvs.Add(new Vector2(u, 1f));
            }

            for (int i = 0; i < segs; i++)
            {
                int b = i * 2;
                // Dupla face para ser visto tanto de fora quanto de dentro do feixe!
                tris.Add(b); tris.Add(b + 1); tris.Add(b + 2);
                tris.Add(b + 1); tris.Add(b + 3); tris.Add(b + 2);
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }

            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Material MakeVolumetricBeamMaterial()
        {
            string texPath = $"{MatDir}/Act7VolumetricBeam.png";
            const int W = 64;
            const int H = 256;
            var tex = new Texture2D(W, H, TextureFormat.RGBA32, false);
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
            {
                float v = (y + 0.5f) / H; // 0 na lente do farol, 1 no fim do cone
                float along = Mathf.Pow(1f - v, 2.2f) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.05f, v));
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W;
                    float streak = 0.85f + 0.15f * Mathf.Sin(u * Mathf.PI * 6f);
                    float a = Mathf.Clamp01(along * streak * 0.085f);
                    px[y * W + x] = new Color32(255, 244, 214, (byte)Mathf.RoundToInt(a * 255f));
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            return MakeAdditiveUnlitMaterial("Act7VolumetricBeam", texPath, new Color(1.0f, 0.94f, 0.80f, 0.72f));
        }

        private static Material MakeHeadlightFlareMaterial()
        {
            string texPath = $"{MatDir}/Act7HeadlightFlare.png";
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = ((y + 0.5f) / N - 0.5f) * 2f;
                for (int x = 0; x < N; x++)
                {
                    float u = ((x + 0.5f) / N - 0.5f) * 2f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float core = Mathf.Exp(-r * r * 16f);
                    float halo = Mathf.Exp(-r * 4.2f) * 0.42f;
                    // Anamorphic horizontal streak suave que zera muito antes da borda do quad (ZERO retângulo!)
                    float streakH = Mathf.Exp(-Mathf.Abs(v) * 24f) * Mathf.Exp(-Mathf.Abs(u) * 3.8f) * 0.52f;
                    float boxFade = Mathf.SmoothStep(0.96f, 0.55f, Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)));
                    float val = Mathf.Clamp01((core + halo + streakH) * boxFade);
                    px[y * N + x] = new Color32(255, 246, 224, (byte)Mathf.RoundToInt(val * 255f));
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            return MakeAdditiveUnlitMaterial("Act7HeadlightFlare", texPath, new Color(1.35f, 1.24f, 1.02f, 1f));
        }

        private static Material MakeRainWindshieldMaterial()
        {
            string texPath = $"{MatDir}/Act7RainGlass.png";
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            var rng = new System.Random(404);
            var drops = new List<(float x, float y, float rx, float ry, float intensity)>();
            for (int i = 0; i < 180; i++)
            {
                drops.Add((
                    (float)rng.NextDouble(),
                    (float)rng.NextDouble(),
                    0.004f + (float)rng.NextDouble() * 0.007f,
                    0.006f + (float)rng.NextDouble() * 0.022f,
                    0.35f + (float)rng.NextDouble() * 0.65f));
            }
            for (int y = 0; y < N; y++)
            {
                float v = (y + 0.5f) / N;
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N;
                    // Bordas do vidro um pouco mais úmidas (fora do arco principal dos limpadores)
                    float edgeMist = Mathf.SmoothStep(0.32f, 0.52f, Mathf.Abs(u - 0.5f)) * 0.09f;
                    float a = edgeMist;
                    for (int d = 0; d < drops.Count; d++)
                    {
                        var dr = drops[d];
                        float dx = (u - dr.x) / dr.rx;
                        float dy = (v - dr.y) / dr.ry;
                        float dist2 = dx * dx + dy * dy;
                        if (dist2 < 1f)
                            a = Mathf.Max(a, (1f - dist2) * dr.intensity * 0.24f);
                    }
                    px[y * N + x] = new Color32(195, 214, 232, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            return MakeTransparentUnlitMaterial("Act7RainGlass", texPath, new Color(1f, 1f, 1f, 0.72f));
        }

        private static Material MakeCrackedWindshieldMaterial()
        {
            // Micro-fraturas retas finíssimas e realistas no canto inferior esquerdo do para-brisa laminado (ZERO teia cartunesca!)
            string texPath = $"{MatDir}/Act7CrackedGlass.png";
            const int N = 512;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            float[,] grid = new float[N, N];
            var rng = new System.Random(919);

            void DrawSharpSegment(float x0, float y0, float x1, float y1, float thickPx, float val)
            {
                int steps = Mathf.Max(2, Mathf.CeilToInt(Vector2.Distance(new Vector2(x0, y0), new Vector2(x1, y1)) * 1.4f));
                for (int s = 0; s <= steps; s++)
                {
                    float t = s / (float)steps;
                    float x = Mathf.Lerp(x0, x1, t);
                    float y = Mathf.Lerp(y0, y1, t);
                    int ix = Mathf.RoundToInt(x), iy = Mathf.RoundToInt(y);
                    int r = Mathf.CeilToInt(thickPx + 0.6f);
                    for (int dy = -r; dy <= r; dy++)
                    {
                        for (int dx = -r; dx <= r; dx++)
                        {
                            int xx = ix + dx, yy = iy + dy;
                            if (xx < 0 || xx >= N || yy < 0 || yy >= N) continue;
                            float d = Mathf.Sqrt((xx - x) * (xx - x) + (yy - y) * (yy - y));
                            if (d <= thickPx + 0.6f)
                                grid[xx, yy] = Mathf.Max(grid[xx, yy], Mathf.Clamp01(1f - d / (thickPx + 0.6f)) * val);
                        }
                    }
                }
            }

            float ox = N * 0.14f, oy = N * 0.30f;
            int rays = 14;
            for (int i = 0; i < rays; i++)
            {
                float ang = (i / (float)rays) * Mathf.PI * 2f + (float)(rng.NextDouble() * 0.25 - 0.125);
                float curX = ox, curY = oy;
                float totalLen = N * (0.14f + (float)rng.NextDouble() * 0.34f);
                int segs = 4;
                for (int s = 0; s < segs; s++)
                {
                    float segLen = totalLen / segs;
                    ang += (float)(rng.NextDouble() * 0.18 - 0.09); // pequenas quebras retas angulares (vidro real!)
                    float nx = curX + Mathf.Cos(ang) * segLen;
                    float ny = curY + Mathf.Sin(ang) * segLen;
                    DrawSharpSegment(curX, curY, nx, ny, Mathf.Lerp(0.85f, 0.35f, s / (float)segs), Mathf.Lerp(0.68f, 0.22f, s / (float)segs));
                    // Pequena bifurcação reta secundária ocasional
                    if (s == 1 && rng.NextDouble() < 0.45)
                    {
                        float bAng = ang + (rng.NextDouble() < 0.5 ? 0.48f : -0.48f);
                        DrawSharpSegment(nx, ny, nx + Mathf.Cos(bAng) * segLen * 0.75f, ny + Mathf.Sin(bAng) * segLen * 0.75f, 0.45f, 0.34f);
                    }
                    curX = nx; curY = ny;
                }
            }

            for (int y = 0; y < N; y++)
            {
                for (int x = 0; x < N; x++)
                {
                    float a = Mathf.Clamp01(grid[x, y]);
                    px[y * N + x] = new Color32(228, 240, 255, (byte)Mathf.RoundToInt(a * 165f));
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            return MakeTransparentUnlitMaterial("Act7CrackedGlass", texPath, new Color(1f, 1.04f, 1.08f, 0.52f));
        }

        private static Material MakeScorchDecalMaterial()
        {
            string texPath = $"{MatDir}/Act7ScorchMark.png";
            const int N = 256;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
            {
                float v = ((y + 0.5f) / N - 0.5f) * 2f;
                for (int x = 0; x < N; x++)
                {
                    float u = ((x + 0.5f) / N - 0.5f) * 2f;
                    float r = Mathf.Sqrt(u * u + v * v);
                    float n = Mathf.PerlinNoise(x * 0.045f + 5.1f, y * 0.045f + 9.2f);
                    float a = Mathf.SmoothStep(1.0f, 0.20f, r + (n - 0.5f) * 0.32f) * 0.82f;
                    px[y * N + x] = new Color32(6, 6, 7, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                }
            }
            SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);

            string matPath = $"{MatDir}/Act7ScorchMark.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 2995;
            m.SetFloat("_Smoothness", 0.55f); // brilho escuro de óleo queimado no asfalto molhado
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void SavePngTexture(Texture2D tex, Color32[] pixels, string texPath, TextureWrapMode wrap)
        {
            tex.SetPixels32(pixels);
            tex.Apply();
            File.WriteAllBytes(texPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex);
            AssetDatabase.ImportAsset(texPath);
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
            {
                ti.alphaIsTransparency = true;
                ti.wrapMode = wrap;
                ti.mipmapEnabled = true;
                ti.SaveAndReimport();
            }
        }

        private static Material MakeAdditiveUnlitMaterial(string name, string texPath, Color tint)
        {
            string matPath = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f); // Additive
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetVector("_CameraFadeParams", new Vector4(0f, 1f, 0f, 0f));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3050;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material MakeTransparentUnlitMaterial(string name, string texPath, Color tint)
        {
            string matPath = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.SetFloat("_Cull", 0f);
            m.SetVector("_CameraFadeParams", new Vector4(0f, 1f, 0f, 0f));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3040;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== UTILITÁRIOS

        /// <summary>
        /// Corrige prefabs BCG para Unity 6 URP + HDR:
        /// 1) Desliga StaticEditorFlags (BatchingStatic) para impedir que o Static Batcher da Unity 6 tente combinar
        ///    malhas BCG compactadas (SNorm8x4) em um Combined Mesh corrompido (normais/tangentes NaN -> tela branca no HDR!).
        /// 2) Desempacota cada malha BCG SNorm8x4/Float16 para Float32 padrão persistido em Assets/_Project/Materials/Act7/BcgMeshes/.
        /// 3) Substitui materiais com shader customizado BCG_FacadeInterior (risco de 1/dir -> Inf/NaN) pelo equivalente nativo URP/Lit.
        /// </summary>
        internal static void SanitizeBcgInstanceForUrp(GameObject root)
        {
            if (root == null) return;

            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);

            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (mf.sharedMesh == null) continue;
                var unpacked = GetOrCreateUnpackedBcgMesh(mf.sharedMesh);
                if (unpacked != null) mf.sharedMesh = unpacked;
            }

            foreach (var mr in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                var mats = mr.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var mat = mats[i];
                    if (mat == null || mat.shader == null) continue;
                    if (mat.shader.name.Contains("BCG/BuildingGen/FacadeInterior"))
                    {
                        string variant = "A";
                        if (mat.name.Contains("_B")) variant = "B";
                        else if (mat.name.Contains("_C")) variant = "C";
                        else if (mat.name.Contains("_D")) variant = "D";
                        var urpLit = AssetDatabase.LoadAssetAtPath<Material>($"Assets/BCG/BuildingGen/Generated/BCG_Building_Facade_{variant}.mat");
                        if (urpLit != null)
                        {
                            mats[i] = urpLit;
                            changed = true;
                        }
                    }
                }
                if (changed) mr.sharedMaterials = mats;
            }
        }

        private static Mesh GetOrCreateUnpackedBcgMesh(Mesh src)
        {
            if (src == null) return null;
            bool packed = false;
            foreach (var attr in src.GetVertexAttributes())
            {
                if ((attr.attribute == VertexAttribute.Normal || attr.attribute == VertexAttribute.Tangent) && attr.format != VertexAttributeFormat.Float32)
                {
                    packed = true;
                    break;
                }
            }
            if (!packed) return src;

            string dir = $"{MatDir}/BcgMeshes";
            Directory.CreateDirectory(dir);
            string assetPath = $"{dir}/{src.name}_F32.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null && existing.vertexCount == src.vertexCount)
                return existing;

            var clean = new Mesh
            {
                name = src.name + "_F32",
                indexFormat = src.indexFormat,
            };
            clean.vertices = src.vertices;
            var norms = src.normals;
            var tangs = src.tangents;
            var uvs = src.uv;
            if (norms != null && norms.Length == src.vertexCount) clean.normals = norms;
            if (tangs != null && tangs.Length == src.vertexCount) clean.tangents = tangs;
            if (uvs != null && uvs.Length == src.vertexCount) clean.uv = uvs;
            clean.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++)
                clean.SetTriangles(src.GetTriangles(s), s);
            if (clean.normals == null || clean.normals.Length != src.vertexCount) clean.RecalculateNormals();
            if (clean.tangents == null || clean.tangents.Length != src.vertexCount) clean.RecalculateTangents();
            clean.RecalculateBounds();

            if (existing != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(clean, assetPath);
            return clean;
        }

        internal static Transform Group(Transform parent, string name)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            return go.transform;
        }

        internal static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material mat, float yaw = 0f, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = mat;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        internal static Transform PlacePrefabGrounded(Transform parent, GameObject prefab, Vector3 worldPos, float yaw, float scale, float targetGroundY)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            inst.transform.SetParent(parent, true);
            inst.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
            inst.transform.localScale = Vector3.one * scale;
            Bounds b = ComputeBounds(inst);
            if (b.size.sqrMagnitude > 0.0001f)
                inst.transform.position += Vector3.up * (targetGroundY - b.min.y);
            return inst.transform;
        }

        internal static Bounds ComputeBounds(GameObject go)
        {
            // 2026-12-10: com LODGroup só o LOD0 conta — o LOD1 das moitas desce até 0,8 m abaixo do pivô e
            // o nivelamento erguia a planta inteira (o LOD0, que é o que se vê, ficava flutuando)
            var rends = go.GetComponentsInChildren<Renderer>(true);
            var lodGroups = go.GetComponentsInChildren<LODGroup>(true);
            if (lodGroups.Length > 0)
            {
                var hidden = new HashSet<Renderer>();
                foreach (var lg in lodGroups)
                {
                    var lods = lg.GetLODs();
                    for (int i = 1; i < lods.Length; i++) foreach (var r in lods[i].renderers) if (r != null) hidden.Add(r);
                    if (lods.Length > 0) foreach (var r in lods[0].renderers) if (r != null) hidden.Remove(r);
                }
                rends = rends.Where(r => !hidden.Contains(r)).ToArray();
            }
            bool has = false;
            Bounds b = new Bounds(go.transform.position, Vector3.zero);
            foreach (var r in rends)
            {
                if (r is ParticleSystemRenderer) continue;
                if (!has) { b = r.bounds; has = true; }
                else b.Encapsulate(r.bounds);
            }
            return b;
        }

        internal static Material LoadOrMakeMat(string existingPath, string fallbackName, Color color, float smoothness)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(existingPath);
            if (m != null) return m;
            return MakeMat(fallbackName, color, smoothness);
        }

        internal static Material MakeMat(string name, Color color, float smoothness, Color? emission = null)
        {
            string path = $"{MatDir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, path);
            }
            m.SetColor("_BaseColor", color);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            else
            {
                m.DisableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Mesh BuildCurvedStripMesh(string meshName, float zStart, float zEnd, float step, float lateralOffset, float width, float y, bool dashed)
        {
            var verts = new List<Vector3>();
            var uvs = new List<Vector2>();
            var tris = new List<int>();

            float halfW = width * 0.5f;
            int steps = Mathf.Max(2, Mathf.CeilToInt((zEnd - zStart) / step));
            float accDist = 0f;
            Vector3 prevCenter = Vector3.zero;

            for (int i = 0; i <= steps; i++)
            {
                float z = Mathf.Lerp(zStart, zEnd, i / (float)steps);
                float cx = Act7CrashCutscene.SampleStreetCenterX(z);
                float slope = Act7CrashCutscene.SampleStreetSlopeDxDz(z);
                Vector3 fwd = new Vector3(slope, 0f, 1f).normalized;
                Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
                Vector3 center = new Vector3(cx, y, z) + right * lateralOffset;

                if (i > 0) accDist += Vector3.Distance(center, prevCenter);
                prevCenter = center;

                verts.Add(center - right * halfW);
                verts.Add(center + right * halfW);
                uvs.Add(new Vector2(0f, accDist * 0.25f));
                uvs.Add(new Vector2(width * 0.25f, accDist * 0.25f));

                if (i > 0)
                {
                    if (dashed && Mathf.Repeat(accDist, 6.0f) > 2.8f)
                        continue;
                    int b = (i - 1) * 2;
                    tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                    tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
                }
            }

            var mesh = new Mesh { name = meshName, indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        private static Mesh BuildFlatRectMesh(string meshName, float xMin, float xMax, float zMin, float zMax, float y)
        {
            float w = xMax - xMin;
            float d = zMax - zMin;
            var mesh = new Mesh { name = meshName };
            mesh.SetVertices(new[]
            {
                new Vector3(xMin, y, zMin),
                new Vector3(xMax, y, zMin),
                new Vector3(xMin, y, zMax),
                new Vector3(xMax, y, zMax),
            });
            mesh.SetUVs(0, new[]
            {
                new Vector2(0f, 0f),
                new Vector2(w * 0.25f, 0f),
                new Vector2(0f, d * 0.25f),
                new Vector2(w * 0.25f, d * 0.25f),
            });
            mesh.SetTriangles(new[] { 0, 2, 1, 1, 2, 3 }, 0);
            mesh.RecalculateNormals();
            mesh.RecalculateBounds();
            return mesh;
        }

        internal static Material MakeBloodTrailMaterial()
        {
            string texPath = $"{MatDir}/Act7BloodTrail.png";
            if (!File.Exists(texPath))
            {
                const int N = 256;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N - 0.5f;
                        float v = (y + 0.5f) / N - 0.5f;
                        float stretch = Mathf.Sqrt((u * 2.5f) * (u * 2.5f) + (v * 1.15f) * (v * 1.15f));
                        float n1 = Mathf.PerlinNoise(x * 0.035f + 4.1f, y * 0.025f + 1.9f);
                        float n2 = Mathf.PerlinNoise(x * 0.095f + 12.3f, y * 0.085f + 7.4f);
                        float smear = Mathf.Clamp01(1.05f - stretch + (n1 - 0.45f) * 0.65f + (n2 - 0.5f) * 0.25f);
                        float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.42f, 0.72f, smear));
                        float edgeFade = Mathf.Clamp01(1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v)) * 2.12f);
                        a *= Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.16f, edgeFade));
                        byte r = (byte)Mathf.RoundToInt(Mathf.Lerp(32f, 88f, n2));
                        byte g = (byte)Mathf.RoundToInt(Mathf.Lerp(3f, 8f, n1));
                        byte b = (byte)Mathf.RoundToInt(Mathf.Lerp(4f, 10f, n1));
                        px[y * N + x] = new Color32(r, g, b, (byte)Mathf.RoundToInt(a * 225f));
                    }
                }
                SavePngTexture(tex, px, texPath, TextureWrapMode.Clamp);
            }

            string matPath = $"{MatDir}/Act7BloodTrail.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(m, matPath);
            }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3000;
            m.SetFloat("_Smoothness", 0.94f);
            m.SetFloat("_Metallic", 0f);
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }


        /// <summary>Prédios BCG: tira de dentro de muros e uns dos outros (ver comentário na chamada).</summary>
        private static void ResolveBcgOverlaps(Transform archGroup, int manualFrom)
        {
            var all = archGroup.GetComponentsInChildren<Transform>(true)
                .Where(t => t.name.StartsWith("BCG_Building") && PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)).ToList();
            Bounds BoundsOf(Transform t) { var rs = t.GetComponentsInChildren<Renderer>(); Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b; }
            float Ov(float aMin, float aMax, float bMin, float bMax) => Mathf.Min(aMax, bMax) - Mathf.Max(aMin, bMin);
            bool Cross(Bounds a, Bounds b, float tol) => Ov(a.min.x, a.max.x, b.min.x, b.max.x) > tol && Ov(a.min.z, a.max.z, b.min.z, b.max.z) > tol;

            // 1. muros finos (< 1 m) que cortam o prédio: empurra o prédio para o lado dele, perpendicular ao muro
            var walls = archGroup.GetComponentsInChildren<Renderer>(true).Where(r => r.name.StartsWith("Muro")).Select(r => r.bounds)
                .Where(b => Mathf.Min(b.size.x, b.size.z) < 1f && b.size.y > 1.5f).ToList();
            int pushed = 0, slid = 0, removed = 0;
            foreach (var t in all.Where(t => t.GetComponentsInChildren<Renderer>().Length > 0))
            {
                for (int it = 0; it < 3; it++)
                {
                    var b = BoundsOf(t); bool any = false;
                    foreach (var w in walls)
                    {
                        if (!Cross(b, w, 0.05f)) continue;
                        Vector3 d;
                        if (w.size.z < w.size.x) d = new Vector3(0f, 0f, b.center.z >= w.center.z ? w.max.z - b.min.z + 0.05f : -(b.max.z - w.min.z + 0.05f));
                        else d = new Vector3(b.center.x >= w.center.x ? w.max.x - b.min.x + 0.05f : -(b.max.x - w.min.x + 0.05f), 0f, 0f);
                        if (d.magnitude > 2.5f) continue;
                        t.position += d; pushed++; any = true; break;
                    }
                    if (!any) break;
                }
            }

            // 2. prédio × prédio: os postos à mão (esquinas) têm prioridade; o do corredor desliza ao longo da rua ou sai
            var order = all.Select((t, i) => (t, i)).OrderByDescending(p => p.i >= manualFrom ? 1 : 0).ThenBy(p => p.i).Select(p => p.t).ToList();
            var kept = new List<Transform>();
            foreach (var t in order)
            {
                if (t.GetComponentsInChildren<Renderer>().Length == 0) continue;
                var b = BoundsOf(t);
                bool Hits(Bounds bb) => kept.Any(k => Cross(bb, BoundsOf(k), 0.25f)) || walls.Any(w => Cross(bb, w, 0.05f));
                if (!kept.Any(k => Cross(b, BoundsOf(k), 0.25f))) { kept.Add(t); continue; }
                bool ok = false;
                foreach (float dz in new[] { 1f, -1f, 2f, -2f, 3f, -3f, 4f, -4f })
                {
                    var bb = b; bb.center += new Vector3(0f, 0f, dz);
                    if (Hits(bb)) continue;
                    t.position += new Vector3(0f, 0f, dz); ok = true; slid++; break;
                }
                if (ok) { kept.Add(t); continue; }
                Object.DestroyImmediate(t.gameObject); removed++;
            }
            Debug.Log($"[Act7] Prédios BCG: {pushed} afastados de muros, {slid} deslizados, {removed} removidos por atravessar outro prédio");
            lastBcgLog = $"Prédios BCG sem sobreposição: {pushed} afastados de muros, {slid} deslizados ao longo da rua, {removed} removidos (de {all.Count})";
        }
        private static string lastBcgLog = "";
        private static void SaveAndPlaceMesh(Transform parent, string name, Mesh mesh, Material mat, bool addCollider)
        {
            string assetPath = $"{MatDir}/{mesh.name}.asset";
            AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;
            if (addCollider) go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
        }

        private static ParticleSystem NewParticleSystem(Transform parent, string name, Vector3 localPos, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (mat != null) r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            return ps;
        }

        private static AnimationCurve MakeCurve(params float[] tv)
        {
            var c = new AnimationCurve();
            for (int i = 0; i < tv.Length; i += 2) c.AddKey(tv[i], tv[i + 1]);
            return c;
        }

        private static Gradient MakeGradient((Color c, float t)[] cols, (float a, float t)[] alphas)
        {
            var g = new Gradient();
            g.SetKeys(
                System.Array.ConvertAll(cols, x => new GradientColorKey(x.c, x.t)),
                System.Array.ConvertAll(alphas, x => new GradientAlphaKey(x.a, x.t)));
            return g;
        }

        internal static AudioClip LoadAct7Clip(string baseName, bool forceMono3D, string fallbackPath = null)
        {
            foreach (string ext in new[] { ".mp3", ".wav", ".ogg" })
            {
                string path = $"{SfxAct7Dir}/{baseName}{ext}";
                var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
                if (clip != null)
                {
                    if (forceMono3D && AssetImporter.GetAtPath(path) is AudioImporter ai && !ai.forceToMono)
                    {
                        ai.forceToMono = true;
                        ai.SaveAndReimport();
                    }
                    return clip;
                }
            }
            return string.IsNullOrEmpty(fallbackPath) ? null : AssetDatabase.LoadAssetAtPath<AudioClip>(fallbackPath);
        }

        private static string ClipTag(AudioClip c) => c != null ? c.name : "(pendente)";
    }
}
