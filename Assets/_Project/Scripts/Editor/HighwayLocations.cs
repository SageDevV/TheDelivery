using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.Act6;
using TheDelivery.AI;
using TheDelivery.Narrative;
using TMPro;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using static TheDelivery.EditorTools.SurfaceTextureGen;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 6, FASES 2–4 (2026-12-01): monta os três lugares que a Clear atravessa a pé, chamado pelo <see cref="HighwaySetup"/>:
    ///   CONDOMÍNIO (Residencial Mirante) — muro, portão de correr elétrico, guarita (gaveta com o fusível, caderno),
    ///     quadro de luz (GERAL sem fusível), 6 casas: a 7 acesa (interfone, cortina acesa, o morador varrendo o quintal), a 3 obra parada e trancada.
    ///   VILA VELHA DE SÃO BENTO — casas de taipa, igrejinha (São Bento, Meshy), galpão de redes, cais podre, canoa (Meshy),
    ///     a casa do vigia (chave no prego, bilhete, lampião); armários-esconderijo; o LENIN (copiado da cena Escape) com
    ///     patrulha e NavMesh só no volume da vila.
    ///   ESTAÇÃO REPETIDORA DO MORRO DO FACHO — alambrado com portão (cadeado) e portão de serviço, casa de equipamentos
    ///     (rádio, rack, caneca), gerador (GeneratorStation do Ato 5), a TORRE treliçada de 80 m (Blender) com a luz vermelha.
    ///   AMANHECER — estrada de serviço descendo para o leste; as luzes da cidade ao longe.
    /// Peças finas: Blender/build_highway.py → Models/Highway/*.fbx. Paredes/telhados: caixas com UV em metros +
    /// SurfaceTextureGen.
    /// </summary>
    public static class HighwayLocations
    {
        private const string ModelDir = "Assets/_Project/Models/Highway";
        private const string MeshDir = "Assets/_Project/Models/Highway/Meshes";
        private const string SfxDir = "Assets/_Project/SoundEffects/Highway";

        private static Dictionary<string, Mesh> meshes;
        private static Dictionary<string, Material> mats, flat;
        private static Func<float, float, float> Ground;
        private static StringBuilder log;
        private static readonly List<HideSpot> hides = new List<HideSpot>();

        public sealed class Sites { public Vector2 condo, village, station; public float condoYaw, villageYaw, stationYaw; }

        // ================================================================ entrada
        public static void Assemble(Transform root, Scene scene, Func<float, float, float> ground, StringBuilder lg, Act6Director director, Sites s, Light moon)
        {
            Ground = ground; log = lg; hides.Clear();
            Directory.CreateDirectory(MeshDir);
            LoadModels();
            BuildMaterials();
            var so = new SerializedObject(director);
            void Ref(string f, UnityEngine.Object o) { var p = so.FindProperty(f); if (p == null) log.AppendLine("CAMPO? " + f); else p.objectReferenceValue = o; }
            void Arr<T>(string f, IList<T> a) where T : UnityEngine.Object { var p = so.FindProperty(f); p.arraySize = a.Count; for (int i = 0; i < a.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = a[i]; }
            void Strs(string f, IList<string> a) { var p = so.FindProperty(f); p.arraySize = a.Count; for (int i = 0; i < a.Count; i++) p.GetArrayElementAtIndex(i).stringValue = a[i]; }

            // ------------------------------------------------ CONDOMÍNIO
            var condo = Site(root, "Condominio_Mirante", s.condo, s.condoYaw);
            var cr = BuildCondo(condo, scene);
            Ref("guardLog", cr.logUse); Ref("intercomUse", cr.intercomUse); Ref("mapUse", cr.mapUse); Arr("condoLamps", cr.lamps);
            Ref("moradoraLight", cr.moradoraLight); Ref("moradora", cr.moradora); Ref("condoEntry", cr.entry);
            Ref("porchLight", cr.porch); Ref("morador", cr.morador); Ref("moradorUse", cr.moradorUse);
            Ref("chargeUse", cr.chargeUse); Ref("chargingPhone", cr.chargingPhone);
            Ref("condoHouse3Point", cr.house3Point); Ref("condoBackGatePoint", cr.backGatePoint);
            Ref("phoneModel", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Cellphone.fbx"));

            // ------------------------------------------------ VILA (abandonada)
            var village = Site(root, "Vila_SaoBento", s.village, s.villageYaw);
            var vr = BuildVillage(village, scene);
            Ref("jerrycanUse", vr.canUse); Ref("jerrycanInVillage", vr.can); Ref("lenin", vr.lenin); Ref("leninSpawn", vr.spawn);
            Ref("villageEntry", vr.entry); Ref("truckTicking", vr.ticking);
            Ref("chapelPlazaPoint", vr.plazaPoint); Ref("shedBeaconPoint", vr.shedBeacon);
            Ref("villageHorror", vr.horror);
            Ref("storm", vr.storm); Ref("stormWind", AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/MoonStormWind.wav"));
            Ref("jerrycanItem", JerrycanItem());

            // ------------------------------------------------ ESTAÇÃO DA TORRE
            var station = Site(root, "Estacao_MorroDoFacho", s.station, s.stationYaw);
            var sr = BuildStation(station);
            Ref("mugUse", sr.mugUse); Ref("stationNoteUse", sr.noteUse); Ref("stationNote", sr.note); Ref("signalSpot", sr.signal); Ref("towerClimb", sr.climb);
            Ref("stationEntry", sr.entry); Ref("cityLights", sr.city); Ref("moon", moon);
            Ref("stationBoothPoint", sr.boothPoint); Ref("stationGenPoint", sr.genPoint);

            // ------------------------------------------------ o carro na ponte: tampa do tanque, porta, o Lenin na beira da estrada
            var carObj = so.FindProperty("car").objectReferenceValue as DrivableCar;
            var bridge = so.FindProperty("bridgeStop").objectReferenceValue as Transform;
            if (carObj != null && bridge != null) BuildEscape(root, so, carObj, bridge, Ref);
            else log.AppendLine("FUGA? sem carro/ponte no diretor");

            // ------------------------------------------------ trilhas (terra batida): condomínio → torre → vila → condomínio
            var gTrail = Group(root, "Trilhas");
            trailClip = condo;   // (rodada 3) as trilhas não atravessam o condomínio (uma cortava o quintal da casa 7)
            Vector3 condoBack = cr.exit, stEntry = sr.entry.position;
            // (rodada 3) saem pelo portão dos fundos e CONTORNAM o muro (antes a curva cruzava o condomínio)
            List<Vector3> FromBack(Vector3 target, float w1, float w2)
            {
                var l = condo.InverseTransformPoint(target);
                float sx = l.x >= 0f ? 1f : -1f;
                var pts = new List<Vector3> { condoBack, G(condo, 0f, 30f + 10f) };
                if (l.z < 30f + 14f)
                {
                    pts.Add(G(condo, sx * 22f, 30f + 14f));
                    pts.Add(G(condo, sx * (35f + 14f), 30f + 6f));
                    if (l.z < -30f) pts.Add(G(condo, sx * (35f + 16f), -30f));
                }
                Vector3 last = pts[pts.Count - 1], dir = target - last; dir.y = 0f;
                Vector3 perp = Vector3.Cross(Vector3.up, dir.normalized);
                pts.Add(Vector3.Lerp(last, target, 0.35f) + perp * w1);
                pts.Add(Vector3.Lerp(last, target, 0.7f) + perp * w2);
                pts.Add(target);
                return pts;
            }
            var t0 = FromBack(stEntry, 6f, -9f);
            var t1 = FromBack(vr.condoSide, 7f, -5f);
            var t2 = new List<Vector3> { vr.entry.position, Vector3.Lerp(vr.entry.position, stEntry, 0.33f) + new Vector3(10, 0, 4), Vector3.Lerp(vr.entry.position, stEntry, 0.66f) + new Vector3(-8, 0, -6), stEntry };
            // (rodada 3) trilhas mais largas e legíveis: faixa de terra clara, pedras e troncos marcando a beira, mourões com
            // lampião fraco nas saídas e a cada ~50 m (grupo separado: a vegetação e o terreno só leem as faixas de "Trilhas")
            // (2026-12-03) "ao pegar a trilha do morro para a vila, o jogador cai de uma inclinação de ~75°": o perfil de cada
            // trilha é suavizado (rampa máx. ~27°) e o terreno é cortado/aterrado num corredor ao longo dela — sem mexer dentro
            // da vila, do condomínio e da estação
            // (para nivelar) as trilhas da vila continuam até DENTRO das ruas dela: o perfil sai do chão da rua, sem degrau na divisa
            var t1g = new List<Vector3>(t1) { G(village, -26f, -23f) };
            var t2g = new List<Vector3> { G(village, 30f, -26f) }; t2g.AddRange(t2);
            GradeTrails(root, new[] { ("VilaTorre", t2g), ("CondoTorre", t0), ("CondoVila", t1g) }, s);   // a da vila primeiro (as outras se prendem a ela onde cruzam)
            vr.entry.position = new Vector3(vr.entry.position.x, Ground(vr.entry.position.x, vr.entry.position.z) + 0.1f, vr.entry.position.z);
            ConformGroundMeshes(root);
            sr.entry.position = new Vector3(sr.entry.position.x, Ground(sr.entry.position.x, sr.entry.position.z) + 0.1f, sr.entry.position.z);
            var gEdge = Group(root, "TrilhasBordas");
            TrailDress(gEdge, "CondoTorre", TrailStrip(gTrail, "Trilha_CondoTorre", t0, 2.4f), 2.4f, true);
            TrailDress(gEdge, "CondoVila", TrailStrip(gTrail, "Trilha_CondoVila", t1, 2.4f), 2.4f, true);
            TrailDress(gEdge, "VilaTorre", TrailStrip(gTrail, "Trilha_VilaTorre", t2, 2.2f), 2.2f, true);
            // (2026-12-01) entrada de terra da estrada até o portão do condomínio (antes era mata fechada entre os dois);
            // fica no grupo Trilhas, então a vegetação abre caminho por ela
            var roadPath = root.GetComponent<RoadPath>();
            if (roadPath != null && roadPath.points != null && roadPath.points.Length > 2)
            {
                Vector3 entry = cr.entry.position; int ri = 0; float best = float.MaxValue;
                for (int i = 0; i < roadPath.points.Length; i++) { float dd = Vector2.Distance(new Vector2(roadPath.points[i].x, roadPath.points[i].z), new Vector2(entry.x, entry.z)); if (dd < best) { best = dd; ri = i; } }
                Vector3 rp = roadPath.points[ri], toEntry = entry - rp; toEntry.y = 0f; toEntry.Normalize();
                Vector3 a = rp + toEntry * 4.0f, gate = G(condo, 0f, -30.6f);
                var acc = new List<Vector3> { a, Vector3.Lerp(a, entry, 0.5f), entry, gate };
                TrailDress(gEdge, "Acesso", TrailStrip(gTrail, "Acesso_Condominio", acc, 3.4f), 3.4f, false);
                log.AppendLine($"Acesso ao condomínio: {best:0} m da estrada até a frente do portão.");
            }

            // ------------------------------------------------ sons e falas
            AudioClip A(string n) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/{n}.wav"); if (c == null) log.AppendLine("SOM? " + n); return c; }
            AudioClip P(string n) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/SoundEffects/{n}"); if (c == null) log.AppendLine("SOM? " + n); return c; }
            Ref("rainCarLoop", A("HwyRainCarLoop")); Ref("engineDie", A("HwyEngineSputterDie")); Ref("carRadioStatic", A("HwyRadioStaticLoop"));
            Ref("coastLoop", A("HwyNightCoastLoop")); Ref("villageLoop", A("HwyVillageLoop")); Ref("stationLoop", A("HwyStationLoop")); Ref("hillLoop", A("HwyDawnWind"));
            // trilha do ato (2 min, estéreo): streaming + Vorbis para não ocupar ~40 MB descomprimida na memória
            foreach (var mn in new[] { "HwyActMusicLoop", "HwyDriveMusicLoop" })
                if (AssetImporter.GetAtPath($"{SfxDir}/{mn}.wav") is AudioImporter mai && mai.defaultSampleSettings.loadType != AudioClipLoadType.Streaming)
                {
                    var ss = mai.defaultSampleSettings; ss.loadType = AudioClipLoadType.Streaming; ss.compressionFormat = AudioCompressionFormat.Vorbis; ss.quality = 0.6f;
                    mai.defaultSampleSettings = ss; mai.SaveAndReimport();
                }
            Ref("musicLoop", A("HwyActMusicLoop"));          // drone: depois que a gasolina acaba
            Ref("driveMusicLoop", A("HwyDriveMusicLoop"));   // melódica: na estrada
            { var mv = so.FindProperty("musicVolume"); if (mv != null) mv.floatValue = 0.5f; }   // ~8 dB abaixo da mistura: presente, sem cobrir os efeitos
            // (2026-12-10) música de perseguição na vila: o mesmo ChaseMusic dos Atos 4/5/7, BAIXA (motosserra é prioritária):
            // volume 0,42 (≈ -6,6 dB abaixo do Ato 4), prioridade de voz 96 (a serra é 32), entrada 0,4 s
            {
                if (!director.TryGetComponent<TheDelivery.FX.ChaseMusic>(out var chase)) chase = director.gameObject.AddComponent<TheDelivery.FX.ChaseMusic>();
                chase.Configure(vol: 0.42f, fadeInSec: 0.4f, holdSec: 2.5f, fadeOutSec: 3f, fadeHiddenSec: 0.9f, priority: 96);
                var cso = new SerializedObject(chase);
                cso.FindProperty("chaseLoop").objectReferenceValue = P("KillerChaseLoop.wav");
                cso.FindProperty("chaseSting").objectReferenceValue = P("KillerChaseSting.wav");
                cso.ApplyModifiedPropertiesWithoutUndo();
                Ref("chaseMusic", chase);
                log.AppendLine("Perseguição na vila: ChaseMusic (KillerChaseLoop/Sting) a 0,42, prioridade 96, abaixo da motosserra.");
            }
            Ref("keysPickup", A("HwyKeysPickup"));
            Ref("phoneTap", P("PhoneTap_01.wav")); Ref("chargePlug", A("HwyPhoneChargePlug")); Ref("dialRing", P("PhoneDialRing.wav"));
            Ref("callStatic", A("HwyRadioStaticLoop")); Ref("callDrop", A("HwyCallDropped")); Ref("canPickup", A("HwyJerrycanPickup"));
            Ref("fuelPour", A("HwyFuelPour")); Ref("carStarter", P("DockCarStarter.wav"));
            Arr("flickerClips", Enumerable.Range(1, 4).Select(i => P($"FlickerBuzz_{i:00}.wav")).Where(c => c != null).ToList());
            Strs("moradorText", new[] {
                "Quem tá aí? ... Moça? Meu Deus... o que aconteceu com você?",
                "Telefone aqui não pega, não. E de noite ninguém passa mais por essa estrada.",
                "Gasolina... eu deixei um galão lá em cima, perto da estação da torre. Era pro gerador do Amaro. A trilha sai pelos fundos do condomínio.",
                "E lá perto da torre o celular às vezes pega. Carrega o seu na tomada da guarita antes de subir.",
                "Eu não vou sair daqui, não, moça. Desculpa. Tranca o portão quando for." });
            Strs("operatorText", new[] {
                "Polícia Militar, cento e noventa. Qual é a sua emergência?",
                "Senhora? Senhora, a ligação está falhando... a senhora pode repetir o endereço?" });
            Strs("leninText", new[] {
                "Shhh... ela não consegue mais te ouvir, Clear.",
                "Ninguém vai subir esse morro hoje.",
                "A gasolina? O galão não está mais aí.",
                "Vem buscar. Eu te espero na vila." });
            so.ApplyModifiedPropertiesWithoutUndo();

            // ------------------------------------------------ tela de morte (captura do Lenin / lanterna)
            var goPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/GameOver.prefab");
            if (goPrefab != null) { var g = (GameObject)PrefabUtility.InstantiatePrefab(goPrefab, scene); g.transform.SetParent(root, true); }
            // KillerCapture do Lenin aponta para a tela de morte desta cena
            if (vr.lenin != null)
            {
                var kc = vr.lenin.GetComponentInChildren<KillerCapture>(true);
                var gom = root.GetComponentInChildren<TheDelivery.UI.GameOverManager>(true);
                if (kc != null && gom != null) { var k = new SerializedObject(kc); k.FindProperty("gameOver").objectReferenceValue = gom; k.ApplyModifiedPropertiesWithoutUndo(); }
            }
            log.AppendLine($"Lugares: condomínio, vila ({hides.Count} esconderijos), estação. Lenin: {(vr.lenin != null ? vr.lenin.name : "AUSENTE")}");
        }

        // ================================================================ modelos e materiais
        private static void LoadModels()
        {
            meshes = new Dictionary<string, Mesh>(); mats = new Dictionary<string, Material>();
            foreach (var g in new[] { "Condo", "Village", "Station", "Tower", "Extra", "CondoArch", "CondoProps", "CondoExtra", "CondoLife", "StationDetail", "StationBig", "StationYard", "VillageDetail", "VillageInterior", "VillageFacade", "Chainsaw" })
            {
                string path = $"{ModelDir}/{g}.fbx";
                if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) { log.AppendLine("FALTA " + path); continue; }
                bool dirty = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; dirty = true; }
                if (dirty) mi.SaveAndReimport();
                var mat = RoadCarModelsSetup.BuildMaterial(g, ModelDir);
                foreach (var m in AssetDatabase.LoadAllAssetsAtPath(path).OfType<Mesh>()) { meshes[m.name] = m; mats[m.name] = mat; }
            }
            // Garante atualização dos materiais PBR de todos os carros estacionados do Ato 6 (Condomínio e Vila)
            foreach (var carName in new[] { "CarPickup", "CarHatch", "CarSedan", "CarWagon" })
                RoadCarModelsSetup.BuildMaterial(carName, "Assets/_Project/Models/" + carName);
            log.AppendLine($"Peças Blender: {meshes.Count}");
        }

        private static void BuildMaterials()
        {
            flat = new Dictionary<string, Material>
            {
                ["CondoWallA"] = Build(new Spec { name = "HwyCondoWallA", kind = Kind.Plaster, meters = 2f, a = C(0.80f, 0.74f, 0.62f), smooth = 0.25f, seed = 61 }),
                ["CondoWallB"] = Build(new Spec { name = "HwyCondoWallB", kind = Kind.Plaster, meters = 2f, a = C(0.62f, 0.70f, 0.66f), smooth = 0.25f, seed = 62 }),
                ["CondoWallC"] = Build(new Spec { name = "HwyCondoWallC", kind = Kind.Plaster, meters = 2f, a = C(0.78f, 0.62f, 0.58f), smooth = 0.25f, seed = 63 }),
                ["Brick"] = Build(new Spec { name = "HwyBrickRaw", kind = Kind.Subway, meters = 2f, tile = 0.2f, tileH = 0.1f, grout = 0.012f, a = C(0.55f, 0.29f, 0.19f), b = C(0.45f, 0.22f, 0.14f), groutColor = C(0.55f, 0.52f, 0.47f), smooth = 0.12f, variation = 0.12f, seed = 64 }),
                ["Concrete"] = Build(new Spec { name = "HwyConcrete", kind = Kind.Concrete, meters = 3f, a = C(0.50f, 0.49f, 0.46f), b = C(0.40f, 0.39f, 0.37f), smooth = 0.15f, seed = 65 }),
                ["RoofTile"] = Build(new Spec { name = "HwyRoofTile", kind = Kind.Subway, meters = 2f, tile = 0.24f, tileH = 0.34f, grout = 0.02f, a = C(0.50f, 0.22f, 0.13f), b = C(0.38f, 0.16f, 0.10f), groutColor = C(0.16f, 0.08f, 0.05f), smooth = 0.2f, variation = 0.15f, seed = 66 }),
                ["Tin"] = Build(new Spec { name = "HwyTinRoof", kind = Kind.Planks, meters = 2f, tile = 2f, tileH = 0.076f, grout = 0.01f, a = C(0.42f, 0.42f, 0.40f), b = C(0.32f, 0.28f, 0.24f), groutColor = C(0.14f, 0.12f, 0.10f), smooth = 0.35f, variation = 0.2f, metal = 0.5f, rust = 0.5f, streaks = 0.4f, seed = 67 }),
                ["Taipa"] = Build(new Spec { name = "HwyTaipa", kind = Kind.Concrete, meters = 2f, a = C(0.50f, 0.38f, 0.26f), b = C(0.38f, 0.28f, 0.19f), smooth = 0.08f, seed = 68 }),
                ["Whitewash"] = Build(new Spec { name = "HwyWhitewash", kind = Kind.Plaster, meters = 2f, a = C(0.80f, 0.79f, 0.74f), smooth = 0.2f, seed = 69 }),
                ["Wood"] = Build(new Spec { name = "HwyWoodBoards", kind = Kind.Planks, meters = 2f, tile = 2f, tileH = 0.18f, grout = 0.006f, a = C(0.33f, 0.25f, 0.17f), b = C(0.24f, 0.18f, 0.12f), groutColor = C(0.08f, 0.06f, 0.04f), smooth = 0.2f, variation = 0.15f, seed = 70 }),
                ["FloorTile"] = Build(new Spec { name = "HwyFloorTerracotta", kind = Kind.SquareTile, meters = 2f, tile = 0.3f, tileH = 0.3f, a = C(0.58f, 0.32f, 0.22f), b = C(0.48f, 0.26f, 0.18f), groutColor = C(0.40f, 0.36f, 0.32f), smooth = 0.3f, variation = 0.1f, seed = 71 }),
                ["Dirt"] = Build(new Spec { name = "HwyDirtPath", kind = Kind.Concrete, meters = 4f, a = C(0.40f, 0.33f, 0.24f), b = C(0.30f, 0.24f, 0.17f), smooth = 0.08f, seed = 72 }),
                ["Paving"] = Build(new Spec { name = "HwyCondoPaving", kind = Kind.Pavers, meters = 2f, tile = 0.2f, tileH = 0.1f, a = C(0.40f, 0.38f, 0.36f), b = C(0.32f, 0.30f, 0.29f), groutColor = C(0.2f, 0.2f, 0.19f), smooth = 0.25f, seed = 73 }),
            };
            flat["Glass"] = Plain("HwyWindowDark", new Color(0.03f, 0.04f, 0.05f), 0.92f);
            // (2026-12-02, rodada 3) janela acesa da casa 7 = CORTINA fechada com a luz da sala atrás: opaca (não se vê o
            // interior vazio, nada a renderizar dentro), panos com dobras verticais que acendem em faixas.
            flat["Lit"] = CurtainLit();
            flat["Frame"] = Plain("HwyFrameWhite", new Color(0.72f, 0.71f, 0.68f), 0.3f);
            flat["DoorWood"] = flat["Wood"];
            flat["Water"] = Plain("HwyRiverWater", new Color(0.012f, 0.02f, 0.025f), 0.95f);
            // (2026-12-03, estação rodada 3) pátio de BRITA, trilho de pneu enlameado e poças
            flat["Gravel"] = Build(new Spec { name = "HwyGravelYard", kind = Kind.Gravel, size = 2048, meters = 2.5f, tile = 0.022f, a = C(0.52f, 0.50f, 0.47f), b = C(0.36f, 0.34f, 0.31f), groutColor = C(0.30f, 0.25f, 0.19f), smooth = 0.16f, groutSmooth = 0.05f, bump = 1.0f, seed = 74 });
            flat["Mud"] = RutMat();
            {
                const string bp = "Assets/_Project/Materials/Highway/HwyBeaconRed.mat";
                var bm = AssetDatabase.LoadAssetAtPath<Material>(bp);
                if (bm == null) { bm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(bm, bp); }
                bm.SetColor("_BaseColor", new Color(1f, 0.06f, 0.04f) * 12f); EditorUtility.SetDirty(bm);
                flat["BeaconRed"] = bm;
            }
            // (2026-12-03) janelas da cidade: Unlit com cor HDR (o Lit + emissão não acendia) — vistas de cima da torre
            {
                const string cp = "Assets/_Project/Materials/Highway/HwyCityWindowsGlow.mat";
                var cm = AssetDatabase.LoadAssetAtPath<Material>(cp);
                if (cm == null) { cm = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(cm, cp); }
                cm.SetColor("_BaseColor", new Color(1f, 0.72f, 0.38f) * 2.6f); EditorUtility.SetDirty(cm);
                flat["CityLit"] = cm;
            }
            flat["CityDark"] = Plain("HwyCityBlocks", new Color(0.05f, 0.05f, 0.06f), 0.1f);
            // (2026-12-03, realismo da vila) paredes da vila com materiais PRÓPRIOS (os do condomínio ficam como estão):
            // tijolo e rebocos pintados dessaturados, como tinta velha queimada de sol; o HighwayPhotoTextures põe as fotos
            foreach (var (k, c) in new[] { ("VilaBrick", new Color(0.62f, 0.5f, 0.44f)), ("VilaPlasterOchre", new Color(0.78f, 0.68f, 0.52f)), ("VilaPlasterBlue", new Color(0.6f, 0.67f, 0.7f)), ("VilaWhitewash", new Color(0.8f, 0.78f, 0.72f)) })
                flat[k] = Plain(k, c, 0.1f);
            // (2026-12-05, polimento da vila) materiais dedicados para madeira escura (caixilhos/tesouras/portões),
            // igrejinha (toalha/velas), lampião da isca, lanternas da camionete, praça contínua e poças da tempestade
            flat["DarkWood"] = Build(new Spec { name = "HwyDarkWood", kind = Kind.Planks, meters = 2f, tile = 2f, tileH = 0.16f, grout = 0.006f, a = C(0.20f, 0.14f, 0.09f), b = C(0.14f, 0.10f, 0.06f), groutColor = C(0.05f, 0.04f, 0.03f), smooth = 0.14f, variation = 0.14f, seed = 79 });
            flat["AltarCloth"] = Plain("HwyAltarCloth", new Color(0.68f, 0.63f, 0.54f), 0.08f);
            flat["CandleWax"] = Plain("HwyCandleWax", new Color(0.76f, 0.72f, 0.61f), 0.26f);
            flat["LanternFlame"] = Plain("HwyLanternFlame", new Color(1f, 0.72f, 0.30f), 0.25f, new Color(2.8f, 1.55f, 0.42f));
            flat["TailRed"] = Plain("HwyTruckTailRed", new Color(0.75f, 0.05f, 0.04f), 0.75f, new Color(2.4f, 0.14f, 0.08f));
            flat["PlazaDirt"] = PlazaMat();
            flat["Puddle"] = PuddleMat();
            flat["GravelApron"] = GravelApronMat();
            flat["SteelDark"] = Plain("HwySteelDark", new Color(0.18f, 0.20f, 0.22f), 0.45f);
            flat["HazardYellow"] = Plain("HwyHazardYellow", new Color(0.76f, 0.56f, 0.10f), 0.35f);
            flat["LedGreen"] = Plain("HwyRackLedGreen", new Color(0.15f, 0.9f, 0.35f), 0.2f, new Color(0.4f, 3.2f, 0.9f));
            flat["LedAmber"] = Plain("HwyRackLedAmber", new Color(0.95f, 0.55f, 0.12f), 0.2f, new Color(2.6f, 1.2f, 0.25f));
            flat["Sawdust"] = Plain("HwySawdust", new Color(0.74f, 0.59f, 0.38f), 0.08f);
            flat["SawdustScatter"] = SawdustScatterMat();
            flat["DragMark"] = DragMarkMat();
            AssetDatabase.SaveAssets();
        }

        /// <summary>(2026-12-06) Material de partícula suave URP (fumaça de vela/lampião ou faísca elétrica aditiva).</summary>
        private static Material SoftParticleMat(string name, bool additive, Color tint)
        {
            const string tex = "Assets/_Project/Materials/Highway/HwySoftParticle.png";
            if (!File.Exists(tex))
            {
                const int S = 64; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float dx = (x / (float)(S - 1) - 0.5f) * 2f, dy = (y / (float)(S - 1) - 0.5f) * 2f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float a = Mathf.Pow(Mathf.Clamp01(1f - r), 2.1f);
                        px[y * S + x] = new Color32(255, 255, 255, (byte)(a * 255f));
                    }
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            string path = $"Assets/_Project/Materials/Highway/{name}.mat";
            var sh = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(sh); AssetDatabase.CreateAsset(m, path); }
            else if (sh != null && m.shader != sh) m.shader = sh;
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex));
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", additive ? 2f : 0f);
            m.SetFloat("_ZWrite", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)(additive ? UnityEngine.Rendering.BlendMode.One : UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha));
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent + 10;
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        /// <summary>(2026-12-06) Serragem espalhada orgânica (decal translúcido granular de lascas de madeira fresca).</summary>
        private static Material SawdustScatterMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwySawdustScatter.png", path = "Assets/_Project/Materials/Highway/HwySawdustScatter.mat";
            if (!File.Exists(tex))
            {
                const int S = 256; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)(S - 1), v = y / (float)(S - 1);
                        float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float warp = (Mathf.PerlinNoise(u * 5.5f + 1.2f, v * 5.5f + 7.4f) - 0.5f) * 0.45f;
                        float radial = 1f - Mathf.SmoothStep(0.18f, 0.88f, r + warp);
                        float clumps = Mathf.PerlinNoise(u * 22f + 3f, v * 22f + 9f) * 0.55f + Mathf.PerlinNoise(u * 68f, v * 68f) * 0.45f;
                        float flakes = Mathf.Clamp01((clumps - 0.34f) * 2.5f);
                        float a = Mathf.Clamp01(radial * (0.28f + 0.95f * flakes));
                        float k = 0.72f + 0.45f * clumps;
                        px[y * S + x] = new Color32((byte)Mathf.Clamp(196 * k, 0, 255), (byte)Mathf.Clamp(154 * k, 0, 255), (byte)Mathf.Clamp(98 * k, 0, 255), (byte)(a * 235f));
                    }
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.06f); m.SetFloat("_Metallic", 0f);
            Transparent(m); m.renderQueue = 2991;
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        /// <summary>(2026-12-06) Rastro escuro de arrasto no piso da Casa do Vigia (lodo seco/sangue antigo, sutil e sinistro).</summary>
        private static Material DragMarkMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyDragMark_v2.png", path = "Assets/_Project/Materials/Highway/HwyDragMark.mat";
            if (!File.Exists(tex))
            {
                const int W = 256, H = 512; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color32[W * H];
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)(W - 1), v = y / (float)(H - 1);
                        float along = Mathf.SmoothStep(0.04f, 0.20f, v) * (1f - Mathf.SmoothStep(0.72f, 0.96f, v));
                        float edgeX = Mathf.SmoothStep(0.05f, 0.22f, u) * Mathf.SmoothStep(0.05f, 0.22f, 1f - u);
                        float wobble = (Mathf.PerlinNoise(v * 3.5f + 2f, 1.5f) - 0.5f) * 0.08f;
                        float s1 = Mathf.Exp(-Mathf.Pow((u + wobble - 0.35f) / 0.13f, 2f));
                        float s2 = Mathf.Exp(-Mathf.Pow((u + wobble - 0.65f) / 0.11f, 2f));
                        float mid = Mathf.Exp(-Mathf.Pow((u + wobble - 0.50f) / 0.22f, 2f)) * 0.42f;
                        float streaks = Mathf.Clamp01(s1 + s2 * 0.9f + mid);
                        float grain = Mathf.PerlinNoise(u * 22f + 1.3f, v * 7f + 4.7f) * 0.62f + Mathf.PerlinNoise(u * 55f, v * 16f) * 0.38f;
                        float a = Mathf.Clamp01(along * edgeX * streaks * Mathf.Clamp01((grain - 0.18f) * 2.1f)) * 0.92f;
                        float dark = 0.52f + 0.45f * grain;
                        px[y * W + x] = new Color32((byte)(42 * dark), (byte)(12 * dark), (byte)(9 * dark), (byte)(a * 255f));
                    }
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.14f); m.SetFloat("_Metallic", 0f);
            Transparent(m); m.renderQueue = 2992;
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        private static ParticleSystem AddSmokeWisps(Transform parent, string name, Vector3 localPos, bool playOnAwake, float scale = 1f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos; go.transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = playOnAwake; main.prewarm = playOnAwake;
            main.duration = 4f;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.08f * scale, 0.16f * scale);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f * scale, 0.085f * scale);
            main.startColor = new Color(0.76f, 0.78f, 0.82f, 0.24f);
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 32;
            var em = ps.emission; em.rateOverTime = 5.5f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.015f * scale;
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.55f, 1f, 2.5f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(new Color(0.75f, 0.78f, 0.84f), 0f), new GradientColorKey(new Color(0.55f, 0.58f, 0.65f), 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.28f, 0.22f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.05f * scale; noise.frequency = 1.4f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = SoftParticleMat("HwySmokeParticle", false, Color.white);
            rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rend.receiveShadows = false;
            return ps;
        }

        private static void Transparent(Material m)
        {
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f);
            m.SetOverrideTag("RenderType", "Transparent");
            m.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_SrcBlendAlpha", (float)UnityEngine.Rendering.BlendMode.One); m.SetFloat("_DstBlendAlpha", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            EditorUtility.SetDirty(m);
        }

        /// <summary>(2026-12-06) marca de pneu fotográfica: terra compactada/úmida TRANSLÚCIDA com foto real (dirt_base + dirt_normal)
        /// e borda suave irregular — sem aparência de faixa borrada.</summary>
        private static Material RutMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyTireRut_v2.png", path = "Assets/_Project/Materials/Highway/HwyTireRut.mat";
            const string photoDirt = "Assets/_Project/Materials/Highway/Photo/dirt_base.png";
            if (!File.Exists(tex))
            {
                const int W = 256, H = 512; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color32[W * H];
                Texture2D src = null; Color[] spx = null; int sw = 1, sh = 1;
                if (File.Exists(photoDirt)) { src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(photoDirt)); spx = src.GetPixels(); sw = src.width; sh = src.height; }
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)(W - 1), v = y / (float)H;
                        float edge = Mathf.SmoothStep(0f, 1f, Mathf.Min(u, 1f - u) / 0.42f);
                        float n1 = Mathf.Lerp(Mathf.PerlinNoise(u * 6f, v * 24f), Mathf.PerlinNoise(u * 6f, (v - 1f) * 24f), v);
                        float a = edge * Mathf.Clamp01(0.18f + 0.82f * n1);
                        Color baseCol = spx != null ? spx[(Mathf.FloorToInt(Mathf.Repeat(v * 2f, 1f) * sh) % sh) * sw + (Mathf.FloorToInt(u * sw) % sw)] * 0.62f : new Color(0.24f, 0.19f, 0.14f);
                        px[y * W + x] = new Color32((byte)(Mathf.Clamp01(baseCol.r) * 255), (byte)(Mathf.Clamp01(baseCol.g) * 255), (byte)(Mathf.Clamp01(baseCol.b) * 255), (byte)(Mathf.Clamp01(a * 0.88f) * 255));
                    }
                if (src != null) UnityEngine.Object.DestroyImmediate(src);
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.anisoLevel = 8; ti.wrapModeU = TextureWrapMode.Clamp; ti.wrapModeV = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Photo/dirt_normal.png");
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", new Vector2(1f, 2f)); m.SetFloat("_BumpScale", 0.9f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.28f); m.SetFloat("_Metallic", 0f);
            Transparent(m);
            return m;
        }

        /// <summary>(2026-12-05) rua de terra batida da vila: foto real contínua (dirt_base + dirt_normal) com borda
        /// orgânica translúcida e marcas de roda compactadas (acaba com o chão chapado/borrado).</summary>
        private static Material StreetMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyVillageStreet_v2.png", path = "Assets/_Project/Materials/Highway/HwyVillageStreet.mat";
            const string photoDirt = "Assets/_Project/Materials/Highway/Photo/dirt_base.png";
            if (!File.Exists(tex))
            {
                const int W = 512, H = 1024; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color32[W * H];
                Texture2D src = null; Color[] spx = null; int sw = 1, sh = 1;
                if (File.Exists(photoDirt)) { src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(photoDirt)); spx = src.GetPixels(); sw = src.width; sh = src.height; }
                float Per(float u, float v, float fu, float fv) => Mathf.Lerp(Mathf.PerlinNoise(u * fu, v * fv), Mathf.PerlinNoise(u * fu, (v - 1f) * fv), v);
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)(W - 1), v = y / (float)H;
                        float jag = (Per(u * 0.2f, v, 1f, 40f) - 0.5f) * 0.16f;
                        float e = Mathf.SmoothStep(0f, 1f, (Mathf.Min(u, 1f - u) + jag) / 0.2f);
                        float n1 = Per(u, v, 8f, 60f);
                        float track = Mathf.Exp(-Mathf.Pow((Mathf.Abs(u - 0.5f) - 0.2f) / 0.055f, 2f)) * (0.65f + 0.35f * Per(u, v, 2f, 20f));
                        Color baseCol;
                        if (spx != null)
                        {
                            // Tiling periódico exato (2× na largura, 3× no comprimento de 8 m → ~2,6 m/ciclo)
                            int sx = Mathf.FloorToInt(Mathf.Repeat(u * 2f, 1f) * sw) % sw;
                            int sy = Mathf.FloorToInt(Mathf.Repeat(v * 3f, 1f) * sh) % sh;
                            baseCol = spx[sy * sw + sx] * 1.18f;
                        }
                        else baseCol = new Color(0.50f, 0.41f, 0.30f);
                        float k = (0.86f + 0.22f * n1) * (1f - 0.24f * track);
                        Color c = baseCol * k;
                        float a = Mathf.Clamp01(e * (0.82f + 0.22f * n1));
                        px[y * W + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(a * 255));
                    }
                if (src != null) UnityEngine.Object.DestroyImmediate(src);
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.anisoLevel = 8; ti.wrapModeU = TextureWrapMode.Clamp; ti.wrapModeV = TextureWrapMode.Repeat; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Photo/dirt_normal.png");
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", new Vector2(2f, 3f)); m.SetFloat("_BumpScale", 0.9f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.14f); m.SetFloat("_Metallic", 0f);
            Transparent(m);
            return m;
        }

        /// <summary>(2026-12-05) chão orgânico da praça central: foto real de terra batida + manchas fotográficas de pedras
        /// gastas (pavers_base) ao redor do poço com borda suave translúcida e normal map.</summary>
        private static Material PlazaMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyVillagePlaza_v2.png", path = "Assets/_Project/Materials/Highway/HwyVillagePlaza.mat";
            const string photoDirt = "Assets/_Project/Materials/Highway/Photo/dirt_base.png";
            const string photoPavers = "Assets/_Project/Materials/Highway/Photo/pavers_base.png";
            if (!File.Exists(tex))
            {
                const int S = 1024; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color32[S * S];
                Texture2D sDirt = null, sPav = null; Color[] dpx = null, ppx = null; int dw = 1, dh = 1, pw = 1, ph = 1;
                if (File.Exists(photoDirt)) { sDirt = new Texture2D(2, 2); sDirt.LoadImage(File.ReadAllBytes(photoDirt)); dpx = sDirt.GetPixels(); dw = sDirt.width; dh = sDirt.height; }
                if (File.Exists(photoPavers)) { sPav = new Texture2D(2, 2); sPav.LoadImage(File.ReadAllBytes(photoPavers)); ppx = sPav.GetPixels(); pw = sPav.width; ph = sPav.height; }
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)(S - 1), v = y / (float)(S - 1);
                        float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                        float ang = Mathf.Atan2(dy, dx);
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float warp = (Mathf.PerlinNoise(Mathf.Cos(ang) * 1.4f + 4f, Mathf.Sin(ang) * 1.4f + 4f) - 0.5f) * 0.24f
                                   + (Mathf.PerlinNoise(u * 6f + 1.3f, v * 6f + 7.1f) - 0.5f) * 0.14f;
                        float edge = 1f - Mathf.SmoothStep(0.54f, 0.94f, r + warp);
                        float n1 = Mathf.PerlinNoise(u * 10f + 2f, v * 10f + 5f);
                        float cobble = Mathf.Clamp01((Mathf.PerlinNoise(u * 16f, v * 16f) - 0.44f) * 3.4f) * (1f - Mathf.SmoothStep(0.22f, 0.68f, r));
                        Color dirt = dpx != null ? dpx[(Mathf.FloorToInt(Mathf.Repeat(v * 6f, 1f) * dh) % dh) * dw + (Mathf.FloorToInt(Mathf.Repeat(u * 6f, 1f) * dw) % dw)] * 1.15f : new Color(0.47f, 0.39f, 0.29f);
                        Color stone = ppx != null ? ppx[(Mathf.FloorToInt(Mathf.Repeat(v * 7f, 1f) * ph) % ph) * pw + (Mathf.FloorToInt(Mathf.Repeat(u * 7f, 1f) * pw) % pw)] * 0.90f : new Color(0.42f, 0.40f, 0.37f);
                        Color c = Color.Lerp(dirt, stone, cobble * 0.72f) * (0.86f + 0.24f * n1);
                        float a = Mathf.Clamp01(edge * (0.80f + 0.24f * n1));
                        px[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(a * 255));
                    }
                if (sDirt != null) UnityEngine.Object.DestroyImmediate(sDirt);
                if (sPav != null) UnityEngine.Object.DestroyImmediate(sPav);
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Photo/dirt_normal.png");
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", new Vector2(6f, 6f)); m.SetFloat("_BumpScale", 0.9f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.14f); m.SetFloat("_Metallic", 0f);
            Transparent(m); m.renderQueue = 2982;
            return m;
        }

        /// <summary>(2026-12-05) poças de água da tempestade na terra batida: escuras e muito reflexivas, captam os relâmpagos
        /// e o feixe da lanterna sem parecerem placas recortadas.</summary>
        private static Material PuddleMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyRainPuddle.png", path = "Assets/_Project/Materials/Highway/HwyRainPuddle.mat";
            if (!File.Exists(tex))
            {
                const int S = 256; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)(S - 1), v = y / (float)(S - 1);
                        float dx = (u - 0.5f) * 2f, dy = (v - 0.5f) * 2f;
                        float r = Mathf.Sqrt(dx * dx + dy * dy);
                        float w = (Mathf.PerlinNoise(u * 4.5f + 2f, v * 4.5f + 8f) - 0.5f) * 0.42f
                                + (Mathf.PerlinNoise(u * 13f + 9f, v * 13f + 1f) - 0.5f) * 0.12f;
                        float a = Mathf.Clamp01(1f - Mathf.SmoothStep(0.32f, 0.86f, r + w));
                        px[y * S + x] = new Color32(14, 18, 22, (byte)(a * 175));
                    }
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.94f); m.SetFloat("_Metallic", 0.08f);
            Transparent(m); m.renderQueue = 2988;
            return m;
        }

        /// <summary>(2026-12-06) avental de brita fotográfico na entrada do condomínio e da estação (foto real asphalt + dirt
        /// + normal map + borda orgânica translúcida).</summary>
        private static Material GravelApronMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyGravelApron_v2.png", path = "Assets/_Project/Materials/Highway/HwyGravelApron.mat";
            const string photoAsph = "Assets/_Project/Materials/Highway/Photo/asphalt_base.png";
            const string photoDirt = "Assets/_Project/Materials/Highway/Photo/dirt_base.png";
            if (!File.Exists(tex))
            {
                const int S = 1024; var t = new Texture2D(S, S, TextureFormat.RGBA32, false); var px = new Color32[S * S];
                Texture2D sAsph = null, sDirt = null; Color[] apx = null, dpx = null; int aw = 1, ah = 1, dw = 1, dh = 1;
                if (File.Exists(photoAsph)) { sAsph = new Texture2D(2, 2); sAsph.LoadImage(File.ReadAllBytes(photoAsph)); apx = sAsph.GetPixels(); aw = sAsph.width; ah = sAsph.height; }
                if (File.Exists(photoDirt)) { sDirt = new Texture2D(2, 2); sDirt.LoadImage(File.ReadAllBytes(photoDirt)); dpx = sDirt.GetPixels(); dw = sDirt.width; dh = sDirt.height; }
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)(S - 1), v = y / (float)(S - 1);
                        float side = Mathf.Min(u, 1f - u) * 2f;
                        float warp = (Mathf.PerlinNoise(u * 7f + 2.1f, v * 7f + 4.3f) - 0.5f) * 0.28f;
                        float fadeSide = Mathf.SmoothStep(0.05f, 0.52f, side + warp);
                        float fadeFront = Mathf.SmoothStep(0.04f, 0.62f, v + warp * 0.85f);
                        float g1 = Mathf.PerlinNoise(u * 14f + 1f, v * 14f + 5f);
                        Color stone = apx != null ? apx[(Mathf.FloorToInt(Mathf.Repeat(v * 4f, 1f) * ah) % ah) * aw + (Mathf.FloorToInt(Mathf.Repeat(u * 4f, 1f) * aw) % aw)] * 1.42f : new Color(0.45f, 0.43f, 0.40f);
                        Color earth = dpx != null ? dpx[(Mathf.FloorToInt(Mathf.Repeat(v * 3f, 1f) * dh) % dh) * dw + (Mathf.FloorToInt(Mathf.Repeat(u * 3f, 1f) * dw) % dw)] * 1.05f : new Color(0.42f, 0.36f, 0.28f);
                        Color c = Color.Lerp(stone, earth, Mathf.Clamp01(0.32f + 0.30f * (1f - v) + (g1 - 0.5f) * 0.3f));
                        float a = Mathf.Clamp01(fadeSide * fadeFront * (0.85f + 0.22f * g1));
                        px[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), (byte)(a * 255));
                    }
                if (sAsph != null) UnityEngine.Object.DestroyImmediate(sAsph);
                if (sDirt != null) UnityEngine.Object.DestroyImmediate(sDirt);
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.anisoLevel = 8; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Photo/asphalt_normal.png");
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", new Vector2(4f, 4f)); m.SetFloat("_BumpScale", 0.95f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.16f); m.SetFloat("_Metallic", 0f);
            Transparent(m); m.renderQueue = 2983;
            return m;
        }

        private static Material CurtainLit()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyCurtainFolds.png", path = "Assets/_Project/Materials/Highway/HwyCurtainLit.mat";
            if (!File.Exists(tex))
            {
                const int W = 256, H = 256; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color32[W * H];
                var rnd = new System.Random(5);
                float[] ph = new float[4]; for (int i = 0; i < 4; i++) ph[i] = (float)rnd.NextDouble() * 6.28f;
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W, v = y / (float)H;
                        // dobras: soma de senos com fase que muda devagar na altura (o pano cai torto), mais claro onde é fino
                        float f = 0.55f * Mathf.Sin((u * 9f + 0.25f * Mathf.Sin(v * 3f + ph[0])) * 6.283f + ph[1])
                                + 0.30f * Mathf.Sin((u * 17f + 0.15f * Mathf.Sin(v * 5f + ph[2])) * 6.283f + ph[3])
                                + 0.15f * (Mathf.PerlinNoise(u * 40f, v * 6f) * 2f - 1f);
                        float k = Mathf.Clamp01(0.62f + 0.32f * f);
                        // a barra de baixo e o varão em cima mais escuros (pano dobrado, sombra)
                        k *= Mathf.Lerp(0.7f, 1f, Mathf.SmoothStep(0f, 1f, v / 0.06f)) * Mathf.Lerp(0.55f, 1f, Mathf.SmoothStep(0f, 1f, (1f - v) / 0.05f));
                        byte b = (byte)Mathf.RoundToInt(k * 255f);
                        px[y * W + x] = new Color32(b, b, b, 255);
                    }
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            if (m == null) { m = new Material(unlit); AssetDatabase.CreateAsset(m, path); }
            else if (unlit != null && m.shader != unlit) m.shader = unlit;
            var tx = AssetDatabase.LoadAssetAtPath<Texture2D>(tex);
            m.SetTexture("_BaseMap", tx); m.SetColor("_BaseColor", new Color(1.48f, 0.98f, 0.48f));
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        private static Material Plain(string name, Color c, float smooth, Color? emission = null)
        {
            string path = $"Assets/_Project/Materials/Highway/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (emission.HasValue)
            {
                m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                // (2026-12-03) a palavra-chave não estava ficando salva (janelas da cidade apagadas): liga pelos dois caminhos
                m.EnableKeyword("_EMISSION"); m.SetKeyword(new UnityEngine.Rendering.LocalKeyword(m.shader, "_EMISSION"), true);
            }
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        // ================================================================ geometria
        private static Transform Group(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }

        private static Transform Site(Transform root, string name, Vector2 c, float yaw)
        {
            var t = Group(root, name);
            t.SetPositionAndRotation(new Vector3(c.x, Ground(c.x, c.y), c.y), Quaternion.Euler(0f, yaw, 0f));
            return t;
        }

        /// <summary>Ponto do mundo no chão, dado (x,z) local ao lugar.</summary>
        private static Vector3 G(Transform site, float x, float z, float up = 0f)
        {
            Vector3 w = site.TransformPoint(new Vector3(x, 0f, z));
            return new Vector3(w.x, Ground(w.x, w.z) + up, w.z);
        }

        private static Mesh UVBox(Vector3 s, float texM)
        {
            string key = $"B_{s.x:0.00}_{s.y:0.00}_{s.z:0.00}_{texM:0.0}".Replace(',', '.');
            string path = $"{MeshDir}/{key}.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            var v = new List<Vector3>(); var n = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Face(Vector3 normal, Vector3 u, Vector3 w, float su, float sw, float off)
            {
                int b = v.Count; Vector3 c = Vector3.Scale(normal, s) * 0.5f;
                for (int k = 0; k < 4; k++)
                {
                    float a = (k == 1 || k == 2) ? 0.5f : -0.5f, bb = (k >= 2) ? 0.5f : -0.5f;
                    v.Add(c + u * a * su + w * bb * sw); n.Add(normal);
                    uv.Add(new Vector2((a * su + off) / texM, (bb * sw + off * 0.5f) / texM));
                }
                tri.AddRange(new[] { b, b + 2, b + 1, b, b + 3, b + 2 });
            }
            Face(Vector3.forward, Vector3.left, Vector3.up, s.x, s.y, 0.0f);
            Face(Vector3.back, Vector3.right, Vector3.up, s.x, s.y, 0.31f);
            Face(Vector3.right, Vector3.forward, Vector3.up, s.z, s.y, 0.57f);
            Face(Vector3.left, Vector3.back, Vector3.up, s.z, s.y, 0.13f);
            Face(Vector3.up, Vector3.right, Vector3.forward, s.x, s.z, 0.71f);
            Face(Vector3.down, Vector3.left, Vector3.forward, s.x, s.z, 0.43f);
            m = new Mesh { name = key }; m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            // tangentes para o normal map
            m.RecalculateTangents(); m.RecalculateBounds();
            // garante a ordem dos triângulos virada para fora
            var tris = m.triangles; var verts = m.vertices;
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 nn = Vector3.Cross(verts[tris[i + 1]] - verts[tris[i]], verts[tris[i + 2]] - verts[tris[i]]);
                if (Vector3.Dot(nn, n[tris[i]]) < 0f) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
            }
            m.triangles = tris; m.RecalculateTangents();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Caixa com UV em metros. pos/rot locais ao pai.</summary>
        private static GameObject Part(Transform parent, string name, Vector3 lpos, Vector3 size, string mat, float yaw = 0f, bool collider = true, float pitch = 0f, float roll = 0f)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = lpos; go.transform.localRotation = Quaternion.Euler(pitch, yaw, roll);
            var material = flat[mat];
            float texM = 2f;
            go.AddComponent<MeshFilter>().sharedMesh = UVBox(size, texM);
            go.AddComponent<MeshRenderer>().sharedMaterial = material;
            if (collider) go.AddComponent<BoxCollider>();
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
            return go;
        }

        /// <summary>Peça do Blender (origem na base).</summary>
        private static GameObject Piece(Transform parent, string mesh, Vector3 lpos, float yaw, bool collider = true, string rename = null)
        {
            var go = new GameObject(rename ?? mesh); go.transform.SetParent(parent, false);
            go.transform.localPosition = lpos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f);
            if (meshes.TryGetValue(mesh, out var m))
            {
                go.AddComponent<MeshFilter>().sharedMesh = m;
                go.AddComponent<MeshRenderer>().sharedMaterial = mats[mesh];
                if (collider) go.AddComponent<BoxCollider>();
            }
            else log.AppendLine("PEÇA? " + mesh);
            return go;
        }

        private static Act6Usable Usable(GameObject go, string prompt, Vector3 size, Vector3 center, bool once = false)
        {
            var bc = go.AddComponent<BoxCollider>(); bc.isTrigger = true; bc.size = size; bc.center = center;
            var u = go.AddComponent<Act6Usable>();
            var so = new SerializedObject(u); so.FindProperty("prompt").stringValue = prompt; so.FindProperty("once").boolValue = once; so.ApplyModifiedPropertiesWithoutUndo();
            return u;
        }

        private static Light PointLight(Transform parent, string name, Vector3 lpos, Color c, float intensity, float range, bool shadows = false)
        {
            var l = new GameObject(name).AddComponent<Light>(); l.transform.SetParent(parent, false); l.transform.localPosition = lpos;
            l.type = LightType.Point; l.color = c; l.intensity = intensity; l.range = range; l.shadows = shadows ? LightShadows.Soft : LightShadows.None;
            return l;
        }

        /// <summary>Parede com vãos (porta/janela): faixas sólidas entre os vãos, peitoril e verga.
        /// Corre no eixo X local do pai, centrada em cx; espessura no Z.</summary>
        private static void Wall(Transform p, string name, float cx, float cz, float len, float h, float th, string mat, float yaw, (float x, float w, float y0, float y1)[] holes)
        {
            var g = Group(p, name); g.localPosition = new Vector3(cx, 0, cz); g.localRotation = Quaternion.Euler(0, yaw, 0);
            float x0 = -len / 2f;
            foreach (var hl in holes.OrderBy(o => o.x))
            {
                float a = hl.x - hl.w / 2f, b = hl.x + hl.w / 2f;
                if (a - x0 > 0.01f) Part(g, "Faixa", new Vector3((x0 + a) / 2f, h / 2f, 0), new Vector3(a - x0, h, th), mat);
                if (hl.y0 > 0.01f) Part(g, "Peitoril", new Vector3(hl.x, hl.y0 / 2f, 0), new Vector3(hl.w, hl.y0, th), mat);
                if (h - hl.y1 > 0.01f) Part(g, "Verga", new Vector3(hl.x, (hl.y1 + h) / 2f, 0), new Vector3(hl.w, h - hl.y1, th), mat);
                x0 = b;
            }
            if (len / 2f - x0 > 0.01f) Part(g, "Faixa", new Vector3((x0 + len / 2f) / 2f, h / 2f, 0), new Vector3(len / 2f - x0, h, th), mat);
        }

        private sealed class HouseSpec
        {
            public float w = 8f, d = 7f, h = 2.8f; public string wall = "CondoWallA", roof = "RoofTile", floor = "FloorTile";
            public bool gable = true, open = false, lit = false, glass = true; public float doorX = 0f;
            public float[] winX = { -2.4f, 2.4f };
            /// <summary>Casa do condomínio (2026-12-01): varanda, caixilhos de alumínio com grade, porta almofadada, oitão
            /// inteiriço e cumeeira (peças do Blender: CondoArch). A vila e a estação continuam com o acabamento antigo.</summary>
            public bool condo = false;
            /// <summary>(2026-12-03, estação) porta de aço no lugar da almofadada; laje plana sem telhado de zinco; peça de
            /// estrutura (pilares/cinta/rodapé/platibanda) do StationDetail por fora das paredes.</summary>
            public bool steelDoor = false, flatRoof = false; public string shell = null;
        }

        /// <summary>Casa: frente (porta) para o -Z local. Retorna o grupo (filho de p).</summary>
        private static Transform House(Transform site, string name, float x, float z, float yaw, HouseSpec hs, out List<Renderer> windows)
        {
            Vector3 gp = G(site, x, z);
            var h = new GameObject(name).transform; h.SetParent(site, true);
            h.position = gp; h.rotation = site.rotation * Quaternion.Euler(0, yaw, 0);
            float th = 0.18f, W = hs.w, D = hs.d, H = hs.h;
            Part(h, "Piso", new Vector3(0, 0.08f, 0), new Vector3(W, 0.32f, D), hs.floor);
            Part(h, "Fundacao", new Vector3(0, -0.6f, 0), new Vector3(W + 0.1f, 1.2f, D + 0.1f), "Concrete");
            float y0 = 0.24f;
            var g = Group(h, "Paredes"); g.localPosition = new Vector3(0, y0, 0);
            var front = new List<(float, float, float, float)> { (hs.doorX, 1.0f, 0f, 2.1f) };
            foreach (var wx in hs.winX) front.Add((wx, 1.2f, 1.0f, 2.1f));
            Wall(g, "Frente", 0, -D / 2 + th / 2, W, H, th, hs.wall, 0, front.ToArray());
            Wall(g, "Fundos", 0, D / 2 - th / 2, W, H, th, hs.wall, 0, new[] { (0f, 1.0f, 1.1f, 2.0f) });
            Wall(g, "Esquerda", -W / 2 + th / 2, 0, D - 2 * th, H, th, hs.wall, 90, new[] { (0f, 1.0f, 1.1f, 2.0f) });
            Wall(g, "Direita", W / 2 - th / 2, 0, D - 2 * th, H, th, hs.wall, 90, new[] { (0f, 1.0f, 1.1f, 2.0f) });
            var wl = new List<Renderer>(); windows = wl;
            // vidros / janelas (escuros, ou a luz acesa); no condomínio, caixilho de alumínio + peitoril + grade por fora
            void Pane(Vector3 lp, float yawP, float wdt, float hgt, bool lit, Vector3 outward)
            {
                var pn = Part(g, lit ? "JanelaAcesa" : "Vidro", lp, new Vector3(wdt, hgt, 0.03f), lit ? "Lit" : "Glass", yawP, true);
                wl.Add(pn.GetComponent<Renderer>());
                if (hs.condo)
                {
                    Vector3 fp = lp + outward * (th / 2f) + Vector3.down * (hgt / 2f);
                    Piece(g, wdt > 1.1f ? "WindowFrameL" : "WindowFrameS", fp, Mathf.Atan2(outward.x, outward.z) * Mathf.Rad2Deg, false);
                }
                else
                    Part(g, "Caixilho", lp + Quaternion.Euler(0, yawP, 0) * new Vector3(0, -hgt / 2 - 0.04f, -0.06f), new Vector3(wdt + 0.12f, 0.06f, 0.14f), "Frame", yawP, false);
            }
            if (hs.glass)
            {
                for (int i = 0; i < hs.winX.Length; i++) Pane(new Vector3(hs.winX[i], 1.55f, -D / 2 + th / 2), 0, 1.2f, 1.1f, hs.lit, Vector3.back);
                Pane(new Vector3(0, 1.55f, D / 2 - th / 2), 0, 1.0f, 0.9f, false, Vector3.forward);
                Pane(new Vector3(-W / 2 + th / 2, 1.55f, 0), 90, 1.0f, 0.9f, false, Vector3.left);
                Pane(new Vector3(W / 2 - th / 2, 1.55f, 0), 90, 1.0f, 0.9f, hs.lit, Vector3.right);
            }
            if (hs.condo)
            {
                // batente + alisares + soleira, e a folha almofadada (ou porta de aço na estação)
                // DoorLeaf no Unity vai de 0 → +0,96 (dobradiça na esquerda); SteelDoor vai de −0,96 → 0 (dobradiça na direita)
                Piece(g, "DoorFrame", new Vector3(hs.doorX, 0f, -D / 2 + th), 0f, false);
                if (hs.steelDoor)
                {
                    float hingeX = hs.doorX + 0.47f;
                    float hingeZ = hs.open ? (-D / 2f - 0.03f) : (-D / 2f + th * 0.5f);
                    Piece(g, "SteelDoor", new Vector3(hingeX, 0.01f, hingeZ), hs.open ? -104f : 0f, true, hs.open ? "PortaAberta" : "Porta");
                }
                else
                {
                    var leaf = Piece(g, "DoorLeaf", new Vector3(hs.doorX - 0.48f, 0.01f, -D / 2 + th / 2), hs.open ? -94f : 0f, true, hs.open ? "PortaAberta" : "Porta");
                    if (hs.open) leaf.transform.localPosition += new Vector3(0f, 0f, 0.05f);
                }
            }
            else
            {
                // (2026-12-05) casas da vila: batente de madeira escura nas portas + caixilhos nas janelas laterais/fundos
                // (acaba com os vãos crus cortados na parede) e folha de porta rústica com travessas
                float dz = -D / 2f + th / 2f;
                Part(g, "BatenteE", new Vector3(hs.doorX - 0.49f, 1.05f, dz), new Vector3(0.06f, 2.12f, th + 0.05f), "DarkWood", 0f, false);
                Part(g, "BatenteD", new Vector3(hs.doorX + 0.49f, 1.05f, dz), new Vector3(0.06f, 2.12f, th + 0.05f), "DarkWood", 0f, false);
                Part(g, "BatenteC", new Vector3(hs.doorX, 2.10f, dz), new Vector3(1.06f, 0.07f, th + 0.05f), "DarkWood", 0f, false);
                // molduras nas janelas laterais e de fundos (não deixa buracos quadrados sem batente)
                void RusticWinFrame(Vector3 lp, float yawW, float ww, float wh)
                {
                    var wf = Group(g, "MolduraJanela"); wf.localPosition = lp; wf.localRotation = Quaternion.Euler(0f, yawW, 0f);
                    Part(wf, "Peitoril", new Vector3(0f, -wh / 2f - 0.03f, 0f), new Vector3(ww + 0.14f, 0.07f, th + 0.08f), "DarkWood", 0f, false);
                    Part(wf, "Verga", new Vector3(0f, wh / 2f + 0.03f, 0f), new Vector3(ww + 0.10f, 0.06f, th + 0.05f), "DarkWood", 0f, false);
                    Part(wf, "LateralE", new Vector3(-ww / 2f - 0.025f, 0f, 0f), new Vector3(0.05f, wh, th + 0.04f), "DarkWood", 0f, false);
                    Part(wf, "LateralD", new Vector3(ww / 2f + 0.025f, 0f, 0f), new Vector3(0.05f, wh, th + 0.04f), "DarkWood", 0f, false);
                    Part(wf, "Divisor", new Vector3(0f, 0f, 0f), new Vector3(0.035f, wh, 0.035f), "DarkWood", 0f, false);
                }
                if (!hs.glass)
                {
                    RusticWinFrame(new Vector3(0f, 1.55f, D / 2f - th / 2f), 0f, 1.0f, 0.9f);
                    RusticWinFrame(new Vector3(-W / 2f + th / 2f, 1.55f, 0f), 90f, 1.0f, 0.9f);
                    RusticWinFrame(new Vector3(W / 2f - th / 2f, 1.55f, 0f), 90f, 1.0f, 0.9f);
                }
                if (!hs.open)
                {
                    var dr = Part(g, "Porta", new Vector3(hs.doorX, 1.04f, dz), new Vector3(0.92f, 2.06f, 0.055f), "Wood");
                    Part(dr.transform, "TravessaSup", new Vector3(0f, 0.58f, -0.035f), new Vector3(0.84f, 0.10f, 0.025f), "DarkWood", 0f, false);
                    Part(dr.transform, "TravessaInf", new Vector3(0f, -0.58f, -0.035f), new Vector3(0.84f, 0.10f, 0.025f), "DarkWood", 0f, false);
                    Part(dr.transform, "TravessaDiag", new Vector3(0f, 0f, -0.035f), new Vector3(0.09f, 1.32f, 0.022f), "DarkWood", 0f, false, 0f, -32f);
                }
                else
                {
                    var dp = Part(g, "PortaAberta", new Vector3(hs.doorX - 0.45f, 1.04f, -D / 2f + th + 0.45f), new Vector3(0.05f, 2.06f, 0.92f), "Wood");
                    dp.transform.localRotation = Quaternion.Euler(0f, 18f, 0f);
                    Part(dp.transform, "TravessaSup", new Vector3(0.035f, 0.58f, 0f), new Vector3(0.025f, 0.10f, 0.84f), "DarkWood", 0f, false);
                    Part(dp.transform, "TravessaInf", new Vector3(0.035f, -0.58f, 0f), new Vector3(0.025f, 0.10f, 0.84f), "DarkWood", 0f, false);
                }
            }
            if (hs.shell != null) Piece(h, hs.shell, Vector3.zero, 0f, false, "Estrutura");
            // forro + telhado
            Part(h, "Laje", new Vector3(0, y0 + H + 0.06f, 0), new Vector3(W, 0.12f, D), "Concrete");
            if (hs.gable)
            {
                float rise = D * 0.22f, half = D / 2 + 0.45f, ang = Mathf.Atan2(rise, D / 2) * Mathf.Rad2Deg, len = half / Mathf.Cos(ang * Mathf.Deg2Rad);
                float yb = y0 + H + 0.12f;
                Part(h, "TelhadoA", new Vector3(0, yb + rise / 2, -half / 2 + 0.22f), new Vector3(W + 0.7f, 0.1f, len), hs.roof, 0, true, -ang);
                Part(h, "TelhadoB", new Vector3(0, yb + rise / 2, half / 2 - 0.22f), new Vector3(W + 0.7f, 0.1f, len), hs.roof, 0, true, ang);
                // (2026-12-05) oitão triangular inteiriço + cumeeira em TODAS as casas (acaba com a escadinha de 5 blocos)
                foreach (float sx in new[] { -W / 2 + th / 2, W / 2 - th / 2 })
                {
                    var oi = new GameObject("Oitao"); oi.transform.SetParent(h, false); oi.transform.localPosition = new Vector3(sx, yb, 0);
                    oi.AddComponent<MeshFilter>().sharedMesh = GableMesh(D, rise, th);
                    oi.AddComponent<MeshRenderer>().sharedMaterial = flat[hs.wall];
                    GameObjectUtility.SetStaticEditorFlags(oi, StaticEditorFlags.BatchingStatic);
                }
                Part(h, "Cumeeira", new Vector3(0, yb + rise + 0.03f, 0), new Vector3(W + 0.76f, 0.11f, 0.34f), hs.roof, 0, false);
            }
            else if (!hs.flatRoof)
            {
                float ang = 9f;
                float yb = y0 + H + 0.06f;
                float rise = D * Mathf.Tan(ang * Mathf.Deg2Rad);
                Part(h, "TelhadoZinco", new Vector3(0, yb + rise * 0.5f + 0.06f, 0), new Vector3(W + 0.85f, 0.06f, D + 0.95f), hs.roof, 0, true, -ang);
                // empena dos fundos + triângulos laterais fechando a fenda aberta sob o telhado de zinco
                Part(h, "Empena", new Vector3(0, yb + rise * 0.5f, D / 2 - th / 2), new Vector3(W, rise + 0.04f, th), hs.wall, 0, false);
                foreach (float sx in new[] { -W / 2 + th / 2, W / 2 - th / 2 })
                {
                    var ts = new GameObject("EmpenaLateral"); ts.transform.SetParent(h, false); ts.transform.localPosition = new Vector3(sx, yb, 0);
                    ts.AddComponent<MeshFilter>().sharedMesh = ShedSideMesh(D, rise, th);
                    ts.AddComponent<MeshRenderer>().sharedMaterial = flat[hs.wall];
                    GameObjectUtility.SetStaticEditorFlags(ts, StaticEditorFlags.BatchingStatic);
                }
                // frechal de madeira visível sob o beiral da frente
                Part(h, "Frechal", new Vector3(0, yb + 0.04f, -D / 2f - 0.12f), new Vector3(W + 0.6f, 0.09f, 0.09f), "DarkWood", 0, false);
            }
            if (hs.condo && hs.shell == null)
            {
                // VARANDA: piso no nível da casa (2,1 m de fundo), degrau, duas colunas, laje com testeira, arandela e capacho
                var v = Group(h, "Varanda");
                float pz = -D / 2, dep = 2.1f;
                Part(v, "PisoVaranda", new Vector3(0, -0.03f, pz - dep / 2), new Vector3(W, 0.54f, dep), "FloorTile");
                Part(v, "BaseVaranda", new Vector3(0, -0.68f, pz - dep / 2), new Vector3(W - 0.04f, 1.0f, dep - 0.04f), "Concrete");
                Part(v, "Degrau", new Vector3(hs.doorX, -0.04f, pz - dep - 0.18f), new Vector3(1.8f, 0.28f, 0.36f), "Concrete");
                foreach (int sx in new[] { -1, 1 })
                    Part(v, "Coluna", new Vector3(sx * (W / 2 - 0.25f), y0 + 1.36f, pz - dep + 0.2f), new Vector3(0.22f, 2.72f, 0.22f), hs.wall);
                Part(v, "LajeVaranda", new Vector3(0, y0 + 2.79f, pz - dep / 2 - 0.05f), new Vector3(W + 0.2f, 0.14f, dep + 0.1f), "Concrete");
                Part(v, "Testeira", new Vector3(0, y0 + 2.76f, pz - dep - 0.03f), new Vector3(W + 0.24f, 0.26f, 0.06f), hs.wall, 0, false);
                Piece(v, "PorchLamp", new Vector3(hs.doorX + 0.85f, y0 + 1.75f, pz), 180f, false);
                Piece(v, "Doormat", new Vector3(hs.doorX, y0 + 0.002f, pz - 0.4f), 180f, false);
            }
            return h;
        }

        /// <summary>Oitão: prisma triangular (base D no Z, altura rise, espessura th no X), UV em metros.</summary>
        private static Mesh GableMesh(float D, float rise, float th)
        {
            string key = $"Gable_{D:0.00}_{rise:0.00}_{th:0.00}".Replace(',', '.');
            string path = $"{MeshDir}/{key}.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            float hx = th / 2f, hz = D / 2f;
            Vector3 a = new Vector3(0, 0, -hz), b = new Vector3(0, 0, hz), c = new Vector3(0, rise, 0);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                int i = v.Count; v.AddRange(new[] { p0, p1, p2, p3 });
                Vector3 e = (p1 - p0).normalized, n = Vector3.Cross(p1 - p0, p3 - p0).normalized, f = Vector3.Cross(n, e);
                foreach (var p in new[] { p0, p1, p2, p3 }) uv.Add(new Vector2(Vector3.Dot(p, e) / 2f, Vector3.Dot(p, f) / 2f));
                tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            foreach (float sx in new[] { -hx, hx })
            {
                int i = v.Count; Vector3 o = new Vector3(sx, 0, 0);
                v.AddRange(new[] { a + o, b + o, c + o });
                foreach (var p in new[] { a, b, c }) uv.Add(new Vector2(p.z / 2f, p.y / 2f));
                if (sx < 0) tri.AddRange(new[] { i, i + 2, i + 1 }); else tri.AddRange(new[] { i, i + 1, i + 2 });
            }
            Vector3 L = new Vector3(-hx, 0, 0), R = new Vector3(hx, 0, 0);
            Quad(a + R, c + R, c + L, a + L);   // água da frente
            Quad(c + R, b + R, b + L, c + L);   // água de trás
            m = new Mesh { name = key }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            // garante as faces viradas para fora (do centro do prisma)
            var tris = m.triangles; var verts = m.vertices; Vector3 ctr = new Vector3(0, rise / 3f, 0);
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 p0 = verts[tris[i]], p1 = verts[tris[i + 1]], p2 = verts[tris[i + 2]];
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2) / 3f - ctr) < 0f) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
            }
            m.triangles = tris; m.RecalculateNormals(); m.RecalculateTangents();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Empena lateral de telhado de uma água (triângulo retângulo ao longo de Z, sobe de -D/2 até +D/2).</summary>
        private static Mesh ShedSideMesh(float D, float rise, float th)
        {
            string key = $"ShedSide_{D:0.00}_{rise:0.00}_{th:0.00}".Replace(',', '.');
            string path = $"{MeshDir}/{key}.asset";
            var m = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (m != null) return m;
            float hx = th / 2f, hz = D / 2f;
            Vector3 a = new Vector3(0, 0, -hz), b = new Vector3(0, 0, hz), c = new Vector3(0, rise, hz);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            void Quad(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3)
            {
                int i = v.Count; v.AddRange(new[] { p0, p1, p2, p3 });
                Vector3 e = (p1 - p0).normalized, n = Vector3.Cross(p1 - p0, p3 - p0).normalized, f = Vector3.Cross(n, e);
                foreach (var p in new[] { p0, p1, p2, p3 }) uv.Add(new Vector2(Vector3.Dot(p, e) / 2f, Vector3.Dot(p, f) / 2f));
                tri.AddRange(new[] { i, i + 2, i + 1, i, i + 3, i + 2 });
            }
            foreach (float sx in new[] { -hx, hx })
            {
                int i = v.Count; Vector3 o = new Vector3(sx, 0, 0);
                v.AddRange(new[] { a + o, b + o, c + o });
                foreach (var p in new[] { a, b, c }) uv.Add(new Vector2(p.z / 2f, p.y / 2f));
                if (sx < 0) tri.AddRange(new[] { i, i + 2, i + 1 }); else tri.AddRange(new[] { i, i + 1, i + 2 });
            }
            Vector3 L = new Vector3(-hx, 0, 0), R = new Vector3(hx, 0, 0);
            Quad(a + R, c + R, c + L, a + L);
            Quad(b + R, c + R, c + L, b + L);
            m = new Mesh { name = key }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            var tris = m.triangles; var verts = m.vertices; Vector3 ctr = new Vector3(0, rise / 3f, hz * 0.33f);
            for (int i = 0; i < tris.Length; i += 3)
            {
                Vector3 p0 = verts[tris[i]], p1 = verts[tris[i + 1]], p2 = verts[tris[i + 2]];
                if (Vector3.Dot(Vector3.Cross(p1 - p0, p2 - p0), (p0 + p1 + p2) / 3f - ctr) < 0f) { int t = tris[i + 1]; tris[i + 1] = tris[i + 2]; tris[i + 2] = t; }
            }
            m.triangles = tris; m.RecalculateNormals(); m.RecalculateTangents();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ---------------------------------------------------------------- assentar no chão (2026-12-01)
        // Pedido: "nenhum asset flutuando ou enterrado". Depois de montar, cada objeto de chão desce/sobe até o que estiver
        // embaixo dele (piso, varanda, calçada, terreno), medido por raios em 5 pontos; personagem pelos vértices da pose.
        private static readonly List<GameObject> settle = new List<GameObject>();
        private static readonly List<GameObject> settleOrigin = new List<GameObject>();

        private static GameObject S(GameObject go) { if (go != null) settle.Add(go); return go; }
        private static GameObject SO(GameObject go) { if (go != null) settleOrigin.Add(go); return go; }

        private static void SettleAll()
        {
            Physics.SyncTransforms();
            int n = 0;
            foreach (var go in settle) if (go != null && Settle(go)) n++;
            foreach (var go in settleOrigin)
            {
                if (go == null) continue;
                var own = new HashSet<Collider>(go.GetComponentsInChildren<Collider>(true));
                if (GroundBelow(go.transform.position + Vector3.up * 3f, 8f, own, out float gy)) { go.transform.position = new Vector3(go.transform.position.x, gy, go.transform.position.z); n++; }
            }
            log.AppendLine($"Assentados no chão: {n} de {settle.Count + settleOrigin.Count}.");
            settle.Clear(); settleOrigin.Clear();
            Physics.SyncTransforms();
        }

        private static bool GroundBelow(Vector3 from, float dist, HashSet<Collider> own, out float y)
        {
            y = 0f;
            foreach (var hit in Physics.RaycastAll(from, Vector3.down, dist, ~0, QueryTriggerInteraction.Ignore).OrderBy(x => x.distance))
            { if (own.Contains(hit.collider)) continue; y = hit.point.y; return true; }
            return false;
        }

        private static bool Settle(GameObject go)
        {
            var rs = go.GetComponentsInChildren<Renderer>(true).Where(r => !(r is LineRenderer) && !(r is ParticleSystemRenderer)).ToArray();
            if (rs.Length == 0) return false;
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
            float bottom = b.min.y;
            var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true);
            if (smrs.Length > 0)
            {
                float vmin = float.MaxValue;
                foreach (var smr in smrs)
                {
                    var bm = new Mesh(); smr.BakeMesh(bm, true);
                    foreach (var p in bm.vertices) vmin = Mathf.Min(vmin, smr.transform.TransformPoint(p).y);
                    UnityEngine.Object.DestroyImmediate(bm);
                }
                if (vmin < float.MaxValue) bottom = vmin;
            }
            var own = new HashSet<Collider>(go.GetComponentsInChildren<Collider>(true));
            float best = float.MinValue, low = float.MaxValue; int hits = 0;
            foreach (var o in new[] { Vector2.zero, new Vector2(-.35f, -.35f), new Vector2(.35f, -.35f), new Vector2(-.35f, .35f), new Vector2(.35f, .35f) })
            {
                var from = new Vector3(b.center.x + o.x * b.size.x, b.max.y + 0.2f, b.center.z + o.y * b.size.z);
                // apoio = o mais alto ATÉ 25 cm acima da base atual (ignora o tampo de uma mesa vizinha, um muro ao lado...)
                if (GroundBelow(from, b.size.y + 6f, own, out float gy)) { if (gy <= bottom + 0.25f) best = Mathf.Max(best, gy); else low = Mathf.Min(low, gy); hits++; }
            }
            if (hits == 0) return false;
            if (best == float.MinValue) best = low;   // tudo embaixo era mais alto: fica no mais baixo
            go.transform.position += Vector3.up * (best - bottom - 0.004f);
            return true;
        }

        // ================================================================ CONDOMÍNIO
        private sealed class CondoRefs
        {
            public Act6Usable logUse, intercomUse, mapUse, moradorUse, chargeUse;
            public Transform gate, entry, house3Point, backGatePoint; public GameObject moradora, morador, chargingPhone;
            public List<Light> lamps = new List<Light>(); public Light moradoraLight, porch; public AudioSource speaker; public Vector3 exit;
        }

        private static CondoRefs BuildCondo(Transform site, Scene scene)
        {
            var r = new CondoRefs();
            settle.Clear(); settleOrigin.Clear();
            // muro (70 × 60), portão na frente (-Z), saída de pedestre nos fundos (+Z)
            var walls = Group(site, "Muro");
            const float WX = 35f, WZ = 30f, WH = 2.4f;
            void MuroSeg(Vector3 a, Vector3 b)
            {
                Vector3 c = (a + b) / 2f, d = b - a; float len = d.magnitude;
                // o eixo X da caixa corre ao longo do trecho (local ao lugar): yaw = atan2(−dz, dx)
                float yaw = Mathf.Atan2(-d.z, d.x) * Mathf.Rad2Deg;
                // segmentos de 6 m seguindo o chão
                int n = Mathf.CeilToInt(len / 6f);
                for (int i = 0; i < n; i++)
                {
                    Vector3 p = Vector3.Lerp(a, b, (i + 0.5f) / n);
                    var seg = Part(walls, "Muro", site.InverseTransformPoint(G(site, p.x, p.z)) + Vector3.up * (WH / 2 - 0.3f), new Vector3(len / n + 0.3f, WH + 0.6f, 0.22f), "Concrete", yaw);
                    Part(walls, "Capa", seg.transform.localPosition + Vector3.up * (WH / 2 + 0.33f), new Vector3(len / n + 0.35f, 0.08f, 0.32f), "Concrete", yaw, false);
                }
            }
            MuroSeg(new Vector3(-WX, 0, -WZ), new Vector3(-3.2f, 0, -WZ)); MuroSeg(new Vector3(3.2f, 0, -WZ), new Vector3(WX, 0, -WZ));
            MuroSeg(new Vector3(-WX, 0, WZ), new Vector3(-1.4f, 0, WZ)); MuroSeg(new Vector3(1.4f, 0, WZ), new Vector3(WX, 0, WZ));
            MuroSeg(new Vector3(-WX, 0, -WZ), new Vector3(-WX, 0, WZ)); MuroSeg(new Vector3(WX, 0, -WZ), new Vector3(WX, 0, WZ));
            // pilares nas quatro quinas e nas pontas das aberturas: o perímetro fecha
            foreach (var q in new[] { new Vector2(-WX, -WZ), new Vector2(WX, -WZ), new Vector2(-WX, WZ), new Vector2(WX, WZ), new Vector2(-1.4f, WZ), new Vector2(1.4f, WZ) })
                Part(walls, "PilarMuro", site.InverseTransformPoint(G(site, q.x, q.y)) + Vector3.up * (WH / 2 - 0.2f), new Vector3(0.45f, WH + 0.8f, 0.45f), "Concrete");
            // pilares do portão + PÓRTICO DE ENTRADA + placa visível à direita + câmeras + cerca elétrica no topo do muro
            float gy = site.InverseTransformPoint(G(site, 0, -WZ)).y;
            foreach (float px in new[] { -3.5f, 3.5f }) Part(walls, "PilarPortao", new Vector3(px, gy + 1.45f, -WZ), new Vector3(0.65f, 3.5f, 0.65f), "CondoWallA");
            Part(walls, "PorticoViga", new Vector3(0f, gy + 3.25f, -WZ), new Vector3(8.2f, 0.42f, 1.25f), "CondoWallA", 0f, false);
            Part(walls, "PorticoTesteira", new Vector3(0f, gy + 3.49f, -WZ), new Vector3(8.32f, 0.09f, 1.32f), "SteelDark", 0f, false);
            r.lamps.Add(PointLight(walls, "LuzPorticoE", new Vector3(-2.1f, gy + 2.95f, -WZ - 0.25f), new Color(1f, 0.84f, 0.58f), 1.5f, 7.5f, false));
            r.lamps.Add(PointLight(walls, "LuzPorticoD", new Vector3(2.1f, gy + 2.95f, -WZ - 0.25f), new Color(1f, 0.84f, 0.58f), 1.5f, 7.5f, false));
            // letreiro "Residencial Mirante" à DIREITA do portão (100% visível chegando da estrada, fora de trás da guarita!)
            Piece(walls, "CondoSign", new Vector3(6.6f, gy + 1.62f, -WZ - 0.14f), 180f, false);
            Part(walls, "SpotPlaca", new Vector3(6.6f, gy + 2.28f, -WZ - 0.32f), new Vector3(0.28f, 0.08f, 0.36f), "SteelDark", 0f, false);
            r.lamps.Add(PointLight(walls, "LuzPlacaCondo", new Vector3(6.6f, gy + 2.18f, -WZ - 0.65f), new Color(1f, 0.86f, 0.64f), 0.95f, 4.2f, false));
            Piece(walls, "CCTVCam", new Vector3(-3.5f, gy + 2.65f, -WZ - 0.35f), 180f, false, "CameraSeguranca");
            Piece(walls, "CCTVCam", new Vector3(3.5f, gy + 2.65f, -WZ + 0.35f), 0f, false, "CameraSeguranca");
            // cerca elétrica (hastes + 2 fios contínuos sobre os trechos do muro da frente e fundos)
            {
                var ef = Group(walls, "CercaEletrica");
                var efMat = flat["SteelDark"];
                void FenceRun(Vector3 a, Vector3 b)
                {
                    float len = Vector3.Distance(a, b); int n = Mathf.Max(2, Mathf.CeilToInt(len / 5.5f));
                    var pts1 = new Vector3[n + 1]; var pts2 = new Vector3[n + 1];
                    for (int i = 0; i <= n; i++)
                    {
                        Vector3 p = Vector3.Lerp(a, b, i / (float)n);
                        Vector3 lp = site.InverseTransformPoint(G(site, p.x, p.z));
                        Part(ef, "HasteCerca", lp + Vector3.up * (WH + 0.25f), new Vector3(0.035f, 0.56f, 0.035f), "SteelDark", 0f, false);
                        pts1[i] = site.TransformPoint(lp + Vector3.up * (WH + 0.32f));
                        pts2[i] = site.TransformPoint(lp + Vector3.up * (WH + 0.50f));
                    }
                    foreach (var pts in new[] { pts1, pts2 })
                    {
                        var lr = new GameObject("FioCerca").AddComponent<LineRenderer>(); lr.transform.SetParent(ef, false);
                        lr.useWorldSpace = true; lr.widthMultiplier = 0.010f; lr.sharedMaterial = efMat;
                        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        lr.positionCount = pts.Length; lr.SetPositions(pts);
                    }
                }
                FenceRun(new Vector3(-WX, 0, -WZ), new Vector3(-3.9f, 0, -WZ));
                FenceRun(new Vector3(3.9f, 0, -WZ), new Vector3(WX, 0, -WZ));
                FenceRun(new Vector3(-WX, 0, WZ), new Vector3(-1.7f, 0, WZ));
                FenceRun(new Vector3(1.7f, 0, WZ), new Vector3(WX, 0, WZ));
                FenceRun(new Vector3(-WX, 0, -WZ), new Vector3(-WX, 0, WZ));
                FenceRun(new Vector3(WX, 0, -WZ), new Vector3(WX, 0, WZ));
            }
            // saída de pedestre nos fundos (+Z): portãozinho de serviço aberto + placa 100% acoplada na face interna do muro + arandela!
            {
                float bgy = site.InverseTransformPoint(G(site, 0f, WZ)).y;
                var backGate = Piece(walls, "PedGate", new Vector3(-1.18f, bgy, WZ + 0.52f), -94f, true, "PortaoTrilhaFundos");
                Part(walls, "PlacaTrilhaBase", new Vector3(2.25f, bgy + 1.85f, WZ - 0.13f), new Vector3(0.95f, 0.34f, 0.04f), "SteelDark", 0f, false);
                var btxt = new GameObject("TextoTrilhaFundos"); btxt.transform.SetParent(walls, false);
                btxt.transform.localPosition = new Vector3(2.25f, bgy + 1.85f, WZ - 0.155f); btxt.transform.localRotation = Quaternion.identity;
                var btmp = btxt.AddComponent<TextMeshPro>(); btmp.text = "TRILHA / TORRE"; btmp.fontSize = 0.95f; btmp.color = new Color(0.92f, 0.86f, 0.72f); btmp.alignment = TextAlignmentOptions.Center;
                btmp.rectTransform.sizeDelta = new Vector2(0.92f, 0.30f);
                Piece(walls, "PorchLamp", new Vector3(2.25f, bgy + 2.20f, WZ - 0.12f), 180f, false, "ArandelaFundos");
                r.lamps.Add(PointLight(walls, "LuzSaidaFundos", new Vector3(1.9f, bgy + 2.18f, WZ - 0.55f), new Color(1f, 0.76f, 0.44f), 1.35f, 8.5f, false));
                r.backGatePoint = Group(site, "PontoPortaoFundos"); r.backGatePoint.position = G(site, 0f, WZ - 1.5f, 0.2f);
            }
            // portão de correr (fecha o vão de 6 m; desliza para +X por trás do muro)
            var gate = Group(site, "PortaoDeCorrer"); gate.localPosition = new Vector3(5.7f, gy, -WZ + 0.3f);   // já aberto, recolhido atrás do muro
            Piece(gate, "SlidingGate", Vector3.zero, 180f);
            r.gate = gate;
            // cancela levantada, do lado de fora, junto da guarita
            S(Piece(site, "BoomBarrier", new Vector3(-4.4f, gy, -WZ - 1.1f), 180f, true));
            // quadro de avisos na face de dentro do muro, ao lado do portão
            Piece(walls, "NoticeBoard", new Vector3(-6.2f, gy + 1.15f, -WZ + 0.11f), 0f, false);

            // rua interna: calçamento, meio-fio, calçadas de 2 m dos dois lados, bocas de lobo, avental de entrada, faixa e poças
            Part(site, "Calcamento", new Vector3(0, gy + 0.02f, 0), new Vector3(8f, 0.06f, 2 * WZ - 0.5f), "Paving", 0, true);
            var street = Group(site, "RuaInterna");
            GroundPatch(site, street, "AventalCondo", 0f, -WZ - 2.4f, 5.4f, 2.7f, 0f, flat["GravelApron"], 0.042f, 8);
            // faixa de pedestres discreta logo após o portão
            for (int k = 0; k < 5; k++)
                Part(street, "FaixaPedestre_" + k, new Vector3(-2.4f + k * 1.2f, gy + 0.056f, -26.8f), new Vector3(0.55f, 0.01f, 2.2f), "Frame", 0f, false);
            // poças reflexivas pós-chuva junto às sarjetas e entrada
            foreach (var (px, pz, prx, prz, pyaw) in new[] {
                (0.6f, -WZ - 1.6f, 1.8f, 1.1f, 12f), (-2.9f, -21.2f, 1.3f, 1.8f, 6f), (2.9f, -7.2f, 1.2f, 1.7f, -8f),
                (-2.9f, 6.8f, 1.3f, 1.9f, 10f), (2.8f, 20.6f, 1.4f, 1.7f, -12f), (-0.4f, 28.4f, 1.6f, 1.1f, 20f)
            })
                GroundPatch(site, street, "PocaCondo", px, pz, prx, prz, pyaw, flat["Puddle"], 0.062f, 6);
            // calçada externa ligando a porta da guarita ao portão
            Part(street, "CalcadaGuaritaCondo", new Vector3(-5.05f, gy + 0.03f, -WZ - 2.35f), new Vector3(2.9f, 0.14f, 2.9f), "Concrete", 0f, true);
            foreach (int sx in new[] { -1, 1 })
            {
                Part(street, "MeioFio", new Vector3(sx * 4.07f, gy + 0.085f, 0), new Vector3(0.15f, 0.2f, 2 * WZ - 0.5f), "Concrete");
                Part(street, "Calcada", new Vector3(sx * 5.07f, gy + 0.07f, 0), new Vector3(1.85f, 0.15f, 2 * WZ - 0.5f), "Concrete");
                for (int k = 0; k < 4; k++)
                    Piece(street, "DrainGrate", new Vector3(sx * 3.62f, gy + 0.05f, -21f + k * 14f), 90f, false, "BocaDeLobo");
            }
            S(Piece(street, "TrafficSign10", new Vector3(5.2f, gy, -25.5f), 180f, true));

            // guarita (fora do muro, à esquerda do portão, porta virada para o portão — com batente, porta aberta e interior completo)
            var booth = new GameObject("Guarita").transform; booth.SetParent(site, false);
            booth.localPosition = new Vector3(-7.5f, gy, -WZ - 3.4f);
            Part(booth, "Piso", new Vector3(0, 0.08f, 0), new Vector3(2.8f, 0.16f, 2.8f), "FloorTile");
            Part(booth, "FundacaoGuarita", new Vector3(0, -0.45f, 0), new Vector3(2.9f, 0.9f, 2.9f), "Concrete");
            Wall(booth, "Frente", 0, -1.31f, 2.8f, 2.5f, 0.18f, "CondoWallA", 0, new[] { (0f, 1.8f, 1.0f, 2.1f) });
            Wall(booth, "Fundos", 0, 1.31f, 2.8f, 2.5f, 0.18f, "CondoWallA", 0, new (float, float, float, float)[0]);
            Wall(booth, "Esq", -1.31f, 0, 2.44f, 2.5f, 0.18f, "CondoWallA", 90, new (float, float, float, float)[0]);
            Wall(booth, "Dir", 1.31f, 0, 2.44f, 2.5f, 0.18f, "CondoWallA", 90, new[] { (0f, 0.95f, 0f, 2.1f) });
            // batente de madeira escura + folha de porta aberta 90° encostada para fora (vão 100% livre para a luz vazar!)
            Part(booth, "BatenteGuaritaE", new Vector3(1.31f, 1.21f, -0.48f), new Vector3(0.22f, 2.12f, 0.06f), "DarkWood", 0f, false);
            Part(booth, "BatenteGuaritaD", new Vector3(1.31f, 1.21f, 0.48f), new Vector3(0.22f, 2.12f, 0.06f), "DarkWood", 0f, false);
            Part(booth, "BatenteGuaritaC", new Vector3(1.31f, 2.26f, 0f), new Vector3(0.22f, 0.07f, 1.02f), "DarkWood", 0f, false);
            var bDoor = Part(booth, "PortaGuaritaAberta", new Vector3(1.44f, 1.18f, -0.92f), new Vector3(0.05f, 2.04f, 0.86f), "DarkWood", -10f, true);
            Part(booth, "Laje", new Vector3(0, 2.6f, 0), new Vector3(3.4f, 0.18f, 3.4f), "Concrete");
            Part(booth, "TesteiraGuarita", new Vector3(0, 2.71f, 0), new Vector3(3.48f, 0.08f, 3.48f), "SteelDark", 0f, false);
            Piece(booth, "PorchLamp", new Vector3(1.42f, 2.22f, 0.72f), 90f, false, "ArandelaGuarita");
            Part(booth, "VidroGuarita", new Vector3(0, 1.55f, -1.31f), new Vector3(1.8f, 1.1f, 0.03f), "Glass");
            Piece(booth, "WindowFrameS", new Vector3(0, 1.0f, -1.4f), 180f, false, "CaixilhoGuarita").transform.localScale = new Vector3(1.8f, 1.22f, 1f);
            Piece(booth, "CCTVCam", new Vector3(1.0f, 2.45f, -1.4f), 180f, false, "CameraSeguranca");
            r.lamps.Add(PointLight(booth, "LuzGuarita", new Vector3(0, 2.35f, 0), new Color(1f, 0.92f, 0.76f), 1.9f, 7f));
            // BANCADA ORGANIZADA (tampo x ∈ [−0,80, +0,80], z ∈ [0,60, 1,20]): monitor CFTV 100% em cima do canto esquerdo,
            // caneca à frente, rádio ao fundo, livro de ocorrências no meio e ponta direita livre só para o celular carregar
            const float top = 0.16f + 0.78f;   // tampo da bancada
            Piece(booth, "GuardDesk2", new Vector3(0f, 0.16f, 0.9f), 180f, true, "Bancada");
            // monitor CFTV apoiado no tampo da mesa (x = −0,56, dentro do tampo [−0,8, +0,8]!)
            Part(booth, "MonitorBase", new Vector3(-0.56f, top + 0.015f, 1.04f), new Vector3(0.20f, 0.03f, 0.14f), "SteelDark", 160f, false);
            Part(booth, "MonitorHaste", new Vector3(-0.56f, top + 0.07f, 1.05f), new Vector3(0.05f, 0.10f, 0.04f), "SteelDark", 160f, false);
            Part(booth, "MonitorCFTV", new Vector3(-0.56f, top + 0.22f, 1.04f), new Vector3(0.36f, 0.23f, 0.045f), "SteelDark", 160f, false);
            Part(booth, "MonitorTela", new Vector3(-0.55f, top + 0.22f, 1.015f), new Vector3(0.32f, 0.19f, 0.015f), "Glass", 160f, false);
            Piece(booth, "PortableRadio", new Vector3(-0.18f, top, 1.09f), 174f, false, "Radio");
            Piece(booth, "CoffeeMug", new Vector3(-0.56f, top, 0.74f), 25f, false, "CanecaPorteiro");
            Piece(booth, "NoticeBoard", new Vector3(-0.35f, 1.62f, 1.20f), 180f, false, "QuadroGuarita");
            var book = Piece(booth, "LogBook", new Vector3(-0.08f, top, 0.80f), 184f, false, "CadernoOcorrencias");
            r.logUse = Usable(book, "Ler o caderno", new Vector3(0.36f, 0.1f, 0.3f), new Vector3(0, 0.03f, 0));
            S(Piece(booth, "GuardChair", new Vector3(-0.4f, 0.16f, 0.15f), 14f, true, "Cadeira"));
            S(Piece(booth, "WaterFilter", new Vector3(-0.92f, 0.16f, -0.86f), 30f, true, "FiltroDeBarro"));
            Piece(booth, "KeyBoard", new Vector3(-1.22f, 1.35f, -0.35f), 90f, false, "QuadroDeChaves");
            PrefabProp("Prefabs/Junk/FoldedNewspaper.prefab", booth, new Vector3(0.72f, 0.17f, -0.88f), 35f, 1f, false);
            // a tomada (parede dos fundos, por dentro, logo acima da ponta direita da bancada) — o celular dela carrega aqui
            Vector3 outletPos = new Vector3(0.52f, 1.1f, 1.215f);
            var outlet = Piece(booth, "WallOutlet", outletPos, 180f, false);
            r.chargeUse = Usable(outlet, "Carregar o celular", new Vector3(0.5f, 0.45f, 0.5f), new Vector3(0, -0.1f, 0.25f));
            var cp = new GameObject("CelularCarregando"); cp.transform.SetParent(booth, false);
            Piece(cp.transform, "Charger", outletPos + new Vector3(0f, -0.025f, -0.012f), 180f, false);
            var phonePos = new Vector3(0.52f, top + 0.004f, 0.97f);
            var phonePf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Cellphone.fbx");
            if (phonePf != null)
            {
                var ph = (GameObject)PrefabUtility.InstantiatePrefab(phonePf, cp.transform);
                ph.transform.localPosition = phonePos; ph.transform.localRotation = Quaternion.identity;
                var prs = ph.GetComponentsInChildren<Renderer>(true);
                if (prs.Length > 0)
                {
                    Bounds pb = prs[0].bounds; foreach (var q in prs) pb.Encapsulate(q.bounds);
                    float big = Mathf.Max(pb.size.x, pb.size.y, pb.size.z); if (big > 0.001f) ph.transform.localScale *= 0.15f / big;
                    // deitado plano na bancada: testa os 3 eixos e escolhe a rotação que deixa a MENOR altura (espessura) em Y
                    Quaternion bestRot = Quaternion.identity; float minH = float.MaxValue;
                    foreach (var cand in new[] { Quaternion.Euler(0f, 8f, 0f), Quaternion.Euler(90f, 8f, 0f), Quaternion.Euler(0f, 8f, 90f) })
                    {
                        ph.transform.localRotation = cand;
                        pb = prs[0].bounds; foreach (var q in prs) pb.Encapsulate(q.bounds);
                        if (pb.size.y < minH) { minH = pb.size.y; bestRot = cand; }
                    }
                    ph.transform.localRotation = bestRot;
                    // apoiado no tampo
                    pb = prs[0].bounds; foreach (var q in prs) pb.Encapsulate(q.bounds);
                    ph.transform.position += Vector3.up * (booth.TransformPoint(new Vector3(0, top, 0)).y - pb.min.y + 0.002f);
                }
                foreach (var c in ph.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            }
            // cabo: desce da tomada rente à parede, deita no tampo e vai reto até o pé do celular (nada no caminho)
            var cable = new GameObject("Cabo").AddComponent<LineRenderer>(); cable.transform.SetParent(cp.transform, false);
            cable.useWorldSpace = false; cable.widthMultiplier = 0.006f; cable.sharedMaterial = flat["Frame"];
            var cpts = new[] { outletPos + new Vector3(0f, -0.05f, -0.03f), new Vector3(0.52f, top + 0.06f, 1.2f), new Vector3(0.52f, top + 0.012f, 1.19f), new Vector3(0.53f, top + 0.004f, 1.14f), new Vector3(0.525f, top + 0.004f, 1.06f), phonePos + new Vector3(0f, 0.004f, 0.075f) };
            cable.positionCount = cpts.Length; cable.SetPositions(cpts);
            PointLight(cp.transform, "BrilhoDaTela", phonePos + new Vector3(0, 0.07f, 0), new Color(0.55f, 0.72f, 1f), 0.11f, 0.9f);
            r.chargingPhone = cp;

            // as casas: duas fileiras viradas para a rua interna (x = 0) — Casa 3 em tijolo cru (obra parada!)
            var houses = Group(site, "Casas");
            int[] numbers = { 1, 3, 5, 2, 4, 7 };
            string[] houseWalls = { "CondoWallA", "Brick", "Brick", "CondoWallB", "CondoWallA", "CondoWallC" };
            float[] zs = { -14f, 2f, 18f };
            for (int i = 0; i < 6; i++)
            {
                bool left = i >= 3; int num = numbers[i];
                float x = left ? -17f : 17f, z = zs[i % 3];
                var hs = new HouseSpec { w = 9f, d = 8f, wall = houseWalls[i], lit = num == 7, open = false, glass = true, condo = true };
                var h = House(houses, $"Casa_{num}", x, z, left ? -90f : 90f, hs, out var wins);
                // placa de número na fachada à ESQUERDA da porta (nunca sobrepõe a arandela à direita!)
                Part(h, "PlacaNumero", new Vector3(-0.82f, 2.02f, -4.02f), new Vector3(0.34f, 0.30f, 0.03f), "SteelDark", 0f, false);
                var plate = new GameObject("Numero"); plate.transform.SetParent(h, false); plate.transform.localPosition = new Vector3(-0.82f, 2.02f, -4.045f);
                plate.transform.localRotation = Quaternion.identity;
                var tmp = plate.AddComponent<TextMeshPro>(); tmp.text = num.ToString(); tmp.fontSize = 2.4f; tmp.color = new Color(0.92f, 0.90f, 0.85f); tmp.alignment = TextAlignmentOptions.Center;
                tmp.rectTransform.sizeDelta = new Vector2(0.32f, 0.32f);
                // piso de garagem/pátio de concreto (carros não estacionam no mato, e o morador da 7 varre concreto limpo!)
                Part(h, "PisoGaragem", new Vector3(2.55f, 0.02f, -8.35f), new Vector3(3.55f, 0.12f, 5.2f), "Concrete", 0f, true);
                Lot(h, num, hs.wall, num == 7);
                if (num == 3)
                {
                    // obra parada: tábuas pregadas nas janelas frontais + ponto de pensamento contextual na calçada
                    foreach (float wx in new[] { -2.3f, 2.3f })
                        for (int b = 0; b < 3; b++)
                            Part(h, "TabuaObra", new Vector3(wx, 1.42f + b * 0.34f, -4.04f), new Vector3(1.36f, 0.14f, 0.04f), "Wood", 0f, false, 0f, (b - 1) * 4f);
                    r.house3Point = Group(site, "PontoCasa3"); r.house3Point.position = G(site, 5.2f, 2f, 0.2f);
                }
                if (num == 7)
                {
                    var inside = PointLight(h, "LuzDaSala", new Vector3(-2.3f, 2.2f, -1.6f), new Color(1f, 0.72f, 0.42f), 3.2f, 9f, false);
                    r.moradoraLight = inside;
                    var porch = PointLight(h, "LuzDaVaranda", new Vector3(0f, 2.6f, -4.6f), new Color(1f, 0.8f, 0.55f), 1.8f, 7.5f, false);
                    r.porch = porch;
                    // (rodada 3) o morador VARRE o quintal da frente (pátio da garagem cimentado) até ela chegar; a conversa é ali
                    r.morador = S(MoradorAtPorch(h));
                    var talk = new GameObject("MoradorConversa"); talk.transform.SetParent(h, false); talk.transform.localPosition = new Vector3(2.4f, 0f, -8.4f);
                    r.moradorUse = Usable(talk, "Falar com o morador", new Vector3(1.2f, 2f, 1.2f), new Vector3(0, 1f, 0));
                    if (r.morador != null && r.morador.TryGetComponent<Act6Morador>(out var mor)) mor.carry = talk.transform;

                    // interfone: pilar de alvenaria na calçada, ao lado do portãozinho do lote
                    var ip = S(Piece(h, "IntercomPillar", new Vector3(-1.62f, 0f, -11.45f), 180f));
                    r.intercomUse = Usable(ip, "Tocar o interfone", new Vector3(0.6f, 0.6f, 0.6f), new Vector3(0, 1.2f, 0.1f));
                    var sp = new GameObject("AltoFalante").AddComponent<AudioSource>(); sp.transform.SetParent(ip.transform, false); sp.transform.localPosition = new Vector3(0, 1.25f, 0.3f);
                    sp.spatialBlend = 0.85f; sp.minDistance = 1.5f; sp.maxDistance = 14f; sp.playOnAwake = false;
                    sp.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3800f;
                    sp.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 380f;
                    sp.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = 0.35f;
                    r.speaker = sp;
                }
            }
            // muros de divisa entre os lotes (da calçada até o muro de fora)
            var lots = Group(site, "Divisas");
            foreach (int sx in new[] { -1, 1 })
                foreach (float zb in new[] { -22f, -6f, 10f, 26f })
                {
                    float x0 = sx * 6.1f, x1 = sx * 34.85f, cx = (x0 + x1) / 2f, len = Mathf.Abs(x1 - x0);
                    float ly = site.InverseTransformPoint(G(site, cx, zb)).y;
                    Part(lots, "Divisa", new Vector3(cx, ly + 0.8f, zb), new Vector3(len, 2.0f, 0.15f), "CondoWallA");
                    Part(lots, "CapaDivisa", new Vector3(cx, ly + 1.83f, zb), new Vector3(len, 0.06f, 0.24f), "Concrete", 0, false);
                }
            // postes de concreto com luminária sódio quente (clima intimista de noite na serra, valoriza a Casa 7 e a Guarita!)
            for (int k = 0; k < 3; k++)
                foreach (int sx in new[] { 1, -1 })
                {
                    float pz = sx > 0 ? -18f + k * 16f : -10f + k * 16f;
                    var pole = S(Piece(site, "StreetLamp", new Vector3(sx * 5.0f, gy + 0.15f, pz), sx > 0 ? 0f : 180f, true, "Poste")).transform;
                    var l = new GameObject("Lampada").AddComponent<Light>(); l.transform.SetParent(pole, false); l.transform.localPosition = new Vector3(-1.33f, 6.75f, 0);
                    l.transform.localRotation = Quaternion.Euler(90, 0, 0); l.type = LightType.Spot; l.spotAngle = 114f; l.range = 17f; l.intensity = 13f; l.color = new Color(1f, 0.74f, 0.44f);
                    l.shadows = LightShadows.None; r.lamps.Add(l);
                }
            // área técnica sudoeste: caixa d'água coletiva sobre base de concreto + Casa de Bombas com tubulação e gradil!
            Part(site, "BaseCaixaDagua", new Vector3(-27.5f, gy + 0.05f, -26.2f), new Vector3(4.2f, 0.28f, 4.2f), "Concrete");
            S(Piece(site, "WaterTower", new Vector3(-27.5f, gy + 0.18f, -26.2f), 18f, true, "CaixaDaguaColetiva"));
            {
                var pump = Group(site, "CasaDeBombas"); pump.localPosition = new Vector3(-21.2f, gy, -26.2f);
                Part(pump, "PisoBombas", new Vector3(0f, 0.08f, 0f), new Vector3(3.0f, 0.22f, 2.8f), "Concrete");
                Part(pump, "CorpoBombas", new Vector3(0f, 1.15f, 0f), new Vector3(2.8f, 2.1f, 2.6f), "CondoWallA");
                Part(pump, "LajeBombas", new Vector3(0f, 2.26f, 0f), new Vector3(3.2f, 0.14f, 3.0f), "Concrete");
                Piece(pump, "SteelDoor", new Vector3(1.42f, 0.15f, -0.46f), 90f, false, "PortaBombas");
                Piece(pump, "WallVent", new Vector3(0f, 1.65f, 1.33f), 0f, false);
                Piece(pump, "MeterBox", new Vector3(1.43f, 1.15f, 0.78f), 90f, false);
                Piece(pump, "SignHighVoltage", new Vector3(1.44f, 1.55f, 0.15f), 90f, false);
                Part(pump, "TuboAgua", new Vector3(-3.1f, 0.45f, 0f), new Vector3(3.6f, 0.12f, 0.12f), "SteelDark", 0f, false);
                Part(pump, "TuboSobe", new Vector3(-4.9f, 2.2f, 0f), new Vector3(0.12f, 3.6f, 0.12f), "SteelDark", 0f, false);
                // caminho de acesso + tambor/materiais de manutenção do condomínio
                Part(site, "CalcadaAreaTecnica", new Vector3(-13.0f, gy + 0.03f, -26.2f), new Vector3(13.5f, 0.12f, 1.2f), "Concrete", 0f, false);
                S(Piece(site, "DrumCluster", new Vector3(-16.2f, gy, -28.4f), 35f, true, "TamboresManutencao"));
            }
            DressCondo(site, houses, scene);
            DressCondoMore(site, houses, gy, r.lamps);
            DressCondoLife(site, houses);
            DressCondoPerimeter(site);
            r.entry = Group(site, "CondoEntry"); r.entry.position = G(site, 0, -WZ - 9f, 0.1f); r.entry.rotation = site.rotation;
            r.exit = G(site, 0, WZ + 2f);
            SettleAll();
            PowerLines(site, houses);   // depois de assentar: os fios ligam os pontos já no lugar final
            return r;
        }

        /// <summary>Frente do lote (local da casa, 11 m à frente do centro = beira da calçada): mureta com grade, pilares,
        /// portãozinho de pedestre, portão de garagem, bloco do padrão de energia com a caixa de correio e o número.</summary>
        private static void Lot(Transform h, int num, string wallMat, bool open)
        {
            var g = Group(h, "Lote");
            const float fz = -11.0f, mh = 0.75f;
            void Mureta(float x0, float x1)
            {
                float len = x1 - x0, cx = (x0 + x1) / 2f;
                Part(g, "Mureta", new Vector3(cx, mh / 2f - 0.1f, fz), new Vector3(len, mh + 0.2f, 0.15f), wallMat);
                Part(g, "CapaMureta", new Vector3(cx, mh + 0.025f, fz), new Vector3(len + 0.02f, 0.05f, 0.22f), "Concrete", 0, false);
                int n = Mathf.Max(1, Mathf.CeilToInt(len / 3.05f)); float seg = len / n;
                for (int i = 0; i < n; i++)
                {
                    var gr = Piece(g, "FenceGrille", new Vector3(x0 + seg * (i + 0.5f), mh + 0.05f, fz), 0f, false, "Grade");
                    gr.transform.localScale = new Vector3((seg - 0.02f) / 3.0f, 1f, 1f);
                }
            }
            Mureta(-7.9f, -1.2f); Mureta(4.2f, 7.9f);
            foreach (float px in new[] { -7.9f, -1.2f, 4.2f, 7.9f })
            {
                Part(g, "Pilar", new Vector3(px, 0.9f, fz), new Vector3(0.3f, 2.0f, 0.3f), wallMat);
                Part(g, "CapaPilar", new Vector3(px, 1.92f, fz), new Vector3(0.36f, 0.06f, 0.36f), "Concrete", 0, false);
            }
            // bloco do padrão (entre o portãozinho e o portão da garagem): medidor, caixa de correio, número
            Part(g, "BlocoPadrao", new Vector3(0.4f, 0.8f, fz), new Vector3(1.2f, 1.8f, 0.3f), wallMat);
            Part(g, "CapaBloco", new Vector3(0.4f, 1.72f, fz), new Vector3(1.26f, 0.06f, 0.36f), "Concrete", 0, false);
            Piece(g, "MeterBox", new Vector3(0.68f, 0.85f, fz - 0.15f), 180f, false, "Medidor");
            Piece(g, "PillarMailbox", new Vector3(0.12f, 0.95f, fz - 0.15f), 180f, false, "CaixaDeCorreio");
            var no = new GameObject("NumeroLote"); no.transform.SetParent(g, false); no.transform.localPosition = new Vector3(0.12f, 1.45f, fz - 0.152f);
            no.transform.localRotation = Quaternion.identity;
            var tmp = no.AddComponent<TextMeshPro>(); tmp.text = num.ToString(); tmp.fontSize = 2.2f; tmp.color = new Color(0.12f, 0.1f, 0.08f); tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(0.4f, 0.4f);
            if (open)
            {
                // aberto para dentro do lote, girado na dobradiça junto do pilar
                const float ang = -98f; Vector3 hinge = new Vector3(-1.05f, 0f, fz);
                Piece(g, "PedGate", hinge + Quaternion.Euler(0, ang, 0) * new Vector3(0.5f, 0f, 0f), ang, true, "Portaozinho");
            }
            else Piece(g, "PedGate", new Vector3(-0.7f, 0f, fz), 0f, true, "Portaozinho");
            Piece(g, "GarageGate", new Vector3(2.6f, 0f, fz), 0f, true, "PortaoGaragem");
            // (2026-12-02) poste do padrão: o eletroduto sobe do bloco até 5,3 m e recebe o ramal que vem do poste da rua
            Piece(g, "ServiceMast", new Vector3(0.85f, 1.75f, fz + 0.05f), 180f, false, "PosteDoPadrao");
            // caminho de pedras do portãozinho até o degrau da varanda, com dois balizadores
            S(Piece(g, "Walkway", new Vector3(-0.7f, 0f, fz + 0.15f), 0f, false, "CaminhoDePedras"));
            S(Piece(g, "Bollard", new Vector3(-1.05f, 0f, fz + 1.4f), 0f, false, "Balizador"));
            S(Piece(g, "Bollard", new Vector3(0.45f, 0f, fz + 3.6f), 0f, false, "Balizador"));
        }

        /// <summary>CONDOMÍNIO, SEGUNDA RODADA (pedido 2026-12-02: "da para aumentar a complexidade de riqueza de assets").
        /// Telhados: aquecedor solar (coletores + reservatório) e antenas de TV. Rua: lombada, tampas de bueiro, hidrante,
        /// placa com o nome da rua, espelho convexo na saída, abrigo de lixo do lado de fora. Faixa da frente à direita:
        /// parquinho (caixa de areia com balanço, escorregador), quiosque com churrasqueira, lixeiras de coleta seletiva e um
        /// poste próprio. Lotes: casinha de cachorro (casa 2), a obra parada da casa 3 (carrinho de mão, escada encostada,
        /// sacos de cimento). Rede elétrica (cruzetas, transformador, fios, ramais) em <see cref="PowerLines"/>.</summary>
        private static void DressCondoMore(Transform site, Transform houses, float gy, List<Light> lamps)
        {
            var g = Group(site, "Detalhes2");
            Vector3 L(float x, float z) => G(site, x, z);
            GameObject AtSite(string piece, float x, float z, float yaw, bool col = true, string rename = null, float up = 0f)
            {
                var go = Piece(g, piece, Vector3.zero, 0f, col, rename);
                go.transform.position = L(x, z) + Vector3.up * up; go.transform.rotation = site.rotation * Quaternion.Euler(0, yaw, 0);
                return go;
            }
            // ---- telhados (casas 9 × 8, pé-direito 2,8, água da frente: ver House)
            const float W = 9f, D = 8f, Hh = 2.8f, y0 = 0.24f;
            float yb = y0 + Hh + 0.12f, rise = D * 0.22f, half = D / 2 + 0.45f, ang = Mathf.Atan2(rise, D / 2), zc = -half / 2 + 0.22f;
            float RoofY(float z) => yb + rise / 2 + (z - zc) * Mathf.Tan(ang) + 0.05f / Mathf.Cos(ang);   // topo da água da frente (z < 0)
            foreach (Transform h in houses)
            {
                if (!h.name.StartsWith("Casa_")) continue;
                string n = h.name.Substring(5);
                if (n == "1" || n == "2" || n == "4" || n == "7")
                {
                    float zs = -2.4f * Mathf.Cos(ang);
                    var sh = Piece(h, "SolarHeater", new Vector3(n == "4" ? 1.9f : -1.9f, RoofY(zs), zs), 0f, false, "AquecedorSolar");
                    sh.transform.localRotation = Quaternion.Euler(-ang * Mathf.Rad2Deg, 0f, 0f);
                }
                if (n == "2" || n == "3" || n == "5" || n == "1")
                    Piece(h, "TVAntenna", new Vector3(n == "1" ? 3.6f : -3.7f, yb + rise + 0.085f, 0f), n == "3" ? 35f : 75f, false, "AntenaTV");
                if (n == "2") S(Piece(h, "DogHouse", new Vector3(-5.6f, 0f, -8.4f), 28f, true, "CasinhaDoCachorro"));
                if (n == "3")
                {
                    // obra parada bem caracterizada: carrinho de mão, sacos de cimento, pallets, lona, tambores e escada
                    S(Piece(h, "Wheelbarrow", new Vector3(-1.9f, 0f, -8.9f), 38f, true, "CarrinhoDeMao"));
                    S(Piece(h, "CementBags", new Vector3(1.6f, 0f, -9.4f), -8f, true, "SacosDeCimento"));
                    S(DressVillagePierProp(PrefabProp("Prefabs/Pier/Pallets empilhados.prefab", h, new Vector3(3.1f, 0.08f, -8.2f), 14f, 0.85f, true, "PalletsObra")));
                    S(DressVillagePierProp(PrefabProp("Prefabs/Pier/Carga sob lona.prefab", h, new Vector3(-4.2f, 0f, -7.8f), 22f, 0.80f, true, "LonaObra")));
                    S(Piece(h, "DrumCluster", new Vector3(4.2f, 0.08f, -6.2f), 45f, true, "TamboresObra"));
                    Piece(h, "Ladder", new Vector3(W / 2, 0.02f, 1.4f), 90f, false, "EscadaEncostada");
                }
            }
            // ---- rua
            AtSite("SpeedBump", 0f, -17.2f, 0f, false, "Lombada", 0.05f).transform.position = site.TransformPoint(new Vector3(0f, gy + 0.05f, -17.2f));
            foreach (var (x, z) in new[] { (1.6f, -4f), (-1.4f, 12.5f), (1.2f, 24f) })
            {
                var mh = Piece(g, "Manhole", Vector3.zero, 0f, false, "TampaDeBueiro");
                mh.transform.position = site.TransformPoint(new Vector3(x, gy + 0.052f, z)); mh.transform.rotation = site.rotation * Quaternion.Euler(0, x * 40f, 0);
            }
            S(AtSite("Hydrant", -5.45f, -1.2f, 90f, true, "Hidrante"));
            S(AtSite("StreetNameSign", 5.65f, -27.3f, 0f, true, "PlacaDaRua"));
            S(AtSite("ConvexMirror", 4.55f, -28.4f, -25f, true, "EspelhoConvexo"));
            S(AtSite("TrashShelter", 10.6f, -31.25f, 180f, true, "AbrigoDeLixo"));
            // ---- parquinho + quiosque mobiliado + caminho de acesso (faixa da frente à direita, longe do portão recolhido!)
            Part(g, "CalcadaLazer", new Vector3(16.2f, gy + 0.03f, -24.2f), new Vector3(20.5f, 0.12f, 1.35f), "Concrete", 0f, false);
            S(AtSite("SandBox", 18.5f, -26.5f, 0f, false, "CaixaDeAreia"));
            S(AtSite("SwingSet", 18.5f, -26.5f, 0f, true, "Balanco"));
            S(AtSite("Slide", 12.2f, -26.2f, 90f, true, "Escorregador"));
            S(AtSite("GardenBench", 15.2f, -23.0f, 180f, true, "BancoParquinhoA"));
            S(AtSite("GardenBench", 21.8f, -23.0f, 180f, true, "BancoParquinhoB"));
            S(AtSite("Kiosk", 28.4f, -26.2f, 180f, true, "Quiosque"));
            S(AtSite("PlasticTable", 28.4f, -26.2f, 15f, true, "MesaQuiosque"));
            S(AtSite("PlasticChair", 27.5f, -25.8f, 75f, true, "CadeiraQuiosqueA"));
            S(AtSite("PlasticChair", 29.3f, -26.5f, -110f, true, "CadeiraQuiosqueB"));
            S(AtSite("PlasticChair", 28.5f, -27.1f, 15f, true, "CadeiraQuiosqueC"));
            lamps.Add(PointLight(g, "LuzQuiosque", new Vector3(28.4f, gy + 2.55f, -26.2f), new Color(1f, 0.78f, 0.46f), 0.75f, 6.5f, false));
            S(AtSite("RecycleBins", 12.0f, -29.2f, 0f, true, "ColetaSeletiva"));
            SO(Veg("PalmA", g, L(23.4f, -28.6f), 40f, 0.8f)); SO(Veg("ShrubA", g, L(25.2f, -23.5f), 120f, 0.7f)); SO(Veg("Banana", g, L(33.4f, -23.4f), 200f, 0.8f));
            var pl = S(AtSite("StreetLamp", 6.55f, -23.6f, 180f, true, "PosteParquinho")).transform;
            var l = new GameObject("Lampada").AddComponent<Light>(); l.transform.SetParent(pl, false); l.transform.localPosition = new Vector3(-1.33f, 6.75f, 0);
            l.transform.localRotation = Quaternion.Euler(90, 0, 0); l.type = LightType.Spot; l.spotAngle = 115f; l.range = 16f; l.intensity = 10f; l.color = new Color(1f, 0.74f, 0.44f);
            l.shadows = LightShadows.None; lamps.Add(l);
        }

        /// <summary>RODADA 3 (2026-12-02): mais vida cotidiana nos lotes (peças do CondoLife.fbx). Canteiro de tijolo com
        /// plantas junto da mureta, lixeira de rodas no portão, vasos de barro e ferramentas de jardim na varanda, rede
        /// armada entre a coluna e a parede (casas 4 e 5), gaiola pendurada na laje (2 e 5), tanque de lavar roupa e banco
        /// de madeira no quintal de trás, regador. Arandelas acesas fraquinhas nas casas habitadas.</summary>
        private static void DressCondoLife(Transform site, Transform houses)
        {
            var g = Group(site, "Detalhes3");
            var rnd = new System.Random(303);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            GameObject At(string piece, Transform h, Vector3 local, float yawLocal, bool col = true, string rename = null)
            {
                var go = Piece(g, piece, Vector3.zero, 0f, col, rename);
                go.transform.position = h.TransformPoint(local); go.transform.rotation = h.rotation * Quaternion.Euler(0, yawLocal, 0);
                return go;
            }
            string[] bedPlants = { "Fern", "ShrubB", "ShrubC", "Fern" };
            foreach (Transform h in houses)
            {
                if (!h.name.StartsWith("Casa_")) continue;
                string n = h.name.Substring(5);
                bool lived = n != "3";
                if (lived)
                {
                    // canteiro de tijolo colado na mureta (lado do portãozinho), com plantas baixas
                    S(At("FlowerBed", h, new Vector3(-4.4f, 0f, -10.45f), 0f, true, "Canteiro"));
                    for (int k = 0; k < 3; k++)
                    {
                        Vector3 bp = h.TransformPoint(new Vector3(-4.95f + k * 0.55f, 0f, -10.45f)); bp.y = Ground(bp.x, bp.z) + 0.25f;
                        Veg(bedPlants[(k + n[0]) % bedPlants.Length], g, bp, R(0, 360), R(0.28f, 0.4f));
                    }
                    // lixeira de rodas para dentro do portão da garagem
                    S(At("WheelieBin", h, new Vector3(5.05f, 0f, -10.45f), 180f + R(-12, 12), true, "LixeiraRodas"));
                    // tanque no muro dos fundos + banco no quintal de trás
                    S(At("LaundrySink", h, new Vector3(2.4f, 0f, 4.0f), 0f, true, "Tanque"));
                    if (n == "1" || n == "4" || n == "7") S(At("WoodBench", h, new Vector3(-2.6f, 0f, 6.4f), R(-10, 10), true, "BancoQuintal"));
                }
                // varanda: vasos de barro + ferramentas encostadas na parede (do lado direito da porta)
                if (n == "2" || n == "4" || n == "5" || n == "7") S(At("PotCluster", h, new Vector3(3.0f, 0.24f, -4.55f), R(0, 360), false, "VasosDeBarro"));
                if (n == "7" || n == "1") At("GardenTools", h, new Vector3(4.05f, 0.24f, -4.02f), 180f, false, "FerramentasJardim");
                if (n == "7") S(At("WateringCan", h, new Vector3(-3.2f, 0f, -9.8f), 35f, false, "Regador"));
                // rede armada da coluna da esquerda até um gancho na parede da frente
                if (n == "4" || n == "5")
                {
                    Vector3 a = new Vector3(-4.25f, 0.24f, -5.9f), b = new Vector3(-1.45f, 0.24f, -4.06f), mid = (a + b) * 0.5f, dir = b - a;
                    float yaw = Mathf.Atan2(-dir.z, dir.x) * Mathf.Rad2Deg, sx = dir.magnitude / 3.0f;
                    var hm = At("Hammock", h, mid, yaw, false, "Rede"); hm.transform.localScale = new Vector3(sx, 1f, 1f);
                }
                // gaiola pendurada na laje da varanda
                if (n == "2" || n == "5") At("BirdCage", h, new Vector3(2.4f, 2.95f, -5.25f), R(0, 360), false, "Gaiola");
                // VIDA SONORA (sem NPC visível): fontes 3D dentro das casas, abafadas pela parede (passa-baixa); o cachorro da 2 lá fora
                switch (n)
                {
                    case "1": HouseSound(h, "HwyHouseTalkLoop", new Vector3(-2.2f, 1.4f, -2.6f), 0.45f, true); break;
                    case "2": HouseSound(h, "HwyHouseKitchenLoop", new Vector3(2.0f, 1.3f, 2.6f), 0.4f, true); HouseSound(h, "HwyHouseDogLoop", new Vector3(-5.6f, 0.5f, -8.4f), 0.55f, false); break;
                    case "4": HouseSound(h, "HwyHouseRadioLoop", new Vector3(-2.0f, 1.4f, -2.4f), 0.4f, true); break;
                    case "5": HouseSound(h, "HwyHouseTVLoop", new Vector3(2.2f, 1.3f, -2.5f), 0.5f, true); HouseSound(h, "HwyHouseStepsLoop", new Vector3(-1.5f, 1.2f, 1.5f), 0.35f, true); break;
                    case "7": HouseSound(h, "HwyHouseTVLoop", new Vector3(-2.3f, 1.3f, -2.2f), 0.3f, true); break;
                }
                // arandela acesa (fraca) nas casas habitadas que não são a 7 (a 7 tem a luz da varanda do roteiro)
                if (lived && n != "7" && (n == "1" || n == "5" || n == "2"))
                    PointLight(h, "LuzArandela", new Vector3(0.85f, 0.24f + 1.85f, -4.25f), new Color(1f, 0.78f, 0.5f), 0.55f, 4.5f);
            }
        }

        private static void HouseSound(Transform h, string clip, Vector3 local, float vol, bool inside)
        {
            var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/{clip}.wav");
            if (c == null) { log.AppendLine("SOM? " + clip); return; }
            var go = new GameObject("Som_" + clip.Replace("HwyHouse", "").Replace("Loop", "")); go.transform.SetParent(h, false); go.transform.localPosition = local;
            var src = go.AddComponent<AudioSource>();
            src.clip = c; src.loop = true; src.playOnAwake = true; src.volume = vol;
            src.spatialBlend = 1f; src.rolloffMode = AudioRolloffMode.Logarithmic; src.minDistance = inside ? 1.6f : 2.5f; src.maxDistance = inside ? 20f : 32f;
            src.dopplerLevel = 0f; src.spread = 40f; src.priority = 180;
            if (inside) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1600f;    // atrás da parede
            go.AddComponent<TheDelivery.Act6.RandomStartLoop>();
        }

        /// <summary>Rede elétrica do condomínio: cruzeta com isoladores em cada poste da rua, transformador num deles, os fios
        /// de um poste ao outro (e saindo por cima do muro em direção à estrada) e o ramal de cada casa, do poste até o
        /// eletroduto do padrão. Fios = LineRenderer com catenária.</summary>
        private static void PowerLines(Transform site, Transform houses)
        {
            var wire = Plain("HwyWire", new Color(0.035f, 0.035f, 0.038f), 0.35f);
            var gw = Group(site, "Fiacao");
            var poles = new List<Transform>();
            foreach (Transform t in site) if (t.name == "Poste") poles.Add(t);
            foreach (var pole in poles) Piece(pole, "PoleCrossArm", new Vector3(0f, 6.55f, 0f), 180f, false, "Cruzeta");
            Vector3 Ins(Transform pole, int i) => pole.TransformPoint(new Vector3(0.14f, 6.78f, (i - 1) * 0.85f));
            Vector3 Spool(Transform pole, int i) => pole.TransformPoint(new Vector3(0.15f, 6.55f - 1.1f - i * 0.2f, 0f));
            void Wire(Vector3 a, Vector3 b, float width)
            {
                var lr = new GameObject("Fio").AddComponent<LineRenderer>(); lr.transform.SetParent(gw, false);
                lr.useWorldSpace = true; lr.widthMultiplier = width; lr.sharedMaterial = wire; lr.numCapVertices = 0;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.receiveShadows = false;
                float span = Vector3.Distance(a, b), sag = 0.12f + span * 0.022f; const int N = 18;
                lr.positionCount = N + 1;
                for (int k = 0; k <= N; k++) { float t = k / (float)N; lr.SetPosition(k, Vector3.Lerp(a, b, t) + Vector3.down * (sag * 4f * t * (1f - t))); }
            }
            // os postes de cada lado da rua, em ordem ao longo dela
            foreach (int side in new[] { 1, -1 })
            {
                var row = poles.Where(p => Mathf.Sign(site.InverseTransformPoint(p.position).x) == side).OrderBy(p => site.InverseTransformPoint(p.position).z).ToList();
                for (int k = 0; k + 1 < row.Count; k++)
                    for (int i = 0; i < 3; i++) { Wire(Ins(row[k], i), Ins(row[k + 1], i), 0.016f); Wire(Spool(row[k], i), Spool(row[k + 1], i), 0.013f); }
                if (row.Count > 0)
                {
                    // poste externo de chegada no acesso do condomínio (acaba com fios terminando no ar no céu!)
                    var first = row[0]; var last = row[row.Count - 1];
                    Vector3 extPos = site.InverseTransformPoint(G(site, side * 5.4f, -54f));
                    var extPole = Piece(gw, "StreetLamp", extPos, side > 0 ? 0f : 180f, true, "PosteExterno_" + (side > 0 ? "D" : "E")).transform;
                    Piece(extPole, "PoleCrossArm", new Vector3(0f, 6.55f, 0f), 180f, false, "CruzetaExterna");
                    for (int i = 0; i < 3; i++)
                    {
                        Wire(Ins(first, i), Ins(extPole, i), 0.016f);
                        Vector3 lo = Ins(last, i); Vector3 outB = site.TransformPoint(site.InverseTransformPoint(lo) + new Vector3(0f, -1.2f, 22f));
                        Wire(lo, outB, 0.016f);
                    }
                }
                if (side == 1 && row.Count > 1) Piece(row[1], "PoleTransformer", new Vector3(0f, 4.4f, 0f), 180f, false, "Transformador");
            }
            // ramal de cada casa: do poste mais perto até a curva do eletroduto do padrão
            foreach (Transform h in houses)
            {
                var mast = h.Find("Lote/PosteDoPadrao"); if (mast == null || poles.Count == 0) continue;
                Vector3 tip = mast.TransformPoint(new Vector3(0f, 3.5f, 0.17f));
                var pole = poles.OrderBy(p => (p.position - tip).sqrMagnitude).First();
                Wire(Spool(pole, 1), tip, 0.02f);
            }
            log.AppendLine($"Rede elétrica: {poles.Count} postes, {gw.childCount} fios");
        }

        /// <summary>CONDOMÍNIO MAIS RICO (pedidos 2026-12-01): no quintal da frente plantas e o carro na garagem; na varanda
        /// vasos, cadeiras e mesa de plástico; nas laterais ar-condicionado, abrigo de gás, mangueira e parabólica; no
        /// quintal de trás varal com roupa; bicicleta à venda na casa 4, brinquedos na casa 5, entulho na casa 3 (vazia);
        /// na calçada lixeiras com sacos, bancos com vasos e canteiros.</summary>
        private static void DressCondo(Transform site, Transform houses, Scene scene)
        {
            var g = Group(site, "Detalhes");
            var rnd = new System.Random(17);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            string[] cars = { "CarHatch", "CarSedan", "CarWagon" };
            int ci = 0;
            GameObject At(string piece, Transform h, Vector3 local, float yawLocal, bool col = true, string rename = null)
            {
                var go = Piece(g, piece, Vector3.zero, 0f, col, rename);
                go.transform.position = h.TransformPoint(local); go.transform.rotation = h.rotation * Quaternion.Euler(0, yawLocal, 0);
                return go;
            }
            foreach (Transform h in houses)
            {
                if (!h.name.StartsWith("Casa_")) continue;
                string n = h.name.Substring(5);
                bool empty = n == "3";
                // lateral: ar-condicionado (parede esquerda), abrigo de gás (direita)
                if (!empty) Piece(h, "ACUnit", new Vector3(-4.62f, 1.9f, R(-1.5f, 1.5f)), -90f, false);
                if (n == "1" || n == "4" || n == "5" || n == "7") S(At("GasCage", h, new Vector3(4.86f, 0.3f, 1.6f), 90f));
                // varanda: vasos sempre; cadeiras e mesa de plástico em duas casas
                for (int k = 0; k < 2; k++) S(At("PlantPot", h, new Vector3(-1.1f + k * 2.2f, 0.4f, -4.45f), 0f, false));
                if (n == "1" || n == "2" || n == "7")
                {
                    S(At("PlasticTable", h, new Vector3(-3.0f, 0.4f, -5.0f), R(0, 90)));
                    S(At("PlasticChair", h, new Vector3(-3.85f, 0.4f, -4.6f), 200f + R(-15, 15)));
                    S(At("PlasticChair", h, new Vector3(-2.15f, 0.4f, -5.6f), 25f + R(-15, 15)));
                }
                if (n == "1" || n == "2" || n == "7") Piece(h, "SatelliteDish", new Vector3(4.5f, 2.55f, 2.2f), 90f, false);
                if (n == "2" || n == "5") Piece(h, "HoseReel", new Vector3(-3.3f, 0.6f, -4.0f), 180f, false);
                // quintal da frente: plantas
                SO(Veg(R(0, 1) < 0.5f ? "PalmA" : "Banana", g, h.TransformPoint(new Vector3(-4.2f, 0f, -8.0f)), R(0, 360), R(0.55f, 0.8f)));
                SO(Veg("ShrubA", g, h.TransformPoint(new Vector3(-6.2f, 0f, -9.8f)), R(0, 360), R(0.5f, 0.7f)));
                SO(Veg("ShrubC", g, h.TransformPoint(new Vector3(-6.6f, 0f, -6.8f)), R(0, 360), R(0.5f, 0.7f)));
                // quintal de trás: plantas e varal
                SO(Veg("ShrubC", g, h.TransformPoint(new Vector3(4.0f, 0f, 6.2f)), R(0, 360), R(0.6f, 0.9f)));
                SO(Veg(R(0, 1) < 0.5f ? "Banana" : "PalmB", g, h.TransformPoint(new Vector3(-5.5f, 0f, 9.5f)), R(0, 360), R(0.6f, 0.85f)));
                if (n == "1" || n == "2" || n == "7" || n == "4") S(At("Clothesline", h, new Vector3(R(-1f, 1f), 0f, 8.2f), R(-8, 8)));
                // garagem: carro parado no quintal da frente (a casa vazia não tem)
                if (!empty && ci < 4)
                {
                    Vector3 cp = h.TransformPoint(new Vector3(2.6f, 0f, -8.7f));
                    cp.y = Ground(cp.x, cp.z) + 0.02f;
                    S(ParkedCar(cars[ci % cars.Length], g, cp, h.eulerAngles.y + 90f + R(-4, 4)));
                    ci++;
                }
                if (n == "4") S(At("Bicycle", h, new Vector3(-2.4f, 0f, -7.0f), 74f));          // "Vendo bicicleta — tratar casa 4"
                if (n == "5") S(At("KidsToys", h, new Vector3(-2.6f, 0f, -7.6f), R(0, 360), false));
            }
            // calçada: lixeiras com sacos, bancos com vasos; canteiros nos quintais da fileira esquerda
            Vector3 L(float x, float z) => G(site, x, z);
            var bin1 = S(Piece(g, "CondoBin", Vector3.zero, 0f, true)); bin1.transform.position = L(5.3f, -24.6f); bin1.transform.rotation = site.rotation * Quaternion.Euler(0, 90f, 0);
            var bin2 = S(Piece(g, "CondoBin", Vector3.zero, 0f, true)); bin2.transform.position = L(-5.3f, 24.6f); bin2.transform.rotation = site.rotation * Quaternion.Euler(0, -90f, 0);
            var bags = S(Piece(g, "TrashBags", Vector3.zero, 0f, false)); bags.transform.position = L(5.3f, -22.9f); bags.transform.rotation = site.rotation * Quaternion.Euler(0, 30f, 0);
            foreach (var z in new[] { -6f, 10f })
            {
                var b = S(Piece(g, "GardenBench", Vector3.zero, 0f, true)); b.transform.position = L(5.5f, z); b.transform.rotation = site.rotation * Quaternion.Euler(0, -90f, 0);
                var pot = S(Piece(g, "PlantPot", Vector3.zero, 0f, false)); pot.transform.position = L(5.45f, z + 1.4f);
            }
            // a casa 3 (vazia): entulho de obra parada no quintal
            var c3 = houses.Find("Casa_3");
            if (c3 != null)
            {
                var pp = S(Piece(g, "PlankPile", Vector3.zero, 0f, false)); pp.transform.position = c3.TransformPoint(new Vector3(3.2f, 0.05f, -7.2f));
                var rb = S(Piece(g, "Rubble", Vector3.zero, 0f, false)); rb.transform.position = c3.TransformPoint(new Vector3(-3f, 0.05f, -7.5f));
            }
            // capim nos cantos (fora das casas, da rua e das calçadas)
            for (int i = 0; i < 40; i++)
            {
                float x = R(-33f, 33f), z = R(-28f, 28f);
                if (Mathf.Abs(x) < 6.8f) continue;
                bool inHouse = Mathf.Abs(Mathf.Abs(x) - 17f) < 6.5f && new[] { -14f, 2f, 18f }.Any(hz => Mathf.Abs(z - hz) < 5f);
                if (inHouse) continue;
                SO(Veg(R(0, 1) < 0.5f ? "GrassA" : "GrassB", g, L(x, z), R(0, 360), R(0.6f, 1f)));
            }
        }

        /// <summary>(2026-12-05) Paisagismo da fachada e cinturão de Mata Atlântica ao redor do muro do condomínio
        /// (acaba com a faixa pelada de terra em volta dos muros, deixando livres a entrada principal e a trilha dos fundos).</summary>
        private static void DressCondoPerimeter(Transform site)
        {
            var g = Group(site, "EntornoCondominio");
            var rnd = new System.Random(612);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            Vector3 L(float x, float z) => G(site, x, z);
            // canteiros de arbustos ornamentais no pé externo do muro da frente (enquadra o pórtico e a placa!)
            foreach (float sx in new[] { -15.5f, -12.8f, 5.2f, 8.0f, 14.5f, 19.0f, 24.5f })
                SO(Veg(R(0, 1) < 0.5f ? "ShrubA" : "ShrubC", g, L(sx, -31.1f), R(0, 360), R(0.48f, 0.72f)));
            // palmeiras nos cantos externos da frente (silhueta tropical de condomínio da serra)
            foreach (var (px, pz) in new[] { (-18.5f, -33.2f), (15.8f, -33.4f), (-37.5f, -26f), (37.5f, -24f) })
                SO(Veg("PalmA_NC", g, L(px, pz), R(0, 360), R(0.75f, 1.0f)));
            // cinturão denso de árvores e arbustos fechando a faixa pelada ao redor dos 4 lados do muro (70 × 60)
            int nTree = 0;
            for (int i = 0; i < 84; i++)
            {
                float a = i / 84f * Mathf.PI * 2f + R(-0.03f, 0.03f);
                float ex = Mathf.Cos(a), ez = Mathf.Sin(a);
                // projeta no retângulo expandido além do muro (37..48 em X, 32..43 em Z)
                float sx = Mathf.Abs(ex) > 0.01f ? 38f / Mathf.Abs(ex) : 999f;
                float sz = Mathf.Abs(ez) > 0.01f ? 33f / Mathf.Abs(ez) : 999f;
                float rad = Mathf.Min(sx, sz) + R(0.8f, 9.5f);
                float x = ex * rad, z = ez * rad;
                if (Mathf.Abs(x) < 11.5f && z < -28f) continue;   // acesso principal da estrada e guarita
                if (Mathf.Abs(x) < 6.5f && z > 28f) continue;     // saída da trilha dos fundos
                float pick = R(0, 1);
                string kind = pick < 0.52f ? new[] { "MataA_NC", "MataB_NC", "MataC_NC" }[rnd.Next(3)]
                            : pick < 0.68f ? (R(0, 1) < 0.5f ? "PalmA_NC" : "Banana")
                            : (R(0, 1) < 0.5f ? "ShrubA" : "ShrubB");
                if (SO(Veg(kind, g, L(x, z), R(0, 360), R(0.68f, 1.04f))) != null) nTree++;
            }
            log.AppendLine($"Condomínio (rodada 4): pórtico, placa iluminada, cerca elétrica, guarita completa, casa de bombas, casa 3 obra parada, {nTree} árvores/arbustos no entorno");
        }

        /// <summary>Armário-esconderijo com portas duplas articuladas e frestas na altura dos olhos (+Z local).
        /// As portas fecham ao entrar (<see cref="Act6WardrobeDoor"/>) e reabrem ao sair ou na captura.</summary>
        private static void Wardrobe(Transform parent, string name, Vector3 lpos, float yaw, Vector3 size)
        {
            const float t = 0.04f;
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.transform.localPosition = lpos; go.transform.localRotation = Quaternion.Euler(0, yaw, 0);
            var T = go.transform;
            Part(T, "Lado", new Vector3(-size.x / 2 + t / 2, size.y / 2, 0), new Vector3(t, size.y, size.z), "Wood");
            Part(T, "Lado", new Vector3(size.x / 2 - t / 2, size.y / 2, 0), new Vector3(t, size.y, size.z), "Wood");
            Part(T, "Fundo", new Vector3(0, size.y / 2, -size.z / 2 + t / 2), new Vector3(size.x, size.y, t), "Wood");
            Part(T, "Teto", new Vector3(0, size.y - t / 2, 0), new Vector3(size.x, t, size.z), "Wood");
            Part(T, "Base", new Vector3(0, t / 2, 0), new Vector3(size.x, t, size.z), "Wood", 0, false);

            // portas duplas dinâmicas (SEM StaticEditorFlags para girar em runtime!) com frestas horizontais na altura dos olhos (1,42–1,72 m)
            float innerW = size.x - 2f * t;
            float leafW = innerW * 0.478f; // deixa fresta central sutil (~2–3 cm) quando fechado
            float doorZ = size.z / 2f - 0.02f;
            float doorH = size.y - 2f * t - 0.02f;
            float botTop = Mathf.Min(1.40f, doorH - 0.35f);
            float topBot = Mathf.Min(1.74f, doorH - 0.08f);
            Transform BuildLeaf(string hingeName, float hingeX, float sign, float openAngle)
            {
                var hinge = new GameObject(hingeName).transform; hinge.SetParent(T, false);
                hinge.localPosition = new Vector3(hingeX, 0f, doorZ);
                hinge.localRotation = Quaternion.Euler(0f, openAngle, 0f);
                void DPart(string pn, Vector3 lp, Vector3 sz, string mat = "DarkWood")
                {
                    var p = Part(hinge, pn, lp, sz, mat, 0f, false);
                    GameObjectUtility.SetStaticEditorFlags(p, 0);
                }
                float cx = sign * leafW * 0.5f;
                // painel inferior sólido
                float botH = botTop - t;
                if (botH > 0.05f) DPart("FolhaInferior", new Vector3(cx, t + botH * 0.5f, 0f), new Vector3(leafW, botH, 0.03f));
                // painel superior sólido
                float topH = (size.y - t - 0.01f) - topBot;
                if (topH > 0.04f) DPart("FolhaSuperior", new Vector3(cx, topBot + topH * 0.5f, 0f), new Vector3(leafW, topH, 0.03f));
                // montantes laterais da janela de veneziana + 3 ripas com frestas para espiar o Lenin lá fora
                float winH = topBot - botTop;
                float winCy = (botTop + topBot) * 0.5f;
                DPart("MontanteExt", new Vector3(sign * 0.028f, winCy, 0f), new Vector3(0.056f, winH, 0.032f));
                DPart("MontanteInt", new Vector3(sign * (leafW - 0.024f), winCy, 0f), new Vector3(0.048f, winH, 0.032f));
                for (int s = 0; s < 3; s++)
                {
                    float sy = Mathf.Lerp(botTop + 0.055f, topBot - 0.055f, s / 2f);
                    DPart("RipaFresta", new Vector3(cx, sy, 0f), new Vector3(leafW - 0.06f, 0.038f, 0.026f), "Wood");
                }
                // puxador discreto no lado interno da folha
                DPart("Puxador", new Vector3(sign * (leafW - 0.07f), 1.05f, 0.028f), new Vector3(0.025f, 0.09f, 0.035f), "SteelDark");
                return hinge;
            }
            var leftH = BuildLeaf("DobradicaEsq", -innerW * 0.5f, +1f, -86f);
            var rightH = BuildLeaf("DobradicaDir", +innerW * 0.5f, -1f, 94f);

            var spot = new GameObject("HideSpot"); spot.transform.SetParent(T, false);
            int layer = LayerMask.NameToLayer("Interactable"); if (layer >= 0) spot.layer = layer;
            spot.transform.localPosition = new Vector3(0, size.y / 2, 0);
            var col = spot.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(size.x - 2 * t, size.y - 0.2f, size.z + 0.25f);
            var hp = new GameObject("HidePosition"); hp.transform.SetParent(spot.transform, false);
            hp.transform.localPosition = new Vector3(0, -size.y / 2, -size.z / 2 + Mathf.Min(0.36f, size.z * 0.44f));
            var hsc = spot.AddComponent<HideSpot>();
            var so = new SerializedObject(hsc);
            so.FindProperty("hidePosition").objectReferenceValue = hp.transform;
            so.FindProperty("maxYawAngle").floatValue = 48f;
            so.FindProperty("maxPitchAngle").floatValue = 28f;
            so.ApplyModifiedPropertiesWithoutUndo();

            var doorCtrl = go.AddComponent<Act6WardrobeDoor>();
            var dso = new SerializedObject(doorCtrl);
            dso.FindProperty("spot").objectReferenceValue = hsc;
            dso.FindProperty("leftHinge").objectReferenceValue = leftH;
            dso.FindProperty("rightHinge").objectReferenceValue = rightH;
            dso.FindProperty("leftOpenAngle").floatValue = -86f;
            dso.FindProperty("rightOpenAngle").floatValue = 94f;
            dso.FindProperty("creakClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ReceptionProductsDoorCreak.wav");
            dso.ApplyModifiedPropertiesWithoutUndo();
            hides.Add(hsc);
        }

        /// <summary>Planta (prefab da vegetação, LOD, sem colisão) num ponto do mundo — quintais e o mato invadindo a vila.</summary>
        private static GameObject Veg(string name, Transform parent, Vector3 world, float yaw, float scale)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/Highway/Vegetation/Veg_{name}.prefab");
            if (pf == null) { log.AppendLine("VEG? " + name); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.position = world; go.transform.rotation = Quaternion.Euler(0, yaw, 0); go.transform.localScale = Vector3.one * scale;
            foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            return go;
        }

        /// <summary>Carro estacionado (prefabs dos carros da Road, sem script), com caixa de colisão pelo tamanho.</summary>
        private static GameObject ParkedCar(string prefab, Transform parent, Vector3 world, float yaw)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>($"Assets/_Project/Prefabs/{prefab}.prefab");
            if (pf == null) { log.AppendLine("CARRO? " + prefab); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            go.transform.position = world; go.transform.rotation = Quaternion.Euler(0, yaw, 0);
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                go.transform.position += Vector3.up * (world.y - b.min.y);
                b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                var bc = go.AddComponent<BoxCollider>(); bc.center = go.transform.InverseTransformPoint(b.center);
                Vector3 ls = go.transform.InverseTransformVector(b.size); bc.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)) * 0.95f;
            }
            return go;
        }

        /// <summary>O MORADOR da casa 7 (Meshy: texto→3D t2.5, rig, Idle + conversa). Models/Morador/Morador.fbx; sem o modelo, só a voz.</summary>
        private static GameObject MoradorAtPorch(Transform house)
        {
            const string dir = "Assets/_Project/Models/Morador", path = dir + "/Morador.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter imp)) { log.AppendLine("Morador: FALTA " + path); return null; }
            if (imp.animationType != ModelImporterAnimationType.Generic || imp.clipAnimations.Length == 0 || !imp.clipAnimations.All(c => c.loopTime))
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
                foreach (var c in clips) c.loopTime = true;
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
            RoadPedestrianSetup.AssignMaterial("Morador", path, imp);
            // (rodada 3) avatar HUMANOID: o varrer é feito por IK (mãos no cabo da vassoura) enquanto não houver clipe de varrer
            if (imp.animationType != ModelImporterAnimationType.Human)
            {
                imp.animationType = ModelImporterAnimationType.Human; imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                imp.SaveAndReimport();
                var av = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                if (av == null || !av.isValid || !av.isHuman)
                {
                    log.AppendLine("Morador: avatar humanoide INVÁLIDO, volta para Generic (sem IK)");
                    imp.animationType = ModelImporterAnimationType.Generic; imp.SaveAndReimport();
                }
            }
            var anims = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            // clipes extras da Meshy no mesmo rig (humanoide, avatar copiado do Morador.fbx): varrer e andar
            AnimationClip ExtraClip(string file, string name)
            {
                string cp = dir + "/" + file;
                if (!(AssetImporter.GetAtPath(cp) is ModelImporter ei)) return null;
                if (ei.animationType != imp.animationType || ei.clipAnimations.Length == 0 || ei.clipAnimations[0].name != name || !ei.clipAnimations[0].loopTime)
                {
                    ei.materialImportMode = ModelImporterMaterialImportMode.None; ei.importCameras = false; ei.importLights = false;
                    ei.animationType = imp.animationType;
                    ei.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                    ei.sourceAvatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                    var ec = ei.clipAnimations.Length > 0 ? ei.clipAnimations : ei.defaultClipAnimations;
                    foreach (var c in ec) { c.loopTime = true; c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true; c.name = name; }
                    ei.clipAnimations = ec; ei.SaveAndReimport();
                }
                return AssetDatabase.LoadAllAssetsAtPath(cp).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            }
            var sweepClip = ExtraClip("Sweep.fbx", "Sweep");
            var walkClip = ExtraClip("Walk.fbx", "Walk");   // (rodada 5) andar do rig da Meshy: leva a vassoura até o muro
            var clip = anims.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle")) ?? anims.FirstOrDefault();
            var talkClip = anims.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("talk")) ?? clip;
            string ctrlPath = dir + "/Morador.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath) ?? UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
            if (clip != null) { var st = sm.AddState("Idle"); st.motion = clip; sm.defaultState = st; }
            if (talkClip != null) { var st = sm.AddState("Talk"); st.motion = talkClip; }
            if (sweepClip != null) { var st = sm.AddState("Sweep"); st.motion = sweepClip; sm.defaultState = st; }
            if (walkClip != null) { var st = sm.AddState("Walk"); st.motion = walkClip; }
            // (2026-12-03) parado diante da Clear: o MESMO idle do vizinho do Ato 4 (Neighbor.controller → "Breathing Idle",
            // Animation/BreathingIdle.fbx, humanoide → retarget no avatar humanoide do morador)
            var faceIdle = AssetDatabase.LoadAllAssetsAtPath("Assets/_Project/Animation/BreathingIdle.fbx").OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (faceIdle != null) { var st = sm.AddState("FaceIdle"); st.motion = faceIdle; }
            else log.AppendLine("Morador: BreathingIdle.fbx sem clipe (FaceIdle ausente)");
            var layers = ctrl.layers; layers[0].iKPass = true; ctrl.layers = layers;
            EditorUtility.SetDirty(ctrl);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), house.gameObject.scene);
            go.name = "Morador"; go.transform.SetParent(house, false);
            // (rodada 3) no pátio da garagem (quintal da frente, sem carro), virado para a rua (−Z da casa)
            go.transform.localPosition = new Vector3(2.4f, 0f, -8.4f); go.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds bb = rs[0].bounds; foreach (var rr in rs) bb.Encapsulate(rr.bounds);
                if (bb.size.y > 0.01f) go.transform.localScale = Vector3.one * (1.70f / bb.size.y);
            }
            var an = go.GetComponent<Animator>(); if (an == null) an = go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false;
            an.avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            // vassoura de piaçava (CondoLife/Broom) e o lugar onde ela fica encostada (no muro do lote) durante a conversa
            var broom = Piece(house, "Broom", new Vector3(2.6f, 1.05f, -8.0f), 180f, false, "Vassoura");
            var rest = new GameObject("VassouraEncostada").transform; rest.SetParent(house, false);
            Vector3 headL = new Vector3(4.55f, 0.02f, -10.72f), axL = Quaternion.Euler(-16f, 0f, 0f) * Vector3.up;   // inclinada contra a mureta
            rest.localPosition = headL + axL * 1.0f;
            rest.localRotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(Vector3.forward, axL).normalized, axL);
            // onde ele fica de pé para encostar a vassoura (de frente para a mureta)
            var stow = new GameObject("PontoGuardarVassoura").transform; stow.SetParent(house, false);
            stow.localPosition = new Vector3(4.25f, 0f, -10.05f); stow.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var mor = go.AddComponent<Act6Morador>();
            // e onde ele para para conversar: logo atrás do portãozinho, à vista de quem está na calçada
            var meet = new GameObject("PontoConversa").transform; meet.SetParent(house, false);
            meet.localPosition = new Vector3(-0.55f, 0f, -9.15f); meet.localRotation = Quaternion.Euler(0f, 180f, 0f);
            mor.broom = broom.transform; mor.broomRest = rest; mor.stowPoint = stow; mor.talkPoint = meet;
            // (rodada 5) mão fechada: o rig da Meshy não tem dedos, então a malha ganha um blend shape "Punho" (dedos dobrados
            // para a palma) — o script fecha a mão enquanto segura a vassoura
            var smr = go.GetComponentInChildren<SkinnedMeshRenderer>();
            if (smr != null) { var fm = FistMesh(smr, dir + "/Morador_Punho.asset"); if (fm != null) { smr.sharedMesh = fm; smr.SetBlendShapeWeight(fm.GetBlendShapeIndex("Punho"), 100f); } }
            mor.sweepA = house.TransformPoint(new Vector3(1.4f, 0f, -8.6f)); mor.sweepB = house.TransformPoint(new Vector3(3.7f, 0f, -8.1f));
            log.AppendLine($"Morador: varrendo o quintal da casa 7 (avatar {(an.avatar != null && an.avatar.isHuman ? "humanoide" : "generic")}; clipes: {string.Join(", ", anims.Select(a => a.name))}{(sweepClip != null ? ", Sweep" : " — sem clipe de varrer: IK")}{(walkClip != null ? ", Walk" : "")}; punho {(smr != null && smr.sharedMesh.GetBlendShapeIndex("Punho") >= 0 ? "ok" : "AUSENTE")}).");
            return go;
        }

        /// <summary>Cópia da malha do morador com o blend shape "Punho": os vértices presos ao osso da mão, além dos nós dos
        /// dedos, são dobrados em arco na direção da palma (deformador de dobra em volta do eixo dos nós). Feito na pose de
        /// ligação (espaço da malha), então vale para qualquer animação.</summary>
        private static Mesh FistMesh(SkinnedMeshRenderer smr, string assetPath)
        {
            var src = smr.sharedMesh; if (src == null) return null;
            if (src.GetBlendShapeIndex("Punho") >= 0) return src;
            var bones = smr.bones; var bp = src.bindposes; var bw = src.boneWeights; var v = src.vertices;
            int Idx(string n) { for (int i = 0; i < bones.Length; i++) if (bones[i] != null && bones[i].name == n) return i; return -1; }
            var delta = new Vector3[v.Length]; int moved = 0;
            foreach (var hn in new[] { "LeftHand", "RightHand" })
            {
                int hi = Idx(hn), fi = Idx(hn == "LeftHand" ? "LeftForeArm" : "RightForeArm");
                if (hi < 0 || fi < 0) continue;
                Vector3 hand = bp[hi].inverse.MultiplyPoint3x4(Vector3.zero), fore = bp[fi].inverse.MultiplyPoint3x4(Vector3.zero);
                Vector3 dir = (hand - fore).normalized;
                // vértices da mão: peso dominante no osso da mão
                var ids = new List<int>();
                for (int i = 0; i < v.Length; i++)
                {
                    var w = bw[i]; float wh = (w.boneIndex0 == hi ? w.weight0 : 0) + (w.boneIndex1 == hi ? w.weight1 : 0) + (w.boneIndex2 == hi ? w.weight2 : 0) + (w.boneIndex3 == hi ? w.weight3 : 0);
                    if (wh > 0.6f && Vector3.Dot(v[i] - hand, dir) > 0f) ids.Add(i);
                }
                if (ids.Count < 10) continue;
                float len = ids.Max(i => Vector3.Dot(v[i] - hand, dir));
                // palma para baixo na pose de ligação (T/A): normal da palma = −Y tirado o componente ao longo do braço
                Vector3 palm = Vector3.ProjectOnPlane(Vector3.down, dir).normalized;
                float k0 = len * 0.42f, lf = len - k0, R = lf / (Mathf.PI * 0.8f);   // dobra total de ~145°
                foreach (int i in ids)
                {
                    Vector3 d = v[i] - hand; float sAlong = Vector3.Dot(d, dir) - k0; if (sAlong <= 0f) continue;
                    float h = Vector3.Dot(d, palm); Vector3 side = d - dir * Vector3.Dot(d, dir) - palm * h;
                    float th = sAlong / R, r = R - h;
                    Vector3 np = hand + dir * (k0 + r * Mathf.Sin(th)) + palm * (R - r * Mathf.Cos(th)) + side;
                    delta[i] = np - v[i]; moved++;
                }
            }
            if (moved == 0) { log.AppendLine("Morador: punho — nenhum vértice de dedo encontrado"); return null; }
            var m = UnityEngine.Object.Instantiate(src); m.name = src.name + "_Punho";
            m.AddBlendShapeFrame("Punho", 100f, delta, null, null);
            m.RecalculateBounds();
            AssetDatabase.DeleteAsset(assetPath); AssetDatabase.CreateAsset(m, assetPath);
            log.AppendLine($"Morador: punho com {moved} vértices de dedos");
            return m;
        }

        /// <summary>Modelo da Meshy (Models/Highway/n/n.fbx + n_textures): material URP assado, escala pelo maior lado
        /// (<paramref name="longest"/> = true) ou pela altura.</summary>
        private static GameObject MeshyProp(string n, Transform parent, Scene scene, Vector3 lpos, Quaternion lrot, float size, bool longest)
        {
            string dir = $"{ModelDir}/{n}", path = $"{dir}/{n}.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter mi)) { log.AppendLine($"{n}: FALTA {path}"); return null; }
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.animationType != ModelImporterAnimationType.None)
            { mi.materialImportMode = ModelImporterMaterialImportMode.None; mi.animationType = ModelImporterAnimationType.None; mi.SaveAndReimport(); }
            var mat = RoadCarModelsSetup.BuildMaterial(n, dir);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), scene);
            go.name = n; go.transform.SetParent(parent, false); go.transform.localPosition = lpos; go.transform.localRotation = lrot; go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            foreach (var rr in rs) rr.sharedMaterial = mat;
            Bounds b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            float cur = longest ? Mathf.Max(b.size.x, b.size.z) : b.size.y;
            float k = cur > 0.0001f ? size / cur : 1f;
            go.transform.localScale = Vector3.one * k;
            // assenta a base no ponto pedido
            b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            go.transform.position += Vector3.up * (parent.TransformPoint(lpos).y - b.min.y);
            b = rs[0].bounds; foreach (var rr in rs) b.Encapsulate(rr.bounds);
            var mc = go.AddComponent<BoxCollider>();
            mc.center = go.transform.InverseTransformPoint(b.center);
            Vector3 ls = go.transform.InverseTransformVector(b.size); mc.size = new Vector3(Mathf.Abs(ls.x), Mathf.Abs(ls.y), Mathf.Abs(ls.z)) * 0.85f;
            log.AppendLine($"{n}: escala {k:0.###} ({cur:0.##} → {size} m)");
            return go;
        }

        /// <summary>A moradora da casa 7 (Meshy: texto→3D, rig, Idle), espiando atrás da janela acesa. Models/Moradora.</summary>
        private static GameObject MoradoraAtWindow(Transform house)
        {
            const string dir = "Assets/_Project/Models/Moradora", path = dir + "/Moradora.fbx";
            if (!(AssetImporter.GetAtPath(path) is ModelImporter imp)) { log.AppendLine("Moradora: FALTA " + path); return null; }
            if (imp.animationType != ModelImporterAnimationType.Generic || imp.clipAnimations.Length == 0 || !imp.clipAnimations[0].loopTime)
            {
                imp.animationType = ModelImporterAnimationType.Generic;
                imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
                var clips = imp.clipAnimations.Length > 0 ? imp.clipAnimations : imp.defaultClipAnimations;
                foreach (var c in clips) { c.loopTime = true; c.name = "Idle"; }
                imp.clipAnimations = clips;
                imp.SaveAndReimport();
            }
            RoadPedestrianSetup.AssignMaterial("Moradora", path, imp);
            var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            string ctrlPath = dir + "/Moradora.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath) ?? UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
            if (clip != null) { var st = sm.AddState("Idle"); st.motion = clip; sm.defaultState = st; }
            EditorUtility.SetDirty(ctrl);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), house.gameObject.scene);
            go.name = "Moradora"; go.transform.SetParent(house, false);
            // atrás da janela acesa (frente, à esquerda), meio de lado, espiando
            go.transform.localPosition = new Vector3(-2.3f, 0.24f, -3.35f); go.transform.localRotation = Quaternion.Euler(0, 165f, 0);
            go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds bb = rs[0].bounds; foreach (var rr in rs) bb.Encapsulate(rr.bounds);
                if (bb.size.y > 0.01f && (bb.size.y < 1.2f || bb.size.y > 2.2f)) go.transform.localScale = Vector3.one * (1.58f / bb.size.y);
            }
            var an = go.GetComponent<Animator>(); if (an == null) an = go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false;
            log.AppendLine($"Moradora: na janela da casa 7 (clipe {(clip != null ? clip.name : "nenhum")}).");
            return go;
        }

        // ================================================================ VILA
        private sealed class VillageRefs
        {
            public Act6Usable canUse; public GameObject can; public AntagonistAI lenin;
            public Transform spawn, entry, plazaPoint, shedBeacon;
            public Vector3 condoSide; public AudioSource ticking; public TheDelivery.FX.RainController storm;
            public Act6VillageHorror horror;
            public Transform chapelBell, ambushSpawn;
            public AudioSource bellSource, vendaRadioSource, baitLanternSource, sparkSource, truckClickSource;
            public Light baitLanternLight, sparkLight, truckFlickerLight;
            public GameObject baitLanternFlame;
            public TheDelivery.FX.FlickeringLight baitLanternFlicker;
            public ParticleSystem baitLanternSmoke, sparkParticles;
        }

        /// <summary>Instancia prefab existente do projeto (Pier/Junk) com escala e controle de colisor.</summary>
        /// <summary>(2026-12-05) Substitui materiais chapados (Deck_Mat/Cargo_Mat do Navio) APENAS nas instâncias da Vila
        /// dos prefabs de cais (Carga sob lona, Pallets empilhados, Amarração), preservando o Ato 5 intacto.</summary>
        private static Material EnsureVillageMat(string path)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            return m;
        }

        private static GameObject DressVillagePierProp(GameObject go)
        {
            if (go == null) return null;
            var matTarp = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageTarp.mat");
            var matBurlap = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageBurlap.mat");
            var matBarrel = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageRustBarrel.mat");
            var matRope = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageRope.mat");
            var matWood = flat.TryGetValue("Wood", out var w) ? w : null;
            var matSteel = flat.TryGetValue("SteelDark", out var st) ? st : null;
            foreach (var mr in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                string n = mr.name;
                Material chosen = null;
                if (n.Contains("Tarp")) chosen = matTarp;
                else if (n.Contains("Sack")) chosen = matBurlap;
                else if (n.Contains("Pallet")) chosen = matWood;
                else if (n.Contains("Barrel")) chosen = matBarrel;
                else if (n.Contains("Rope")) chosen = matRope;
                else if (n.Contains("Chain")) chosen = matSteel;
                if (chosen != null)
                {
                    var arr = new Material[Mathf.Max(1, mr.sharedMaterials.Length)];
                    for (int i = 0; i < arr.Length; i++) arr[i] = chosen;
                    mr.sharedMaterials = arr;
                }
            }
            return go;
        }

        private static GameObject PrefabProp(string relPath, Transform parent, Vector3 lpos, float yaw, float scale = 1f, bool keepColliders = false, string rename = null)
        {
            var pf = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/" + relPath);
            if (pf == null) { log.AppendLine("PREFAB? " + relPath); return null; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, parent);
            if (!string.IsNullOrEmpty(rename)) go.name = rename;
            go.transform.localPosition = lpos; go.transform.localRotation = Quaternion.Euler(0f, yaw, 0f); go.transform.localScale = Vector3.one * scale;
            if (!keepColliders) foreach (var c in go.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                r.shadowCastingMode = keepColliders ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            return go;
        }

        /// <summary>Malha plana subdividida conformada ao terreno (praça central, poças d'água).</summary>
        private static GameObject GroundPatch(Transform site, Transform parent, string name, float cx, float cz, float rx, float rz, float yaw, Material mat, float lift, int grid = 12)
        {
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
            Quaternion rot = Quaternion.Euler(0f, yaw, 0f);
            for (int iz = 0; iz <= grid; iz++)
                for (int ix = 0; ix <= grid; ix++)
                {
                    float u = ix / (float)grid, w = iz / (float)grid;
                    Vector3 off = rot * new Vector3((u - 0.5f) * 2f * rx, 0f, (w - 0.5f) * 2f * rz);
                    Vector3 wp = G(site, cx + off.x, cz + off.z, lift);
                    v.Add(site.InverseTransformPoint(wp)); uv.Add(new Vector2(u, w));
                }
            int stride = grid + 1;
            for (int iz = 0; iz < grid; iz++)
                for (int ix = 0; ix < grid; ix++)
                {
                    int b0 = iz * stride + ix;
                    tri.AddRange(new[] { b0, b0 + stride, b0 + 1, b0 + 1, b0 + stride, b0 + stride + 1 });
                }
            var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
            string mp = $"{MeshDir}/Vila_{name}_{Mathf.RoundToInt(cx)}_{Mathf.RoundToInt(cz)}.asset";
            AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m;
            var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private static VillageRefs BuildVillage(Transform site, Scene scene)
        {
            var r = new VillageRefs();
            var houses = Group(site, "Casas");
            // (2026-12-03/05, level design) ruas de terra, viela de flanqueamento, praça orgânica com poço diante da
            // igrejinha colonial, casas variadas com quintais cercados e cobertura tática contra o Lenin
            Transform vigia = VillageLayout(site, houses, r);
            // igrejinha dedicada (frontão virado para a praça, cruz e sino encaixados, tesouras no teto, altar sem janela atrás)
            BuildChapel(site, houses, scene, r);
            // galpão de redes reconstruído (fora da rua, com tesouras/meia-parede/pallets/lona/lampião da isca) + terreiro
            BuildNetShedAndYard(site, scene, r);
            r.plazaPoint = Group(site, "PontoPraca"); r.plazaPoint.position = G(site, 0f, 2f, 0.2f);
            // o Lenin (copiado da cena do navio) + patrulha seguindo todo o circuito das ruas e galpão
            var patrolPts = new List<Transform>();
            var gp = Group(site, "PatrulhaDoLenin");
            foreach (var p in new[] { (0f, -3f), (11f, -9f), (21f, -17f), (10f, -6f), (12f, 8f), (20f, 16f), (7f, 6f), (-6f, 9f), (-12f, 19f), (-14f, 24f), (-8f, 12f), (-7f, -5f), (-16f, -14f), (-26f, -23f), (-14f, -11f) })
            { var t = Group(gp, "P"); t.position = G(site, p.Item1, p.Item2, 0.05f); patrolPts.Add(t); }
            r.spawn = Group(site, "LeninSpawn"); r.spawn.position = G(site, 28f, 26f, 0.05f); r.spawn.rotation = site.rotation * Quaternion.Euler(0, 225f, 0);
            r.lenin = CopyLenin(site, scene, patrolPts);
            // NavMesh só no volume da vila (1ª passada)
            var navGo = new GameObject("NavMesh_Vila"); navGo.transform.SetParent(site, false);
            var surf = navGo.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.Volume; surf.size = new Vector3(114f, 60f, 114f); surf.center = new Vector3(0f, 5f, 0f);
            surf.useGeometry = UnityEngine.AI.NavMeshCollectGeometry.PhysicsColliders;
            Physics.SyncTransforms();
            surf.BuildNavMesh();
            if (surf.navMeshData != null)
            {
                string nav = "Assets/Scenes/Highway/NavMesh-Vila.asset";
                if (!AssetDatabase.IsValidFolder("Assets/Scenes/Highway")) AssetDatabase.CreateFolder("Assets/Scenes", "Highway");
                AssetDatabase.DeleteAsset(nav); AssetDatabase.CreateAsset(surf.navMeshData, nav);
                log.AppendLine("NavMesh da vila assada.");
            }
            else log.AppendLine("NavMesh da vila NÃO assada!");
            // ela chega pela trilha da torre (lado leste); a trilha do condomínio sai pelo oeste
            r.entry = Group(site, "VillageEntry"); r.entry.position = G(site, 38f, -34f, 0.1f); r.entry.rotation = site.rotation * Quaternion.Euler(0, -45f, 0);
            r.condoSide = G(site, -40f, -38f);
            // a camionete DELE, estacionada na beira da rua principal com folga do muro (capô quente, lanternas vermelhas,
            // vapor fino saindo do capô e mancha de óleo no chão)
            var truck = ParkedCar("CarPickup", site, G(site, 30.8f, -25.1f), site.eulerAngles.y - 40f);
            if (truck != null)
            {
                truck.name = "CamioneteDoLenin";
                var tick = new GameObject("MotorEsfriando").AddComponent<AudioSource>(); tick.transform.SetParent(truck.transform, false);
                tick.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/HwyTruckTickingLoop.wav"); tick.loop = true; tick.playOnAwake = false;
                tick.spatialBlend = 1f; tick.minDistance = 2f; tick.maxDistance = 22f; tick.rolloffMode = AudioRolloffMode.Linear; tick.volume = 0.7f;
                r.ticking = tick;
                // lanternas traseiras vermelhas sutis + brilho fraco na dianteira + luz de cortesia quente na cabine (porta mal fechada)
                PointLight(truck.transform, "LuzTraseira", new Vector3(0f, 0.85f, -2.55f), new Color(1f, 0.14f, 0.08f), 0.36f, 4.2f);
                PointLight(truck.transform, "LuzDianteira", new Vector3(0f, 0.78f, 2.55f), new Color(1f, 0.62f, 0.25f), 0.30f, 3.8f);
                PointLight(truck.transform, "LuzCabine", new Vector3(0f, 1.38f, 0.25f), new Color(1f, 0.66f, 0.28f), 0.32f, 2.7f);
                var hl = new GameObject("FarolFalhando").AddComponent<Light>(); hl.transform.SetParent(truck.transform, false);
                hl.transform.localPosition = new Vector3(0.70f, 0.84f, 2.34f); hl.transform.localRotation = Quaternion.Euler(6f, 4f, 0f);
                hl.type = LightType.Spot; hl.spotAngle = 56f; hl.range = 24f; hl.color = new Color(1f, 0.88f, 0.66f); hl.intensity = 0f; hl.shadows = LightShadows.None; hl.enabled = false;
                var hsrc = new GameObject("EstaloFarol").AddComponent<AudioSource>(); hsrc.transform.SetParent(truck.transform, false);
                hsrc.transform.localPosition = new Vector3(0f, 0.9f, 2.1f); hsrc.playOnAwake = false; hsrc.spatialBlend = 1f; hsrc.minDistance = 2f; hsrc.maxDistance = 24f; hsrc.rolloffMode = AudioRolloffMode.Linear;
                r.truckFlickerLight = hl; r.truckClickSource = hsrc;
                Part(truck.transform, "LanternaE", new Vector3(-0.74f, 0.86f, -2.28f), new Vector3(0.18f, 0.22f, 0.04f), "TailRed", 0f, false);
                Part(truck.transform, "LanternaD", new Vector3(0.74f, 0.86f, -2.28f), new Vector3(0.18f, 0.22f, 0.04f), "TailRed", 0f, false);
                var hood = Group(truck.transform, "VaporCapo"); hood.localPosition = new Vector3(0f, 1.15f, 1.65f); Steam(hood);
                Piece(truck.transform, "OilStain", new Vector3(0f, 0.03f, 1.2f), 15f, false);
                Piece(truck.transform, "TrashBags", new Vector3(0.15f, 0.92f, -1.1f), 40f, false);
            }
            DressAbandonedVillage(site, houses, r);
            ClearVillageVegInsideBuildings(site, houses);
            BuildSinisterVillageDressing(site, houses);
            BuildVillageHorrorVolume(site);
            WeatherVillage(site, houses);
            SnapVillageToGround(site);
            r.storm = BuildStorm(site, houses);
            // (2026-12-06) Pacote de terror da Vila: aparição relâmpago, fio faiscando na poça, sino da capela, portões/varais, rádio fantasma e apagão do lampião
            r.horror = BuildVillageHorror(site, houses, r);
            // (2026-12-03/05) reassar NavMesh no final, COM muros, galpão, igrejinha, caixas d'água e coberturas assentados
            var surf2 = site.GetComponentInChildren<NavMeshSurface>(true);
            if (surf2 != null)
            {
                Physics.SyncTransforms(); surf2.BuildNavMesh();
                if (surf2.navMeshData != null) { const string nav2 = "Assets/Scenes/Highway/NavMesh-Vila.asset"; AssetDatabase.DeleteAsset(nav2); AssetDatabase.CreateAsset(surf2.navMeshData, nav2); log.AppendLine("NavMesh da vila reassada com os detalhes."); }
            }
            return r;
        }

        /// <summary>(2026-12-05) Igrejinha de São Bento com arquitetura real de capela colonial: telhado com cumeeira ao
        /// longo de Z, frontão triangular na fachada segurando o sino e a cruz (sem flutuar), cunhais, adro de pedra,
        /// porta dupla entreaberta, parede dos fundos fechada atrás do altar, tesouras de madeira no teto e interior rico.</summary>
        private static void BuildChapel(Transform site, Transform houses, Scene scene, VillageRefs r)
        {
            const float W = 7.4f, D = 12.2f, H = 4.1f, th = 0.22f, y0 = 0.36f;
            var chapel = new GameObject("Igrejinha").transform; chapel.SetParent(houses, true);
            chapel.position = G(site, 0f, 14.5f); chapel.rotation = site.rotation;
            // base, piso cerâmico e adro (2 degraus de entrada na frente)
            Part(chapel, "Piso", new Vector3(0f, y0 * 0.5f, 0f), new Vector3(W, y0, D), "FloorTile");
            Part(chapel, "Fundacao", new Vector3(0f, -0.6f, 0f), new Vector3(W + 0.2f, 1.2f, D + 0.2f), "Concrete");
            Part(chapel, "AdroDegrau1", new Vector3(0f, 0.14f, -D / 2f - 0.55f), new Vector3(3.4f, 0.28f, 1.1f), "Concrete");
            Part(chapel, "AdroDegrau2", new Vector3(0f, 0.06f, -D / 2f - 1.25f), new Vector3(4.0f, 0.16f, 0.75f), "Concrete");
            // paredes (frente com entrada larga de 1,6 m; laterais com 2 janelas emolduradas cada; fundos FECHADO atrás do altar)
            var g = Group(chapel, "Paredes"); g.localPosition = new Vector3(0f, y0, 0f);
            Wall(g, "Frente", 0f, -D / 2f + th / 2f, W, H, th, "VilaWhitewash", 0f, new[] { (0f, 1.6f, 0f, 2.55f) });
            Wall(g, "Fundos", 0f, D / 2f - th / 2f, W, H, th, "VilaWhitewash", 0f, new (float, float, float, float)[0]);
            var sideWins = new[] { (-2.3f, 1.05f, 1.25f, 2.55f), (2.3f, 1.05f, 1.25f, 2.55f) };
            Wall(g, "Esquerda", -W / 2f + th / 2f, 0f, D - 2 * th, H, th, "VilaWhitewash", 90f, sideWins);
            Wall(g, "Direita", W / 2f - th / 2f, 0f, D - 2 * th, H, th, "VilaWhitewash", 90f, sideWins);
            // cunhais (pilastras) nos 4 cantos + cimalha horizontal na fachada
            foreach (float sx in new[] { -W / 2f + 0.04f, W / 2f - 0.04f })
                foreach (float sz in new[] { -D / 2f + 0.04f, D / 2f - 0.04f })
                    Part(g, "Cunhal", new Vector3(sx, H * 0.5f, sz), new Vector3(0.32f, H + 0.08f, 0.32f), "Concrete", 0f, false);
            Part(g, "CimalhaFrente", new Vector3(0f, H + 0.02f, -D / 2f - 0.04f), new Vector3(W + 0.32f, 0.16f, 0.24f), "Concrete", 0f, false);
            // batente alto + porta dupla entreaberta para dentro
            Part(g, "BatenteCapelaE", new Vector3(-0.82f, 1.28f, -D / 2f + th / 2f), new Vector3(0.09f, 2.58f, th + 0.06f), "DarkWood", 0f, false);
            Part(g, "BatenteCapelaD", new Vector3(0.82f, 1.28f, -D / 2f + th / 2f), new Vector3(0.09f, 2.58f, th + 0.06f), "DarkWood", 0f, false);
            Part(g, "BatenteCapelaC", new Vector3(0f, 2.58f, -D / 2f + th / 2f), new Vector3(1.76f, 0.12f, th + 0.08f), "DarkWood", 0f, false);
            var doorL = Part(g, "PortaCapelaE", new Vector3(-0.74f, 1.25f, -D / 2f + th + 0.38f), new Vector3(0.06f, 2.50f, 0.78f), "DarkWood");
            doorL.transform.localRotation = Quaternion.Euler(0f, 16f, 0f);
            var doorR = Part(g, "PortaCapelaD", new Vector3(0.68f, 1.25f, -D / 2f + th + 0.26f), new Vector3(0.06f, 2.50f, 0.78f), "DarkWood");
            doorR.transform.localRotation = Quaternion.Euler(0f, -42f, 0f);
            // molduras + grades nas 4 janelas laterais
            foreach (float sx in new[] { -W / 2f + th / 2f, W / 2f - th / 2f })
                foreach (var w in sideWins)
                {
                    var wf = Group(g, "JanelaCapela"); wf.localPosition = new Vector3(sx, (w.Item3 + w.Item4) * 0.5f, w.Item1); wf.localRotation = Quaternion.Euler(0f, 90f, 0f);
                    float ww = w.Item2, wh = w.Item4 - w.Item3;
                    Part(wf, "Peitoril", new Vector3(0f, -wh / 2f - 0.04f, 0f), new Vector3(ww + 0.16f, 0.08f, th + 0.10f), "Concrete", 0f, false);
                    Part(wf, "Verga", new Vector3(0f, wh / 2f + 0.04f, 0f), new Vector3(ww + 0.12f, 0.08f, th + 0.06f), "DarkWood", 0f, false);
                    Part(wf, "LatE", new Vector3(-ww / 2f - 0.03f, 0f, 0f), new Vector3(0.06f, wh, th + 0.04f), "DarkWood", 0f, false);
                    Part(wf, "LatD", new Vector3(ww / 2f + 0.03f, 0f, 0f), new Vector3(0.06f, wh, th + 0.04f), "DarkWood", 0f, false);
                    foreach (float bx in new[] { -0.25f, 0f, 0.25f }) Part(wf, "Grade", new Vector3(bx, 0f, 0f), new Vector3(0.025f, wh, 0.025f), "DarkWood", 0f, false);
                    Part(wf, "Travessa", new Vector3(0f, 0.15f, 0f), new Vector3(ww, 0.03f, 0.03f), "DarkWood", 0f, false);
                }
            // telhado de 2 águas com CUMEEIRA AO LONGO DE Z (águas caem para esquerda/direita; frontão triangular na frente e fundos)
            float yb = y0 + H;
            float rise = W * 0.34f; // ~2,52 m
            float halfW = W * 0.5f + 0.55f;
            float ang = Mathf.Atan2(rise, W * 0.5f) * Mathf.Rad2Deg;
            float slopeLen = halfW / Mathf.Cos(ang * Mathf.Deg2Rad);
            Part(chapel, "TelhadoEsq", new Vector3(-halfW * 0.5f + 0.25f, yb + rise * 0.5f, 0f), new Vector3(slopeLen, 0.11f, D + 0.85f), "RoofTile", 0f, true, 0f, ang);
            Part(chapel, "TelhadoDir", new Vector3(halfW * 0.5f - 0.25f, yb + rise * 0.5f, 0f), new Vector3(slopeLen, 0.11f, D + 0.85f), "RoofTile", 0f, true, 0f, -ang);
            Part(chapel, "Cumeeira", new Vector3(0f, yb + rise + 0.05f, 0f), new Vector3(0.36f, 0.12f, D + 0.90f), "RoofTile", 0f, false);
            foreach (float sz in new[] { -D / 2f + th / 2f, D / 2f - th / 2f })
            {
                var frontao = new GameObject("Frontao"); frontao.transform.SetParent(chapel, false);
                frontao.transform.localPosition = new Vector3(0f, yb, sz); frontao.transform.localRotation = Quaternion.Euler(0f, 90f, 0f);
                frontao.AddComponent<MeshFilter>().sharedMesh = GableMesh(W, rise, th);
                frontao.AddComponent<MeshRenderer>().sharedMaterial = flat["VilaWhitewash"];
                GameObjectUtility.SetStaticEditorFlags(frontao, StaticEditorFlags.BatchingStatic);
            }
            // campanário no frontão (sino encaixado + nicho escuro) e CRUZ apoiada no pedestal do vértice do frontão
            Part(chapel, "NichoSino", new Vector3(0f, yb + 0.95f, -D / 2f - 0.03f), new Vector3(0.84f, 0.92f, 0.12f), "DarkWood", 0f, false);
            var bell = Piece(chapel, "ChapelBell", new Vector3(0f, yb + 0.72f, -D / 2f - 0.14f), 0f, false);
            r.chapelBell = bell.transform;
            var bsrc = new GameObject("SomSinoCapela").AddComponent<AudioSource>(); bsrc.transform.SetParent(chapel, false);
            bsrc.transform.localPosition = new Vector3(0f, yb + 0.72f, -D / 2f - 0.14f);
            bsrc.playOnAwake = false; bsrc.spatialBlend = 1f; bsrc.minDistance = 6f; bsrc.maxDistance = 68f; bsrc.rolloffMode = AudioRolloffMode.Linear;
            r.bellSource = bsrc;
            Part(chapel, "BaseCruz", new Vector3(0f, yb + rise + 0.08f, -D / 2f + th * 0.5f), new Vector3(0.42f, 0.36f, 0.32f), "Concrete", 0f, false);
            Piece(chapel, "ChapelCross", new Vector3(0f, yb + rise + 0.20f, -D / 2f + th * 0.5f), 0f, false);
            // tesouras de madeira aparentes no interior (4 vãos — acaba com o teto preto chapado)
            foreach (float tz in new[] { -4.2f, -1.4f, 1.4f, 4.2f })
            {
                Part(chapel, "LinhaTesoura", new Vector3(0f, yb - 0.06f, tz), new Vector3(W - 0.35f, 0.14f, 0.14f), "DarkWood", 0f, false);
                Part(chapel, "Pendural", new Vector3(0f, yb + rise * 0.48f, tz), new Vector3(0.13f, rise * 0.92f, 0.13f), "DarkWood", 0f, false);
                Part(chapel, "EscoraE", new Vector3(-1.35f, yb + rise * 0.28f, tz), new Vector3(2.4f, 0.10f, 0.10f), "DarkWood", 0f, false, 0f, 24f);
                Part(chapel, "EscoraD", new Vector3(1.35f, yb + rise * 0.28f, tz), new Vector3(2.4f, 0.10f, 0.10f), "DarkWood", 0f, false, 0f, -24f);
            }
            // presbitério, altar de madeira/alvenaria, retábulo de madeira ao fundo, toalha, velas apagadas e São Bento em pé
            Part(chapel, "Presbiterio", new Vector3(0f, y0 + 0.09f, 4.35f), new Vector3(W - 0.5f, 0.18f, 3.1f), "Concrete");
            float py = y0 + 0.18f;
            Part(chapel, "Retabulo", new Vector3(0f, py + 1.55f, 5.76f), new Vector3(2.5f, 3.1f, 0.14f), "DarkWood", 0f, false);
            Part(chapel, "Altar", new Vector3(0f, py + 0.50f, 4.75f), new Vector3(2.1f, 1.0f, 0.92f), "DarkWood");
            Part(chapel, "ToalhaAltar", new Vector3(0f, py + 1.015f, 4.72f), new Vector3(2.14f, 0.04f, 0.96f), "AltarCloth", 0f, false);
            Part(chapel, "ToalhaFrente", new Vector3(0f, py + 0.84f, 4.25f), new Vector3(1.9f, 0.36f, 0.03f), "AltarCloth", 0f, false);
            // velas do altar: 1 vela ainda acesa tremeluzindo aos pés de São Bento + 2 velas recém-apagadas soltando fumaça
            var candles = new[] { (-0.75f, 4.55f, 0.24f, true, false), (-0.62f, 4.66f, 0.15f, false, false), (0.72f, 4.56f, 0.21f, true, false), (0.58f, 4.68f, 0.12f, false, false), (-0.35f, 4.88f, 0.18f, false, true) };
            foreach (var (cx, cz, ch, smoking, lit) in candles)
            {
                Part(chapel, lit ? "VelaAcesa" : "VelaApagada", new Vector3(cx, py + 1.035f + ch * 0.5f, cz), new Vector3(0.045f, ch, 0.045f), "CandleWax", 0f, false);
                float topY = py + 1.035f + ch;
                if (lit)
                {
                    var flm = Part(chapel, "ChamaVela", new Vector3(cx, topY + 0.022f, cz), new Vector3(0.018f, 0.042f, 0.018f), "LanternFlame", 0f, false);
                    GameObjectUtility.SetStaticEditorFlags(flm, 0);
                    var clt = PointLight(chapel, "LuzVelaAltar", new Vector3(cx, topY + 0.14f, cz), new Color(1f, 0.56f, 0.20f), 0.65f, 5.8f, false);
                    var cfl = clt.gameObject.AddComponent<TheDelivery.FX.FlickeringLight>();
                    var cso = new SerializedObject(cfl);
                    cso.FindProperty("useAuthoredAsMax").boolValue = true;
                    cso.FindProperty("minIntensity01").floatValue = 0.52f;
                    cso.FindProperty("humAmount").floatValue = 0.24f;
                    cso.FindProperty("humSpeed").floatValue = 6.5f;
                    cso.FindProperty("intervalBetweenBursts").vector2Value = new Vector2(1.4f, 3.8f);
                    cso.FindProperty("flickersPerBurst").vector2IntValue = new Vector2Int(1, 3);
                    cso.FindProperty("blackoutChance").floatValue = 0f;
                    cso.ApplyModifiedPropertiesWithoutUndo();
                }
                else if (smoking)
                {
                    AddSmokeWisps(chapel, "FumacaVela", new Vector3(cx, topY + 0.01f, cz), true, 0.72f);
                }
            }
            // SaoBento.fbx vem Z-up da Meshy: X(+90°) após Y(180°) põe a estátua em pé de frente para a nave (-Z)
            MeshyProp("SaoBento", chapel, scene, new Vector3(0f, py + 1.04f, 4.82f), Quaternion.Euler(90f, 0f, 0f) * Quaternion.Euler(0f, 180f, 0f), 1.08f, false);
            // 6 bancos de igreja (o banco k=2 derrubado no corredor — sinal de luta/profanação recente!)
            for (int k = 0; k < 6; k++)
            {
                bool left = k % 2 == 0;
                float bz = -3.3f + (k / 2) * 2.05f;
                float bx = left ? -1.85f : 1.85f;
                float yaw = (k == 2) ? 18f : (k == 5 ? -7f : 0f);
                var bench = Piece(chapel, "RowBench", new Vector3(bx + (k == 2 ? 0.35f : 0f), y0, bz), yaw);
                if (k == 2)
                {
                    bench.name = "BancoTombado";
                    bench.transform.localRotation = Quaternion.Euler(0f, 18f, 0f) * Quaternion.Euler(-86f, 0f, 0f);
                    var br = bench.GetComponent<Renderer>();
                    if (br != null)
                    {
                        float floorWorldY = chapel.TransformPoint(new Vector3(0f, y0, 0f)).y;
                        bench.transform.position += Vector3.up * (floorWorldY - br.bounds.min.y + 0.005f);
                    }
                }
            }
            // armário da sacristia (apoiado SOBRE o presbitério em y = py, com folga nas duas paredes!) + lixo/folhas
            Wardrobe(chapel, "Sacristia", new Vector3(2.55f, py, 5.20f), 180f, new Vector3(1.18f, 2.08f, 0.74f));
            Piece(chapel, "NoticeBoard", new Vector3(-2.3f, y0 + 1.45f, -D / 2f - 0.05f), 180f, false, "QuadroCapela");
            Piece(chapel, "Litter", new Vector3(-0.3f, y0 + 0.01f, -4.4f), 25f, false);
            PrefabProp("Prefabs/Junk/TornPage.prefab", chapel, new Vector3(0.45f, y0 + 0.01f, -2.1f), 40f, 1.0f, false);
            PrefabProp("Prefabs/Junk/FoldedNewspaper.prefab", chapel, new Vector3(-0.6f, y0 + 0.01f, 0.8f), 115f, 1.0f, false);
        }

        /// <summary>(2026-12-05) Galpão de redes e Terreiro dos pescadores reconstruídos: fora do eixo da rua, estrutura
        /// completa de madeira (esteios com sapatas, frechais, mãos-francesas, caibros, meia-parede de tábuas nas costas e
        /// lateral dando cobertura tática), estrado de piso, pallets/lona/tambores, caixote-esconderijo e lampião da isca
        /// marcando o galão no escuro da tempestade.</summary>
        private static void BuildNetShedAndYard(Transform site, Scene scene, VillageRefs r)
        {
            const float W = 9.4f, D = 6.2f, H = 3.05f;
            var shed = Group(site, "GalpaoDeRedes");
            shed.position = G(site, -19.5f, 25.0f); shed.rotation = site.rotation * Quaternion.Euler(0f, 22f, 0f);
            // estrado de madeira desgastada + fundação contra desnível
            Part(shed, "PisoGalpao", new Vector3(0f, 0.04f, 0f), new Vector3(W - 0.3f, 0.10f, D - 0.3f), "Wood");
            Part(shed, "BaseGalpao", new Vector3(0f, -0.45f, 0f), new Vector3(W - 0.2f, 0.92f, D - 0.2f), "Concrete");
            // 6 esteios robustos sobre sapatas de concreto + mãos-francesas diagonais
            foreach (float sx in new[] { -W * 0.45f, 0f, W * 0.45f })
                foreach (float sz in new[] { -D * 0.44f, D * 0.44f })
                {
                    float ph = sz > 0f ? H - 0.32f : H + 0.22f;
                    Part(shed, "Sapata", new Vector3(sx, 0.14f, sz), new Vector3(0.34f, 0.28f, 0.34f), "Concrete", 0f, false);
                    Part(shed, "Esteio", new Vector3(sx, ph * 0.5f, sz), new Vector3(0.21f, ph, 0.21f), "DarkWood");
                    // mãos-francesas de madeira dando silhueta estrutural real
                    if (Mathf.Abs(sx) > 1f)
                        Part(shed, "MaoFrancesa", new Vector3(sx - Mathf.Sign(sx) * 0.42f, ph - 0.52f, sz), new Vector3(0.85f, 0.10f, 0.10f), "DarkWood", 0f, false, 0f, Mathf.Sign(sx) * 38f);
                }
            // frechais longitudinais + 5 caibros inclinados + telhado de zinco
            Part(shed, "FrechalFrente", new Vector3(0f, H + 0.22f, -D * 0.44f), new Vector3(W + 0.2f, 0.14f, 0.14f), "DarkWood", 0f, false);
            Part(shed, "FrechalFundo", new Vector3(0f, H - 0.32f, D * 0.44f), new Vector3(W + 0.2f, 0.14f, 0.14f), "DarkWood", 0f, false);
            for (int k = 0; k < 5; k++)
            {
                float cx = Mathf.Lerp(-W * 0.46f, W * 0.46f, k / 4f);
                Part(shed, "Caibro", new Vector3(cx, H - 0.02f, 0f), new Vector3(0.11f, 0.13f, D + 0.7f), "DarkWood", 0f, false, 5.5f);
            }
            Part(shed, "Telhado", new Vector3(0f, H + 0.06f, 0f), new Vector3(W + 0.9f, 0.07f, D + 1.1f), "Tin", 0f, true, 5.5f);
            // meia-parede de tábuas nos fundos (+Z) e na lateral oeste (-X): abrigo visual e cobertura tática de stealth
            Part(shed, "MeiaParedeFundo", new Vector3(0f, 1.02f, D * 0.44f), new Vector3(W * 0.90f, 1.88f, 0.09f), "Wood");
            Part(shed, "MeiaParedeOeste", new Vector3(-W * 0.45f, 0.94f, 0.4f), new Vector3(0.09f, 1.72f, D * 0.76f), "Wood");
            // divisão interna com 2 NetRacks + boias + pallets + carga sob lona + tambores + caixotes
            Piece(shed, "NetRack", new Vector3(-0.6f, 0.09f, 2.0f), 4f, true);
            Piece(shed, "NetRack", new Vector3(2.9f, 0.09f, 1.2f), -75f, true);
            Piece(shed, "Buoys", new Vector3(3.3f, 0.09f, -1.6f), 18f, false);
            Piece(shed, "Buoys", new Vector3(-2.6f, 0.09f, -2.0f), 110f, false);
            Piece(shed, "DrumCluster", new Vector3(3.6f, 0.09f, 2.0f), 25f, true);
            Piece(shed, "CrateStack", new Vector3(-3.3f, 0.09f, -1.3f), 12f, true);
            Piece(shed, "OilStain", new Vector3(1.1f, 0.10f, -0.3f), 35f, false);
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Pallets empilhados.prefab", shed, new Vector3(-1.3f, 0.09f, 0.9f), 8f, 0.85f, true));
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Carga sob lona.prefab", shed, new Vector3(-5.6f, 0f, -0.6f), 15f, 0.85f, true, "CargaGalpao"));
            Piece(shed, "Wheelbarrow", new Vector3(-5.1f, 0f, 1.7f), 125f, true);
            Piece(shed, "PlankPile", new Vector3(4.9f, 0f, 0.6f), 82f, false);
            // esconderijo tático protegido no canto oeste do galpão (alinhado com folga real das duas meias-paredes e dos pallets!)
            Wardrobe(shed, "CaixoteDeRedes", new Vector3(-3.18f, 0.09f, 2.02f), 180f, new Vector3(1.22f, 1.98f, 0.76f));
            // PONTO FOCAL: estrado/caixote baixo segurando o GALÃO + LAMPIÃO A ÓLEO tremeluzente + cortes frescos de motosserra e serragem!
            Part(shed, "MesaGalao", new Vector3(1.45f, 0.30f, 0.35f), new Vector3(1.15f, 0.42f, 0.78f), "DarkWood");
            // 3 talhos diagonais frescos de motosserra no esteio frontal central + 2 no tampo da mesa + montinhos de serragem clara
            var marks = Group(shed, "MarcasMotosserra");
            float postZ = -D * 0.44f - 0.106f;
            foreach (var (gy, roll) in new[] { (1.08f, 26f), (1.26f, 21f), (1.42f, 29f) })
            {
                Part(marks, "CorteMotosserra", new Vector3(0f, gy, postZ), new Vector3(0.24f, 0.022f, 0.018f), "CityDark", 0f, false, 0f, roll);
                Part(marks, "LascaMadeira", new Vector3(0f, gy - 0.015f, postZ - 0.004f), new Vector3(0.23f, 0.012f, 0.014f), "Sawdust", 0f, false, 0f, roll);
            }
            Part(marks, "CorteMesa1", new Vector3(1.06f, 0.514f, 0.12f), new Vector3(0.32f, 0.012f, 0.024f), "CityDark", 28f, false);
            Part(marks, "LascaMesa1", new Vector3(1.07f, 0.511f, 0.10f), new Vector3(0.30f, 0.008f, 0.016f), "Sawdust", 28f, false);
            Part(marks, "CorteMesa2", new Vector3(1.16f, 0.514f, 0.02f), new Vector3(0.26f, 0.012f, 0.022f), "CityDark", 19f, false);
            foreach (var (sx, sz, sw, sd, syaw) in new[] {
                (0.04f, -D * 0.44f + 0.34f, 0.88f, 0.68f, 18f),
                (1.16f, -0.14f, 0.78f, 0.62f, -24f)
            })
            {
                var sq = GameObject.CreatePrimitive(PrimitiveType.Quad); sq.name = "Serragem";
                UnityEngine.Object.DestroyImmediate(sq.GetComponent<Collider>());
                sq.transform.SetParent(marks, false);
                sq.transform.localPosition = new Vector3(sx, 0.095f, sz);
                sq.transform.localRotation = Quaternion.Euler(90f, syaw, 0f);
                sq.transform.localScale = new Vector3(sw, sd, 1f);
                var smr = sq.GetComponent<MeshRenderer>(); smr.sharedMaterial = flat["SawdustScatter"];
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            var can = Piece(shed, "Jerrycan", new Vector3(1.62f, 0.51f, 0.32f), 22f, false);
            r.can = can; r.canUse = Usable(can, "Pegar o galão", new Vector3(0.75f, 0.85f, 0.65f), new Vector3(0f, 0.25f, 0f), true);
            var lantern = Piece(shed, "OilLantern", new Vector3(1.08f, 0.51f, 0.42f), -18f, false, "LampiaoDaIsca");
            var flame = Part(lantern.transform, "ChamaLampiao", new Vector3(0f, 0.12f, 0f), new Vector3(0.055f, 0.11f, 0.055f), "LanternFlame", 0f, false);
            GameObjectUtility.SetStaticEditorFlags(flame, 0);
            var lanLight = PointLight(lantern.transform, "LuzLampiaoIsca", new Vector3(0f, 0.22f, 0f), new Color(1f, 0.60f, 0.20f), 0.98f, 7.8f, true);
            var fl = lanLight.gameObject.AddComponent<TheDelivery.FX.FlickeringLight>();
            var fso = new SerializedObject(fl);
            fso.FindProperty("useAuthoredAsMax").boolValue = true;
            fso.FindProperty("minIntensity01").floatValue = 0.48f;
            fso.FindProperty("humAmount").floatValue = 0.20f;
            fso.FindProperty("humSpeed").floatValue = 5.5f;
            fso.FindProperty("intervalBetweenBursts").vector2Value = new Vector2(1.8f, 4.8f);
            fso.FindProperty("flickersPerBurst").vector2IntValue = new Vector2Int(1, 3);
            fso.FindProperty("blackoutChance").floatValue = 0f;
            fso.ApplyModifiedPropertiesWithoutUndo();
            var lanSmoke = AddSmokeWisps(lantern.transform, "FumacaLampiao", new Vector3(0f, 0.27f, 0f), false, 1.1f);
            var lanSrc = new GameObject("SomLampiao").AddComponent<AudioSource>(); lanSrc.transform.SetParent(lantern.transform, false);
            lanSrc.playOnAwake = false; lanSrc.spatialBlend = 1f; lanSrc.minDistance = 1.5f; lanSrc.maxDistance = 16f; lanSrc.rolloffMode = AudioRolloffMode.Linear;
            r.baitLanternLight = lanLight; r.baitLanternFlame = flame; r.baitLanternFlicker = fl; r.baitLanternSmoke = lanSmoke; r.baitLanternSource = lanSrc;
            r.shedBeacon = Group(shed, "PontoLampiaoGalpao"); r.shedBeacon.localPosition = new Vector3(1.2f, 1.2f, 0.3f);
            // ponto de emboscada do Lenin: na esquina escura da Rua_DaBeira entre a capela e o galpão (100% na NavMesh!)
            r.ambushSpawn = Group(site, "PontoEmboscadaLenin");
            r.ambushSpawn.position = G(site, -7.8f, 11.5f, 0.05f);
            Vector3 toShed = shed.position - r.ambushSpawn.position; toShed.y = 0f;
            if (toShed.sqrMagnitude > 0.01f) r.ambushSpawn.rotation = Quaternion.LookRotation(toShed.normalized);
            // terreiro dos pescadores ao lado do galpão: canoa nos cavaletes, jirau, amarrações, pallets, lenha e tambores
            var yard = Group(site, "TerreiroDosPescadores"); yard.position = G(site, -7.2f, 27.5f); yard.rotation = site.rotation * Quaternion.Euler(0, 18f, 0);
            Piece(yard, "CanoeTrestle", Vector3.zero, 0f, true);
            Piece(yard, "WoodCanoe", new Vector3(0f, 0.74f, 0f), 0f, true);
            Piece(yard, "FishRack", new Vector3(-1.8f, 0f, 3.3f), 12f, true);
            Piece(yard, "Buoys", new Vector3(2.9f, 0f, 2.4f), 40f, false);
            Piece(yard, "DrumCluster", new Vector3(3.6f, 0f, -0.8f), 60f, true);
            Piece(yard, "WoodPile", new Vector3(-3.8f, 0f, 1.9f), 80f, true);
            Piece(yard, "TrailLog", new Vector3(2.2f, 0f, -2.5f), 25f, true);
            Piece(yard, "OilStain", new Vector3(1.2f, 0.02f, -1.2f), 0f, false);
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Amarracao.prefab", yard, new Vector3(-3.4f, 0f, -2.2f), 20f, 0.9f, true));
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Amarracao.prefab", yard, new Vector3(3.5f, 0f, 3.8f), -35f, 0.9f, true));
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Pallets empilhados.prefab", yard, new Vector3(1.4f, 0f, 3.8f), -12f, 0.85f, true));
        }

        /// <summary>VILA ABANDONADA (pedido 2026-12-01): telhados de zinco caídos/afundados, folhas de zinco e tábuas no chão,
        /// entulho de parede desabada, pneus, cadeiras tombadas, mato e capim invadindo as casas e a praça; nenhuma luz.</summary>
        private static void DressAbandonedVillage(Transform site, Transform houses, VillageRefs vr)
        {
            var g = Group(site, "Abandono");
            var rnd = new System.Random(29);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            foreach (Transform h in houses)
            {
                if (!h.name.StartsWith("Casa_")) continue;
                // telhado afundado: o zinco tomba para um lado; em duas casas, caiu inteiro
                var roof = h.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == "TelhadoZinco");
                if (roof != null)
                {
                    if (h.name == "Casa_B" || h.name == "Casa_F") { roof.gameObject.SetActive(false); var fs = Piece(h, "FallenSheet", new Vector3(R(-1.5f, 1.5f), 0.26f, R(-1f, 1f)), R(0, 360), false); }
                    else roof.localRotation = roof.localRotation * Quaternion.Euler(R(-1.5f, 1.5f), 0, R(-2f, 2f));
                }
                // (2026-12-03, "assets distribuídos de forma amadora") o que sobrou fica ENCOSTADO onde faz sentido: tábuas e
                // entulho rente a uma parede lateral, pneus empilhados no canto do fundo, a cadeira caída no alpendre;
                // o mato nasce no pé das paredes (não no meio do piso)
                var pc = h.Find("Piso")?.GetComponent<BoxCollider>(); float W = pc != null ? pc.size.x : 6f, Dd = pc != null ? pc.size.z : 5f;
                float side = R(0, 1) < 0.5f ? -1f : 1f;
                var lean = Piece(h, R(0, 1) < 0.55f ? "PlankPile" : "Rubble", new Vector3(side * (W / 2f + 0.7f), 0.02f, R(-Dd / 2f + 0.8f, Dd / 2f - 0.8f)), 90f + R(-8f, 8f), false);
                if (R(0, 1) < 0.6f) { var tr = Piece(h, "OldTire", new Vector3(-side * (W / 2f + 0.55f), 0.02f, Dd / 2f - 0.6f), R(0, 360), false); }
                if (h.Find("Alpendre") != null && R(0, 1) < 0.7f) Piece(h, "FallenChair", new Vector3(R(-1.5f, 1.5f), 0.22f, -Dd / 2f - R(0.6f, 1.4f)), R(0, 360), false);
                if (h.name == "Casa_B" || h.name == "Casa_F") { }   // (as de telhado caído já têm a telha no chão)
                else if (R(0, 1) < 0.35f) Piece(h, "FallenSheet", new Vector3(-side * (W / 2f + 0.9f), 0.02f, R(-Dd / 2f + 1f, Dd / 2f - 1f)), 90f + R(-10f, 10f), false);
                // mato no pé das paredes (os 4 lados) e uma moita na quina da frente — sempre fora das ruas!
                for (int k = 0; k < 7; k++)
                {
                    int wsd = rnd.Next(4); float u = R(-0.45f, 0.45f);
                    Vector3 lp = wsd == 0 ? new Vector3(u * W, 0f, -Dd / 2f - 0.35f) : wsd == 1 ? new Vector3(u * W, 0f, Dd / 2f + 0.35f) : wsd == 2 ? new Vector3(-W / 2f - 0.35f, 0f, u * Dd) : new Vector3(W / 2f + 0.35f, 0f, u * Dd);
                    Vector3 wp = h.TransformPoint(lp); Vector2 l2 = new Vector2(site.InverseTransformPoint(wp).x, site.InverseTransformPoint(wp).z);
                    if (villageStreets.Any(st => DistToPolyline(l2, st) < 3.6f)) continue;
                    Veg(R(0, 1) < 0.5f ? "GrassA" : "GrassB", g, wp, R(0, 360), R(0.6f, 1.05f));
                }
                {
                    Vector3 sp = h.TransformPoint(new Vector3(side * (W / 2f + 0.4f), 0f, -Dd / 2f - 0.2f));
                    Vector2 l2 = new Vector2(site.InverseTransformPoint(sp).x, site.InverseTransformPoint(sp).z);
                    if (!villageStreets.Any(st => DistToPolyline(l2, st) < 3.6f))
                        Veg(R(0, 1) < 0.6f ? "ShrubC" : "ShrubA", g, sp, R(0, 360), R(0.6f, 0.9f));
                }
                // agrupamento discreto de detritos domésticos rente às paredes/alpendres (nunca soltos no meio da rua)
                if (R(0, 1) < 0.55f)
                    PrefabProp(R(0, 1) < 0.5f ? "Prefabs/Junk/CardboardBox.prefab" : "Prefabs/Junk/TrashBag.prefab", h, new Vector3(-side * (W / 2f + 0.48f), 0.02f, R(-Dd / 2f + 0.5f, Dd / 2f - 0.6f)), R(0, 360), R(0.85f, 1.05f), false);
                if (R(0, 1) < 0.4f)
                    PrefabProp(R(0, 1) < 0.5f ? "Prefabs/Junk/NewspaperBundle.prefab" : "Prefabs/Junk/PlasticBottle.prefab", h, new Vector3(R(-W / 2f + 0.8f, W / 2f - 0.8f), 0.02f, -Dd / 2f - 0.45f), R(0, 360), 1f, false);
            }
            // capim em TOUCEIRAS (grupos de 4–7) nos cantos e beiradas, longe das ruas e da praça — não salpicado
            int clusters = 0;
            for (int i = 0; i < 90 && clusters < 26; i++)
            {
                float cx = R(-44f, 44f), cz = R(-38f, 36f);
                var c2 = new Vector2(cx, cz);
                if (c2.magnitude > 46f || Vector2.Distance(c2, new Vector2(0f, 3f)) < 9.5f || villageStreets.Any(st => DistToPolyline(c2, st) < 4.2f)) continue;
                if (houses.Cast<Transform>().Any(h => Vector2.Distance(new Vector2(site.InverseTransformPoint(h.position).x, site.InverseTransformPoint(h.position).z), c2) < 6.5f)) continue;
                clusters++;
                int n = 4 + rnd.Next(4);
                for (int k = 0; k < n; k++) Veg(R(0, 1) < 0.5f ? "GrassB" : (R(0, 1) < 0.6f ? "GrassA" : "Fern"), g, G(site, cx + R(-1.6f, 1.6f), cz + R(-1.6f, 1.6f)), R(0, 360), R(0.7f, 1.2f));
            }
            // cobertura tática de stealth (quebras de linha de visão nas esquinas e beiradas, fora do eixo da patrulha)
            var cover = Group(site, "CoberturaTatica");
            Vector3 LC(float x, float z) => site.InverseTransformPoint(G(site, x, z, 0.01f));
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Carga sob lona.prefab", cover, LC(6.4f, -10.5f), 25f, 0.78f, true, "LonaRuaPrincipal"));
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Pallets empilhados.prefab", cover, LC(-9.2f, 5.2f), 115f, 0.82f, true, "PalletsEsquinaVenda"));
            Piece(cover, "CrateStack", LC(9.2f, 2.2f), 32f, true, "CaixotesEsquinaLeste");
            Piece(cover, "WoodPile", LC(-11.5f, -5.5f), 140f, true, "LenhaRuaCondo");
            Piece(cover, "DrumCluster", LC(-20.2f, -13.5f), 55f, true, "TamboresSaidaOeste");
            Piece(cover, "WoodPile", LC(16.2f, 7.6f), 62f, true, "LenhaBecoLeste");
            // poucos pneus, junto da venda e do poço (onde alguém os largou), não no meio da rua
            foreach (var (x, z) in new[] { (-6.8f, 1.8f), (-7.5f, 2.6f), (3.8f, 6.4f) })
            { var t = Piece(g, "OldTire", Vector3.zero, 0f, false); t.transform.position = G(site, x, z, 0.02f); t.transform.rotation = site.rotation * Quaternion.Euler(R(-6, 6), R(0, 360), 0); }
            VillageLife(site, houses, rnd, vr);
        }

        /// <summary>(2026-12-03/05, "deixar a vila com aspecto mais profissional") o que dá SILHUETA e vida a uma vila:
        /// árvores grandes de quintal (mangueira/jaqueira), touceiras de bananeira, CINTURÃO DENSO EM 2 CAMADAS fechando o
        /// horizonte (sem prato de areia pelado atrás do galpão/igrejinha) e rede elétrica velha com transformador e fio caído.</summary>
        private static void VillageLife(Transform site, Transform houses, System.Random rnd, VillageRefs vr)
        {
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var g = Group(site, "VidaDaVila");
            int nTree = 0, nBan = 0, nPole = 0, nWire = 0;
            int idx = 0;
            foreach (Transform h in houses)
            {
                if (!h.name.StartsWith("Casa_") && h.name != "Venda") continue;
                var pc = h.Find("Piso")?.GetComponent<BoxCollider>(); float W = pc != null ? pc.size.x : 6f, Dd = pc != null ? pc.size.z : 5f;
                // fundo do quintal: árvore grande em casas alternadas; bananeiras na outra quina
                if (idx % 2 == 0)
                {
                    var t = Veg(new[] { "MataA", "MataB", "MataC" }[rnd.Next(3)], g, h.TransformPoint(new Vector3(R(-W / 2f + 1f, W / 2f - 1f), 0f, Dd / 2f + R(4.5f, 6.5f))), R(0, 360), R(0.60f, 0.82f));
                    if (t != null) nTree++;
                }
                float bx = (idx % 2 == 0 ? -1f : 1f) * (W / 2f + 0.2f);
                int nb = 3 + rnd.Next(3);
                for (int k = 0; k < nb; k++) if (Veg("Banana", g, h.TransformPoint(new Vector3(bx + R(-0.9f, 0.9f), 0f, Dd / 2f + R(2f, 4.5f))), R(0, 360), R(0.70f, 1.05f)) != null) nBan++;
                idx++;
            }
            // camada interna de vegetação atrás da igrejinha, do galpão e do terreiro (enquadrando os marcos da vila!)
            var backdropPts = new[] {
                (-28f, 30f), (-25f, 34f), (-18f, 35f), (-11f, 36f), (-3f, 34f), (5f, 30f), (12f, 26f),
                (-10f, 20f), (9f, 19f), (8f, 12f), (-29f, 22f), (-32f, 14f), (-34f, 4f), (-35f, -8f)
            };
            foreach (var (bx, bz) in backdropPts)
            {
                var p2 = new Vector2(bx, bz);
                if (villageStreets.Any(st => DistToPolyline(p2, st) < 5.0f)) continue;
                if (houses.Cast<Transform>().Any(h => Vector2.Distance(new Vector2(site.InverseTransformPoint(h.position).x, site.InverseTransformPoint(h.position).z), p2) < 6.8f)) continue;
                string sp = R(0, 1) < 0.55f ? new[] { "MataA_NC", "MataB_NC", "MataC_NC" }[rnd.Next(3)] : (R(0, 1) < 0.5f ? "PalmA_NC" : "Banana");
                if (Veg(sp, g, G(site, bx, bz), R(0, 360), R(0.68f, 0.98f)) != null) nTree++;
                for (int s = 0; s < 2; s++)
                    Veg(R(0, 1) < 0.5f ? "ShrubA" : "ShrubB", g, G(site, bx + R(-2.4f, 2.4f), bz + R(-2.4f, 2.4f)), R(0, 360), R(0.75f, 1.15f));
            }
            // cortina densa de Mata Atlântica fechando TODA a borda da vila (raio 43–62 m, só abre nas 2 trilhas de entrada/saída)
            for (int i = 0; i < 128; i++)
            {
                float a = i / 128f * Mathf.PI * 2f + R(-0.025f, 0.025f), r = R(43f, 61f);
                var p2 = new Vector2(Mathf.Cos(a) * r, Mathf.Sin(a) * r);
                if (villageStreets.Any(st => DistToPolyline(p2, st) < 5.8f)) continue;
                if (houses.Cast<Transform>().Any(h => Vector2.Distance(new Vector2(site.InverseTransformPoint(h.position).x, site.InverseTransformPoint(h.position).z), p2) < 7.5f)) continue;
                float pick = R(0, 1);
                string kind = pick < 0.62f ? new[] { "MataA_NC", "MataB_NC", "MataC_NC" }[rnd.Next(3)]
                            : pick < 0.78f ? (R(0, 1) < 0.5f ? "PalmA_NC" : "PalmB_NC")
                            : pick < 0.88f ? "Banana"
                            : (R(0, 1) < 0.5f ? "ShrubA" : "ShrubB");
                if (Veg(kind, g, G(site, p2.x, p2.y), R(0, 360), R(0.72f, 1.12f)) != null) nTree++;
                if (pick < 0.62f && R(0, 1) < 0.65f)
                    Veg(R(0, 1) < 0.5f ? "ShrubB" : "ShrubC", g, G(site, p2.x + R(-2.2f, 2.2f), p2.y + R(-2.2f, 2.2f)), R(0, 360), R(0.75f, 1.2f));
            }
            // a rede elétrica velha: postes a cada ~15 m na beira da rua, cruzeta atravessada à rua + transformador num poste
            var poles = new List<List<Transform>>();
            foreach (var (st, sideSign) in new[] { (villageStreets[0], 1f), (villageStreets[2], -1f) })
            {
                var row = new List<Transform>(); float total = 0f; for (int k = 0; k < st.Length - 1; k++) total += Vector2.Distance(st[k], st[k + 1]);
                for (float d = 6f; d < total - 2f; d += 15f)
                {
                    AlongPolyline(st, d, out var sp, out var tan); Vector2 nrm = new Vector2(tan.y, -tan.x) * sideSign;
                    Vector2 q = sp + nrm * 3.4f;
                    if (houses.Cast<Transform>().Any(h => Vector2.Distance(new Vector2(site.InverseTransformPoint(h.position).x, site.InverseTransformPoint(h.position).z), q) < 4.5f)) q = sp + nrm * 2.7f;
                    var pole = Piece(g, "WoodPowerPole", site.InverseTransformPoint(G(site, q.x, q.y, -0.25f)), Mathf.Atan2(tan.x, tan.y) * Mathf.Rad2Deg + R(-4f, 4f), true, "PosteDeMadeira");
                    pole.transform.localRotation = pole.transform.localRotation * Quaternion.Euler(R(-2.5f, 2.5f), 0f, R(-2.5f, 2.5f));   // tortos de velhos
                    if (nPole == 1) Piece(pole.transform, "PoleTransformer", new Vector3(0f, 5.85f, 0.28f), 0f, false, "Transformador");
                    row.Add(pole.transform); nPole++;
                }
                poles.Add(row);
            }
            var wireMat = flat["CityDark"];
            bool sparkBuilt = false;
            foreach (var row in poles)
                for (int k = 0; k + 1 < row.Count; k++)
                {
                    bool broken = k == row.Count / 2;   // um vão arrebentado: o fio do meio caído até o chão
                    foreach (var off in new[] { new Vector3(-0.8f, 7.84f, 0f), new Vector3(0.8f, 7.84f, 0f), new Vector3(0f, 8.64f, 0f) })
                    {
                        Vector3 a = row[k].TransformPoint(off), b = row[k + 1].TransformPoint(off);
                        var go = new GameObject("Fio"); go.transform.SetParent(g, true);
                        var lr = go.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.widthMultiplier = 0.018f; lr.sharedMaterial = wireMat;
                        lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; lr.numCapVertices = 0;
                        const int N = 14; var pts = new Vector3[N];
                        if (broken && off.y > 8f)
                        {
                            // arrebentado: pende do poste de cá até o chão, enrolado no fim
                            Vector3 end = Vector3.Lerp(a, b, 0.35f); end.y = Ground(end.x, end.z) + 0.03f;
                            for (int i = 0; i < N; i++) { float t = i / (N - 1f); Vector3 p = Vector3.Lerp(a, end, t); p.y = Mathf.Lerp(a.y, end.y, t * t); pts[i] = p; }
                            if (!sparkBuilt && vr != null)
                            {
                                sparkBuilt = true;
                                Vector3 loc = site.InverseTransformPoint(end);
                                var gSt = site.Find("Ruas") ?? g;
                                GroundPatch(site, gSt, "PocaFioCaido", loc.x, loc.z, 1.65f, 1.2f, 22f, flat["Puddle"], 0.056f, 6);
                                var spHost = new GameObject("FioFaiscando"); spHost.transform.SetParent(g, true);
                                spHost.transform.position = end + Vector3.up * 0.12f;
                                var slt = PointLight(spHost.transform, "LuzFaisca", Vector3.zero, new Color(0.52f, 0.78f, 1f), 3.4f, 9.5f, false);
                                slt.enabled = false;
                                var sps = spHost.AddComponent<ParticleSystem>();
                                sps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                                var sm = sps.main; sm.loop = false; sm.playOnAwake = false; sm.duration = 0.6f;
                                sm.startLifetime = new ParticleSystem.MinMaxCurve(0.20f, 0.46f);
                                sm.startSpeed = new ParticleSystem.MinMaxCurve(1.6f, 4.4f);
                                sm.startSize = new ParticleSystem.MinMaxCurve(0.028f, 0.060f);
                                sm.startColor = new ParticleSystem.MinMaxGradient(new Color(0.70f, 0.90f, 1f, 1f), new Color(1f, 0.96f, 0.75f, 1f));
                                sm.gravityModifier = 1.45f; sm.simulationSpace = ParticleSystemSimulationSpace.World; sm.maxParticles = 80;
                                var sem = sps.emission; sem.rateOverTime = 0f;
                                var ssh = sps.shape; ssh.shapeType = ParticleSystemShapeType.Hemisphere; ssh.radius = 0.06f;
                                ssh.rotation = new Vector3(-90f, 0f, 0f);
                                var sr = spHost.GetComponent<ParticleSystemRenderer>();
                                sr.renderMode = ParticleSystemRenderMode.Stretch; sr.lengthScale = 2.8f; sr.velocityScale = 0.06f;
                                sr.sharedMaterial = SoftParticleMat("HwySparkParticle", true, new Color(1.4f, 1.85f, 2.6f, 1f));
                                sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; sr.receiveShadows = false;
                                var ssrc = spHost.AddComponent<AudioSource>();
                                ssrc.playOnAwake = false; ssrc.spatialBlend = 1f; ssrc.minDistance = 2.5f; ssrc.maxDistance = 32f; ssrc.rolloffMode = AudioRolloffMode.Linear;
                                vr.sparkLight = slt; vr.sparkParticles = sps; vr.sparkSource = ssrc;
                            }
                        }
                        else
                        {
                            float sag = 0.35f + Vector3.Distance(a, b) * 0.018f;
                            for (int i = 0; i < N; i++) { float t = i / (N - 1f); pts[i] = Vector3.Lerp(a, b, t) + Vector3.down * (4f * sag * t * (1f - t)); }
                        }
                        lr.positionCount = N; lr.SetPositions(pts); nWire++;
                    }
                }
            log.AppendLine($"Vila: {nTree} árvores de quintal, {nBan} bananeiras, {nPole} postes, {nWire} fios");
            VillageFacades(site, houses, rnd, poles.SelectMany(r => r).ToList(), g);
        }

        /// <summary>(2026-12-03, "cada vez mais profissional") fachadas e quintais de vila brasileira: MURO BAIXO de bloco
        /// rebocado na frente de metade das casas (vão do portão na porta, pilares), CAIXA D'ÁGUA azul no tablado ao lado de
        /// uma em cada três, RAMAL elétrico do poste mais perto até o suporte na parede, e a VENDA com letreiro de tinta
        /// apagada, mesa e cadeiras de plástico, caixotes e tambores.</summary>
        private static void VillageFacades(Transform site, Transform houses, System.Random rnd, List<Transform> poles, Transform g)
        {
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var wire = flat["CityDark"];
            int nWall = 0, nTank = 0, nDrop = 0, idx = 0;
            var hs = houses.Cast<Transform>().Where(h => h.name.StartsWith("Casa_") || h.name == "Venda").ToList();
            Vector2 Loc(Vector3 w) { var l = site.InverseTransformPoint(w); return new Vector2(l.x, l.z); }
            foreach (var h in hs)
            {
                var pc = h.Find("Piso")?.GetComponent<BoxCollider>(); float W = pc != null ? pc.size.x : 6f, Dd = pc != null ? pc.size.z : 5f;
                var door = h.Find("Degrau"); float doorX = door != null ? door.localPosition.x : -0.6f;
                bool venda = h.name == "Venda";
                // ---- muro baixo na frente (casas pares e algumas ímpares)
                if (!venda && (idx % 2 == 0 || R(0, 1) < 0.3f))
                {
                    float zf = -Dd / 2f - (h.Find("Alpendre") != null ? 2.9f : 1.6f), x0 = -W / 2f - 0.6f, x1 = W / 2f + 0.6f;
                    var segs = new List<(float a, float b)> { (x0, doorX - 0.7f), (doorX + 0.7f, x1) };
                    // o muro é da casa inteira ou nada: se um trecho cairia na rua ou noutra casa, a casa fica sem muro
                    var plan = new List<(Vector3 lp, float len)>(); bool ok = true;
                    foreach (var (a, b) in segs)
                    {
                        if (b - a < 0.6f) continue;
                        int n = Mathf.Max(1, Mathf.RoundToInt((b - a) / 3f)); float len = (b - a) / n;
                        for (int k = 0; k < n; k++) plan.Add((new Vector3(a + (k + 0.5f) * len, 0f, zf), len));
                    }
                    foreach (var (lp, len) in plan)
                    {
                        foreach (float e in new[] { -len / 2f, 0f, len / 2f })
                        {
                            var l2 = Loc(h.TransformPoint(lp + new Vector3(e, 0f, 0f)));
                            if (villageStreets.Any(st => DistToPolyline(l2, st) < 2.4f) || hs.Any(o => o != h && Vector2.Distance(Loc(o.position), l2) < 4.2f)) ok = false;
                        }
                    }
                    if (ok)
                    {
                        foreach (var (lp, len) in plan)
                        {
                            Vector3 wp = h.TransformPoint(lp); wp.y = Ground(wp.x, wp.z) - 0.04f;
                            var wl = Piece(h, "LowWall3m", h.InverseTransformPoint(wp), 0f, true, "Muro"); wl.transform.localScale = new Vector3(len / 3f, 1f, 1f);
                            wl.transform.localRotation = Quaternion.Euler(R(-1.5f, 1.5f), R(-1.2f, 1.2f), R(-1.8f, 1.8f));
                            nWall++;
                        }
                        foreach (float px in new[] { doorX - 0.75f, doorX + 0.75f, x0, x1 })
                        {
                            Vector3 wp = h.TransformPoint(new Vector3(px, 0f, zf)); wp.y = Ground(wp.x, wp.z) - 0.04f;
                            var pp = Piece(h, "LowWallPost", h.InverseTransformPoint(wp), R(-4f, 4f), true, "PilarDoPortao");
                            pp.transform.localRotation = pp.transform.localRotation * Quaternion.Euler(R(-2.5f, 2.5f), 0f, R(-2.5f, 2.5f));
                        }
                        // portãozinho rústico de madeira entreaberto no vão do muro (dinâmico p/ ranger ao vento!) + arbusto
                        if (R(0, 1) < 0.72f)
                        {
                            Vector3 gp = h.TransformPoint(new Vector3(doorX - 0.56f, 0f, zf)); gp.y = Ground(gp.x, gp.z);
                            var gt = Part(h, "PortaoDeMadeira", h.InverseTransformPoint(gp) + new Vector3(0.32f, 0.50f, 0.25f), new Vector3(0.95f, 0.92f, 0.05f), "DarkWood", R(42f, 75f), false);
                            GameObjectUtility.SetStaticEditorFlags(gt, 0);
                            var trv = Part(gt.transform, "TravessaPortao", new Vector3(0f, 0f, 0.03f), new Vector3(0.88f, 0.08f, 0.025f), "Wood", 0f, false, 0f, 24f);
                            GameObjectUtility.SetStaticEditorFlags(trv, 0);
                        }
                        if (R(0, 1) < 0.65f)
                        {
                            Vector3 sp = h.TransformPoint(new Vector3(x1 - 0.5f, 0f, zf - 0.35f));
                            if (!villageStreets.Any(st => DistToPolyline(Loc(sp), st) < 3.4f))
                                Veg(R(0, 1) < 0.5f ? "Fern" : "GrassB", g, sp, R(0, 360), R(0.65f, 0.95f));
                        }
                    }
                }
                // ---- antenas velhas / parabólicas nos telhados (silhueta autêntica de vila brasileira)
                if (!venda && (idx == 1 || idx == 3 || idx == 6 || idx == 9))
                    Piece(h, "TVAntenna", new Vector3(W * 0.28f, 3.35f, Dd * 0.22f), R(0, 360), false, "AntenaTV");
                if (!venda && (idx == 4 || idx == 8))
                    Piece(h, "SatelliteDish", new Vector3(-W * 0.36f, 2.85f, -Dd * 0.32f), R(20, 160), false, "ParabolicaVelha");
                // ---- storytelling na frente/alpendre das casas (bicicleta, carrinho de mão, rede, gaiola, vasos, escada)
                if (h.name == "Casa_Vigia")
                {
                    Piece(h, "Ladder", new Vector3(W / 2f + 0.38f, 0f, -0.4f), -90f, true);
                    if (h.Find("Alpendre") != null) Piece(h, "Hammock", new Vector3(1.1f, 0.24f, -Dd / 2f - 0.95f), 0f, false);
                }
                else if (idx == 2)
                    Piece(h, "Bicycle", new Vector3(-W / 2f - 0.45f, 0f, -Dd / 2f + 1.1f), 14f, true);
                else if (idx == 5)
                {
                    Piece(h, "Wheelbarrow", new Vector3(W / 2f + 0.9f, 0f, -Dd / 2f + 0.9f), 125f, true);
                    Piece(h, "CementBags", new Vector3(W / 2f + 0.7f, 0f, -Dd / 2f + 2.0f), 15f, true);
                }
                else if (idx == 7 && h.Find("Alpendre") != null)
                {
                    Piece(h, "BirdCage", new Vector3(-1.35f, 1.85f, -Dd / 2f - 1.55f), 0f, false);
                    Piece(h, "PotCluster", new Vector3(1.5f, 0.20f, -Dd / 2f - 1.5f), 30f, false);
                }
                else if (idx == 3 || idx == 10)
                {
                    Piece(h, "PotCluster", new Vector3(-W / 2f - 0.35f, 0f, -Dd / 2f - 0.1f), R(0, 360), false);
                    if (idx == 10) Piece(h, "GardenTools", new Vector3(W / 2f + 0.25f, 0f, -Dd / 2f + 0.5f), 90f, false);
                }
                // ---- caixa d'água no tablado (uma em cada três)
                if (idx % 3 == 1)
                {
                    float sx = R(0, 1) < 0.5f ? -1f : 1f;
                    Vector3 wp = h.TransformPoint(new Vector3(sx * (W / 2f + 1.3f), 0f, Dd / 2f - 1.0f)); var l2 = Loc(wp);
                    if (!villageStreets.Any(st => DistToPolyline(l2, st) < 2.5f) && !hs.Any(o => o != h && Vector2.Distance(Loc(o.position), l2) < 4.5f))
                    { wp.y = Ground(wp.x, wp.z) - 0.05f; Piece(h, "WaterTankStand", h.InverseTransformPoint(wp), R(-8f, 8f), true, "CaixaDagua"); nTank++; }
                }
                // ---- ramal: do poste mais perto (até 18 m) ao suporte na quina da fachada
                var pole = poles.OrderBy(pl => Vector3.Distance(pl.position, h.position)).FirstOrDefault();
                if (pole != null && Vector3.Distance(pole.position, h.position) < 18f)
                {
                    float sx = h.InverseTransformPoint(pole.position).x >= 0f ? 1f : -1f;
                    var br = Piece(h, "ServiceBracket", new Vector3(sx * (W / 2f - 0.35f), 2.75f, -Dd / 2f), 180f, false, "SuporteDoRamal");
                    Vector3 a = pole.TransformPoint(new Vector3(0f, 7.25f, 0f)), b = br.transform.TransformPoint(new Vector3(0f, 0f, 0.17f));
                    var go = new GameObject("Ramal"); go.transform.SetParent(g, true);
                    var lr = go.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.widthMultiplier = 0.014f; lr.sharedMaterial = wire;
                    lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    const int N = 12; var pts = new Vector3[N]; float sag = 0.25f + Vector3.Distance(a, b) * 0.02f;
                    for (int i = 0; i < N; i++) { float t = i / (N - 1f); pts[i] = Vector3.Lerp(a, b, t) + Vector3.down * (4f * sag * t * (1f - t)); }
                    lr.positionCount = N; lr.SetPositions(pts); nDrop++;
                }
                // ---- a venda (Bar e Mercearia São Bento): letreiro, aviso na parede, gaiola no alpendre, mesas com latas/copos,
                // caixotes, tambores e lixo empilhado nos fundos
                if (venda)
                {
                    Piece(h, "VendaSign", new Vector3(0f, 2.42f, -Dd / 2f - 1.93f), 180f, false, "LetreiroDaVenda");
                    Piece(h, "NoticeBoard", new Vector3(1.85f, 1.52f, -Dd / 2f - 0.04f), 180f, false, "QuadroDaVenda");
                    Piece(h, "BirdCage", new Vector3(-2.3f, 1.85f, -Dd / 2f - 1.55f), 0f, false, "GaiolaDaVenda");
                    Piece(h, "PlasticTable", new Vector3(1.3f, 0.02f, -Dd / 2f - 3.5f), R(0, 30), true);
                    foreach (var (cx, cz, cy) in new[] { (0.5f, -3.1f, 200f), (2.1f, -3.8f, 120f), (1.7f, -2.8f, 30f) })
                    {
                        var ch = Piece(h, "PlasticChair", new Vector3(cx, 0.02f, -Dd / 2f + cz), cy + R(-15, 15), true);
                        if (cx > 2.0f) ch.transform.localRotation = ch.transform.localRotation * Quaternion.Euler(78f, 0f, 0f); // cadeira tombada
                    }
                    PrefabProp("Prefabs/Junk/LanchesCup.prefab", h, new Vector3(1.15f, 0.74f, -Dd / 2f - 3.45f), 25f, 1f, false);
                    PrefabProp("Prefabs/Junk/CrushedCan.prefab", h, new Vector3(1.55f, 0.02f, -Dd / 2f - 3.9f), 80f, 1f, false);
                    PrefabProp("Prefabs/Junk/PlasticBottle.prefab", h, new Vector3(0.3f, 0.02f, -Dd / 2f - 2.6f), 130f, 1f, false);
                    Piece(h, "CrateStack", new Vector3(-W / 2f - 0.9f, 0.02f, -Dd / 2f + 0.6f), 85f, true);
                    Piece(h, "DrumCluster", new Vector3(W / 2f + 1.0f, 0.02f, -Dd / 2f + 1.0f), R(0, 360), true);
                    Piece(h, "TrashBags", new Vector3(-W / 2f - 0.8f, 0.02f, -Dd / 2f + 2.3f), 40f, false);
                    PrefabProp("Prefabs/Junk/CardboardBox.prefab", h, new Vector3(-W / 2f - 0.9f, 0.02f, -Dd / 2f + 3.4f), 15f, 1.05f, false);
                }
                idx++;
            }
            log.AppendLine($"Vila: {nWall} trechos de muro baixo, {nTank} caixas d'água, {nDrop} ramais, venda montada");
        }

        // ================================================================ VILA: traçado (2026-12-03/05)
        /// <summary>Ruas da vila em coordenadas locais (x,z): principal (entrada SE → praça), beira (praça → pátio do galpão
        /// e terreiro, sem atravessar os esteios), condomínio (praça → saída SO), beco leste (praça → fundos NE) e viela de
        /// flanqueamento oeste (atalho furtivo do galpão/venda para a saída do condomínio).</summary>
        private static readonly List<Vector2[]> villageStreets = new List<Vector2[]>
        {
            new[] { new Vector2(40f, -36f), new Vector2(30f, -26f), new Vector2(19f, -15f), new Vector2(9f, -6f), new Vector2(1f, 0f) },
            new[] { new Vector2(-2f, 4f), new Vector2(-8f, 11f), new Vector2(-12f, 17f), new Vector2(-14f, 22f), new Vector2(-11f, 25f) },
            new[] { new Vector2(-2f, 0f), new Vector2(-14f, -12f), new Vector2(-26f, -23f), new Vector2(-40f, -38f) },
            new[] { new Vector2(3f, 3f), new Vector2(14f, 10f), new Vector2(22f, 18f), new Vector2(29f, 28f) },
            new[] { new Vector2(-28f, 22f), new Vector2(-34f, 10f), new Vector2(-36f, -4f), new Vector2(-32f, -20f) },
        };
        private static float DistToPolyline(Vector2 p, Vector2[] pl)
        {
            float best = float.MaxValue;
            for (int i = 0; i < pl.Length - 1; i++)
            {
                Vector2 a = pl[i], b = pl[i + 1], ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
                best = Mathf.Min(best, Vector2.Distance(p, a + ab * t));
            }
            return best;
        }
        private static void AlongPolyline(Vector2[] pl, float dist, out Vector2 pos, out Vector2 tan)
        {
            for (int i = 0; i < pl.Length - 1; i++)
            {
                float L = Vector2.Distance(pl[i], pl[i + 1]);
                if (dist <= L || i == pl.Length - 2) { tan = (pl[i + 1] - pl[i]).normalized; pos = pl[i] + tan * Mathf.Min(dist, L); return; }
                dist -= L;
            }
            pos = pl[0]; tan = Vector2.up;
        }

        /// <summary>LEVEL DESIGN da vila (pedido 2026-12-03 "melhore o level design"): em vez de 8 caixas soltas num
        /// terreirão, RUAS de terra ligando a entrada (SE), a praça do poço diante da igrejinha, o galpão do galão (N) e a
        /// saída para o condomínio (SO). Casas de tamanhos/paredes/telhados variados com a frente para a rua (alpendre,
        /// venezianas), e QUINTAL cercado de ripas atrás de cada uma (varal, lenha, galinheiro, casinha, forno) — os
        /// quintais formam becos e cobertura para a Clear fugir da vista do Lenin, que faz a ronda pelas ruas. Casas
        /// abertas têm o que sobrou dentro (cama, mesa, fogão a lenha, prateleira) e o armário-esconderijo.</summary>
        private static Transform VillageLayout(Transform site, Transform houses, VillageRefs vr)
        {
            var rnd = new System.Random(4242);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            T Pick<T>(params T[] a) => a[rnd.Next(a.Length)];
            // ---- ruas + viela furtiva
            var gSt = Group(site, "Ruas");
            string[] stNames = { "Rua_Principal", "Rua_DaBeira", "Rua_DoCondominio", "Beco_Leste", "Viela_Fundos" };
            float[] stW = { 4.2f, 3.2f, 3.4f, 2.6f, 2.0f };
            // terra BATIDA (mais clara e lisa que o chão em volta, sem folhas), borda suave e duas marcas de roda
            var stMat = StreetMat();
            for (int i = 0; i < villageStreets.Count; i++)
            {
                var pts = Smooth(villageStreets[i].Select(q => G(site, q.x, q.y)).ToList(), 0.8f);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float acc = 0f;
                for (int k = 0; k < pts.Count; k++)
                {
                    Vector3 f = pts[Mathf.Min(k + 1, pts.Count - 1)] - pts[Mathf.Max(k - 1, 0)]; f.y = 0; f.Normalize();
                    Vector3 rr = new Vector3(f.z, 0, -f.x);
                    if (k > 0) acc += Vector3.Distance(pts[k], pts[k - 1]);
                    float wv = stW[i] * 1.5f * (0.9f + 0.2f * Mathf.PerlinNoise(acc * 0.15f, i * 3.1f));
                    foreach (float sd in new[] { -0.5f, 0.5f })
                    {
                        Vector3 q = pts[k] + rr * sd * wv; v.Add(site.InverseTransformPoint(new Vector3(q.x, Ground(q.x, q.z) + 0.045f, q.z))); uv.Add(new Vector2(sd + 0.5f, acc / 8f));
                    }
                    if (k > 0) { int b0 = v.Count - 4; tri.AddRange(new[] { b0, b0 + 2, b0 + 1, b0 + 1, b0 + 2, b0 + 3 }); }
                }
                var m = new Mesh { name = stNames[i] }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                string mp = $"{MeshDir}/Vila_{stNames[i]}.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
                var go = new GameObject(stNames[i]); go.transform.SetParent(gSt, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = stMat; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            // ---- praça orgânica (une todas as ruas sem cortes quadrados) + poças reflexivas da tempestade
            GroundPatch(site, gSt, "Praca_Chao", 0f, 3.0f, 11.8f, 10.6f, 8f, flat["PlazaDirt"], 0.048f, 14);
            // pátio de manobra em frente ao galpão e terreiro (evita ponta seca da Rua_DaBeira)
            GroundPatch(site, gSt, "Praca_Chao", -12.5f, 23.5f, 7.2f, 6.0f, 18f, flat["PlazaDirt"], 0.047f, 10);
            foreach (var (px, pz, prx, prz, pyaw) in new[] {
                (23f, -20f, 1.8f, 1.2f, 35f), (12f, -9f, 2.2f, 1.4f, -20f), (3.5f, -0.5f, 2.1f, 1.5f, 15f),
                (-3.8f, 4.8f, 1.9f, 1.3f, 60f), (-10.5f, 15.5f, 2.0f, 1.2f, -35f), (-14.5f, 21.5f, 2.4f, 1.6f, 12f),
                (-11f, -9f, 1.9f, 1.3f, 48f), (-22f, -19f, 2.3f, 1.3f, -15f), (13f, 10f, 1.6f, 1.1f, 25f)
            })
                GroundPatch(site, gSt, "PocaDagua", px, pz, prx, prz, pyaw, flat["Puddle"], 0.056f, 6);
            // ---- praça: poço com pedras de base + regador, bancos rústicos e toras em arco, palmeiras com troncos corrigidos
            var pr = Group(site, "Praca");
            Vector3 L(float x, float z, float up = 0f) => site.InverseTransformPoint(G(site, x, z, up));
            Piece(pr, "Well", L(0f, 3.0f), 15f, true);
            foreach (var (sx, sz, sm) in new[] { (-1.05f, 2.4f, "TrailStoneA"), (0.95f, 3.7f, "TrailStoneB"), (-0.5f, 4.1f, "TrailStoneC"), (1.15f, 2.3f, "TrailStoneA") })
                Piece(pr, sm, L(sx, sz, -0.02f), R(0, 360), false);
            Piece(pr, "WateringCan", L(0.85f, 2.05f), 45f, false);
            Piece(pr, "TrailLog", L(-4.6f, 0.6f), 78f, true); Piece(pr, "TrailLog", L(4.8f, 6.2f), 26f, true);
            Piece(pr, "RowBench", L(5.4f, -0.4f), 205f, true);
            Piece(pr, "WoodBench", L(-4.8f, 6.2f), 125f, true);
            Veg("PalmA", pr, G(site, -5.6f, 9.8f), 30f, 0.88f); Veg("PalmB", pr, G(site, 7.9f, 9.6f), 200f, 0.84f);
            // ---- casas ao longo das ruas (Venda e Casa_Vigia têm prioridade de posicionamento)
            var placed = new List<(Vector2 c, float r)> { (new Vector2(0f, 3f), 8.5f), (new Vector2(0f, 14.5f), 8.2f), (new Vector2(-19.5f, 25f), 7.2f), (new Vector2(-7.2f, 27.5f), 5.2f) };
            var plan = new (string n, int st, float d, int side, bool open)[]
            {
                // (distâncias contadas a partir do 1º ponto da rua: a principal começa NA ENTRADA)
                ("Venda", 1, 12.5f, -1, true), ("Casa_Vigia", 0, 27f, 1, true),
                ("Casa_B", 0, 14f, 1, false), ("Casa_C", 0, 17f, -1, true), ("Casa_A", 0, 30f, -1, true),
                ("Casa_D", 0, 40f, 1, false), ("Casa_E", 0, 43f, -1, true),
                ("Casa_F", 2, 11f, 1, false), ("Casa_G", 2, 16f, -1, true), ("Casa_H", 2, 24f, 1, false), ("Casa_I", 2, 29f, -1, true), ("Casa_J", 2, 36f, -1, false),
                ("Casa_L", 3, 25f, -1, false), ("Casa_M", 3, 19f, 1, true),
            };
            Transform vigia = null; int nH = 0, nFence = 0, nYard = 0;
            var built = new List<(Transform h, Vector2 c, float rad, float w, float dd, bool venda)>();
            var yardItems = new[] { "Clothesline", "WoodPile", "ChickenCoop", "Outhouse", "ClayOven", "DogHouse", "LaundrySink" };
            foreach (var pl in plan)
            {
                var st = villageStreets[pl.st];
                AlongPolyline(st, pl.d, out var sp, out var tan);
                Vector2 nrm = new Vector2(tan.y, -tan.x) * pl.side;
                bool venda = pl.n == "Venda";
                float w = venda ? 8f : (float)Math.Round(R(5f, 7.5f), 1), dd = venda ? 6f : (float)Math.Round(R(4.2f, 6f), 1), hh = R(2.4f, 2.8f);
                float setback = stW[pl.st] / 2f + 2.6f + dd / 2f + (pl.open ? 2.0f : R(0f, 1.2f));
                Vector2 c = sp + nrm * setback;
                float rad = Mathf.Sqrt(w * w + dd * dd) / 2f;
                if (placed.Any(q => Vector2.Distance(q.c, c) < q.r + rad + 0.8f) || c.magnitude > 43f || villageStreets.Any(s2 => DistToPolyline(c, s2) < rad * 0.7f + 1.5f))
                { log.AppendLine($"Vila: {pl.n} não coube em ({c.x:0},{c.y:0})"); continue; }
                placed.Add((c, rad + 1.5f)); built.Add((null, c, rad, w, dd, venda));
                float yaw = Mathf.Atan2(nrm.x, nrm.y) * Mathf.Rad2Deg + R(-3.5f, 3.5f);   // ninguém alinhou as casas com régua
                string wall = pl.n == "Casa_C" ? "VilaWhitewash" : Pick("Taipa", "Taipa", "VilaWhitewash", "VilaBrick", "VilaPlasterOchre", "VilaPlasterBlue");
                bool gable = venda || R(0, 1) < 0.4f;
                var hs = new HouseSpec { w = w, d = dd, h = hh, wall = wall, roof = gable ? "RoofTile" : "Tin", floor = R(0, 1) < 0.5f ? "Wood" : "Concrete", gable = gable, open = pl.open, glass = false, winX = venda ? new[] { -2.4f, 2.2f } : new[] { w / 2f - 1.3f } };
                if (!venda) hs.doorX = -0.6f;
                var h = House(houses, pl.n, c.x, c.y, yaw, hs, out _); nH++;
                built[built.Count - 1] = (h, c, rad, w, dd, venda);
                if (pl.n == "Casa_Vigia") vigia = h;
                // fachada: alpendre em parte das casas, venezianas (ou tábuas pregadas) na janela da frente
                if (venda || R(0, 1) < 0.45f)
                {
                    float aw = w >= 6.2f ? 6f : 4f;
                    var al = Piece(h, aw > 5f ? "Alpendre6" : "Alpendre4", new Vector3(0f, 0.02f, -dd / 2f), 180f, false); al.name = "Alpendre";
                    Part(h, "BaseDoAlpendre", new Vector3(0f, -0.5f, -dd / 2f - 1.0f), new Vector3(aw - 0.02f, 1.04f, 1.98f), "Concrete", 0f, true);
                }
                else   // degrau de soleira na porta (o piso fica 24 cm acima do chão)
                    Part(h, "Degrau", new Vector3(hs.doorX, -0.44f, -dd / 2f - 0.28f), new Vector3(1.4f, 1.12f, 0.56f), "Concrete", 0f, true);
                foreach (var wx in hs.winX)
                {
                    float k = R(0, 1);
                    if (k < 0.4f) Piece(h, "ShuttersBlue", new Vector3(wx, 1.24f, -dd / 2f), 180f, false);
                    else if (k < 0.7f) Piece(h, "ShuttersGreenBroken", new Vector3(wx, 1.24f, -dd / 2f), 180f, false);
                    else for (int t = 0; t < 2; t++) Part(h, "Tabua", new Vector3(wx, 1.8f + t * 0.3f, -dd / 2f - 0.1f), new Vector3(1.3f, 0.14f, 0.03f), "Wood", 0, false, 0, t == 0 ? 8f : -6f);
                }
                // dentro (casas abertas): interiores VARIADOS por papel narrativo + armário-esconderijo com folga nas paredes p/ abrir portas
                if (pl.open)
                {
                    float y0 = 0.24f;
                    Wardrobe(h, "Armario", new Vector3(-w / 2f + 1.02f, y0, dd / 2f - 0.64f), 180f, new Vector3(1.12f, 2.02f, 0.72f));
                    if (venda)
                    {
                        // interior do Bar e Mercearia São Bento: balcão de madeira, filtro de barro, rádio portátil, prateleiras
                        Part(h, "BalcaoVenda", new Vector3(1.1f, y0 + 0.50f, 0.4f), new Vector3(3.2f, 1.0f, 0.65f), "DarkWood");
                        Piece(h, "WaterFilter", new Vector3(2.2f, y0 + 1.0f, 0.4f), 180f, false);
                        var radio = Piece(h, "PortableRadio", new Vector3(0.4f, y0 + 1.0f, 0.35f), 165f, false);
                        if (vr != null)
                        {
                            var rsrc = new GameObject("RadioFantasmaVenda").AddComponent<AudioSource>();
                            rsrc.transform.SetParent(radio.transform, false); rsrc.transform.localPosition = new Vector3(0f, 0.14f, 0f);
                            rsrc.playOnAwake = false; rsrc.spatialBlend = 1f; rsrc.minDistance = 2.5f; rsrc.maxDistance = 26f; rsrc.rolloffMode = AudioRolloffMode.Linear;
                            rsrc.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 1850f;
                            rsrc.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = 0.36f;
                            vr.vendaRadioSource = rsrc;
                        }
                        Piece(h, "ShelfPots", new Vector3(1.1f, y0, dd / 2f - 0.22f), 180f, false);
                        Piece(h, "ShelfPots", new Vector3(2.5f, y0, dd / 2f - 0.22f), 180f, false);
                        Piece(h, "CrateStack", new Vector3(-w / 2f + 0.85f, y0, -0.8f), 12f, true);
                        PrefabProp("Prefabs/Junk/CardboardBox.prefab", h, new Vector3(-0.9f, y0, 1.4f), 25f, 1f, false);
                    }
                    else if (pl.n == "Casa_Vigia")
                    {
                        // casa do Seu Amaro: mesa com o bilhete "turno da torre", lampião apagado, chaveiro, filtro de barro, cama
                        Piece(h, "FishTable", new Vector3(0.3f, y0, -0.35f), 8f, true);
                        Piece(h, "OilLantern", new Vector3(0.65f, y0 + 0.79f, -0.2f), 25f, false);
                        Piece(h, "KeyRing", new Vector3(-0.3f, y0 + 1.45f, -dd / 2f + 0.21f), 0f, false);
                        Piece(h, "WaterFilter", new Vector3(-w / 2f + 0.55f, y0, -dd / 2f + 0.55f), 45f, false);
                        Piece(h, "BedFrame", new Vector3(w / 2f - 0.65f, y0, dd / 2f - 1.15f), 90f, true);
                        Piece(h, "Broom", new Vector3(w / 2f - 0.35f, y0, -dd / 2f + 0.35f), 15f, false);
                    }
                    else if (nH % 3 == 0)
                    {
                        // arquétipo A — casa de pescador: redes guardadas, boias, cama simples e mesa
                        Piece(h, "BedFrame", new Vector3(w / 2f - 0.6f, y0, dd / 2f - 1.15f), 90f, true);
                        Piece(h, "RusticTable", new Vector3(R(0.05f, 0.45f), y0, R(-0.45f, -0.05f)), R(-16f, 16f), true);
                        Piece(h, "Buoys", new Vector3(w / 2f - 0.9f, y0, -dd / 2f + 0.7f), R(0, 360), false);
                        Piece(h, "ShelfPots", new Vector3(-w / 2f + 1.4f, y0, -dd / 2f + 0.18f), 0f, false);
                    }
                    else if (nH % 3 == 1)
                    {
                        // arquétipo B — família que saiu às pressas: fogão a lenha, filtro de barro, cadeira caída, jornais
                        Piece(h, "WoodStove", new Vector3(w / 2f - 1.0f, y0, -dd / 2f + 0.55f), 0f, true);
                        Piece(h, "RusticTable", new Vector3(R(0.05f, 0.45f), y0, R(-0.45f, -0.05f)), R(-12f, 12f), true);
                        Piece(h, "WaterFilter", new Vector3(-w / 2f + 0.6f, y0, 0.0f), 90f, false);
                        Piece(h, "FallenChair", new Vector3(0.4f, y0 + 0.02f, 0.6f), R(0, 360), false);
                        PrefabProp("Prefabs/Junk/FoldedNewspaper.prefab", h, new Vector3(-0.3f, y0 + 0.01f, -0.9f), R(0, 360), 1f, false);
                    }
                    else
                    {
                        // arquétipo C — casa parcialmente arruinada: entulho, tábuas, caixas e prateleira vazia
                        Piece(h, "BedFrame", new Vector3(w / 2f - 0.6f, y0, dd / 2f - 1.15f), 84f, true);
                        Piece(h, "PlankPile", new Vector3(0.2f, y0 + 0.01f, -0.3f), R(0, 360), false);
                        PrefabProp("Prefabs/Junk/CardboardBox.prefab", h, new Vector3(w / 2f - 0.85f, y0, -dd / 2f + 0.75f), 22f, 1f, false);
                        Piece(h, "Litter", new Vector3(0f, y0 + 0.01f, 0.4f), R(0, 360), false);
                    }
                }
            }
            // QUINTAIS (2ª passada, com todas as casas já no lugar): cerca de ripas atrás de cada casa (lados + fundo), um
            // vão de passagem, 2–3 coisas dentro; painel que cairia na rua, na praça ou dentro de outra casa é pulado
            foreach (var (h, hc, hrad, w, dd, venda) in built)
            {
                var yd = Group(h, "Quintal");
                float qd = venda ? 4f : R(5f, 7.5f), x0 = -w / 2f - 0.6f, x1 = w / 2f + 0.6f, z0 = dd / 2f, z1 = dd / 2f + qd;
                var runs = new List<(Vector3 a, Vector3 b)> { (new Vector3(x0, 0, z0), new Vector3(x0, 0, z1)), (new Vector3(x0, 0, z1), new Vector3(x1, 0, z1)), (new Vector3(x1, 0, z1), new Vector3(x1, 0, z0)) };
                int gap = rnd.Next(3);
                for (int ri = 0; ri < runs.Count; ri++)
                {
                    var (a, b) = runs[ri]; float len = Vector3.Distance(a, b); int n = Mathf.Max(1, Mathf.RoundToInt(len / 3f));
                    float fy = Mathf.Atan2((b - a).x, (b - a).z) * Mathf.Rad2Deg - 90f;
                    int gapAt = ri == gap ? rnd.Next(n) : -1;
                    for (int k = 0; k < n; k++)
                    {
                        if (k == gapAt) continue;
                        Vector3 lp = Vector3.Lerp(a, b, (k + 0.5f) / n);
                        Vector3 wp = h.TransformPoint(lp); Vector2 lp2 = new Vector2(site.InverseTransformPoint(wp).x, site.InverseTransformPoint(wp).z);
                        if (villageStreets.Any(s2 => DistToPolyline(lp2, s2) < 2.4f) || lp2.magnitude > 44f) continue;
                        if (placed.Take(4).Any(q => Vector2.Distance(q.c, lp2) < q.r)) continue;
                        if (built.Any(o => o.h != h && Vector2.Distance(o.c, lp2) < o.rad + 0.6f)) continue;
                        wp.y = Ground(wp.x, wp.z);
                        var f = Piece(yd, R(0, 1) < 0.28f ? "RusticFenceBroken3m" : "RusticFence3m", yd.InverseTransformPoint(wp), fy, true);
                        f.transform.localScale = new Vector3(len / n / 3f, 1f, 1f); nFence++;
                    }
                }
                int items = venda ? 1 : 2 + rnd.Next(2);
                for (int k = 0; k < items; k++)
                {
                    string it = yardItems[rnd.Next(yardItems.Length)];
                    Vector3 lp = new Vector3(R(x0 + 1.2f, x1 - 1.2f), 0f, R(z0 + 1.3f, z1 - 1.2f));
                    Vector3 wp = h.TransformPoint(lp); wp.y = Ground(wp.x, wp.z);
                    Vector2 ip = new Vector2(site.InverseTransformPoint(wp).x, site.InverseTransformPoint(wp).z);
                    if (built.Any(o => o.h != h && Vector2.Distance(o.c, ip) < o.rad + 1f) || villageStreets.Any(s2 => DistToPolyline(ip, s2) < 2.5f)) continue;
                    var go = Piece(yd, it, yd.InverseTransformPoint(wp), R(-20f, 20f) + (it == "Clothesline" ? 90f : 0f), it != "Clothesline" && it != "LaundrySink"); nYard++;
                }
                if (R(0, 1) < 0.6f)
                {
                    Vector3 vp = h.TransformPoint(new Vector3(R(x0 + 0.8f, x1 - 0.8f), 0f, z1 - 0.8f));
                    Vector2 vp2 = new Vector2(site.InverseTransformPoint(vp).x, site.InverseTransformPoint(vp).z);
                    if (!built.Any(o => o.h != h && Vector2.Distance(o.c, vp2) < o.rad + 2.0f))
                        Veg(Pick("Banana", "ShrubA", "ShrubC"), yd, vp, R(0, 360), R(0.6f, 0.9f));
                }
            }
            // a casa do vigia: abandonada às pressas (cadeira caída + marca escura de arrasto no chão rumo à porta!)
            if (vigia != null)
            {
                Piece(vigia, "FallenChair", new Vector3(0.6f, 0.26f, -0.6f), 30f, false);
                var drag = GameObject.CreatePrimitive(PrimitiveType.Quad); drag.name = "MarcaDeArrasto";
                UnityEngine.Object.DestroyImmediate(drag.GetComponent<Collider>());
                drag.transform.SetParent(vigia, false);
                drag.transform.localPosition = new Vector3(-0.05f, 0.246f, -0.75f);
                drag.transform.localRotation = Quaternion.Euler(90f, 18f, 0f);
                drag.transform.localScale = new Vector3(0.92f, 2.25f, 1f);
                var dmr = drag.GetComponent<MeshRenderer>(); dmr.sharedMaterial = flat["DragMark"];
                dmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
            log.AppendLine($"Vila: {nH} casas ao longo de 4 ruas, {nFence} painéis de cerca nos quintais, {nYard} coisas nos quintais");
            return vigia;
        }

        /// <summary>(2026-12-06) Monta e liga o orquestrador <see cref="Act6VillageHorror"/> na Vila de São Bento, usando
        /// exclusivamente WAVs gravados já presentes no projeto.</summary>
        private static Act6VillageHorror BuildVillageHorror(Transform site, Transform houses, VillageRefs r)
        {
            var h = site.gameObject.AddComponent<Act6VillageHorror>();
            var sil = Group(site, "PontoSilhueta");
            sil.position = G(site, 1.4f, 6.8f, 0.05f);
            sil.rotation = site.rotation * Quaternion.Euler(0f, 155f, 0f);

            var gates = houses.GetComponentsInChildren<Transform>(true).Where(t => t.name == "PortaoDeMadeira").ToList();
            var lines = houses.GetComponentsInChildren<Transform>(true).Where(t => t.name == "Clothesline").ToList();

            var so = new SerializedObject(h);
            AudioClip Sfx(string rel) => AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/" + rel);
            so.FindProperty("sparkLight").objectReferenceValue = r.sparkLight;
            so.FindProperty("sparkParticles").objectReferenceValue = r.sparkParticles;
            so.FindProperty("sparkSource").objectReferenceValue = r.sparkSource;
            var sc = so.FindProperty("sparkClips"); sc.arraySize = 4;
            for (int i = 0; i < 4; i++) sc.GetArrayElementAtIndex(i).objectReferenceValue = Sfx($"FlickerBuzz_0{i + 1}.wav");

            const string bellAsset = "Assets/_Project/SoundEffects/Highway/HwyChapelBell.mp3";
            if (AssetImporter.GetAtPath(bellAsset) is AudioImporter bi && !bi.forceToMono) { bi.forceToMono = true; bi.SaveAndReimport(); }
            so.FindProperty("chapelBell").objectReferenceValue = r.chapelBell;
            so.FindProperty("bellSource").objectReferenceValue = r.bellSource;
            so.FindProperty("bellClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(bellAsset);
            var gp = so.FindProperty("creakingGates"); gp.arraySize = gates.Count;
            for (int i = 0; i < gates.Count; i++) gp.GetArrayElementAtIndex(i).objectReferenceValue = gates[i];
            var lp = so.FindProperty("swayingClotheslines"); lp.arraySize = lines.Count;
            for (int i = 0; i < lines.Count; i++) lp.GetArrayElementAtIndex(i).objectReferenceValue = lines[i];
            so.FindProperty("gateCreakClip").objectReferenceValue = Sfx("ReceptionProductsDoorCreak.wav");

            so.FindProperty("vendaRadioSource").objectReferenceValue = r.vendaRadioSource;
            so.FindProperty("radioSquelchClip").objectReferenceValue = Sfx("Highway/HwyRadioSquelch.wav");
            so.FindProperty("radioBreathClip").objectReferenceValue = Sfx("SilentCallBreath.wav");
            so.FindProperty("truckFlickerLight").objectReferenceValue = r.truckFlickerLight;
            so.FindProperty("truckClickSource").objectReferenceValue = r.truckClickSource;

            so.FindProperty("silhouettePoint").objectReferenceValue = sil;
            so.FindProperty("ambushSpawnPoint").objectReferenceValue = r.ambushSpawn;
            so.FindProperty("shadowStingClip").objectReferenceValue = Sfx("Act4ShadowSting.wav");

            so.FindProperty("baitLanternLight").objectReferenceValue = r.baitLanternLight;
            so.FindProperty("baitLanternFlame").objectReferenceValue = r.baitLanternFlame;
            so.FindProperty("baitLanternFlicker").objectReferenceValue = r.baitLanternFlicker;
            so.FindProperty("baitLanternSmoke").objectReferenceValue = r.baitLanternSmoke;
            so.FindProperty("baitLanternSource").objectReferenceValue = r.baitLanternSource;
            so.FindProperty("lanternSnuffClip").objectReferenceValue = Sfx("LightSwitchClick_01.wav");

            so.FindProperty("pantingClip").objectReferenceValue = Sfx("HidingPanting.wav");
            so.FindProperty("heartbeatClip").objectReferenceValue = Sfx("ClearHeartbeat.wav");
            so.FindProperty("ominousDroneClip").objectReferenceValue = Sfx("Act3OminousDrone.wav");
            so.FindProperty("phantomStepsClip").objectReferenceValue = Sfx("ShipDistantSteps.wav");
            so.FindProperty("woodGroanClip").objectReferenceValue = Sfx("ShipHullGroan_01.wav");
            so.FindProperty("distantDogClip").objectReferenceValue = Sfx("RoadDistantDog.mp3");
            var hanging = site.GetComponentsInChildren<Transform>(true).Where(t => t.name.StartsWith("PivoSacoPendurado") || t.name == "EspantalhoBalan").ToList();
            var hpProp = so.FindProperty("swayingHangingProps"); hpProp.arraySize = hanging.Count;
            for (int i = 0; i < hanging.Count; i++) hpProp.GetArrayElementAtIndex(i).objectReferenceValue = hanging[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"Vila horror: fio faiscando={r.sparkLight != null}, sino={r.chapelBell != null}, {gates.Count} portões, {lines.Count} varais, {hanging.Count} pendurados, rádio={r.vendaRadioSource != null}, lampião={r.baitLanternLight != null}");
            return h;
        }

        /// <summary>(2026-12-06) Volume URP local exclusivo da Vila de São Bento: quando a Clear desce a trilha para a vila,
        /// a imagem escurece, dessatura, ganha grão de filme 35mm e vinheta claustrofóbica — sem alterar o resto do Ato 6.</summary>
        private static void BuildVillageHorrorVolume(Transform site)
        {
            const string path = "Assets/_Project/Materials/Highway/VilaSinistraVolume.asset";
            var prof = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(path);
            if (prof == null) { prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); AssetDatabase.CreateAsset(prof, path); }
            foreach (var c in prof.components.ToList()) { prof.components.Remove(c); UnityEngine.Object.DestroyImmediate(c, true); }
            var ca = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            ca.postExposure.Override(-0.88f);
            ca.contrast.Override(24f);
            ca.saturation.Override(-42f);
            ca.colorFilter.Override(new Color(0.84f, 0.90f, 0.95f));
            var vg = prof.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vg.intensity.Override(0.48f);
            vg.smoothness.Override(0.56f);
            vg.color.Override(Color.black);
            var fg = prof.Add<UnityEngine.Rendering.Universal.FilmGrain>(true);
            fg.type.Override(UnityEngine.Rendering.Universal.FilmGrainLookup.Medium3);
            fg.intensity.Override(0.24f);
            fg.response.Override(0.72f);
            var ch = prof.Add<UnityEngine.Rendering.Universal.ChromaticAberration>(true);
            ch.intensity.Override(0.08f);
            foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
            EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();

            var go = new GameObject("VilaSinistraVolume"); go.transform.SetParent(site, false);
            go.transform.localPosition = new Vector3(0f, 2f, 2f);
            var sc = go.AddComponent<SphereCollider>(); sc.isTrigger = true; sc.radius = 58f;
            var vol = go.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = false; vol.blendDistance = 16f; vol.priority = 10f; vol.sharedProfile = prof;
        }

        /// <summary>(2026-12-06) Cenografia sinistra extra da Vila de São Bento:
        ///  - 2 sacos de estopa pendurados por corda nas vigas do galpão (prenunciando o saco do Lenin) + mancha sob a mesa;
        ///  - Vigília macabra no poço da praça (vela acesa + 2 fumegando + cruz torta apoiada nas pedras);
        ///  - Espantalho de estopa na beira da Rua da Beira (silhueta falsa no nevoeiro);
        ///  - Pichação/aviso desgastado em parede na entrada da vila ("NAO ENTRE") e rastro na entrada da igrejinha.</summary>
        private static void BuildSinisterVillageDressing(Transform site, Transform houses)
        {
            var g = Group(site, "CenarioSinistro");
            var burlapMat = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageBurlap.mat");
            var ropeMat = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageRope.mat");
            var sackMesh = BuildHangingBurlapMesh();

            // 1. Galpão de Redes: 2 sacos de estopa pendurados por cordas nos caibros + mancha escura de trabalho sob a mesa
            var shed = site.Find("GalpaoDeRedes");
            if (shed != null)
            {
                void HangSack(string nm, Vector3 anchorLocal, float ropeLen, float yaw, float scale)
                {
                    var piv = new GameObject(nm).transform; piv.SetParent(shed, false);
                    piv.localPosition = anchorLocal; piv.localRotation = Quaternion.Euler(0f, yaw, 0f);
                    // corda tocando a viga superior (zero GroundAudit "no ar")
                    var rp = GameObject.CreatePrimitive(PrimitiveType.Cylinder); rp.name = "CordaSaco";
                    UnityEngine.Object.DestroyImmediate(rp.GetComponent<Collider>());
                    rp.transform.SetParent(piv, false);
                    rp.transform.localPosition = new Vector3(0f, -ropeLen * 0.5f, 0f);
                    rp.transform.localScale = new Vector3(0.026f, ropeLen * 0.5f + 0.04f, 0.026f);
                    rp.GetComponent<MeshRenderer>().sharedMaterial = ropeMat;
                    // saco de estopa amarrado na ponta da corda
                    var sk = new GameObject("SacoPendurado"); sk.transform.SetParent(piv, false);
                    sk.transform.localPosition = new Vector3(0f, -ropeLen - 0.14f * scale, 0f);
                    sk.transform.localScale = Vector3.one * scale;
                    sk.AddComponent<MeshFilter>().sharedMesh = sackMesh;
                    var mr = sk.AddComponent<MeshRenderer>(); mr.sharedMaterial = burlapMat;
                }
                HangSack("PivoSacoPendurado_1", new Vector3(-1.85f, 3.12f, -2.68f), 0.62f, 25f, 0.82f);
                HangSack("PivoSacoPendurado_2", new Vector3(2.85f, 3.04f, -0.55f), 0.58f, -40f, 0.78f);

                // mancha escura de sangue antigo/óleo sob a MesaGalao
                var stain = GameObject.CreatePrimitive(PrimitiveType.Quad); stain.name = "MarcaGalpao";
                UnityEngine.Object.DestroyImmediate(stain.GetComponent<Collider>());
                stain.transform.SetParent(shed, false);
                stain.transform.localPosition = new Vector3(1.42f, 0.096f, 0.25f);
                stain.transform.localRotation = Quaternion.Euler(90f, -32f, 0f);
                stain.transform.localScale = new Vector3(1.15f, 1.85f, 1f);
                var smr = stain.GetComponent<MeshRenderer>(); smr.sharedMaterial = flat["DragMark"];
                smr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 2. Poço da Praça: vigília sinistra (1 vela acesa tremeluzindo + 2 fumegando + cruz torta de madeira amarrada)
            var well = site.Find("Praca/Well");
            if (well != null)
            {
                var vigil = Group(g, "VigiliaPoco");
                vigil.position = well.position; vigil.rotation = well.rotation;
                foreach (var (vx, vz, vh, lit) in new[] { (0.48f, -0.22f, 0.16f, true), (0.39f, -0.34f, 0.11f, false), (-0.42f, -0.28f, 0.13f, false) })
                {
                    float rimY = 0.86f;
                    Part(vigil, lit ? "VelaPocoAcesa" : "VelaPoco", new Vector3(vx, rimY + vh * 0.5f, vz), new Vector3(0.042f, vh, 0.042f), "CandleWax", 0f, false);
                    if (lit)
                    {
                        var flm = Part(vigil, "ChamaPoco", new Vector3(vx, rimY + vh + 0.02f, vz), new Vector3(0.016f, 0.038f, 0.016f), "LanternFlame", 0f, false);
                        GameObjectUtility.SetStaticEditorFlags(flm, 0);
                        var pl = PointLight(vigil, "LuzVelaPoco", new Vector3(vx, rimY + vh + 0.14f, vz), new Color(1f, 0.52f, 0.16f), 0.42f, 4.4f, false);
                        var fl = pl.gameObject.AddComponent<TheDelivery.FX.FlickeringLight>();
                        var fso = new SerializedObject(fl);
                        fso.FindProperty("useAuthoredAsMax").boolValue = true;
                        fso.FindProperty("minIntensity01").floatValue = 0.45f;
                        fso.FindProperty("humAmount").floatValue = 0.28f;
                        fso.FindProperty("humSpeed").floatValue = 7.0f;
                        fso.FindProperty("intervalBetweenBursts").vector2Value = new Vector2(1.2f, 3.4f);
                        fso.FindProperty("flickersPerBurst").vector2IntValue = new Vector2Int(1, 3);
                        fso.FindProperty("blackoutChance").floatValue = 0f;
                        fso.ApplyModifiedPropertiesWithoutUndo();
                    }
                    else
                        AddSmokeWisps(vigil, "FumacaPoco", new Vector3(vx, rimY + vh + 0.01f, vz), true, 0.65f);
                }
                // cruz rústica de madeira apoiada torta contra a parede do poço
                var crz = Group(vigil, "CruzPoco");
                crz.localPosition = new Vector3(-0.62f, 0f, -0.58f);
                crz.localRotation = Quaternion.Euler(14f, 34f, -12f);
                Part(crz, "HasteV", new Vector3(0f, 0.56f, 0f), new Vector3(0.065f, 1.15f, 0.055f), "DarkWood", 0f, false);
                Part(crz, "HasteH", new Vector3(0f, 0.84f, 0.025f), new Vector3(0.62f, 0.06f, 0.048f), "DarkWood", 0f, false, 0f, -6f);
                Part(crz, "AmarraCruz", new Vector3(0f, 0.84f, 0.025f), new Vector3(0.11f, 0.11f, 0.085f), "Sawdust", 0f, false, 0f, 45f);
            }

            // 3. Espantalho / silhueta falsa de estopa na beira escura do mato junto à Rua da Beira (longe do alpendre da Venda e fora da patrulha!)
            {
                var sc = Group(g, "EspantalhoViela");
                sc.position = G(site, -24.2f, 14.2f, -0.04f);
                sc.rotation = site.rotation * Quaternion.Euler(4f, 65f, -5f);
                Part(sc, "Mourao", new Vector3(0f, 1.02f, 0f), new Vector3(0.085f, 2.10f, 0.085f), "DarkWood", 0f, true);
                var sway = new GameObject("EspantalhoBalan").transform; sway.SetParent(sc, false);
                sway.localPosition = new Vector3(0f, 1.54f, 0f);
                var arm = Part(sway, "Bracos", new Vector3(0f, 0f, 0f), new Vector3(1.18f, 0.06f, 0.06f), "DarkWood", 0f, false, 0f, -6f);
                GameObjectUtility.SetStaticEditorFlags(arm, 0);
                // corpo drapeado de estopa velha escura (malha orgânica cônica, nunca caixa chapada!) + saco na cabeça
                var torso = new GameObject("TrapoTronco"); torso.transform.SetParent(sway, false);
                torso.transform.localPosition = new Vector3(0f, -0.44f, 0f);
                torso.transform.localScale = new Vector3(1.35f, 1.48f, 0.85f);
                torso.AddComponent<MeshFilter>().sharedMesh = sackMesh;
                torso.AddComponent<MeshRenderer>().sharedMaterial = burlapMat;
                var head = new GameObject("SacoEspantalho"); head.transform.SetParent(sway, false);
                head.transform.localPosition = new Vector3(0f, 0.24f, 0f); head.transform.localScale = Vector3.one * 0.72f;
                head.AddComponent<MeshFilter>().sharedMesh = sackMesh;
                head.AddComponent<MeshRenderer>().sharedMaterial = burlapMat;
            }

            // 4. Igrejinha: cruz torta caída sobre o altar + rastro escuro saindo pela porta até os degraus
            var chapel = houses.Find("Igrejinha");
            if (chapel != null)
            {
                var cc = Group(chapel, "CruzInclinadaAltar");
                cc.localPosition = new Vector3(0.48f, 1.66f, 4.78f);
                cc.localRotation = Quaternion.Euler(8f, -15f, -28f);
                Part(cc, "CruzV", new Vector3(0f, 0.22f, 0f), new Vector3(0.036f, 0.48f, 0.032f), "DarkWood", 0f, false);
                Part(cc, "CruzH", new Vector3(0f, 0.32f, 0.01f), new Vector3(0.28f, 0.034f, 0.032f), "DarkWood", 0f, false);

                var cd = GameObject.CreatePrimitive(PrimitiveType.Quad); cd.name = "MarcaAdroCapela";
                UnityEngine.Object.DestroyImmediate(cd.GetComponent<Collider>());
                cd.transform.SetParent(chapel, false);
                cd.transform.localPosition = new Vector3(-0.15f, 0.367f, -5.0f);
                cd.transform.localRotation = Quaternion.Euler(90f, 8f, 0f);
                cd.transform.localScale = new Vector3(0.95f, 2.35f, 1f);
                var cmr = cd.GetComponent<MeshRenderer>(); cmr.sharedMaterial = flat["DragMark"];
                cmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }

            // 5. Pichação/aviso desgastado em parede na entrada da vila (Casa_C virada para a Rua_Principal, entre a porta e a janela)
            var warnHouse = houses.Find("Casa_C") ?? houses.Find("Casa_Vigia");
            if (warnHouse != null)
            {
                var pc = warnHouse.Find("Piso")?.GetComponent<BoxCollider>();
                float Dd = pc != null ? pc.size.z : 5f;
                var wq = GameObject.CreatePrimitive(PrimitiveType.Quad); wq.name = "PichacaoAviso";
                UnityEngine.Object.DestroyImmediate(wq.GetComponent<Collider>());
                wq.transform.SetParent(warnHouse, false);
                wq.transform.localPosition = new Vector3(0.45f, 1.56f, -Dd / 2f - 0.028f);
                wq.transform.localRotation = Quaternion.identity;
                wq.transform.localScale = new Vector3(1.16f, 0.58f, 1f);
                var wmr = wq.GetComponent<MeshRenderer>(); wmr.sharedMaterial = WarningGraffitiMat();
                wmr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            }
        }

        /// <summary>Malha orgânica de saco de estopa pendurado (usada nos sacos do galpão e no espantalho da vila).</summary>
        private static Mesh BuildHangingBurlapMesh()
        {
            string path = $"{MeshDir}/Vila_HangingBurlapSack.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing != null) return existing;
            const int U = 24, V = 18;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int iv = 0; iv <= V; iv++)
            {
                float v = iv / (float)V; // 0 = fundo cheio, 1 = boca amarrada no topo
                float y = Mathf.Lerp(-0.34f, 0.24f, v);
                float profile = v < 0.14f ? Mathf.Sin((v / 0.14f) * Mathf.PI * 0.5f) * 0.22f
                              : v < 0.76f ? Mathf.Lerp(0.22f, 0.15f, (v - 0.14f) / 0.62f) * (1f + 0.14f * Mathf.Sin((v - 0.14f) * 4.5f))
                              : v < 0.88f ? Mathf.Lerp(0.15f, 0.045f, (v - 0.76f) / 0.12f)
                              : Mathf.Lerp(0.045f, 0.095f, (v - 0.88f) / 0.12f);
                for (int iu = 0; iu <= U; iu++)
                {
                    float u = iu / (float)U; float ang = u * Mathf.PI * 2f;
                    float pleats = (0.012f * Mathf.Sin(ang * 7f) + 0.008f * Mathf.Cos(ang * 3f + v * 5f)) * (0.4f + 0.6f * v);
                    float rx = Mathf.Max(0.004f, profile + pleats);
                    float rz = Mathf.Max(0.004f, profile * 0.88f - pleats * 0.6f);
                    verts.Add(new Vector3(Mathf.Cos(ang) * rx, y, Mathf.Sin(ang) * rz));
                    uvs.Add(new Vector2(u * 2f, v * 2f));
                }
            }
            int stride = U + 1;
            for (int iv = 0; iv < V; iv++)
                for (int iu = 0; iu < U; iu++)
                {
                    int a = iv * stride + iu, b = a + 1, c = a + stride, d = c + 1;
                    tris.AddRange(new[] { a, c, b, b, c, d });
                }
            var m = new Mesh { name = "Vila_HangingBurlapSack" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Decal de pichação sinistra gasta ("NAO ENTRE") em tinta carvão/sangue seco escorrendo na parede.</summary>
        private static Material WarningGraffitiMat()
        {
            const string tex = "Assets/_Project/Materials/Highway/HwyWarningGraffiti_v2.png", path = "Assets/_Project/Materials/Highway/HwyWarningGraffiti.mat";
            if (!File.Exists(tex))
            {
                const int W = 512, H = 256; var t = new Texture2D(W, H, TextureFormat.RGBA32, false); var px = new Color32[W * H];
                // Traços grossos pintados à mão para "NAO ENTRE" + escorridos verticais de tinta escura/sangue seco
                var glyphs = new Dictionary<char, string[]>
                {
                    ['N'] = new[] { "10001", "11001", "10101", "10011", "10001", "10001", "10001" },
                    ['A'] = new[] { "01110", "10001", "10001", "11111", "10001", "10001", "10001" },
                    ['O'] = new[] { "01110", "10001", "10001", "10001", "10001", "10001", "01110" },
                    ['E'] = new[] { "11111", "10000", "10000", "11110", "10000", "10000", "11111" },
                    ['T'] = new[] { "11111", "00100", "00100", "00100", "00100", "00100", "00100" },
                    ['R'] = new[] { "11110", "10001", "10001", "11110", "10100", "10010", "10001" },
                    [' '] = new[] { "00000", "00000", "00000", "00000", "00000", "00000", "00000" },
                };
                float[,] mask = new float[W, H];
                string msg = "NAO ENTRE";
                int cell = 9;
                int startX = 24;
                for (int ci = 0; ci < msg.Length; ci++)
                {
                    var gRows = glyphs[msg[ci]];
                    int jitterY = Mathf.RoundToInt((Mathf.PerlinNoise(ci * 1.7f, 2.3f) - 0.5f) * 20f);
                    int baseY = 108 + jitterY;
                    int bx = startX + ci * (cell * 5 + 6);
                    for (int gy = 0; gy < 7; gy++)
                        for (int gx = 0; gx < 5; gx++)
                            if (gRows[gy][gx] == '1')
                            {
                                int cx = bx + gx * cell + cell / 2;
                                int cy = baseY + (6 - gy) * cell + cell / 2;
                                for (int dy = -8; dy <= 8; dy++)
                                    for (int dx = -8; dx <= 8; dx++)
                                    {
                                        int ix = cx + dx, iy = cy + dy;
                                        if (ix < 2 || ix >= W - 2 || iy < 2 || iy >= H - 2) continue;
                                        float dist = Mathf.Sqrt(dx * dx + dy * dy) / 8.5f;
                                        if (dist < 1f) mask[ix, iy] = Mathf.Max(mask[ix, iy], 1f - dist * dist);
                                    }
                                if (gy == 6 && (ci + gx) % 2 == 0)
                                {
                                    int dripLen = 28 + ((ci * 17 + gx * 13) % 52);
                                    for (int dd = 0; dd < dripLen; dd++)
                                    {
                                        int iy = cy - dd; if (iy < 4 || iy >= H - 2) break;
                                        float fall = 1f - dd / (float)dripLen;
                                        for (int dx = -3; dx <= 3; dx++)
                                        {
                                            int ix = cx + dx;
                                            if (ix >= 2 && ix < W - 2)
                                                mask[ix, iy] = Mathf.Max(mask[ix, iy], fall * (1f - Mathf.Abs(dx) * 0.28f) * 0.85f);
                                        }
                                    }
                                }
                            }
                }
                for (int y = 0; y < H; y++)
                    for (int x = 0; x < W; x++)
                    {
                        float u = x / (float)W, v = y / (float)H;
                        float peel = Mathf.PerlinNoise(u * 22f + 3f, v * 14f + 7f) * 0.6f + Mathf.PerlinNoise(u * 60f, v * 36f) * 0.4f;
                        float a = Mathf.Clamp01(mask[x, y] * Mathf.Clamp01(0.45f + peel * 0.95f)) * 0.96f;
                        float k = 0.65f + 0.35f * peel;
                        px[y * W + x] = new Color32((byte)(122 * k), (byte)(18 * k), (byte)(14 * k), (byte)(a * 255f));
                    }
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.08f); m.SetFloat("_Metallic", 0f);
            Transparent(m); m.SetFloat("_Cull", 0f); m.renderQueue = 2995;
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        /// <summary>(2026-12-06) Varredura anti-sobreposição: remove qualquer árvore, bananeira, arbusto ou mato da vila
        /// cujo tronco ou folhagem baixa invada o interior de uma casa, da Venda, da Igrejinha, do Galpão ou de um armário-esconderijo.</summary>
        private static void ClearVillageVegInsideBuildings(Transform site, Transform houses)
        {
            var buildings = new List<(Transform t, float hx, float hz)>();
            foreach (Transform h in houses)
            {
                var pc = h.Find("Piso")?.GetComponent<BoxCollider>();
                if (pc != null) buildings.Add((h, pc.size.x * 0.5f, pc.size.z * 0.5f));
            }
            var shed = site.Find("GalpaoDeRedes");
            if (shed != null)
            {
                var pc = shed.Find("PisoGalpao")?.GetComponent<BoxCollider>();
                if (pc != null) buildings.Add((shed, pc.size.x * 0.5f, pc.size.z * 0.5f));
            }
            var vegs = site.GetComponentsInChildren<Transform>(true)
                .Where(t => t != null && t.name.StartsWith("Veg_"))
                .ToList();
            int removed = 0;
            foreach (var v in vegs)
            {
                if (v == null) continue;
                string n = v.name;
                float pad = n.StartsWith("Veg_Mata") ? 3.2f
                          : n.StartsWith("Veg_Palm") ? 2.4f
                          : n.StartsWith("Veg_Banana") ? 1.85f
                          : n.StartsWith("Veg_Shrub") ? 1.15f
                          : 0.42f; // Grass / Fern: impede folhas de atravessarem a parede para dentro
                bool intrudes = false;
                foreach (var (b, hx, hz) in buildings)
                {
                    Vector3 lp = b.InverseTransformPoint(v.position);
                    if (Mathf.Abs(lp.x) < hx + pad && Mathf.Abs(lp.z) < hz + pad)
                    {
                        intrudes = true;
                        break;
                    }
                }
                if (intrudes)
                {
                    UnityEngine.Object.DestroyImmediate(v.gameObject);
                    removed++;
                }
            }
            log.AppendLine($"Vila: {removed} vegetações invasoras removidas de dentro das casas/esconderijos.");
        }

        // ================================================================ VILA: desgaste e chão (2026-12-03)
        // Pedido: "os assets não estão alinhados com o nível do chão" e "as estruturas têm texturas sem aspecto de realismo".
        private static readonly HashSet<string> looseOnGround = new HashSet<string> { "OldTire", "PlankPile", "Rubble", "FallenSheet", "FallenChair", "TrailLog", "RubblePile", "Litter", "Buoys" };

        /// <summary>Assenta no terreno: cada peça solta pelo ponto MAIS BAIXO do chão sob ela (nada fica no ar) e as soltas
        /// (pneu, tábuas, entulho, cadeira caída, tora) também inclinam com o declive. Vale para quintais, praça, terreiro,
        /// o abandono e o mato.</summary>
        private static void SnapVillageToGround(Transform site)
        {
            int n = 0;
            var all = site.GetComponentsInChildren<Transform>(true);
            var groups = new HashSet<string> { "Quintal", "Praca", "TerreiroDosPescadores", "Abandono", "Mato", "CoberturaTatica" };
            var targets = new List<Transform>();
            foreach (var t in all)
            {
                if (t.parent != null && groups.Contains(t.parent.name)) targets.Add(t);
                else if (looseOnGround.Contains(t.name) && t.parent != null && t.parent.name.StartsWith("Casa_")) targets.Add(t);
            }
            foreach (var t in targets.Distinct())
            {
                var rs = t.GetComponentsInChildren<Renderer>(true); if (rs.Length == 0) continue;
                Bounds B() { Bounds q = rs[0].bounds; foreach (var r0 in rs) q.Encapsulate(r0.bounds); return q; }
                var b = B();
                float gx0 = b.min.x, gx1 = b.max.x, gz0 = b.min.z, gz1 = b.max.z;
                float g00 = Ground(gx0, gz0), g10 = Ground(gx1, gz0), g01 = Ground(gx0, gz1), g11 = Ground(gx1, gz1), gc = Ground(b.center.x, b.center.z);
                if (looseOnGround.Contains(t.name) && b.size.x > 0.2f && b.size.z > 0.2f)
                {
                    // inclina com o declive (plano pelos 4 cantos)
                    Vector3 ex = new Vector3(gx1 - gx0, ((g10 + g11) - (g00 + g01)) / 2f, 0f), ez = new Vector3(0f, ((g01 + g11) - (g00 + g10)) / 2f, gz1 - gz0);
                    Vector3 nrm = Vector3.Cross(ez, ex).normalized; if (nrm.y < 0) nrm = -nrm;
                    t.rotation = Quaternion.FromToRotation(Vector3.up, nrm) * t.rotation;
                    b = B();
                }
                float minG = Mathf.Min(Mathf.Min(g00, g10), Mathf.Min(Mathf.Min(g01, g11), gc));
                t.position += Vector3.up * (minG - 0.02f - b.min.y);
                n++;
            }
            log.AppendLine($"Vila: {n} peças assentadas no terreno");
        }

        private static Material GrimeMat(string name, int W, int H, System.Func<float, float, Color> px, int queue)
        {
            string tex = $"Assets/_Project/Materials/Highway/{name}.png", path = $"Assets/_Project/Materials/Highway/{name}.mat";
            if (!File.Exists(tex))
            {
                var t = new Texture2D(W, H, TextureFormat.RGBA32, false); var a = new Color[W * H];
                for (int y = 0; y < H; y++) for (int x = 0; x < W; x++) a[y * W + x] = px(x / (float)W, y / (float)H);
                t.SetPixels(a); t.Apply(); File.WriteAllBytes(tex, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(tex);
                if (AssetImporter.GetAtPath(tex) is TextureImporter ti) { ti.alphaIsTransparency = true; ti.wrapModeU = TextureWrapMode.Repeat; ti.wrapModeV = TextureWrapMode.Clamp; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(tex)); m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
            Transparent(m); m.SetFloat("_Cull", 0f); m.doubleSidedGI = true; m.renderQueue = queue; EditorUtility.SetDirty(m);
            return m;
        }
        // ruído periódico em u (as texturas repetem ao longo da parede/chão)
        private static float PU(float u, float v, float fu, float fv, float o = 0f) => Mathf.Lerp(Mathf.PerlinNoise(u * fu + o, v * fv + o), Mathf.PerlinNoise((u - 1f) * fu + o, v * fv + o), u);

        /// <summary>DESGASTE das casas da vila (malhas finas translúcidas coladas nas paredes e no chão, recortadas nas
        /// portas/janelas): terra respingada subindo do chão (rodapé sujo, ~1 m, borda irregular), escorridos de chuva
        /// descendo do beiral, reboco caído mostrando o tijolo (paredes rebocadas/caiadas) e chão escuro e úmido no pé das
        /// paredes (une a casa ao terreno). Intensidade sorteada por casa.</summary>
        private static void WeatherVillage(Transform site, Transform houses)
        {
            var mBase = GrimeMat("HwyGrimeBase", 512, 256, (u, v) =>
            {
                // (o material é pré-multiplicado: o alfa entra ~ao quadrado — curva cheia até perto da borda irregular)
                float edge = 0.72f + 0.22f * (PU(u, 0f, 9f, 1f) - 0.5f) * 2f + 0.1f * (PU(u, 0f, 37f, 1f, 7f) - 0.5f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.SmoothStep(0f, 1f, v / Mathf.Max(0.05f, edge))), 0.45f);
                float sp = PU(u, v, 140f, 70f, 3f); a = Mathf.Clamp01(a * (0.6f + 0.55f * PU(u, v, 6f, 3f, 11f)) + (sp > 0.8f && v < edge * 1.15f ? 0.25f : 0f));
                float k = 0.8f + 0.35f * PU(u, v, 20f, 10f, 5f);
                return new Color(0.2f * k, 0.15f * k, 0.1f * k, Mathf.Clamp01(a * 1.05f));
            }, 2990);
            var mStreak = GrimeMat("HwyGrimeStreaksV2", 512, 256, (u, v) =>
            {
                // (2026-12-05) manchas orgânicas de umidade e escorridos irregulares (sem efeito "código de barras" repetido)
                float top = Mathf.SmoothStep(0f, 1f, (v - 0.10f) / 0.90f);
                float broad = PU(u, v, 4f, 2.2f, 1.7f) * 0.65f + PU(u, v, 9f, 4.5f, 6.3f) * 0.35f;
                float drip = PU(u, 0f, 17f, 1f, 2.1f) * 0.55f + PU(u, 0f, 41f, 1f, 8.9f) * 0.45f;
                float reach = 0.18f + 0.72f * Mathf.Clamp01(broad * 1.15f);
                float body = Mathf.Clamp01((v - (1f - reach)) / 0.32f);
                float streaks = Mathf.Clamp01((drip - 0.48f) * 2.2f) * Mathf.Clamp01((v - (1f - reach * 1.1f)) / 0.25f);
                float a = Mathf.Clamp01((body * 0.42f + streaks * 0.58f) * (0.35f + 0.65f * top)) * (0.55f + 0.45f * PU(u, v, 24f, 12f, 3f));
                float k = 0.78f + 0.36f * PU(u, v, 18f, 8f, 4f);
                return new Color(0.14f * k, 0.14f * k, 0.11f * k, a * 0.68f);
            }, 2990);
            // (2026-12-05) reboco caído fotográfico (usa brick_base real no miolo do reboco lascado + normal map)
            Texture2D bPhoto = null; Color[] bpx = null; int bw = 1, bh = 1;
            const string brickPhoto = "Assets/_Project/Materials/Highway/Photo/brick_base.png";
            if (!File.Exists("Assets/_Project/Materials/Highway/HwyPlasterLoss_v2.png") && File.Exists(brickPhoto))
            { bPhoto = new Texture2D(2, 2); bPhoto.LoadImage(File.ReadAllBytes(brickPhoto)); bpx = bPhoto.GetPixels(); bw = bPhoto.width; bh = bPhoto.height; }
            var mLoss = GrimeMat("HwyPlasterLoss_v2", 512, 512, (u, v) =>
            {
                float cx = u - 0.5f, cy = v - 0.5f, r = Mathf.Sqrt(cx * cx + cy * cy);
                float lim = 0.34f + 0.12f * (Mathf.PerlinNoise(u * 5f + 2f, v * 5f) - 0.5f) * 2f + 0.05f * (Mathf.PerlinNoise(u * 19f, v * 19f + 4f) - 0.5f);
                if (r > lim + 0.03f) return new Color(0, 0, 0, 0);
                if (r > lim) return new Color(0.18f, 0.16f, 0.13f, 0.62f);                 // borda do reboco quebrado (sombra)
                Color c;
                if (bpx != null)
                {
                    int sx = Mathf.FloorToInt(Mathf.Repeat(u * 1.2f, 1f) * bw) % bw;
                    int sy = Mathf.FloorToInt(Mathf.Repeat(v * 1.2f, 1f) * bh) % bh;
                    c = bpx[sy * bw + sx] * new Color(0.72f, 0.60f, 0.54f);
                }
                else c = new Color(0.46f, 0.25f, 0.17f);
                return new Color(c.r, c.g, c.b, 1f);
            }, 2991);
            if (bPhoto != null) UnityEngine.Object.DestroyImmediate(bPhoto);
            var brickNrm = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/Highway/Photo/brick_normal.png");
            if (brickNrm != null) { mLoss.SetTexture("_BumpMap", brickNrm); mLoss.SetFloat("_BumpScale", 0.9f); mLoss.EnableKeyword("_NORMALMAP"); EditorUtility.SetDirty(mLoss); }
            var mGround = GrimeMat("HwyGroundGrime", 512, 128, (u, v) =>
            {
                float reach = 0.55f + 0.35f * PU(u, 0f, 7f, 1f, 1f);
                float a = Mathf.Pow(Mathf.Clamp01(1f - Mathf.SmoothStep(0f, 1f, v / reach)), 0.6f) * (0.65f + 0.45f * PU(u, v, 25f, 6f, 8f));
                float k = 0.8f + 0.3f * PU(u, v, 40f, 10f, 3f);
                return new Color(0.15f * k, 0.12f * k, 0.08f * k, Mathf.Clamp01(a) * 0.85f);
            }, 2985);
            var rnd = new System.Random(919); int nH = 0, nLoss = 0;
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            foreach (Transform h in houses)
            {
                var piso = h.Find("Piso"); var walls = h.Find("Paredes"); if (piso == null || walls == null) continue;
                float W = piso.GetComponent<MeshFilter>().sharedMesh.bounds.size.x, D = piso.GetComponent<MeshFilter>().sharedMesh.bounds.size.z;
                var frente = walls.Find("Frente"); float Hh = 2.5f;
                foreach (Transform p in frente) Hh = Mathf.Max(Hh, p.localPosition.y + p.GetComponent<MeshFilter>().sharedMesh.bounds.size.y / 2f);
                // vãos: porta/janelas da frente (pelas peças "Verga"/"Peitoril" da parede) e o vão do meio nas outras
                var frontHoles = new List<(float x, float w, float y0, float y1)>();
                foreach (Transform p in frente)
                {
                    var sz = p.GetComponent<MeshFilter>().sharedMesh.bounds.size;
                    if (p.name == "Verga") frontHoles.Add((p.localPosition.x, sz.x, p.name == "Verga" && frente.Cast<Transform>().Any(q => q.name == "Peitoril" && Mathf.Abs(q.localPosition.x - p.localPosition.x) < 0.01f) ? 1.0f : 0f, Hh - sz.y));
                }
                var midHole = new List<(float x, float w, float y0, float y1)> { (0f, 1.0f, 1.1f, 2.0f) };
                var chapelBack = new List<(float x, float w, float y0, float y1)>();
                var chapelSide = new List<(float x, float w, float y0, float y1)> { (-2.3f, 1.05f, 1.25f, 2.55f), (2.3f, 1.05f, 1.25f, 2.55f) };
                bool isChapel = h.name == "Igrejinha";
                float wallY0 = isChapel ? 0.36f : 0.24f;
                float inten = isChapel ? 0.7f : R(0.65f, 1f);
                bool plaster = false;
                { var fr = frente.GetComponentInChildren<MeshRenderer>(); var mn = fr != null && fr.sharedMaterial != null ? fr.sharedMaterial.name : ""; plaster = mn.Contains("Plaster") || mn.Contains("Whitewash") || mn.Contains("Vila"); if (mn.Contains("Brick")) plaster = false; }
                var g = Group(h, "Desgaste");
                // (lado, origem do centro da face externa, direção ao longo, normal p/ fora, comprimento, vãos)
                var sides = new (Vector3 c, Vector3 u, Vector3 n, float L, List<(float x, float w, float y0, float y1)> holes)[]
                {
                    (new Vector3(0, 0, -D / 2f), Vector3.right, Vector3.back, W, frontHoles),
                    (new Vector3(0, 0, D / 2f), Vector3.left, Vector3.forward, W, isChapel ? chapelBack : midHole),
                    (new Vector3(-W / 2f, 0, 0), Vector3.back, Vector3.left, D, isChapel ? chapelSide : midHole),
                    (new Vector3(W / 2f, 0, 0), Vector3.forward, Vector3.right, D, isChapel ? chapelSide : midHole),
                };
                foreach (var sd in sides)
                {
                    void Band(string nm, Material m, float ya, float yb, float texU)
                    {
                        // intervalos da parede fora dos vãos que cruzam a faixa
                        var cuts = sd.holes.Where(q => q.y1 > ya && q.y0 < yb).Select(q => (a: q.x - q.w / 2f, b: q.x + q.w / 2f)).OrderBy(q => q.a).ToList();
                        var iv = new List<(float a, float b)>(); float x0 = -sd.L / 2f;
                        foreach (var c in cuts) { if (c.a > x0 + 0.05f) iv.Add((x0, c.a)); x0 = Mathf.Max(x0, c.b); }
                        if (sd.L / 2f > x0 + 0.05f) iv.Add((x0, sd.L / 2f));
                        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                        float uo = R(0f, 1f);
                        foreach (var (a, b) in iv)
                        {
                            int bi = v.Count;
                            foreach (var (x, y) in new[] { (a, ya), (b, ya), (b, yb), (a, yb) })
                            { v.Add(sd.c + sd.u * x + Vector3.up * (wallY0 + y) + sd.n * 0.012f); uv.Add(new Vector2((x + sd.L / 2f) / texU + uo, (y - ya) / (yb - ya))); }
                            // face para fora
                            Vector3 nn = Vector3.Cross(v[bi + 1] - v[bi], v[bi + 3] - v[bi]);
                            if (Vector3.Dot(nn, sd.n) > 0) tri.AddRange(new[] { bi, bi + 1, bi + 2, bi, bi + 2, bi + 3 }); else tri.AddRange(new[] { bi, bi + 2, bi + 1, bi, bi + 3, bi + 2 });
                        }
                        if (tri.Count == 0) return;
                        var mesh = new Mesh { name = nm }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                        var go = new GameObject(nm); go.transform.SetParent(g, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = m;
                        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;

                    }
                    Band("RodapeSujo", mBase, 0f, R(0.8f, 1.15f), 3f);
                    Band("Escorridos", mStreak, Hh - R(1.3f, 1.9f), Hh, 3f);
                    // chão escuro/úmido no pé da parede (segue o terreno), um pouco além das quinas
                    {
                        var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                        int n = Mathf.CeilToInt((sd.L + 1.2f) / 0.5f);
                        for (int k = 0; k <= n; k++)
                        {
                            float x = -sd.L / 2f - 0.6f + k * (sd.L + 1.2f) / n;
                            foreach (float o in new[] { 0.03f, 1.25f })
                            {
                                Vector3 lp = sd.c + sd.u * x + sd.n * o; Vector3 wp = h.TransformPoint(lp); wp.y = Ground(wp.x, wp.z) + 0.03f;
                                v.Add(h.InverseTransformPoint(wp)); uv.Add(new Vector2(x / 4f, o < 0.5f ? 0f : 1f));
                            }
                            if (k > 0) { int b0 = v.Count - 4; tri.AddRange(new[] { b0, b0 + 2, b0 + 1, b0 + 1, b0 + 2, b0 + 3 }); }
                        }
                        var mesh = new Mesh { name = "ChaoSujo" }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals();
                        if (mesh.normals.Length > 0 && Vector3.Dot(h.TransformDirection(mesh.normals[0]), Vector3.up) < 0) { var tt = mesh.triangles; for (int q = 0; q < tt.Length; q += 3) { int s2 = tt[q + 1]; tt[q + 1] = tt[q + 2]; tt[q + 2] = s2; } mesh.triangles = tt; mesh.RecalculateNormals(); }
                        mesh.RecalculateBounds();
                        var go = new GameObject("ChaoSujo"); go.transform.SetParent(g, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mGround; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    }
                    // reboco caído (só paredes rebocadas/caiadas), fora dos vãos
                    if (plaster && rnd.NextDouble() < 0.55)
                    {
                        float sz = R(0.45f, 1.1f), x = R(-sd.L / 2f + sz, sd.L / 2f - sz), y = R(0.25f, Hh - sz - 0.3f);
                        if (sd.holes.Any(q => Mathf.Abs(q.x - x) < q.w / 2f + sz / 2f + 0.1f && y + sz > q.y0 && y < q.y1)) continue;
                        var v = new List<Vector3>(); var uv = new List<Vector2>();
                        foreach (var (a, b) in new[] { (-1f, -1f), (1f, -1f), (1f, 1f), (-1f, 1f) })
                        { v.Add(sd.c + sd.u * (x + a * sz / 2f) + Vector3.up * (wallY0 + y + sz / 2f + b * sz * 0.4f) + sd.n * 0.016f); uv.Add(new Vector2(a * 0.5f + 0.5f, b * 0.5f + 0.5f)); }
                        Vector3 nn = Vector3.Cross(v[1] - v[0], v[3] - v[0]);
                        var tri = Vector3.Dot(nn, sd.n) > 0 ? new[] { 0, 1, 2, 0, 2, 3 } : new[] { 0, 2, 1, 0, 3, 2 };
                        var mesh = new Mesh { name = "RebocoCaido" }; mesh.SetVertices(v); mesh.SetUVs(0, uv); mesh.SetTriangles(tri, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
                        var go = new GameObject("RebocoCaido"); go.transform.SetParent(g, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = mLoss; mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        nLoss++;
                    }
                }
                nH++;
            }
            log.AppendLine($"Vila: desgaste em {nH} casas ({nLoss} manchas de reboco caído)");
        }

        // ================================================================ VILA: tempestade e o galão na mão (2026-12-03)
        /// <summary>A TEMPESTADE da vila: o RainController do Ato 4 (partículas que seguem a câmera, relâmpago azulado,
        /// trovões) com os sons GRAVADOS do projeto (RainLoop + RainThunder_01/02 — nada sintetizado). Não chove dentro das
        /// casas, do galpão nem da igrejinha (colunas cobertas). O diretor liga ao chegar na vila.</summary>
        private static TheDelivery.FX.RainController BuildStorm(Transform site, Transform houses)
        {
            var w = new GameObject("Tempestade"); w.transform.SetParent(site, false);
            var rc = w.AddComponent<TheDelivery.FX.RainController>();
            var pgo = new GameObject("Chuva"); pgo.transform.SetParent(w.transform, false);
            var ps = pgo.AddComponent<ParticleSystem>(); ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main; main.loop = true; main.playOnAwake = false; main.duration = 5f; main.startLifetime = 1.9f; main.startSpeed = 0f;
            main.startSize = 0.025f; main.startColor = new Color(0.7f, 0.76f, 0.86f, 0.42f); main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 22000; main.gravityModifier = 0f;
            var em = ps.emission; em.rateOverTime = 0f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(34f, 0.5f, 34f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-3.2f, -1.6f); vel.y = new ParticleSystem.MinMaxCurve(-16f, -13f); vel.z = new ParticleSystem.MinMaxCurve(-0.8f, 0.4f);   // vento de tempestade
            var col = ps.collision; col.enabled = false;
            var pr = pgo.GetComponent<ParticleSystemRenderer>(); pr.renderMode = ParticleSystemRenderMode.Stretch; pr.lengthScale = 1f; pr.velocityScale = 0.06f;
            pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; pr.receiveShadows = false;
            var pm = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat"); if (pm != null) pr.sharedMaterial = pm;
            // som: loop de chuva e trovões gravados, em fontes 2D
            var ag = new GameObject("SomDaChuva"); ag.transform.SetParent(w.transform, false);
            var src = ag.AddComponent<AudioSource>(); src.playOnAwake = false; src.loop = true; src.spatialBlend = 0f;
            var tg = new GameObject("Trovoes"); tg.transform.SetParent(w.transform, false);
            var tsrc = tg.AddComponent<AudioSource>(); tsrc.playOnAwake = false; tsrc.spatialBlend = 0f;
            // relâmpago: direcional azulada que clareia a vila inteira por um instante
            var lg = new GameObject("Relampago"); lg.transform.SetParent(w.transform, false); lg.transform.rotation = Quaternion.Euler(48f, 210f, 0f);
            var lt = lg.AddComponent<Light>(); lt.type = LightType.Directional; lt.color = new Color(0.7f, 0.78f, 1f); lt.intensity = 1.6f; lt.shadows = LightShadows.Soft; lt.enabled = false;
            // colunas cobertas: cada casa, a igrejinha e o galpão (não chove dentro)
            var vols = new List<Bounds>();
            foreach (Transform h in houses)
            {
                var piso = h.Find("Piso"); if (piso == null) continue;
                var b = piso.GetComponent<Collider>() != null ? piso.GetComponent<Collider>().bounds : piso.GetComponent<Renderer>().bounds;
                var v = new Bounds(); v.SetMinMax(new Vector3(b.min.x - 0.3f, b.min.y - 3f, b.min.z - 0.3f), new Vector3(b.max.x + 0.3f, b.max.y + 60f, b.max.z + 0.3f)); vols.Add(v);
            }
            var shed = site.Find("GalpaoDeRedes/Telhado");
            if (shed != null) { var b = shed.GetComponent<Renderer>().bounds; var v = new Bounds(); v.SetMinMax(new Vector3(b.min.x, b.min.y - 6f, b.min.z), new Vector3(b.max.x, b.max.y + 60f, b.max.z)); vols.Add(v); }
            var so = new SerializedObject(rc);
            so.FindProperty("rainParticles").objectReferenceValue = ps;
            so.FindProperty("emitterHeight").floatValue = 16f;
            so.FindProperty("rainRate").floatValue = 9500f;
            so.FindProperty("rainLoopClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/RainLoop.wav");
            var th = so.FindProperty("thunderClips"); th.arraySize = 2;
            for (int i = 0; i < 2; i++) th.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/SoundEffects/RainThunder_0{i + 1}.wav");
            so.FindProperty("clipSource").objectReferenceValue = src; so.FindProperty("thunderSource").objectReferenceValue = tsrc;
            so.FindProperty("rainVolume").floatValue = 0.55f; so.FindProperty("thunderClipVolume").floatValue = 1f;
            var lp = so.FindProperty("lightningLights"); lp.arraySize = 1; lp.GetArrayElementAtIndex(0).objectReferenceValue = lt;
            so.FindProperty("lightningInterval").vector2Value = new Vector2(7f, 16f);
            so.FindProperty("duckOnAudio").boolValue = false;
            so.FindProperty("groundKillY").floatValue = -500f;
            var iv = so.FindProperty("indoorVolumes"); iv.arraySize = vols.Count; for (int i = 0; i < vols.Count; i++) iv.GetArrayElementAtIndex(i).boundsValue = vols[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"Vila: tempestade (RainLoop + 2 trovões gravados, {vols.Count} colunas cobertas)");
            return rc;
        }

        /// <summary>O galão como ITEM (ScriptableObjects/Items/Item_Jerrycan) com o visual NA MÃO: pendurado embaixo à
        /// esquerda (o celular/lanterna fica na direita), de lado, levemente inclinado pelo peso.</summary>
        private static TheDelivery.Items.ItemData JerrycanItem()
        {
            const string pfPath = "Assets/_Project/Prefabs/Highway/HeldJerrycan.prefab", itPath = "Assets/_Project/ScriptableObjects/Items/Item_Jerrycan.asset";
            if (!meshes.TryGetValue("Jerrycan", out var jm)) { log.AppendLine("GALÃO? sem a malha Jerrycan"); return null; }
            if (!AssetDatabase.IsValidFolder("Assets/_Project/Prefabs/Highway")) AssetDatabase.CreateFolder("Assets/_Project/Prefabs", "Highway");
            var root = new GameObject("HeldJerrycan");
            var vis = new GameObject("Galao"); vis.transform.SetParent(root.transform, false);
            vis.transform.localPosition = new Vector3(-0.58f, -0.2f, 0.02f); vis.transform.localScale = Vector3.one * 0.85f; vis.transform.localRotation = Quaternion.Euler(4f, 70f, -10f);   // embaixo à esquerda, à vista (a âncora fica a (0,18; -0,25; 0,8) da câmera)
            vis.AddComponent<MeshFilter>().sharedMesh = jm; var mr = vis.AddComponent<MeshRenderer>(); mr.sharedMaterial = mats["Jerrycan"];
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            var pf = PrefabUtility.SaveAsPrefabAsset(root, pfPath); UnityEngine.Object.DestroyImmediate(root);
            var it = AssetDatabase.LoadAssetAtPath<TheDelivery.Items.ItemData>(itPath);
            if (it == null) { it = ScriptableObject.CreateInstance<TheDelivery.Items.ItemData>(); AssetDatabase.CreateAsset(it, itPath); }
            var so = new SerializedObject(it);
            so.FindProperty("displayName").stringValue = "Galão de gasolina";
            so.FindProperty("description").stringValue = "Cheio. Pesado. Para o carro na ponte.";
            so.FindProperty("heldPrefab").objectReferenceValue = pf;
            so.ApplyModifiedPropertiesWithoutUndo(); AssetDatabase.SaveAssets();
            return it;
        }

        private static AntagonistAI CopyLenin(Transform site, Scene scene, List<Transform> patrol)
        {
            const string escapePath = "Assets/Scenes/Escape.unity";
            var esc = SceneManager.GetSceneByPath(escapePath);
            bool opened = false;
            if (!(esc.IsValid() && esc.isLoaded)) { esc = EditorSceneManager.OpenScene(escapePath, OpenSceneMode.Additive); opened = true; }
            AntagonistAI copy = null;
            try
            {
                var src = esc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<AntagonistAI>(true)).FirstOrDefault();
                if (src == null) { log.AppendLine("Lenin: não achei o AntagonistAI na Escape!"); return null; }
                var go = UnityEngine.Object.Instantiate(src.gameObject);
                go.name = "Lenin";
                SceneManager.MoveGameObjectToScene(go, scene);
                go.transform.SetParent(site, true);
                go.transform.position = patrol[0].position;
                copy = go.GetComponent<AntagonistAI>();
                var pb = go.GetComponent<PatrolBehavior>();
                if (pb != null) { var so = new SerializedObject(pb); var p = so.FindProperty("patrolPoints"); p.arraySize = patrol.Count; for (int i = 0; i < patrol.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = patrol[i]; so.ApplyModifiedPropertiesWithoutUndo(); }
                // referências da cena antiga caem para o fallback por tag/busca
                foreach (var c in go.GetComponentsInChildren<MonoBehaviour>(true))
                {
                    var so = new SerializedObject(c); var it = so.GetIterator(); bool changed = false;
                    while (it.NextVisible(true))
                        if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Component comp && comp != null && comp.gameObject.scene == esc)
                        { it.objectReferenceValue = null; changed = true; }
                        else if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is GameObject gobj && gobj != null && gobj.scene == esc)
                        { it.objectReferenceValue = null; changed = true; }
                    if (changed) so.ApplyModifiedPropertiesWithoutUndo();
                }
                go.SetActive(true);
                // (2026-12-05) Motosserra na mão direita do Lenin no Ato 6 (Beat Vila) + áudio 3D (ElevenLabs)
                if (meshes.TryGetValue("Chainsaw", out var sawMesh))
                {
                    var sawRoot = new GameObject("LeninChainsaw").transform;
                    sawRoot.SetParent(go.transform, false);
                    var anim = go.GetComponentInChildren<Animator>(true);
                    Transform rHand = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightHand) : null;
                    Transform rPalm = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.RightMiddleProximal) : null;
                    if (rHand != null)
                    {
                        Vector3 gripPt = rPalm != null ? Vector3.Lerp(rHand.position, rPalm.position, 0.6f) : rHand.position;
                        sawRoot.position = gripPt + go.transform.right * 0.01f - go.transform.up * 0.03f + go.transform.forward * 0.04f;
                    }
                    else
                        sawRoot.localPosition = new Vector3(0.32f, 0.88f, 0.10f);
                    sawRoot.localRotation = Quaternion.Euler(26f, -8f, 4f);
                    var sawVis = new GameObject("ChainsawMesh").transform;
                    sawVis.SetParent(sawRoot, false);
                    sawVis.localScale = Vector3.one * 0.86f;
                    sawVis.gameObject.AddComponent<MeshFilter>().sharedMesh = sawMesh;
                    var mr = sawVis.gameObject.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mats["Chainsaw"];
                    mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                    sawVis.gameObject.layer = go.layer;
                    var cs = go.AddComponent<Act6LeninChainsaw>();
                    var cso = new SerializedObject(cs);
                    cso.FindProperty("ai").objectReferenceValue = copy;
                    cso.FindProperty("animator").objectReferenceValue = anim;
                    cso.FindProperty("chainsawRoot").objectReferenceValue = sawRoot;
                    cso.FindProperty("vibrationTarget").objectReferenceValue = sawVis;
                    var idleClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/LeninChainsawIdle.wav");
                    var revClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/LeninChainsawRev.wav");
                    var burstClip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/LeninChainsawBurst.wav");
                    cso.FindProperty("idleLoop").objectReferenceValue = idleClip;
                    cso.FindProperty("revLoop").objectReferenceValue = revClip;
                    cso.FindProperty("revBurst").objectReferenceValue = burstClip;
                    cso.ApplyModifiedPropertiesWithoutUndo();
                    var kcs = go.GetComponent<KillerCaptureShot>();
                    if (kcs != null && revClip != null) kcs.attackLoop = revClip;
                    log.AppendLine($"Lenin: motosserra acoplada (áudio ElevenLabs: idle={(idleClip != null ? "ok" : "pendente")}, rev={(revClip != null ? "ok" : "pendente")}, burst={(burstClip != null ? "ok" : "pendente")}).");
                }
                else log.AppendLine("Lenin: FALTA malha Chainsaw.fbx!");
                // (2026-12-06) Saco de estopa fotorrealista estilo Dr. Salvador (RE4) EXCLUSIVO para o Lenin do Beat Vila (Ato 6)
                DrSalvadorSackBuilder.Attach(go, log);
                log.AppendLine($"Lenin copiado de {src.name} ({go.GetComponentsInChildren<Component>(true).Length} componentes).");
            }
            finally { if (opened) EditorSceneManager.CloseScene(esc, true); }
            return copy;
        }

        /// <summary>(2026-12-06) Acopla o saco de estopa estilo Dr. Salvador (RE4) na cabeça do Lenin do Beat Vila:
        /// capuz de estopa enrugada com pregas na gola, topo caído assimétrico, dois furos de olhos rasgados e escuros
        /// e corda grossa de sisal com nó lateral e pontas penduradas. Só existe nesta cópia do Ato 6 (Beat Vila).</summary>
        private static void AttachDrSalvadorSack(GameObject leninGo)
        {
            var anim = leninGo.GetComponentInChildren<Animator>(true);
            Transform headBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            var sackRoot = new GameObject("LeninBurlapSack").transform;
            sackRoot.SetParent(leninGo.transform, false);
            sackRoot.gameObject.layer = leninGo.layer;

            var sackMat = BuildLeninSackMaterial();
            var ropeMat = EnsureVillageMat("Assets/_Project/Materials/Highway/HwyVillageRope.mat");
            var eyeVoidMat = Plain("HwyLeninSackEyeVoid", new Color(0.008f, 0.006f, 0.006f), 0.0f);
            eyeVoidMat.SetFloat("_Cull", 0f); EditorUtility.SetDirty(eyeVoidMat);

            var hoodMesh = BuildDrSalvadorHoodMesh();
            var eyesMesh = BuildDrSalvadorEyesMesh();
            var ropeMesh = BuildDrSalvadorRopeMesh();

            GameObject Sub(string nm, Mesh mesh, Material mat)
            {
                var o = new GameObject(nm); o.transform.SetParent(sackRoot, false);
                o.layer = leninGo.layer;
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = o.AddComponent<MeshRenderer>(); mr.sharedMaterial = mat;
                mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                return o;
            }
            Sub("SacoEstopa", hoodMesh, sackMat);
            Sub("FurosOlhos", eyesMesh, eyeVoidMat);
            Sub("CordaPescoco", ropeMesh, ropeMat);

            Quaternion boneToSackRot = headBone != null
                ? Quaternion.Inverse(headBone.rotation) * leninGo.transform.rotation
                : Quaternion.identity;
            Vector3 headOff = new Vector3(0f, -0.026f, 0.010f);

            if (headBone != null)
            {
                Quaternion rot = headBone.rotation * boneToSackRot;
                sackRoot.SetPositionAndRotation(headBone.position + rot * headOff, rot);
            }
            else
            {
                sackRoot.localPosition = new Vector3(0f, 1.56f, 0.02f);
                sackRoot.localRotation = Quaternion.identity;
            }

            var comp = leninGo.AddComponent<Act6LeninHeadSack>();
            var so = new SerializedObject(comp);
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("sackRoot").objectReferenceValue = sackRoot;
            so.FindProperty("boneToSackRot").quaternionValue = boneToSackRot;
            so.FindProperty("headLocalOffset").vector3Value = headOff;
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"Lenin: saco de estopa Dr. Salvador acoplado ao osso Head={(headBone != null ? headBone.name : "fallback")}.");
        }

        private static Material BuildLeninSackMaterial()
        {
            const string srcBase = "Assets/_Project/Materials/Highway/HwyVillageBurlapTex_base.png";
            const string srcNrm = "Assets/_Project/Materials/Highway/HwyVillageBurlapTex_normal.png";
            const string texPath = "Assets/_Project/Materials/Highway/HwyLeninSack_v2_base.png";
            const string matPath = "Assets/_Project/Materials/Highway/HwyLeninSack.mat";
            if (!File.Exists(texPath))
            {
                const int S = 512;
                var t = new Texture2D(S, S, TextureFormat.RGBA32, false);
                var px = new Color32[S * S];
                Texture2D src = null; Color[] spx = null; int sw = 1, sh = 1;
                if (File.Exists(srcBase)) { src = new Texture2D(2, 2); src.LoadImage(File.ReadAllBytes(srcBase)); spx = src.GetPixels(); sw = src.width; sh = src.height; }
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)(S - 1), v = y / (float)(S - 1);
                        Color baseCol;
                        if (spx != null)
                        {
                            int sx = Mathf.FloorToInt(Mathf.Repeat(u * 5f, 1f) * sw) % sw;
                            int sy = Mathf.FloorToInt(Mathf.Repeat(v * 4f, 1f) * sh) % sh;
                            baseCol = spx[sy * sw + sx];
                        }
                        else baseCol = new Color(0.62f, 0.52f, 0.36f);

                        // Estopa envelhecida clara/ocre suado para contrastar bem os furos negros dos olhos no escuro
                        Color c = new Color(baseCol.r * 0.98f, baseCol.g * 0.90f, baseCol.b * 0.74f, 1f);
                        float n1 = Mathf.PerlinNoise(u * 9f + 1.3f, v * 9f + 4.7f);
                        float n2 = Mathf.PerlinNoise(u * 26f + 7.1f, v * 26f + 2.9f);

                        // Sombras escuras nas pregas apertadas pela corda no pescoço (v ≈ 0.14..0.28)
                        float neckBand = Mathf.Exp(-Mathf.Pow((v - 0.21f) / 0.085f, 2f));
                        float pleats = 0.5f + 0.5f * Mathf.Sin(u * Mathf.PI * 22f);
                        c *= 1f - neckBand * (0.24f + 0.20f * pleats);

                        // Costuras laterais do saco (u ≈ 0.25 e 0.75)
                        float seam = Mathf.Exp(-Mathf.Pow((Mathf.Abs(u - 0.25f)) / 0.011f, 2f))
                                   + Mathf.Exp(-Mathf.Pow((Mathf.Abs(u - 0.75f)) / 0.011f, 2f));
                        c *= 1f - Mathf.Clamp01(seam) * 0.42f;

                        // Dois furos rasgados assimétricos pintados com centro negro fundo + borda desfiada escura (u ≈ 0.435 e 0.565, v ≈ 0.53)
                        float jagL = 0.85f + 0.30f * n2;
                        float jagR = 0.85f + 0.30f * Mathf.PerlinNoise(u * 31f + 2f, v * 31f + 9f);
                        float eL = Mathf.Sqrt(Mathf.Pow((u - 0.438f) / (0.044f * jagL), 2f) + Mathf.Pow((v - 0.535f) / (0.036f * jagL), 2f));
                        float eR = Mathf.Sqrt(Mathf.Pow((u - 0.562f) / (0.040f * jagR), 2f) + Mathf.Pow((v - 0.525f) / (0.033f * jagR), 2f));
                        float eMin = Mathf.Min(eL, eR);
                        if (eMin < 0.78f)
                            c = new Color(0.012f, 0.010f, 0.010f, 1f);
                        else if (eMin < 1.35f)
                            c *= Mathf.Lerp(0.18f, 1f, Mathf.SmoothStep(0.78f, 1.35f, eMin));

                        // Manchas sutis de sangue antigo seco e fuligem na região da boca/queixo e barra inferior
                        float frontDist = Mathf.Abs(u - 0.50f);
                        float grime = Mathf.Clamp01((1f - frontDist / 0.22f) * Mathf.Exp(-Mathf.Pow((v - 0.33f) / 0.12f, 2f)) * (0.55f + 0.9f * n1));
                        float hemBlood = Mathf.Clamp01((1f - v / 0.14f) * (0.4f + 0.9f * n2));
                        float stain = Mathf.Clamp01(grime * 0.65f + hemBlood * 0.42f) * Mathf.SmoothStep(0.38f, 0.78f, n1 * 0.6f + n2 * 0.4f);
                        c = Color.Lerp(c, new Color(0.20f, 0.06f, 0.045f, 1f), stain * 0.72f);

                        // Sujeira leve no topo dobrado
                        float topDirt = Mathf.SmoothStep(0.78f, 1.0f, v) * (0.14f + 0.18f * n1);
                        c *= 1f - topDirt;

                        px[y * S + x] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
                    }
                if (src != null) UnityEngine.Object.DestroyImmediate(src);
                t.SetPixels32(px); t.Apply(); File.WriteAllBytes(texPath, t.EncodeToPNG()); UnityEngine.Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(texPath);
                if (AssetImporter.GetAtPath(texPath) is TextureImporter ti) { ti.anisoLevel = 8; ti.SaveAndReimport(); }
            }
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(texPath));
            m.SetColor("_BaseColor", Color.white);
            var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>(srcNrm);
            if (nrm != null) { m.SetTexture("_BumpMap", nrm); m.SetTextureScale("_BumpMap", new Vector2(5f, 4f)); m.SetFloat("_BumpScale", 0.72f); m.EnableKeyword("_NORMALMAP"); }
            m.SetFloat("_Smoothness", 0.05f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Cull", 0f); m.doubleSidedGI = true;
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        /// <summary>Malha de alta definição (48×36) do saco de estopa Dr. Salvador: gola franzida caindo sobre o casaco,
        /// cintura apertada pela corda com 11 pregas verticais, volume folgado cobrindo toda a cabeça/nariz/orelhas,
        /// órbitas fundas para os furos dos olhos e topo dobrado assimétrico tombando para trás-direita.</summary>
        private static Mesh BuildDrSalvadorHoodMesh()
        {
            string path = $"{MeshDir}/LeninBurlapSack.asset";
            AssetDatabase.DeleteAsset(path);
            const int U = 48, V = 36;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            for (int iv = 0; iv <= V; iv++)
            {
                float v = iv / (float)V; // 0 = barra sobre a gola, 0.21 = corda no pescoço, 0.53 = olhos, 1.0 = crista dobrada do saco
                float y;
                float rx, rz;
                float offX = 0f, offZ = 0.012f;

                if (v < 0.21f)
                {
                    float t = v / 0.21f; // 0 na barra solta -> 1 apertado na corda
                    y = Mathf.Lerp(-0.125f, -0.022f, t);
                    float flare = Mathf.Pow(1f - t, 1.25f);
                    rx = 0.096f + flare * 0.072f;
                    rz = 0.106f + flare * 0.076f;
                }
                else if (v < 0.78f)
                {
                    float t = (v - 0.21f) / 0.57f; // pescoço -> topo do crânio
                    y = Mathf.Lerp(-0.022f, 0.245f, t);
                    float dome = Mathf.Sin(Mathf.Clamp01(t * 1.12f) * Mathf.PI * 0.78f);
                    rx = Mathf.Lerp(0.094f, 0.140f, dome);
                    rz = Mathf.Lerp(0.102f, 0.160f, dome);
                    // folga natural irregular de pano de saco na mandíbula/bochechas
                    rx += 0.008f * Mathf.Sin(t * Mathf.PI);
                    offZ = Mathf.Lerp(0.008f, 0.016f, Mathf.Sin(t * Mathf.PI));
                }
                else
                {
                    // topo dobrado clássico de saco de batata (achata em Z formando crista/orelhinhas de saco tombando para trás-direita!)
                    float t = (v - 0.78f) / 0.22f;
                    float arch = Mathf.Sin(t * Mathf.PI * 0.85f);
                    y = 0.245f + t * 0.092f - t * t * 0.024f;
                    rx = Mathf.Lerp(0.132f, 0.075f, t * t) + arch * 0.018f; // mantém largura de saco dobrado ("orelhas" suaves nas laterais)
                    rz = Mathf.Lerp(0.148f, 0.004f, Mathf.Pow(t, 0.92f));   // fecha na costura superior do saco!
                    offX = t * t * 0.032f;                                   // tomba levemente para a direita
                    offZ = 0.012f - t * t * 0.044f;                          // tomba para trás (silhueta Dr. Salvador!)
                }

                for (int iu = 0; iu <= U; iu++)
                {
                    float u = iu / (float)U;
                    // u = 0.5 é exatamente a FRENTE (+Z), u = 0 / 1 é a NUCA (-Z)
                    float ang = (u - 0.5f) * Mathf.PI * 2f;
                    float sx = Mathf.Sin(ang);
                    float cz = Mathf.Cos(ang);

                    // 11 pregas verticais franzidas saindo da corda do pescoço
                    float neckWeight = Mathf.Exp(-Mathf.Pow((v - 0.21f) / 0.15f, 2f));
                    float pleat = Mathf.Sin(ang * 11f + 0.6f) * 0.009f * neckWeight;

                    // rugas orgânicas do tecido grosso de estopa
                    float wrinkle = (Mathf.PerlinNoise(u * 7.5f + 2.1f, v * 6.5f + 5.3f) - 0.5f) * 0.018f
                                  + (Mathf.PerlinNoise(u * 17f + 8.4f, v * 15f + 1.2f) - 0.5f) * 0.007f;
                    wrinkle *= (1f - Mathf.SmoothStep(0.88f, 1.0f, v));

                    // barra inferior levemente irregular/desfiada
                    float hemWave = (1f - Mathf.SmoothStep(0f, 0.15f, v)) * (Mathf.PerlinNoise(u * 9f, 3.3f) - 0.5f) * 0.022f;

                    // recuo suave nas órbitas dos dois furos dos olhos (frente u ≈ 0.435 e 0.565, v ≈ 0.53)
                    float eL = Mathf.Sqrt(Mathf.Pow((u - 0.435f) / 0.042f, 2f) + Mathf.Pow((v - 0.535f) / 0.036f, 2f));
                    float eR = Mathf.Sqrt(Mathf.Pow((u - 0.565f) / 0.038f, 2f) + Mathf.Pow((v - 0.525f) / 0.034f, 2f));
                    float indent = (eL < 1f ? (1f - eL * eL) * 0.015f : 0f) + (eR < 1f ? (1f - eR * eR) * 0.015f : 0f);

                    float rModX = Mathf.Max(0.003f, rx + pleat + wrinkle - indent * 0.3f);
                    float rModZ = Mathf.Max(0.003f, rz + pleat + wrinkle - indent);

                    // crista levemente ondulada nas "orelhas" do topo do saco
                    float earLift = Mathf.SmoothStep(0.76f, 1.0f, v) * Mathf.Abs(sx) * 0.018f;
                    verts.Add(new Vector3(sx * rModX + offX, y + hemWave + earLift, cz * rModZ + offZ));
                    uvs.Add(new Vector2(u, v));
                }
            }
            int stride = U + 1;
            for (int iv = 0; iv < V; iv++)
                for (int iu = 0; iu < U; iu++)
                {
                    int a = iv * stride + iu, b = a + 1, c = a + stride, d = c + 1;
                    // triângulos orientados para fora (normal apontando para fora do saco!)
                    tris.AddRange(new[] { a, b, c, b, d, c });
                }
            var m = new Mesh { name = "LeninBurlapSack" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Dois furos rasgados assimétricos e fundos (olhos vazios negros) assentados exatamente na frente do saco.</summary>
        private static Mesh BuildDrSalvadorEyesMesh()
        {
            string path = $"{MeshDir}/LeninSackEyes.asset";
            AssetDatabase.DeleteAsset(path);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            void AddEye(Vector3 center, float rw, float rh, float tiltDeg, float yawDeg, int seed)
            {
                int baseIdx = verts.Count;
                const int N = 18;
                Quaternion rot = Quaternion.Euler(0f, yawDeg, tiltDeg);
                verts.Add(center + rot * new Vector3(0f, 0f, -0.005f));
                uvs.Add(new Vector2(0.5f, 0.5f));
                for (int i = 0; i < N; i++)
                {
                    float a = i / (float)N * Mathf.PI * 2f;
                    float jag = 0.84f + 0.30f * Mathf.PerlinNoise(Mathf.Cos(a) * 2.4f + seed, Mathf.Sin(a) * 2.4f + seed * 1.7f);
                    float x = Mathf.Cos(a) * rw * jag;
                    float y = Mathf.Sin(a) * rh * jag;
                    verts.Add(center + rot * new Vector3(x, y, 0.002f));
                    uvs.Add(new Vector2(0.5f + Mathf.Cos(a) * 0.5f, 0.5f + Mathf.Sin(a) * 0.5f));
                }
                for (int i = 0; i < N; i++)
                {
                    int next = (i + 1) % N;
                    tris.AddRange(new[] { baseIdx, baseIdx + 1 + i, baseIdx + 1 + next });
                }
            }
            // olho esquerdo (maior e rasgado torto) e direito (menor e ligeiramente mais baixo) — projetados 2 mm à frente do recuo das órbitas!
            AddEye(new Vector3(-0.050f, 0.130f, 0.163f), 0.026f, 0.017f, 7f, -20f, 11);
            AddEye(new Vector3(0.048f, 0.125f, 0.164f), 0.022f, 0.015f, -9f, 20f, 29);

            var m = new Mesh { name = "LeninSackEyes" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        /// <summary>Corda grossa de sisal (3 voltas apertadas no pescoço + nó lateral + 2 pontas penduradas no peito).</summary>
        private static Mesh BuildDrSalvadorRopeMesh()
        {
            string path = $"{MeshDir}/LeninSackRope.asset";
            AssetDatabase.DeleteAsset(path);
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
            void AddTube(List<Vector3> spine, float radius, int segs, bool closed)
            {
                int baseV = verts.Count;
                int count = spine.Count;
                for (int i = 0; i < count; i++)
                {
                    Vector3 prev = spine[closed ? (i - 1 + count) % count : Mathf.Max(0, i - 1)];
                    Vector3 next = spine[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)];
                    Vector3 tan = (next - prev).normalized;
                    if (tan.sqrMagnitude < 0.0001f) tan = Vector3.up;
                    Vector3 nrm = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    Vector3 bin = Vector3.Cross(tan, nrm).normalized;
                    float uVal = i / (float)Mathf.Max(1, count - 1);
                    for (int s = 0; s <= segs; s++)
                    {
                        float a = s / (float)segs * Mathf.PI * 2f;
                        float r = radius * (0.92f + 0.14f * Mathf.Sin(a * 3f + i * 0.9f));
                        Vector3 p = spine[i] + (nrm * Mathf.Cos(a) + bin * Mathf.Sin(a)) * r;
                        verts.Add(p); uvs.Add(new Vector2(uVal * 4f, s / (float)segs));
                    }
                }
                int stride = segs + 1;
                int rings = closed ? count : count - 1;
                for (int i = 0; i < rings; i++)
                {
                    int i0 = i, i1 = (i + 1) % count;
                    for (int s = 0; s < segs; s++)
                    {
                        int a = baseV + i0 * stride + s, b = a + 1;
                        int c = baseV + i1 * stride + s, d = c + 1;
                        tris.AddRange(new[] { a, b, c, b, d, c });
                    }
                }
            }
            // 3 voltas de corda grossa cinchando a base do saco no pescoço
            for (int coil = 0; coil < 3; coil++)
            {
                var ring = new List<Vector3>();
                float yc = -0.036f + coil * 0.013f;
                for (int k = 0; k < 32; k++)
                {
                    float a = k / 32f * Mathf.PI * 2f;
                    float wobble = Mathf.Sin(a * 3f + coil * 1.4f) * 0.004f;
                    float rx = 0.097f + coil * 0.002f;
                    float rz = 0.106f + coil * 0.002f;
                    ring.Add(new Vector3(Mathf.Sin(a) * rx, yc + wobble, Mathf.Cos(a) * rz + 0.012f));
                }
                AddTube(ring, 0.0105f, 8, true);
            }
            // nó lateral volumoso na frente-esquerda do pescoço
            var knot = new List<Vector3>();
            Vector3 kc = new Vector3(-0.078f, -0.022f, 0.078f);
            for (int k = 0; k < 14; k++)
            {
                float a = k / 14f * Mathf.PI * 2f;
                knot.Add(kc + new Vector3(Mathf.Cos(a) * 0.016f, Mathf.Sin(a) * 0.018f, Mathf.Sin(a * 2f) * 0.010f));
            }
            AddTube(knot, 0.013f, 8, true);
            // 2 pontas de corda soltas caindo sobre a gola de estopa
            AddTube(new List<Vector3> { kc, kc + new Vector3(-0.015f, -0.035f, 0.022f), kc + new Vector3(-0.028f, -0.082f, 0.032f), kc + new Vector3(-0.022f, -0.128f, 0.028f) }, 0.009f, 7, false);
            AddTube(new List<Vector3> { kc, kc + new Vector3(0.018f, -0.038f, 0.026f), kc + new Vector3(0.034f, -0.095f, 0.036f), kc + new Vector3(0.042f, -0.155f, 0.030f) }, 0.0085f, 7, false);

            var m = new Mesh { name = "LeninSackRope" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ================================================================ ESTAÇÃO
        private sealed class StationRefs
        {
            public Act6Usable mugUse, noteUse; public Transform entry, signal, boothPoint, genPoint; public GameObject note, city; public Act6TowerClimb climb;
        }

        private static StationRefs BuildStation(Transform site)
        {
            var r = new StationRefs();
            const float R = 20f;
            // alambrado (quadrado 40 × 40), portão na frente (-Z) e portão de serviço nos fundos (+Z)
            var fence = Group(site, "Alambrado");
            void Side(Vector3 a, Vector3 b, float gapAt)
            {
                Vector3 d = b - a; float len = d.magnitude; int n = Mathf.RoundToInt(len / 3f);
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg - 90f;
                for (int i = 0; i < n; i++)
                {
                    float f = (i + 0.5f) / n; if (gapAt >= 0f && Mathf.Abs(f - gapAt) < 0.6f / n) continue;
                    Vector3 p = Vector3.Lerp(a, b, f);
                    var pnl = Piece(fence, "FencePanel", site.InverseTransformPoint(G(site, p.x, p.z)), yaw);
                    Piece(fence, "BarbedWire3m", site.InverseTransformPoint(G(site, p.x, p.z)), yaw, false);
                    pnl.GetComponent<BoxCollider>().size = new Vector3(3f, 2.4f, 0.12f);
                    pnl.GetComponent<BoxCollider>().center = new Vector3(0, 1.2f, 0);
                }
            }
            Side(new Vector3(-R, 0, -R), new Vector3(R, 0, -R), 0.5f); Side(new Vector3(-R, 0, R), new Vector3(R, 0, R), 0.5f);
            Side(new Vector3(-R, 0, -R), new Vector3(-R, 0, R), -1f); Side(new Vector3(R, 0, -R), new Vector3(R, 0, R), -1f);
            Transform GateAt(string name, float z, out GameObject panel)
            {
                var hinge = Group(site, name); hinge.position = G(site, -1.5f, z); hinge.rotation = site.rotation;
                panel = Piece(hinge, "FenceGate", new Vector3(0.75f, 0, 0), 0f, true, name + "_Folha");
                panel.GetComponent<BoxCollider>().size = new Vector3(1.5f, 2.1f, 0.12f); panel.GetComponent<BoxCollider>().center = new Vector3(0, 1.05f, 0);
                var p2 = Piece(hinge, "FenceGate", new Vector3(2.25f, 0, 0), 0f, true, "FenceGateFixa");
                p2.GetComponent<BoxCollider>().size = new Vector3(1.5f, 2.1f, 0.12f); p2.GetComponent<BoxCollider>().center = new Vector3(0, 1.05f, 0);
                return hinge;
            }
            // portão da frente ARROMBADO: aberto para fora, cadeado cortado no chão + balizadores industriais nos batentes
            var gFront = GateAt("PortaoFrente", -R, out var gPanel);
            gFront.localRotation = gFront.localRotation * Quaternion.Euler(0, 150f, 0);
            var lockOnGround = Piece(site, "Padlock", Vector3.zero, 0f, false); lockOnGround.transform.position = G(site, -0.6f, -R - 0.8f, 0.02f);
            lockOnGround.transform.rotation = site.rotation * Quaternion.Euler(90f, 30f, 0);
            foreach (float bx in new[] { -2.1f, 2.1f })
            {
                Vector3 bp = site.InverseTransformPoint(G(site, bx, -R - 0.55f));
                Part(site, "BalizadorPortao", bp + Vector3.up * 0.45f, new Vector3(0.14f, 0.90f, 0.14f), "HazardYellow");
                Part(site, "FaixaBalizador", bp + Vector3.up * 0.72f, new Vector3(0.15f, 0.14f, 0.15f), "SteelDark", 0f, false);
            }
            GateAt("PortaoServico", R, out _);
            // a torre; escada marinheiro com gaiola até a plataforma dos 20 m
            var towerPos = site.InverseTransformPoint(G(site, 8f, 6f));
            Piece(site, "LatticeTower", towerPos, 45f, false, "Torre");

            r.signal = Group(site, "SinalDaTorre"); r.signal.position = G(site, 4f, 0f, 0.1f);
            r.climb = BuildTowerClimb(site, towerPos);
            // casa de equipamentos MFC-01: 3 racks com micro-LEDs de nobreak, esteira interna, console + caneca fria,
            // cadeira empurrada, quadro de avisos, caixa de ferramentas e arandela externa falhando (bateria morrendo)
            var eh = House(site, "CasaDeEquipamentos", -8f, 4f, 0f, new HouseSpec { w = 6f, d = 5f, h = 3.0f, wall = "Concrete", roof = "Concrete", floor = "Concrete", gable = false, open = true, glass = true, winX = new[] { 1.8f }, condo = true, steelDoor = true, flatRoof = true, shell = "Shelter_6x5" }, out _);
            var console = Piece(eh, "RadioConsole", new Vector3(0.85f, 0.24f, 1.92f), 180f);
            var mug = Piece(console.transform, "CoffeeMug", new Vector3(0.2f, 0.78f, 0.25f), 30f, false);
            r.mugUse = Usable(mug, "Caneca", new Vector3(0.2f, 0.2f, 0.2f), new Vector3(0, 0.05f, 0));
            Piece(eh, "GuardChair", new Vector3(0.75f, 0.24f, 0.95f), 34f, true);
            // fileira de 3 racks de telecom com micro-LEDs sutis + esteira interna no teto
            foreach (var (rx, rz, ry) in new[] { (-2.25f, 1.82f, 180f), (-1.45f, 1.82f, 180f), (-2.25f, 0.35f, 90f) })
            {
                var rk = Piece(eh, "EquipmentRack", new Vector3(rx, 0.24f, rz), ry);
                Part(rk.transform, "LedStatusA", new Vector3(-0.18f, 1.62f, -0.32f), new Vector3(0.03f, 0.025f, 0.015f), "LedGreen", 0f, false);
                Part(rk.transform, "LedStatusB", new Vector3(-0.10f, 1.35f, -0.32f), new Vector3(0.03f, 0.025f, 0.015f), rx < -2f && rz < 1f ? "LedAmber" : "LedGreen", 0f, false);
            }
            Part(eh, "EsteiraInternaA", new Vector3(-0.3f, 2.75f, 1.55f), new Vector3(4.8f, 0.08f, 0.32f), "SteelDark", 0f, false);
            Part(eh, "EsteiraInternaB", new Vector3(1.5f, 2.75f, 1.2f), new Vector3(2.6f, 0.08f, 0.28f), "SteelDark", 0f, false);
            Piece(eh, "NoticeBoard", new Vector3(2.86f, 1.55f, -1.45f), -90f, false);
            Piece(eh, "ToolBox", new Vector3(-1.45f, 0.24f, -1.75f), 22f, false);
            PrefabProp("Prefabs/Junk/CardboardBox.prefab", eh, new Vector3(2.25f, 0.24f, -1.55f), 14f, 0.95f, false);
            PrefabProp("Prefabs/Junk/TornPage.prefab", eh, new Vector3(0.1f, 0.25f, -0.4f), 65f, 1f, false);
            // luz fria de standby muito fraca dentro do shelter (vaza de leve pela porta aberta e pela grade da janela)
            PointLight(eh, "LuzStandbyShelter", new Vector3(-0.9f, 2.35f, 0.8f), new Color(0.55f, 0.88f, 0.72f), 0.34f, 4.8f, false);
            // detalhes no teto do shelter + escada encostada na lateral oeste
            Part(eh, "CaixaTeto", new Vector3(-1.4f, 3.65f, 0.8f), new Vector3(0.75f, 0.45f, 0.65f), "SteelDark", 0f, false);
            Piece(eh, "Ladder", new Vector3(-2.62f, 0.24f, -1.60f), 90f, false);
            // baia do gerador (onde o galão deveria estar) com o BILHETE preso + cobertura metálica de proteção
            var genGo = Piece(site, "GenSet", site.InverseTransformPoint(G(site, -8f, -6f)), 90f, true);
            var note = Piece(genGo.transform, "StationNote", new Vector3(0f, 0.75f, -0.62f), 180f, false);
            r.note = note; r.noteUse = Usable(note, "Ler o bilhete", new Vector3(0.4f, 0.4f, 0.3f), Vector3.zero, true);
            r.genPoint = Group(site, "PontoGerador"); r.genPoint.position = G(site, -7.2f, -6.2f, 0.2f);
            // marca real de óleo onde o galão ficava (substitui o quadrado marrom antigo)
            Piece(site, "OilStain", site.InverseTransformPoint(G(site, -6.5f, -6.4f, 0.045f)), 28f, false, "ManchaDoGalao");
            // postes de refletor (2 no pátio, ambos apagados) e GUARITA DO SEU AMARO mobiliada por dentro
            Piece(site, "FloodPole", site.InverseTransformPoint(G(site, 2f, -10f)), 0f, true, "Refletor");
            Piece(site, "FloodPole", site.InverseTransformPoint(G(site, -14.5f, 12.5f)), 145f, true, "RefletorFundo");
            var booth = House(site, "GuaritaEstacao", 9f, -14.5f, 180f, new HouseSpec { w = 2.6f, d = 2.4f, h = 2.5f, wall = "Whitewash", roof = "Concrete", floor = "Concrete", gable = false, open = true, glass = true, doorX = -0.45f, winX = new float[0], condo = true, steelDoor = true, flatRoof = true, shell = "Shelter_Booth" }, out _);
            Part(booth, "DegrauGuarita", new Vector3(-0.45f, 0.08f, -1.42f), new Vector3(1.15f, 0.16f, 0.48f), "Concrete");
            var bDesk = Piece(booth, "GuardDesk2", new Vector3(0.45f, 0.24f, 0.55f), 180f, true);
            Piece(bDesk.transform, "LogBook", new Vector3(-0.22f, 0.76f, 0.05f), 14f, false);
            Piece(bDesk.transform, "PortableRadio", new Vector3(0.28f, 0.76f, 0.12f), -25f, false);
            Piece(bDesk.transform, "OilLantern", new Vector3(0.42f, 0.76f, -0.18f), 40f, false);
            Piece(booth, "GuardChair", new Vector3(0.36f, 0.24f, -0.25f), 215f, true);
            Piece(booth, "WaterFilter", new Vector3(-0.85f, 0.24f, 0.75f), 45f, false);
            Piece(booth, "KeyBoard", new Vector3(1.11f, 1.48f, -0.78f), -90f, false);
            Piece(booth, "NoticeBoard", new Vector3(0.58f, 1.48f, -1.01f), 0f, false);
            PrefabProp("Prefabs/Junk/FoldedNewspaper.prefab", booth, new Vector3(-0.35f, 0.25f, -0.55f), 110f, 1f, false);
            r.boothPoint = Group(site, "PontoGuarita"); r.boothPoint.position = G(site, 8.5f, -13.0f, 0.2f);
            DressStation(site, towerPos, eh);
            r.entry = Group(site, "StationEntry"); r.entry.position = G(site, 0f, -R - 8f, 0.1f); r.entry.rotation = site.rotation;
            r.city = BuildCity(site.parent, G(site, 0f, R + 700f), site.rotation);
            return r;
        }

        // ================================================================ ESTAÇÃO: torre escalável e riqueza (2026-12-03/05)
        private const float LadD = 2.80f, DeckTop = 20.08f, DeckR = 3.45f, TowerHalf20 = 2.025f;

        private static Act6TowerClimb BuildTowerClimb(Transform site, Vector3 towerPos)
        {
            var piv = Group(site, "TorreEscalavel"); piv.localPosition = towerPos; piv.localRotation = Quaternion.Euler(0f, 225f, 0f);
            Piece(piv, "TowerLadder", Vector3.zero, 0f, false);
            Piece(piv, "TowerDeck", Vector3.zero, 0f, false);
            Piece(piv, "TowerFooting", Vector3.zero, 0f, false, "SapatasDaTorre");
            // colisões da plataforma: piso inteiro, guarda-corpo e as 4 faces da torre
            void Col(string n, Vector3 c, Vector3 size) { var g = new GameObject(n); g.transform.SetParent(piv, false); g.transform.localPosition = c; g.AddComponent<BoxCollider>().size = size; }
            Col("PisoDaPlataforma", new Vector3(0f, DeckTop - 0.06f, 0f), new Vector3(DeckR * 2f, 0.12f, DeckR * 2f));
            Col("GuardaCorpoN", new Vector3(0f, DeckTop + 0.65f, DeckR), new Vector3(DeckR * 2f, 1.3f, 0.12f));
            Col("GuardaCorpoS", new Vector3(0f, DeckTop + 0.65f, -DeckR), new Vector3(DeckR * 2f, 1.3f, 0.12f));
            Col("GuardaCorpoL", new Vector3(DeckR, DeckTop + 0.65f, 0f), new Vector3(0.12f, 1.3f, DeckR * 2f));
            Col("GuardaCorpoO", new Vector3(-DeckR, DeckTop + 0.65f, 0f), new Vector3(0.12f, 1.3f, DeckR * 2f));
            foreach (var (n, c, sz) in new[] {
                ("FaceDaTorreN", new Vector3(0f, DeckTop + 0.9f, TowerHalf20), new Vector3(TowerHalf20 * 2f, 1.8f, 0.2f)),
                ("FaceDaTorreS", new Vector3(0f, DeckTop + 0.9f, -TowerHalf20), new Vector3(TowerHalf20 * 2f, 1.8f, 0.2f)),
                ("FaceDaTorreL", new Vector3(TowerHalf20, DeckTop + 0.9f, 0f), new Vector3(0.2f, 1.8f, TowerHalf20 * 2f)),
                ("FaceDaTorreO", new Vector3(-TowerHalf20, DeckTop + 0.9f, 0f), new Vector3(0.2f, 1.8f, TowerHalf20 * 2f)) }) Col(n, c, sz);
            // antenas setoriais e RRUs presas ao guarda-corpo (3 lados), caixa de junção e luz vermelha de balizamento nos 20 m
            Piece(piv, "AntennaPanel", new Vector3(-1.6f, DeckTop + 0.4f, -DeckR - 0.2f), 180f, false);
            Piece(piv, "RRUBox", new Vector3(-0.9f, DeckTop + 0.3f, -DeckR - 0.12f), 180f, false);
            Piece(piv, "AntennaPanel", new Vector3(DeckR + 0.2f, DeckTop + 0.4f, -1.2f), 90f, false);
            Piece(piv, "RRUBox", new Vector3(DeckR + 0.12f, DeckTop + 0.3f, -0.5f), 90f, false);
            Piece(piv, "AntennaPanel", new Vector3(-DeckR - 0.2f, DeckTop + 0.4f, 1.2f), -90f, false);
            Piece(piv, "RRUBox", new Vector3(-DeckR - 0.12f, DeckTop + 0.3f, 0.5f), -90f, false);
            Piece(piv, "SignRF", new Vector3(1.4f, DeckTop + 0.35f, DeckR + 0.03f), 0f, false);
            Part(piv, "CaixaJuncaoDeck", new Vector3(-2.1f, DeckTop + 0.55f, DeckR - 0.12f), new Vector3(0.45f, 0.55f, 0.22f), "SteelDark", 0f, false);
            var deckBeacon = GameObject.CreatePrimitive(PrimitiveType.Sphere); deckBeacon.name = "BalizamentoDeck"; UnityEngine.Object.DestroyImmediate(deckBeacon.GetComponent<Collider>());
            deckBeacon.transform.SetParent(piv, false); deckBeacon.transform.localPosition = new Vector3(-DeckR + 0.08f, DeckTop + 1.38f, -DeckR + 0.08f); deckBeacon.transform.localScale = Vector3.one * 0.18f;
            deckBeacon.GetComponent<Renderer>().sharedMaterial = flat["BeaconRed"]; deckBeacon.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            PointLight(piv, "LuzBalizamentoDeck", new Vector3(-DeckR + 0.35f, DeckTop + 1.35f, -DeckR + 0.35f), new Color(1f, 0.14f, 0.10f), 0.52f, 8.0f, false);
            // pontos da escalada (sem escotilha no topo e sem caixa/botão no pé da escada — passagem livre e limpa!)
            var bottom = Group(piv, "PeDaEscada"); bottom.localPosition = new Vector3(0f, 0.02f, LadD + 0.32f); bottom.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var top = Group(piv, "TopoDaEscada"); top.localPosition = new Vector3(0f, DeckTop + 0.02f, LadD + 0.32f); top.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var exit = Group(piv, "SaidaNaPlataforma"); exit.localPosition = new Vector3(1.15f, DeckTop + 0.04f, LadD + 0.05f); exit.localRotation = Quaternion.identity;
            var upGo = new GameObject("SubirATorre"); upGo.transform.SetParent(piv, false); upGo.transform.localPosition = new Vector3(0f, 1.3f, LadD + 0.1f);
            var upUse = Usable(upGo, "Subir a torre", new Vector3(1.0f, 2.2f, 0.7f), Vector3.zero);
            var dnGo = new GameObject("DescerDaTorre"); dnGo.transform.SetParent(piv, false); dnGo.transform.localPosition = new Vector3(0f, DeckTop + 0.3f, LadD + 0.0f);
            var dnUse = Usable(dnGo, "Descer", new Vector3(0.9f, 0.6f, 0.9f), Vector3.zero);
            var climb = piv.gameObject.AddComponent<Act6TowerClimb>();
            var so = new SerializedObject(climb);
            so.FindProperty("bottom").objectReferenceValue = bottom; so.FindProperty("top").objectReferenceValue = top;
            so.FindProperty("exit").objectReferenceValue = exit; so.FindProperty("hatch").objectReferenceValue = null;
            so.FindProperty("upUse").objectReferenceValue = upUse; so.FindProperty("downUse").objectReferenceValue = dnUse;
            var clips = Enumerable.Range(1, 7).Select(i => AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/SoundEffects/ShipClearStep_0{i}.wav")).Where(c => c != null).ToArray();
            so.FindProperty("windLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/MoonStormWind.wav");
            so.FindProperty("creakClip").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/ShipHullGroan_01.wav");
            var rc = so.FindProperty("rungClips"); rc.arraySize = clips.Length; for (int i = 0; i < clips.Length; i++) rc.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"Torre: escada marinheiro + plataforma 20 m ({clips.Length} sons de degrau)");
            return climb;
        }

        /// <summary>(2026-12-03/05) Riqueza industrial e zoneamento da estação: abrigo metálico + bacia de contenção na
        /// baia do gerador/diesel, tubulação ligando tanque → gerador → shelter, 3 armários BTS com telhadinho de chuva,
        /// esteira de cabos, rede de 4 calçadas conectando portão/shelter/torre/guarita, depósito técnico leste,
        /// ramal elétrico aéreo do poste de serviço até o shelter e arandela de emergência falhando.</summary>
        private static void DressStation(Transform site, Vector3 towerPos, Transform shelter)
        {
            var g = Group(site, "EstacaoDetalhes");
            Vector3 At(float x, float z, float up = 0f) => site.InverseTransformPoint(G(site, x, z, up));
            void P(string mesh, float x, float z, float yaw, float up = 0f, bool col = true) => Piece(g, mesh, At(x, z, up), yaw, col);
            // ---- Zona 4: armários BTS sob telhadinho metálico de chuva + cabos de aterramento
            P("BTSCabinet", 4.3f, 6.2f, -90f); P("BTSCabinet", 4.3f, 7.3f, -90f); P("BTSCabinet", 4.3f, 8.4f, -90f);
            P("GroundCables", 4.9f, 7.3f, 0f, 0.01f, false);
            {
                var btsCover = Group(g, "AbrigoBTS"); btsCover.localPosition = At(4.3f, 7.3f);
                foreach (float sx in new[] { -0.75f, 0.75f })
                    foreach (float sz in new[] { -1.85f, 1.85f })
                        Part(btsCover, "PosteBTS", new Vector3(sx, 1.25f, sz), new Vector3(0.08f, 2.5f, 0.08f), "SteelDark", 0f, false);
                Part(btsCover, "TelhadoBTS", new Vector3(0f, 2.55f, 0f), new Vector3(1.9f, 0.06f, 4.1f), "Tin", 0f, false, 0f, 7f);
            }
            // esteira de cabos elevada: da parede leste da casa (x −5) até a torre, a 2,4 m
            const float trayStart = -4.95f, trayEnd = 4.45f; float seg = (trayEnd - trayStart) / 3f;
            for (int i = 0; i < 3; i++) { var tr = Piece(g, "CableTray", At(trayStart + i * seg, 5.2f, 2.4f), 0f, false); tr.transform.localScale = new Vector3(seg / 4f, 1f, 1f); }
            P("TrayPost", -2.4f, 5.2f, 0f, 0f, true); P("TrayPost", 0.9f, 5.2f, 0f, 0f, true); P("TrayPost", 3.7f, 5.2f, 0f, 0f, true);
            Piece(g, "CableRiser", At(trayEnd, 5.2f, 2.4f), 0f, false, "SubidaDosCabos");
            // ---- Zona 2: Baia de energia — tanque de diesel com mureta de contenção, abrigo metálico do gerador,
            // tubulação tanque → gerador e eletroduto gerador → shelter + balizadores de proteção
            P("DieselTank", -12.6f, -6f, 90f);
            {
                var bund = Group(g, "BaciaContencaoDiesel"); bund.localPosition = At(-12.6f, -6f);
                Part(bund, "MuretaN", new Vector3(0f, 0.22f, 1.55f), new Vector3(2.2f, 0.44f, 0.14f), "Concrete");
                Part(bund, "MuretaS", new Vector3(0f, 0.22f, -1.55f), new Vector3(2.2f, 0.44f, 0.14f), "Concrete");
                Part(bund, "MuretaO", new Vector3(-1.05f, 0.22f, 0f), new Vector3(0.14f, 0.44f, 3.1f), "Concrete");
                Part(bund, "MuretaL", new Vector3(1.05f, 0.22f, 0f), new Vector3(0.14f, 0.44f, 3.1f), "Concrete");
                // cobertura metálica sobre o gerador (deixa a face do bilhete 100% aberta e iluminável!)
                var genCov = Group(g, "AbrigoGerador"); genCov.localPosition = At(-8f, -6f);
                foreach (float sx in new[] { -1.55f, 1.55f })
                    foreach (float sz in new[] { -1.85f, 1.85f })
                        Part(genCov, "PosteGerador", new Vector3(sx, 1.38f, sz), new Vector3(0.10f, 2.76f, 0.10f), "SteelDark");
                Part(genCov, "VigaE", new Vector3(-1.55f, 2.72f, 0f), new Vector3(0.10f, 0.10f, 3.8f), "SteelDark", 0f, false);
                Part(genCov, "VigaD", new Vector3(1.55f, 2.72f, 0f), new Vector3(0.10f, 0.10f, 3.8f), "SteelDark", 0f, false);
                Part(genCov, "TelhadoGerador", new Vector3(0f, 2.86f, 0f), new Vector3(3.6f, 0.06f, 4.3f), "Tin", 0f, false, 0f, -6f);
                // balizadores amarelos nos cantos da frente do gerador
                foreach (float sz in new[] { -1.75f, 1.75f })
                    Part(genCov, "BalizadorGen", new Vector3(1.95f, 0.42f, sz), new Vector3(0.12f, 0.84f, 0.12f), "HazardYellow");
                // tubulação física inclinada com o terreno (tanque → gerador) com suportes até o solo + canaleta técnica rente ao piso (gerador → shelter)
                {
                    Vector3 ta = At(-11.55f, -6.0f, 0.26f), tb = At(-9.05f, -6.0f, 0.26f);
                    var pipe = new GameObject("TuboDiesel"); pipe.transform.SetParent(g, false);
                    pipe.transform.localPosition = (ta + tb) * 0.5f; pipe.transform.localRotation = Quaternion.LookRotation(tb - ta);
                    pipe.AddComponent<MeshFilter>().sharedMesh = UVBox(new Vector3(0.07f, 0.07f, (tb - ta).magnitude), 2f);
                    pipe.AddComponent<MeshRenderer>().sharedMaterial = flat["SteelDark"];
                    GameObjectUtility.SetStaticEditorFlags(pipe, StaticEditorFlags.BatchingStatic);
                    foreach (float sx in new[] { -10.8f, -9.8f })
                        Part(g, "SuporteTubo", At(sx, -6.0f, 0.13f), new Vector3(0.06f, 0.28f, 0.06f), "SteelDark", 0f, false);
                    // canaleta de força segmentada acompanhando o declive do chão (atrás do gerador até a parede sul do shelter)
                    Vector2 c0 = new Vector2(-8.6f, -4.3f), c1 = new Vector2(-8.6f, 1.45f);
                    for (int k = 0; k < 4; k++)
                    {
                        Vector2 pA = Vector2.Lerp(c0, c1, k / 4f), pB = Vector2.Lerp(c0, c1, (k + 1) / 4f);
                        Vector3 wA = At(pA.x, pA.y, 0.05f), wB = At(pB.x, pB.y, 0.05f);
                        var segGo = new GameObject("CanaletaForca_" + k); segGo.transform.SetParent(g, false);
                        segGo.transform.localPosition = (wA + wB) * 0.5f; segGo.transform.localRotation = Quaternion.LookRotation(wB - wA);
                        segGo.AddComponent<MeshFilter>().sharedMesh = UVBox(new Vector3(0.28f, 0.07f, (wB - wA).magnitude + 0.04f), 2f);
                        segGo.AddComponent<MeshRenderer>().sharedMaterial = flat["SteelDark"];
                        GameObjectUtility.SetStaticEditorFlags(segGo, StaticEditorFlags.BatchingStatic);
                    }
                }
            }
            P("SignHighVoltage", -19.92f, -6f, 90f, 1.1f, false);
            // ---- Zona 3: casa de equipamentos (2 condensadoras AC, veneziana, quadro elétrico, arandela falhando!)
            P("ACUnit", -4.95f, 2.5f, 90f, 1.2f, false);
            P("ACUnit", -4.95f, 3.65f, 90f, 1.2f, false);
            P("WallVent", -9.6f, 1.47f, 180f, 2.1f, false);
            P("MeterBox", -7.05f, 1.47f, 180f, 1.35f, false);
            P("SignStation", 3.6f, -21.4f, 180f);
            P("SignRestricted", -3.2f, -20.1f, 180f, 1.05f, false);
            P("SignHighVoltage", 1.1f, 5.12f, 180f, 1.5f, false);
            // arandela da porta do shelter com luz fraca falhando (bateria/nobreak acabando — ponto focal no breu!)
            var lampGo = Piece(g, "PorchLamp", At(-8.85f, 1.47f, 2.0f), 180f, false, "ArandelaShelter");
            var porchLt = PointLight(lampGo.transform, "LuzArandelaShelter", new Vector3(0f, -0.05f, 0.28f), new Color(1f, 0.82f, 0.56f), 0.58f, 7.2f, false);
            var fl = porchLt.gameObject.AddComponent<TheDelivery.FX.FlickeringLight>();
            var fso = new SerializedObject(fl);
            fso.FindProperty("useAuthoredAsMax").boolValue = true;
            fso.FindProperty("minIntensity01").floatValue = 0.12f;
            fso.FindProperty("humAmount").floatValue = 0.08f;
            fso.FindProperty("intervalBetweenBursts").vector2Value = new Vector2(3.0f, 8.5f);
            fso.FindProperty("flickersPerBurst").vector2IntValue = new Vector2Int(1, 4);
            fso.FindProperty("blackoutChance").floatValue = 0.2f;
            fso.ApplyModifiedPropertiesWithoutUndo();
            P("ExtinguisherBox", -10.35f, 1.47f, 180f, 0.85f, false);
            P("GroundBar", -4.95f, 4.1f, 90f, 0.7f, false);
            P("CableEntry", -4.95f, 5.2f, 90f, 2.4f, false);
            P("SatelliteDish", -4.95f, 5.9f, 90f, 2.2f, false);
            // ---- Poste de serviço externo + 3 cabos aéreos em catenária entrando no teto do shelter!
            var sp = Piece(g, "ServicePole", At(-15.5f, 23.2f), 180f, true, "PosteDeServico");
            var wireMat = flat["CityDark"];
            foreach (float wx in new[] { -0.65f, 0f, 0.65f })
            {
                Vector3 a = sp.transform.TransformPoint(new Vector3(wx, 6.85f, 0f));
                Vector3 b = shelter.TransformPoint(new Vector3(-1.4f + wx * 0.4f, 3.55f, 2.35f));
                var wg = new GameObject("RamalEstacao"); wg.transform.SetParent(g, true);
                var lr = wg.AddComponent<LineRenderer>(); lr.useWorldSpace = true; lr.widthMultiplier = 0.018f; lr.sharedMaterial = wireMat;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                const int N = 14; var pts = new Vector3[N]; float sag = 0.55f;
                for (int i = 0; i < N; i++) { float t = i / (N - 1f); pts[i] = Vector3.Lerp(a, b, t) + Vector3.down * (4f * sag * t * (1f - t)); }
                lr.positionCount = N; lr.SetPositions(pts);
            }
            // ---- Zona de manutenção & depósito técnico (oeste junto ao diesel + leste atrás da guarita — acaba com o pátio vazio!)
            P("DrumCluster", -15.2f, -12.2f, 10f); P("DrumCluster", -16.8f, -10.4f, 95f);
            P("Pallet", -14.2f, -9.2f, 5f); P("ToolBox", -14.2f, -9.1f, 30f, 0.14f, false);
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Pallets empilhados.prefab", g, At(-15.8f, -6.2f), 12f, 0.85f, true));
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Carga sob lona.prefab", g, At(-15.6f, -15.2f), 84f, 0.85f, true, "CargaManutencao"));
            P("CrateStack", -15.6f, 8.4f, 80f);
            // depósito leste (carretéis de cabo coaxial, pneus, cimento, carrinho de mão, pallets, tambores)
            P("CableReel", 12.2f, -6.2f, 25f); P("CableReel", 13.8f, -4.6f, 105f);
            P("TireStack", 13.5f, 1.8f, 30f); P("DrumCluster", 15.2f, -2.2f, 45f);
            DressVillagePierProp(PrefabProp("Prefabs/Pier/Pallets empilhados.prefab", g, At(14.8f, -8.4f), -18f, 0.85f, true));
            P("CementBags", 13.5f, 12f, 70f); P("Wheelbarrow", 11.8f, 13.2f, 200f);
            // guarita do Seu Amaro (exterior: cadeira tombada ao lado da calçada, lixeira/sacos, arandela apagada no lado livre, lixo)
            var ch = Piece(g, "PlasticChair", At(7.8f, -11.2f), 145f, true);
            ch.transform.localRotation = ch.transform.localRotation * Quaternion.Euler(76f, 0f, 0f);
            P("TrashBags", 11.3f, -12.8f, 0f, 0f, false);
            P("WheelieBin", 11.2f, -14.4f, -90f, 0f, true);
            P("PorchLamp", 8.65f, -13.26f, 0f, 1.95f, false);
            P("Litter", 8.2f, -11.6f, 40f, 0f, false); P("Litter", 3.6f, 9.0f, 200f, 0f, false); P("Litter", -2.5f, -17.5f, 120f, 0f, false);
            P("OilStain", -8.3f, -6.6f, 0f, 0.045f, false); P("OilStain", -12.2f, -5.2f, 70f, 0.045f, false); P("OilStain", 1.0f, -14f, 140f, 0.045f, false);
            // caixas de passagem técnicas rente ao chão (infraestrutura de dutos enterrados no pátio)
            foreach (var (cx, cz, cyaw) in new[] { (1.8f, -3.6f, 12f), (7.6f, -5.8f, -8f), (-2.4f, 3.8f, 0f) })
            {
                Part(g, "CaixaPassagemBase", At(cx, cz, 0.03f), new Vector3(0.92f, 0.10f, 0.92f), "Concrete", cyaw, false);
                Part(g, "CaixaPassagemTampa", At(cx, cz, 0.085f), new Vector3(0.68f, 0.025f, 0.68f), "SteelDark", cyaw, false);
            }
            // ---- Bases de concreto e REDE DE 4 CALÇADAS (portão → patamar central → shelter + torre + guarita)
            void Pad(string n, float x, float z, float sx, float sz, float yaw = 0f, float up = 0.02f) => Part(g, n, At(x, z, up), new Vector3(sx, 0.14f, sz), "Concrete", yaw, false);
            Pad("BaseArmarios", 4.3f, 7.3f, 1.6f, 3.9f); Pad("BaseGerador", -8f, -6f, 2.2f, 3.0f); Pad("BaseDiesel", -12.6f, -6f, 2.0f, 3.0f);
            void Walkway(string prefix, Vector2 p0, Vector2 p1, int count, float width = 1.15f)
            {
                float yaw = Mathf.Atan2(p1.x - p0.x, p1.y - p0.y) * Mathf.Rad2Deg;
                float step = (p1 - p0).magnitude / count;
                for (int i = 0; i < count; i++)
                {
                    Vector2 c = Vector2.Lerp(p0, p1, (i + 0.5f) / count);
                    Pad(prefix + i, c.x, c.y, width, step - 0.08f, yaw);
                }
            }
            Walkway("CalcadaEntrada", new Vector2(0f, -19.2f), new Vector2(-1.9f, -10.1f), 4);
            Walkway("CalcadaShelter", new Vector2(-2.9f, -7.9f), new Vector2(-8.0f, 0.9f), 5);
            Walkway("CalcadaTorre", new Vector2(-1.2f, -7.9f), new Vector2(5.1f, 2.5f), 6, 1.05f);
            Walkway("CalcadaGuarita", new Vector2(0.0f, -14.8f), new Vector2(9.2f, -12.6f), 5, 0.95f);
            Pad("PatamarCentral", -2.2f, -9.0f, 2.2f, 2.2f, 18f, 0.032f);
            DressStationYard(site, g, towerPos);
            log.AppendLine("Estação: zona de energia, shelter completo, guarita mobiliada, 4 calçadas, depósito técnico e ramal aéreo");
        }

        /// <summary>(2026-12-03/05) Chão, torre e entorno da estação: pátio de brita, avental orgânico sem serrilhado no
        /// portão, trilhos de pneu com poças reflexivas, mato fora das calçadas, cortina de mata na encosta S/O/L (mantendo
        /// o norte livre para as luzes da cidade!), antenas de micro-ondas e balizamento 40/60 m.</summary>
        private static void DressStationYard(Transform site, Transform g, Vector3 towerPos)
        {
            const float R = 20f;
            var rnd = new System.Random(303);
            float Rf(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            Vector3 L(Vector3 w) => site.InverseTransformPoint(w);
            // ---- malha que segue o terreno (grade em x,z locais)
            void GroundMesh(string name, float x0, float x1, float z0, float z1, float step, float up, string mat, Func<float, float, bool> keep)
            {
                int nx = Mathf.CeilToInt((x1 - x0) / step), nz = Mathf.CeilToInt((z1 - z0) / step);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>();
                var idx = new int[nx + 1, nz + 1];
                for (int i = 0; i <= nx; i++) for (int k = 0; k <= nz; k++) idx[i, k] = -1;
                int Vtx(int i, int k)
                {
                    if (idx[i, k] >= 0) return idx[i, k];
                    float x = Mathf.Min(x1, x0 + i * step), z = Mathf.Min(z1, z0 + k * step);
                    var w = G(site, x, z, up); idx[i, k] = v.Count; v.Add(L(w)); uv.Add(new Vector2(w.x / 2.5f, w.z / 2.5f)); return idx[i, k];
                }
                for (int i = 0; i < nx; i++)
                    for (int k = 0; k < nz; k++)
                    {
                        float cx = x0 + (i + 0.5f) * step, cz = z0 + (k + 0.5f) * step;
                        if (!keep(cx, cz)) continue;
                        int a = Vtx(i, k), b = Vtx(i + 1, k), c = Vtx(i + 1, k + 1), d = Vtx(i, k + 1);
                        tri.AddRange(new[] { a, d, c, a, c, b });
                    }
                var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                string mp = $"{MeshDir}/{name}.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
                var go = new GameObject(name); go.transform.SetParent(g, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = flat[mat];
            }
            // pátio de brita dentro do alambrado + avental contínuo com borda suave translúcida fora do portão (sem serrilhado!)
            GroundMesh("PatioDeBrita", -R + 0.1f, R - 0.1f, -R + 0.1f, R - 0.1f, 0.8f, 0.035f, "Gravel", (x, z) => true);
            GroundPatch(site, g, "BritaDoPortao", 0f, -R - 3.6f, 5.4f, 3.9f, 0f, flat["GravelApron"], 0.042f, 10);
            // poças reflexivas nos rastros de pneu e junto ao gerador/portão
            foreach (var (px, pz, prx, prz, pyaw) in new[] {
                (0.4f, -R - 1.8f, 1.7f, 1.1f, 10f), (-1.4f, -13.6f, 1.9f, 1.2f, -35f), (-5.2f, -9.8f, 1.6f, 1.1f, 25f),
                (-10.5f, -3.5f, 1.5f, 1.0f, 50f), (5.5f, -4.5f, 1.8f, 1.2f, -15f), (2.2f, 12.5f, 2.0f, 1.3f, 40f)
            })
                GroundPatch(site, g, "PocaEstacao", px, pz, prx, prz, pyaw, flat["Puddle"], 0.054f, 6);
            // ---- trilho de pneu: do portão até o gerador e o diesel (o caminhão encosta ali), duas faixas de lama
            void Ribbon(string name, List<Vector3> world, float width, float up, string mat)
            {
                var pts = Smooth(world, 0.5f);
                var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float acc = 0f;
                for (int i = 0; i < pts.Count; i++)
                {
                    Vector3 f = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]; f.y = 0; f.Normalize();
                    Vector3 r = new Vector3(f.z, 0, -f.x);
                    if (i > 0) acc += Vector3.Distance(pts[i], pts[i - 1]);
                    float wv = width * (0.85f + 0.3f * Mathf.PerlinNoise(acc * 0.7f, name.Length));
                    foreach (float sd in new[] { -0.5f, 0.5f })
                    {
                        Vector3 p = pts[i] + r * sd * wv; v.Add(L(new Vector3(p.x, Ground(p.x, p.z) + up, p.z))); uv.Add(new Vector2(sd + 0.5f, acc / 6f));
                    }
                    if (i > 0) { int b = v.Count - 4; tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
                }
                var m = new Mesh { name = name }; m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
                string mp = $"{MeshDir}/{name}.asset"; AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
                var go = new GameObject(name); go.transform.SetParent(g, false);
                go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = flat[mat];
            }
            var center = new[] { new Vector2(0.6f, -R - 7f), new Vector2(0.3f, -R + 1f), new Vector2(-1.6f, -13.5f), new Vector2(-4.4f, -10.6f), new Vector2(-6.2f, -9.4f) };
            for (int sd = -1; sd <= 1; sd += 2)
            {
                var w = new List<Vector3>();
                for (int i = 0; i < center.Length; i++)
                {
                    Vector2 a = center[Mathf.Max(0, i - 1)], b = center[Mathf.Min(center.Length - 1, i + 1)], dir = (b - a).normalized, perp = new Vector2(dir.y, -dir.x);
                    Vector2 q = center[i] + perp * sd * 0.82f; w.Add(G(site, q.x, q.y));
                }
                Ribbon(sd < 0 ? "TrilhoPneuE" : "TrilhoPneuD", w, 0.6f, 0.05f, "Mud");
            }
            // ---- mato: pé do alambrado, cantos das bases e tufos esparsos (NUNCA em cima das calçadas nem das baias!)
            var walkways = new[] {
                new[] { new Vector2(0f, -19.2f), new Vector2(-2.2f, -9.0f), new Vector2(-8.0f, 0.9f) },
                new[] { new Vector2(-2.2f, -9.0f), new Vector2(5.1f, 2.5f) },
                new[] { new Vector2(0f, -14.8f), new Vector2(9.2f, -12.6f) }
            };
            bool OnWalkway(float x, float z) => walkways.Any(w => DistToPolyline(new Vector2(x, z), w) < 1.55f);
            var veg = Group(g, "Mato"); int nVeg = 0;
            void Tuft(float x, float z, float s0, float s1, string kind = null)
            {
                string k = kind ?? (rnd.NextDouble() < 0.5 ? "GrassA" : "GrassB");
                if (Veg(k, veg, G(site, x, z), Rf(0, 360), Rf(s0, s1)) != null) nVeg++;
            }
            for (float t = -R + 0.6f; t < R - 0.6f; t += Rf(0.9f, 1.8f))
            {
                foreach (var (x, z) in new[] { (t, -R + 0.35f), (t, R - 0.35f), (-R + 0.35f, t), (R - 0.35f, t) })
                {
                    if (Mathf.Abs(x) < 3.4f && Mathf.Abs(z) > R - 1f) continue;
                    if (rnd.NextDouble() < 0.62) Tuft(x + Rf(-0.2f, 0.2f), z + Rf(-0.2f, 0.2f), 0.45f, 0.95f);
                }
                foreach (var (x, z) in new[] { (t, -R - 0.5f), (t, R + 0.5f), (-R - 0.5f, t), (R + 0.5f, t) })
                {
                    if (Mathf.Abs(x) < 5.5f && z < -R) continue;
                    if (rnd.NextDouble() < 0.8) Tuft(x + Rf(-0.3f, 0.3f), z + Rf(-0.3f, 0.3f), 0.7f, 1.25f);
                }
            }
            foreach (var (x, z) in new[] { (3.2f, 5.2f), (5.2f, 9.2f), (-10.2f, -7.8f), (-14.0f, -7.6f), (-11.6f, 6.6f), (-4.8f, 1.4f), (-11.2f, 1.4f), (7.6f, -15.8f), (10.6f, -13.2f), (10.5f, 8.5f) })
                Tuft(x, z, 0.4f, 0.75f);
            for (int i = 0; i < 24; i++)
            {
                float x = Rf(-R + 1.2f, R - 1.2f), z = Rf(-R + 1.2f, R - 1.2f);
                if (OnWalkway(x, z)) continue;
                if (new Vector2(x - 8f, z - 6f).magnitude < 4.2f || (x > -14.5f && x < -4.2f && z > -8.5f && z < 7.2f) || (x > 6.5f && x < 11.5f && z > -16.5f && z < -12.5f)) continue;
                Tuft(x, z, 0.3f, 0.58f);
            }
            // cortina de arbustos e árvores baixas na borda externa S/O/L (acaba com o anel pelado fora do alambrado,
            // mantendo o quadrante +Z da cidade 100% aberto para a vista da torre!)
            for (int i = 0; i < 42; i++)
            {
                float a = i / 42f * Mathf.PI * 2f + Rf(-0.04f, 0.04f);
                float rad = Rf(24.5f, 31.5f);
                float x = Mathf.Cos(a) * rad, z = Mathf.Sin(a) * rad;
                if (Mathf.Abs(x) < 6.5f && z < -18f) continue;       // acesso do portão principal
                if (z > 14f && Mathf.Abs(x) < 18f) continue;         // quadrante +Z livre para as luzes da cidade!
                string kind = Rf(0, 1) < 0.35f ? (Rf(0, 1) < 0.5f ? "MataB_NC" : "MataA_NC") : (Rf(0, 1) < 0.55f ? "ShrubA" : (Rf(0, 1) < 0.5f ? "ShrubB" : "ShrubC"));
                Tuft(x, z, 0.65f, 1.05f, kind);
            }
            // ---- torre: antenas de micro-ondas nas pernas, cabos descendo pela perna, balizamento fixo aos 40/60 m
            var piv = site.Find("TorreEscalavel");
            if (piv != null)
            {
                float Half(float y) => (5f + (1.2f - 5f) * (y / 80f)) / 2f;
                var cab = Group(piv, "CabosDasAntenas");
                void Cable(Vector3 a, Vector3 b, float t)
                {
                    var go = new GameObject("Cabo"); go.transform.SetParent(cab, false);
                    go.transform.localPosition = (a + b) / 2f; go.transform.localRotation = Quaternion.LookRotation(b - a);
                    go.AddComponent<MeshFilter>().sharedMesh = UVBox(new Vector3(t, t, (b - a).magnitude), 2f);
                    go.AddComponent<MeshRenderer>().sharedMaterial = flat["CityDark"];
                }
                foreach (var (y, sx, sz) in new[] { (27.5f, 1f, 1f), (34f, -1f, 1f), (43f, 1f, -1f) })
                {
                    float h = Half(y); var dir = new Vector3(sx, 0f, sz).normalized;
                    var corner = new Vector3(sx * h, y, sz * h);
                    Piece(piv, "MicrowaveDish", corner + dir * 0.32f, Mathf.Atan2(sx, sz) * Mathf.Rad2Deg, false, "AntenaMicroondas");
                    Vector3 leg(float yy) => new Vector3(sx * (Half(yy) - 0.12f), yy, sz * (Half(yy) - 0.12f));
                    Cable(corner + dir * 0.2f + Vector3.down * 0.9f, leg(DeckTop + 0.4f), 0.045f);
                    Cable(leg(DeckTop - 0.3f), leg(0.6f), 0.045f);
                    Cable(leg(0.6f), new Vector3(sx * (Half(0f) - 0.6f), 0.08f, sz * (Half(0f) - 0.6f)), 0.045f);
                }
                foreach (float y in new[] { 40f, 60f })
                    foreach (var (sx, sz) in new[] { (1f, 1f), (-1f, -1f) })
                    {
                        float h = Half(y);
                        var lamp = GameObject.CreatePrimitive(PrimitiveType.Sphere); lamp.name = "Balizamento"; UnityEngine.Object.DestroyImmediate(lamp.GetComponent<Collider>());
                        lamp.transform.SetParent(piv, false); lamp.transform.localPosition = new Vector3(sx * (h + 0.25f), y + 0.25f, sz * (h + 0.25f)); lamp.transform.localScale = Vector3.one * 0.5f;
                        lamp.GetComponent<Renderer>().sharedMaterial = flat["BeaconRed"]; lamp.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        var stem = new GameObject("Suporte"); stem.transform.SetParent(piv, false); stem.transform.localPosition = new Vector3(sx * (h + 0.12f), y + 0.05f, sz * (h + 0.12f));
                        stem.AddComponent<MeshFilter>().sharedMesh = UVBox(new Vector3(0.08f, 0.3f, 0.08f), 2f); stem.AddComponent<MeshRenderer>().sharedMaterial = flat["CityDark"];
                    }
            }
            // ---- paredes, entulho e tábuas
            Piece(g, "ConduitRun", L(G(site, -11.05f, 4.2f)), -90f, false);
            Piece(g, "PlankPile", L(G(site, 15.6f, -16.2f, 0.01f)), 35f, false);
            Piece(g, "PlankPile", L(G(site, -16.4f, 13.6f, 0.01f)), 75f, false);
            log.AppendLine($"Estação (rodada 4): pátio de brita + avental suave, 6 poças, trilho de pneu, {nVeg} tufos/arbustos, 3 antenas de micro-ondas, balizamento 20/40/60 m");
        }

        /// <summary>A FUGA: tampa do tanque e porta do motorista no carro da ponte, o galão ao lado do carro (aparece ao
        /// abastecer), onde ela começa ao retomar, e o Lenin parado na beira da estrada (os faróis passam por ele).</summary>
        private static void BuildEscape(Transform root, SerializedObject so, DrivableCar car, Transform bridge, Action<string, UnityEngine.Object> Ref)
        {
            var g = Group(root, "Fuga");
            var ct = car.transform;
            var cap = new GameObject("TampaDoTanque"); cap.transform.SetParent(ct, false); cap.transform.localPosition = new Vector3(0.92f, 0.85f, -1.2f);
            Ref("fuelCapUse", Usable(cap, "Abastecer", new Vector3(0.7f, 0.8f, 0.9f), Vector3.zero, true));
            var door = new GameObject("PortaDoMotorista"); door.transform.SetParent(ct, false); door.transform.localPosition = new Vector3(-0.98f, 1.0f, 0.1f);
            Ref("driverDoorUse", Usable(door, "Entrar no carro", new Vector3(0.6f, 1.2f, 1.3f), Vector3.zero, true));
            var jc = Piece(ct, "Jerrycan", new Vector3(1.15f, 0f, -1.25f), 90f, false); jc.name = "GalaoNoCarro";
            Ref("jerrycanAtCar", jc);
            // retomada: ao lado do carro (o carro é estacionado na ponte pelo diretor)
            var ce = Group(g, "CarEntry"); ce.position = bridge.position - bridge.forward * 10f + bridge.right * 3f + Vector3.up * 0.1f;
            ce.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(bridge.forward, Vector3.up));
            Ref("carEntry", ce);
            // o Lenin na beira da estrada, ~80 m À FRENTE de onde o carro parou, virado para a pista
            var rp = Group(g, "LeninBeiraDaEstrada");
            Vector3 back = Vector3.ProjectOnPlane(bridge.forward, Vector3.up).normalized;
            Vector3 side = Vector3.Cross(Vector3.up, back).normalized;
            Vector3 pos = bridge.position + back * 80f + side * 6.2f;
            if (Physics.Raycast(pos + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) pos = hit.point;
            rp.position = pos; rp.rotation = Quaternion.LookRotation(-side);
            Ref("leninRoadside", rp);
        }

        private static void Steam(Transform mug)
        {
            var go = new GameObject("Vapor"); go.transform.SetParent(mug, false); go.transform.localPosition = new Vector3(0, 0.1f, 0);
            go.transform.localRotation = Quaternion.Euler(-90f, 0, 0);
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 2.2f; main.startSpeed = 0.06f; main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.08f);
            main.startColor = new Color(1f, 1f, 1f, 0.12f); main.maxParticles = 40; main.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.rateOverTime = 7f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Circle; sh.radius = 0.025f;
            var sz = ps.sizeOverLifetime; sz.enabled = true; sz.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0, 0.6f, 1, 2.2f));
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(0f, 0), new GradientAlphaKey(0.14f, 0.25f), new GradientAlphaKey(0f, 1) });
            col.color = gr;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.03f; noise.frequency = 1.2f;
            var rend = go.GetComponent<ParticleSystemRenderer>();
            rend.sharedMaterial = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Particle.mat");
        }

        /// <summary>As luzes da cidade, longe, lá embaixo (aparecem no amanhecer).</summary>
        private static GameObject BuildCity(Transform root, Vector3 center, Quaternion rot)
        {
            var city = new GameObject("LuzesDaCidade"); city.transform.SetParent(root, false);
            city.transform.SetPositionAndRotation(new Vector3(center.x, 2f, center.z), rot);   // acima da copa da mata vista do morro
            city.transform.localScale = Vector3.one * 2.5f;   // cidade grande vista de longe (janelas de 1,6 m sumiam a 1 km)
            var rnd = new System.Random(77);
            var dark = new List<CombineInstance>(); var lit = new List<CombineInstance>();
            var cube = UVBox(Vector3.one, 2f);
            for (int i = 0; i < 520; i++)
            {
                float x = (float)(rnd.NextDouble() - 0.5) * 900f, z = (float)(rnd.NextDouble() - 0.3) * 380f;
                float h = 6f + (float)Math.Pow(rnd.NextDouble(), 3) * 60f, w = 8f + (float)rnd.NextDouble() * 14f;
                dark.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(new Vector3(x, h / 2, z), Quaternion.identity, new Vector3(w, h, w)) });
                // (2026-12-03) fachada com várias janelas por andar (antes: no máximo 1 por andar — a cidade quase não acendia)
                int wins = (int)(h / 4f), cols = Mathf.Max(1, (int)(w / 3.2f));
                for (int k = 0; k < wins; k++)
                    for (int c = 0; c < cols; c++)
                        if (rnd.NextDouble() < 0.3)
                            lit.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(new Vector3(x + (c - (cols - 1) * 0.5f) * 3.0f, 2.5f + k * 4f, z - w / 2 - 0.1f), Quaternion.identity, new Vector3(1.6f, 1.3f, 0.2f)) });
            }
            for (int i = 0; i < 260; i++)   // postes das ruas
            {
                float x = (float)(rnd.NextDouble() - 0.5) * 950f, z = (float)(rnd.NextDouble() - 0.3) * 400f;
                lit.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(new Vector3(x, 6f, z), Quaternion.identity, Vector3.one * 1.2f) });
            }
            Mesh Combine(string n, List<CombineInstance> l)
            {
                var m = new Mesh { name = n, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.CombineMeshes(l.ToArray(), true, true);
                string p = $"{MeshDir}/{n}.asset"; AssetDatabase.DeleteAsset(p); AssetDatabase.CreateAsset(m, p); return m;
            }
            var a = new GameObject("Predios"); a.transform.SetParent(city.transform, false);
            a.AddComponent<MeshFilter>().sharedMesh = Combine("CityBlocks", dark); a.AddComponent<MeshRenderer>().sharedMaterial = flat["CityDark"];
            var b = new GameObject("Janelas"); b.transform.SetParent(city.transform, false);
            b.AddComponent<MeshFilter>().sharedMesh = Combine("CityWindows", lit); b.AddComponent<MeshRenderer>().sharedMaterial = flat["CityLit"];
            return city;
        }

        // ================================================================ trilhas
        private static List<Vector3> Smooth(List<Vector3> pts, float step)
        {
            var o = new List<Vector3>();
            for (int i = 0; i < pts.Count - 1; i++)
            {
                Vector3 p0 = pts[Mathf.Max(0, i - 1)], p1 = pts[i], p2 = pts[i + 1], p3 = pts[Mathf.Min(pts.Count - 1, i + 2)];
                int n = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(p1, p2) / step));
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    o.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            o.Add(pts[pts.Count - 1]);
            return o;
        }

        private static Transform trailClip;
        /// <summary>Dentro dos muros do condomínio (com folga), onde trilha não passa.</summary>
        private static bool InCondo(Vector3 w, float pad)
        {
            if (trailClip == null) return false;
            var l = trailClip.InverseTransformPoint(w);
            return Mathf.Abs(l.x) < 35f + pad && Mathf.Abs(l.z) < 30f + pad;
        }

        private static List<Vector3> TrailStrip(Transform parent, string name, List<Vector3> ctrl, float width)
        {
            var pts = Smooth(ctrl, 1.5f);
            // corta os pedaços dentro do condomínio; a trilha começa colada ao muro (no portão de trás)
            if (!name.StartsWith("Acesso")) pts = pts.Where(q => !InCondo(q, 0.6f)).ToList();
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float acc = 0f;
            float bestRoad = float.MaxValue; Vector3 roadCross = Vector3.zero;
            for (int i = 0; i < pts.Count; i++)
            {
                float dCtr = DistToRoadXZ(pts[i].x, pts[i].z);
                if (dCtr < bestRoad) { bestRoad = dCtr; roadCross = new Vector3(pts[i].x, Ground(pts[i].x, pts[i].z), pts[i].z); }
                Vector3 f = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]; f.y = 0; f.Normalize();
                Vector3 r = new Vector3(f.z, 0, -f.x);
                if (i > 0) acc += Vector3.Distance(pts[i], pts[i - 1]);
                foreach (float s in new[] { -0.5f, 0.5f })
                {
                    Vector3 p = pts[i] + r * s * width;
                    // mergulha suavemente sob o asfalto ao atravessar a estrada para não brigar por profundidade (z-fighting)
                    float dRoad = DistToRoadXZ(p.x, p.z);
                    float yOff = Mathf.Lerp(-0.08f, 0.04f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.7f, 5.2f, dRoad)));
                    v.Add(new Vector3(p.x, Ground(p.x, p.z) + yOff, p.z)); uv.Add(new Vector2(s * width / 4f, acc / 4f));
                }
                if (i > 0) { int b = v.Count - 4; tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
            }
            if (bestRoad < 10f)
                log.AppendLine($"Cruzamento {name} x Estrada em ({roadCross.x:0.0}, {roadCross.y:0.0}, {roadCross.z:0.0}) (dist {bestRoad:0.0} m)");
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            string p2 = $"{MeshDir}/{name}.asset"; AssetDatabase.DeleteAsset(p2); AssetDatabase.CreateAsset(m, p2);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = flat["Dirt"];
            // (2026-12-01) sem estacas: as balizas com o quadradinho branco pareciam marcadores de debug
            return pts;
        }

        /// <summary>(2026-12-03) Faixas de chão (ruas, sujeira no pé das paredes, trilho de pneu, brita) reassentadas no terreno
        /// FINAL, vértice a vértice — o nivelamento das trilhas mexe no chão depois delas.</summary>
        private static void ConformGroundMeshes(Transform root)
        {
            var off = new Dictionary<string, float> { ["Rua_Principal"] = 0.045f, ["Rua_DaBeira"] = 0.045f, ["Rua_DoCondominio"] = 0.045f, ["Beco_Leste"] = 0.045f, ["Viela_Fundos"] = 0.045f,
                ["Praca_Chao"] = 0.048f, ["PocaDagua"] = 0.056f, ["PocaFioCaido"] = 0.056f, ["ChaoSujo"] = 0.03f, ["TrilhoPneuE"] = 0.05f, ["TrilhoPneuD"] = 0.05f, ["PatioDeBrita"] = 0.035f, ["BritaDoPortao"] = 0.042f, ["PocaEstacao"] = 0.054f, ["AventalCondo"] = 0.042f, ["PocaCondo"] = 0.062f };
            int n = 0;
            foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!off.TryGetValue(mf.name, out float o) || mf.sharedMesh == null) continue;
                var m = mf.sharedMesh; var v = m.vertices;
                for (int i = 0; i < v.Length; i++) { var w = mf.transform.TransformPoint(v[i]); w.y = Ground(w.x, w.z) + o; v[i] = mf.transform.InverseTransformPoint(w); }
                m.vertices = v; m.RecalculateNormals(); m.RecalculateBounds(); n++;
            }
            log.AppendLine($"Faixas de chão reassentadas no terreno final: {n}");
        }

        /// <summary>Rampa máxima das trilhas: a cada 1,5 m, no máx. ~0,5 m de subida (≈ 27°) — o CharacterController sobe até 45°.</summary>
        private const float TrailMaxGrade = 0.6f;   // (≈31°: da borda da vila à estação o morro sobe ~77 m em ~138 m — 27° era impossível)

        private static int maxGradeAt;
        private static float MaxGrade(List<Vector3> pts)
        {
            float g = 0f;
            for (int i = 1; i < pts.Count; i++)
            {
                float dx = Vector2.Distance(new Vector2(pts[i].x, pts[i].z), new Vector2(pts[i - 1].x, pts[i - 1].z)); if (dx < 0.01f) continue;
                float gi = Mathf.Abs(Ground(pts[i].x, pts[i].z) - Ground(pts[i - 1].x, pts[i - 1].z)) / dx;
                if (gi > g) { g = gi; maxGradeAt = i; }
            }
            return g;
        }

        private static Vector3[] cachedRoadPts;
        private static float DistToRoadXZ(float wx, float wz)
        {
            if (cachedRoadPts == null || cachedRoadPts.Length == 0) return 9999f;
            float best = float.MaxValue;
            // amostragem a cada 2 pontos (4 m) é rápida e mais que suficiente para faixa de proteção de 8–18 m
            for (int i = 0; i < cachedRoadPts.Length; i += 2)
            {
                float dx = wx - cachedRoadPts[i].x, dz = wz - cachedRoadPts[i].z;
                float d2 = dx * dx + dz * dz;
                if (d2 < best) best = d2;
            }
            return Mathf.Sqrt(best);
        }

        /// <summary>Nivela as TRILHAS: perfil de altura ao longo do traçado suavizado (sem degraus da beira dos platôs) e com
        /// rampa limitada; o terreno é cortado/aterrado até esse perfil num corredor (5 m cheio, emenda até 17 m). Fora dos
        /// miolos dos três lugares e PROTEGENDO O CORREDOR DA ESTRADA (para o asfalto nunca ficar flutuando no ar!).</summary>
        private static void GradeTrails(Transform root, (string name, List<Vector3> ctrl)[] trails, Sites s)
        {
            var terrain = root.GetComponentsInChildren<Terrain>(true).FirstOrDefault();
            if (terrain == null) { log.AppendLine("TRILHAS: sem terreno para nivelar"); return; }
            var td = terrain.terrainData; int res = td.heightmapResolution; Vector3 to = terrain.transform.position, size = td.size;
            float cellX = size.x / (res - 1), cellZ = size.z / (res - 1);
            var H = td.GetHeights(0, 0, res, res);
            var taken = new bool[res, res];   // células já niveladas por uma trilha anterior (a próxima segue o chão delas)
            // pré-calcula distância até a estrada asfaltada: o asfalto fica 100% colado ao terreno onde trilhas cruzam!
            cachedRoadPts = root.GetComponent<RoadPath>()?.points;
            var roadDist = new float[res, res];
            for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) roadDist[z, x] = float.MaxValue;
            if (cachedRoadPts != null)
            {
                int rr = Mathf.CeilToInt(22f / Mathf.Min(cellX, cellZ));
                for (int i = 0; i < cachedRoadPts.Length; i++)
                {
                    int rx = Mathf.RoundToInt((cachedRoadPts[i].x - to.x) / cellX);
                    int rz = Mathf.RoundToInt((cachedRoadPts[i].z - to.z) / cellZ);
                    for (int dz = -rr; dz <= rr; dz++) for (int dx = -rr; dx <= rr; dx++)
                    {
                        int x = rx + dx, z = rz + dz; if (x < 0 || z < 0 || x >= res || z >= res) continue;
                        float d = Vector2.Distance(new Vector2(to.x + x * cellX, to.z + z * cellZ), new Vector2(cachedRoadPts[i].x, cachedRoadPts[i].z));
                        if (d < roadDist[z, x]) roadDist[z, x] = d;
                    }
                }
            }
            // condomínio e estação: o plano; a VILA inteira (ruas e quintais passam do plano, até ~56 m) — nivelar ali descolava a
            // rua do chão e deixava a fundação das casas da beira no ar
            var protect = new (Vector2 c, float r)[] { (s.condo, 46.5f), (s.village, 57f), (s.station, 30.5f) };
            const float full = 7f, blend = 20f;   // (a grade do terreno tem ~4,7 m entre pontos)
            int Cx(float wx) => Mathf.RoundToInt((wx - to.x) / cellX); int Cz(float wz) => Mathf.RoundToInt((wz - to.z) / cellZ);
            int changed = 0;
            // UMA DE CADA VEZ: onde uma trilha cruza o corredor de outra já nivelada (ou a estrada), ela se prende ao chão existente
            foreach (var (name, ctrl) in trails)
            {
                var pts = Smooth(ctrl, 1.5f);
                float before = MaxGrade(pts);
                int n = pts.Count; var h = new float[n]; var len = new float[n];
                for (int i = 0; i < n; i++) { h[i] = Ground(pts[i].x, pts[i].z); if (i > 0) len[i] = Vector2.Distance(new Vector2(pts[i].x, pts[i].z), new Vector2(pts[i - 1].x, pts[i - 1].z)); }
                var pin = new bool[n];
                for (int i = 0; i < n; i++)
                {
                    int x = Cx(pts[i].x), z = Cz(pts[i].z);
                    bool nearRoad = x >= 0 && z >= 0 && x < res && z < res && roadDist[z, x] < 12f;
                    pin[i] = nearRoad || protect.Any(p => Vector2.Distance(new Vector2(pts[i].x, pts[i].z), p.c) < p.r) || (x >= 0 && z >= 0 && x < res && z < res && taken[z, x]);
                }
                for (int it = 0; it < 160; it++)
                {
                    for (int i = 1; i < n - 1; i++) if (!pin[i]) h[i] = Mathf.Lerp(h[i], (h[i - 1] + h[i + 1]) * 0.5f, 0.6f);
                    if (!pin[0]) h[0] = Mathf.Lerp(h[0], h[1], 0.5f); if (!pin[n - 1]) h[n - 1] = Mathf.Lerp(h[n - 1], h[n - 2], 0.5f);
                }
                for (int rnd = 0; rnd < 30; rnd++)
                {
                    for (int i = 1; i < n; i++) if (!pin[i]) h[i] = Mathf.Clamp(h[i], h[i - 1] - TrailMaxGrade * len[i], h[i - 1] + TrailMaxGrade * len[i]);
                    for (int i = n - 2; i >= 0; i--) if (!pin[i]) h[i] = Mathf.Clamp(h[i], h[i + 1] - TrailMaxGrade * len[i + 1], h[i + 1] + TrailMaxGrade * len[i + 1]);
                }
                var dist = new float[res, res]; var target = new float[res, res];
                for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) dist[z, x] = float.MaxValue;
                int rc = Mathf.CeilToInt(blend / Mathf.Min(cellX, cellZ));
                for (int i = 0; i < n; i++)
                {
                    int cx = Cx(pts[i].x), cz = Cz(pts[i].z);
                    for (int dz = -rc; dz <= rc; dz++) for (int dx = -rc; dx <= rc; dx++)
                    {
                        int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= res || z >= res) continue;
                        float d = Vector2.Distance(new Vector2(to.x + x * cellX, to.z + z * cellZ), new Vector2(pts[i].x, pts[i].z));
                        if (d < dist[z, x]) { dist[z, x] = d; target[z, x] = h[i]; }
                    }
                }
                for (int z = 0; z < res; z++) for (int x = 0; x < res; x++)
                {
                    if (dist[z, x] >= blend || taken[z, x]) continue;
                    // NUNCA escava/eleva debaixo do asfalto da estrada (dRoad < 9 m); suaviza a emenda até 19 m
                    float rd = roadDist[z, x];
                    if (rd < 9.0f) continue;
                    float wx = to.x + x * cellX, wz = to.z + z * cellZ;
                    if (protect.Any(p => Vector2.Distance(new Vector2(wx, wz), p.c) < p.r)) continue;
                    float cur = to.y + H[z, x] * size.y;
                    float wTrail = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(full, blend, dist[z, x]));
                    float wRoadProtect = 1f - Mathf.SmoothStep(9.0f, 19.0f, rd);
                    float w = Mathf.Max(wTrail, wRoadProtect);
                    H[z, x] = Mathf.Clamp01((Mathf.Lerp(target[z, x] - 0.05f, cur, w) - to.y) / size.y); changed++;
                }
                for (int z = 0; z < res; z++) for (int x = 0; x < res; x++) if (dist[z, x] < full + 2f) taken[z, x] = true;
                td.SetHeights(0, 0, H);
                log.Append($"Trilha {name}: rampa máx. antes {Mathf.Atan(before) * Mathf.Rad2Deg:0}°");
                trailsGraded.Add((name, pts)); profiles[name] = h;
            }
            Physics.SyncTransforms();
            foreach (var (name, pts) in trailsGraded)
            {
                float g = MaxGrade(pts); var q = pts[maxGradeAt];
                string where = string.Join(", ", new[] { ("condomínio", s.condo), ("vila", s.village), ("estação", s.station) }.Select(c => $"{c.Item1} {Vector2.Distance(new Vector2(q.x, q.z), c.Item2):0} m"));
                log.AppendLine($" | {name} depois {Mathf.Atan(g) * Mathf.Rad2Deg:0}° (no ponto {maxGradeAt}/{pts.Count}: {where})");
                if (Mathf.Atan(g) * Mathf.Rad2Deg > 35f)
                    for (int i = Mathf.Max(1, maxGradeAt - 4); i < Mathf.Min(pts.Count, maxGradeAt + 4); i++)
                        log.AppendLine($"    p{i} chão {Ground(pts[i].x, pts[i].z):0.00} perfil {(profiles.TryGetValue(name, out var pr) ? pr[i] : -1):0.00} estação {Vector2.Distance(new Vector2(pts[i].x, pts[i].z), s.station):0.0} m passo {Vector2.Distance(new Vector2(pts[i].x, pts[i].z), new Vector2(pts[i - 1].x, pts[i - 1].z)):0.00}");
            }
            trailsGraded.Clear();
            log.AppendLine($"Trilhas niveladas ({changed} pontos do terreno)");
        }
        private static readonly List<(string, List<Vector3>)> trailsGraded = new List<(string, List<Vector3>)>();
        private static readonly Dictionary<string, float[]> profiles = new Dictionary<string, float[]>();

        /// <summary>Beira da trilha: pedras claras alternando os lados a cada 2,5–4 m (algumas em pares), um tronco caído
        /// de vez em quando, e (trilhas a pé) mourão com lampião de luz fraca na saída e a cada ~50 m.</summary>
        private static readonly List<Vector3> trailLamps = new List<Vector3>();
        private static void TrailDress(Transform parent, string name, List<Vector3> pts, float width, bool lanterns)
        {
            if (parent.childCount == 0) trailLamps.Clear();   // primeira trilha da reconstrução
            var g = Group(parent, name);
            var rnd = new System.Random(name.GetHashCode() & 0xffff);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            string[] stones = { "TrailStoneA", "TrailStoneB", "TrailStoneC" };
            float acc = 0f, nextStone = 1.5f, nextLog = R(14f, 24f), nextLamp = 3f; int side = 1, nStone = 0, nLog = 0, nLamp = 0;
            for (int i = 1; i < pts.Count; i++)
            {
                Vector3 a = pts[i - 1], b = pts[i]; float seg = Vector3.Distance(a, b); if (seg < 0.01f) continue;
                Vector3 f = (b - a); f.y = 0; f.Normalize(); Vector3 rgt = new Vector3(f.z, 0, -f.x);
                while (acc + seg >= nextStone)
                {
                    Vector3 p = Vector3.Lerp(a, b, (nextStone - acc) / seg);
                    int pair = R(0, 1) < 0.25f ? 2 : 1;
                    for (int k = 0; k < pair; k++)
                    {
                        int sd = k == 0 ? side : -side;
                        Vector3 q = p + rgt * sd * (width * 0.5f + R(0.25f, 0.6f)) + f * R(-0.4f, 0.4f);
                        if (InCondo(q, 1.5f) || DistToRoadXZ(q.x, q.z) < 5.5f) continue;
                        q.y = Ground(q.x, q.z) - 0.04f;
                        var st = Piece(g, stones[rnd.Next(stones.Length)], Vector3.zero, 0f, false, "Pedra");
                        st.transform.position = q; st.transform.rotation = Quaternion.Euler(R(-4, 4), R(0, 360), R(-4, 4));
                        st.transform.localScale = Vector3.one * R(0.55f, 1.05f); nStone++;
                    }
                    side = -side; nextStone += R(2.5f, 4.0f);
                }
                while (acc + seg >= nextLog)
                {
                    Vector3 p = Vector3.Lerp(a, b, (nextLog - acc) / seg);
                    int sd = R(0, 1) < 0.5f ? 1 : -1;
                    Vector3 q = p + rgt * sd * (width * 0.5f + R(0.9f, 1.6f));
                    if (InCondo(q, 2.5f) || DistToRoadXZ(q.x, q.z) < 6.5f) { nextLog += 4f; continue; }
                    q.y = Ground(q.x, q.z) - 0.06f;
                    var lg = Piece(g, "TrailLog", Vector3.zero, 0f, true, "Tronco");
                    lg.transform.position = q; lg.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(0, R(-25, 25), 0) * rgt) * Quaternion.Euler(0, 90f, 0);
                    lg.transform.localScale = Vector3.one * R(0.75f, 1.1f); nLog++;
                    nextLog += R(18f, 32f);
                }
                while (lanterns && acc + seg >= nextLamp)
                {
                    Vector3 p = Vector3.Lerp(a, b, (nextLamp - acc) / seg);
                    Vector3 q = p + rgt * (width * 0.5f + 0.55f);
                    if (InCondo(q, 1.5f) || DistToRoadXZ(q.x, q.z) < 6.0f) { nextLamp += 3f; continue; }
                    q.y = Ground(q.x, q.z) - 0.05f;
                    // trilhas que saem do mesmo ponto não repetem o mourão
                    if (trailLamps.Any(o => Vector2.Distance(new Vector2(o.x, o.z), new Vector2(q.x, q.z)) < 8f)) { nextLamp += 6f; continue; }
                    trailLamps.Add(q);
                    var lp = Piece(g, "TrailLantern", Vector3.zero, 0f, true, "MouraoLampiao");
                    // o braço do lampião (−Y no Blender = +Z no Unity) aponta para dentro da trilha
                    lp.transform.position = q; lp.transform.rotation = Quaternion.LookRotation(-rgt);
                    var l = new GameObject("Luz").AddComponent<Light>(); l.transform.SetParent(lp.transform, false);
                    l.transform.localPosition = new Vector3(0f, 1.38f, 0.38f);
                    l.type = LightType.Point; l.range = 7f; l.intensity = 0.9f; l.color = new Color(1f, 0.72f, 0.42f); l.shadows = LightShadows.None;
                    nLamp++; nextLamp += R(44f, 58f);
                }
                acc += seg;
            }
            log.AppendLine($"Trilha {name}: {acc:0} m, {nStone} pedras, {nLog} troncos, {nLamp} lampiões");
        }
    }
}
