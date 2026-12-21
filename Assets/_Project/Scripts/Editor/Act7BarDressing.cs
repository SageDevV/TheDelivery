using System.Text;
using TheDelivery.Act7;
using TheDelivery.FX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 7 — Interior do BAR &amp; SINUCA (x 43,2–56,8 · z 214,3–224,8 · pé-direito 4,16 m).
    /// 2026-12-10 (v2): todo o mobiliário primitivo (cilindros/caixas) saiu; entrou o kit de boteco modelado por script e assado
    /// em PBR (Blender/build_act7_bar_interior.py → packs Act7BarFurniture 4K + Act7BarSmall 2K), distribuído por ZONAS:
    ///   • SERVIÇO (oeste): balcão de azulejo com tampo de granito e apoio de pé, armário de pia, estante espelhada com
    ///     9 fileiras de garrafas, quadro de preços a giz, expositor de cigarros, placas (fiado / menores), freezer de sorvete,
    ///     tapete de borracha, 3 pendentes (um queimado, um piscando); no balcão: caixa registradora, estufa de salgados,
    ///     chopeira, kit de mesa, copos e garrafas largados pela metade, balde de gelo.
    ///   • SINUCA (centro-leste): mesa de sinuca brasileira com bolas e taco largado, luminária de 3 cúpulas (luz em cone),
    ///     porta-tacos com marcador, placa da ficha, aparador de parede com banqueta para quem assiste.
    ///   • MESAS: ferro de boteco (frente-leste e janela oeste) + plástico (fundo), caça-níquel ao lado do fliperama.
    ///   • FUNDOS: engradados de 600 ml, barris de chope, porta do banheiro interditado, relógio parado, flâmulas.
    ///   • HISTÓRIA: banqueta e cadeira tombadas, garrafa quebrada com poça, tampinhas no chão — saíram correndo.
    /// O corredor do meio (x 48,8–51,2) fica livre: é por ele que a Clear vai da porta de aço à porta dos fundos.
    /// </summary>
    public static class Act7BarDressing
    {
        private const float WallW = 43.21f, WallE = 56.79f, WallS = 214.27f, WallN = 224.79f, Ceil = 4.16f;
        private const float CounterX = 45.45f, CounterTop = 1.08f, CabinetX = 43.48f, CabinetTop = 0.90f;
        private const float TableTop = 0.73f, FeltTop = 0.795f;

        public static void Build(Transform barGroup, Act7PbrFactory.MaterialPalette pal, StringBuilder log)
        {
            var root = Act7SceneSetup.Group(barGroup, "InteriorBarDetalhado");
            int n = 0;
            if (Act7BakedKit.GetMesh("BB_Counter") == null || Act7BakedKit.GetMesh("BS_BottleRowA") == null)
            {
                log.AppendLine("Interior do bar: AVISO — packs Act7BarFurniture/Act7BarSmall ausentes (rodar Blender/build_act7_bar_interior.py)");
                return;
            }

            // ================= ZONA DE SERVIÇO (oeste)
            var svc = Act7SceneSetup.Group(root, "ZonaServico");
            n += P(svc, "BB_Counter", new Vector3(CounterX, 0f, 219.5f), 90f);
            n += P(svc, "BB_BackBarCabinet", new Vector3(CabinetX, 0f, 219.4f), 90f);
            n += OnWall(svc, "BB_BackBarShelf", new Vector3(WallW, 0f, 219.4f), Vector3.right, 1.20f);
            // 9 fileiras de garrafas nas 3 prateleiras (topo 1,30 / 1,72 / 2,14), alternando as 3 variações e o sentido
            string[] rows = { "BS_BottleRowA", "BS_BottleRowB", "BS_BottleRowC" };
            float[] shelfY = { 1.30f, 1.72f, 2.14f };
            for (int k = 0; k < 3; k++)
                for (int s = 0; s < 3; s++)
                    n += P(svc, rows[(k + s) % 3], new Vector3(WallW + 0.135f, shelfY[k], 219.4f + (s - 1) * 1.2f), (k + s) % 2 == 0 ? 90f : -90f, col: false);
            n += OnWall(svc, "BS_PriceBoard", new Vector3(WallW, 0f, 219.4f), Vector3.right, 2.80f);
            n += OnWall(svc, "BS_CigaretteRack", new Vector3(WallW, 0f, 216.55f), Vector3.right, 1.35f);
            n += OnWall(svc, "BS_SignFiado", new Vector3(WallW, 0f, 221.75f), Vector3.right, 1.85f);
            n += OnWall(svc, "BS_SignMenores", new Vector3(WallW, 0f, 221.75f), Vector3.right, 1.40f);
            n += P(svc, "BB_ChestFreezer", new Vector3(44.15f, 0f, WallS + 0.38f), 0f);
            n += P(svc, "BS_FloorMat", new Vector3(44.45f, 0f, 219.4f), 90f, col: false);
            // em cima do armário de pia (cuba em z ≈ 218,65)
            n += P(svc, "BS_GlassRack", new Vector3(CabinetX + 0.02f, CabinetTop, 217.95f), 90f, col: false);
            n += P(svc, "PortableRadio", new Vector3(CabinetX + 0.16f, CabinetTop, 220.7f), 82f, col: false);   // longe da parede: a antena não entra na prateleira de garrafas (começa a 1,20 m, 0,30 m da parede)
            n += P(svc, "BS_Beer600Empty", new Vector3(CabinetX + 0.08f, CabinetTop, 221.0f), 0f, col: false);
            n += P(svc, "BS_CopoEmpty", new Vector3(CabinetX + 0.10f, CabinetTop, 219.55f), 0f, col: false);
            // no balcão
            n += P(svc, "BS_CashRegister", new Vector3(CounterX + 0.05f, CounterTop, 217.35f), -90f, col: false);
            n += P(svc, "BS_SnackDisplay", new Vector3(CounterX + 0.1f, CounterTop, 218.45f), 90f, col: false);
            n += P(svc, "BS_TableSet", new Vector3(CounterX + 0.22f, CounterTop, 219.5f), 90f, col: false);
            n += P(svc, "BS_ChoppTap", new Vector3(CounterX - 0.02f, CounterTop, 220.45f), -90f, col: false);
            n += P(svc, "BS_IceBucket", new Vector3(CounterX + 0.05f, CounterTop, 221.85f), 30f, col: false);
            n += P(svc, "CoffeeMug", new Vector3(CounterX - 0.15f, CounterTop, 216.95f), 30f, col: false);
            // bebida largada pela metade: quem estava no balcão saiu correndo
            n += P(svc, "BS_CopoHalf", new Vector3(CounterX + 0.28f, CounterTop, 219.02f), 0f, col: false);
            n += P(svc, "BS_Beer600", new Vector3(CounterX + 0.16f, CounterTop, 219.18f), 0f, col: false);
            n += P(svc, "BS_CopoFull", new Vector3(CounterX + 0.30f, CounterTop, 220.95f), 0f, col: false);
            n += P(svc, "BS_CopoEmpty", new Vector3(CounterX + 0.24f, CounterTop, 221.18f), 0f, col: false);
            n += P(svc, "BS_Beer600Empty", new Vector3(CounterX + 0.12f, CounterTop, 221.35f), 0f, col: false);
            // banquetas na frente do balcão (a terceira tombada)
            for (int i = 0; i < 4; i++)
            {
                if (i == 2)
                {
                    var st = Act7BakedKit.Place(svc, "BB_BarStool", new Vector3(46.95f, 0.22f, 220.1f), 0f, 1f);
                    if (st != null) { st.transform.rotation = Quaternion.Euler(0f, 74f, 90f); n++; }
                    continue;
                }
                n += P(svc, "BB_BarStool", new Vector3(46.32f, 0f, 217.4f + i * 1.3f), i * 37f);
            }
            // pendentes sobre o balcão: um aceso, um queimado, um piscando
            n += P(svc, "BB_PendantLit", new Vector3(45.6f, Ceil, 217.9f), 0f, col: false, stat: false);
            n += P(svc, "BB_PendantDead", new Vector3(45.6f, Ceil, 219.5f), 0f, col: false, stat: false);
            n += P(svc, "BB_PendantLit", new Vector3(45.6f, Ceil, 221.1f), 0f, col: false, stat: false);
            Light(svc, "LuzPendenteBalcao1", new Vector3(45.6f, Ceil - 1.45f, 217.9f), new Color(1f, 0.74f, 0.42f), 5.5f, 2.6f);
            var flick = Light(svc, "LuzPendenteBalcao3", new Vector3(45.6f, Ceil - 1.45f, 221.1f), new Color(1f, 0.74f, 0.42f), 5.5f, 2.6f);
            flick.gameObject.AddComponent<FlickeringLight>();

            // ================= SINUCA (centro-leste)
            var pool = Act7SceneSetup.Group(root, "ZonaSinuca");
            Vector3 pc = new Vector3(54.0f, 0f, 219.8f);
            n += P(pool, "BB_PoolTable", pc, 90f);
            n += P(pool, "BS_PoolBalls", pc + Vector3.up * FeltTop, 90f, col: false);
            n += P(pool, "BS_CueOnTable", pc + new Vector3(0.12f, FeltTop, -0.1f), 104f, col: false);
            n += P(pool, "BB_PoolLamp", pc + Vector3.up * 2.06f, 90f, col: false, stat: false);
            // 2026-12-18: a luminária da Meshy tem a haste mais curta (±0,67 m, topo em 2,06): correntes em ±0,6 desde 2,05
            foreach (float sz in new[] { -0.6f, 0.6f })
                Act7PbrFactory.TiledBox(pool, "CorrenteLuminaria", pc + new Vector3(0f, (2.05f + Ceil) * 0.5f, sz), new Vector3(0.012f, Ceil - 2.05f, 0.012f), pal.darkIron, 1f, collider: false);
            var spot = Light(pool, "LuzSinuca", pc + Vector3.up * 1.78f, new Color(1f, 0.84f, 0.58f), 4.2f, 16f);
            spot.type = LightType.Spot; spot.spotAngle = 118f; spot.innerSpotAngle = 70f;
            spot.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
            Light(pool, "LuzSinucaRebatida", pc + Vector3.up * 2.3f, new Color(1f, 0.80f, 0.55f), 6.5f, 1.6f);
            n += OnWall(pool, "BB_CueRack", new Vector3(WallE, 0f, 222.7f), Vector3.left, 0.0f);
            n += OnWall(pool, "BS_SignSinuca", new Vector3(WallE, 0f, 217.95f), Vector3.left, 1.45f);
            n += OnWall(pool, "BB_DrinkLedge", new Vector3(WallE, 0f, 220.2f), Vector3.left, 0.70f);
            n += P(pool, "BB_BarStool", new Vector3(56.15f, 0f, 220.75f), 20f);
            n += P(pool, "BS_CopoHalf", new Vector3(56.62f, 1.06f, 219.85f), 0f, col: false);
            n += P(pool, "BS_Beer600Empty", new Vector3(56.64f, 1.06f, 219.6f), 0f, col: false);
            n += P(pool, "BS_TableSet", new Vector3(56.62f, 1.06f, 220.75f), -90f, col: false);

            // ================= MESAS
            var tables = Act7SceneSetup.Group(root, "ZonaMesas");
            // frente-leste: mesa de ferro com 3 cadeiras
            Vector3 t1 = new Vector3(52.45f, 0f, 216.0f);
            n += P(tables, "BB_MetalTable", t1, 8f);
            n += P(tables, "BB_MetalChair", t1 + new Vector3(-0.74f, 0f, 0.05f), 96f);
            n += P(tables, "BB_MetalChair", t1 + new Vector3(0.76f, 0f, -0.06f), -80f);
            n += P(tables, "BB_MetalChair", t1 + new Vector3(0.05f, 0f, 0.80f), 172f);
            n += P(tables, "BS_TableSet", t1 + new Vector3(0.12f, TableTop, 0.18f), 8f, col: false);
            n += P(tables, "BS_IceBucket", t1 + new Vector3(-0.12f, TableTop, -0.12f), 0f, col: false);
            n += P(tables, "BS_CopoHalf", t1 + new Vector3(-0.22f, TableTop, 0.14f), 0f, col: false);
            n += P(tables, "BS_CopoFull", t1 + new Vector3(0.20f, TableTop, -0.15f), 0f, col: false);
            // janela oeste: mesa de ferro de dois lugares
            Vector3 t2 = new Vector3(47.55f, 0f, 215.25f);
            n += P(tables, "BB_MetalTable", t2, -5f);
            n += P(tables, "BB_MetalChair", t2 + new Vector3(-0.74f, 0f, 0.02f), 90f);
            n += P(tables, "BB_MetalChair", t2 + new Vector3(0.02f, 0f, 0.78f), 186f);
            n += P(tables, "BS_TableSet", t2 + new Vector3(0.15f, TableTop, -0.12f), 0f, col: false);
            n += P(tables, "BS_CopoEmpty", t2 + new Vector3(-0.15f, TableTop, 0.12f), 0f, col: false);
            n += P(tables, "BS_Beer600Empty", t2 + new Vector3(-0.05f, TableTop, 0.18f), 0f, col: false);
            // fundo: mesa de plástico (mistura de boteco real) + cadeira caída
            Vector3 t3 = new Vector3(52.5f, 0f, 223.4f);
            n += P(tables, "PlasticTable", t3, -12f);
            n += P(tables, "PlasticChair", t3 + new Vector3(-0.85f, 0f, 0.05f), 78f);
            n += P(tables, "PlasticChair", t3 + new Vector3(0.85f, 0f, -0.05f), -102f);
            n += P(tables, "BS_Beer600", t3 + new Vector3(0.10f, TableTop, 0.08f), 0f, col: false);
            n += P(tables, "BS_CopoHalf", t3 + new Vector3(-0.14f, TableTop, -0.06f), 0f, col: false);
            n += P(tables, "BS_TableSet", t3 + new Vector3(0.05f, TableTop, -0.22f), -12f, col: false);
            n += P(tables, "FallenChair", new Vector3(51.6f, 0f, 221.6f), 63f);
            // caça-níquel ao lado do fliperama, com o brilho da tela
            n += P(tables, "BB_SlotMachine", new Vector3(56.5f, 0f, 216.95f), -90f);
            var slot = Light(tables, "LuzCacaNiquel", new Vector3(55.9f, 1.25f, 216.95f), new Color(1f, 0.25f, 0.2f), 2.6f, 1.3f);
            slot.gameObject.AddComponent<FlickeringLight>();

            // ================= FUNDOS / ESTOQUE
            var back = Act7SceneSetup.Group(root, "ZonaFundos");
            n += P(back, "BB_CrateRedFull", new Vector3(56.45f, 0f, WallN - 0.22f), 0f);
            n += P(back, "BB_CrateYellowFull", new Vector3(56.45f, 0.30f, WallN - 0.23f), 2f);
            n += P(back, "BB_CrateGreenEmpty", new Vector3(55.92f, 0f, WallN - 0.22f), -3f);
            n += P(back, "BB_CrateRedFull", new Vector3(55.92f, 0.30f, WallN - 0.22f), 1f);
            n += P(back, "BB_CrateGreenEmpty", new Vector3(55.92f, 0.60f, WallN - 0.21f), 4f);
            n += P(back, "BB_ChoppKeg", new Vector3(55.05f, 0f, WallN - 0.30f), 30f);
            n += P(back, "BB_ChoppKeg", new Vector3(54.55f, 0f, WallN - 0.32f), 110f);
            n += P(back, "BB_CrateYellowFull", new Vector3(44.0f, 0f, 222.2f), 87f);              // estoque atrás do balcão
            n += OnWall(back, "BB_WCDoor", new Vector3(47.0f, 0f, WallN), Vector3.back, 0f);
            n += OnWall(back, "BS_WallClock", new Vector3(52.6f, 0f, WallN), Vector3.back, 2.25f);
            n += OnWall(back, "BS_Pennants", new Vector3(WallE, 0f, 221.95f), Vector3.left, 2.15f);

            // ================= TETO E PAREDES
            var deco = Act7SceneSetup.Group(root, "ParedesBar");
            n += P(deco, "BB_FanMotor", new Vector3(50.0f, Ceil, 219.6f), 0f, col: false);
            var blades = Act7BakedKit.Place(deco, "BB_FanBlades", new Vector3(50.0f, Ceil - 0.47f, 219.6f), 0f, 1f, collider: false, batchStatic: false);
            if (blades != null) { blades.AddComponent<Act7SlowSpin>(); n++; }
            n += OnWall(deco, "BB_WallFan", new Vector3(52.8f, 0f, WallS), Vector3.forward, 2.55f);
            n += OnWall(deco, "BS_Calendar", new Vector3(47.0f, 0f, WallS), Vector3.forward, 1.35f);
            n += OnWall(deco, "PosterWall", new Vector3(WallE, 0f, 219.8f), Vector3.left, 1.35f);
            n += OnWall(deco, "NoticeBoard", new Vector3(48.25f, 0f, WallN), Vector3.back, 1.45f);
            n += OnWall(deco, "DeliveryAd", new Vector3(53.6f, 0f, WallN), Vector3.back, 0.9f);
            n += OnWall(deco, "ExtinguisherBox", new Vector3(WallE, 0f, 224.2f), Vector3.left, 1.05f);
            n += OnWall(deco, "WallOutlet", new Vector3(WallE, 0f, 217.0f), Vector3.left, 0.32f);
            n += OnWall(deco, "WallVent", new Vector3(51.8f, 0f, WallN), Vector3.back, 3.3f);
            n += OnWall(deco, "MeterBox", new Vector3(WallW, 0f, 215.2f), Vector3.right, 1.5f);

            // ================= CHÃO
            var floor = Act7SceneSetup.Group(root, "ChaoBar");
            n += P(floor, "FV_GasCylinder", new Vector3(43.6f, 0f, 221.75f), 0f);
            n += P(floor, "Broom", new Vector3(56.55f, 0f, 215.0f), -90f, col: false);
            n += P(floor, "Jerrycan", new Vector3(48.35f, 0f, 224.4f), 20f);
            n += P(floor, "TrashBags", new Vector3(47.95f, 0f, 224.25f), 160f);
            n += P(floor, "BS_BottleCaps", new Vector3(47.05f, 0.002f, 219.0f), 15f, col: false);
            n += P(floor, "BS_BottleCaps", new Vector3(52.3f, 0.002f, 222.2f), 140f, col: false);
            n += P(floor, "BS_BrokenBottle", new Vector3(52.0f, 0.002f, 220.75f), 35f, col: false);
            n += P(floor, "Litter", new Vector3(52.2f, 0.01f, 218.4f), 40f, col: false);
            log.AppendLine($"Interior do bar (kit Act7BarFurniture/Act7BarSmall): {n} peças em 5 zonas (serviço, sinuca, mesas, fundos, paredes)");
        }

        private static int P(Transform parent, string mesh, Vector3 pos, float yaw, bool col = true, bool stat = true)
            => Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: col, batchStatic: stat) != null ? 1 : 0;

        private static Light Light(Transform parent, string name, Vector3 p, Color c, float range, float intensity)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.position = p;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = intensity; l.shadows = LightShadows.None;
            return l;
        }

        /// <summary>Peça do kit rente à parede interna (normal n aponta para dentro do bar), base na altura dada.</summary>
        private static int OnWall(Transform parent, string mesh, Vector3 wallPoint, Vector3 n, float bottomY)
        {
            var m = Act7BakedKit.GetMesh(mesh);
            if (m == null) return 0;
            float yaw = Mathf.Atan2(n.x, n.z) * Mathf.Rad2Deg;
            var rot = Quaternion.Euler(0f, yaw, 0f);
            var b = m.bounds;
            Vector3 target = new Vector3(wallPoint.x, bottomY, wallPoint.z) + n * 0.005f;
            Vector3 pos = target - rot * new Vector3(b.center.x, b.min.y, b.min.z);
            return Act7BakedKit.Place(parent, mesh, pos, yaw, 1f, collider: false) != null ? 1 : 0;
        }
    }
}
