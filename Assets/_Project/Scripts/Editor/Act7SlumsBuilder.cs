using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.Act7;
using TheDelivery.AI;
using TheDelivery.Core;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 7 — PARTE 2 (VERSÃO AAA CYCLES PBR · ~390 m):
    /// Constrói a região pobre brasileira, ruas de transição, puzzles ambientais e a Delegacia (4º DP) em
    /// <c>Assets/Scenes/Finale.unity</c> usando malhas Cycles PBR 2K e viaturas policiais reais Interceptor.
    /// </summary>
    public static class Act7SlumsBuilder
    {
        public sealed class SlumsRig
        {
            public Act7ZoneTrigger alleyEntryTrigger;
            public Act7ZoneTrigger courtyardEntryTrigger;
            public Act7ZoneTrigger scrapyardEntryTrigger;
            public Act7ZoneTrigger precinctArrivalTrigger;

            public Transform alleySpawnPoint;
            public Transform courtyardSpawnPoint;
            public Transform scrapyardSpawnPoint;
            public Transform precinctSpawnPoint;
            public TheDelivery.Act7.Act7PrecinctInterior precinctInterior;

            public Act7BreakerPanel breakerPanel;
            public Act7JammedShutter barJammedShutter;
            public Act7PowerBox scrapyardPowerBox;
            public Act7GateKeypad scrapyardKeypad;
            public Act7ElectricGate scrapyardGate;
            public Act7SlumStalkerController stalkerController;

            public readonly List<SirenLightEffect> precinctSirens = new List<SirenLightEffect>();
        }

        private const string DataDir = "Assets/_Project/Data/Act7";
        private const string SfxAct7Dir = "Assets/_Project/SoundEffects/Act7";

        public static SlumsRig Build(
            Transform root,
            Transform envGroup,
            Transform navigableGroup,
            Transform systemsGroup,
            PlayerController pc,
            List<Transform> audit,
            StringBuilder log)
        {
            Scene scene = root.gameObject.scene;
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Data"))
                AssetDatabase.CreateFolder("Assets/_Project", "Data");
            if (!AssetDatabase.IsValidFolder(DataDir))
                AssetDatabase.CreateFolder("Assets/_Project/Data", "Act7");

            var rig = new SlumsRig();
            var pal = Act7PbrFactory.LoadOrBuildPalette();
            Act7BakedKit.LoadAll(log);

            var slumsRoot = Act7SceneSetup.Group(envGroup, "Act7_SlumsToPrecinct");
            var slumsNav = Act7SceneSetup.Group(navigableGroup, "SlumsWalkableFloors");
            var triggersGroup = Act7SceneSetup.Group(root, "Act7_ZoneTriggers");
            var spawnsGroup = Act7SceneSetup.Group(root, "Act7_ZoneSpawns");

            // ---- 0. Assets persistidos (Itens, Diálogos, LoreNote 0413, GameOver)
            ItemData crowbarItem = EnsureItemAsset("Item_PeDeCabra", "Pé-de-cabra", "Ferro forjado de alavanca — serve para forçar a porta de aço emperrada do bar.");
            ItemData fuseItem = EnsureItemAsset("Item_FusivelIndustrial", "Fusível Industrial", "Fusível de cartucho 60A — restaura a energia do portão elétrico do depósito.");
            EnsureOrder0413LoreEntry(log);

            DialogueData dlgFirst = EnsureDialogueAsset("Dialogue_Act7_ResidentFirst", new[]
            {
                ("Moradora", "Psiu! Sai do meio do pátio, moça! Um homem todo carbonizado, a cara preta e rachada em carne viva, acabou de entrar mancando aqui!", 0.4f),
                ("Clear", "Pelo amor de Deus, abre a porta! Ele tá me perseguindo!", 0.2f),
                ("Moradora", "Eu não posso abrir, tô com as crianças! Passa por dentro do bar lá no fundo — a porta de aço tá emperrada, mas o dono deixou um pé-de-cabra lá no beco leste, em cima das caixas!", 0.6f),
            });
            DialogueData dlgReminder = EnsureDialogueAsset("Dialogue_Act7_ResidentReminder", new[]
            {
                ("Moradora", "O pé-de-cabra tá lá no fundo do beco à direita, perto das caixas! Cuidado que ele tá rondando o pátio...", 0.3f),
            });
            DialogueData dlgHasCrowbar = EnsureDialogueAsset("Dialogue_Act7_ResidentHasCrowbar", new[]
            {
                ("Moradora", "Você achou! Corre pra porta de aço do bar lá no norte — mas cuidado, ela faz um barulho horrível quando levanta!", 0.3f),
            });

            EnsureGameOverManager(systemsGroup, scene, log);

            // ---- Prefabs 3D detalhados reais do projeto (veículos, incêndios, lixo, vegetação, interiores)
            var busPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CityBus.prefab");
            var carSedan = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarSedan.prefab");
            var carHatch = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarHatch.prefab");
            var carWagon = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/CarWagon.prefab");
            var burnBarrelA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/BurnBarrel_A.prefab");
            var burnBarrelB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/BurnBarrel_B.prefab");
            var burnBarrelC = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/BurnBarrel_C.prefab");
            var palletsPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pier/Pallets empilhados.prefab");
            var tarpCargoPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Pier/Carga sob lona.prefab");
            var trashBag = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Junk/TrashBag.prefab");
            var cardboard = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Junk/CardboardBox.prefab");
            var plasticBag = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Junk/PlasticBag.prefab");
            var arcadePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/ArcadeCabinet_01.prefab");
            var fridgePrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Fridge.prefab");
            var tvGlowPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/TV_Glow.prefab");
            var busStopPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/BusStop.prefab");
            var shipCargoModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Ship/Cargo.fbx");
            var mattressModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Ship/CellProps/Mattress/Mattress.fbx");
            var receptionDeskModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/ReceptionDesk.fbx");
            var receptionSofaModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/ReceptionSofa.fbx");
            var cafeCounterModel = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Counter.fbx");
            var grassA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_GrassA.prefab");
            var shrubA = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_ShrubA.prefab");
            var shrubB = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_ShrubB.prefab");
            var fernPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Highway/Vegetation/Veg_Fern.prefab");

            // Prédios altos BCG usados APENAS no horizonte distante da Avenida 4º DP (nunca casas BCG low-poly na periferia!)
            var bcgApts = Act7PbrFactory.LoadBcgApartmentPool();

            // ---- Áudios reais ElevenLabs v3 + SFX do projeto
            var clipLiveWire = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_LiveWire_BuzzSparks.mp3");
            var clipBreaker = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_Breaker_ClunkOff.mp3");
            var clipShutter = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_Shutter_MetalPry.mp3");
            var clipKeyBeep = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_Keypad_KeyBeep.mp3");
            var clipKeyUnlock = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_Keypad_BeepAndUnlock.mp3");
            var clipGateMotor = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_ElectricGate_MotorSlide.mp3");
            var clipLeninBreath = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxAct7Dir}/Act7_Lenin_InjuredBreathLoop.mp3");
            var clipDoorOpen = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Door/DoorOpening.wav");
            var clipDoorLocked = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Door/LockedDoor.wav");
            var clipKnock = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Door/DoorKnock.wav") ?? clipDoorLocked;
            var clipMetalCrash = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_MetalSkid_Rollover.mp3") ?? clipDoorLocked;

            // ==================================================================
            // 1. BLOQUEIO DA AVENIDA PRINCIPAL & BECO DE ENTRADA (28 m · X = 8..37, Z = 45.5)
            // ==================================================================
            var blockade = Act7SceneSetup.Group(slumsRoot, "BloqueioAvenidaEBecoEntrada");
            // Obra parada com cavaletes, placas, manilha/entulho, betoneira improvisada e ônibus enguiçado
            Act7PbrFactory.TiledBox(blockade, "BloqueioObra_Mureta", new Vector3(0.0f, 0.58f, 51.0f), new Vector3(16.0f, 1.16f, 0.72f), pal.rawConcrete, 0.5f);
            Act7BakedKit.PlaceChainLinkRow(blockade, "TapumeObraAvenida", new Vector3(-8.0f, 0f, 51.8f), new Vector3(8.0f, 0f, 51.8f), withBarbedWire: false);
            Act7BakedKit.Place(blockade, "CementBags", new Vector3(-3.8f, 0f, 49.4f), 18f, 1.0f);
            Act7BakedKit.Place(blockade, "Wheelbarrow", new Vector3(-1.4f, 0f, 49.2f), 55f, 1.0f);
            Act7BakedKit.Place(blockade, "RubblePile", new Vector3(2.8f, 0f, 49.6f), -25f, 1.05f);
            Act7BakedKit.Place(blockade, "PlankPile", new Vector3(5.4f, 0f, 49.5f), 12f, 1.0f);
            Act7BakedKit.Place(blockade, "Orelhao", new Vector3(8.8f, 0.14f, 41.0f), 90f, 1.0f);
            Act7BakedKit.Place(blockade, "TrashBin", new Vector3(8.8f, 0.14f, 49.6f), 90f, 1.0f);
            Act7BakedKit.Place(blockade, "StreetSign_1", new Vector3(8.6f, 0.14f, 40.2f), 180f, 1.0f);   // na calçada, fora do muro
            if (busPrefab != null)
            {
                var stalledBus = Act7SceneSetup.PlacePrefabGrounded(blockade, busPrefab, new Vector3(-1.5f, 0f, 55.2f), 84f, 1.0f, 0f);
                if (stalledBus != null) audit.Add(stalledBus);
            }
            var workBeacon = MakePointLight(blockade, "LuzObraAmbar", new Vector3(5.5f, 2.3f, 49.0f), new Color(1.0f, 0.56f, 0.12f), 16f, 12f, LightShadows.None);
            workBeacon.gameObject.AddComponent<FlickeringLight>();

            // Rampa da calçada leste + Piso PBR molhado do Beco da Entrada (28 m)
            Act7PbrFactory.TiledBox(slumsNav, "RampaEntradaBeco", new Vector3(8.5f, 0.04f, 45.5f), new Vector3(1.6f, 0.14f, 6.8f), pal.rawConcrete, 0.5f);
            MakeFloorSlab(slumsNav, "Piso_BecoEntrada", new Vector3(22.65f, 0f, 45.5f), new Vector3(29.0f, 0.20f, 7.0f), pal.alleyPavers, 0.45f);

            Act7PbrFactory.DetailedWall(blockade, "MuroBecoEntrada_Sul", new Vector3(8.4f, 0f, 42.0f), new Vector3(37.0f, 0f, 42.0f), 3.3f, 0.42f, pal.brick, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(blockade, "MuroBecoEntrada_Norte", new Vector3(8.4f, 0f, 49.0f), new Vector3(30.0f, 0f, 49.0f), 3.3f, 0.42f, pal.ochrePlaster, pal.rawConcrete, pal.grimeOverlay);
            // Sobrados e casas brasileiras reais (Cycles PBR 2K!) emoldurando o Beco da Entrada!
            Act7BakedKit.Place(blockade, "PeriferiaSobrado_A", new Vector3(14.5f, 0f, 38.2f), 0f, 1.0f);
            Act7BakedKit.Place(blockade, "PeriferiaCasa_C", new Vector3(23.5f, 0f, 38.0f), 0f, 1.0f);
            Act7BakedKit.Place(blockade, "PeriferiaSobrado_B", new Vector3(32.5f, 0f, 37.8f), 0f, 1.0f);
            Act7BakedKit.Place(blockade, "PeriferiaSobrado_B", new Vector3(14.5f, 0f, 52.8f), 180f, 1.0f);
            Act7BakedKit.Place(blockade, "PeriferiaCasa_C", new Vector3(23.2f, 0f, 52.8f), 180f, 1.0f);

            // Detalhes urbanos autênticos ao longo do beco (bocas de lobo, lixeiras, lambe-lambe, pichação, arandela, postes)
            Act7BakedKit.Place(blockade, "PosterWall", new Vector3(13.5f, 0f, 42.25f), 0f, 1.0f, collider: false);
            Act7BakedKit.Place(blockade, "GraffitiTag_A", new Vector3(21.5f, 0.8f, 48.74f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(blockade, "MeterBox", new Vector3(17.5f, 1.15f, 48.74f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(blockade, "PorchLamp", new Vector3(19.0f, 2.75f, 48.74f), 180f, 1.0f, collider: false);
            MakePointLight(blockade, "LuzArandelaBeco", new Vector3(19.0f, 2.70f, 47.4f), new Color(1.0f, 0.74f, 0.40f), 16f, 11f, LightShadows.None);
            Act7BakedKit.Place(blockade, "DrainGrate", new Vector3(16.0f, 0.01f, 42.65f), 0f, 1.0f, collider: false);
            Act7BakedKit.Place(blockade, "Manhole", new Vector3(25.5f, 0.01f, 45.5f), 0f, 1.0f, collider: false);
            Act7BakedKit.Place(blockade, "TrashShelter", new Vector3(27.0f, 0f, 42.65f), 0f, 1.0f);
            Act7BakedKit.Place(blockade, "WheelieBin", new Vector3(11.8f, 0f, 48.2f), 160f, 1.0f);
            Act7BakedKit.Place(blockade, "TrashBags", new Vector3(28.2f, 0f, 42.8f), 30f, 1.0f, collider: false);
            Act7BakedKit.Place(blockade, "StreetLamp", new Vector3(35.6f, 0f, 44.3f), -90f, 1.0f);   // fora do muro (o braço cruzava a parede)
            MakePointLight(blockade, "LuzEsquinaViela", new Vector3(34.5f, 5.4f, 44.5f), new Color(0.95f, 0.80f, 0.54f), 20f, 14f, LightShadows.None);

            PlacePuddle(blockade, new Vector3(16.5f, 0.018f, 45.2f), 3.4f, 2.6f, 14f, pal.rainPuddle);
            PlacePuddle(blockade, new Vector3(27.5f, 0.018f, 46.0f), 4.0f, 2.8f, -18f, pal.rainPuddle);
            Act7PbrFactory.OverheadCable(blockade, "CaboBeco_1", new Vector3(9.0f, 5.6f, 42.5f), new Vector3(36.0f, 6.2f, 43.2f), 0.75f, pal.wireCable);
            Act7PbrFactory.OverheadCable(blockade, "CaboBeco_2", new Vector3(9.0f, 5.2f, 48.4f), new Vector3(36.0f, 5.8f, 43.6f), 0.95f, pal.wireCable);
            PlaceOptionalProp(blockade, burnBarrelA, new Vector3(35.6f, 0f, 43.6f), 15f, 1.0f, 0f, audit);
            MakePointLight(blockade, "LuzLataoCurva", new Vector3(35.6f, 1.5f, 43.6f), new Color(1.0f, 0.46f, 0.14f), 12f, 7.5f, LightShadows.None);
            PlaceOptionalProp(blockade, grassA, new Vector3(19.5f, 0f, 42.4f), 12f, 0.9f, 0f, audit);

            // Rastro de sangue da camionete em chamas até a curva da Viela Alagada
            Vector3[] leadBlood =
            {
                new Vector3(-1.0f, 0.024f, 26.5f),
                new Vector3( 1.2f, 0.024f, 32.5f),
                new Vector3( 3.8f, 0.024f, 39.2f),
                new Vector3( 6.8f, 0.024f, 44.8f),
                new Vector3(12.2f, 0.024f, 45.6f),
                new Vector3(19.5f, 0.024f, 45.3f),
                new Vector3(27.8f, 0.024f, 45.9f),
                new Vector3(33.2f, 0.024f, 49.8f),
            };
            for (int i = 0; i < leadBlood.Length; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Object.DestroyImmediate(q.GetComponent<Collider>());
                q.name = "RastroSangueViela_" + i;
                q.transform.SetParent(blockade, false);
                q.transform.position = leadBlood[i];
                q.transform.rotation = Quaternion.Euler(90f, 28f + i * 13f, 0f);
                q.transform.localScale = new Vector3(0.85f, 1.35f, 1f);
                q.GetComponent<Renderer>().sharedMaterial = pal.bloodTrail;
            }

            // ==================================================================
            // 2. ZONA 1 — VIELA ALAGADA & OFICINA DO ZÉ (Z = 49..106 · 57 m)
            // ==================================================================
            var zone1 = Act7SceneSetup.Group(slumsRoot, "Zona1_VielaAlagada");
            MakeFloorSlab(slumsNav, "Piso_VielaAlagada", new Vector3(33.5f, 0f, 77.5f), new Vector3(7.2f, 0.20f, 57.4f), pal.alleyPavers, 0.45f);
            MakeFloorSlab(slumsNav, "Piso_OficinaDisjuntor", new Vector3(25.75f, 0f, 65.5f), new Vector3(8.9f, 0.20f, 11.4f), pal.rawConcrete, 0.50f);

            // Muros PBR da viela + Sobrados e casas brasileiras Cycles PBR dos dois lados!
            Act7PbrFactory.DetailedWall(zone1, "MuroViela_Leste", new Vector3(37.0f, 0f, 42.0f), new Vector3(37.0f, 0f, 106.0f), 3.4f, 0.42f, pal.ochrePlaster, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone1, "MuroViela_OesteSul", new Vector3(30.0f, 0f, 49.0f), new Vector3(30.0f, 0f, 60.0f), 3.4f, 0.42f, pal.brick, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone1, "MuroViela_OesteNorte", new Vector3(30.0f, 0f, 71.0f), new Vector3(30.0f, 0f, 106.0f), 3.4f, 0.42f, pal.taipaPlaster, pal.rawConcrete, pal.grimeOverlay);

            // Casas reais de periferia (Cycles PBR) margeando toda a extensão de 57 m da Viela!
            Act7BakedKit.Place(zone1, "PeriferiaSobrado_A", new Vector3(41.2f, 0f, 54.0f), -90f, 1.0f);
            Act7BakedKit.Place(zone1, "PeriferiaCasa_C", new Vector3(41.0f, 0f, 64.5f), -90f, 1.0f);
            Act7BakedKit.Place(zone1, "PeriferiaSobrado_B", new Vector3(41.4f, 0f, 75.5f), -90f, 1.0f);
            Act7BakedKit.Place(zone1, "PeriferiaSobrado_A", new Vector3(41.2f, 0f, 88.0f), -90f, 1.02f);
            Act7BakedKit.Place(zone1, "PeriferiaCasa_C", new Vector3(41.0f, 0f, 99.5f), -90f, 1.0f);

            Act7BakedKit.Place(zone1, "PeriferiaSobrado_A", new Vector3(25.6f, 0f, 78.5f), 90f, 1.0f);
            Act7BakedKit.Place(zone1, "PeriferiaCasa_C", new Vector3(25.8f, 0f, 89.5f), 90f, 1.0f);
            Act7BakedKit.Place(zone1, "PeriferiaSobrado_B", new Vector3(25.5f, 0f, 100.5f), 90f, 1.0f);

            // Detalhes de viela brasileira: calhas, pichações, medidores, bocas de lobo, lixo, entulho e pneus
            Act7BakedKit.Place(zone1, "GraffitiTag_B", new Vector3(36.74f, 0.85f, 56.5f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "PosterWall", new Vector3(36.74f, 0f, 68.5f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "MeterBox", new Vector3(30.26f, 1.25f, 55.5f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "DrainGrate", new Vector3(36.3f, 0.01f, 74.0f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "DrainGrate", new Vector3(30.7f, 0.01f, 92.5f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "OldTire", new Vector3(36.1f, 0f, 52.5f), 25f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "TrashBags", new Vector3(36.1f, 0f, 59.5f), -18f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "Rubble", new Vector3(30.8f, 0f, 95.5f), 40f, 1.0f, collider: false);
            Act7BakedKit.Place(zone1, "WheelieBin", new Vector3(36.0f, 0f, 99.0f), -110f, 1.0f);
            Act7BakedKit.Place(zone1, "PorchLamp", new Vector3(36.74f, 2.95f, 56.0f), -90f, 1.0f, collider: false);
            MakePointLight(zone1, "LuzArandelaVielaSul", new Vector3(35.2f, 2.85f, 56.0f), new Color(1.0f, 0.72f, 0.36f), 16f, 12f, LightShadows.None);
            Act7BakedKit.Place(zone1, "PorchLamp", new Vector3(30.26f, 2.95f, 96.5f), 90f, 1.0f, collider: false);
            MakePointLight(zone1, "LuzArandelaVielaNorte", new Vector3(31.8f, 2.85f, 96.5f), new Color(0.66f, 0.80f, 1.0f), 15f, 10.5f, LightShadows.None);

            // Oficina do Zé (X: 21.5..30.0, Z: 60.0..71.0) — construção realista com caibros aparentes, janela gradeada Cycles PBR,
            // porta almofadada Cycles PBR, placa esmaltada Cycles PBR, gerador diesel, caixa de ferramentas e quadro real!
            var shack = Act7SceneSetup.Group(zone1, "OficinaDisjuntor");
            Act7PbrFactory.DetailedWall(shack, "Oficina_Oeste", new Vector3(21.5f, 0f, 60.0f), new Vector3(21.5f, 0f, 71.0f), 3.4f, 0.40f, pal.rawConcrete, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(shack, "Oficina_Sul", new Vector3(21.5f, 0f, 60.0f), new Vector3(30.0f, 0f, 60.0f), 3.4f, 0.40f, pal.brick, pal.rawConcrete);
            // vão da porta EXATO do batente (1,0 x 2,1 m, centrado em z 62,75): sem fresta em volta do caixilho
            Act7PbrFactory.TiledBox(shack, "Oficina_LesteS", new Vector3(30.0f, 1.7f, 61.125f), new Vector3(0.40f, 3.4f, 2.25f), pal.brick, 0.45f);
            Act7PbrFactory.TiledBox(shack, "Oficina_LesteN", new Vector3(30.0f, 1.7f, 67.125f), new Vector3(0.40f, 3.4f, 7.75f), pal.brick, 0.45f);
            Act7PbrFactory.TiledBox(shack, "Oficina_VergaPorta", new Vector3(30.0f, 2.75f, 62.75f), new Vector3(0.40f, 1.3f, 1.0f), pal.rawConcrete, 0.5f);
            // Parede Norte com vão aberto real + caixilho WindowFrameL assado em Cycles olhando diretamente para a poça!
            Act7PbrFactory.TiledBox(shack, "Oficina_NorteO", new Vector3(23.5f, 1.7f, 71.0f), new Vector3(4.0f, 3.4f, 0.40f), pal.taipaPlaster, 0.45f);
            Act7PbrFactory.TiledBox(shack, "Oficina_NorteL", new Vector3(28.5f, 1.7f, 71.0f), new Vector3(3.0f, 3.4f, 0.40f), pal.taipaPlaster, 0.45f);
            Act7PbrFactory.TiledBox(shack, "Oficina_Peitoril", new Vector3(26.25f, 0.55f, 71.0f), new Vector3(1.5f, 1.1f, 0.40f), pal.rawConcrete, 0.5f);
            Act7PbrFactory.TiledBox(shack, "Oficina_VergaJan", new Vector3(26.25f, 2.80f, 71.0f), new Vector3(1.5f, 1.2f, 0.40f), pal.rawConcrete, 0.5f);
            Act7BakedKit.Place(shack, "WindowFrameL", new Vector3(26.25f, 1.10f, 71.18f), 0f, 1.0f, collider: false);
            var shackRoof = Act7PbrFactory.TiledBox(shack, "Oficina_TelhadoZinco", new Vector3(25.75f, 3.52f, 65.5f), new Vector3(9.4f, 0.16f, 11.8f), pal.corrugatedTin, 0.55f);
            shackRoof.transform.rotation = Quaternion.Euler(0f, 0f, -3.5f);
            // Letreiro esmaltado Cycles PBR + arandela sobre a entrada da oficina + alpendre de proteção
            Act7BakedKit.Place(shack, "Act7_OficinaSign", new Vector3(30.22f, 2.95f, 66.2f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(shack, "PorchLamp", new Vector3(30.22f, 2.65f, 62.80f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(shack, "WaterTankStand", new Vector3(23.2f, 3.55f, 61.5f), 0f, 0.72f, collider: false);
            Act7BakedKit.Place(shack, "ACUnit", new Vector3(30.22f, 2.20f, 69.2f), 90f, 1.0f, collider: false);

            // Porta real Cycles PBR (DoorFrame + DoorLeaf articulada, NavMeshModifier ignoreFromBuild!)
            CreateBakedDoor(shack, "PortaOficina", new Vector3(30.0f, 0f, 62.75f), 90f, openAngle: 92f, startOpen: true, locked: false,
                useSteelDoor: false, clipDoorOpen, clipDoorLocked, scale: 1.0f, fitWallCenter: true);

            // Interior rico da oficina (Gerador diesel real, caixa de ferramentas, carretel de cabo, tambores, pneus, filtro de barro!)
            Act7PbrFactory.TiledBox(shack, "BancadaOficina", new Vector3(23.3f, 0.45f, 69.5f), new Vector3(2.8f, 0.90f, 0.85f), pal.woodPlanks, 0.65f);
            Act7BakedKit.Place(shack, "ToolBox", new Vector3(22.9f, 0.90f, 69.4f), 22f, 1.0f, collider: false);
            Act7BakedKit.Place(shack, "WaterFilter", new Vector3(28.5f, 0f, 69.4f), -135f, 1.0f);
            Act7BakedKit.Place(shack, "Generator", new Vector3(24.0f, 0f, 61.6f), 16f, 1.0f);
            Act7BakedKit.Place(shack, "DrumCluster", new Vector3(27.8f, 0f, 61.5f), 32f, 0.85f);
            Act7BakedKit.Place(shack, "CableReel", new Vector3(22.9f, 0f, 68.0f), 45f, 0.85f);
            Act7BakedKit.Place(shack, "TireStack", new Vector3(28.4f, 0f, 67.2f), 0f, 0.85f);
            Act7BakedKit.Place(shack, "SignHighVoltage", new Vector3(21.74f, 2.05f, 63.4f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(shack, "ExtinguisherBox", new Vector3(21.74f, 1.15f, 67.6f), 90f, 1.0f, collider: false);

            Light shackLight = MakePointLight(shack, "LuzInternaOficina", new Vector3(25.2f, 2.95f, 65.5f), new Color(1.0f, 0.84f, 0.56f), 14f, 19f, LightShadows.None);
            MakePointLight(shack, "LuzAuxQuadro", new Vector3(22.9f, 2.15f, 65.5f), new Color(0.95f, 0.88f, 0.72f), 6.5f, 7.5f, LightShadows.None);
            var bulbMat = Act7SceneSetup.MakeMat("Act7ShackBulb", new Color(1f, 0.9f, 0.65f), 0.2f, new Color(2.4f, 1.9f, 1.2f));
            var shackBulb = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(shackBulb.GetComponent<Collider>());
            shackBulb.name = "LampadaOficina";
            shackBulb.transform.SetParent(shack, false);
            shackBulb.transform.position = new Vector3(25.2f, 3.12f, 65.5f);
            shackBulb.transform.localScale = Vector3.one * 0.16f;
            shackBulb.GetComponent<Renderer>().sharedMaterial = bulbMat;
            Light extSignLight = MakePointLight(shack, "LuzPlacaOficina", new Vector3(31.4f, 2.95f, 65.0f), new Color(1.0f, 0.80f, 0.50f), 16.0f, 16.0f, LightShadows.None);

            // Poste torto de madeira REAL Cycles PBR (WoodPowerPole + PoleTransformer) da Viela Alagada (CIRC. 2!)
            var alleyPole = Act7SceneSetup.Group(zone1, "PosteVielaAlagada");
            var woodPole = Act7BakedKit.Place(alleyPole, "WoodPowerPole", new Vector3(36.35f, 0f, 81.5f), -90f, 0.72f, collider: true, customName: "PosteMadeiraViela");
            if (woodPole != null) woodPole.transform.rotation = Quaternion.Euler(3f, -90f, 7f);
            Act7BakedKit.Place(alleyPole, "PoleTransformer", new Vector3(35.85f, 4.6f, 81.5f), -90f, 0.85f, collider: false);
            var alleyLampObj = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(alleyLampObj.GetComponent<Collider>());
            alleyLampObj.name = "LuminariaViela";
            alleyLampObj.transform.SetParent(alleyPole, false);
            alleyLampObj.transform.position = new Vector3(34.6f, 5.25f, 81.5f);
            alleyLampObj.transform.localScale = new Vector3(0.28f, 0.14f, 0.36f);
            alleyLampObj.GetComponent<Renderer>().sharedMaterial = bulbMat;
            // 2026-12-09: braço de ferro do poste até a luminária (antes ela flutuava 1,7 m ao lado do poste)
            Act7PbrFactory.TiledBox(alleyPole, "BracoLuminariaViela", new Vector3(35.40f, 5.33f, 81.5f), new Vector3(1.70f, 0.06f, 0.06f), pal.wireCable, 1f, collider: false);
            Light alleyStreetLight = MakeDownSpotLight(alleyPole, "LuzPosteViela", new Vector3(34.6f, 5.10f, 81.5f), new Color(0.70f, 0.84f, 1.0f), 22f, 46f, 124f, LightShadows.Soft);
            Act7PbrFactory.OverheadCable(alleyPole, "CaboViela_1", new Vector3(36.2f, 6.4f, 43.0f), new Vector3(35.9f, 5.8f, 81.5f), 1.35f, pal.wireCable);
            Act7PbrFactory.OverheadCable(alleyPole, "CaboViela_2", new Vector3(35.9f, 5.8f, 81.5f), new Vector3(36.5f, 5.2f, 105.5f), 1.15f, pal.wireCable);

            // Poça alagada profunda (18 m de extensão!) + Cabo Energizado (Act7LiveWireHazard)
            var floodArea = Act7SceneSetup.Group(zone1, "PocaAlagadaEnergizada");
            Act7PbrFactory.TiledBox(floodArea, "SuperficieAguaViela", new Vector3(33.5f, 0.025f, 83.0f), new Vector3(6.6f, 0.02f, 18.0f), pal.waterSurface, 0.25f, collider: false);

            var waterZoneGo = new GameObject("WaterZone_Viela");
            waterZoneGo.transform.SetParent(floodArea, false);
            waterZoneGo.transform.position = new Vector3(33.5f, 0.9f, 83.0f);
            var wzCol = waterZoneGo.AddComponent<BoxCollider>();
            wzCol.isTrigger = true;
            wzCol.size = new Vector3(6.6f, 1.8f, 17.6f);
            var wz = waterZoneGo.AddComponent<WaterZone>();
            var wzSo = new SerializedObject(wz);
            wzSo.FindProperty("speedFactor").floatValue = 0.62f;
            wzSo.FindProperty("noiseFactor").floatValue = 2.0f;
            wzSo.FindProperty("surfaceY").floatValue = 0.035f;
            wzSo.FindProperty("splashMaterial").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            wzSo.ApplyModifiedPropertiesWithoutUndo();

            // 2026-12-10: MESMA água do Ato 5 (porão do navio) — shader TheDelivery/ShipWater com anéis analíticos, anéis
            // nos passos da Clear (WaterZone → WaterRipples.SetWader/Add), gotículas que espirram e passos de vadear
            // (ShipWadeStep_01..06). A chuva também abre anéis pequenos (Act7RainRipples).
            {
                var waterGo = floodArea.Find("SuperficieAguaViela");
                var wsh = Shader.Find("TheDelivery/ShipWater");
                if (waterGo != null && wsh != null)
                {
                    const string wPath = "Assets/_Project/Materials/Act7/Act7_FloodWaterRipples.mat";
                    var wMat = AssetDatabase.LoadAssetAtPath<Material>(wPath);
                    if (wMat == null) { wMat = new Material(wsh); AssetDatabase.CreateAsset(wMat, wPath); }
                    wMat.shader = wsh;
                    wMat.SetColor("_BaseColor", new Color(0.06f, 0.07f, 0.065f));   // água barrenta de enchente, quase preta
                    wMat.SetFloat("_Smoothness", 0.94f);
                    wMat.SetFloat("_WaveStrength", 0.7f);
                    wMat.SetFloat("_RippleSpeed", 0.45f);
                    wMat.SetFloat("_RippleLife", 2.8f);
                    wMat.SetFloat("_RippleStrength", 1.6f);   // anéis mais marcados: a poça só tem a luz do isqueiro depois do corte
                    EditorUtility.SetDirty(wMat);
                    var wr = waterGo.GetComponent<Renderer>();
                    wr.sharedMaterial = wMat;
                    wr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (waterGo.GetComponent<WaterRipples>() == null) waterGo.gameObject.AddComponent<WaterRipples>();
                    if (waterGo.GetComponent<Act7RainRipples>() == null) waterGo.gameObject.AddComponent<Act7RainRipples>();
                }
                var wade = Enumerable.Range(1, 6)
                    .Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/SoundEffects/ShipWadeStep_{i:00}.wav"))
                    .Where(c => c != null).ToArray();
                var wzSo2 = new SerializedObject(wz);
                var arr = wzSo2.FindProperty("wadeSteps"); arr.arraySize = wade.Length;
                for (int i = 0; i < wade.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = wade[i];
                var dripMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Ship/Ship_Drip.mat");
                if (dripMat != null) wzSo2.FindProperty("splashMaterial").objectReferenceValue = dripMat;
                wzSo2.ApplyModifiedPropertiesWithoutUndo();
            }

            Act7LiveWireHazard liveWire = BuildLiveWireHazard(floodArea, new Vector3(35.5f, 5.20f, 81.5f), new Vector3(33.5f, 0.06f, 82.8f), clipLiveWire);

            // Quadro de 3 Disjuntores REAL Cycles PBR 2K (Act7_BreakerPanel + 3 Act7_BreakerLever)
            rig.breakerPanel = BuildBreakerPanel(shack, new Vector3(21.74f, 1.05f, 65.5f), liveWire, shackLight, shackBulb.GetComponent<Renderer>(),
                alleyStreetLight, alleyLampObj.GetComponent<Renderer>(), extSignLight, clipBreaker, clipMetalCrash);

            PlaceOptionalProp(zone1, shrubA, new Vector3(30.8f, 0f, 97.5f), 12f, 0.95f, 0f, audit);
            PlaceOptionalProp(zone1, fernPrefab, new Vector3(36.1f, 0f, 102.5f), 42f, 0.90f, 0f, audit);

            rig.alleyEntryTrigger = MakeZoneTrigger(triggersGroup, "Trigger_Zone1_Viela", "zone1-alley", new Vector3(12.5f, 1.5f, 45.5f), new Vector3(3.0f, 3.0f, 6.8f));
            rig.alleySpawnPoint = MakeSpawnPoint(spawnsGroup, "Spawn_Zone1_Viela", new Vector3(10.5f, 0.02f, 45.5f), 90f);

            // ==================================================================
            // 2B. TRANSIÇÃO 1 → 2 — TRAVESSA ESCURA (Z = 106..148 · 42 m NO BREU!)
            // ==================================================================
            var trans12 = Act7SceneSetup.Group(slumsRoot, "Transicao12_TravessaEscura");
            MakeFloorSlab(slumsNav, "Piso_TravessaA", new Vector3(33.5f, 0f, 116.5f), new Vector3(7.2f, 0.20f, 21.4f), pal.alleyPavers, 0.45f);
            MakeFloorSlab(slumsNav, "Piso_TravessaJog", new Vector3(31.0f, 0f, 126.5f), new Vector3(12.2f, 0.20f, 7.2f), pal.alleyPavers, 0.45f);
            MakeFloorSlab(slumsNav, "Piso_TravessaB", new Vector3(28.5f, 0f, 139.0f), new Vector3(7.2f, 0.20f, 20.4f), pal.alleyPavers, 0.45f);

            Act7PbrFactory.DetailedWall(trans12, "Travessa_LesteA", new Vector3(37.0f, 0f, 106.0f), new Vector3(37.0f, 0f, 130.0f), 3.4f, 0.42f, pal.brick, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(trans12, "Travessa_JogN", new Vector3(32.0f, 0f, 130.0f), new Vector3(37.0f, 0f, 130.0f), 3.4f, 0.42f, pal.brick, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(trans12, "Travessa_LesteB", new Vector3(32.0f, 0f, 130.0f), new Vector3(32.0f, 0f, 148.0f), 3.4f, 0.42f, pal.ochrePlaster, pal.rawConcrete, pal.grimeOverlay);

            Act7PbrFactory.DetailedWall(trans12, "Travessa_OesteA", new Vector3(30.0f, 0f, 106.0f), new Vector3(30.0f, 0f, 123.0f), 3.4f, 0.42f, pal.whitewash, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(trans12, "Travessa_JogS", new Vector3(25.0f, 0f, 123.0f), new Vector3(30.0f, 0f, 123.0f), 3.4f, 0.42f, pal.whitewash, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(trans12, "Travessa_OesteB", new Vector3(25.0f, 0f, 123.0f), new Vector3(25.0f, 0f, 148.0f), 3.4f, 0.42f, pal.taipaPlaster, pal.rawConcrete, pal.grimeOverlay);

            // Sobrados e casas brasileiras Cycles PBR comprimindo a Travessa Escura!
            Act7BakedKit.Place(trans12, "PeriferiaSobrado_B", new Vector3(41.4f, 0f, 114.0f), -90f, 1.0f);
            Act7BakedKit.Place(trans12, "PeriferiaCasa_C", new Vector3(41.0f, 0f, 124.5f), -90f, 1.0f);
            Act7BakedKit.Place(trans12, "PeriferiaSobrado_A", new Vector3(36.2f, 0f, 138.0f), -90f, 1.0f);
            Act7BakedKit.Place(trans12, "PeriferiaCasa_C", new Vector3(25.8f, 0f, 113.5f), 90f, 1.0f);
            Act7BakedKit.Place(trans12, "PeriferiaSobrado_A", new Vector3(20.6f, 0f, 130.5f), 90f, 1.0f);
            Act7BakedKit.Place(trans12, "PeriferiaSobrado_B", new Vector3(20.6f, 0f, 141.5f), 90f, 1.0f);

            // Storytelling de periferia na travessa: varal, botijões de gás, bicicleta, carrinho de mão, colchão, arandela piscante!
            Act7BakedKit.Place(trans12, "GasCage", new Vector3(36.1f, 0f, 112.0f), -90f, 1.0f);
            Act7BakedKit.Place(trans12, "Bicycle", new Vector3(30.9f, 0f, 118.0f), 82f, 1.0f);
            Act7BakedKit.Place(trans12, "Clothesline", new Vector3(33.5f, 0f, 121.0f), 0f, 1.0f, collider: false);
            Act7BakedKit.Place(trans12, "Wheelbarrow", new Vector3(35.8f, 0f, 127.8f), -145f, 1.0f);
            Act7BakedKit.Place(trans12, "CementBags", new Vector3(35.6f, 0f, 126.2f), 15f, 1.0f);
            Act7BakedKit.Place(trans12, "WheelieBin", new Vector3(25.9f, 0f, 131.5f), 75f, 1.0f);
            Act7BakedKit.Place(trans12, "DrainGrate", new Vector3(28.5f, 0.01f, 136.0f), 0f, 1.0f, collider: false);
            Act7BakedKit.Place(trans12, "GraffitiTag_A", new Vector3(31.74f, 0.9f, 141.0f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(trans12, "PorchLamp", new Vector3(25.24f, 2.85f, 134.0f), 90f, 1.0f, collider: false);
            var sconce = MakePointLight(trans12, "LuzPiscanteTravessa", new Vector3(26.2f, 2.85f, 134.0f), new Color(0.72f, 0.88f, 1.0f), 14.5f, 11.5f, LightShadows.None);
            sconce.gameObject.AddComponent<FlickeringLight>();

            Act7PbrFactory.OverheadCable(trans12, "CaboTrav_1", new Vector3(30.2f, 5.2f, 108f), new Vector3(36.8f, 5.0f, 124f), 0.85f, pal.wireCable);
            Act7PbrFactory.OverheadCable(trans12, "CaboTrav_2", new Vector3(25.2f, 5.0f, 127f), new Vector3(31.8f, 4.9f, 146f), 0.70f, pal.wireCable);
            PlacePuddle(trans12, new Vector3(33.2f, 0.018f, 115.0f), 3.4f, 4.5f, 6f, pal.rainPuddle);
            PlacePuddle(trans12, new Vector3(28.6f, 0.018f, 137.5f), 3.2f, 4.2f, -12f, pal.rainPuddle);
            PlaceOptionalProp(trans12, mattressModel, new Vector3(35.8f, 0f, 118.5f), 18f, 0.95f, 0f, audit);
            PlaceOptionalProp(trans12, plasticBag, new Vector3(31.1f, 0f, 140.0f), 32f, 1.0f, 0f, audit);
            PlaceOptionalProp(trans12, shrubB, new Vector3(25.9f, 0f, 144.2f), 55f, 0.85f, 0f, audit);

            // ==================================================================
            // 3. ZONA 2 — CORTIÇO BRASILEIRO DENSO & BAR FECHADO (60×66 m · Z = 148..214)
            // ==================================================================
            var zone2 = Act7SceneSetup.Group(slumsRoot, "Zona2_CorticoBar");
            MakeFloorSlab(slumsNav, "Piso_CorticoPatio", new Vector3(50.0f, 0f, 181.0f), new Vector3(60.6f, 0.20f, 66.6f), pal.alleyPavers, 0.42f);
            MakeFloorSlab(slumsNav, "Piso_BarInterior", new Vector3(50.0f, 0f, 219.5f), new Vector3(14.4f, 0.20f, 11.4f), pal.barFloorTile, 0.65f);

            // Muros perimetrais PBR (abertura sul em X = 25..32 para a Travessa Escura!)
            Act7PbrFactory.DetailedWall(zone2, "Cortico_SulO", new Vector3(20.0f, 0f, 148.0f), new Vector3(25.0f, 0f, 148.0f), 3.8f, 0.46f, pal.brick, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(zone2, "Cortico_SulL", new Vector3(32.0f, 0f, 148.0f), new Vector3(80.0f, 0f, 148.0f), 3.8f, 0.46f, pal.ochrePlaster, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone2, "Cortico_Oeste", new Vector3(20.0f, 0f, 148.0f), new Vector3(20.0f, 0f, 214.0f), 4.0f, 0.46f, pal.brick, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone2, "Cortico_Leste", new Vector3(80.0f, 0f, 148.0f), new Vector3(80.0f, 0f, 214.0f), 4.0f, 0.46f, pal.taipaPlaster, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone2, "Cortico_NorteO", new Vector3(20.0f, 0f, 214.0f), new Vector3(43.0f, 0f, 214.0f), 4.0f, 0.46f, pal.whitewash, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone2, "Cortico_NorteL", new Vector3(57.0f, 0f, 214.0f), new Vector3(80.0f, 0f, 214.0f), 4.0f, 0.46f, pal.ochrePlaster, pal.rawConcrete, pal.grimeOverlay);

            // SOBRADOS E CASAS BRASILEIRAS REAIS (Cycles PBR 2K!) envolvendo todo o quarteirão do Cortiço!
            Act7BakedKit.Place(zone2, "PeriferiaSobrado_A", new Vector3(15.6f, 0f, 158.0f), 90f, 1.05f);
            Act7BakedKit.Place(zone2, "PeriferiaSobrado_B", new Vector3(15.4f, 0f, 174.0f), 90f, 1.05f);
            Act7BakedKit.Place(zone2, "PeriferiaCasa_C", new Vector3(15.8f, 0f, 190.0f), 90f, 1.05f);
            Act7BakedKit.Place(zone2, "PeriferiaSobrado_A", new Vector3(15.6f, 0f, 205.5f), 90f, 1.05f);

            Act7BakedKit.Place(zone2, "PeriferiaSobrado_B", new Vector3(84.4f, 0f, 158.0f), -90f, 1.05f);
            Act7BakedKit.Place(zone2, "PeriferiaSobrado_A", new Vector3(84.2f, 0f, 175.0f), -90f, 1.05f);
            Act7BakedKit.Place(zone2, "PeriferiaCasa_C", new Vector3(84.0f, 0f, 191.0f), -90f, 1.05f);
            Act7BakedKit.Place(zone2, "PeriferiaSobrado_B", new Vector3(84.4f, 0f, 206.0f), -90f, 1.05f);

            Act7BakedKit.Place(zone2, "PeriferiaSobrado_A", new Vector3(44.0f, 0f, 143.8f), 0f, 1.0f);
            Act7BakedKit.Place(zone2, "PeriferiaCasa_C", new Vector3(58.0f, 0f, 143.8f), 0f, 1.0f);
            Act7BakedKit.Place(zone2, "PeriferiaSobrado_B", new Vector3(71.5f, 0f, 143.8f), 0f, 1.0f);

            // Comércio fechado de periferia encostado nos muros internos (elimina paredes lisas vazias!)
            Act7BakedKit.Place(zone2, "Shop_Mercadinho", new Vector3(31.5f, 0f, 213.7f), 180f, 1.05f);
            Act7BakedKit.Place(zone2, "Shutter", new Vector3(37.5f, 0f, 213.7f), 180f, 1.05f);
            Act7BakedKit.Place(zone2, "Shop_Chaveiro", new Vector3(64.5f, 0f, 213.7f), 180f, 1.05f);
            Act7BakedKit.Place(zone2, "Shutter", new Vector3(72.5f, 0f, 213.7f), 180f, 1.05f);
            Act7BakedKit.Place(zone2, "PosterWall", new Vector3(20.26f, 0f, 172.0f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone2, "GraffitiTag_A", new Vector3(20.26f, 0.8f, 189.0f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(zone2, "PosterWall", new Vector3(79.74f, 0f, 187.5f), -90f, 1.0f, collider: false);

            // QUARTEIRÃO CENTRAL RICO DO CORTIÇO (quebra o vazio do pátio em ruelas orgânicas de stealth!)
            // Sobrado 2 andares + Casa popular com alpendre + Torre de Caixa d'Água 15.000 L + Varais + Tanque + Rede + Mesas de plástico!
            var island = Act7SceneSetup.Group(zone2, "IlhaCentralCortico");
            Act7BakedKit.Place(island, "PeriferiaSobrado_A", new Vector3(48.5f, 0f, 183.5f), 180f, 1.0f);
            Act7BakedKit.Place(island, "PeriferiaCasa_C", new Vector3(56.5f, 0f, 179.5f), -90f, 0.96f);
            Act7BakedKit.Place(island, "WaterTower", new Vector3(42.5f, 0f, 186.5f), 15f, 1.0f);
            Act7BakedKit.Place(island, "Clothesline", new Vector3(42.5f, 0f, 175.5f), 18f, 1.0f, collider: false);
            Act7BakedKit.Place(island, "Clothesline", new Vector3(59.0f, 0f, 188.5f), -22f, 1.0f, collider: false);
            Act7BakedKit.Place(island, "LaundrySink", new Vector3(45.2f, 0f, 189.5f), 0f, 1.0f);
            Act7BakedKit.Place(island, "GasCage", new Vector3(53.0f, 0f, 188.5f), 0f, 1.0f);
            Act7BakedKit.Place(island, "DogHouse", new Vector3(39.0f, 0f, 181.0f), -45f, 1.0f);
            Act7BakedKit.Place(island, "TrashShelter", new Vector3(44.5f, 0f, 149.9f), 0f, 1.0f);
            Act7BakedKit.Place(island, "Bicycle", new Vector3(52.5f, 0f, 175.8f), 110f, 1.0f);
            Act7BakedKit.Place(island, "PlasticTable", new Vector3(44.2f, 0f, 209.5f), 0f, 1.0f);
            Act7BakedKit.Place(island, "PlasticChair", new Vector3(43.2f, 0f, 209.5f), 80f, 1.0f);
            Act7BakedKit.Place(island, "PlasticChair", new Vector3(45.2f, 0f, 209.6f), -95f, 1.0f);
            Act7BakedKit.Place(island, "PlasticTable", new Vector3(55.8f, 0f, 209.2f), 12f, 1.0f);
            Act7BakedKit.Place(island, "PlasticChair", new Vector3(56.8f, 0f, 209.0f), -78f, 1.0f);
            Act7BakedKit.Place(island, "Orelhao", new Vector3(41.8f, 0f, 212.2f), 180f, 1.0f);
            Act7BakedKit.Place(island, "DrainGrate", new Vector3(34.75f, 0.01f, 174.0f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(island, "Manhole", new Vector3(50.0f, 0.01f, 202.0f), 0f, 1.0f, collider: false);

            // 2026-12-10: o pátio aberto virou malha de becos (Act7CorticoAlleys): quadras de barracos e vielas de 3–4 m.
            // Vielas: oeste x 20–24 · sul z 148–152 · meio z 167,5–171 · leste x 75,5–80 · centrais x 33–36,5 / x 62–65,5 ·
            // travessas z 186–189,5 (oeste/leste) e z 193–196,5 (quarteirão central) · x 48–51 (sul e norte) · largo do bar z 205–214.
            // Tudo que ficava no meio do pátio foi para dentro de um beco (ou saiu: ponto de ônibus e carro não cabem na viela).
            Act7CorticoAlleys.Build(zone2, pal, log);
            PlaceOptionalProp(island, palletsPrefab, new Vector3(39.2f, 0f, 173.5f), 16f, 1.15f, 0f, audit);
            PlaceOptionalProp(island, burnBarrelB, new Vector3(33.65f, 0f, 161.5f), 0f, 1.0f, 0f, audit);   // encostado na quadra: a viela fica livre
            MakePointLight(island, "LuzLataoCortico", new Vector3(33.9f, 1.60f, 161.5f), new Color(1.0f, 0.48f, 0.16f), 18f, 13.5f, LightShadows.None);
            PlaceOptionalProp(island, burnBarrelA, new Vector3(64.9f, 0f, 193.6f), 22f, 1.0f, 0f, audit);
            MakePointLight(island, "LuzLataoCorticoNE", new Vector3(64.9f, 1.60f, 193.6f), new Color(1.0f, 0.48f, 0.16f), 17f, 11.5f, LightShadows.None);

            PlacePuddle(zone2, new Vector3(34.75f, 0.018f, 176.5f), 2.8f, 5.0f, 4f, pal.rainPuddle);
            PlacePuddle(zone2, new Vector3(49.5f, 0.018f, 201.0f), 2.6f, 4.4f, -6f, pal.rainPuddle);
            PlacePuddle(zone2, new Vector3(63.75f, 0.018f, 169.3f), 3.0f, 3.0f, 24f, pal.rainPuddle);

            // Postes de concreto reais StreetLamp (7 m Cycles PBR) + arandelas cálidas nas fachadas do Cortiço
            PlaceBakedStreetLamp(zone2, new Vector3(40.0f, 0f, 148.75f), 0f, new Color(1.0f, 0.78f, 0.48f), 28f, 32f, LightShadows.Soft);
            PlaceBakedStreetLamp(zone2, new Vector3(62.5f, 0f, 206.0f), -90f, new Color(0.95f, 0.78f, 0.50f), 28f, 30f, LightShadows.Soft);
            PlaceBakedStreetLamp(zone2, new Vector3(79.25f, 0f, 160.0f), -90f, new Color(0.95f, 0.74f, 0.46f), 22f, 15f, LightShadows.None);
            MakePointLight(island, "LuzFachadaSobradoCentral", new Vector3(48.5f, 4.2f, 173.5f), new Color(1.0f, 0.78f, 0.48f), 26f, 15.0f, LightShadows.None);
            // 2026-12-10: as duas luzes dos becos leste/oeste eram pontos soltos a 4 m de altura, sem luminária — agora têm
            // arandela chumbada na parede mais perto (Act7CorticoAlleys.WallLamp). Os 3 fios CaboCort (40 m de poste a
            // poste por cima dos telhados, um terminando no meio do quintal) saíram: a fiação agora sai do topo de cada
            // poste para os suportes de parede dos barracos (Act7CorticoAlleys.Cables).
            if (!Act7CorticoAlleys.WallLamp(zone2, "LuzBecoLesteCortico", new Vector3(77.6f, 2.45f, 184.0f), Vector3.left, new Color(0.66f, 0.80f, 1.0f), 20f, 9f))
                log.AppendLine("AVISO: luz do beco leste sem parede para a arandela");
            if (!Act7CorticoAlleys.WallLamp(zone2, "LuzBecoOesteCortico", new Vector3(22.1f, 2.45f, 192.0f), Vector3.right, new Color(0.70f, 0.80f, 0.96f), 20f, 7.5f))
                log.AppendLine("AVISO: luz do beco oeste sem parede para a arandela");

            // Janela da Moradora — Cycles PBR 2K (Act7_ResidentWindow + Act7_ResidentCurtain)
            BuildResidentWindow(zone2, new Vector3(20.24f, 1.55f, 163.5f), dlgFirst, dlgReminder, dlgHasCrowbar, crowbarItem, clipKnock);

            // Pé-de-Cabra forjado realista (Act7_Crowbar Cycles PBR 2K) lá no fundo do beco leste (~55 m!)
            BuildCrowbarPickup(zone2, new Vector3(75.5f, 0f, 174.5f), crowbarItem);

            // 4 Esconderijos (HideSpots) bem espaçados: casinha real Cycles PBR Outhouse + Carga + Pallets + Carro
            BuildHideSpotOuthouse(zone2, "HideSpot_Z2_Banheiro", new Vector3(21.3f, 0f, 178.0f), 90f, clipDoorOpen, clipDoorLocked);
            BuildHideSpotCrate(zone2, "HideSpot_Z2_Lona", new Vector3(64.6f, 0f, 180.0f), 0f, tarpCargoPrefab, audit);
            BuildHideSpotCrate(zone2, "HideSpot_Z2_PalletsNE", new Vector3(78.6f, 0f, 202.5f), 0f, palletsPrefab, audit);
            BuildHideSpotVehicle(zone2, "HideSpot_Z2_CarroNW", new Vector3(29.0f, 0f, 209.6f), 90f, carWagon, audit);

            // BAR & SINUCA fechado (X: 43..57, Z: 214..225) — boteco real com letreiro Cycles PBR, porta corrugada 24 lâminas,
            // interior detalhado (balcão, geladeira, fliperama, TV, filtro de barro, mesas) e porta de aço SteelDoor atrás!
            var barGroup = Act7SceneSetup.Group(zone2, "BarESinuca");
            Act7PbrFactory.DetailedWall(barGroup, "Bar_Oeste", new Vector3(43.0f, 0f, 214.0f), new Vector3(43.0f, 0f, 225.0f), 4.2f, 0.42f, pal.brick, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(barGroup, "Bar_Leste", new Vector3(57.0f, 0f, 214.0f), new Vector3(57.0f, 0f, 225.0f), 4.2f, 0.42f, pal.brick, pal.rawConcrete);
            Act7PbrFactory.TiledBox(barGroup, "Bar_Teto", new Vector3(50.0f, 4.28f, 219.5f), new Vector3(14.8f, 0.24f, 11.8f), pal.corrugatedTin, 0.5f);
            Act7PbrFactory.TiledBox(barGroup, "Bar_FrenteO", new Vector3(45.5f, 2.1f, 214.05f), new Vector3(5.0f, 4.2f, 0.44f), pal.ochrePlaster, 0.45f);
            Act7PbrFactory.TiledBox(barGroup, "Bar_FrenteL", new Vector3(54.5f, 2.1f, 214.05f), new Vector3(5.0f, 4.2f, 0.44f), pal.ochrePlaster, 0.45f);
            Act7PbrFactory.TiledBox(barGroup, "Bar_FrenteVerga", new Vector3(50.0f, 3.525f, 214.05f), new Vector3(4.0f, 1.35f, 0.44f), pal.rawConcrete, 0.5f);
            // Marquise metálica + letreiro luminoso Cycles PBR 2K montado NA BORDA FRONTAL da marquise (zero recorte!)
            Act7PbrFactory.TiledBox(barGroup, "Bar_MarquiseZinco", new Vector3(50.0f, 3.46f, 212.8f), new Vector3(13.8f, 0.14f, 2.3f), pal.corrugatedTin, 0.65f, collider: false);
            Act7BakedKit.Place(barGroup, "Act7_BarNeonSign", new Vector3(50.0f, 3.98f, 211.72f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(barGroup, "WindowFrameL", new Vector3(45.6f, 1.25f, 213.80f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(barGroup, "WindowFrameL", new Vector3(54.4f, 1.25f, 213.80f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(barGroup, "PorchLamp", new Vector3(47.2f, 2.95f, 213.80f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(barGroup, "PorchLamp", new Vector3(52.8f, 2.95f, 213.80f), 180f, 1.0f, collider: false);
            var barNeonLight = MakePointLight(barGroup, "LuzNeonBar", new Vector3(50.0f, 3.35f, 211.6f), new Color(1.0f, 0.28f, 0.18f), 18f, 14f, LightShadows.None);
            barNeonLight.gameObject.AddComponent<FlickeringLight>();

            // Parede norte do bar com porta dos fundos SteelDoor Cycles PBR (X = 49.2..50.8, Z = 225.0)
            // 2026-12-10: vão EXATO da folha (1,0 × 2,1 m) com o batente (1,14 × 2,19) centrado na parede, escala 1 —
            // antes o vão era 1,6 × 2,2 e o batente em escala 1,15 (2,52 m de altura): sobrava fresta dos lados e o
            // batente atravessava a verga em cima
            Act7PbrFactory.TiledBox(barGroup, "Bar_FundoO", new Vector3(46.25f, 2.1f, 225.0f), new Vector3(6.5f, 4.2f, 0.42f), pal.rawConcrete, 0.45f);
            Act7PbrFactory.TiledBox(barGroup, "Bar_FundoL", new Vector3(53.75f, 2.1f, 225.0f), new Vector3(6.5f, 4.2f, 0.42f), pal.rawConcrete, 0.45f);
            Act7PbrFactory.TiledBox(barGroup, "Bar_FundoVerga", new Vector3(50.0f, 3.15f, 225.0f), new Vector3(1.0f, 2.1f, 0.42f), pal.rawConcrete, 0.5f);
            CreateBakedDoor(barGroup, "PortaFundosBar", new Vector3(50.0f, 0f, 225.0f), 0f, openAngle: 95f, startOpen: false, locked: false,
                useSteelDoor: true, clipDoorOpen, clipDoorLocked, scale: 1.0f, fitWallCenter: true);

            // Interior detalhado do bar
            // 2026-12-10 (v2): balcão, banquetas, sinuca, garrafas etc. vêm do kit de boteco (Act7BarDressing, packs Act7BarFurniture/Act7BarSmall)
            // 2026-12-19: fliperama e geladeira refeitos na Meshy (BB_Arcade/BB_Fridge, caixa = a do prefab antigo); sem eles, os prefabs
            if (!PlaceBarMeshy(barGroup, "BB_Arcade", "Fliperama", new Vector3(56.0f, 0f, 215.7f), -90f, audit))
                PlaceOptionalProp(barGroup, arcadePrefab, new Vector3(56.0f, 0f, 215.7f), -90f, 1.0f, 0f, audit);
            if (!PlaceBarMeshy(barGroup, "BB_Fridge", "Geladeira", new Vector3(44.4f, 0f, 223.2f), 90f, audit))
                PlaceOptionalProp(barGroup, fridgePrefab, new Vector3(44.4f, 0f, 223.2f), 90f, 1.0f, 0f, audit);
            PlaceOptionalProp(barGroup, tvGlowPrefab, new Vector3(55.2f, 1.70f, 222.0f), -125f, 0.90f, 1.70f, audit);
            // 2026-12-18 (noite): no lugar do filtro de barro, o bebedouro de garrafão da delegacia (Meshy, PI_WaterCooler),
            // encostado na parede do fundo (z 224,79) entre a geladeira e a porta do banheiro, de frente para o salão
            if (Act7BakedKit.HasMeshyPart("PI_WaterCooler"))
            {
                var wc = Act7BakedKit.PlaceMeshyPart(barGroup, "PI_WaterCooler", barGroup.InverseTransformPoint(new Vector3(45.9f, 0f, 224.56f)),
                    Quaternion.Inverse(barGroup.rotation) * Quaternion.Euler(0f, 180f, 0f), Vector3.one, "BebedouroBar", batchStatic: true);
                wc.AddComponent<BoxCollider>();
            }
            else Act7BakedKit.Place(barGroup, "WaterFilter", new Vector3(46.2f, 0f, 223.4f), 145f, 1.0f);
            Act7BakedKit.Place(barGroup, "TrashBin", new Vector3(46.05f, 0f, 214.7f), 20f, 1.0f);
            MakePointLight(barGroup, "LuzInteriorBarTV", new Vector3(55.0f, 2.2f, 222.0f), new Color(0.55f, 0.76f, 1.0f), 6f, 3.0f, LightShadows.None);
            Act7BarDressing.Build(barGroup, pal, log);   // 2026-12-10: sinuca, garrafas, banquetas, mesas, ventilador, cartazes

            // Porta de aço corrugada REAL Cycles PBR (Act7_ShutterHood + Act7_BarShutter de 24 lâminas!)
            // 2026-12-10: caixa do rolo e trilhos presos NA FACE da fachada (antes a caixa de 48 cm estava enfiada dentro da
            // parede e da verga); verga desce até o topo da folha (2,85 m) e a marquise sobe acima da caixa
            rig.barJammedShutter = BuildJammedShutter(barGroup, new Vector3(50.0f, 0f, 213.60f), crowbarItem, clipShutter, clipDoorLocked);

            PlaceOptionalProp(zone2, trashBag, new Vector3(22.0f, 0f, 152.5f), 40f, 1.0f, 0f, audit);
            PlaceOptionalProp(zone2, cardboard, new Vector3(68.0f, 0f, 150.2f), 15f, 1.1f, 0f, audit);
            PlaceOptionalProp(zone2, trashBag, new Vector3(58.5f, 0f, 212.2f), -70f, 1.0f, 0f, audit);

            rig.courtyardEntryTrigger = MakeZoneTrigger(triggersGroup, "Trigger_Zone2_Cortico", "zone2-courtyard", new Vector3(28.5f, 1.5f, 149.2f), new Vector3(7.0f, 3.0f, 2.6f));
            rig.courtyardSpawnPoint = MakeSpawnPoint(spawnsGroup, "Spawn_Zone2_Cortico", new Vector3(28.5f, 0.02f, 150.8f), 0f);

            // ==================================================================
            // 3B. TRANSIÇÃO 2 → 3 — BECO INDUSTRIAL DOS FUNDOS (Z = 225..262 · 37 m!)
            // ==================================================================
            var trans23 = Act7SceneSetup.Group(slumsRoot, "Transicao23_BecoIndustrial");
            MakeFloorSlab(slumsNav, "Piso_BecoIndustrial", new Vector3(50.0f, 0f, 243.5f), new Vector3(10.4f, 0.20f, 37.6f), pal.rawConcrete, 0.42f);

            Act7PbrFactory.DetailedWall(trans23, "Ind_MuroOeste", new Vector3(45.0f, 0f, 225.0f), new Vector3(45.0f, 0f, 262.0f), 4.0f, 0.45f, pal.corrugatedTin, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(trans23, "Ind_MuroLeste", new Vector3(55.0f, 0f, 225.0f), new Vector3(55.0f, 0f, 262.0f), 4.0f, 0.45f, pal.rawConcrete, pal.rawConcrete, pal.grimeOverlay);
            // Pórtico metálico Cycles PBR na entrada do Ferro-Velho (Z = 262)
            Act7PbrFactory.TiledBox(trans23, "PorticoDepositoViga", new Vector3(50.0f, 4.35f, 262.0f), new Vector3(11.0f, 0.32f, 0.48f), pal.rustedIron, 0.6f, collider: false);
            Act7BakedKit.Place(trans23, "Act7_DepotGantrySign", new Vector3(50.0f, 4.35f, 261.70f), 180f, 1.0f, collider: false);

            // Casas periféricas + infraestrutura industrial Cycles PBR (eletrocalhas, armário BTS, tambores, arame farpado!)
            Act7BakedKit.Place(trans23, "PeriferiaSobrado_B", new Vector3(38.5f, 0f, 236.0f), 90f, 1.05f);
            Act7BakedKit.Place(trans23, "PeriferiaCasa_C", new Vector3(38.8f, 0f, 250.0f), 90f, 1.0f);
            Act7BakedKit.Place(trans23, "PeriferiaSobrado_A", new Vector3(61.5f, 0f, 240.0f), -90f, 1.05f);
            Act7BakedKit.Place(trans23, "BTSCabinet", new Vector3(54.1f, 0f, 231.0f), -90f, 1.0f);
            Act7BakedKit.Place(trans23, "CableTray", new Vector3(54.6f, 2.4f, 242.0f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(trans23, "ConduitRun", new Vector3(45.4f, 1.8f, 244.0f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(trans23, "DrumCluster", new Vector3(53.8f, 0f, 240.5f), 25f, 1.0f);
            Act7BakedKit.Place(trans23, "RubblePile", new Vector3(46.2f, 0f, 246.5f), 12f, 1.0f);
            Act7BakedKit.Place(trans23, "OilStain", new Vector3(50.2f, 0.015f, 242.0f), 15f, 1.2f, collider: false);
            Act7BakedKit.Place(trans23, "FloodPole", new Vector3(54.2f, 0f, 256.5f), -135f, 0.92f);
            MakePointLight(trans23, "LuzRefletorBecoInd", new Vector3(52.5f, 5.4f, 256.5f), new Color(0.66f, 0.80f, 1.0f), 22f, 16f, LightShadows.None);
            PlaceOptionalProp(trans23, shipCargoModel, new Vector3(46.8f, 0f, 235.5f), 0f, 0.82f, 0f, audit);
            PlaceOptionalProp(trans23, palletsPrefab, new Vector3(53.4f, 0f, 249.5f), -12f, 1.0f, 0f, audit);
            PlaceOptionalProp(trans23, burnBarrelA, new Vector3(46.4f, 0f, 254.0f), 0f, 1.0f, 0f, audit);
            MakePointLight(trans23, "LuzLataoBecoInd", new Vector3(46.4f, 1.55f, 254.0f), new Color(1.0f, 0.46f, 0.14f), 14f, 8.5f, LightShadows.None);
            PlacePuddle(trans23, new Vector3(50.2f, 0.018f, 235.0f), 4.0f, 5.5f, 10f, pal.rainPuddle);
            PlacePuddle(trans23, new Vector3(49.5f, 0.018f, 252.0f), 4.4f, 5.0f, -8f, pal.rainPuddle);
            Act7PbrFactory.OverheadCable(trans23, "CaboInd_1", new Vector3(45.2f, 4.9f, 228f), new Vector3(54.8f, 4.8f, 258f), 1.1f, pal.wireCable);

            // ==================================================================
            // 4. ZONA 3 — DEPÓSITO / FERRO-VELHO LOTE 04 (66×76 m · Z = 262..338)
            // ==================================================================
            var zone3 = Act7SceneSetup.Group(slumsRoot, "Zona3_DepositoFerroVelho");
            MakeFloorSlab(slumsNav, "Piso_FerroVelhoTerra", new Vector3(51.0f, 0f, 300.0f), new Vector3(66.6f, 0.20f, 76.6f), pal.scrapDirt, 0.35f);
            Act7PbrFactory.TiledBox(zone3, "FaixaConcretoPatio", new Vector3(50.0f, 0.012f, 300.0f), new Vector3(8.5f, 0.02f, 75.0f), pal.rawConcrete, 0.38f, collider: false);

            // Perímetro industrial com muros PBR + alambrado / arame farpado real Cycles PBR!
            Act7PbrFactory.DetailedWall(zone3, "Deposito_SulO", new Vector3(18.0f, 0f, 262.0f), new Vector3(45.0f, 0f, 262.0f), 4.2f, 0.48f, pal.rawConcrete, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone3, "Deposito_SulL", new Vector3(55.0f, 0f, 262.0f), new Vector3(84.0f, 0f, 262.0f), 4.2f, 0.48f, pal.rawConcrete, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone3, "Deposito_Oeste", new Vector3(18.0f, 0f, 262.0f), new Vector3(18.0f, 0f, 338.0f), 4.2f, 0.48f, pal.corrugatedTin, pal.rawConcrete, pal.grimeOverlay);
            Act7PbrFactory.DetailedWall(zone3, "Deposito_Leste", new Vector3(84.0f, 0f, 262.0f), new Vector3(84.0f, 0f, 338.0f), 4.2f, 0.48f, pal.brick, pal.rawConcrete, pal.grimeOverlay);

            // Grade Norte REAL Cycles PBR (mureta PBR + FenceGrille 3 m com pontas de lança + BarbedWire3m!)
            Act7BakedKit.PlaceWroughtFenceRow(zone3, "GradeNorte_O", new Vector3(18.0f, 0f, 338.0f), new Vector3(47.2f, 0f, 338.0f), pal.rawConcrete, withBarbedWire: true);
            Act7BakedKit.PlaceWroughtFenceRow(zone3, "GradeNorte_L", new Vector3(52.8f, 0f, 338.0f), new Vector3(84.0f, 0f, 338.0f), pal.rawConcrete, withBarbedWire: true);
            Act7PbrFactory.TiledBox(zone3, "PilarPortao_O", new Vector3(47.2f, 1.85f, 338.0f), new Vector3(0.88f, 3.7f, 0.88f), pal.rawConcrete, 0.55f);
            Act7PbrFactory.TiledBox(zone3, "PilarPortao_L", new Vector3(52.8f, 1.85f, 338.0f), new Vector3(0.88f, 3.7f, 0.88f), pal.rawConcrete, 0.55f);
            Act7PbrFactory.TiledBox(zone3, "VigaSuperiorPortao", new Vector3(50.0f, 3.65f, 338.0f), new Vector3(6.6f, 0.34f, 0.52f), pal.rustedIron, 0.6f, collider: false);
            Act7BakedKit.Place(zone3, "CCTVCam", new Vector3(47.2f, 3.35f, 337.55f), 180f, 1.0f, collider: false);
            Act7BakedKit.Place(zone3, "SignHighVoltage", new Vector3(52.8f, 2.35f, 337.54f), 180f, 1.0f, collider: false);

            // Portão elétrico industrial, Teclado blindado e Caixa de força — TODOS Cycles PBR 2K!
            rig.scrapyardGate = BuildElectricGate(zone3, new Vector3(50.0f, 0f, 338.0f), clipGateMotor);
            rig.scrapyardKeypad = BuildGateKeypad(zone3, new Vector3(47.2f, 1.42f, 337.56f), rig.scrapyardGate, clipKeyBeep, clipKeyUnlock);
            rig.scrapyardPowerBox = BuildPowerBox(zone3, new Vector3(52.8f, 1.42f, 337.56f), fuseItem, rig.scrapyardKeypad, clipBreaker);

            // Ônibus sucateado + Gerador Diesel GenSet + Tanque Diesel + Carretel + Fusível Cartucho REAL (Oeste!)
            if (busPrefab != null)
            {
                // 2026-12-10: alinhado sob a cobertura da oficina (gerador, tanque e cabos agora em Act7DepotDressing)
                var scrapBus = Act7SceneSetup.PlacePrefabGrounded(zone3, busPrefab, new Vector3(27.5f, 0f, 295.0f), 0f, 1.0f, 0f);
                if (scrapBus != null) audit.Add(scrapBus);
            }
            BuildFusePickup(zone3, new Vector3(33.4f, 0f, 295.2f), fuseItem);

            // Guarita do vigia detalhada (X: 70..77, Z: 298..306) com mobiliário completo Cycles PBR!
            var booth = Act7SceneSetup.Group(zone3, "GuaritaVigia");
            Act7PbrFactory.DetailedWall(booth, "Guarita_N", new Vector3(70.0f, 0f, 306.0f), new Vector3(77.0f, 0f, 306.0f), 3.3f, 0.36f, pal.ochrePlaster, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(booth, "Guarita_L", new Vector3(77.0f, 0f, 298.0f), new Vector3(77.0f, 0f, 306.0f), 3.3f, 0.36f, pal.ochrePlaster, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(booth, "Guarita_S", new Vector3(70.0f, 0f, 298.0f), new Vector3(77.0f, 0f, 298.0f), 3.3f, 0.36f, pal.ochrePlaster, pal.rawConcrete);
            Act7PbrFactory.TiledBox(booth, "Guarita_ON", new Vector3(70.0f, 1.65f, 304.2f), new Vector3(0.36f, 3.3f, 3.6f), pal.ochrePlaster, 0.48f);
            Act7PbrFactory.TiledBox(booth, "Guarita_OS", new Vector3(70.0f, 1.65f, 299.1f), new Vector3(0.36f, 3.3f, 2.2f), pal.ochrePlaster, 0.48f);
            Act7PbrFactory.TiledBox(booth, "Guarita_Verga", new Vector3(70.0f, 2.85f, 301.3f), new Vector3(0.38f, 0.9f, 2.4f), pal.rawConcrete, 0.5f);
            var boothRoof = Act7PbrFactory.TiledBox(booth, "Guarita_Telha", new Vector3(73.5f, 3.42f, 302.0f), new Vector3(7.9f, 0.18f, 8.8f), pal.roofTile, 0.65f);
            boothRoof.transform.rotation = Quaternion.Euler(0f, 0f, 4.0f);
            Act7BakedKit.Place(booth, "WindowFrameL", new Vector3(69.80f, 1.25f, 304.2f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(booth, "PorchLamp", new Vector3(69.80f, 2.75f, 300.2f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(booth, "CCTVCam", new Vector3(69.80f, 3.05f, 305.5f), -125f, 1.0f, collider: false);
            Act7BakedKit.Place(booth, "BoomBarrier", new Vector3(67.2f, 0f, 298.8f), 180f, 1.0f);
            Act7BakedKit.Place(booth, "TrafficSign10", new Vector3(67.8f, 0f, 296.0f), 180f, 1.0f);
            MakeWorldText(booth, "PlacaGuarita", "GUARITA · CONTROLE", new Vector3(69.74f, 2.85f, 301.3f), Quaternion.Euler(0f, 90f, 0f), new Vector2(3.6f, 0.52f), 2.0f, new Color(0.95f, 0.90f, 0.72f));

            // Mobiliário interno REAL Cycles PBR da Guarita (bancada, cadeira giratória, rádio, filtro de barro, quadro de chaves, avisos e LoreNote 0413!)
            Act7BakedKit.Place(booth, "GuardDesk2", new Vector3(74.8f, 0f, 301.9f), -90f, 1.0f);
            Act7BakedKit.Place(booth, "GuardChair", new Vector3(73.7f, 0f, 301.9f), 80f, 1.0f, collider: false);
            Act7BakedKit.Place(booth, "PortableRadio", new Vector3(74.75f, 0.78f, 302.45f), -70f, 1.0f, collider: false);
            // 2026-12-19: no lugar do filtro de barro, o bebedouro de garrafão da delegacia (Meshy, PI_WaterCooler),
            // encostado na parede leste (face interna x 76,82), de frente para a bancada
            if (Act7BakedKit.HasMeshyPart("PI_WaterCooler"))
            {
                var wc = Act7BakedKit.PlaceMeshyPart(booth, "PI_WaterCooler", booth.InverseTransformPoint(new Vector3(76.58f, 0f, 299.4f)),
                    Quaternion.Inverse(booth.rotation) * Quaternion.Euler(0f, -90f, 0f), Vector3.one, "BebedouroGuarita", batchStatic: true);
                wc.AddComponent<BoxCollider>();
            }
            else Act7BakedKit.Place(booth, "WaterFilter", new Vector3(75.8f, 0f, 299.4f), -45f, 1.0f);
            Act7BakedKit.Place(booth, "KeyBoard", new Vector3(76.78f, 1.35f, 302.0f), -90f, 1.0f, collider: false);
            Act7BakedKit.Place(booth, "NoticeBoard", new Vector3(73.5f, 1.35f, 305.78f), 180f, 1.0f, collider: false);
            MakePointLight(booth, "LuzMesaGuarita", new Vector3(73.8f, 2.20f, 302.0f), new Color(1.0f, 0.82f, 0.52f), 12f, 10.5f, LightShadows.None);
            PlaceOptionalProp(booth, tvGlowPrefab, new Vector3(75.0f, 0.78f, 302.9f), -75f, 0.75f, 0.78f, audit);
            BuildOrder0413LoreNote(booth, new Vector3(74.65f, 0.80f, 301.65f));

            // 2026-12-10: pátio ORGANIZADO por setores (balança, oficina coberta, baias de triagem, caçambas, prensados,
            // contêineres, expedição) — kit próprio Act7Depot*, sem as 3 cópias do contêiner do navio nem peças soltas repetidas.
            Act7DepotDressing.Build(zone3, pal, log);
            Act7BakedKit.Place(zone3, "WaterTower", new Vector3(80.8f, 0f, 266.3f), -35f, 1.0f);   // canto SE (o labirinto de prensados ocupa o resto)
            Act7BakedKit.Place(zone3, "Shelter_Booth", new Vector3(58.5f, 0f, 333.5f), 180f, 1.0f);
            Act7BakedKit.Place(zone3, "RubblePile", new Vector3(21.8f, 0f, 265.0f), 42f, 1.2f);
            Act7BakedKit.Place(zone3, "SignRestricted", new Vector3(44.5f, 0f, 263.5f), 180f, 1.0f);

            // fila de desmonte: dois carros aguardando, alinhados de frente para a pista
            PlaceOptionalProp(zone3, carHatch, new Vector3(38.6f, 0f, 311.4f), 90f, 1.0f, 0f, audit);
            PlaceOptionalProp(zone3, carSedan, new Vector3(38.6f, 0f, 315.3f), 90f, 1.0f, 0f, audit);
            // latão do vigia da balança (aquece quem pesa à noite)
            PlaceOptionalProp(zone3, burnBarrelC, new Vector3(58.8f, 0f, 280.4f), 0f, 1.0f, 0f, audit);
            MakePointLight(zone3, "LuzLataoFerroVelho", new Vector3(58.8f, 1.55f, 280.4f), new Color(1.0f, 0.46f, 0.14f), 15f, 9.5f, LightShadows.None);
            PlaceOptionalProp(zone3, trashBag, new Vector3(70.6f, 0f, 336.9f), 20f, 1.0f, 0f, audit);
            PlacePuddle(zone3, new Vector3(50.0f, 0.024f, 287.5f), 5.5f, 6.4f, 8f, pal.rainPuddle);
            PlacePuddle(zone3, new Vector3(50.0f, 0.024f, 324.0f), 6.0f, 5.2f, -15f, pal.rainPuddle);

            // 3 Esconderijos (HideSpots) — cada um com uma cobertura diferente: parede de pneus da oficina (kit),
            // carga sob lona na guarita, paletes empilhados perto do portão
            BuildHideSpotCrate(zone3, "HideSpot_Z3_Onibus", new Vector3(23.5f, 0f, 296.0f), 90f, null, audit);
            BuildHideSpotCrate(zone3, "HideSpot_Z3_Guarita", new Vector3(72.8f, 0f, 304.6f), 180f, tarpCargoPrefab, audit);
            BuildHideSpotCrate(zone3, "HideSpot_Z3_PertoPortao", new Vector3(40.5f, 0f, 323.5f), 45f, palletsPrefab, audit);
            // 2026-12-11: 4º esconderijo — atrás da lona azul, no fundo do contêiner aberto que alguém usava de abrigo
            if (Act7BakedKit.GetMesh("DP_ContainerOpen") != null)
            {
                var hsC = Act7SceneSetup.Group(zone3, "HideSpot_Z3_ConteinerAbrigo");
                hsC.SetPositionAndRotation(new Vector3(78.35f, 0.19f, 331.2f), Quaternion.Euler(0f, -90f, 0f));   // na frente da lona; esconde atrás dela
                AddHideSpotComponent(hsC, "Esconder-se atrás da lona", new Vector3(0.25f, 0.02f, -1.65f), new Vector3(0f, 0.02f, 1.2f),
                    new Vector3(1.4f, 1.75f, 1.6f), null);
            }

            // Torres de refletores industriais REAL Cycles PBR (FloodPole) — 2 Spot Lights com sombra + 3 refletores de preenchimento!
            Act7BakedKit.Place(zone3, "FloodPole", new Vector3(41.5f, 0f, 298.0f), 90f, 1.0f);
            MakeDownSpotLight(zone3, "FloodSpot_Centro", new Vector3(42.5f, 6.4f, 298.0f), new Color(0.88f, 0.92f, 1.0f), 32f, 52f, 128f, LightShadows.Soft);
            Act7BakedKit.Place(zone3, "FloodPole", new Vector3(56.5f, 0f, 334.5f), -90f, 1.0f);
            MakeDownSpotLight(zone3, "FloodSpot_Portao", new Vector3(55.5f, 6.4f, 334.5f), new Color(1.0f, 0.84f, 0.56f), 28f, 24f, 126f, LightShadows.Soft);   // 2026-12-19: 44→24, estourava a caixa de força e o pilar
            // 2026-12-20: refletor amarelo solto no ar (sem poste) retirado — "luzes amarelas suspensas" (Act7NightDarken)
            // MakePointLight(zone3, "RefletorPatioEntrada", new Vector3(49.5f, 6.4f, 278.5f), new Color(1.0f, 0.78f, 0.46f), 36f, 28f, LightShadows.None);
            MakePointLight(zone3, "RefletorPatioGuarita", new Vector3(65.0f, 6.0f, 303.0f), new Color(0.70f, 0.84f, 1.0f), 32f, 24f, LightShadows.None);
            Act7PbrFactory.OverheadCable(zone3, "CaboDep_1", new Vector3(41.5f, 6.5f, 298.0f), new Vector3(56.5f, 6.5f, 334.5f), 1.45f, pal.wireCable);

            rig.scrapyardEntryTrigger = MakeZoneTrigger(triggersGroup, "Trigger_Zone3_FerroVelho", "zone3-scrapyard", new Vector3(50.0f, 1.5f, 263.8f), new Vector3(9.6f, 3.0f, 2.8f));
            rig.scrapyardSpawnPoint = MakeSpawnPoint(spawnsGroup, "Spawn_Zone3_FerroVelho", new Vector3(50.0f, 0.02f, 265.2f), 0f);

            // ==================================================================
            // 5. AVENIDA FINAL (74 m!) & DELEGACIA — 4º DP (Z = 338..430)
            // ==================================================================
            var precinct = Act7SceneSetup.Group(slumsRoot, "Zona4_AvenidaEDelegacia4DP");

            // 2026-12-11: o asfalto termina onde a praça começa (z 397,8). Antes ia até 413,3 e os dois tampos em y 0
            // se sobrepunham em 254 m² bem na frente da Delegacia → z-fighting. Começa em 338,3, onde a terra do ferro-velho acaba.
            MakeFloorSlab(slumsNav, "Piso_AvenidaAsfalto", new Vector3(50.0f, 0f, 368.05f), new Vector3(16.4f, 0.20f, 59.5f), pal.wetAsphalt, 0.30f);
            MakeFloorSlab(slumsNav, "Piso_CalcadaAvenidaO", new Vector3(38.0f, 0.10f, 375.5f), new Vector3(8.2f, 0.20f, 75.6f), pal.sidewalk, 0.45f);
            MakeFloorSlab(slumsNav, "Piso_CalcadaAvenidaL", new Vector3(62.0f, 0.10f, 375.5f), new Vector3(8.2f, 0.20f, 75.6f), pal.sidewalk, 0.45f);
            MakeFloorSlab(slumsNav, "Piso_PracaDelegacia", new Vector3(50.0f, 0f, 406.0f), new Vector3(32.0f, 0.20f, 16.4f), pal.sidewalk, 0.45f);

            // Faixa amarela central, lombada, bocas de lobo, bueiros, poças e mobiliário urbano brasileiro REAL!
            for (float z = 342f; z <= 394f; z += 6.5f)
                Act7PbrFactory.TiledBox(precinct, "FaixaAmarelaAv", new Vector3(50.0f, 0.010f, z), new Vector3(0.16f, 0.008f, 3.0f), pal.hazardYellow, 0.5f, collider: false);
            Act7BakedKit.Place(precinct, "SpeedBump", new Vector3(50.0f, 0.01f, 392.0f), 0f, 1.4f, collider: false);
            Act7BakedKit.Place(precinct, "Manhole", new Vector3(48.5f, 0.016f, 362.0f), 0f, 1.0f, collider: false);
            Act7BakedKit.Place(precinct, "DrainGrate", new Vector3(42.2f, 0.01f, 354.0f), 90f, 1.0f, collider: false);
            Act7BakedKit.Place(precinct, "DrainGrate", new Vector3(57.8f, 0.01f, 378.0f), -90f, 1.0f, collider: false);
            PlacePuddle(precinct, new Vector3(48.2f, 0.022f, 354.0f), 4.8f, 6.4f, 10f, pal.rainPuddle);
            PlacePuddle(precinct, new Vector3(52.4f, 0.022f, 376.0f), 5.4f, 6.8f, -14f, pal.rainPuddle);
            PlacePuddle(precinct, new Vector3(49.5f, 0.022f, 396.0f), 6.2f, 5.4f, 6f, pal.rainPuddle);

            // Postes 7 m StreetLamp reais + semáforo + banca de jornal + orelhão + bancos + hidrante + ponto de ônibus + lojas reais!
            PlaceBakedStreetLamp(precinct, new Vector3(41.2f, 0.10f, 354.0f), 90f, new Color(0.88f, 0.92f, 1.0f), 26f, 22f, LightShadows.None);
            PlaceBakedStreetLamp(precinct, new Vector3(58.8f, 0.10f, 368.0f), -90f, new Color(0.88f, 0.92f, 1.0f), 26f, 22f, LightShadows.None);
            PlaceBakedStreetLamp(precinct, new Vector3(41.2f, 0.10f, 384.0f), 90f, new Color(0.88f, 0.92f, 1.0f), 26f, 22f, LightShadows.None);
            PlaceBakedStreetLamp(precinct, new Vector3(58.8f, 0.10f, 392.0f), -90f, new Color(0.88f, 0.92f, 1.0f), 24f, 18f, LightShadows.None);

            Act7BakedKit.Place(precinct, "TrafficLight", new Vector3(41.4f, 0.10f, 394.5f), 180f, 1.0f);
            Act7BakedKit.Place(precinct, "StreetSign_2", new Vector3(58.4f, 0.10f, 395.5f), 180f, 1.0f);
            Act7BakedKit.Place(precinct, "Newsstand", new Vector3(36.2f, 0.10f, 350.0f), 90f, 1.0f);
            Act7BakedKit.Place(precinct, "Orelhao", new Vector3(60.6f, 0.10f, 352.0f), -90f, 1.0f);
            Act7BakedKit.Place(precinct, "Bench", new Vector3(37.0f, 0.10f, 376.0f), 90f, 1.0f);
            Act7BakedKit.Place(precinct, "Hydrant", new Vector3(41.2f, 0.10f, 370.0f), 90f, 1.0f);
            Act7BakedKit.Place(precinct, "MailBox", new Vector3(59.5f, 0.10f, 380.0f), -90f, 1.0f);
            Act7BakedKit.Place(precinct, "TrashBin", new Vector3(41.2f, 0.10f, 360.0f), 90f, 1.0f);
            Act7BakedKit.Place(precinct, "TrashBin", new Vector3(58.8f, 0.10f, 374.0f), -90f, 1.0f);
            PlaceOptionalProp(precinct, busStopPrefab, new Vector3(39.0f, 0.10f, 364.0f), 90f, 1.0f, 0.10f, audit);
            PlaceOptionalProp(precinct, carWagon, new Vector3(43.8f, 0f, 374.0f), 4f, 1.0f, 0f, audit);
            PlaceOptionalProp(precinct, carHatch, new Vector3(56.2f, 0f, 358.0f), 178f, 1.0f, 0f, audit);

            // Comércio real Cycles PBR no térreo da Avenida (Padaria, Farmácia, Lavanderia, Portas de enrolar) + prédios atrás!
            Act7PbrFactory.DetailedWall(precinct, "AvDelegacia_MuroO", new Vector3(33.9f, 0f, 338.0f), new Vector3(33.9f, 0f, 412.0f), 3.4f, 0.45f, pal.rawConcrete, pal.rawConcrete);
            Act7PbrFactory.DetailedWall(precinct, "AvDelegacia_MuroL", new Vector3(66.1f, 0f, 338.0f), new Vector3(66.1f, 0f, 412.0f), 3.4f, 0.45f, pal.rawConcrete, pal.rawConcrete);
            Act7BakedKit.Place(precinct, "Shop_Padaria", new Vector3(34.25f, 0.10f, 356.0f), 90f, 1.05f);
            Act7BakedKit.Place(precinct, "Shop_Farmacia", new Vector3(34.25f, 0.10f, 381.0f), 90f, 1.05f);
            Act7BakedKit.Place(precinct, "Shop_Lavanderia", new Vector3(65.75f, 0.10f, 360.0f), -90f, 1.05f);
            Act7BakedKit.Place(precinct, "Shutter", new Vector3(65.75f, 0.10f, 384.0f), -90f, 1.05f);

            PlaceBcgApt(precinct, bcgApts, 0, new Vector3(24.0f, 0f, 354.0f), 90f, 1.0f);
            PlaceBcgApt(precinct, bcgApts, 1, new Vector3(24.0f, 0f, 380.0f), 90f, 1.0f);
            PlaceBcgApt(precinct, bcgApts, 2, new Vector3(24.0f, 0f, 404.0f), 90f, 1.0f);
            PlaceBcgApt(precinct, bcgApts, 3, new Vector3(76.0f, 0f, 354.0f), -90f, 1.0f);
            PlaceBcgApt(precinct, bcgApts, 4, new Vector3(76.0f, 0f, 380.0f), -90f, 1.0f);
            PlaceBcgApt(precinct, bcgApts, 5, new Vector3(76.0f, 0f, 404.0f), -90f, 1.0f);

            // ==================================================================
            // FACHADA MONUMENTAL DA DELEGACIA — 4º DP · POLÍCIA CIVIL (Cycles PBR 2K!)
            // ==================================================================
            // 2026-12-19: sem atlas — uma malha por material com fotos repetidas (o atlas único dava 13 px/m)
            if (Act7PrecinctTiled.Available)
                Act7PrecinctTiled.Place(precinct, new Vector3(50.0f, 0f, 417.5f), 180f, "Delegacia_4DP_Edificio", null);
            else
                Act7BakedKit.Place(precinct, "Act7_PrecinctFacade", new Vector3(50.0f, 0f, 417.5f), 180f, 1.0f, collider: true, batchStatic: true, customName: "Delegacia_4DP_Edificio", meshCollider: true);
            // Balizadores de segurança na praça + câmeras CCTV
            foreach (float bx in new[] { 42.5f, 45.0f, 55.0f, 57.5f })
                Act7BakedKit.Place(precinct, "Bollard", new Vector3(bx, 0f, 406.5f), 0f, 1.0f);
            Act7BakedKit.Place(precinct, "CCTVCam", new Vector3(44.2f, 3.85f, 412.2f), 165f, 1.0f, collider: false);
            Act7BakedKit.Place(precinct, "CCTVCam", new Vector3(55.8f, 3.85f, 412.2f), -165f, 1.0f, collider: false);

            // 2026-12-08: INTERIOR COMPLETO DA DELEGACIA (térreo oco): antessala, saguão com balcão e policial,
            // registro, delegado, corredor, carceragem, arquivo, vestiário e arsenal (revólver) — confronto final.
            rig.precinctInterior = Act7PrecinctInteriorBuilder.Build(precinct, triggersGroup, spawnsGroup, log);

            // Iluminação arquitetônica da marquise (Spot com sombra) + letreiro + praça
            MakeDownSpotLight(precinct, "LuzEntradaDelegacia", new Vector3(50.0f, 3.95f, 409.5f), new Color(0.95f, 0.97f, 1.0f), 30f, 62f, 134f, LightShadows.Soft);
            MakePointLight(precinct, "LuzLetreiroDelegacia", new Vector3(50.0f, 6.85f, 408.2f), new Color(0.60f, 0.82f, 1.0f), 34f, 32f, LightShadows.None);
            MakePointLight(precinct, "LuzPracaDelegacia", new Vector3(50.0f, 5.4f, 400.5f), new Color(0.88f, 0.93f, 1.0f), 30f, 20f, LightShadows.None);

            // DUAS VIATURAS POLICIAIS REAIS (Interceptor.prefab convertida p/ URP/Lit com textura car.tif e giroflex azul/vermelho!)
            rig.precinctSirens.Add(Act7BakedKit.PlacePoliceInterceptor(precinct, "Viatura_4DP_Oeste", new Vector3(40.5f, 0f, 401.5f), 26f, 0.0f, 2.8f, audit));
            rig.precinctSirens.Add(Act7BakedKit.PlacePoliceInterceptor(precinct, "Viatura_4DP_Leste", new Vector3(59.5f, 0f, 402.0f), -22f, 0.41f, 3.15f, audit));

            rig.precinctArrivalTrigger = MakeZoneTrigger(triggersGroup, "Trigger_Beat8_Delegacia", "beat8-precinct", new Vector3(50.0f, 1.5f, 402.5f), new Vector3(26.0f, 3.0f, 9.0f));
            rig.precinctSpawnPoint = MakeSpawnPoint(spawnsGroup, "Spawn_Beat8_Delegacia", new Vector3(50.0f, 0.02f, 401.5f), 0f);

            // ==================================================================
            // 6. PRÉDIOS DE HORIZONTE DISTANTE EM VOLTA DO DEPÓSITO
            // ==================================================================
            if (bcgApts.Count > 0)
            {
                var bgGroup = Act7SceneSetup.Group(slumsRoot, "PrediosHorizonteSanitizados");
                var bgCoords = new (Vector3 pos, float yaw, int idx)[]
                {
                    (new Vector3(98.0f, 0f, 278.0f), -90f, 0),
                    (new Vector3(98.0f, 0f, 316.0f), -90f, 1),
                    (new Vector3( 4.0f, 0f, 282.0f),  90f, 2),
                    (new Vector3( 4.0f, 0f, 320.0f),  90f, 3),
                    (new Vector3(98.0f, 0f, 180.0f), -90f, 4),
                };
                foreach (var bc in bgCoords)
                    PlaceBcgApt(bgGroup, bcgApts, bc.idx, bc.pos, bc.yaw, 0.95f);
            }

            // ==================================================================
            // 7. LENIN STALKER (MODELO REAL QUEIMADO + IA + GAME OVER)
            // ==================================================================
            rig.stalkerController = BuildLeninStalker(systemsGroup, root, pc, clipLeninBreath, clipDoorOpen, log);

            if (rig.barJammedShutter != null)
            {
                var shSo = new SerializedObject(rig.barJammedShutter);
                shSo.FindProperty("stalkerController").objectReferenceValue = rig.stalkerController;
                shSo.ApplyModifiedPropertiesWithoutUndo();
            }
            if (rig.scrapyardGate != null)
            {
                var gtSo = new SerializedObject(rig.scrapyardGate);
                gtSo.FindProperty("stalkerController").objectReferenceValue = rig.stalkerController;
                gtSo.ApplyModifiedPropertiesWithoutUndo();
            }

            log.AppendLine("[Act7SlumsBuilder] Periferia PBR Cycles 2K + Arquitetura brasileira real + Delegacia 4º DP + Interceptor montados com sucesso.");
            return rig;
        }

        // ------------------------------------------------------------------ Helpers dos Puzzles (100% Cycles PBR 2K!)

        private static Act7LiveWireHazard BuildLiveWireHazard(Transform parent, Vector3 wireOriginPos, Vector3 wireTipPos, AudioClip buzzClip)
        {
            var go = new GameObject("Act7_LiveWireHazard");
            go.transform.SetParent(parent, false);
            go.transform.position = wireTipPos;

            // 2026-12-10: CABO DE VERDADE. Antes o "fio" era só uma linha azul brilhante reta do poste até a água — não lia
            // como cabo. Agora: ramal de borracha preta (tubo de 2,4 cm) que despenca do poste numa curva pesada, pousa na
            // água, corre ~2 m meio afundado e termina rompido, com a capa rasgada e os fios de cobre abertos em leque.
            // O arco elétrico azul fica SÓ na ponta (cobre → água), com anéis na água a cada descarga.
            const float waterTop = 0.035f;
            Vector3 flatDir = new Vector3(wireOriginPos.x - wireTipPos.x, 0f, wireOriginPos.z - wireTipPos.z).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, flatDir);
            Vector3 landing = new Vector3(wireTipPos.x, waterTop, wireTipPos.z) + flatDir * 1.35f + side * 0.25f;
            var cablePts = new List<Vector3>();
            // trecho que despenca: bezier cúbica — sai quase na vertical do poste e chega deitada na água
            Vector3 b0 = wireOriginPos, b1 = wireOriginPos + Vector3.down * 2.6f - flatDir * 0.15f, b2 = landing + flatDir * 0.9f + Vector3.up * 0.35f, b3 = landing;
            for (int i = 0; i <= 36; i++)
            {
                float u = i / 36f, v = 1f - u;
                cablePts.Add(v * v * v * b0 + 3f * v * v * u * b1 + 3f * v * u * u * b2 + u * u * u * b3);
            }
            // trecho deitado na água, em leve S, meio afundado
            Vector3 tipW = new Vector3(wireTipPos.x, waterTop + 0.004f, wireTipPos.z);
            for (int i = 1; i <= 14; i++)
            {
                float u = i / 14f;
                Vector3 q = Vector3.Lerp(landing, tipW, u) + side * (Mathf.Sin(u * Mathf.PI * 1.4f) * 0.22f);
                q.y = waterTop - 0.002f + (u > 0.85f ? (u - 0.85f) * 0.5f : 0f);   // a ponta rompida levanta um tico
                cablePts.Add(q);
            }
            Vector3 tipEnd = cablePts[cablePts.Count - 1];
            Vector3 tipDir = (tipEnd - cablePts[cablePts.Count - 2]).normalized;

            var insulation = Act7SceneSetup.MakeMat("Act7LiveWireInsulation", new Color(0.035f, 0.035f, 0.04f), 0.62f);
            var copper = Act7SceneSetup.MakeMat("Act7LiveWireCopper", new Color(0.78f, 0.45f, 0.24f), 0.72f);
            copper.SetFloat("_Metallic", 1f); EditorUtility.SetDirty(copper);
            BuildTube(go.transform, "CaboRompidoPoste", cablePts, 0.012f, insulation, "Act7LiveWireCable");
            // capa rasgada (anel um pouco mais largo, curto) + fios de cobre abertos em leque na ponta
            BuildTube(go.transform, "CapaRasgada", new List<Vector3> { tipEnd - tipDir * 0.05f, tipEnd + tipDir * 0.012f }, 0.0145f, insulation, "Act7LiveWireSleeve");
            for (int k = 0; k < 7; k++)
            {
                float a = k * Mathf.PI * 2f / 7f + 0.4f;
                Vector3 spread = (side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a) * 0.6f) * (0.018f + 0.01f * (k % 3));
                Vector3 s0 = tipEnd + side * Mathf.Cos(a) * 0.005f + Vector3.up * Mathf.Sin(a) * 0.005f;
                Vector3 s1 = s0 + tipDir * (0.05f + 0.012f * (k % 4)) + spread;
                Vector3 s2 = s1 + tipDir * 0.025f + spread * 0.6f + Vector3.down * 0.006f;
                BuildTube(go.transform, "FioCobre_" + k, new List<Vector3> { s0, s1, s2 }, 0.0022f, copper, "Act7LiveWireStrand" + k);
            }

            var originTr = Act7SceneSetup.Group(go.transform, "WireOrigin");
            originTr.position = tipEnd + tipDir * 0.06f + Vector3.up * 0.02f;   // o arco nasce no cobre exposto
            var tipTr = Act7SceneSetup.Group(go.transform, "WireTip");
            tipTr.position = tipEnd + tipDir * 0.32f + side * 0.08f;            // e morre na água logo à frente
            tipTr.position = new Vector3(tipTr.position.x, waterTop, tipTr.position.z);
            wireTipPos = tipTr.position;

            var lr = go.AddComponent<LineRenderer>();
            lr.startWidth = 0.018f;
            lr.endWidth = 0.006f;
            lr.material = Act7SceneSetup.MakeMat("Act7LiveWireArc", new Color(0.55f, 0.85f, 1.0f), 0.2f, new Color(2.5f, 5.2f, 9.0f));
            lr.shadowCastingMode = ShadowCastingMode.Off;

            var sparksGo = new GameObject("ElectricSparksFX");
            sparksGo.transform.SetParent(tipTr, false);
            var ps = sparksGo.AddComponent<ParticleSystem>();
            var main = ps.main;
            main.loop = true;
            main.playOnAwake = true;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.45f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2.2f, 5.6f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.075f);
            main.startColor = new Color(0.68f, 0.90f, 1.0f, 1.0f);
            main.gravityModifier = 1.4f;
            main.maxParticles = 180;
            var em = ps.emission;
            em.rateOverTime = 28f;
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Hemisphere;
            sh.radius = 0.12f;
            var pr = sparksGo.GetComponent<ParticleSystemRenderer>();
            pr.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            pr.shadowCastingMode = ShadowCastingMode.Off;

            Light sparkLight = MakePointLight(tipTr, "SparkFlashLight", wireTipPos + Vector3.up * 0.55f, new Color(0.45f, 0.78f, 1.0f), 13.0f, 16f, LightShadows.None);

            var glowQuad = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(glowQuad.GetComponent<Collider>());
            glowQuad.name = "PuddleArcGlow";
            glowQuad.transform.SetParent(tipTr, false);
            glowQuad.transform.position = wireTipPos + Vector3.up * 0.015f;
            glowQuad.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            glowQuad.transform.localScale = new Vector3(2.6f, 2.6f, 1f);   // brilho só em volta da ponta rompida
            glowQuad.GetComponent<Renderer>().sharedMaterial = MakeRadialWaterGlowMaterial();

            var triggerCol = go.AddComponent<BoxCollider>();
            triggerCol.isTrigger = true;
            triggerCol.center = new Vector3(0f, 0.85f, 0f);
            triggerCol.size = new Vector3(6.6f, 1.8f, 14.0f);

            var navObs = go.AddComponent<NavMeshObstacle>();
            navObs.carving = false;
            navObs.size = new Vector3(6.2f, 1.5f, 12.0f);

            var buzzSrc = go.AddComponent<AudioSource>();
            buzzSrc.playOnAwake = false;
            buzzSrc.loop = true;
            buzzSrc.spatialBlend = 1f;
            buzzSrc.minDistance = 2.5f;
            buzzSrc.maxDistance = 28f;
            buzzSrc.volume = 0.85f;
            buzzSrc.clip = buzzClip;

            var hazard = go.AddComponent<Act7LiveWireHazard>();
            var so = new SerializedObject(hazard);
            so.FindProperty("energized").boolValue = true;
            so.FindProperty("wireOrigin").objectReferenceValue = originTr;
            so.FindProperty("wireTip").objectReferenceValue = tipTr;
            so.FindProperty("arcLine").objectReferenceValue = lr;
            so.FindProperty("sparksFX").objectReferenceValue = ps;
            so.FindProperty("sparkLight").objectReferenceValue = sparkLight;
            so.FindProperty("puddleGlowRenderer").objectReferenceValue = glowQuad.GetComponent<Renderer>();
            so.FindProperty("hazardTrigger").objectReferenceValue = triggerCol;
            so.FindProperty("navObstacle").objectReferenceValue = navObs;
            so.FindProperty("buzzSource").objectReferenceValue = buzzSrc;
            so.FindProperty("shockBurstClip").objectReferenceValue = buzzClip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return hazard;
        }

        /// <summary>Tubo (cabo) ao longo de uma polilinha; malha salva em Assets/_Project/Meshes/Act7 para a cena referenciar.</summary>
        private static GameObject BuildTube(Transform parent, string name, List<Vector3> worldPts, float radius, Material mat, string meshAsset)
        {
            const int sides = 8;
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            go.transform.position = worldPts[0];
            var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            Vector3 prevN = Vector3.Cross((worldPts[1] - worldPts[0]).normalized, Vector3.up);
            if (prevN.sqrMagnitude < 1e-4f) prevN = Vector3.right;
            prevN.Normalize();
            float len = 0f;
            for (int i = 0; i < worldPts.Count; i++)
            {
                Vector3 t = (i == 0 ? worldPts[1] - worldPts[0] : i == worldPts.Count - 1 ? worldPts[i] - worldPts[i - 1] : worldPts[i + 1] - worldPts[i - 1]).normalized;
                Vector3 n = Vector3.Cross(t, Vector3.Cross(prevN, t)).normalized; prevN = n;   // quadro sem torção
                Vector3 b = Vector3.Cross(t, n);
                if (i > 0) len += Vector3.Distance(worldPts[i], worldPts[i - 1]);
                for (int k = 0; k <= sides; k++)
                {
                    float a = k * Mathf.PI * 2f / sides;
                    Vector3 dir = n * Mathf.Cos(a) + b * Mathf.Sin(a);
                    verts.Add(go.transform.InverseTransformPoint(worldPts[i] + dir * radius));
                    norms.Add(dir);
                    uvs.Add(new Vector2(k / (float)sides, len * 4f));
                }
                if (i > 0)
                {
                    int r0 = (i - 1) * (sides + 1), r1 = i * (sides + 1);
                    for (int k = 0; k < sides; k++) { tris.Add(r0 + k); tris.Add(r1 + k); tris.Add(r0 + k + 1); tris.Add(r0 + k + 1); tris.Add(r1 + k); tris.Add(r1 + k + 1); }
                }
            }
            string path = $"Assets/_Project/Meshes/Act7/{meshAsset}.asset";
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            bool isNew = mesh == null;
            if (isNew) mesh = new Mesh();
            mesh.Clear();
            mesh.name = meshAsset;
            mesh.SetVertices(verts); mesh.SetNormals(norms); mesh.SetUVs(0, uvs); mesh.SetTriangles(tris, 0);
            mesh.RecalculateBounds(); mesh.RecalculateTangents();
            if (isNew) AssetDatabase.CreateAsset(mesh, path); else EditorUtility.SetDirty(mesh);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            return go;
        }

        private static Act7BreakerPanel BuildBreakerPanel(
            Transform parent,
            Vector3 worldPos,
            Act7LiveWireHazard liveWire,
            Light shackLight,
            Renderer shackBulb,
            Light alleyLight,
            Renderer alleyBulb,
            Light extSignLight,
            AudioClip clunkClip,
            AudioClip distantCrashClip)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var panelGo = new GameObject("Act7_BreakerPanel");
            panelGo.transform.SetParent(parent, false);
            panelGo.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 90f, 0f));

            // 2026-12-17: montado com peças da Meshy — gabinete ABERTO (porta escancarada, chapa e trilho DIN), 3 disjuntores
            // e alavancas (Act7_BreakerLever, troca automática do kit). O texto continua o do quadro original (a Meshy
            // embaralha letras): placa QUADRO GERAL, etiquetas 1/2/3, conduítes e aros dos LEDs recortados por Act7BreakerLabels.
            bool meshyPanel = Act7BakedKit.HasMeshyPart("Act7_BreakerCabinet") && Act7BakedKit.HasMeshyPart("Act7_BreakerModule");
            Mesh labelsMesh = meshyPanel ? Act7BreakerLabels.Build(null) : null;
            if (meshyPanel && labelsMesh != null)
            {
                Act7BakedKit.PlaceMeshyPart(panelGo.transform, "Act7_BreakerCabinet", Vector3.zero, Quaternion.identity, Vector3.one, "GabineteAbertoMeshy", batchStatic: true);
                var lg = new GameObject("PlacaEtiquetasConduites");
                lg.transform.SetParent(panelGo.transform, false);
                lg.AddComponent<MeshFilter>().sharedMesh = labelsMesh;
                lg.AddComponent<MeshRenderer>().sharedMaterial = Act7BakedKit.GetMaterial("Act7_BreakerPanel");
                GameObjectUtility.SetStaticEditorFlags(lg, StaticEditorFlags.BatchingStatic);
                // suportes de baquelite onde cada etiqueta e cada LED se apoiam (cópias do disjuntor; caixa do disjuntor:
                // x ±0,10, y ±0,13, z -0,135..0) — vão da chapa do fundo (z 0,022) até a peça; um por circuito, para o
                // rasgo do disjuntor ficar escondido atrás da etiqueta/do aro
                void Mount(string nm, float x, float cy, float w, float h, float front)
                {
                    float d = front - 0.022f;
                    Act7BakedKit.PlaceMeshyPart(panelGo.transform, "Act7_BreakerModule", new Vector3(x, cy, front), Quaternion.identity,
                        new Vector3(w / 0.20f, h / 0.26f, d / 0.135f), nm, batchStatic: true);
                }
                for (int c = 0; c < 3; c++)
                {
                    float x = (1 - c) * 0.26f;
                    Mount($"SuporteEtiqueta_{c + 1}", x, 0.175f, 0.20f, 0.075f, 0.148f);
                    Mount($"SuporteLED_{c + 1}", x, 0.635f, 0.075f, 0.075f, 0.079f);
                }
            }
            else
            {
                meshyPanel = false;
                // Malha Cycles PBR 2K (caixa aberta c/ porta PERIGO ALTA TENSÃO, barramentos, conduítes, placa fosca!)
                Act7BakedKit.PlaceLocal(panelGo.transform, "Act7_BreakerPanel", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "QuadroDisjuntoresPBR");
            }

            var audioSrc = panelGo.AddComponent<AudioSource>();
            audioSrc.playOnAwake = false;
            audioSrc.spatialBlend = 1f;
            audioSrc.minDistance = 1.5f;
            audioSrc.maxDistance = 16f;

            var panel = panelGo.AddComponent<Act7BreakerPanel>();
            var so = new SerializedObject(panel);
            so.FindProperty("liveWireHazard").objectReferenceValue = liveWire;
            so.FindProperty("panelAudio").objectReferenceValue = audioSrc;
            so.FindProperty("switchClunkClip").objectReferenceValue = clunkClip;
            so.FindProperty("distantMetalCrashClip").objectReferenceValue = distantCrashClip;

            var circuitsProp = so.FindProperty("circuits");
            circuitsProp.arraySize = 3;

            string[] labels = { "CIRC. 1 (Oficina)", "CIRC. 2 (Poste do Beco)", "CIRC. 3 (Placa)" };
            for (int i = 0; i < 3; i++)
            {
                // Blender Bx = -0.26, 0, +0.26 -> Unity Ux = +0.26 (esq), 0 (centro), -0.26 (dir) quando olhando -X!
                float xOff = (1 - i) * 0.26f;
                var swGo = new GameObject($"BreakerSwitch_{i + 1}");
                swGo.transform.SetParent(panelGo.transform, false);
                swGo.transform.localPosition = new Vector3(xOff, 0.38f, 0.16f);
                if (interactableLayer >= 0) swGo.layer = interactableLayer;

                var col = swGo.AddComponent<BoxCollider>();
                col.size = new Vector3(0.20f, 0.36f, 0.22f);

                // disjuntor Meshy: frente em z 0,155 do quadro (logo atrás do pivô), corpo até a chapa do fundo
                if (meshyPanel)
                    Act7BakedKit.PlaceMeshyPart(swGo.transform, "Act7_BreakerModule", new Vector3(0f, 0f, -0.005f), Quaternion.identity, Vector3.one, "DisjuntorMeshy");

                var pivot = Act7SceneSetup.Group(swGo.transform, "LeverPivot");
                Act7BakedKit.PlaceLocal(pivot, "Act7_BreakerLever", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "AlavancaPBR");

                // LED piloto encaixado exatamente no aro cromado da malha Cycles (z_blender=0.635, y_blender=-0.09 -> local y=+0.255, z=-0.06)
                var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Object.DestroyImmediate(led.GetComponent<Collider>());
                led.name = "LED";
                led.transform.SetParent(swGo.transform, false);
                led.transform.localPosition = new Vector3(0f, 0.255f, -0.055f);
                led.transform.localScale = Vector3.one * 0.038f;
                led.GetComponent<Renderer>().sharedMaterial = Act7SceneSetup.MakeMat("Act7BreakerLed", Color.green, 0.3f, Color.green * 2.2f);

                var swComp = swGo.AddComponent<Act7BreakerSwitch>();
                var swSo = new SerializedObject(swComp);
                swSo.FindProperty("panel").objectReferenceValue = panel;
                swSo.FindProperty("circuitIndex").intValue = i;
                swSo.FindProperty("circuitLabel").stringValue = labels[i];
                swSo.ApplyModifiedPropertiesWithoutUndo();

                var elem = circuitsProp.GetArrayElementAtIndex(i);
                elem.FindPropertyRelative("label").stringValue = labels[i];
                elem.FindPropertyRelative("isOn").boolValue = true;
                elem.FindPropertyRelative("controlsAlleyWire").boolValue = (i == 1);
                elem.FindPropertyRelative("leverPivot").objectReferenceValue = pivot;
                elem.FindPropertyRelative("ledRenderer").objectReferenceValue = led.GetComponent<Renderer>();

                var lightsArr = elem.FindPropertyRelative("controlledLights");
                lightsArr.arraySize = 1;
                lightsArr.GetArrayElementAtIndex(0).objectReferenceValue = i == 0 ? shackLight : (i == 1 ? alleyLight : extSignLight);

                var fixArr = elem.FindPropertyRelative("emissiveFixtures");
                if (i == 0 && shackBulb != null) { fixArr.arraySize = 1; fixArr.GetArrayElementAtIndex(0).objectReferenceValue = shackBulb; }
                else if (i == 1 && alleyBulb != null) { fixArr.arraySize = 1; fixArr.GetArrayElementAtIndex(0).objectReferenceValue = alleyBulb; }
                else fixArr.arraySize = 0;
            }

            so.ApplyModifiedPropertiesWithoutUndo();
            return panel;
        }

        private static void BuildResidentWindow(
            Transform parent,
            Vector3 worldPos,
            DialogueData firstDlg,
            DialogueData remDlg,
            DialogueData hasCrowDlg,
            ItemData crowbarItem,
            AudioClip knockClip)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var go = new GameObject("Act7_ResidentWindow");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 90f, 0f));
            if (interactableLayer >= 0) go.layer = interactableLayer;

            // Janela Cycles PBR 2K completa (peitoril/verga concreto, caixilho madeira 6 vidros, grade forjada c/ arcos!)
            Act7BakedKit.PlaceLocal(go.transform, "Act7_ResidentWindow", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "JanelaMoradoraPBR");

            // Cortina interna separada Cycles PBR (animada pelo Act7ResidentWindow ao bater!)
            var curtainObj = Act7BakedKit.PlaceLocal(go.transform, "Act7_ResidentCurtain", new Vector3(-0.22f, 0f, 0.004f), Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "CortinaMoradora");
            Transform curtainTr = curtainObj != null ? curtainObj.transform : go.transform;

            Light winLight = MakePointLight(go.transform, "LuzJanelaMoradora", worldPos + new Vector3(1.15f, 0.1f, 0f), new Color(1.0f, 0.78f, 0.44f), 14f, 12.5f, LightShadows.None);

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(2.0f, 1.65f, 0.95f);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 1.5f;
            src.maxDistance = 16f;

            var rw = go.AddComponent<Act7ResidentWindow>();
            var so = new SerializedObject(rw);
            so.FindProperty("firstDialogue").objectReferenceValue = firstDlg;
            so.FindProperty("reminderDialogue").objectReferenceValue = remDlg;
            so.FindProperty("hasCrowbarDialogue").objectReferenceValue = hasCrowDlg;
            so.FindProperty("crowbarItem").objectReferenceValue = crowbarItem;
            so.FindProperty("curtainVisual").objectReferenceValue = curtainTr;
            so.FindProperty("interiorWindowLight").objectReferenceValue = winLight;
            so.FindProperty("windowAudio").objectReferenceValue = src;
            so.FindProperty("knockClip").objectReferenceValue = knockClip;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildCrowbarPickup(Transform parent, Vector3 groundPos, ItemData item)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var nook = Act7SceneSetup.Group(parent, "RecuoPeDeCabra");
            // Recuo autêntico de quintal de periferia com caixotes, tambores, pneus, carrinho de mão e arandela
            Act7BakedKit.Place(nook, "WoodBench", groundPos, -90f, 1.0f);
            Act7BakedKit.Place(nook, "DrumCluster", groundPos + new Vector3(1.25f, 0f, 1.35f), 25f, 0.85f);
            Act7BakedKit.Place(nook, "TireStack", groundPos + new Vector3(1.30f, 0f, -1.35f), 10f, 0.80f);
            Act7BakedKit.Place(nook, "Wheelbarrow", groundPos + new Vector3(-0.3f, 0f, 1.85f), -42f, 1.0f);
            Act7BakedKit.Place(nook, "PorchLamp", groundPos + new Vector3(4.24f, 2.55f, 0f), -90f, 1.0f, collider: false);
            MakePointLight(nook, "LuzRecuoPeDeCabra", groundPos + new Vector3(-0.2f, 2.0f, 0f), new Color(1.0f, 0.84f, 0.56f), 11f, 8.5f, LightShadows.None);

            var pick = new GameObject("Pickup_PeDeCabra");
            pick.transform.SetParent(nook, false);
            // WoodBench tem assento em Y = 0.45 m
            pick.transform.SetPositionAndRotation(groundPos + new Vector3(0f, 0.47f, 0f), Quaternion.Euler(0f, 32f, 0f));
            if (interactableLayer >= 0) pick.layer = interactableLayer;

            // Malha Cycles PBR 2K de pé-de-cabra forjado com pescoço de ganso e garra fendida!
            Act7BakedKit.PlaceLocal(pick.transform, "Act7_Crowbar", Vector3.zero, Quaternion.identity, 1.15f, collider: false, batchStatic: false, customName: "PeDeCabraForjadoPBR");

            var col = pick.AddComponent<BoxCollider>();
            col.size = new Vector3(0.65f, 0.45f, 1.0f);

            var wp = pick.AddComponent<WorldItemPickup>();
            var so = new SerializedObject(wp);
            so.FindProperty("item").objectReferenceValue = item;
            so.FindProperty("interactionPrompt").stringValue = "Pegar pé-de-cabra";
            so.FindProperty("deactivateInsteadOfDestroy").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static Act7JammedShutter BuildJammedShutter(
            Transform parent,
            Vector3 worldPos,
            ItemData crowbarItem,
            AudioClip pryClip,
            AudioClip rattleClip)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var go = new GameObject("Act7_JammedShutter");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 180f, 0f));
            if (interactableLayer >= 0) go.layer = interactableLayer;

            // Caixa superior do rolo + trilhos U metálicos (estáticos)
            Act7BakedKit.PlaceLocal(go.transform, "Act7_ShutterHood", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "CaixaRoloPortaAco");

            // Folha corrugada real de 24 lâminas articuladas (móvel: SEM BatchingStatic!)
            var leaf = Act7BakedKit.PlaceLocal(go.transform, "Act7_BarShutter", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: false, customName: "FolhaPortaDeAco");
            Transform leafTr = leaf != null ? leaf.transform : go.transform;

            var blockCol = go.AddComponent<BoxCollider>();
            blockCol.center = new Vector3(0f, 1.45f, 0f);
            blockCol.size = new Vector3(3.92f, 2.90f, 0.45f);

            var obs = go.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.center = new Vector3(0f, 1.2f, 0f);
            obs.size = new Vector3(3.92f, 2.4f, 0.55f);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 3.5f;
            src.maxDistance = 54f;
            src.volume = 1.0f;

            var comp = go.AddComponent<Act7JammedShutter>();
            var so = new SerializedObject(comp);
            so.FindProperty("requiredCrowbar").objectReferenceValue = crowbarItem;
            so.FindProperty("shutterLeaf").objectReferenceValue = leafTr;
            var stages = so.FindProperty("stageLocalY");
            stages.arraySize = 4;
            stages.GetArrayElementAtIndex(0).floatValue = 0.0f;
            stages.GetArrayElementAtIndex(1).floatValue = 0.55f;
            stages.GetArrayElementAtIndex(2).floatValue = 1.22f;
            stages.GetArrayElementAtIndex(3).floatValue = 2.38f;
            so.FindProperty("blockingCollider").objectReferenceValue = blockCol;
            so.FindProperty("navObstacle").objectReferenceValue = obs;
            so.FindProperty("shutterAudio").objectReferenceValue = src;
            so.FindProperty("metalPryClip").objectReferenceValue = pryClip;
            so.FindProperty("rattleLockedClip").objectReferenceValue = rattleClip;
            so.FindProperty("noiseBurstRadius").floatValue = 48f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return comp;
        }

        private static void BuildFusePickup(Transform parent, Vector3 groundPos, ItemData item)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var host = Act7SceneSetup.Group(parent, "PontoFusivelOnibus");
            // Caixa de ferramentas real Cycles PBR + bancada de manutenção
            Act7BakedKit.Place(host, "Pallet", groundPos, -18f, 0.9f);
            Act7BakedKit.Place(host, "ToolBox", groundPos + new Vector3(0.32f, 0.14f, -0.15f), 22f, 1.0f, collider: false);
            MakePointLight(host, "LuzFusivel", groundPos + new Vector3(0f, 1.55f, 0f), new Color(1.0f, 0.78f, 0.30f), 10f, 8.5f, LightShadows.None);

            var pick = new GameObject("Pickup_FusivelIndustrial");
            pick.transform.SetParent(host, false);
            pick.transform.SetPositionAndRotation(groundPos + new Vector3(-0.12f, 0.17f, 0.10f), Quaternion.Euler(0f, 25f, 90f));
            if (interactableLayer >= 0) pick.layer = interactableLayer;

            // Fusível cartucho real Cycles PBR (FuseCartridge de Condo.fbx em escala ampliada para leitura imediata!)
            Act7BakedKit.PlaceLocal(pick.transform, "FuseCartridge", new Vector3(0f, -0.09f, 0f), Quaternion.identity, 2.2f, collider: false, batchStatic: false, customName: "FusivelCartuchoPBR");

            var col = pick.AddComponent<BoxCollider>();
            col.size = new Vector3(0.55f, 0.65f, 0.55f);

            var wp = pick.AddComponent<WorldItemPickup>();
            var so = new SerializedObject(wp);
            so.FindProperty("item").objectReferenceValue = item;
            so.FindProperty("interactionPrompt").stringValue = "Pegar fusível industrial";
            so.FindProperty("deactivateInsteadOfDestroy").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void BuildOrder0413LoreNote(Transform parent, Vector3 worldPos)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var go = new GameObject("LoreNote_Pedido0413");
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, -24f, 0f));
            if (interactableLayer >= 0) go.layer = interactableLayer;

            // Livro de ocorrências aberto real Cycles PBR (LogBook) sobre a mesa da guarita!
            Act7BakedKit.PlaceLocal(go.transform, "LogBook", Vector3.zero, Quaternion.Euler(0f, 90f, 0f), 1.15f, collider: false, batchStatic: false, customName: "ComprovantePedido0413");

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.52f, 0.28f, 0.56f);

            var note = go.AddComponent<LoreNote>();
            var so = new SerializedObject(note);
            so.FindProperty("noteId").stringValue = "act7.pedido0413";
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>2026-12-19: a caixa nova (Tripo) veio sem a placa "FORÇA / FUSÍVEL 60A" da original — volta como tinta gasta
        /// (textura com erosão, Textures/Act7/PowerBoxLabel.png) pintada na parede do fundo, acima das garras do fusível.</summary>
        private static void BuildPowerBoxLabel(Transform box)
        {
            const string texPath = "Assets/_Project/Textures/Act7/PowerBoxLabel.png";
            const string matPath = "Assets/_Project/Textures/Act7/PowerBoxLabel_Mat.mat";
            if (AssetImporter.GetAtPath(texPath) is TextureImporter ti && (!ti.alphaIsTransparency || ti.wrapMode != TextureWrapMode.Clamp))
            {
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            }
            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex == null) return;
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, matPath);
            }
            mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", new Color(0.82f, 0.80f, 0.76f, 1f));
            mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.45f); mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Smoothness", 0.15f); mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);

            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            q.name = "PlacaForcaFusivel60A";
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.transform.SetParent(box, false);
            // fundo interno da caixa (+Z local é a frente); quad olha para +Z → a face visível é a de trás do Quad, então gira 180°
            // fundo interno medido na própria malha: entre os vértices do miolo da abertura (|x - centro| < 0,15, y 0,08–0,16, metade de trás), o de z maior
            float zBack = 0.02f, xMid = 0f;
            var bm = Act7BakedKit.GetMesh("Act7_GatePowerBox");
            if (bm != null && bm.isReadable)
            {
                // a malha do Tripo não é centrada em x (porta aberta de um lado); z 0 = costas, z+ = frente: o meio é o da chapa de trás
                float bx0 = float.PositiveInfinity, bx1 = float.NegativeInfinity;
                foreach (var v in bm.vertices) if (v.z < 0.03f && v.y > -0.2f && v.y < 0.2f) { bx0 = Mathf.Min(bx0, v.x); bx1 = Mathf.Max(bx1, v.x); }
                xMid = float.IsInfinity(bx0) ? bm.bounds.center.x : (bx0 + bx1) * 0.5f;
                float best = float.NegativeInfinity;
                foreach (var v in bm.vertices)
                    if (Mathf.Abs(v.x - xMid) < 0.15f && v.y > 0.08f && v.y < 0.16f && v.z < 0.3f && v.z > best) best = v.z;
                if (!float.IsNegativeInfinity(best)) zBack = best + 0.004f;
            }
            q.transform.localPosition = new Vector3(xMid, 0.12f, zBack);
            System.IO.File.WriteAllText("Temp/PowerBoxLabel.txt", $"bounds {(bm != null ? bm.bounds.ToString("F3") : "null")} readable {(bm != null && bm.isReadable)} zBack {zBack:F3} xMid {xMid:F3}");
            q.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            q.transform.localScale = new Vector3(0.36f, 0.12f, 1f);
            var mr = q.GetComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        private static Act7PowerBox BuildPowerBox(
            Transform parent,
            Vector3 worldPos,
            ItemData fuseItem,
            Act7GateKeypad keypad,
            AudioClip insertClip)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var go = new GameObject("Act7_PowerBox");
            go.transform.SetParent(parent, false);
            // Yaw = 180 -> face frontal +Z local aponta para -Z mundo (de frente para quem chega no portão!)
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 180f, 0f));
            if (interactableLayer >= 0) go.layer = interactableLayer;

            Act7BakedKit.PlaceLocal(go.transform, "Act7_GatePowerBox", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "CaixaForcaIP65PBR");
            BuildPowerBoxLabel(go.transform);

            // Fusível cartucho real Cycles PBR encaixado nas garras de cobre dentro da caixa!
            var fuseVis = Act7BakedKit.PlaceLocal(go.transform, "FuseCartridge", new Vector3(0f, -0.09f, 0.115f), Quaternion.identity, 2.0f, collider: false, batchStatic: false, customName: "FusivelEncaixado");
            if (fuseVis == null)
            {
                fuseVis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                Object.DestroyImmediate(fuseVis.GetComponent<Collider>());
                fuseVis.transform.SetParent(go.transform, false);
            }

            var led = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Object.DestroyImmediate(led.GetComponent<Collider>());
            led.transform.SetParent(go.transform, false);
            led.transform.localPosition = new Vector3(0f, 0.21f, 0.205f);
            led.transform.localScale = Vector3.one * 0.055f;
            led.GetComponent<Renderer>().sharedMaterial = Act7SceneSetup.MakeMat("Act7PowerBoxLed", Color.red, 0.3f, Color.red * 1.8f);

            Light statusLight = MakePointLight(go.transform, "PowerBoxStatusLight", worldPos + new Vector3(0f, 0.2f, -0.45f), Color.red, 5.5f, 2.6f, LightShadows.None);

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.75f, 0.85f, 0.65f);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 1.5f;
            src.maxDistance = 18f;

            var comp = go.AddComponent<Act7PowerBox>();
            var so = new SerializedObject(comp);
            so.FindProperty("requiredFuse").objectReferenceValue = fuseItem;
            so.FindProperty("insertedFuseVisual").objectReferenceValue = fuseVis;
            so.FindProperty("statusLedRenderer").objectReferenceValue = led.GetComponent<Renderer>();
            so.FindProperty("statusLight").objectReferenceValue = statusLight;
            so.FindProperty("linkedKeypad").objectReferenceValue = keypad;
            so.FindProperty("boxAudio").objectReferenceValue = src;
            so.FindProperty("insertFuseClip").objectReferenceValue = insertClip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return comp;
        }

        private static Act7GateKeypad BuildGateKeypad(
            Transform parent,
            Vector3 worldPos,
            Act7ElectricGate gate,
            AudioClip beepClip,
            AudioClip unlockClip)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var go = new GameObject("Act7_GateKeypad");
            go.transform.SetParent(parent, false);
            // Yaw = 180 -> face frontal +Z local aponta para -Z mundo!
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, 180f, 0f));
            if (interactableLayer >= 0) go.layer = interactableLayer;

            Act7BakedKit.PlaceLocal(go.transform, "Act7_GateKeypad", Vector3.zero, Quaternion.identity, 1f, collider: false, batchStatic: true, customName: "TecladoBlindadoPBR");

            var screen = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Object.DestroyImmediate(screen.GetComponent<Collider>());
            screen.transform.SetParent(go.transform, false);
            screen.transform.localPosition = new Vector3(0f, 0.125f, 0.106f);
            screen.transform.localScale = new Vector3(0.165f, 0.042f, 0.010f);
            screen.GetComponent<Renderer>().sharedMaterial = Act7SceneSetup.MakeMat("Act7KeypadScreen", Color.black, 0.25f, Color.black);

            Light kpLight = MakePointLight(go.transform, "KeypadLight", worldPos + new Vector3(0f, 0.10f, -0.45f), new Color(1f, 0.72f, 0.18f), 5.0f, 2.8f, LightShadows.None);

            var col = go.AddComponent<BoxCollider>();
            col.size = new Vector3(0.62f, 0.72f, 0.62f);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 0.25f;
            src.minDistance = 2.0f;
            src.maxDistance = 18f;

            var comp = go.AddComponent<Act7GateKeypad>();
            var so = new SerializedObject(comp);
            so.FindProperty("correctCode").stringValue = "0413";
            so.FindProperty("startsPowered").boolValue = false;
            so.FindProperty("linkedGate").objectReferenceValue = gate;
            so.FindProperty("screenLedRenderer").objectReferenceValue = screen.GetComponent<Renderer>();
            so.FindProperty("keypadLight").objectReferenceValue = kpLight;
            so.FindProperty("keypadAudio").objectReferenceValue = src;
            so.FindProperty("keyBeepClip").objectReferenceValue = beepClip;
            so.FindProperty("unlockClip").objectReferenceValue = unlockClip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return comp;
        }

        private static Act7ElectricGate BuildElectricGate(Transform parent, Vector3 worldPos, AudioClip motorClip)
        {
            var go = new GameObject("Act7_ElectricGate");
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;

            // Folha real do portão industrial de correr Cycles PBR 2K (móvel: SEM BatchingStatic!)
            var leaf = Act7SceneSetup.Group(go.transform, "GateLeaf");
            Act7BakedKit.PlaceLocal(leaf, "Act7_SlidingGate", Vector3.zero, Quaternion.Euler(0f, 180f, 0f), 1.0f, collider: false, batchStatic: false, customName: "PortaoCorrerPBR");

            // Motor elétrico industrial Cycles PBR ao lado direito do portão
            Act7BakedKit.PlaceLocal(go.transform, "Act7_GateMotor", new Vector3(2.95f, 0f, -0.62f), Quaternion.Euler(0f, 180f, 0f), 1.0f, collider: true, batchStatic: true, customName: "MotorPortaoPBR");

            var beaconSpinner = Act7SceneSetup.Group(go.transform, "WarningBeaconSpinner");
            beaconSpinner.position = worldPos + new Vector3(0f, 3.92f, 0f);
            var lens = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(lens.GetComponent<Collider>());
            lens.transform.SetParent(beaconSpinner, false);
            lens.transform.localScale = new Vector3(0.22f, 0.16f, 0.22f);
            lens.GetComponent<Renderer>().sharedMaterial = Act7SceneSetup.MakeMat("Act7BeaconLens", new Color(0.95f, 0.56f, 0.08f), 0.2f, new Color(2.4f, 1.3f, 0.15f));

            Light warnLight = MakePointLight(beaconSpinner, "GateWarningLight", worldPos + new Vector3(0f, 4.10f, -0.45f), new Color(1.0f, 0.56f, 0.08f), 20f, 15f, LightShadows.None);

            var blockCol = go.AddComponent<BoxCollider>();
            blockCol.center = new Vector3(0f, 1.7f, 0f);
            blockCol.size = new Vector3(5.2f, 3.4f, 0.45f);

            var obs = go.AddComponent<NavMeshObstacle>();
            obs.carving = true;
            obs.center = new Vector3(0f, 1.5f, 0f);
            obs.size = new Vector3(5.2f, 3.0f, 0.65f);

            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 4.5f;
            src.maxDistance = 75f;
            src.volume = 1.0f;

            var comp = go.AddComponent<Act7ElectricGate>();
            var so = new SerializedObject(comp);
            so.FindProperty("gateLeaf").objectReferenceValue = leaf;
            so.FindProperty("openLocalOffset").vector3Value = new Vector3(-4.8f, 0f, 0f);
            so.FindProperty("openDuration").floatValue = 7.5f;
            so.FindProperty("passableProgress").floatValue = 0.56f;
            so.FindProperty("blockingCollider").objectReferenceValue = blockCol;
            so.FindProperty("navObstacle").objectReferenceValue = obs;
            so.FindProperty("warningBeaconLight").objectReferenceValue = warnLight;
            so.FindProperty("beaconSpinner").objectReferenceValue = beaconSpinner;
            so.FindProperty("beaconLensRenderer").objectReferenceValue = lens.GetComponent<Renderer>();
            so.FindProperty("motorAudio").objectReferenceValue = src;
            so.FindProperty("motorSlideClip").objectReferenceValue = motorClip;
            so.FindProperty("noiseBurstRadius").floatValue = 78f;
            so.ApplyModifiedPropertiesWithoutUndo();
            return comp;
        }

        // ------------------------------------------------------------------ Helpers de HideSpots, Portas Cycles PBR e Lenin

        private static void BuildHideSpotOuthouse(Transform parent, string name, Vector3 pos, float yaw, AudioClip openClip, AudioClip lockClip)
        {
            var host = Act7SceneSetup.Group(parent, name);
            host.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));

            // Casinha real Cycles PBR (Outhouse de VillageDetail.fbx — substitui os 5 cubos antigos!)
            Act7BakedKit.PlaceLocal(host, "Outhouse", Vector3.zero, Quaternion.identity, 1.18f, collider: false, batchStatic: true, customName: "CasinhaOuthousePBR");

            AddHideSpotComponent(host, "Esconder-se no quartinho", new Vector3(0f, 0.02f, -0.10f), new Vector3(0f, 0.02f, 1.65f),
                new Vector3(1.75f, 2.2f, 1.75f), null);
        }

        private static void BuildHideSpotCrate(Transform parent, string name, Vector3 pos, float yaw, GameObject coverPrefab, List<Transform> audit)
        {
            var host = Act7SceneSetup.Group(parent, name);
            host.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (coverPrefab != null)
            {
                var tr = Act7SceneSetup.PlacePrefabGrounded(host, coverPrefab, pos, yaw, 1.05f, 0f);
                if (tr != null) audit.Add(tr);
            }
            AddHideSpotComponent(host, "Esconder-se atrás da carga", new Vector3(0f, 0.02f, 0.15f), new Vector3(0f, 0.02f, 1.90f),
                new Vector3(1.9f, 1.75f, 1.9f), null);
        }

        private static void BuildHideSpotVehicle(Transform parent, string name, Vector3 pos, float yaw, GameObject carPrefab, List<Transform> audit)
        {
            var host = Act7SceneSetup.Group(parent, name);
            host.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (carPrefab != null)
            {
                var tr = Act7SceneSetup.PlacePrefabGrounded(host, carPrefab, pos, yaw, 1.0f, 0f);
                if (tr != null) audit.Add(tr);
            }
            AddHideSpotComponent(host, "Esconder-se no carro abandonado", new Vector3(0f, 0.02f, 0.25f), new Vector3(1.85f, 0.02f, 0.25f),
                new Vector3(2.2f, 1.65f, 3.4f), null);
        }

        private static void AddHideSpotComponent(Transform host, string prompt, Vector3 hideLocalPos, Vector3 extractLocalPos, Vector3 triggerSize, Door spotDoor)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var triggerGo = new GameObject("HideSpotTrigger");
            triggerGo.transform.SetParent(host, false);
            triggerGo.transform.localPosition = new Vector3(0f, triggerSize.y * 0.5f, 0f);
            if (interactableLayer >= 0) triggerGo.layer = interactableLayer;

            var col = triggerGo.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = triggerSize;

            var hideTr = Act7SceneSetup.Group(host, "HidePosition");
            hideTr.localPosition = hideLocalPos;
            hideTr.localRotation = Quaternion.identity;

            var extTr = Act7SceneSetup.Group(host, "ExtractionPoint");
            extTr.localPosition = extractLocalPos;

            var hs = triggerGo.AddComponent<HideSpot>();
            var so = new SerializedObject(hs);
            so.FindProperty("interactionPrompt").stringValue = prompt;
            so.FindProperty("hidePosition").objectReferenceValue = hideTr;
            so.FindProperty("maxYawAngle").floatValue = 52f;
            so.FindProperty("maxPitchAngle").floatValue = 28f;
            so.FindProperty("cameraOnlyMode").boolValue = false;
            so.FindProperty("spotDoor").objectReferenceValue = spotDoor;
            so.FindProperty("extractionPoint").objectReferenceValue = extTr;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Cria porta real articulada usando <c>DoorFrame</c> + <c>DoorLeaf</c> ou <c>SteelDoor</c> Cycles PBR, com <c>NavMeshModifier.ignoreFromBuild = true</c>.</summary>
        private static Door CreateBakedDoor(
            Transform parent,
            string name,
            Vector3 centerPos,
            float facingYaw,
            float openAngle,
            bool startOpen,
            bool locked,
            bool useSteelDoor,
            AudioClip openClip,
            AudioClip lockedClip,
            float scale = 1.15f,
            bool fitWallCenter = false)
        {
            int interactableLayer = LayerMask.NameToLayer("Interactable");
            var root = Act7SceneSetup.Group(parent, name + "_Assembly");
            root.SetPositionAndRotation(centerPos, Quaternion.Euler(0f, facingYaw, 0f));

            // Batente estático Cycles PBR (sem collider para não estreitar a passagem da NavMesh)
            // fitWallCenter: batente (18 cm de fundo) centrado na espessura da parede e a folha dentro dele
            Act7BakedKit.PlaceLocal(root, "DoorFrame", new Vector3(0f, 0f, fitWallCenter ? 0.09f * scale : -0.06f), Quaternion.identity, scale, collider: false, batchStatic: true, customName: "BatentePBR");

            var hinge = new GameObject(name);
            hinge.transform.SetParent(root, false);
            // DoorLeaf em Unity vai de 0..+0.96 (dobradiça à esquerda x=-0.55); SteelDoor vai de -0.96..0 (dobradiça à direita x=+0.55)
            hinge.transform.localPosition = new Vector3((useSteelDoor ? 0.478f : -0.478f) * scale, 0f, 0f);
            hinge.transform.localRotation = Quaternion.identity;
            if (interactableLayer >= 0) hinge.layer = interactableLayer;

            string leafMesh = useSteelDoor ? "SteelDoor" : "DoorLeaf";
            var leaf = Act7BakedKit.PlaceLocal(hinge.transform, leafMesh, Vector3.zero, Quaternion.identity, scale, collider: true, batchStatic: false, customName: "Leaf");
            if (leaf != null)
            {
                if (interactableLayer >= 0) leaf.layer = interactableLayer;
                var navMod = leaf.AddComponent<NavMeshModifier>();
                navMod.ignoreFromBuild = true;
            }

            var src = hinge.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.spatialBlend = 1f;
            src.minDistance = 1.5f;
            src.maxDistance = 16f;

            var door = hinge.AddComponent<Door>();
            var so = new SerializedObject(door);
            so.FindProperty("isLocked").boolValue = locked;
            so.FindProperty("startOpen").boolValue = startOpen;
            so.FindProperty("openAngle").floatValue = useSteelDoor ? -openAngle : openAngle;
            so.FindProperty("autoCloseBehind").boolValue = false;
            so.FindProperty("audioSource").objectReferenceValue = src;
            so.FindProperty("openClip").objectReferenceValue = openClip;
            so.FindProperty("closeClip").objectReferenceValue = openClip;
            so.FindProperty("lockedClip").objectReferenceValue = lockedClip;
            so.ApplyModifiedPropertiesWithoutUndo();
            return door;
        }

        /// <summary>Clipe "levantar do chão" do Lenin carbonizado (Meshy text-to-motion aplicado ao rig dele):
        /// Humanoid com o avatar do modelo, sem loop, raiz presa (altura/rotação/posição assadas na pose).</summary>
        public static AnimationClip EnsureCharredGetUpClip(StringBuilder log)
            => EnsureCharredClip("LeninCharred_GetUp.fbx", "LeninGetUp", loop: false, log);

        /// <summary>Caminhada mancando (Meshy, ação 645 "Limping Walk" in-place) no rig do Lenin carbonizado, em loop.</summary>
        public static AnimationClip EnsureCharredLimpWalkClip(StringBuilder log)
            => EnsureCharredClip("LeninCharred_LimpWalk.fbx", "LeninLimpWalk", loop: true, log);

        private static AnimationClip EnsureCharredClip(string file, string clipName, bool loop, StringBuilder log)
        {
            const string dir = "Assets/_Project/Models/Act7/LeninCharred";
            string path = dir + "/" + file;
            var imp = AssetImporter.GetAtPath(path) as ModelImporter;
            if (imp == null) { log.AppendLine($"Lenin {clipName}: FBX ausente"); return null; }
            var srcAvatar = AssetDatabase.LoadAllAssetsAtPath(dir + "/LeninCharred.fbx").OfType<Avatar>().FirstOrDefault();
            bool changed = false;
            if (imp.animationType != ModelImporterAnimationType.Human) { imp.animationType = ModelImporterAnimationType.Human; changed = true; }
            if (srcAvatar != null && (imp.avatarSetup != ModelImporterAvatarSetup.CopyFromOther || imp.sourceAvatar != srcAvatar))
            { imp.avatarSetup = ModelImporterAvatarSetup.CopyFromOther; imp.sourceAvatar = srcAvatar; changed = true; }
            if (imp.materialImportMode != ModelImporterMaterialImportMode.None) { imp.materialImportMode = ModelImporterMaterialImportMode.None; changed = true; }
            if (!imp.importAnimation) { imp.importAnimation = true; changed = true; }
            var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
            if (clips.Length > 0)
            {
                var c = clips[0];
                if (c.name != clipName || c.loopTime != loop || !c.lockRootRotation || !c.lockRootHeightY || !c.lockRootPositionXZ || c.keepOriginalPositionY)
                {
                    c.name = clipName; c.loopTime = loop;
                    c.lockRootRotation = true; c.keepOriginalOrientation = true;
                    c.lockRootHeightY = true; c.keepOriginalPositionY = true;   // caído no chão: altura original do clipe
                    c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                    imp.clipAnimations = new[] { c };
                    changed = true;
                }
            }
            if (changed) imp.SaveAndReimport();
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(a => !a.name.StartsWith("__preview__"));
            log.AppendLine($"Lenin {clipName}: {(clip != null ? $"{clip.name} {clip.length:0.0}s humano={clip.isHumanMotion}" : "SEM CLIPE")}");
            return clip;
        }

        /// <summary>Instancia o Lenin carbonizado (humanoide + AntagonistFSM + material), 1,85 m, pés no chão local.</summary>
        public static Animator InstantiateCharredLenin(Transform parent, StringBuilder log)
        {
            const string dir = "Assets/_Project/Models/Act7/LeninCharred";
            const string fbx = dir + "/LeninCharred.fbx";
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
            if (prefab == null) { log.AppendLine("Lenin carbonizado: FBX ausente"); return null; }
            EnsureCharredImport(dir, fbx, log);
            var body = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent.gameObject.scene);
            body.name = "LeninCharredBody";
            body.transform.SetParent(parent, false);
            body.transform.localPosition = Vector3.zero; body.transform.localRotation = Quaternion.identity; body.transform.localScale = Vector3.one;
            var cm = AssetDatabase.LoadAssetAtPath<Material>(dir + "/LeninCharred.mat");
            foreach (var r in body.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterial = cm; r.shadowCastingMode = ShadowCastingMode.On; }
            var anim = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
            anim.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animation/Controllers/AntagonistFSM.controller");
            anim.avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            anim.applyRootMotion = false;
            anim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            anim.Rebind();
            var head = anim.GetBoneTransform(HumanBodyBones.Head);
            if (head != null)
            {
                float hh = head.position.y - parent.position.y;
                if (hh > 0.05f) body.transform.localScale *= 1.62f / hh;
            }
            Bounds bb = Act7SceneSetup.ComputeBounds(body);
            if (bb.size.sqrMagnitude > 0.001f) body.transform.position += Vector3.up * (parent.position.y - bb.min.y);
            return anim;
        }

        /// <summary>Importa o Lenin carbonizado como Humanoid (anima com o AntagonistFSM) e monta o material URP
        /// com os mapas PBR da Meshy (MetallicSmoothness gerado por Blender/make_lenin_charred_ms.py).</summary>
        private static void EnsureCharredImport(string dir, string fbx, StringBuilder log)
        {
            var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
            if (imp.animationType != ModelImporterAnimationType.Human || imp.materialImportMode != ModelImporterMaterialImportMode.None)
            {
                imp.animationType = ModelImporterAnimationType.Human;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.importAnimation = false;
                imp.materialImportMode = ModelImporterMaterialImportMode.None;
                imp.SaveAndReimport();
            }
            foreach (var (name, normal, srgb) in new[] { ("base_color", false, true), ("normal", true, false), ("MetallicSmoothness", false, false) })
            {
                string p = $"{dir}/LeninCharred_{name}.png";
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool ch = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; ch = true; }
                if (!normal && ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; ch = true; }
                if (ti.anisoLevel != 4) { ti.anisoLevel = 4; ch = true; }
                if (ch) ti.SaveAndReimport();
            }
            string matPath = $"{dir}/LeninCharred.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
            mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/LeninCharred_base_color.png"));
            mat.SetColor("_BaseColor", new Color(0.72f, 0.68f, 0.66f));   // mais carvão, menos cinza sob a lanterna
            mat.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/LeninCharred_normal.png"));
            mat.SetFloat("_BumpScale", 1.2f); mat.EnableKeyword("_NORMALMAP");
            mat.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/LeninCharred_MetallicSmoothness.png"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 0.65f);
            EditorUtility.SetDirty(mat);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Avatar>().FirstOrDefault();
            log.AppendLine($"Lenin carbonizado: avatar {(avatar != null && avatar.isValid && avatar.isHuman ? "humanoide OK" : "INVÁLIDO")}");
        }

        private static Act7SlumStalkerController BuildLeninStalker(
            Transform systemsGroup,
            Transform root,
            PlayerController pc,
            AudioClip injuredBreathClip,
            AudioClip doorOpenClip,
            StringBuilder log)
        {
            int antagonistLayer = LayerMask.NameToLayer("Antagonist");
            int playerLayer = LayerMask.NameToLayer("Player");
            int defaultLayer = 0;
            int generalLayer = LayerMask.NameToLayer("GeneralObjects");
            int extLayer = LayerMask.NameToLayer("Exterior");

            var leninGo = new GameObject("Act7_LeninStalker");
            leninGo.transform.SetParent(root, false);
            leninGo.transform.position = new Vector3(70.0f, 0.02f, 200.0f);
            leninGo.tag = "Antagonist";
            if (antagonistLayer >= 0) leninGo.layer = antagonistLayer;

            // 2026-12-08: o Lenin do Ato 7 é um MODELO NOVO (Meshy: esquelético e carbonizado, restos do casaco
            // queimado) — Models/Act7/LeninCharred. Os Atos 5/6 seguem com o Lenin.fbx.
            const string CharredDir = "Assets/_Project/Models/Act7/LeninCharred";
            const string CharredFbx = CharredDir + "/LeninCharred.fbx";
            bool charred = AssetDatabase.LoadAssetAtPath<GameObject>(CharredFbx) != null;
            if (charred) EnsureCharredImport(CharredDir, CharredFbx, log);
            string bodyFbx = charred ? CharredFbx : "Assets/_Project/Models/Lenin.fbx";
            var leninFbx = AssetDatabase.LoadAssetAtPath<GameObject>(bodyFbx);
            var fsmCtrl = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>("Assets/_Project/Animation/Controllers/AntagonistFSM.controller");
            var avatar = AssetDatabase.LoadAllAssetsAtPath(bodyFbx).OfType<Avatar>().FirstOrDefault();

            Animator bodyAnim = null;
            if (leninFbx != null)
            {
                var body = (GameObject)PrefabUtility.InstantiatePrefab(leninFbx, leninGo.scene);
                body.name = "LeninBody";
                if (charred)
                {
                    var cm = AssetDatabase.LoadAssetAtPath<Material>(CharredDir + "/LeninCharred.mat");
                    foreach (var r in body.GetComponentsInChildren<Renderer>(true)) r.sharedMaterial = cm;
                }
                body.transform.SetParent(leninGo.transform, false);
                body.transform.localPosition = Vector3.zero;
                body.transform.localRotation = Quaternion.identity;
                body.transform.localScale = charred ? Vector3.one : Vector3.one * 146.35f;

                bodyAnim = body.GetComponent<Animator>() ?? body.AddComponent<Animator>();
                bodyAnim.runtimeAnimatorController = fsmCtrl;
                bodyAnim.avatar = avatar;
                bodyAnim.applyRootMotion = false;
                bodyAnim.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                bodyAnim.Rebind();

                var head = bodyAnim.GetBoneTransform(HumanBodyBones.Head);
                if (head != null)
                {
                    float hh = head.position.y - leninGo.transform.position.y;
                    if (hh > 0.05f) body.transform.localScale *= (charred ? 1.62f : 1.65f) / hh;   // o carbonizado é curvado/magro: cabeça um pouco mais baixa
                }
                Bounds bb = Act7SceneSetup.ComputeBounds(body);
                if (bb.size.sqrMagnitude > 0.001f)
                    body.transform.position += Vector3.up * (leninGo.transform.position.y - bb.min.y);

                foreach (var t in body.GetComponentsInChildren<Transform>(true))
                    if (antagonistLayer >= 0) t.gameObject.layer = antagonistLayer;

                // 2026-12-08: sem o saco do Dr. Salvador no Ato 7 — o saco queimou no acidente do carro e o rosto
                // queimado fica exposto (material Lenin_Burned aplicado por Act7TextureRealism.LeninBurned).
            }

            var agent = leninGo.AddComponent<NavMeshAgent>();
            agent.radius = 0.36f;
            agent.height = 1.80f;
            agent.speed = 1.65f;
            agent.angularSpeed = 280f;
            agent.acceleration = 8f;
            agent.stoppingDistance = 0.35f;

            var eyeTr = Act7SceneSetup.Group(leninGo.transform, "EyePosition");
            eyeTr.localPosition = new Vector3(0f, 1.60f, 0.12f);

            // Rotas amplas de patrulha contornando o quarteirão central do Cortiço e os containers do Ferro-Velho
            var routesRoot = Act7SceneSetup.Group(root, "Act7_LeninRoutes");
            // 2026-12-10: pontos dentro das vielas novas do Cortiço (Act7CorticoAlleys)
            Transform z2Spawn = MakeSpawnPoint(routesRoot, "Lenin_Z2_Spawn", new Vector3(77.6f, 0.02f, 199.0f), 180f);
            Transform[] z2Points =
            {
                MakeSpawnPoint(routesRoot, "Z2_WP0", new Vector3(77.6f, 0.02f, 199.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z2_WP1", new Vector3(77.6f, 0.02f, 169.3f), 0f),
                MakeSpawnPoint(routesRoot, "Z2_WP2", new Vector3(49.5f, 0.02f, 160.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z2_WP3", new Vector3(34.75f, 0.02f, 175.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z2_WP4", new Vector3(34.75f, 0.02f, 203.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z2_WP5", new Vector3(50.0f, 0.02f, 208.0f), 0f),
            };

            Transform z3Spawn = MakeSpawnPoint(routesRoot, "Lenin_Z3_Spawn", new Vector3(26.0f, 0.02f, 324.0f), 120f);
            Transform[] z3Points =
            {
                MakeSpawnPoint(routesRoot, "Z3_WP0", new Vector3(26.0f, 0.02f, 324.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z3_WP1", new Vector3(52.0f, 0.02f, 329.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z3_WP2", new Vector3(74.0f, 0.02f, 320.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z3_WP3", new Vector3(66.0f, 0.02f, 286.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z3_WP4", new Vector3(50.0f, 0.02f, 274.0f), 0f),
                MakeSpawnPoint(routesRoot, "Z3_WP5", new Vector3(28.0f, 0.02f, 280.0f), 0f),
            };
            Transform shadowStop = MakeSpawnPoint(routesRoot, "Lenin_PrecinctShadowStop", new Vector3(50.0f, 0.02f, 354.0f), 0f);

            var patrol = leninGo.AddComponent<PatrolBehavior>();
            var patSo = new SerializedObject(patrol);
            SetObjArray(patSo.FindProperty("patrolPoints"), z2Points);
            patSo.FindProperty("patrolSpeed").floatValue = 1.65f;
            patSo.FindProperty("minWaitTime").floatValue = 2.6f;
            patSo.FindProperty("maxWaitTime").floatValue = 4.2f;
            patSo.ApplyModifiedPropertiesWithoutUndo();

            var vision = leninGo.AddComponent<AIVision>();
            var visSo = new SerializedObject(vision);
            visSo.FindProperty("playerTransform").objectReferenceValue = pc != null ? pc.transform : null;
            visSo.FindProperty("viewAngle").floatValue = 68f;
            visSo.FindProperty("viewRadius").floatValue = 13.5f;
            visSo.FindProperty("eyePosition").objectReferenceValue = eyeTr;
            visSo.FindProperty("playerMask").intValue = playerLayer >= 0 ? (1 << playerLayer) : ~0;
            int obsMask = (1 << defaultLayer);
            if (generalLayer >= 0) obsMask |= (1 << generalLayer);
            if (extLayer >= 0) obsMask |= (1 << extLayer);
            visSo.FindProperty("obstacleMask").intValue = obsMask;
            visSo.FindProperty("lightSpotRadius").floatValue = 23f;
            visSo.FindProperty("lightViewAngle").floatValue = 195f;
            visSo.ApplyModifiedPropertiesWithoutUndo();

            var hearing = leninGo.AddComponent<AIHearing>();
            var hearSo = new SerializedObject(hearing);
            hearSo.FindProperty("playerNoise").objectReferenceValue = pc != null ? pc.GetComponent<PlayerNoise>() : null;
            hearSo.ApplyModifiedPropertiesWithoutUndo();

            var ai = leninGo.AddComponent<AntagonistAI>();
            var aiSo = new SerializedObject(ai);
            aiSo.FindProperty("agent").objectReferenceValue = agent;
            aiSo.FindProperty("patrol").objectReferenceValue = patrol;
            aiSo.FindProperty("vision").objectReferenceValue = vision;
            aiSo.FindProperty("hearing").objectReferenceValue = hearing;
            aiSo.FindProperty("playerController").objectReferenceValue = pc;
            aiSo.FindProperty("patrolSpeed").floatValue = 1.65f;
            aiSo.FindProperty("suspiciousSpeed").floatValue = 2.40f;
            aiSo.FindProperty("chaseSpeed").floatValue = 3.22f;
            aiSo.FindProperty("investigationLookTime").floatValue = 2.8f;
            aiSo.FindProperty("searchDuration").floatValue = 7.5f;
            aiSo.FindProperty("chaseMemory").floatValue = 4.0f;
            aiSo.FindProperty("attackRange").floatValue = 1.55f;
            aiSo.FindProperty("animator").objectReferenceValue = bodyAnim;
            aiSo.FindProperty("micHearingRadius").floatValue = 30f;
            aiSo.ApplyModifiedPropertiesWithoutUndo();

            var pullOut = leninGo.AddComponent<HideSpotPullOut>();
            var poSo = new SerializedObject(pullOut);
            poSo.FindProperty("antagonistAI").objectReferenceValue = ai;
            poSo.FindProperty("animator").objectReferenceValue = bodyAnim;
            poSo.FindProperty("doorOpenSound").objectReferenceValue = doorOpenClip;
            poSo.ApplyModifiedPropertiesWithoutUndo();

            var capture = leninGo.AddComponent<KillerCapture>();
            var capSo = new SerializedObject(capture);
            capSo.FindProperty("useAIEvent").boolValue = true;
            capSo.FindProperty("antagonistAI").objectReferenceValue = ai;
            capSo.FindProperty("pullOut").objectReferenceValue = pullOut;
            capSo.ApplyModifiedPropertiesWithoutUndo();

            // 2026-12-11: presença sombria — luzes falham perto dele, isqueiro engasga, tela fecha, corpo fumega
            var dread = leninGo.AddComponent<Act7KillerDread>();
            var drSo = new SerializedObject(dread);
            drSo.FindProperty("ai").objectReferenceValue = ai;
            drSo.FindProperty("body").objectReferenceValue = bodyAnim;
            drSo.FindProperty("smokeMat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSmoke.mat");
            drSo.FindProperty("emberMat").objectReferenceValue = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/FireSpark.mat");
            // som: drone de presença (ElevenLabs, 2026-12-11) + crepitar das brasas (fogo dos barris filtrado)
            drSo.FindProperty("droneClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_Lenin_PresenceDrone.wav");
            drSo.FindProperty("crackleClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_Lenin_EmberCrackle.wav");
            drSo.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("Lenin: presença sombria (Act7KillerDread) — luzes falham num raio de 11 m, isqueiro engasga, tela fecha, corpo fumega; drone + crepitar de brasa.");

            var breathGo = new GameObject("LeninInjuredBreathAudio");
            breathGo.transform.SetParent(leninGo.transform, false);
            breathGo.transform.localPosition = new Vector3(0f, 1.55f, 0f);
            var breathSrc = breathGo.AddComponent<AudioSource>();
            breathSrc.playOnAwake = false;
            breathSrc.loop = true;
            breathSrc.spatialBlend = 1f;
            breathSrc.minDistance = 2.8f;
            breathSrc.maxDistance = 30f;
            breathSrc.rolloffMode = AudioRolloffMode.Logarithmic;
            breathSrc.volume = 0.80f;
            breathSrc.clip = injuredBreathClip;

            var ctrlGo = new GameObject("Act7SlumStalkerController");
            ctrlGo.transform.SetParent(systemsGroup, false);
            var ctrl = ctrlGo.AddComponent<Act7SlumStalkerController>();
            var cSo = new SerializedObject(ctrl);
            cSo.FindProperty("leninRoot").objectReferenceValue = leninGo;
            cSo.FindProperty("antagonistAI").objectReferenceValue = ai;
            cSo.FindProperty("patrolBehavior").objectReferenceValue = patrol;
            cSo.FindProperty("navAgent").objectReferenceValue = agent;
            cSo.FindProperty("killerCapture").objectReferenceValue = capture;
            cSo.FindProperty("injuredBreathSource").objectReferenceValue = breathSrc;
            cSo.FindProperty("injuredBreathLoop").objectReferenceValue = injuredBreathClip;
            cSo.FindProperty("zone2SpawnPoint").objectReferenceValue = z2Spawn;
            SetObjArray(cSo.FindProperty("zone2PatrolPoints"), z2Points);
            cSo.FindProperty("zone3SpawnPoint").objectReferenceValue = z3Spawn;
            SetObjArray(cSo.FindProperty("zone3PatrolPoints"), z3Points);
            cSo.FindProperty("precinctShadowStandPoint").objectReferenceValue = shadowStop;
            cSo.FindProperty("injuredPatrolSpeed").floatValue = 1.65f;
            cSo.ApplyModifiedPropertiesWithoutUndo();

            leninGo.SetActive(false);
            return ctrl;
        }

        // ------------------------------------------------------------------ Helpers de Iluminação, Prefabs e Dados

        private static void PlaceBakedStreetLamp(Transform parent, Vector3 pos, float yaw, Color color, float range, float intensity, LightShadows shadows)
        {
            Act7BakedKit.Place(parent, "StreetLamp", pos, yaw, 1.0f, collider: true, batchStatic: true);
            Vector3 bulbOffset = Quaternion.Euler(0f, yaw, 0f) * new Vector3(-1.30f, 6.70f, 0f);
            if (shadows != LightShadows.None)
                MakeDownSpotLight(parent, "StreetLampSpot", pos + bulbOffset, color, range, intensity * 1.9f, 126f, shadows);
            else
                MakePointLight(parent, "StreetLampLight", pos + bulbOffset, color, range, intensity, LightShadows.None);
        }

        private static Transform PlaceBcgApt(Transform parent, List<GameObject> pool, int idx, Vector3 pos, float yaw, float scale)
        {
            if (pool == null || pool.Count == 0) return null;
            var prefab = pool[idx % pool.Count];
            if (prefab == null) return null;
            var tr = Act7SceneSetup.PlacePrefabGrounded(parent, prefab, pos, yaw, scale, 0f);
            if (tr != null) Act7PbrFactory.SanitizeAndEnhanceBcg(tr.gameObject);
            return tr;
        }

        private static void PlacePuddle(Transform parent, Vector3 pos, float sx, float sz, float yaw, Material mat)
        {
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Object.DestroyImmediate(q.GetComponent<Collider>());
            q.name = "PocaChuvaPeriferia";
            q.transform.SetParent(parent, false);
            q.transform.position = pos;
            q.transform.rotation = Quaternion.Euler(90f, yaw, 0f);
            q.transform.localScale = new Vector3(sx, sz, 1f);
            q.GetComponent<Renderer>().sharedMaterial = mat;
        }

        private static Light MakeDownSpotLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity, float spotAngle, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(90f, 0f, 0f));
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot;
            l.spotAngle = spotAngle;
            l.innerSpotAngle = spotAngle * 0.45f;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows;
            if (shadows != LightShadows.None)
            {
                l.shadowBias = 0.05f;
                l.shadowNormalBias = 0.35f;
            }
            return l;
        }

        private static Material MakeRadialWaterGlowMaterial()
        {
            string texPath = "Assets/_Project/Materials/Act7/Act7PuddleRadialGlow.png";
            if (!File.Exists(texPath))
            {
                const int N = 128;
                var tex = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                {
                    for (int x = 0; x < N; x++)
                    {
                        float u = ((x + 0.5f) / N - 0.5f) * 2f;
                        float v = ((y + 0.5f) / N - 0.5f) * 2f;
                        float r = Mathf.Sqrt(u * u + v * v);
                        float core = Mathf.Pow(Mathf.Clamp01(1f - r), 2.4f);
                        float halo = Mathf.Pow(Mathf.Clamp01(1f - r * 0.96f), 4.5f) * 0.65f;
                        float a = Mathf.Clamp01(core + halo);
                        px[y * N + x] = new Color32(140, 210, 255, (byte)Mathf.RoundToInt(a * 215f));
                    }
                }
                tex.SetPixels32(px);
                tex.Apply(false, false);
                File.WriteAllBytes(texPath, tex.EncodeToPNG());
                Object.DestroyImmediate(tex);
                AssetDatabase.ImportAsset(texPath, ImportAssetOptions.ForceUpdate);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter ti)
                {
                    ti.alphaIsTransparency = true;
                    ti.wrapMode = TextureWrapMode.Clamp;
                    ti.SaveAndReimport();
                }
            }

            string matPath = "Assets/_Project/Materials/Act7/Act7PuddleArcGlow.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            Shader sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, matPath);
            }
            else if (m.shader != sh) m.shader = sh;

            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", new Color(0.45f, 0.78f, 1.0f, 0.90f));
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.SetVector("_CameraFadeParams", new Vector4(0f, 1f, 0f, 0f));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = 3045;
            m.SetShaderPassEnabled("ShadowCaster", false);
            EditorUtility.SetDirty(m);
            return m;
        }

        private static void MakeFloorSlab(Transform parent, string name, Vector3 topCenter, Vector3 size, Material mat, float tilesPerMeter)
        {
            Act7PbrFactory.TiledBox(parent, name, topCenter - Vector3.up * (size.y * 0.5f), size, mat, tilesPerMeter, 0f, collider: true);
        }

        private static bool PlaceBarMeshy(Transform parent, string part, string goName, Vector3 worldPos, float yaw, List<Transform> audit)
        {
            if (!Act7BakedKit.HasMeshyPart(part)) return false;
            var go = Act7BakedKit.PlaceMeshyPart(parent, part, parent.InverseTransformPoint(worldPos),
                Quaternion.Inverse(parent.rotation) * Quaternion.Euler(0f, yaw, 0f), Vector3.one, goName, batchStatic: true);
            go.AddComponent<BoxCollider>();
            audit.Add(go.transform);
            return true;
        }

        private static void PlaceOptionalProp(Transform parent, GameObject prefab, Vector3 pos, float yaw, float scale, float groundY, List<Transform> audit)
        {
            if (prefab == null) return;
            var tr = Act7SceneSetup.PlacePrefabGrounded(parent, prefab, pos, yaw, scale, groundY);
            if (tr != null) audit.Add(tr);
        }

        private static Light MakePointLight(Transform parent, string name, Vector3 worldPos, Color color, float range, float intensity, LightShadows shadows)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = worldPos;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = color;
            l.range = range;
            l.intensity = intensity;
            l.shadows = shadows;
            if (shadows != LightShadows.None)
            {
                l.shadowBias = 0.05f;
                l.shadowNormalBias = 0.35f;
            }
            return l;
        }

        private static void MakeWorldText(Transform parent, string name, string content, Vector3 worldPos, Quaternion rot, Vector2 size, float fontSize, Color color)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, rot);
            var tmp = go.AddComponent<TextMeshPro>();
            tmp.text = content;
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.color = color;
            tmp.fontStyle = FontStyles.Bold;
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.9f;
            tmp.fontSizeMax = fontSize;
            tmp.rectTransform.sizeDelta = size;
        }

        private static Act7ZoneTrigger MakeZoneTrigger(Transform parent, string name, string id, Vector3 center, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = center;
            var col = go.AddComponent<BoxCollider>();
            col.isTrigger = true;
            col.size = size;
            var trig = go.AddComponent<Act7ZoneTrigger>();
            var so = new SerializedObject(trig);
            so.FindProperty("triggerId").stringValue = id;
            so.FindProperty("oneShot").boolValue = true;
            so.ApplyModifiedPropertiesWithoutUndo();
            return trig;
        }

        private static Transform MakeSpawnPoint(Transform parent, string name, Vector3 pos, float yaw)
        {
            var tr = Act7SceneSetup.Group(parent, name);
            tr.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            return tr;
        }

        private static void EnsureGameOverManager(Transform systemsGroup, Scene scene, StringBuilder log)
        {
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/GameOver.prefab");
            if (prefab != null)
            {
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
                inst.transform.SetParent(systemsGroup, false);
                log.AppendLine("[Act7SlumsBuilder] GameOver.prefab instanciado em Finale.unity.");
            }
            else
            {
                var go = new GameObject("GameOver", typeof(GameOverManager));
                go.transform.SetParent(systemsGroup, false);
                log.AppendLine("[Act7SlumsBuilder] GameOverManager criado diretamente.");
            }
        }

        private static ItemData EnsureItemAsset(string fileName, string displayName, string desc)
        {
            string path = $"{DataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<ItemData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<ItemData>();
                AssetDatabase.CreateAsset(asset, path);
            }
            var so = new SerializedObject(asset);
            so.FindProperty("displayName").stringValue = displayName;
            so.FindProperty("description").stringValue = desc;
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static DialogueData EnsureDialogueAsset(string fileName, (string speaker, string text, float extra)[] lines)
        {
            string path = $"{DataDir}/{fileName}.asset";
            var asset = AssetDatabase.LoadAssetAtPath<DialogueData>(path);
            if (asset == null)
            {
                asset = ScriptableObject.CreateInstance<DialogueData>();
                AssetDatabase.CreateAsset(asset, path);
            }
            var so = new SerializedObject(asset);
            var prop = so.FindProperty("lines");
            prop.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                var el = prop.GetArrayElementAtIndex(i);
                el.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                el.FindPropertyRelative("text").stringValue = lines[i].text;
                el.FindPropertyRelative("extraHold").floatValue = lines[i].extra;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(asset);
            return asset;
        }

        private static void EnsureOrder0413LoreEntry(StringBuilder log)
        {
            var catalog = AssetDatabase.LoadAssetAtPath<LoreCatalog>("Assets/_Project/Resources/LoreCatalog.asset");
            if (catalog == null) return;

            var so = new SerializedObject(catalog);
            var entries = so.FindProperty("entries");
            int idx = -1;
            for (int i = 0; i < entries.arraySize; i++)
            {
                if (entries.GetArrayElementAtIndex(i).FindPropertyRelative("id").stringValue == "act7.pedido0413")
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0)
            {
                idx = entries.arraySize;
                entries.arraySize++;
            }
            var el = entries.GetArrayElementAtIndex(idx);
            el.FindPropertyRelative("id").stringValue = "act7.pedido0413";
            el.FindPropertyRelative("act").intValue = (int)GameAct.ActFinal;
            el.FindPropertyRelative("title").stringValue = "Comprovante — Lote 04";
            el.FindPropertyRelative("body").stringValue =
                "PEDIDO Nº 0413 — ENTREGA FINAL\n" +
                "VEÍCULO: KTR-0958 · DESTINO: 4º DP\n" +
                "CÓDIGO DO PORTÃO NORTE: 0413\n\n" +
                "Há manchas frescas de sangue na margem do papel.\n" +
                "“NÃO ABRA PARA ESTRANHOS.”";
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(catalog);
            log.AppendLine("[Act7SlumsBuilder] Entrada 'act7.pedido0413' garantida no LoreCatalog.");
        }

        private static void SetObjArray<T>(SerializedProperty prop, T[] arr) where T : Object
        {
            if (prop == null) return;
            prop.arraySize = arr != null ? arr.Length : 0;
            if (arr == null) return;
            for (int i = 0; i < arr.Length; i++)
                prop.GetArrayElementAtIndex(i).objectReferenceValue = arr[i];
        }
    }
}
