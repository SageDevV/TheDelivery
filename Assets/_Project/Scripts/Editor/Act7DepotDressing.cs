using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 7 — DEPÓSITO / FERRO-VELHO LOTE 04 (x 18–84 · z 262–338). 2026-12-10: o pátio deixou de ser um terreno com peças
    /// soltas (3 cópias do mesmo contêiner do navio, tambores/caixas/paletes repetidos) e virou um ferro-velho que FUNCIONA,
    /// organizado por setores ao redor da pista de concreto central (x 45,75–54,25, livre para a fuga até o portão 0413):
    ///   • ENTRADA / BALANÇA: balança rodoviária na pista + guarita de pesagem com painel de LED, placa "todo caminhão
    ///     passa na balança", letreiro principal pintado no muro oeste.
    ///   • OFICINA (oeste, sob cobertura metálica): ônibus sucateado alinhado, gerador + cabos (fusível), tanque diesel,
    ///     bancada com painel de ferramentas, guincho girafa com motor, gaiola de cilindros, parede de pneus (esconderijo).
    ///   • BAIAS DE TRIAGEM (oeste-norte): 4 baias de concreto com placa — FERRO, ALUMÍNIO (fardos), COBRE, SUCATA MISTA.
    ///   • CAÇAMBAS + FILA DE DESMONTE (centro-oeste): caçamba de entulho e de sucata; 2 carros aguardando desmonte.
    ///   • PRENSADOS (leste-sul): 3 pilhas de carros prensados de alturas diferentes junto ao muro, ao lado da caixa d'água.
    ///   • CONTÊINERES (leste): azul e vermelho no chão, verde empilhado por cima.
    ///   • EXPEDIÇÃO (nordeste, junto à grade do portão): 2 estantes porta-palete carregadas + empilhadeira.
    /// Kit: Blender/build_act7_depot.py → packs Act7DepotContainers / Act7DepotMachines / Act7DepotBays / Act7DepotProps.
    /// </summary>
    public static class Act7DepotDressing
    {
        private const float WallW = 18.24f, WallE = 83.76f, WallS = 262.24f;
        private const float LaneW = 45.75f, LaneE = 54.25f;
        private static int missing;
        private static readonly List<string> MissingNames = new List<string>();

        public static void Build(Transform zone3, Act7PbrFactory.MaterialPalette pal, StringBuilder log)
        {
            if (Act7BakedKit.GetMesh("DP_Container20A") == null || Act7BakedKit.GetMesh("DP_FillFerro") == null)
            {
                log.AppendLine("Ferro-velho: AVISO — packs Act7Depot* ausentes (rodar Blender/build_act7_depot.py)");
                return;
            }
            missing = 0; MissingNames.Clear();
            var root = Act7SceneSetup.Group(zone3, "FerroVelhoOrganizado");
            int n = 0;

            // ================= ENTRADA / BALANÇA
            var scale = Act7SceneSetup.Group(root, "SetorBalanca");
            n += PC(scale, "DP_Weighbridge", 50.0f, 276.0f, 0f);
            n += PC(scale, "DP_ScaleKiosk", 55.95f, 276.0f, -90f);
            Light(scale, "LuzGuaritaBalanca", new Vector3(55.2f, 2.35f, 275.8f), new Color(1.0f, 0.86f, 0.62f), 7f, 3.2f);
            Light(scale, "BrilhoPainelLED", new Vector3(54.4f, 2.2f, 277.4f), new Color(1.0f, 0.12f, 0.06f), 3.2f, 1.4f);
            n += OnWall(scale, "DP_SignPesagem", new Vector3(57.6f, 0f, WallS), Vector3.forward, 1.55f);
            n += OnWall(scale, "DP_SignMain", new Vector3(WallW, 0f, 271.0f), Vector3.right, 2.25f);
            n += OnWall(scale, "DP_WallFlood", new Vector3(WallW, 0f, 271.0f), Vector3.right, 3.95f);
            Spot(scale, "RefletorLetreiro", new Vector3(18.75f, 3.85f, 271.0f), new Vector3(52f, 90f, 0f), new Color(0.86f, 0.92f, 1.0f), 9f, 80f, 6f);

            // faixas amarelas de borda da pista (interrompidas na balança)
            // (interrompidas também no monte de sucata, que tomou o meio da pista)
            foreach (float x in new[] { LaneW + 0.18f, LaneE - 0.18f })
            {
                Act7PbrFactory.TiledBox(scale, "FaixaPista", new Vector3(x, 0.024f, 267.6f), new Vector3(0.12f, 0.01f, 6.4f), pal.hazardYellow, 0.5f, collider: false);
                Act7PbrFactory.TiledBox(scale, "FaixaPista", new Vector3(x, 0.024f, 290.4f), new Vector3(0.12f, 0.01f, 17.4f), pal.hazardYellow, 0.5f, collider: false);
                Act7PbrFactory.TiledBox(scale, "FaixaPista", new Vector3(x, 0.024f, 323.1f), new Vector3(0.12f, 0.01f, 22.4f), pal.hazardYellow, 0.5f, collider: false);
            }

            // ================= OFICINA COBERTA (oeste)
            var shop = Act7SceneSetup.Group(root, "SetorOficina");
            float[] colZ = { 284.8f, 291.6f, 298.4f, 305.2f };
            foreach (float cx in new[] { 18.7f, 35.0f })
            {
                foreach (float cz in colZ)
                    Act7PbrFactory.TiledBox(shop, "PilarGalpao", new Vector3(cx, 2.3f, cz), new Vector3(0.20f, 4.6f, 0.20f), pal.darkIron, 0.8f);
                Act7PbrFactory.TiledBox(shop, "VigaGalpao", new Vector3(cx, 4.68f, 295.0f), new Vector3(0.18f, 0.32f, 20.8f), pal.rustedIron, 0.6f, collider: false);
            }
            foreach (float cz in colZ)
                Act7PbrFactory.TiledBox(shop, "TesouraGalpao", new Vector3(26.85f, 4.70f, cz), new Vector3(16.5f, 0.28f, 0.16f), pal.rustedIron, 0.6f, collider: false);
            for (int i = 0; i < 6; i++)
                Act7PbrFactory.TiledBox(shop, "TercaGalpao", new Vector3(19.6f + i * 3.0f, 4.88f, 295.0f), new Vector3(0.10f, 0.08f, 21.2f), pal.darkIron, 0.8f, collider: false);
            Act7PbrFactory.TiledBox(shop, "TelhaGalpao", new Vector3(26.85f, 4.95f, 295.0f), new Vector3(17.6f, 0.05f, 22.0f), pal.corrugatedTin, 0.35f, collider: false);
            n += PC(shop, "DP_ShedLamp", 24.0f, 290.0f, 0f, 4.86f, col: false, alignTop: true);
            n += PC(shop, "DP_ShedLamp", 24.0f, 300.0f, 0f, 4.86f, col: false, alignTop: true);
            n += PC(shop, "DP_ShedLamp", 31.5f, 295.0f, 0f, 4.86f, col: false, alignTop: true);
            Light(shop, "LuzGalpaoA", new Vector3(24.0f, 3.95f, 290.0f), new Color(1.0f, 0.80f, 0.52f), 11f, 7.5f);
            Light(shop, "LuzGalpaoB", new Vector3(24.0f, 3.95f, 300.0f), new Color(1.0f, 0.80f, 0.52f), 11f, 6.0f).gameObject.AddComponent<TheDelivery.FX.FlickeringLight>();
            Light(shop, "LuzGalpaoC", new Vector3(31.5f, 3.95f, 295.0f), new Color(1.0f, 0.80f, 0.52f), 12f, 7.0f);
            n += OnWall(shop, "DP_Workbench", new Vector3(WallW, 0f, 301.6f), Vector3.right, 0f, col: true);
            n += PC(shop, "DP_EngineHoist", 21.9f, 292.2f, 90f);
            n += OnWall(shop, "DP_GasCage", new Vector3(WallW, 0f, 304.3f), Vector3.right, 0f, col: true);
            n += OnWall(shop, "DP_SignEPI", new Vector3(WallW, 0f, 298.6f), Vector3.right, 1.55f);
            n += PC(shop, "DP_TireWall", 23.5f, 296.0f, 90f);
            n += P(shop, "TireStack", new Vector3(21.2f, 0f, 286.4f), 0f);
            n += P(shop, "DieselTank", new Vector3(20.3f, 0f, 289.4f), 90f);
            n += P(shop, "GenSet", new Vector3(33.2f, 0f, 290.6f), 90f);
            n += P(shop, "GroundCables", new Vector3(31.0f, 0.01f, 292.4f), 90f, col: false);
            n += P(shop, "CableReel", new Vector3(33.7f, 0f, 300.2f), 0f);
            n += P(shop, "OilStain", new Vector3(33.0f, 0.015f, 290.4f), 30f, col: false);
            n += P(shop, "OilStain", new Vector3(21.9f, 0.015f, 291.4f), 110f, col: false);

            // ================= BAIAS DE TRIAGEM (oeste-norte)
            var bays = Act7SceneSetup.Group(root, "SetorBaias");
            float bayDepth = 5.2f;
            foreach (float z in new[] { 308.0f, 314.0f, 320.0f, 326.0f, 332.0f })
                Act7PbrFactory.TiledBox(bays, "ParedeBaia", new Vector3(WallW + bayDepth / 2f, 1.0f, z), new Vector3(bayDepth, 2.0f, 0.30f), pal.rawConcrete, 0.45f);
            foreach (float z in new[] { 308.0f, 314.0f, 320.0f, 326.0f, 332.0f })
                Act7PbrFactory.TiledBox(bays, "CantoneiraBaia", new Vector3(WallW + bayDepth - 0.02f, 0.6f, z), new Vector3(0.06f, 1.2f, 0.34f), pal.hazardYellow, 0.6f, collider: false);
            (string fill, string label, float z)[] B =
            {
                ("DP_FillFerro", "DP_LabelFerro", 311.0f), ("DP_FillAluminio", "DP_LabelAluminio", 317.0f),
                ("DP_FillCobre", "DP_LabelCobre", 323.0f), ("DP_FillMista", "DP_LabelMista", 329.0f),
            };
            foreach (var b in B)
            {
                n += PC(bays, b.fill, WallW + 2.45f, b.z, 90f);
                n += OnWall(bays, b.label, new Vector3(WallW, 0f, b.z), Vector3.right, 2.40f);
            }
            n += OnWall(bays, "DP_WallFlood", new Vector3(WallW, 0f, 320.0f), Vector3.right, 3.70f);
            Spot(bays, "RefletorBaias", new Vector3(18.75f, 3.60f, 320.0f), new Vector3(42f, 90f, 0f), new Color(0.84f, 0.90f, 1.0f), 16f, 105f, 9f);

            // ================= CAÇAMBAS (centro-oeste, encostadas na pista)
            var bins = Act7SceneSetup.Group(root, "SetorCacambas");
            n += PC(bins, "DP_CacambaEntulho", 42.7f, 283.2f, 90f);
            n += PC(bins, "DP_CacambaSucata", 42.7f, 289.2f, -90f);

            // ================= PRENSADOS (leste-sul, junto ao muro)
            var crush = Act7SceneSetup.Group(root, "SetorPrensados");
            n += PC(crush, "DP_CrushedStackA", 81.7f, 279.2f, 90f);
            n += PC(crush, "DP_CrushedStackB", 81.7f, 284.6f, -90f);
            n += PC(crush, "DP_CrushedStackC", 81.7f, 290.0f, 90f);

            // ================= CONTÊINERES (leste)
            var cont = Act7SceneSetup.Group(root, "SetorConteineres");
            n += PC(cont, "DP_Container20A", 81.5f, 313.5f, -90f);
            n += PC(cont, "DP_Container20B", 81.5f, 319.8f, -90f);
            n += PC(cont, "DP_Container20C", 81.5f, 316.65f, 90f, 2.59f);
            n += OnWall(cont, "DP_SignForklift", new Vector3(WallE, 0f, 308.6f), Vector3.left, 1.60f);

            // ================= EXPEDIÇÃO (nordeste, junto à grade do portão)
            var exp = Act7SceneSetup.Group(root, "SetorExpedicao");
            n += PC(exp, "DP_PalletRackA", 64.0f, 336.55f, 180f);
            n += PC(exp, "DP_PalletRackB", 67.15f, 336.55f, 180f);
            n += PC(exp, "DP_Forklift", 64.0f, 331.9f, 0f);
            n += P(exp, "OilStain", new Vector3(64.1f, 0.015f, 331.0f), 0f, col: false);
            n += P(exp, "PlankPile", new Vector3(61.0f, 0f, 312.0f), 90f);

            n += BuildLevel2(root, pal);

            log.AppendLine($"Ferro-velho organizado (kit Act7Depot*): {n} peças em 12 setores" + (missing > 0 ? $" — AVISO: {missing} malha(s) ausente(s): {string.Join(", ", MissingNames)}" : ""));
        }

        /// <summary>
        /// 2026-12-11 — LEVEL DESIGN (nível 2). O pátio deixou de ser uma pista reta e aberta da entrada até o portão:
        ///   • MONTE DE SUCATA no meio da pista (12 × 11 × 4,4 m) + GUINDASTE DE ELETROÍMÃ ao lado: corta a linha de visão
        ///     entrada→portão, é o marco do pátio (vê-se de qualquer setor) e cria um LAÇO — dá para rodear o monte pelos
        ///     dois lados (passagem estreita entre monte e carros a oeste; sob a lança, entre monte e esteiras, a leste).
        ///   • LABIRINTO DE PRENSADOS (leste-sul): 4 fileiras de carros prensados de 2,3 m (bloqueiam a visão) com corredores
        ///     de 4–5 m DESENCONTRADOS e uma travessa no meio; a caixa d'água foi para o canto.
        ///   • BECO DOS CONTÊINERES (leste): contêiner 40' paralelo aos de 20' forma um corredor de 7,5 m até o portão.
        ///   • ABRIGO NO CONTÊINER ABERTO (nordeste): alguém dormia ali (colchão, velas ainda acesas, lona) — esconderijo
        ///     atrás da lona. A vela acesa diz que tem gente por perto.
        ///   • CERCAS IMPROVISADAS: bolsão sudoeste (motores/rodas/radiadores) com um painel faltando (laço com a oficina),
        ///     corredor das baias separado da pista, gaiola das baterias.
        /// </summary>
        private static int BuildLevel2(Transform root, Act7PbrFactory.MaterialPalette pal)
        {
            int n = 0;
            // ================= MONTE + GUINDASTE (centro)
            var heap = Act7SceneSetup.Group(root, "SetorMonteGuindaste");
            var hg = PG(heap, "DP_ScrapHeap", 49.5f, 305.5f, 0f, col: false);
            if (hg != null)
            {
                n++;
                var b = hg.GetComponent<MeshFilter>().sharedMesh.bounds;
                var bc = hg.AddComponent<BoxCollider>();
                bc.center = new Vector3(b.center.x, 1.7f, b.center.z);
                bc.size = new Vector3(b.size.x - 2.4f, 3.4f, b.size.z - 2.4f);
            }
            var crane = Pivot(heap, "DP_MagnetCrane", new Vector3(61.8f, 0f, 305.5f), -90f);
            if (crane != null)
            {
                n++;
                var bc = crane.AddComponent<BoxCollider>();      // só esteiras + casa: a lança fica livre por baixo
                bc.center = new Vector3(0f, 1.3f, -0.6f);
                bc.size = new Vector3(4.5f, 2.6f, 4.3f);
                var cab = crane.AddComponent<BoxCollider>();
                cab.center = new Vector3(-1.0f, 3.1f, 0.55f);
                cab.size = new Vector3(1.2f, 4.0f, 1.6f);
            }
            Light(heap, "GiroflexGuindaste", new Vector3(61.2f, 5.55f, 304.5f), new Color(1.0f, 0.45f, 0.08f), 7f, 1.3f);
            Light(heap, "LuzCabineGuindaste", new Vector3(61.2f, 4.3f, 304.5f), new Color(0.75f, 0.85f, 1.0f), 3.5f, 0.6f);
            // farol de trabalho preso na lança, apontado para o monte
            Spot(heap, "FarolLancaGuindaste", new Vector3(58.8f, 5.05f, 305.8f), new Vector3(20f, -90f, 0f), new Color(0.92f, 0.94f, 1.0f), 16f, 64f, 7f);

            // ================= LABIRINTO DE PRENSADOS (leste-sul)
            var maze = Act7SceneSetup.Group(root, "SetorLabirintoPrensados");
            n += Row(maze, "DP_CarRowA", 63.0f, 275.0f, 90f);
            n += Row(maze, "DP_CarRowD", 69.5f, 285.5f, 90f);
            n += Row(maze, "DP_CarRowB", 75.6f, 272.4f, 90f);
            n += Row(maze, "DP_CarRowC", 75.6f, 290.2f, -90f);
            Light(maze, "LuzLabirinto", new Vector3(72.6f, 4.6f, 281.6f), new Color(0.80f, 0.86f, 1.0f), 13f, 3.2f);

            // ================= BECO DOS CONTÊINERES + ABRIGO
            var alley = Act7SceneSetup.Group(root, "SetorBecoConteineres");
            n += PC(alley, "DP_Container40", 71.5f, 316.1f, 90f);
            var open = Pivot(alley, "DP_ContainerOpen", new Vector3(78.0f, 0f, 331.0f), 0f);
            if (open != null)
            {
                n++;
                var mc = open.AddComponent<MeshCollider>();
                mc.sharedMesh = open.GetComponent<MeshFilter>().sharedMesh;
            }
            // tocos de vela acesos no caixote (78,45 · 331,8): alguém esteve aqui agora há pouco
            var candle = Light(alley, "VelaAbrigo", new Vector3(78.45f, 0.72f, 331.75f), new Color(1.0f, 0.62f, 0.28f), 3.2f, 0.75f);
            candle.gameObject.AddComponent<TheDelivery.FX.FlickeringLight>();

            // ================= CERCAS IMPROVISADAS
            var fences = Act7SceneSetup.Group(root, "SetorCercas");
            // bolsão sudoeste: 3 painéis + um vão (x 22,5–26,5) que leva para debaixo da cobertura da oficina
            n += PC(fences, "DP_FenceZincA", 20.5f, 283.3f, 0f);
            n += PC(fences, "DP_FencePallet", 28.5f, 283.3f, 0f);
            n += PC(fences, "DP_FenceMesh", 32.5f, 283.3f, 180f);
            // corredor das baias separado da pista (dois painéis com passagem no meio)
            n += PC(fences, "DP_FenceMesh", 36.2f, 321.0f, 90f);
            n += PC(fences, "DP_FencePallet", 36.2f, 328.6f, -90f);
            // gaiola das baterias
            n += PC(fences, "DP_FenceMesh", 61.5f, 318.0f, 0f);
            n += PC(fences, "DP_FenceMesh", 63.55f, 320.0f, 90f);

            // ================= PEÇAS ÚNICAS DE COMPOSIÇÃO
            var comp = Act7SceneSetup.Group(root, "SetorComposicao");
            n += PC(comp, "DP_EnginePile", 27.0f, 270.2f, 15f);
            n += PC(comp, "DP_RimPile", 31.6f, 276.6f, 0f);
            n += PC(comp, "DP_RadiatorStack", 23.0f, 277.2f, 90f);
            n += PC(comp, "DP_CatadorCart", 37.2f, 267.2f, 35f);
            n += PC(comp, "DP_BatteryPallet", 61.4f, 320.4f, 180f);
            n += PC(comp, "DP_CableCoils", 24.6f, 319.1f, 90f);
            return n;
        }

        private static int Row(Transform parent, string mesh, float x, float z, float yaw)
        {
            var go = PG(parent, mesh, x, z, yaw, col: false);
            if (go == null) return 0;
            var b = go.GetComponent<MeshFilter>().sharedMesh.bounds;
            var bc = go.AddComponent<BoxCollider>();
            bc.center = new Vector3(b.center.x, 1.15f, 0f);
            bc.size = new Vector3(b.size.x - 0.3f, 2.3f, 1.9f);
            return 1;
        }

        private static GameObject PG(Transform parent, string mesh, float x, float z, float yaw, bool col = true)
        {
            var m = Act7BakedKit.GetMesh(mesh);
            if (m == null) { missing++; MissingNames.Add(mesh); return null; }
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var b = m.bounds;
            Vector3 pos = new Vector3(x, 0f, z) - rot * new Vector3(b.center.x, b.min.y, b.center.z);
            return Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: col);
        }

        private static GameObject Pivot(Transform parent, string mesh, Vector3 pos, float yaw)
        {
            if (Act7BakedKit.GetMesh(mesh) == null) { missing++; MissingNames.Add(mesh); return null; }
            return Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: false);
        }

        private static int P(Transform parent, string mesh, Vector3 pos, float yaw, bool col = true)
        {
            if (Act7BakedKit.GetMesh(mesh) == null) { missing++; MissingNames.Add(mesh); return 0; }
            return Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: col) != null ? 1 : 0;
        }

        /// <summary>Peça centrada pela caixa da malha em (x, z); base (ou topo, se alignTop) na altura y.</summary>
        private static int PC(Transform parent, string mesh, float x, float z, float yaw, float y = 0f, bool col = true, bool alignTop = false)
        {
            var m = Act7BakedKit.GetMesh(mesh);
            if (m == null) { missing++; MissingNames.Add(mesh); return 0; }
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var b = m.bounds;
            Vector3 pos = new Vector3(x, y, z) - rot * new Vector3(b.center.x, alignTop ? b.max.y : b.min.y, b.center.z);
            return Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: col) != null ? 1 : 0;
        }

        /// <summary>Peça do kit rente ao muro (n aponta para dentro do pátio), base na altura dada.</summary>
        private static int OnWall(Transform parent, string mesh, Vector3 wallPoint, Vector3 n, float bottomY, bool col = false)
        {
            var m = Act7BakedKit.GetMesh(mesh);
            if (m == null) { missing++; MissingNames.Add(mesh); return 0; }
            float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var b = m.bounds;
            Vector3 target = new Vector3(wallPoint.x, bottomY, wallPoint.z) + n * 0.01f;
            Vector3 pos = target - rot * new Vector3(b.center.x, b.min.y, b.min.z);
            return Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: col) != null ? 1 : 0;
        }

        private static Light Light(Transform parent, string name, Vector3 p, Color c, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        private static Light Spot(Transform parent, string name, Vector3 p, Vector3 euler, Color c, float range, float angle, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(p, Quaternion.Euler(euler));
            var l = go.AddComponent<Light>();
            l.type = LightType.Spot; l.color = c; l.range = range; l.spotAngle = angle; l.innerSpotAngle = angle * 0.55f;
            l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }
    }
}
