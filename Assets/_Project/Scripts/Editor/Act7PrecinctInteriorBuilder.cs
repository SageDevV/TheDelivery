using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act7;
using TheDelivery.AI;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 7 — INTERIOR DA DELEGACIA 4º DP (2026-12-08). Monta o térreo oco do <c>Act7_PrecinctFacade</c>
    /// (x 36,3..63,7 · z 412,6..428,4 · piso 0,50 · forro 3,40):
    /// <code>
    ///  z 428 ┌──────────┬───────────┬───────────┬──────────┐
    ///        │CARCERAGEM│  ARQUIVO  │ VESTIÁRIO │ ARSENAL  │   (revólver no armário de armas)
    ///  z 423 ├──────────┴───────────┴───────────┴──────────┤
    ///        │                 CORREDOR                    │
    ///  z 421 ├────────────┬──────────────────┬─────────────┤
    ///        │ REGISTRO DE│  SAGUÃO / BALCÃO │  DELEGADO   │
    ///        │ OCORRÊNCIAS│  (policial)      │             │
    ///        │            ├──[porta aço]─────┤             │
    ///  z 412 └────────────┴── ANTESSALA ─────┴─────────────┘   (entrada de vidro → praça)
    ///       x 36         44   47      53     56           64
    /// </code>
    /// Malhas: Blender/build_act7_precinct_interior.py (pack Act7PrecinctInterior) + policial Meshy (Models/Act7/PrecinctCop).
    /// </summary>
    public static class Act7PrecinctInteriorBuilder
    {
        private const float F = 0.50f;      // piso acabado
        private const float C = 3.40f;      // forro
        private const float DoorTop = F + 2.20f;
        private const float WT = 0.16f;     // parede interna
        private const string CopDir = "Assets/_Project/Models/Act7/PrecinctCop";
        private const string CopFbx = CopDir + "/PrecinctCop.fbx";
        private const string CopAnimFbx = CopDir + "/PrecinctCop_Anims.fbx";
        private const string CopController = "Assets/_Project/Animation/Controllers/PrecinctCop.controller";
        // 2026-12-12: o agente da sala do Delegado (Meshy, de pé) — aparece depois da decapitação, atira e morre
        private const string Cop2Dir = "Assets/_Project/Models/Act7/PrecinctCop2";
        private const string Cop2Fbx = Cop2Dir + "/PrecinctCop2.fbx";
        private const string Cop2AnimFbx = Cop2Dir + "/PrecinctCop2_Anims.fbx";
        private const string Cop2Controller = "Assets/_Project/Animation/Controllers/PrecinctCop2.controller";
        private const string Photo = "Assets/_Project/Materials/Highway/Photo";

        private static Material wallUpper, wallBand, ceilingMat, floorMat, tubeMat, emergencyMat, lintelMat;
        private static readonly List<Light> Fluorescents = new List<Light>();
        private static readonly List<Renderer> Tubes = new List<Renderer>();
        private static readonly List<Light> Emergency = new List<Light>();
        private static readonly List<Renderer> EmergencyLamps = new List<Renderer>();
        private static readonly List<HideSpot> HideSpots = new List<HideSpot>();

        public static Act7PrecinctInterior Build(Transform precinctRoot, Transform triggersGroup, Transform spawnsGroup, StringBuilder log)
        {
            Fluorescents.Clear(); Tubes.Clear(); Emergency.Clear(); EmergencyLamps.Clear(); HideSpots.Clear();
            BuildMaterials();

            var root = Act7SceneSetup.Group(precinctRoot, "Delegacia_Interior");
            var shell = Act7SceneSetup.Group(root, "Casca");
            var props = Act7SceneSetup.Group(root, "Mobilia");
            var lights = Act7SceneSetup.Group(root, "Luzes");
            var hides = Act7SceneSetup.Group(root, "Esconderijos");
            var points = Act7SceneSetup.Group(root, "PontosCriatura");

            BuildShell(shell);
            BuildFurniture(props);
            BuildLights(lights);
            BuildHideSpots(hides);
            var interiorVolume = BuildInteriorVolume(root);

            // ---- porta de aço da antessala (folha subdividida: os socos amassam a malha em runtime)
            var doorRoot = Act7SceneSetup.Group(props, "PortaAco_Antessala");
            Place(doorRoot, "PI_SecurityFrame", new Vector3(50f, F, 415f), 0f, collider: false);
            var hinge = Act7SceneSetup.Group(doorRoot, "Dobradica");
            hinge.position = new Vector3(49.5f, F, 415f);
            var leaf = Act7BakedKit.PlaceLocal(hinge, "PI_SecurityDoor", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "FolhaPortaAco");
            MeshFilter leafMf = null;
            if (leaf != null)
            {
                leafMf = leaf.GetComponent<MeshFilter>();
                var bc = leaf.AddComponent<BoxCollider>();
                // a malha do Blender vem espelhada: a folha fica em x local -1..0 (antes o collider ficava no vão e a folha encostada na parede)
                bc.center = new Vector3(-0.5f, 1.05f, 0f); bc.size = new Vector3(1.0f, 2.1f, 0.06f);
                var mod = leaf.AddComponent<NavMeshModifier>(); mod.ignoreFromBuild = true;
            }
            // 2026-12-11: começa FECHADA (180°: a folha espelhada cobre o vão x 49,5..50,5) e abre para dentro do saguão (80°)
            hinge.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var secDoor = doorRoot.gameObject.AddComponent<Act7SwingDoor>();
            {
                var src = doorRoot.gameObject.AddComponent<AudioSource>();
                src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1.5f; src.maxDistance = 22f; src.rolloffMode = AudioRolloffMode.Linear;
                var dso = new SerializedObject(secDoor);
                SetArr(dso.FindProperty("hinges"), new Object[] { hinge });
                var cy = dso.FindProperty("closedYaw"); cy.arraySize = 1; cy.GetArrayElementAtIndex(0).floatValue = 180f;
                var oy = dso.FindProperty("openYaw"); oy.arraySize = 1; oy.GetArrayElementAtIndex(0).floatValue = -100f;
                dso.FindProperty("duration").floatValue = 1.1f;
                dso.FindProperty("audioSource").objectReferenceValue = src;
                dso.FindProperty("openClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ApartmentDoorOpen.wav");
                dso.FindProperty("closeClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ShipHuntDoor.wav");
                dso.FindProperty("promptOpen").stringValue = "Abrir a porta de aço";
                dso.FindProperty("promptClose").stringValue = "Fechar a porta de aço";
                dso.FindProperty("allowClose").boolValue = false;
                dso.ApplyModifiedPropertiesWithoutUndo();
            }

            // ---- porta dupla de vidro da entrada (o vão da fachada ficou livre para ela)
            var glassDoor = BuildGlassDoor(props);

            // ---- policial do balcão (Meshy, sentado)
            Animator copAnim = null; Transform copHead = null;
            var copRoot = Act7SceneSetup.Group(props, "PolicialBalcao");
            copRoot.SetPositionAndRotation(new Vector3(50f, F, 419.30f), Quaternion.Euler(0f, 180f, 0f));
            copAnim = BuildCop(copRoot, log);
            if (copAnim != null) copHead = copAnim.GetBoneTransform(HumanBodyBones.Head);

            // ---- agente da sala do Delegado (2026-12-12): escondido até a cutscene; sem colisor (o corpo não trava a caçada)
            var cop2Root = Act7SceneSetup.Group(props, "AgenteDelegado");
            cop2Root.SetPositionAndRotation(new Vector3(58.7f, F, 417.0f), Quaternion.Euler(0f, -90f, 0f));
            var cop2Anim = BuildCop2(cop2Root, log);
            var cop2Gun = Act7BakedKit.PlaceLocal(cop2Root, "PI_Revolver", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "RevolverAgente");
            if (cop2Gun != null) cop2Gun.SetActive(false);
            cop2Root.gameObject.SetActive(false);

            // ---- revólver do agente (2026-12-12): a arma do jogo é a dele — começa escondida e, quando ele cai na porta da
            // sala do Delegado, o Act7PrecinctAmbush.DropCop2Gun leva o .38 e a interação para o chão ao lado da mão dele.
            var gunPoint = Act7SceneSetup.Group(points, "Revolver_Pickup");
            gunPoint.SetPositionAndRotation(new Vector3(56.3f, F + 0.02f, 417.5f), Quaternion.Euler(0f, 90f, 90f));
            var gun = PlaceRevolver38(gunPoint, "Revolver38", log)
                      ?? Act7BakedKit.PlaceLocal(gunPoint, "PI_Revolver", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "Revolver38");
            if (gun != null) gun.SetActive(false);   // só aparece quando cai da mão do agente
            MakePointLight(lights, "LuzArmarioArmas", new Vector3(61.9f, F + 1.75f, 427.6f), new Color(0.85f, 0.93f, 1f), 2.4f, 0.9f, LightShadows.None);

            // ---- pontos da criatura (NavMesh)
            var reveal = Point(points, "Lenin_Revelacao_AtrasDoPolicial", new Vector3(50f, F, 420.75f), 180f);
            var patrol = new[]
            {
                Point(points, "Patrulha_Saguao", new Vector3(50f, F, 416.6f), 0f),
                Point(points, "Patrulha_Registro", new Vector3(40.2f, F, 416.6f), 0f),
                Point(points, "Patrulha_Delegado", new Vector3(59.8f, F, 415.2f), 0f),
                Point(points, "Patrulha_CorredorO", new Vector3(39.5f, F, 422f), 90f),
                Point(points, "Patrulha_CorredorC", new Vector3(50f, F, 422f), 90f),
                Point(points, "Patrulha_CorredorL", new Vector3(60.5f, F, 422f), -90f),
                Point(points, "Patrulha_Carceragem", new Vector3(40.0f, F, 423.8f), -90f),
                Point(points, "Patrulha_Arquivo", new Vector3(47.7f, F, 425.8f), 0f),
                Point(points, "Patrulha_Vestiario", new Vector3(54.5f, F, 424.6f), 0f),
                Point(points, "Patrulha_Arsenal", new Vector3(60.6f, F, 424.8f), 0f),
            };
            var retreat = new[]
            {
                Point(points, "Fuga_Praca", new Vector3(50f, 0.02f, 406.0f), 180f),
                Point(points, "Fuga_CarceragemFundo", new Vector3(38.4f, F, 426.6f), 0f),
                Point(points, "Fuga_ArsenalFundo", new Vector3(60.2f, F, 427.4f), 0f),
            };
            var returns = new[]
            {
                Point(points, "Retorno_Antessala", new Vector3(50f, F, 413.6f), 0f),
                Point(points, "Retorno_CorredorO", new Vector3(37.0f, F, 422f), 90f),
                Point(points, "Retorno_CorredorL", new Vector3(63.0f, F, 422f), -90f),
                Point(points, "Retorno_Arquivo", new Vector3(45.0f, F, 425.8f), 90f),
            };

            var lobbySpawn = Point(spawnsGroup, "Spawn_Beat9_Antessala", new Vector3(50f, F + 0.02f, 413.3f), 0f);
            var talk = Point(points, "Clear_FalaNoBalcao", new Vector3(50f, F, 417.35f), 0f);

            var trigGo = new GameObject("Trigger_Beat9_Antessala");
            trigGo.transform.SetParent(triggersGroup, false);
            trigGo.transform.position = new Vector3(50f, F + 1.2f, 413.9f);
            var tcol = trigGo.AddComponent<BoxCollider>(); tcol.isTrigger = true; tcol.size = new Vector3(5.6f, 2.4f, 2.2f);
            var trig = trigGo.AddComponent<Act7ZoneTrigger>();
            var tso = new SerializedObject(trig);
            tso.FindProperty("triggerId").stringValue = "beat9-precinct-lobby";
            tso.FindProperty("oneShot").boolValue = true;
            tso.ApplyModifiedPropertiesWithoutUndo();

            // ---- hub de runtime
            var hub = root.gameObject.AddComponent<Act7PrecinctInterior>();
            var so = new SerializedObject(hub);
            SetArr(so.FindProperty("fluorescentLights"), Fluorescents.Cast<Object>().ToArray());
            SetArr(so.FindProperty("fluorescentTubes"), Tubes.Cast<Object>().ToArray());
            SetArr(so.FindProperty("emergencyLights"), Emergency.Cast<Object>().ToArray());
            SetArr(so.FindProperty("emergencyLamps"), EmergencyLamps.Cast<Object>().ToArray());
            so.FindProperty("securityDoorHinge").objectReferenceValue = hinge;
            so.FindProperty("securityDoorLeaf").objectReferenceValue = leafMf;
            so.FindProperty("interiorEntryTrigger").objectReferenceValue = trig;
            so.FindProperty("securityDoor").objectReferenceValue = secDoor;
            so.FindProperty("glassDoor").objectReferenceValue = glassDoor;
            so.FindProperty("copRoot").objectReferenceValue = copRoot;
            so.FindProperty("copAnimator").objectReferenceValue = copAnim;
            so.FindProperty("copHeadBone").objectReferenceValue = copHead;
            so.FindProperty("counterTalkPoint").objectReferenceValue = talk;
            so.FindProperty("gunPickupPoint").objectReferenceValue = gunPoint;
            so.FindProperty("gunWorldModel").objectReferenceValue = gun;
            so.FindProperty("killerRevealPoint").objectReferenceValue = reveal;
            SetArr(so.FindProperty("huntPatrolPoints"), patrol);
            SetArr(so.FindProperty("retreatPoints"), retreat);
            SetArr(so.FindProperty("returnPoints"), returns);
            SetArr(so.FindProperty("hideSpots"), HideSpots.Cast<Object>().ToArray());
            so.FindProperty("lobbySpawnPoint").objectReferenceValue = lobbySpawn;
            so.FindProperty("interiorVolume").objectReferenceValue = interiorVolume;
            so.ApplyModifiedPropertiesWithoutUndo();

            // ---- "Falar com o policial" (Beat 9 → 10): caixa interativa sobre o balcão
            var talkGo = new GameObject("Interacao_FalarPolicial");
            talkGo.transform.SetParent(copRoot.parent, false);
            talkGo.transform.position = new Vector3(50f, F + 1.25f, 418.45f);
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            if (interactableLayer >= 0) talkGo.layer = interactableLayer;
            var tbc = talkGo.AddComponent<BoxCollider>(); tbc.isTrigger = true; tbc.size = new Vector3(2.4f, 1.3f, 1.2f);
            talkGo.AddComponent<Act7PrecinctCopTalk>();

            // ---- emboscada (Beat 10)
            var ambush = root.gameObject.AddComponent<Act7PrecinctAmbush>();
            var leninClips = EnsureLeninCombatClips(log);
            var aso = new SerializedObject(ambush);
            aso.FindProperty("interior").objectReferenceValue = hub;
            const string Sfx = "Assets/_Project/SoundEffects/Act7/Act7_Precinct_";
            aso.FindProperty("punchA").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "DoorPunchA.mp3");
            aso.FindProperty("punchB").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "DoorPunchB.mp3");
            aso.FindProperty("muffledScream").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "MuffledScream.mp3");
            aso.FindProperty("powerFailure").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "PowerFailure.mp3");
            // 2026-12-12: o take da decapitação começava quase mudo (pico só 1,2 s depois do golpe) — o golpe usa a montagem
            // CopStrike (pancada grave + estalo/rasgo da decapitação alinhados no impacto)
            aso.FindProperty("decapitation").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "CopStrike.wav")
                ?? AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "Decapitation.mp3");
            aso.FindProperty("leninRevealScream").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "LeninRevealScream.wav");
            aso.FindProperty("headBodyFall").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "HeadBodyFall.mp3");
            aso.FindProperty("doorClose").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ShipHuntDoor.wav");
            aso.FindProperty("jumpscareHit").objectReferenceValue = null;   // aparição silenciosa (2026-12-11)
            aso.FindProperty("revealDrone").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_Lenin_PresenceDrone.wav");
            leninClips.TryGetValue("LeninScream", out var scr);
            leninClips.TryGetValue("LeninSlash", out var sl);
            aso.FindProperty("leninScream").objectReferenceValue = scr;
            aso.FindProperty("leninSlash").objectReferenceValue = sl;
            aso.FindProperty("bloodParticleMat").objectReferenceValue = BloodParticleMat();
            aso.FindProperty("bloodPoolMat").objectReferenceValue = BloodPoolMat();
            aso.FindProperty("stumpMat").objectReferenceValue = StumpMat();
            aso.ApplyModifiedPropertiesWithoutUndo();

            // ---- som da cena e da delegacia (2026-12-12: realismo e tensão; só takes ElevenLabs já pagos, sem vozes)
            const string Se = "Assets/_Project/SoundEffects/";
            AudioClip C(string path) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Se + path); if (c == null) log.AppendLine("  ! som ausente: " + path); return c; }
            Object[] Cs(params string[] paths) => paths.Select(x => (Object)C(x)).Where(x => x != null).ToArray();
            aso.Update();
            aso.FindProperty("handleRattle").objectReferenceValue = C("ApartmentDoorLocked.wav");
            aso.FindProperty("doorScrape").objectReferenceValue = C("Act7/Act7_Shutter_MetalPry.mp3");
            aso.FindProperty("doorStrain").objectReferenceValue = C("ShipHullGroan_01.wav");
            aso.FindProperty("glassDoorOutside").objectReferenceValue = C("RoadBuildingDoor.mp3");
            SetArr(aso.FindProperty("outsideSteps"), Cs("KillerBootStep_01.wav", "KillerBootStep_02.wav", "KillerBootStep_03.wav", "KillerBootStep_04.wav", "KillerBootStep_05.wav", "KillerBootStep_06.wav"));
            aso.FindProperty("distantSiren").objectReferenceValue = C("PoliceSirenBR.wav");
            aso.FindProperty("distantDog").objectReferenceValue = C("RoadDistantDog.mp3");
            aso.FindProperty("thunder").objectReferenceValue = C("RainThunder_01.wav");
            aso.FindProperty("backDoorSlam").objectReferenceValue = C("ShipDistantSlam.wav");
            aso.FindProperty("chairCreak").objectReferenceValue = C("CafeteriaChairDrag.mp3");
            SetArr(aso.FindProperty("flickerBuzz"), Cs("FlickerBuzz_01.wav", "FlickerBuzz_02.wav", "FlickerBuzz_03.wav", "FlickerBuzz_04.wav"));
            aso.FindProperty("emergencyThunk").objectReferenceValue = C("LightsRestoreThunk.wav");
            aso.FindProperty("clearBreath").objectReferenceValue = C("HidingPanting.wav");
            aso.FindProperty("heartbeat").objectReferenceValue = C("ClearHeartbeat.wav");
            aso.FindProperty("leninBreath").objectReferenceValue = C("Act7/Act7_Lenin_InjuredBreathLoop.mp3");
            SetArr(aso.FindProperty("clothRustle"), Cs("ClearClothRustle_01.wav", "ClearClothRustle_02.wav", "ClearClothRustle_03.wav"));
            aso.FindProperty("dustMat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwySmokeParticle.mat");
            // segundo policial: tiros, a bala na criatura, zumbido, a queda dele; o Lenin corre (clipe da caçada) e leva o tranco
            aso.FindProperty("cop2Root").objectReferenceValue = cop2Root;
            aso.FindProperty("cop2Animator").objectReferenceValue = cop2Anim;
            aso.FindProperty("cop2Gun").objectReferenceValue = cop2Gun;
            aso.FindProperty("revolverShot").objectReferenceValue = C("Act7/Act7_Precinct_RevolverShot.mp3");
            aso.FindProperty("revolverHandling").objectReferenceValue = C("Act7/Act7_Precinct_RevolverHandling.mp3");
            aso.FindProperty("creatureHit").objectReferenceValue = C("Act7/Act7_Precinct_CreatureHit.mp3");
            aso.FindProperty("tinnitus").objectReferenceValue = C("Act7/Act7_Tinnitus_EarRing.mp3");
            aso.FindProperty("bodyFall").objectReferenceValue = C("Act4BodyFall.wav");
            aso.FindProperty("flashlightClick").objectReferenceValue = C("LightSwitchClick_02.wav");
            SetArr(aso.FindProperty("cop2Radio"), Cs("Act7/Act7_Precinct_RadioBurst_02.wav", "Act7/Act7_Precinct_RadioBurst_03.wav"));
            leninClips.TryGetValue("LeninHit", out var lhit);
            aso.FindProperty("leninHit").objectReferenceValue = lhit;
            var run = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Animation/Running.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (run == null) log.AppendLine("  ! clipe ausente: Running.fbx");
            aso.FindProperty("leninRun").objectReferenceValue = run;
            aso.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"[Delegacia interior] agente do Delegado: corpo {(cop2Anim != null ? "OK" : "AUSENTE")}, revólver {(cop2Gun != null ? "OK" : "AUSENTE")}, corrida {(run != null ? run.name : "-")}, tranco {(lhit != null ? lhit.name : "-")}");

            var scape = root.gameObject.AddComponent<Act7PrecinctSoundscape>();
            var sso = new SerializedObject(scape);
            sso.FindProperty("interior").objectReferenceValue = hub;
            sso.FindProperty("roomTone").objectReferenceValue = C("Act7/Act7_Precinct_RoomTone.wav");
            SetArr(sso.FindProperty("radioBursts"), Cs("Act7/Act7_Precinct_RadioBurst_01.wav", "Act7/Act7_Precinct_RadioBurst_02.wav", "Act7/Act7_Precinct_RadioBurst_03.wav", "Act7/Act7_Precinct_RadioBurst_04.wav"));
            sso.FindProperty("securityDoorZ").floatValue = 415f;
            sso.ApplyModifiedPropertiesWithoutUndo();

            // ---- revólver: "Pegar o revólver" no armário do arsenal (Beat 11 → 12)
            var pickGo = new GameObject("Interacao_PegarRevolver");
            pickGo.transform.SetParent(gunPoint.parent, false);
            pickGo.transform.position = gunPoint.position;
            if (interactableLayer >= 0) pickGo.layer = interactableLayer;
            var pbc = pickGo.AddComponent<BoxCollider>(); pbc.isTrigger = true; pbc.size = new Vector3(0.9f, 0.6f, 0.6f);
            var pick = pickGo.AddComponent<Act7WeaponPickup>();
            var pso = new SerializedObject(pick);
            pso.FindProperty("worldModel").objectReferenceValue = gun;
            pso.FindProperty("shotClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "RevolverShot.mp3");
            pso.FindProperty("handlingClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "RevolverHandling.mp3");
            // arma em 1ª pessoa (2026-12-12): .38 com peças móveis, mãos da Clear, clarão/fumaça, estalo e estojos
            pso.FindProperty("viewModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>(Revolver38Fbx);
            pso.FindProperty("frameMesh").objectReferenceValue = MeshyFrameMesh;
            pso.FindProperty("frameMaterial").objectReferenceValue = MeshyFrameMat;
            pso.FindProperty("viewMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/Act7/Act7Revolver38_Mat.mat");
            pso.FindProperty("rightHandModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Clear/ClearRightHand.fbx");
            pso.FindProperty("leftHandModel").objectReferenceValue = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Clear/ClearLeftHand.fbx");
            pso.FindProperty("handMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/Clear/Clear_Mat.mat");
            pso.FindProperty("flareMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Act7/Act7HeadlightFlare.mat");
            pso.FindProperty("flameMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Act7/Act7CarFlame.mat");
            pso.FindProperty("smokeMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwySmokeParticle.mat");
            pso.FindProperty("dryFireClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/LightSwitchClick_03.wav");
            // estojos de latão no piso (ElevenLabs SFX v3, 1 tomada de 0,8 s cortada em 3, 2026-12-12)
            SetArr(pso.FindProperty("casingTinkClips"), new Object[] { AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_CasingTink_01.wav"), AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_CasingTink_02.wav"), AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_CasingDrop_Bounce.wav") });
            pso.ApplyModifiedPropertiesWithoutUndo();

            // ---- vida do Lenin no confronto (5 acertos, foge e volta)
            var health = root.gameObject.AddComponent<CreatureHealth>();
            var hso = new SerializedObject(health);
            leninClips.TryGetValue("LeninHit", out var lh);
            leninClips.TryGetValue("LeninStagger", out var ls);
            leninClips.TryGetValue("LeninDeath", out var ld);
            hso.FindProperty("hitClip").objectReferenceValue = lh;
            hso.FindProperty("staggerClip").objectReferenceValue = ls;
            hso.FindProperty("deathClip").objectReferenceValue = ld;
            hso.FindProperty("screamClip").objectReferenceValue = scr;
            hso.FindProperty("hitSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "CreatureHit.mp3");
            hso.FindProperty("deathSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "CreatureDeath.mp3");
            hso.FindProperty("returnRoar").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "MuffledScream.mp3");
            hso.FindProperty("bloodParticleMat").objectReferenceValue = BloodParticleMat();
            hso.ApplyModifiedPropertiesWithoutUndo();

            log.AppendLine($"[Delegacia interior] {Fluorescents.Count} fluorescentes, {Emergency.Count} emergência, {HideSpots.Count} esconderijos, " +
                           $"{patrol.Length} patrulha/{retreat.Length} fuga/{returns.Length} retorno, policial {(copAnim != null ? "OK" : "AUSENTE")}, revólver {(gun != null ? "OK" : "AUSENTE")}");
            return hub;
        }

        // ================================================================== PORTA DE VIDRO DA ENTRADA

        /// <summary>
        /// Porta dupla de vidro temperado com caixilho de alumínio no vão central da fachada (x 48,76..51,24, piso 0,49,
        /// travessa 2,72, plano z 412,33). Abre para dentro da antessala. Vidros fixos nas laterais e na bandeira
        /// (com collider: antes dava para atravessar o vão lateral).
        /// </summary>
        private static Act7SwingDoor BuildGlassDoor(Transform props)
        {
            const float Z = 412.33f, Y0 = 0.49f, H = 2.22f, W = 1.225f;
            var alu = Act7PbrFactory.BuildPhotoMat("Pbr_PrecinctDoorAlu", $"{Photo}/tin_base.png", $"{Photo}/tin_normal.png", null,
                new Color(0.60f, 0.62f, 0.64f), smoothness: 0.58f, metallic: 0.85f, bumpScale: 0.35f);
            var chrome = Act7PbrFactory.BuildPhotoMat("Pbr_PrecinctDoorChrome", $"{Photo}/tin_base.png", $"{Photo}/tin_normal.png", null,
                new Color(0.85f, 0.86f, 0.88f), smoothness: 0.86f, metallic: 1f, bumpScale: 0.15f);
            var glass = GlassMat();

            var root = Act7SceneSetup.Group(props, "PortaVidro_Entrada");
            root.position = new Vector3(50f, Y0, Z);
            var hinges = new List<Transform>();
            foreach (int side in new[] { -1, 1 })
            {
                var h = Act7SceneSetup.Group(root, side < 0 ? "DobradicaO" : "DobradicaL");
                h.position = new Vector3(50f + side * 1.235f, Y0, Z);
                h.localRotation = Quaternion.identity;
                var leaf = new GameObject("Folha").transform;
                leaf.SetParent(h, false);
                float d = -side;   // direção da folha a partir da dobradiça (para o centro)
                // 2026-12-19: caixilho da Meshy (PI_GlassDoorLeaf: quadro, rodapé e puxadores; o painel do meio foi tirado
                // no Blender — vão de 0,20 a 2,14 m) com o vidro de sempre dentro; sem ele, as peças de cubo de antes
                if (Act7BakedKit.HasMeshyPart("PI_GlassDoorLeaf"))
                {
                    Act7BakedKit.PlaceMeshyPart(leaf, "PI_GlassDoorLeaf", Vector3.zero, Quaternion.Euler(0f, d > 0f ? 0f : 180f, 0f), Vector3.one, "Caixilho");
                    Box(leaf, "Vidro", new Vector3(d * W * 0.5f, 0.19f + 1.97f * 0.5f, 0f), new Vector3(W - 0.14f, 1.97f, 0.012f), glass, shadows: false);
                }
                else
                {
                    Box(leaf, "Montante_Dobradica", new Vector3(d * 0.035f, H * 0.5f, 0f), new Vector3(0.07f, H, 0.045f), alu);
                    Box(leaf, "Montante_Encontro", new Vector3(d * (W - 0.035f), H * 0.5f, 0f), new Vector3(0.07f, H, 0.045f), alu);
                    Box(leaf, "Travessa_Topo", new Vector3(d * W * 0.5f, H - 0.05f, 0f), new Vector3(W, 0.10f, 0.045f), alu);
                    Box(leaf, "Rodape", new Vector3(d * W * 0.5f, 0.10f, 0f), new Vector3(W, 0.20f, 0.045f), alu);
                    Box(leaf, "Vidro", new Vector3(d * W * 0.5f, 0.20f + (H - 0.30f) * 0.5f, 0f), new Vector3(W - 0.14f, H - 0.30f, 0.012f), glass, shadows: false);
                    foreach (float zs in new[] { -1f, 1f })
                    {
                        var bar = Cyl(leaf, "Puxador", new Vector3(d * (W - 0.17f), 1.15f, zs * 0.065f), 0.018f, 0.72f, chrome);
                        Box(leaf, "PuxadorApoio", new Vector3(d * (W - 0.17f), 0.85f, zs * 0.043f), new Vector3(0.025f, 0.025f, 0.045f), chrome);
                        Box(leaf, "PuxadorApoio", new Vector3(d * (W - 0.17f), 1.45f, zs * 0.043f), new Vector3(0.025f, 0.025f, 0.045f), chrome);
                    }
                }
                var bc = leaf.gameObject.AddComponent<BoxCollider>();
                bc.center = new Vector3(d * W * 0.5f, H * 0.5f, 0f); bc.size = new Vector3(W, H, 0.06f);
                leaf.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
                hinges.Add(h);
            }
            // vidros fixos: laterais (com collider) e bandeira acima da travessa
            foreach (int side in new[] { -1, 1 })
            {
                float cx = 50f + side * 1.92f;
                var g = Box(root, "VidroFixo_Lateral", new Vector3(cx, 0.48f + 1.12f, Z) - root.position, new Vector3(1.20f, 2.24f, 0.012f), glass, shadows: false);
                var c = g.AddComponent<BoxCollider>(); c.size = new Vector3(1f, 1f, 4f);   // escala do cubo: 4×0,012 ≈ 5 cm
                Box(root, "VidroFixo_Bandeira", new Vector3(50f + side * 1.30f, 3.185f, Z) - root.position, new Vector3(2.44f, 0.73f, 0.012f), glass, shadows: false);
            }

            var door = root.gameObject.AddComponent<Act7SwingDoor>();
            var src = root.gameObject.AddComponent<AudioSource>();
            src.playOnAwake = false; src.spatialBlend = 1f; src.minDistance = 1.5f; src.maxDistance = 20f; src.rolloffMode = AudioRolloffMode.Linear;
            var clip = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/RoadBuildingDoor.mp3");
            var so = new SerializedObject(door);
            SetArr(so.FindProperty("hinges"), hinges.Cast<Object>().ToArray());
            var oy = so.FindProperty("openYaw"); oy.arraySize = 2;
            oy.GetArrayElementAtIndex(0).floatValue = -88f;   // folha oeste gira para dentro (+Z)
            oy.GetArrayElementAtIndex(1).floatValue = 88f;    // folha leste idem
            so.FindProperty("duration").floatValue = 1.0f;
            so.FindProperty("audioSource").objectReferenceValue = src;
            so.FindProperty("openClip").objectReferenceValue = clip;
            so.FindProperty("closeClip").objectReferenceValue = clip;
            so.FindProperty("volume").floatValue = 0.8f;
            so.FindProperty("promptOpen").stringValue = "Abrir a porta de vidro";
            so.FindProperty("promptClose").stringValue = "Fechar a porta de vidro";
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        private static GameObject Box(Transform parent, string name, Vector3 localPos, Vector3 size, Material mat, bool shadows = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = size;
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            return go;
        }

        private static GameObject Cyl(Transform parent, string name, Vector3 localPos, float radius, float height, Material mat)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.name = name;
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localScale = new Vector3(radius * 2f, height * 0.5f, radius * 2f);
            go.GetComponent<MeshRenderer>().sharedMaterial = mat;
            return go;
        }

        /// <summary>Vidro temperado transparente levemente esverdeado, com reflexo.</summary>
        private static Material GlassMat()
        {
            const string path = "Assets/_Project/Materials/Act7/Pbr/Pbr_PrecinctDoorGlass.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetColor("_BaseColor", new Color(0.62f, 0.74f, 0.72f, 0.10f));
            m.SetFloat("_Smoothness", 0.95f);
            m.SetFloat("_Metallic", 0.1f);
            m.SetFloat("_EnvironmentReflections", 1f);
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== PÓS-PROCESSAMENTO LOCAL

        /// <summary>Sob as fluorescentes o mundo deixa de ser o azul da noite: branco esverdeado de repartição,
        /// um pouco mais exposto. No apagão o hub derruba o peso e o frio volta.</summary>
        private static UnityEngine.Rendering.Volume BuildInteriorVolume(Transform root)
        {
            const string path = "Assets/_Project/Settings/Act7PrecinctInteriorVolume.asset";
            AssetDatabase.DeleteAsset(path);
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(prof, path);
            var ca = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(false);
            ca.postExposure.Override(0.55f);
            ca.colorFilter.Override(new Color(1.05f, 1.03f, 0.95f));
            ca.saturation.Override(-4f);
            var wb = prof.Add<UnityEngine.Rendering.Universal.WhiteBalance>(false);
            wb.temperature.Override(14f);
            wb.tint.Override(-6f);   // leve verde de fluorescente velha
            var st = prof.Add<UnityEngine.Rendering.Universal.SplitToning>(false);
            st.shadows.Override(new Color(0.5f, 0.5f, 0.5f));
            st.highlights.Override(new Color(0.5f, 0.5f, 0.5f));
            st.balance.Override(0f);
            foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
            EditorUtility.SetDirty(prof);

            var go = new GameObject("VolumeInterior");
            go.transform.SetParent(root, false);
            go.transform.position = new Vector3(50f, 2.0f, 420.5f);
            var box = go.AddComponent<BoxCollider>(); box.isTrigger = true; box.size = new Vector3(27.4f, 3.4f, 15.8f);
            var vol = go.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = false; vol.priority = 6f; vol.blendDistance = 1.2f; vol.sharedProfile = prof;
            return vol;
        }

        // ================================================================== MATERIAIS

        private static void BuildMaterials()
        {
            wallUpper = Act7PbrFactory.BuildPhotoMat("Pbr_PrecinctWallPaint", $"{Photo}/plaster_base.png", $"{Photo}/plaster_normal.png", null,
                new Color(0.78f, 0.76f, 0.68f), smoothness: 0.26f, metallic: 0f, bumpScale: 0.55f);
            wallBand = Act7PbrFactory.BuildPhotoMat("Pbr_PrecinctWallBand", $"{Photo}/plaster_base.png", $"{Photo}/plaster_normal.png", null,
                new Color(0.42f, 0.52f, 0.47f), smoothness: 0.52f, metallic: 0f, bumpScale: 0.45f);   // barra a óleo verde-acinzentada
            lintelMat = wallUpper;
            // 2026-12-19: o forro era a foto de caiação descascada/mofada — virava "crateras" escuras no teto inteiro do saguão.
            // Agora é laje pintada limpa (a tinta lisa da Recepção), foto a cada ~2 m
            ceilingMat = Act7PbrFactory.BuildPhotoMat("Pbr_PrecinctCeiling", "Assets/_Project/Materials/Surfaces/ReceptionWallPaint/base_color.png",
                "Assets/_Project/Materials/Surfaces/ReceptionWallPaint/normal.png", null,
                new Color(0.86f, 0.86f, 0.84f), smoothness: 0.12f, metallic: 0f, bumpScale: 0.5f,
                fallbackBase: $"{Photo}/whitewash_base.png", fallbackNormal: $"{Photo}/whitewash_normal.png");
            ceilingMat.SetTextureScale("_BaseMap", new Vector2(0.83f, 0.83f));   // UV do forro ~0,6/m → foto a cada 2 m
            floorMat = Act7PbrFactory.BuildPhotoMat("Pbr_PrecinctFloor", $"{Photo}/floortile_base.png", $"{Photo}/floortile_normal.png", null,
                new Color(0.58f, 0.56f, 0.52f), smoothness: 0.62f, metallic: 0f, bumpScale: 0.9f);
            // sem a sujeira macro (detalhe x2): no interior aceso ela escurecia e manchava paredes, forro e piso
            foreach (var m in new[] { wallUpper, wallBand, ceilingMat, floorMat })
            {
                m.SetTexture("_DetailAlbedoMap", null); m.SetTexture("_DetailNormalMap", null);
                m.DisableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(m);
            }
            tubeMat = EmissiveMat("Pbr_PrecinctFluorTube", new Color(0.92f, 0.96f, 1f), new Color(2.2f, 2.45f, 2.6f));
            emergencyMat = EmissiveMat("Pbr_PrecinctEmergencyLamp", new Color(0.55f, 0.08f, 0.05f), Color.black);
        }

        private static Material EmissiveMat(string name, Color baseCol, Color emission)
        {
            string path = $"Assets/_Project/Materials/Act7/Pbr/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", baseCol);
            m.SetFloat("_Smoothness", 0.6f);
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emission);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(m);
            return m;
        }

        // ================================================================== CASCA (piso, forro, paredes)

        private static void BuildShell(Transform shell)
        {
            Act7PbrFactory.TiledBox(shell, "Piso_Granilite", new Vector3(50f, F - 0.01f, 420.5f), new Vector3(27.4f, 0.02f, 15.8f), floorMat, 0.55f);
            Act7PbrFactory.TiledBox(shell, "Forro", new Vector3(50f, C + 0.03f, 420.5f), new Vector3(27.4f, 0.06f, 15.8f), ceilingMat, 0.6f, collider: false);

            // antessala (vidro da rua → porta de aço)
            WallZ(shell, "Antessala_ParedeO", 46.9f, 412.6f, 415.0f);
            WallZ(shell, "Antessala_ParedeL", 53.1f, 412.6f, 415.0f);
            WallX(shell, "Antessala_Divisoria", 415.0f, 46.9f, 53.1f, (49.5f, 50.5f));

            // saguão ↔ alas laterais
            WallZ(shell, "Registro_ParedeL", 44.0f, 412.6f, 421.0f, (416.4f, 417.6f));
            WallZ(shell, "Delegado_ParedeO", 56.0f, 412.6f, 421.0f, (416.4f, 417.6f));

            // corredor
            WallX(shell, "Corredor_ParedeSul", 421.0f, 36.3f, 63.7f, (39.0f, 40.1f), (49.3f, 50.7f), (54.6f, 55.7f), (60.0f, 61.1f));
            WallX(shell, "Corredor_ParedeNorte", 423.0f, 36.3f, 63.7f, (42.5f, 43.6f), (47.1f, 48.2f), (54.0f, 55.1f), (58.6f, 59.7f));

            // salas dos fundos
            WallZ(shell, "Carceragem_ParedeL", 44.0f, 423.0f, 428.4f);
            WallZ(shell, "Arquivo_ParedeL", 51.5f, 423.0f, 428.4f);
            WallZ(shell, "Vestiario_ParedeL", 57.5f, 423.0f, 428.4f);
            WallZ(shell, "Cela_Divisoria", 40.6f, 424.6f, 428.4f);

            // revestimento interno das paredes de concreto do prédio (barra + pintura, cobre o concreto da casca)
            // frente (tem janelas): só a barra até o peitoril e a faixa acima das janelas
            foreach (var (n, a, b) in new[] { ("O", 36.3f, 46.9f), ("L", 53.1f, 63.7f) })
            {
                Act7PbrFactory.TiledBox(shell, "Revest_Frente_Peitoril" + n, new Vector3((a + b) * 0.5f, (F + 1.42f) * 0.5f, 412.64f), new Vector3(b - a, 1.42f - F, 0.04f), wallBand, 0.9f);
                Act7PbrFactory.TiledBox(shell, "Revest_Frente_Topo" + n, new Vector3((a + b) * 0.5f, (3.25f + C) * 0.5f, 412.64f), new Vector3(b - a, C - 3.25f, 0.04f), wallUpper, 0.9f);
            }
            WallX(shell, "Revest_Fundo", 428.38f, 36.3f, 63.7f);
            WallZ(shell, "Revest_LateralO", 36.32f, 412.6f, 428.4f);
            WallZ(shell, "Revest_LateralL", 63.68f, 412.6f, 428.4f);
        }

        /// <summary>Parede ao longo de X (normal Z) com vãos de porta (x0,x1) até <see cref="DoorTop"/>.</summary>
        private static void WallX(Transform p, string name, float z, float x0, float x1, params (float a, float b)[] gaps)
        {
            var g = Act7SceneSetup.Group(p, name);
            float t = (z < 412.8f || z > 428.2f) ? 0.04f : WT;
            float cur = x0; int i = 0;
            foreach (var gap in gaps.OrderBy(q => q.a).Append((a: x1, b: x1)))
            {
                if (gap.a > cur + 0.01f) SegmentX(g, $"{name}_{i++}", z, cur, gap.a, F, C, t);
                if (gap.b > gap.a + 0.01f) SegmentX(g, $"{name}_Verga{i++}", z, gap.a, gap.b, DoorTop, C, t, lintel: true);
                cur = Mathf.Max(cur, gap.b);
            }
        }

        private static void WallZ(Transform p, string name, float x, float z0, float z1, params (float a, float b)[] gaps)
        {
            var g = Act7SceneSetup.Group(p, name);
            float t = (x < 36.5f || x > 63.5f) ? 0.04f : WT;
            float cur = z0; int i = 0;
            foreach (var gap in gaps.OrderBy(q => q.a).Append((a: z1, b: z1)))
            {
                if (gap.a > cur + 0.01f) SegmentZ(g, $"{name}_{i++}", x, cur, gap.a, F, C, t);
                if (gap.b > gap.a + 0.01f) SegmentZ(g, $"{name}_Verga{i++}", x, gap.a, gap.b, DoorTop, C, t, lintel: true);
                cur = Mathf.Max(cur, gap.b);
            }
        }

        private const float BandTop = F + 1.15f;

        private static void SegmentX(Transform g, string n, float z, float a, float b, float y0, float y1, float t, bool lintel = false)
        {
            float cx = (a + b) * 0.5f, w = b - a;
            if (lintel)
            {
                Act7PbrFactory.TiledBox(g, n, new Vector3(cx, (y0 + y1) * 0.5f, z), new Vector3(w, y1 - y0, t), lintelMat, 0.9f);
                return;
            }
            Act7PbrFactory.TiledBox(g, n + "_Barra", new Vector3(cx, (y0 + BandTop) * 0.5f, z), new Vector3(w, BandTop - y0, t), wallBand, 0.9f);
            Act7PbrFactory.TiledBox(g, n + "_Pintura", new Vector3(cx, (BandTop + y1) * 0.5f, z), new Vector3(w, y1 - BandTop, t), wallUpper, 0.9f);
        }

        private static void SegmentZ(Transform g, string n, float x, float a, float b, float y0, float y1, float t, bool lintel = false)
        {
            float cz = (a + b) * 0.5f, w = b - a;
            if (lintel)
            {
                Act7PbrFactory.TiledBox(g, n, new Vector3(x, (y0 + y1) * 0.5f, cz), new Vector3(t, y1 - y0, w), lintelMat, 0.9f);
                return;
            }
            Act7PbrFactory.TiledBox(g, n + "_Barra", new Vector3(x, (y0 + BandTop) * 0.5f, cz), new Vector3(t, BandTop - y0, w), wallBand, 0.9f);
            Act7PbrFactory.TiledBox(g, n + "_Pintura", new Vector3(x, (BandTop + y1) * 0.5f, cz), new Vector3(t, y1 - BandTop, w), wallUpper, 0.9f);
        }

        // ================================================================== MOBÍLIA

        private static void BuildFurniture(Transform props)
        {
            // --- SAGUÃO: balcão, cadeira do policial, monitor, papéis, longarinas, bebedouro
            var hall = Act7SceneSetup.Group(props, "Saguao");
            Place(hall, "PI_Counter", new Vector3(50f, F, 418.3f), 180f);
            Place(hall, "PI_OfficeChair", new Vector3(50f, F, 419.42f), 180f, collider: false);
            Place(hall, "PI_CrtMonitor", new Vector3(51.05f, F + 1.10f, 418.25f), 0f, collider: false);
            Place(hall, "PI_DeskClutter", new Vector3(49.25f, F + 1.10f, 418.25f), 0f, collider: false);
            Place(hall, "PI_WaitingBench", new Vector3(45.5f, F, 413.05f), 0f);
            Place(hall, "PI_WaitingBench", new Vector3(54.5f, F, 413.05f), 0f);
            Place(hall, "PI_WaitingBench", new Vector3(44.45f, F, 419.4f), 90f);
            // 2026-12-18: bebedouro de garrafão (Meshy, PI_WaterCooler) aqui e no bar do cortiço (Act7SlumsBuilder) — o filtro de barro segue no barraco, na guarita
            // e no Ato 6. Encostado na parede oeste da sala do Delegado (x 56,0), ao sul da porta (z 416,4..417,6).
            if (Act7BakedKit.HasMeshyPart("PI_WaterCooler"))
            {
                var wc = Act7BakedKit.PlaceMeshyPart(hall, "PI_WaterCooler", hall.InverseTransformPoint(new Vector3(55.70f, F, 415.6f)),
                    Quaternion.Inverse(hall.rotation) * Quaternion.Euler(0f, -90f, 0f), Vector3.one, "Bebedouro", batchStatic: true);
                wc.AddComponent<BoxCollider>();   // não atravessa o bebedouro; fica fora da passagem da porta
            }
            else Place(hall, "WaterFilter", new Vector3(55.6f, F, 415.6f), -90f, collider: false);
            Place(hall, "NoticeBoard", new Vector3(47.6f, F + 1.45f, 420.88f), 180f, collider: false);
            Place(hall, "PI_FilingCabinet", new Vector3(52.6f, F, 420.55f), 180f);

            // --- REGISTRO DE OCORRÊNCIAS (ala oeste): 4 mesas, cadeiras, monitores, arquivos
            var reg = Act7SceneSetup.Group(props, "RegistroOcorrencias");
            foreach (var (x, z) in new[] { (38.7f, 414.6f), (41.9f, 414.6f), (38.7f, 417.6f), (41.9f, 417.6f) })
            {
                Place(reg, "PI_OfficeDesk", new Vector3(x, F, z), 0f);
                Place(reg, "PI_OfficeChair", new Vector3(x + 0.1f, F, z + 0.78f), 180f + Random.Range(-25f, 25f), collider: false);
                // tela no +Z local: 0° vira para quem senta (cadeira em z+0,78); antes estava de costas (2026-12-18)
                Place(reg, "PI_CrtMonitor", new Vector3(x - 0.25f, F + 0.75f, z - 0.02f), 0f, collider: false);
                Place(reg, "PI_DeskClutter", new Vector3(x + 0.28f, F + 0.75f, z + 0.02f), 180f + Random.Range(-15f, 15f), collider: false);
            }
            Place(reg, "PI_FilingCabinet", new Vector3(36.72f, F, 413.4f), 90f);
            Place(reg, "PI_FilingCabinet", new Vector3(36.72f, F, 413.9f), 90f);
            Place(reg, "PI_FilingCabinet", new Vector3(36.72f, F, 419.6f), 90f);
            Place(reg, "PI_ArchiveShelf", new Vector3(38.2f, F, 420.6f), 180f);

            // --- SALA DO DELEGADO (ala leste)
            var del = Act7SceneSetup.Group(props, "SalaDelegado");
            // 2026-12-19: cadeira do delegado afastada e girada para o lado (antes encostada na boca do vão, por onde a
            // Clear entra para se esconder e o Lenin a arranca)
            Place(del, "PI_OfficeChair", new Vector3(60.75f, F, 418.65f), 215f, collider: false);
            Place(del, "PI_CrtMonitor", new Vector3(60.35f, F + 0.77f, 417.3f), 0f, collider: false);
            Place(del, "PI_DeskClutter", new Vector3(59.4f, F + 0.77f, 417.15f), 0f, collider: false);
            Place(del, "PI_OfficeChair", new Vector3(59.3f, F, 416.05f), 10f, collider: false);
            Place(del, "PI_OfficeChair", new Vector3(60.4f, F, 416.05f), -12f, collider: false);
            Place(del, "PI_FilingCabinet", new Vector3(63.28f, F, 413.5f), -90f);
            Place(del, "PI_FilingCabinet", new Vector3(63.28f, F, 414.0f), -90f);
            Place(del, "PI_ArchiveShelf", new Vector3(63.4f, F, 419.4f), -90f);

            // --- CARCERAGEM: duas celas (1 aberta, 2 trancada)
            const float CellGapHinge = -0.40f, CellGapWidth = 0.90f;
            var cells = Act7SceneSetup.Group(props, "Carceragem");
            Place(cells, "PI_CellBars", new Vector3(38.45f, F, 424.6f), 0f, meshCollider: true);
            var cellHinge = Act7SceneSetup.Group(cells, "Cela1_Dobradica");
            // 2026-12-19: o vão da grade fica em x local -1,30..-0,40 (malha espelhada do Blender) — antes a porta 1 ficava
            // fora do vão e a porta 2 em cima da divisória, deixando a cela 2 "trancada" aberta. Dobradiça no lado -0,40.
            cellHinge.SetPositionAndRotation(new Vector3(38.45f + CellGapHinge, F, 424.6f), Quaternion.Euler(0f, 105f, 0f));
            Act7BakedKit.PlaceLocal(cellHinge, "PI_CellDoor", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "Cela1_Porta");
            var c2 = Place(cells, "PI_CellBars", new Vector3(42.3f, F, 424.6f), 0f, meshCollider: true);
            if (c2 != null) c2.transform.localScale = new Vector3(0.79f, 1f, 1f);
            var door2 = Act7BakedKit.Place(cells, "PI_CellDoor", new Vector3(42.3f + 0.79f * CellGapHinge, F, 424.6f), 0f, 1f, collider: true, customName: "Cela2_PortaTrancada");
            if (door2 != null) door2.transform.localScale = new Vector3(0.79f * CellGapWidth / 0.91f, 1f, 1f);
            Place(cells, "PI_Bunk", new Vector3(38.45f, F, 427.95f), 180f);
            Place(cells, "PI_Bunk", new Vector3(42.3f, F, 427.95f), 180f);

            // --- ARQUIVO: três fileiras de estantes (corredor sem saída ao fundo = esconderijo)
            var arq = Act7SceneSetup.Group(props, "Arquivo");
            foreach (float x in new[] { 45.0f, 46.05f, 49.3f, 50.35f })
                Place(arq, "PI_ArchiveShelf", new Vector3(x, F, 424.85f), 180f);
            foreach (float x in new[] { 45.0f, 46.05f, 47.1f, 49.3f, 50.35f })
                Place(arq, "PI_ArchiveShelf", new Vector3(x, F, 426.35f), 0f);
            foreach (float x in new[] { 46.05f, 47.1f, 48.15f, 49.3f, 50.35f })
                Place(arq, "PI_ArchiveShelf", new Vector3(x, F, 428.0f), 180f);

            // --- VESTIÁRIO
            var ves = Act7SceneSetup.Group(props, "Vestiario");
            Place(ves, "PI_LockerBank", new Vector3(53.0f, F, 428.08f), 180f);
            Place(ves, "PI_LockerBank", new Vector3(56.2f, F, 428.08f), 180f);
            Place(ves, "PI_LockerBank", new Vector3(51.84f, F, 425.4f), 90f);
            Place(ves, "PI_WaitingBench", new Vector3(54.6f, F, 426.1f), 0f);

            // --- ARSENAL: armário de armas (porta aberta), arquivos, caixas
            var ars = Act7SceneSetup.Group(props, "Arsenal");
            Place(ars, "PI_GunCabinet", new Vector3(62.0f, F, 428.12f), 180f);
            Place(ars, "PI_FilingCabinet", new Vector3(60.4f, F, 428.05f), 180f);
            Place(ars, "PI_FilingCabinet", new Vector3(59.9f, F, 428.05f), 180f);
            Place(ars, "PI_ArchiveShelf", new Vector3(57.9f, F, 427.2f), 90f);
        }

        private static GameObject Place(Transform p, string mesh, Vector3 pos, float yaw, bool collider = true, bool meshCollider = false)
        {
            var go = Act7BakedKit.Place(p, mesh, pos, yaw, 1f, collider: collider, batchStatic: true, meshCollider: meshCollider);
            if (go == null) Debug.LogWarning($"[Delegacia interior] malha ausente: {mesh}");
            return go;
        }

        // ================================================================== LUZES

        private static readonly Color FluorColor = new Color(0.96f, 0.99f, 0.97f);   // tubo frio-esverdeado de repartição

        private static void BuildLights(Transform lights)
        {
            var fixtures = new (string n, float x, float z, bool alongX, bool shadow, float intensity, float range)[]
            {
                ("Antessala", 50f, 413.8f, true, false, 2.6f, 6.0f),
                ("Saguao_O", 47.3f, 416.9f, true, true, 4.2f, 9.5f),
                ("Saguao_L", 52.7f, 416.9f, true, false, 3.6f, 9.0f),
                ("Saguao_Balcao", 50f, 419.6f, true, false, 3.2f, 7.5f),
                ("Registro_A", 40.2f, 415.0f, true, false, 3.4f, 8.5f),
                ("Registro_B", 40.2f, 418.8f, true, false, 3.0f, 8.0f),
                ("Delegado_A", 59.8f, 415.0f, true, false, 3.0f, 8.0f),
                ("Delegado_B", 59.8f, 418.8f, true, false, 2.6f, 7.5f),
                ("Corredor_1", 39.5f, 422f, true, false, 2.4f, 6.5f),
                ("Corredor_2", 45.5f, 422f, true, false, 2.4f, 6.5f),
                ("Corredor_3", 51.5f, 422f, true, true, 2.6f, 6.5f),
                ("Corredor_4", 58.0f, 422f, true, false, 2.4f, 6.5f),
                ("Carceragem", 40.1f, 425.4f, true, false, 2.2f, 7.0f),
                ("Arquivo", 47.7f, 425.6f, true, false, 2.4f, 7.0f),
                ("Vestiario", 54.5f, 425.6f, true, false, 2.6f, 7.0f),
                ("Arsenal", 60.6f, 425.6f, true, false, 2.6f, 7.0f),
            };
            foreach (var f in fixtures)
            {
                var g = Act7SceneSetup.Group(lights, "Fluor_" + f.n);
                g.SetPositionAndRotation(new Vector3(f.x, C, f.z), Quaternion.Euler(0f, f.alongX ? 0f : 90f, 0f));
                Act7BakedKit.PlaceLocal(g, "PI_LampHousing", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "Calha");
                foreach (float dz in new[] { -0.08f, 0.08f })
                {
                    var tube = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    Object.DestroyImmediate(tube.GetComponent<Collider>());
                    tube.name = "Tubo";
                    tube.transform.SetParent(g, false);
                    tube.transform.localPosition = new Vector3(0f, -0.075f, dz);
                    tube.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                    tube.transform.localScale = new Vector3(0.028f, 0.60f, 0.028f);
                    var r = tube.GetComponent<MeshRenderer>();
                    r.sharedMaterial = tubeMat; r.shadowCastingMode = ShadowCastingMode.Off;
                    Tubes.Add(r);
                }
                Fluorescents.Add(MakePointLight(g, "Luz", new Vector3(f.x, C - 0.32f, f.z), FluorColor, f.range * 1.15f, f.intensity * 1.7f, f.shadow ? LightShadows.Soft : LightShadows.None));
            }

            // emergência (apagada até o apagão)
            foreach (var (n, pos, yaw) in new[]
            {
                ("Saguao", new Vector3(50f, 3.05f, 420.9f), 180f),
                ("Antessala", new Vector3(50f, 3.05f, 415.1f), 0f),
                ("CorredorO", new Vector3(36.5f, 3.0f, 422f), 90f),
                ("CorredorL", new Vector3(63.5f, 3.0f, 422f), -90f),
                ("Arquivo", new Vector3(47.7f, 3.0f, 423.1f), 0f),
                ("Delegado", new Vector3(55.85f, 3.0f, 417.0f), -90f),   // 2026-12-12: sobre a porta do Delegado (o agente sai por ela)
            })
            {
                var g = Act7SceneSetup.Group(lights, "Emergencia_" + n);
                g.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
                // 2026-12-19: caixa da Meshy (PI_EmergencyLight, box.txt = a caixa antiga); sem ela, o cubo de antes
                GameObject box = Act7BakedKit.HasMeshyPart("PI_EmergencyLight")
                    ? Act7BakedKit.PlaceMeshyPart(g, "PI_EmergencyLight", Vector3.zero, Quaternion.identity, Vector3.one, "Luminaria")
                    : null;
                MeshRenderer r;
                if (box != null) { r = box.GetComponent<MeshRenderer>(); }
                else
                {
                    box = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    Object.DestroyImmediate(box.GetComponent<Collider>());
                    box.name = "Luminaria";
                    box.transform.SetParent(g, false);
                    box.transform.localPosition = new Vector3(0f, 0f, 0.04f);
                    box.transform.localScale = new Vector3(0.34f, 0.10f, 0.07f);
                    r = box.GetComponent<MeshRenderer>(); r.sharedMaterial = emergencyMat;
                }
                r.shadowCastingMode = ShadowCastingMode.Off;
                EmergencyLamps.Add(r);
                var l = MakePointLight(g, "Luz", pos + g.forward * 0.35f + Vector3.down * 0.15f, new Color(1f, 0.12f, 0.07f), 8.5f, 1.6f, LightShadows.None);
                l.enabled = false;
                Emergency.Add(l);
            }
        }

        private static Light MakePointLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color; l.range = range; l.intensity = intensity; l.shadows = shadows;
            if (shadows != LightShadows.None) { l.shadowBias = 0.05f; l.shadowNormalBias = 0.35f; }
            return l;
        }

        // ================================================================== ESCONDERIJOS

        private static void BuildHideSpots(Transform hides)
        {
            // 1. armário de aço do Registro
            var h1 = Host(hides, "Esconderijo_ArmarioRegistro", new Vector3(43.62f, F, 419.9f), -90f);
            Act7BakedKit.PlaceLocal(h1, "PI_SteelWardrobe", Vector3.zero, Quaternion.identity, 1f, collider: true, batchStatic: true, customName: "ArmarioAco");
            AddHideSpot(h1, "Esconder-se no armário", new Vector3(0f, 0.02f, 0.02f), new Vector3(0f, 0.02f, 0.95f), new Vector3(1.4f, 2.0f, 1.6f));

            // 2. sob a mesa do delegado (painel frontal fechado)
            var h2 = Host(hides, "Esconderijo_MesaDelegado", new Vector3(59.8f, F, 417.25f), 180f);
            Act7BakedKit.PlaceLocal(h2, "PI_DelegadoDesk", Vector3.zero, Quaternion.identity, 1f, collider: true, batchStatic: true, customName: "MesaDelegado");
            // 2026-12-19: só a câmera vai para o vão (antes o corpo era levado para lá e a câmera ficava na altura do
            // olho, ACIMA do tampo). Vão medido (Act7DeskProbe): x −0,38..0,38, livre até y≈0,6, painel em z +0,38,
            // aberto em z −0,43. Câmera a 0,45 m do chão, encostada no painel, olhando para fora do vão; entra, sai e é
            // arrancada pelo ponto "SaidaDoVao" rente ao chão logo fora da mesa, para nunca cortar o tampo.
            AddHideSpot(h2, "Esconder-se sob a mesa", new Vector3(0f, 0.45f, 0.12f), new Vector3(0f, 0.02f, -1.05f), new Vector3(2.2f, 1.4f, 2.2f),
                cameraOnly: true, hideYaw: 180f, waypointLocal: new Vector3(0f, 0.45f, -0.62f), maxYaw: 50f, maxPitch: 24f);

            // 3. fundo cego entre as estantes do arquivo
            var h3 = Host(hides, "Esconderijo_EstantesArquivo", new Vector3(45.1f, F, 427.15f), 90f);
            AddHideSpot(h3, "Esconder-se entre as estantes", new Vector3(0f, 0.02f, 0f), new Vector3(0f, 0.02f, 1.9f), new Vector3(1.2f, 2.0f, 1.6f));

            // 4. armário do vestiário
            var h4 = Host(hides, "Esconderijo_ArmarioVestiario", new Vector3(57.08f, F, 425.0f), -90f);
            Act7BakedKit.PlaceLocal(h4, "PI_SteelWardrobe", Vector3.zero, Quaternion.identity, 1f, collider: true, batchStatic: true, customName: "ArmarioAco");
            AddHideSpot(h4, "Esconder-se no armário", new Vector3(0f, 0.02f, 0.02f), new Vector3(0f, 0.02f, 0.95f), new Vector3(1.4f, 2.0f, 1.6f));

            // 5. armário de aço do arsenal
            var h5 = Host(hides, "Esconderijo_ArmarioArsenal", new Vector3(63.28f, F, 425.2f), -90f);
            Act7BakedKit.PlaceLocal(h5, "PI_SteelWardrobe", Vector3.zero, Quaternion.identity, 1f, collider: true, batchStatic: true, customName: "ArmarioAco");
            AddHideSpot(h5, "Esconder-se no armário", new Vector3(0f, 0.02f, 0.02f), new Vector3(0f, 0.02f, 0.95f), new Vector3(1.4f, 2.0f, 1.6f));

            // 6. agachada atrás do balcão (ponta leste)
            var h6 = Host(hides, "Esconderijo_Balcao", new Vector3(51.15f, F, 418.62f), 0f);
            AddHideSpot(h6, "Agachar atrás do balcão", new Vector3(0f, 0.02f, 0f), new Vector3(1.2f, 0.02f, 0.7f), new Vector3(1.4f, 1.4f, 1.2f));
        }

        private static Transform Host(Transform p, string name, Vector3 pos, float yaw)
        {
            var h = Act7SceneSetup.Group(p, name);
            h.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return h;
        }

        private static void AddHideSpot(Transform host, string prompt, Vector3 hideLocal, Vector3 extractLocal, Vector3 triggerSize,
            bool cameraOnly = false, float hideYaw = 0f, Vector3? waypointLocal = null, float maxYaw = 52f, float maxPitch = 28f)
        {
            int interactable = LayerMask.NameToLayer("Interactable");
            var tg = new GameObject("HideSpotTrigger");
            tg.transform.SetParent(host, false);
            tg.transform.localPosition = new Vector3(0f, triggerSize.y * 0.5f, 0f);
            if (interactable >= 0) tg.layer = interactable;
            var col = tg.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = triggerSize;
            var hideTr = Act7SceneSetup.Group(host, "HidePosition"); hideTr.localPosition = hideLocal; hideTr.localRotation = Quaternion.Euler(0f, hideYaw, 0f);
            var extTr = Act7SceneSetup.Group(host, "ExtractionPoint"); extTr.localPosition = extractLocal;
            Transform wpTr = null;
            if (waypointLocal.HasValue) { wpTr = Act7SceneSetup.Group(host, "SaidaDoVao"); wpTr.localPosition = waypointLocal.Value; }
            var hs = tg.AddComponent<HideSpot>();
            var so = new SerializedObject(hs);
            so.FindProperty("interactionPrompt").stringValue = prompt;
            so.FindProperty("hidePosition").objectReferenceValue = hideTr;
            so.FindProperty("maxYawAngle").floatValue = maxYaw;
            so.FindProperty("maxPitchAngle").floatValue = maxPitch;
            so.FindProperty("cameraOnlyMode").boolValue = cameraOnly;
            so.FindProperty("spotDoor").objectReferenceValue = null;
            so.FindProperty("extractionPoint").objectReferenceValue = extTr;
            so.FindProperty("interiorWaypoint").objectReferenceValue = wpTr;
            so.ApplyModifiedPropertiesWithoutUndo();
            HideSpots.Add(hs);
        }

        private static Transform Point(Transform p, string name, Vector3 pos, float yaw)
        {
            var t = Act7SceneSetup.Group(p, name);
            t.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        private static void SetArr(SerializedProperty prop, Object[] items)
        {
            prop.arraySize = items.Length;
            for (int i = 0; i < items.Length; i++) prop.GetArrayElementAtIndex(i).objectReferenceValue = items[i];
        }

        // ================================================================== REVÓLVER .38 (Blender/build_revolver.py, 2026-12-12)

        private const string Revolver38Fbx = "Assets/_Project/Models/Act7/Act7Revolver38.fbx";

        /// <summary>O .38 novo deitado na prateleira: cano no +Z do ponto, topo no +Y (mesma pose do modelo antigo).</summary>
        private static Mesh MeshyFrameMesh => AssetDatabase.LoadAssetAtPath<Mesh>(Act7BakedKit.MeshyDir + "/Revolver38Frame/Revolver38Frame_Fit.asset");
        private static Material MeshyFrameMat => AssetDatabase.LoadAssetAtPath<Material>(Act7BakedKit.MeshyDir + "/Revolver38Frame/Revolver38Frame_Mat.mat");

        private static GameObject PlaceRevolver38(Transform at, string name, StringBuilder log)
        {
            if (!File.Exists(Revolver38Fbx)) { log.AppendLine("  ! revólver novo ausente: " + Revolver38Fbx); return null; }
            if (AssetImporter.GetAtPath(Revolver38Fbx) is ModelImporter mi)
            {
                bool dirty = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }
            var mat = RoadCarModelsSetup.BuildMaterial("Act7Revolver38", "Assets/_Project/Models/Act7");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Revolver38Fbx);
            if (prefab == null) return null;
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            PrefabUtility.UnpackPrefabInstance(go, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            go.name = name;
            go.transform.SetParent(at, false);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = mat;
            Act7WeaponPickup.ApplyFrame(go.transform, MeshyFrameMesh, MeshyFrameMat);
            Transform F(string n) => go.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
            var casing = F("Casing");
            if (casing != null) Object.DestroyImmediate(casing.gameObject);
            Transform muzzle = F("Muzzle"), rear = F("Rear"), top = F("Top");
            if (muzzle != null && rear != null && top != null)
            {
                go.transform.localRotation = Quaternion.identity; go.transform.localPosition = Vector3.zero;
                Vector3 f = go.transform.InverseTransformDirection(muzzle.position - rear.position);
                Vector3 u = go.transform.InverseTransformDirection(top.position - rear.position);
                go.transform.localRotation = Quaternion.Inverse(Quaternion.LookRotation(f, u));
                // o centro do tambor no ponto (como o modelo antigo)
                var cyl = F("Cylinder");
                if (cyl != null) go.transform.localPosition -= at.InverseTransformPoint(cyl.position);
            }
            log.AppendLine($"[Delegacia interior] revólver .38 novo no armário (peças: {string.Join(", ", go.GetComponentsInChildren<Transform>(true).Where(t => t.parent != null && t.parent.name == "Revolver").Select(t => t.name))})");
            return go;
        }

        // ================================================================== POLICIAL (Meshy)

        // ================================================================== LENIN: COMBATE (Meshy 178, 650, 184, 386, 219)

        private const string LeninDir = "Assets/_Project/Models/Act7/LeninCharred";
        private const string LeninCombatFbx = LeninDir + "/LeninCharred_Combat.fbx";

        /// <summary>Clipes do FBX combinado da Meshy no rig do Lenin carbonizado: LeninHit, LeninStagger, LeninDeath, LeninScream, LeninSlash.</summary>
        public static Dictionary<string, AnimationClip> EnsureLeninCombatClips(StringBuilder log)
        {
            var result = new Dictionary<string, AnimationClip>();
            var imp = AssetImporter.GetAtPath(LeninCombatFbx) as ModelImporter;
            if (imp == null) { log.AppendLine("[Delegacia interior] Lenin combate: FBX ausente"); return result; }
            var srcAvatar = AssetDatabase.LoadAllAssetsAtPath(LeninDir + "/LeninCharred.fbx").OfType<Avatar>().FirstOrDefault();
            bool changed = false;
            if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; changed = true; }
            if (srcAvatar != null && (imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || imp.sourceAvatar != srcAvatar))
            { imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; imp.sourceAvatar = srcAvatar; changed = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; changed = true; }
            if (changed) imp.SaveAndReimport();

            var defs = imp.defaultClipAnimations;
            var want = new[] { ("Hit_Reaction", "LeninHit"), ("Stagger", "LeninStagger"), ("Fall_Forward", "LeninDeath"), ("Scream", "LeninScream"), ("Slash", "LeninSlash") };
            var outClips = new List<ModelImporterClipAnimation>();
            var used = new HashSet<string>();
            for (int i = 0; i < want.Length; i++)
            {
                var src = defs.FirstOrDefault(d => !used.Contains(d.takeName) && (d.takeName.Contains(want[i].Item1) || d.name.Contains(want[i].Item1)))
                          ?? (i < defs.Length && !used.Contains(defs[i].takeName) ? defs[i] : null);
                if (src == null) continue;
                used.Add(src.takeName);
                src.name = want[i].Item2;
                src.loopTime = false;
                src.lockRootRotation = true; src.keepOriginalOrientation = true;
                src.lockRootHeightY = true; src.keepOriginalPositionY = true;
                src.lockRootPositionXZ = true; src.keepOriginalPositionXZ = true;
                outClips.Add(src);
            }
            bool differs = imp.clipAnimations.Length != outClips.Count ||
                           imp.clipAnimations.Zip(outClips, (a, b) => a.name != b.name || a.takeName != b.takeName).Any(x => x);
            if (differs) { imp.clipAnimations = outClips.ToArray(); imp.SaveAndReimport(); }
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(LeninCombatFbx).OfType<AnimationClip>().Where(a => !a.name.StartsWith("__preview__")))
                result[c.name] = c;
            log.AppendLine($"[Delegacia interior] Lenin combate: {string.Join(", ", result.Select(kv => $"{kv.Key} {kv.Value.length:0.0}s"))} | takes: {string.Join(" / ", defs.Select(d => d.takeName))}");
            return result;
        }

        // ================================================================== SANGUE

        private const string BloodDir = "Assets/_Project/Materials/Act7";

        private static Material BloodParticleMat()
        {
            string p = BloodDir + "/Act7BloodParticle.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            // gota redonda de borda suave (sem textura a partícula vira retângulo)
            string tex = BloodDir + "/Act7BloodDrop.png";
            if (!File.Exists(tex))
            {
                const int N = 64;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) * 2f - 1f, v = y / (N - 1f) * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = Mathf.Clamp01((1f - d) * 3f);
                    float hl = Mathf.Clamp01(1f - Mathf.Sqrt((u + 0.3f) * (u + 0.3f) + (v - 0.3f) * (v - 0.3f)) * 3f) * 0.5f;
                    t.SetPixel(x, y, new Color(0.75f + hl, 0.04f + hl * 0.3f, 0.03f + hl * 0.3f, a));
                }
                t.Apply();
                File.WriteAllBytes(tex, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, p); }
            m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", new Color(0.85f, 0.10f, 0.08f, 1f));
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Material StumpMat()
        {
            string p = BloodDir + "/Act7NeckStump.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetColor("_BaseColor", new Color(0.30f, 0.02f, 0.02f));
            m.SetFloat("_Smoothness", 0.78f);
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>Poça: mancha irregular com borda recortada e brilho molhado (textura gerada uma vez).</summary>
        private static Material BloodPoolMat()
        {
            string tex = BloodDir + "/Act7BloodPool.png";
            if (!File.Exists(tex))
            {
                const int N = 256;
                var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var rnd = new System.Random(7);
                var lobes = Enumerable.Range(0, 7).Select(_ => (a: (float)rnd.NextDouble() * Mathf.PI * 2f, r: 0.10f + (float)rnd.NextDouble() * 0.14f, d: 0.18f + (float)rnd.NextDouble() * 0.16f)).ToArray();
                for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = x / (N - 1f) - 0.5f, v = y / (N - 1f) - 0.5f;
                    float f = 0.30f - Mathf.Sqrt(u * u + v * v);
                    foreach (var l in lobes)
                    {
                        float cx = Mathf.Cos(l.a) * l.d, cy = Mathf.Sin(l.a) * l.d;
                        f = Mathf.Max(f, l.r - Mathf.Sqrt((u - cx) * (u - cx) + (v - cy) * (v - cy)));
                    }
                    f += (Mathf.PerlinNoise(x * 0.06f, y * 0.06f) - 0.5f) * 0.04f;
                    float a = Mathf.Clamp01(f * 60f);
                    float shade = 0.75f + 0.25f * Mathf.PerlinNoise(x * 0.03f + 9f, y * 0.03f) - Mathf.Clamp01(f * 3f) * 0.25f;
                    t.SetPixel(x, y, new Color(0.40f * shade, 0.015f, 0.015f, a));
                }
                t.Apply();
                File.WriteAllBytes(tex, t.EncodeToPNG());
                Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            string p = BloodDir + "/Act7BloodPool.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, p); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.9f);
            m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
            m.renderQueue = (int)RenderQueue.AlphaTest;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Animator BuildCop(Transform copRoot, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(CopFbx);
            if (prefab == null) { log.AppendLine("[Delegacia interior] policial: FBX ausente"); return null; }
            EnsureCopImport(log);
            var ctrl = EnsureCopController(log);

            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, copRoot.gameObject.scene);
            body.name = "PolicialBody";
            body.transform.SetParent(copRoot, false);
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity; body.transform.localScale = Vector3.one;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(CopDir + "/PrecinctCop.mat");
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                // a Meshy às vezes exporta uma "Icosphere" auxiliar: some com ela
                if (r.name.ToLowerInvariant().Contains("icosphere")) { r.gameObject.SetActive(false); continue; }
                r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.On;
            }
            var anim = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(CopFbx).OfType<Avatar>().FirstOrDefault();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.Rebind();
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                float hh = head.position.y - copRoot.position.y;
                if (hh > 0.05f) body.transform.localScale *= 1.66f / hh;   // 1,78 m em pé
            }
            return anim;
        }

        private static Animator BuildCop2(Transform root, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Cop2Fbx);
            if (prefab == null) { log.AppendLine("[Delegacia interior] agente: FBX ausente"); return null; }
            EnsureCop2Import(log);
            var ctrl = EnsureCop2Controller(log);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, root.gameObject.scene);
            body.name = "AgenteBody";
            body.transform.SetParent(root, false);
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity; body.transform.localScale = Vector3.one;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(Cop2Dir + "/PrecinctCop2.mat");
            foreach (var r in body.GetComponentsInChildren<Renderer>(true))
            {
                if (r.name.ToLowerInvariant().Contains("icosphere")) { r.gameObject.SetActive(false); continue; }
                r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.On;
                if (r is SkinnedMeshRenderer smr) smr.updateWhenOffscreen = true;   // cai de costas para fora dos bounds
            }
            foreach (var c in body.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var anim = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
            anim.runtimeAnimatorController = ctrl;
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(Cop2Fbx).OfType<Avatar>().FirstOrDefault();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.Rebind();
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                float hh = head.position.y - root.position.y;
                if (hh > 0.05f) body.transform.localScale *= 1.53f / hh;   // ~1,78 m em pé
                log.AppendLine($"[Delegacia interior] agente: cabeça a {hh:0.00} m no FBX → escala {body.transform.localScale.x:0.000}");
            }
            return anim;
        }

        private static void EnsureCop2Import(StringBuilder log)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(Cop2Fbx);
            if (imp.animationType != ModelImporterAnimationType.Human || imp.materialImportMode != ModelImporterMaterialImportMode.None || imp.importAnimation)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
            }
            foreach (var (name, normal, srgb) in new[] { ("base_color", false, true), ("normal", true, false), ("MetallicSmoothness", false, false) })
            {
                string p = $"{Cop2Dir}/PrecinctCop2_{name}.png";
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool ch = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; }
                if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; ch = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; ch = true; }
                if (ch) ti.SaveAndReimport();
            }
            string matPath = Cop2Dir + "/PrecinctCop2.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cop2Dir}/PrecinctCop2_base_color.png"));
            mat.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.88f));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cop2Dir}/PrecinctCop2_normal.png"));
            mat.SetFloat("_BumpScale", 1.0f); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{Cop2Dir}/PrecinctCop2_MetallicSmoothness.png"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(Cop2Fbx).OfType<Avatar>().FirstOrDefault();
            log.AppendLine($"[Delegacia interior] agente: avatar {(avatar != null && avatar.isValid && avatar.isHuman ? "humanoide OK" : "INVÁLIDO")}");
        }

        /// <summary>Clipes do FBX da Meshy (ações 156, 236, 233, 183) → Cop2Dodge, Cop2Draw (espelhado: saca com a direita,
        /// do lado do coldre), Cop2AimBack (anda para trás atirando, no lugar: o script move a raiz), Cop2Fall.</summary>
        private static Dictionary<string, AnimationClip> EnsureCop2Clips(StringBuilder log)
        {
            var result = new Dictionary<string, AnimationClip>();
            var imp = AssetImporter.GetAtPath(Cop2AnimFbx) as ModelImporter;
            if (imp == null) { log.AppendLine("[Delegacia interior] agente: FBX de animações ausente"); return result; }
            var srcAvatar = AssetDatabase.LoadAllAssetsAtPath(Cop2Fbx).OfType<Avatar>().FirstOrDefault();
            bool changed = false;
            if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; changed = true; }
            if (srcAvatar != null && (imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || imp.sourceAvatar != srcAvatar))
            { imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; imp.sourceAvatar = srcAvatar; changed = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; changed = true; }
            if (changed) imp.SaveAndReimport();

            var defs = imp.defaultClipAnimations;
            // (take, nome, loop, espelhado, deslocamento XZ no corpo)
            var want = new[] { ("Stand_Dodge", "Cop2Dodge", false, false, true), ("Draw_and_Shoot", "Cop2Draw", false, true, true),
                               ("Walk_Backward", "Cop2AimBack", true, false, false), ("Fall_Backward", "Cop2Fall", false, false, true) };
            var outClips = new List<ModelImporterClipAnimation>();
            foreach (var (take, name, loop, mirror, bakeXZ) in want)
            {
                var src = defs.FirstOrDefault(d => d.takeName.Contains(take) || d.name.Contains(take));
                if (src == null) continue;
                src.name = name;
                src.loopTime = loop;
                src.mirror = mirror;
                src.lockRootRotation = true; src.keepOriginalOrientation = true;
                src.lockRootHeightY = true; src.keepOriginalPositionY = true;
                src.lockRootPositionXZ = bakeXZ; src.keepOriginalPositionXZ = true;
                outClips.Add(src);
            }
            var cur = imp.clipAnimations;
            bool differs = cur.Length != outClips.Count ||
                           cur.Zip(outClips, (a, b) => a.name != b.name || a.takeName != b.takeName || a.loopTime != b.loopTime ||
                                                       a.mirror != b.mirror || a.lockRootPositionXZ != b.lockRootPositionXZ).Any(x => x);
            if (differs) { imp.clipAnimations = outClips.ToArray(); imp.SaveAndReimport(); }
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(Cop2AnimFbx).OfType<AnimationClip>().Where(a => !a.name.StartsWith("__preview__")))
                result[c.name] = c;
            log.AppendLine($"[Delegacia interior] agente: clipes {string.Join(", ", result.Select(kv => $"{kv.Key} {kv.Value.length:0.0}s"))} | takes: {string.Join(" / ", defs.Select(d => d.takeName))}");
            return result;
        }

        private static RuntimeAnimatorController EnsureCop2Controller(StringBuilder log)
        {
            var clips = EnsureCop2Clips(log);
            var walk = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Animation/Walking.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (walk == null) log.AppendLine("  ! clipe ausente: Walking.fbx");
            Directory.CreateDirectory(Path.GetDirectoryName(Cop2Controller));
            AssetDatabase.DeleteAsset(Cop2Controller);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(Cop2Controller);
            var sm = ac.layers[0].stateMachine;
            foreach (var (state, clip, speed) in new[] { ("Walk", "", 1.25f), ("Dodge", "Cop2Dodge", 1f), ("Draw", "Cop2Draw", 1f), ("AimBack", "Cop2AimBack", 1f), ("Fall", "Cop2Fall", 1f) })
            {
                var s = sm.AddState(state);
                if (state == "Walk") s.motion = walk;
                else if (clips.TryGetValue(clip, out var c)) s.motion = c;
                s.speed = speed;
                if (state == "Walk") sm.defaultState = s;
            }
            EditorUtility.SetDirty(ac);
            return ac;
        }

        private static void EnsureCopImport(StringBuilder log)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(CopFbx);
            if (imp.animationType != ModelImporterAnimationType.Human || imp.materialImportMode != ModelImporterMaterialImportMode.None || !imp.isReadable)
            {
                imp.isReadable = true;   // decapitação: a cabeça é recortada da malha em runtime
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
            }
            foreach (var (name, normal, srgb) in new[] { ("base_color", false, true), ("normal", true, false), ("MetallicSmoothness", false, false) })
            {
                string p = $"{CopDir}/PrecinctCop_{name}.png";
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool ch = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; }
                if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; ch = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; ch = true; }
                if (ch) ti.SaveAndReimport();
            }
            string matPath = CopDir + "/PrecinctCop.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CopDir}/PrecinctCop_base_color.png"));
            mat.SetColor("_BaseColor", new Color(0.92f, 0.90f, 0.88f));
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CopDir}/PrecinctCop_normal.png"));
            mat.SetFloat("_BumpScale", 1.0f); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{CopDir}/PrecinctCop_MetallicSmoothness.png"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 0.55f);
            EditorUtility.SetDirty(mat);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(CopFbx).OfType<Avatar>().FirstOrDefault();
            log.AppendLine($"[Delegacia interior] policial: avatar {(avatar != null && avatar.isValid && avatar.isHuman ? "humanoide OK" : "INVÁLIDO")}");
        }

        /// <summary>Clipes do FBX combinado da Meshy (ações 33, 307, 356, 8) → SitIdle, Talk, Mock, Death.</summary>
        private static Dictionary<string, AnimationClip> EnsureCopClips(StringBuilder log)
        {
            var result = new Dictionary<string, AnimationClip>();
            var imp = AssetImporter.GetAtPath(CopAnimFbx) as ModelImporter;
            if (imp == null) { log.AppendLine("[Delegacia interior] policial: FBX de animações ausente"); return result; }
            var srcAvatar = AssetDatabase.LoadAllAssetsAtPath(CopFbx).OfType<Avatar>().FirstOrDefault();
            bool changed = false;
            if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; changed = true; }
            if (srcAvatar != null && (imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || imp.sourceAvatar != srcAvatar))
            { imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; imp.sourceAvatar = srcAvatar; changed = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; changed = true; }
            if (changed) imp.SaveAndReimport();

            var defs = imp.defaultClipAnimations;
            // 2026-12-11: policial refeito na Meshy — só animações SENTADAS (antes Talk/Mock/Death eram de pé e o tiravam da cadeira)
            var want = new[] { ("Chair_Sit_Idle", "CopSitIdle", true), ("Answering", "CopTalk", true), ("Hands_on_Head", "CopMock", true),
                               ("Finger_Wag", "CopWag", true), ("Doze_Off", "CopDeath", false) };
            var outClips = new List<ModelImporterClipAnimation>();
            for (int i = 0; i < want.Length; i++)
            {
                var src = defs.FirstOrDefault(d => d.takeName.Contains(want[i].Item1) || d.name.Contains(want[i].Item1));
                if (src == null) continue;
                src.name = want[i].Item2;
                src.loopTime = want[i].Item3;
                src.lockRootRotation = true; src.keepOriginalOrientation = true;
                src.lockRootHeightY = true; src.keepOriginalPositionY = true;
                src.lockRootPositionXZ = true; src.keepOriginalPositionXZ = true;
                outClips.Add(src);
            }
            bool differs = imp.clipAnimations.Length != outClips.Count ||
                           imp.clipAnimations.Zip(outClips, (a, b) => a.name != b.name || a.takeName != b.takeName || a.loopTime != b.loopTime).Any(x => x);
            if (differs) { imp.clipAnimations = outClips.ToArray(); imp.SaveAndReimport(); }
            foreach (var c in AssetDatabase.LoadAllAssetsAtPath(CopAnimFbx).OfType<AnimationClip>().Where(a => !a.name.StartsWith("__preview__")))
                result[c.name] = c;
            log.AppendLine($"[Delegacia interior] policial: clipes {string.Join(", ", result.Select(kv => $"{kv.Key} {kv.Value.length:0.0}s"))} | takes: {string.Join(" / ", defs.Select(d => d.takeName))}");
            return result;
        }

        private static RuntimeAnimatorController EnsureCopController(StringBuilder log)
        {
            var clips = EnsureCopClips(log);
            Directory.CreateDirectory(Path.GetDirectoryName(CopController));
            AssetDatabase.DeleteAsset(CopController);
            var ac = AnimatorController.CreateAnimatorControllerAtPath(CopController);
            var sm = ac.layers[0].stateMachine;
            foreach (var (state, clip) in new[] { ("SitIdle", "CopSitIdle"), ("Talk", "CopTalk"), ("Mock", "CopMock"), ("Wag", "CopWag"), ("Death", "CopDeath") })
            {
                var s = sm.AddState(state);
                if (clips.TryGetValue(clip, out var c)) s.motion = c;
                if (state == "Death") s.speed = 2.2f;   // "cochilar" acelerado = o corpo desaba na cadeira
                if (state == "SitIdle") sm.defaultState = s;
            }
            EditorUtility.SetDirty(ac);
            return ac;
        }
    }
}
