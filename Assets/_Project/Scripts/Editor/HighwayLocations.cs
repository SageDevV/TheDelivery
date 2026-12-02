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
    ///     quadro de luz (GERAL sem fusível), 6 casas: a 7 acesa (interfone, a moradora na janela), a 3 vazia/aberta (o mapa).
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
            Ref("phoneModel", AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Models/Cellphone.fbx"));

            // ------------------------------------------------ VILA (abandonada)
            var village = Site(root, "Vila_SaoBento", s.village, s.villageYaw);
            var vr = BuildVillage(village, scene);
            Ref("jerrycanUse", vr.canUse); Ref("jerrycanInVillage", vr.can); Ref("lenin", vr.lenin); Ref("leninSpawn", vr.spawn);
            Ref("villageEntry", vr.entry); Ref("truckTicking", vr.ticking);

            // ------------------------------------------------ ESTAÇÃO DA TORRE
            var station = Site(root, "Estacao_MorroDoFacho", s.station, s.stationYaw);
            var sr = BuildStation(station);
            Ref("mugUse", sr.mugUse); Ref("stationNoteUse", sr.noteUse); Ref("stationNote", sr.note); Ref("signalSpot", sr.signal);
            Ref("stationEntry", sr.entry); Ref("cityLights", sr.city); Ref("moon", moon);

            // ------------------------------------------------ o carro na ponte: tampa do tanque, porta, o Lenin na beira da estrada
            var carObj = so.FindProperty("car").objectReferenceValue as DrivableCar;
            var bridge = so.FindProperty("bridgeStop").objectReferenceValue as Transform;
            if (carObj != null && bridge != null) BuildEscape(root, so, carObj, bridge, Ref);
            else log.AppendLine("FUGA? sem carro/ponte no diretor");

            // ------------------------------------------------ trilhas (terra batida): condomínio → torre → vila → condomínio
            var gTrail = Group(root, "Trilhas");
            Vector3 condoBack = cr.exit, stEntry = sr.entry.position;
            var t0 = new List<Vector3> { condoBack, Vector3.Lerp(condoBack, stEntry, 0.3f) + new Vector3(6, 0, -34), Vector3.Lerp(condoBack, stEntry, 0.65f) + new Vector3(-10, 0, -40), stEntry };
            var t1 = new List<Vector3> { condoBack, Vector3.Lerp(condoBack, vr.condoSide, 0.35f) + new Vector3(8, 0, -10), Vector3.Lerp(condoBack, vr.condoSide, 0.7f) + new Vector3(-6, 0, 6), vr.condoSide };
            var t2 = new List<Vector3> { vr.entry.position, Vector3.Lerp(vr.entry.position, stEntry, 0.33f) + new Vector3(10, 0, 4), Vector3.Lerp(vr.entry.position, stEntry, 0.66f) + new Vector3(-8, 0, -6), stEntry };
            TrailStrip(gTrail, "Trilha_CondoTorre", t0, 1.7f);
            TrailStrip(gTrail, "Trilha_CondoVila", t1, 1.7f);
            TrailStrip(gTrail, "Trilha_VilaTorre", t2, 1.5f);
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
                TrailStrip(gTrail, "Acesso_Condominio", acc, 3.4f);
                log.AppendLine($"Acesso ao condomínio: {best:0} m da estrada até a frente do portão.");
            }

            // ------------------------------------------------ sons e falas
            AudioClip A(string n) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/{n}.wav"); if (c == null) log.AppendLine("SOM? " + n); return c; }
            AudioClip P(string n) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>($"Assets/_Project/SoundEffects/{n}"); if (c == null) log.AppendLine("SOM? " + n); return c; }
            Ref("rainCarLoop", A("HwyRainCarLoop")); Ref("engineDie", A("HwyEngineSputterDie")); Ref("carRadioStatic", A("HwyRadioStaticLoop"));
            Ref("coastLoop", A("HwyNightCoastLoop")); Ref("villageLoop", A("HwyVillageLoop")); Ref("stationLoop", A("HwyStationLoop")); Ref("hillLoop", A("HwyDawnWind"));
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
            foreach (var g in new[] { "Condo", "Village", "Station", "Tower", "Extra", "CondoArch", "CondoProps", "CondoExtra" })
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
                ["Dirt"] = Build(new Spec { name = "HwyDirtPath", kind = Kind.Concrete, meters = 4f, a = C(0.24f, 0.19f, 0.13f), b = C(0.17f, 0.13f, 0.09f), smooth = 0.05f, seed = 72 }),
                ["Paving"] = Build(new Spec { name = "HwyCondoPaving", kind = Kind.Pavers, meters = 2f, tile = 0.2f, tileH = 0.1f, a = C(0.40f, 0.38f, 0.36f), b = C(0.32f, 0.30f, 0.29f), groutColor = C(0.2f, 0.2f, 0.19f), smooth = 0.25f, seed = 73 }),
            };
            flat["Glass"] = Plain("HwyWindowDark", new Color(0.03f, 0.04f, 0.05f), 0.92f);
            flat["Lit"] = Plain("HwyWindowLit", new Color(0.9f, 0.7f, 0.42f, 0.35f), 0.3f, new Color(0.55f, 0.34f, 0.16f));
            Transparent(flat["Lit"]);   // vidro iluminado: dá para ver a moradora contra a luz da sala
            flat["Frame"] = Plain("HwyFrameWhite", new Color(0.72f, 0.71f, 0.68f), 0.3f);
            flat["DoorWood"] = flat["Wood"];
            flat["Water"] = Plain("HwyRiverWater", new Color(0.012f, 0.02f, 0.025f), 0.95f);
            flat["CityLit"] = Plain("HwyCityLights", new Color(1f, 0.8f, 0.5f), 0.2f, new Color(16f, 11f, 5.4f));
            flat["CityDark"] = Plain("HwyCityBlocks", new Color(0.05f, 0.05f, 0.06f), 0.1f);
            AssetDatabase.SaveAssets();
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

        private static Material Plain(string name, Color c, float smooth, Color? emission = null)
        {
            string path = $"Assets/_Project/Materials/Highway/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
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
                for (int i = 0; i < hs.winX.Length; i++) Pane(new Vector3(hs.winX[i], 1.55f, -D / 2 + th / 2), 0, 1.2f, 1.1f, hs.lit && i == 0, Vector3.back);
                Pane(new Vector3(0, 1.55f, D / 2 - th / 2), 0, 1.0f, 0.9f, false, Vector3.forward);
                Pane(new Vector3(-W / 2 + th / 2, 1.55f, 0), 90, 1.0f, 0.9f, false, Vector3.left);
                Pane(new Vector3(W / 2 - th / 2, 1.55f, 0), 90, 1.0f, 0.9f, hs.lit, Vector3.right);
            }
            if (hs.condo)
            {
                // batente + alisares + soleira, e a folha almofadada (fechada, ou aberta para dentro na casa vazia)
                Piece(g, "DoorFrame", new Vector3(hs.doorX, 0f, -D / 2 + th), 0f, false);
                var leaf = Piece(g, "DoorLeaf", new Vector3(hs.doorX - 0.48f, 0.01f, -D / 2 + th / 2), hs.open ? -94f : 0f, true, hs.open ? "PortaAberta" : "Porta");
                if (hs.open) leaf.transform.localPosition += new Vector3(0f, 0f, 0.05f);
            }
            else if (!hs.open)   // porta fechada
                Part(g, "Porta", new Vector3(hs.doorX, 1.05f, -D / 2 + th / 2), new Vector3(0.98f, 2.1f, 0.06f), "Wood");
            else            // porta aberta, encostada
            {
                var dp = Part(g, "PortaAberta", new Vector3(hs.doorX - 0.5f + 0.03f, 1.05f, -D / 2 + th + 0.48f), new Vector3(0.05f, 2.1f, 0.96f), "Wood");
                dp.transform.localRotation = Quaternion.Euler(0, 18f, 0);
            }
            // forro + telhado
            Part(h, "Laje", new Vector3(0, y0 + H + 0.06f, 0), new Vector3(W, 0.12f, D), "Concrete");
            if (hs.gable)
            {
                float rise = D * 0.22f, half = D / 2 + 0.45f, ang = Mathf.Atan2(rise, D / 2) * Mathf.Rad2Deg, len = half / Mathf.Cos(ang * Mathf.Deg2Rad);
                float yb = y0 + H + 0.12f;
                Part(h, "TelhadoA", new Vector3(0, yb + rise / 2, -half / 2 + 0.22f), new Vector3(W + 0.7f, 0.1f, len), hs.roof, 0, true, -ang);
                Part(h, "TelhadoB", new Vector3(0, yb + rise / 2, half / 2 - 0.22f), new Vector3(W + 0.7f, 0.1f, len), hs.roof, 0, true, ang);
                if (hs.condo)
                {
                    // oitão inteiriço (prisma triangular) + cumeeira de telha
                    foreach (float sx in new[] { -W / 2 + th / 2, W / 2 - th / 2 })
                    {
                        var oi = new GameObject("Oitao"); oi.transform.SetParent(h, false); oi.transform.localPosition = new Vector3(sx, yb, 0);
                        oi.AddComponent<MeshFilter>().sharedMesh = GableMesh(D, rise, th);
                        oi.AddComponent<MeshRenderer>().sharedMaterial = flat[hs.wall];
                    }
                    Part(h, "Cumeeira", new Vector3(0, yb + rise + 0.03f, 0), new Vector3(W + 0.76f, 0.11f, 0.34f), hs.roof, 0, false);
                }
                else
                    for (int k = 0; k < 5; k++)   // oitões (empilhados)
                    {
                        float f = (k + 0.5f) / 5f, wd = D * (1f - f);
                        foreach (float sx in new[] { -W / 2 + th / 2, W / 2 - th / 2 })
                            Part(h, "Oitao", new Vector3(sx, yb + rise * f, 0), new Vector3(th, rise / 5f + 0.01f, wd), hs.wall, 0, false);
                    }
            }
            else
            {
                float ang = 9f;
                Part(h, "TelhadoZinco", new Vector3(0, y0 + H + 0.45f, 0), new Vector3(W + 0.8f, 0.06f, D + 0.9f), hs.roof, 0, true, -ang);
                // frente/fundos mais altos que as laterais: preenche o triângulo com tábuas
                Part(h, "Empena", new Vector3(0, y0 + H + 0.38f, D / 2 - th / 2), new Vector3(W, 0.75f, th), hs.wall, 0, false);
            }
            if (hs.condo)
            {
                // VARANDA: piso no nível da casa (2,1 m de fundo), degrau, duas colunas, laje com testeira, arandela e capacho
                var v = Group(h, "Varanda");
                float pz = -D / 2, dep = 2.1f;
                Part(v, "PisoVaranda", new Vector3(0, -0.03f, pz - dep / 2), new Vector3(W, 0.54f, dep), "FloorTile");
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
            public Transform gate, entry; public GameObject moradora, morador, chargingPhone;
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
            // pilares do portão + placa + câmera
            float gy = site.InverseTransformPoint(G(site, 0, -WZ)).y;
            foreach (float px in new[] { -3.5f, 3.5f }) Part(walls, "PilarPortao", new Vector3(px, gy + 1.3f, -WZ), new Vector3(0.6f, 3.2f, 0.6f), "CondoWallA");
            Piece(walls, "CondoSign", new Vector3(-9f, gy + 1.65f, -WZ - 0.12f), 180f, false);
            Piece(walls, "CCTVCam", new Vector3(-3.5f, gy + 2.55f, -WZ - 0.3f), 180f, false, "CameraSeguranca");
            Piece(walls, "CCTVCam", new Vector3(3.5f, gy + 2.55f, -WZ + 0.3f), 0f, false, "CameraSeguranca");
            // portão de correr (fecha o vão de 6 m; desliza para +X por trás do muro)
            var gate = Group(site, "PortaoDeCorrer"); gate.localPosition = new Vector3(5.7f, gy, -WZ + 0.3f);   // já aberto, recolhido atrás do muro
            Piece(gate, "SlidingGate", Vector3.zero, 180f);
            r.gate = gate;
            // cancela levantada, do lado de fora, junto da guarita
            S(Piece(site, "BoomBarrier", new Vector3(-4.4f, gy, -WZ - 1.1f), 180f, true));
            // quadro de avisos na face de dentro do muro, ao lado do portão
            Piece(walls, "NoticeBoard", new Vector3(-6.2f, gy + 1.15f, -WZ + 0.11f), 0f, false);

            // rua interna: calçamento, meio-fio, calçadas de 2 m dos dois lados, bocas de lobo
            Part(site, "Calcamento", new Vector3(0, gy + 0.02f, 0), new Vector3(8f, 0.06f, 2 * WZ - 0.5f), "Paving", 0, true);
            var street = Group(site, "RuaInterna");
            foreach (int sx in new[] { -1, 1 })
            {
                Part(street, "MeioFio", new Vector3(sx * 4.07f, gy + 0.085f, 0), new Vector3(0.15f, 0.2f, 2 * WZ - 0.5f), "Concrete");
                Part(street, "Calcada", new Vector3(sx * 5.07f, gy + 0.07f, 0), new Vector3(1.85f, 0.15f, 2 * WZ - 0.5f), "Concrete");
                for (int k = 0; k < 4; k++)
                    Piece(street, "DrainGrate", new Vector3(sx * 3.62f, gy + 0.05f, -21f + k * 14f), 90f, false, "BocaDeLobo");
            }
            S(Piece(street, "TrafficSign10", new Vector3(5.2f, gy, -25.5f), 180f, true));

            // guarita (fora do muro, à esquerda do portão, porta virada para o portão)
            var booth = new GameObject("Guarita").transform; booth.SetParent(site, false);
            booth.localPosition = new Vector3(-7.5f, gy, -WZ - 3.4f);
            Part(booth, "Piso", new Vector3(0, 0.08f, 0), new Vector3(2.8f, 0.16f, 2.8f), "FloorTile");
            Wall(booth, "Frente", 0, -1.31f, 2.8f, 2.5f, 0.18f, "CondoWallA", 0, new[] { (0f, 1.8f, 1.0f, 2.1f) });
            Wall(booth, "Fundos", 0, 1.31f, 2.8f, 2.5f, 0.18f, "CondoWallA", 0, new (float, float, float, float)[0]);
            Wall(booth, "Esq", -1.31f, 0, 2.44f, 2.5f, 0.18f, "CondoWallA", 90, new (float, float, float, float)[0]);
            Wall(booth, "Dir", 1.31f, 0, 2.44f, 2.5f, 0.18f, "CondoWallA", 90, new[] { (0f, 0.95f, 0f, 2.1f) });
            Part(booth, "Laje", new Vector3(0, 2.6f, 0), new Vector3(3.4f, 0.18f, 3.4f), "Concrete");
            Part(booth, "VidroGuarita", new Vector3(0, 1.55f, -1.31f), new Vector3(1.8f, 1.1f, 0.03f), "Glass");
            Piece(booth, "WindowFrameS", new Vector3(0, 1.0f, -1.4f), 180f, false, "CaixilhoGuarita").transform.localScale = new Vector3(1.8f, 1.22f, 1f);
            Piece(booth, "CCTVCam", new Vector3(1.0f, 2.45f, -1.4f), 180f, false, "CameraSeguranca");
            r.lamps.Add(PointLight(booth, "LuzGuarita", new Vector3(0, 2.35f, 0), new Color(1f, 0.92f, 0.78f), 2.2f, 7f));
            // BANCADA ORGANIZADA (pedido 2026-12-01): o cabo do carregador passava por baixo do rádio. Agora, da esquerda
            // para a direita: rádio no canto, livro de ocorrências, e a ponta direita livre só para o celular carregar,
            // com a tomada logo acima e o cabo descendo direto da tomada para a bancada.
            const float top = 0.16f + 0.78f;   // tampo da bancada
            Piece(booth, "GuardDesk2", new Vector3(0f, 0.16f, 0.9f), 180f, true, "Bancada");
            Piece(booth, "PortableRadio", new Vector3(-0.62f, top, 1.04f), 168f, false, "Radio");
            var book = Piece(booth, "LogBook", new Vector3(-0.2f, top, 0.86f), 184f, false, "CadernoOcorrencias");
            r.logUse = Usable(book, "Ler o caderno", new Vector3(0.36f, 0.1f, 0.3f), new Vector3(0, 0.03f, 0));
            S(Piece(booth, "GuardChair", new Vector3(-0.4f, 0.16f, 0.15f), 14f, true, "Cadeira"));
            S(Piece(booth, "WaterFilter", new Vector3(-0.92f, 0.16f, -0.86f), 30f, true, "FiltroDeBarro"));
            Piece(booth, "KeyBoard", new Vector3(-1.22f, 1.35f, -0.35f), 90f, false, "QuadroDeChaves");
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
                ph.transform.localPosition = phonePos; ph.transform.localRotation = Quaternion.Euler(0, 4f, 0);
                var prs = ph.GetComponentsInChildren<Renderer>(true);
                if (prs.Length > 0)
                {
                    Bounds pb = prs[0].bounds; foreach (var q in prs) pb.Encapsulate(q.bounds);
                    float big = Mathf.Max(pb.size.x, pb.size.y, pb.size.z); if (big > 0.001f) ph.transform.localScale *= 0.15f / big;
                    // deitado na bancada: o eixo fino para cima
                    pb = prs[0].bounds; foreach (var q in prs) pb.Encapsulate(q.bounds);
                    if (pb.size.y > Mathf.Min(pb.size.x, pb.size.z) * 1.5f) ph.transform.localRotation = Quaternion.Euler(90f, 4f, 0);
                    // apoiado no tampo
                    pb = prs[0].bounds; foreach (var q in prs) pb.Encapsulate(q.bounds);
                    ph.transform.position += Vector3.up * (booth.TransformPoint(new Vector3(0, top, 0)).y - pb.min.y + 0.001f);
                }
                foreach (var c in ph.GetComponentsInChildren<Collider>(true)) UnityEngine.Object.DestroyImmediate(c);
            }
            // cabo: desce da tomada rente à parede, deita no tampo e vai reto até o pé do celular (nada no caminho)
            var cable = new GameObject("Cabo").AddComponent<LineRenderer>(); cable.transform.SetParent(cp.transform, false);
            cable.useWorldSpace = false; cable.widthMultiplier = 0.006f; cable.sharedMaterial = flat["Frame"];
            var cpts = new[] { outletPos + new Vector3(0f, -0.05f, -0.03f), new Vector3(0.52f, top + 0.06f, 1.2f), new Vector3(0.52f, top + 0.012f, 1.19f), new Vector3(0.53f, top + 0.004f, 1.14f), new Vector3(0.525f, top + 0.004f, 1.06f), phonePos + new Vector3(0f, 0.004f, 0.075f) };
            cable.positionCount = cpts.Length; cable.SetPositions(cpts);
            PointLight(cp.transform, "BrilhoDaTela", phonePos + new Vector3(0, 0.08f, 0), new Color(0.6f, 0.75f, 1f), 0.25f, 1.2f);
            r.chargingPhone = cp;

            // as casas: duas fileiras viradas para a rua interna (x = 0)
            var houses = Group(site, "Casas");
            string[] walls3 = { "CondoWallA", "CondoWallB", "CondoWallC" };
            int[] numbers = { 1, 3, 5, 2, 4, 7 };
            float[] zs = { -14f, 2f, 18f };
            for (int i = 0; i < 6; i++)
            {
                bool left = i >= 3; int num = numbers[i];
                float x = left ? -17f : 17f, z = zs[i % 3];
                var hs = new HouseSpec { w = 9f, d = 8f, wall = num == 5 || num == 4 ? "Brick" : walls3[i % 3], lit = num == 7, open = num == 3, glass = num != 5, condo = true };
                var h = House(houses, $"Casa_{num}", x, z, left ? -90f : 90f, hs, out var wins);
                // número na fachada
                var plate = new GameObject("Numero"); plate.transform.SetParent(h, false); plate.transform.localPosition = new Vector3(1.0f, 2.3f, -4.12f);
                plate.transform.localRotation = Quaternion.identity;
                var tmp = plate.AddComponent<TextMeshPro>(); tmp.text = num.ToString(); tmp.fontSize = 3f; tmp.color = new Color(0.15f, 0.12f, 0.1f); tmp.alignment = TextAlignmentOptions.Center;
                tmp.rectTransform.sizeDelta = new Vector2(0.6f, 0.6f);
                plate.transform.localPosition = new Vector3(1.0f, 2.3f, -4.12f);
                Lot(h, num, hs.wall, num == 7 || num == 3);   // a Clear entra nesses dois lotes: portãozinho aberto
                if (num == 7)
                {
                    var inside = PointLight(h, "LuzDaSala", new Vector3(-2.3f, 2.2f, -1.6f), new Color(1f, 0.72f, 0.42f), 3.2f, 9f, false);
                    r.moradoraLight = inside;
                    var porch = PointLight(h, "LuzDaVaranda", new Vector3(0f, 2.6f, -4.6f), new Color(1f, 0.8f, 0.55f), 1.6f, 7f, false);
                    r.porch = porch;
                    // o morador sai na varanda (aparece quando ela chega perto): conversa cara a cara
                    r.morador = S(MoradorAtPorch(h));
                    var talk = new GameObject("MoradorConversa"); talk.transform.SetParent(h, false); talk.transform.localPosition = new Vector3(0.4f, 0.24f, -4.6f);
                    r.moradorUse = Usable(talk, "Falar com o morador", new Vector3(1.2f, 2f, 1.2f), new Vector3(0, 1f, 0));

                    // interfone: pilar de alvenaria na calçada, ao lado do portãozinho do lote
                    var ip = S(Piece(h, "IntercomPillar", new Vector3(-1.62f, 0f, -11.45f), 180f));
                    r.intercomUse = Usable(ip, "Tocar o interfone", new Vector3(0.6f, 0.6f, 0.6f), new Vector3(0, 1.2f, 0.1f));
                    var sp = new GameObject("AltoFalante").AddComponent<AudioSource>(); sp.transform.SetParent(ip.transform, false); sp.transform.localPosition = new Vector3(0, 1.25f, 0.3f);
                    sp.spatialBlend = 0.85f; sp.minDistance = 1.5f; sp.maxDistance = 14f; sp.playOnAwake = false;
                    sp.gameObject.AddComponent<AudioLowPassFilter>().cutoffFrequency = 3800f;
                    sp.gameObject.AddComponent<AudioHighPassFilter>().cutoffFrequency = 380f;
                    sp.gameObject.AddComponent<AudioDistortionFilter>().distortionLevel = 0.35f;
                    r.speaker = sp;
                    r.moradora = MoradoraAtWindow(h);
                }
                if (num == 3)
                {
                    var table = Piece(h, "FishTable", new Vector3(1.5f, 0.24f, 1.2f), 0f);
                    var note = Piece(table.transform, "MapNote", new Vector3(0.25f, 0.8f, -0.05f), 20f, false);
                    r.mapUse = Usable(note, "Ver o papel", new Vector3(0.35f, 0.1f, 0.3f), Vector3.zero);
                    var lan = Piece(table.transform, "OilLantern", new Vector3(-0.45f, 0.8f, 0.1f), 0f, false);
                    PointLight(lan.transform, "Lampiao", new Vector3(0, 0.13f, 0), new Color(1f, 0.6f, 0.28f), 0.9f, 4.5f);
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
            // postes de concreto com luminária (acendem com o GERAL): na calçada, braço sobre a rua
            for (int k = 0; k < 3; k++)
                foreach (int sx in new[] { 1, -1 })
                {
                    float pz = sx > 0 ? -18f + k * 16f : -10f + k * 16f;
                    var pole = S(Piece(site, "StreetLamp", new Vector3(sx * 5.0f, gy + 0.15f, pz), sx > 0 ? 0f : 180f, true, "Poste")).transform;
                    var l = new GameObject("Lampada").AddComponent<Light>(); l.transform.SetParent(pole, false); l.transform.localPosition = new Vector3(-1.33f, 6.75f, 0);
                    l.transform.localRotation = Quaternion.Euler(90, 0, 0); l.type = LightType.Spot; l.spotAngle = 118f; l.range = 19f; l.intensity = 24f; l.color = new Color(1f, 0.79f, 0.52f);
                    l.shadows = LightShadows.None; r.lamps.Add(l);
                }
            // caixa d'água coletiva elevada (no canto da frente, entre o muro e a primeira divisa)
            S(Piece(site, "WaterTower", new Vector3(-27.5f, gy, -26.2f), 18f, true, "CaixaDaguaColetiva"));
            DressCondo(site, houses, scene);
            DressCondoMore(site, houses, gy);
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
        private static void DressCondoMore(Transform site, Transform houses, float gy)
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
                    S(Piece(h, "Wheelbarrow", new Vector3(-1.9f, 0f, -8.9f), 38f, true, "CarrinhoDeMao"));
                    S(Piece(h, "CementBags", new Vector3(1.6f, 0f, -9.4f), -8f, true, "SacosDeCimento"));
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
            // ---- parquinho + quiosque (faixa da frente à direita, entre o muro e a primeira divisa)
            S(AtSite("SandBox", 18.5f, -26f, 0f, false, "CaixaDeAreia"));
            S(AtSite("SwingSet", 18.5f, -26f, 0f, true, "Balanco"));
            S(AtSite("Slide", 11.4f, -25.6f, 90f, true, "Escorregador"));
            S(AtSite("Kiosk", 28.4f, -26f, 180f, true, "Quiosque"));
            S(AtSite("RecycleBins", 9.2f, -29.15f, 0f, true, "ColetaSeletiva"));
            SO(Veg("PalmA", g, L(23.4f, -28.6f), 40f, 0.8f)); SO(Veg("ShrubA", g, L(14.2f, -23.2f), 120f, 0.7f)); SO(Veg("Banana", g, L(33.4f, -23.4f), 200f, 0.8f));
            var pl = S(AtSite("StreetLamp", 6.55f, -23.6f, 180f, true, "PosteParquinho")).transform;
            var l = new GameObject("Lampada").AddComponent<Light>(); l.transform.SetParent(pl, false); l.transform.localPosition = new Vector3(-1.33f, 6.75f, 0);
            l.transform.localRotation = Quaternion.Euler(90, 0, 0); l.type = LightType.Spot; l.spotAngle = 120f; l.range = 18f; l.intensity = 16f; l.color = new Color(1f, 0.79f, 0.52f);
            l.shadows = LightShadows.None;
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
                    // a linha chega de fora (passa por cima do muro da frente) e segue pelos fundos
                    var first = row[0]; var last = row[row.Count - 1];
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 fo = Ins(first, i); Vector3 outF = site.TransformPoint(site.InverseTransformPoint(fo) + new Vector3(0f, 0.6f, -26f));
                        Vector3 lo = Ins(last, i); Vector3 outB = site.TransformPoint(site.InverseTransformPoint(lo) + new Vector3(0f, 0.4f, 22f));
                        Wire(fo, outF, 0.016f); Wire(lo, outB, 0.016f);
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
                if (n == "1" || n == "2")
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

        /// <summary>Armário-esconderijo (aberto na frente, +Z local). O HideSpot olha para a abertura.</summary>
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
            // meia-porta entreaberta (dá a sensação de armário, sem fechar a entrada)
            var dp = Part(T, "PortaEntreaberta", new Vector3(size.x / 2 - 0.02f, size.y / 2, size.z / 2 + 0.22f), new Vector3(0.03f, size.y - 0.1f, size.x / 2), "Wood", 0, false);
            dp.transform.localRotation = Quaternion.Euler(0, -35f, 0);
            var spot = new GameObject("HideSpot"); spot.transform.SetParent(T, false);
            int layer = LayerMask.NameToLayer("Interactable"); if (layer >= 0) spot.layer = layer;
            spot.transform.localPosition = new Vector3(0, size.y / 2, 0);
            var col = spot.AddComponent<BoxCollider>(); col.isTrigger = true; col.size = new Vector3(size.x - 2 * t, size.y - 0.2f, size.z);
            var hp = new GameObject("HidePosition"); hp.transform.SetParent(spot.transform, false);
            hp.transform.localPosition = new Vector3(0, -size.y / 2, -size.z / 2 + Mathf.Min(0.42f, size.z * 0.4f));
            var hsc = spot.AddComponent<HideSpot>();
            var so = new SerializedObject(hsc); so.FindProperty("hidePosition").objectReferenceValue = hp.transform; so.ApplyModifiedPropertiesWithoutUndo();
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
            var anims = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToList();
            var clip = anims.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("idle")) ?? anims.FirstOrDefault();
            var talkClip = anims.FirstOrDefault(c => c.name.ToLowerInvariant().Contains("talk")) ?? clip;
            string ctrlPath = dir + "/Morador.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath) ?? UnityEditor.Animations.AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
            if (clip != null) { var st = sm.AddState("Idle"); st.motion = clip; sm.defaultState = st; }
            if (talkClip != null) { var st = sm.AddState("Talk"); st.motion = talkClip; }
            EditorUtility.SetDirty(ctrl);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(path), house.gameObject.scene);
            go.name = "Morador"; go.transform.SetParent(house, false);
            // na varanda, de frente para o portãozinho (−Z da casa)
            go.transform.localPosition = new Vector3(0.4f, 0.24f, -4.4f); go.transform.localRotation = Quaternion.Euler(0, 180f, 0);
            go.transform.localScale = Vector3.one;
            var rs = go.GetComponentsInChildren<Renderer>(true);
            if (rs.Length > 0)
            {
                Bounds bb = rs[0].bounds; foreach (var rr in rs) bb.Encapsulate(rr.bounds);
                if (bb.size.y > 0.01f) go.transform.localScale = Vector3.one * (1.70f / bb.size.y);
            }
            var an = go.GetComponent<Animator>(); if (an == null) an = go.AddComponent<Animator>();
            an.runtimeAnimatorController = ctrl; an.applyRootMotion = false;
            log.AppendLine($"Morador: na varanda da casa 7 (clipes: {string.Join(", ", anims.Select(a => a.name))}).");
            return go;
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
        private sealed class VillageRefs { public Act6Usable canUse; public GameObject can; public AntagonistAI lenin; public Transform spawn, entry; public Vector3 condoSide; public AudioSource ticking; }

        private static VillageRefs BuildVillage(Transform site, Scene scene)
        {
            var r = new VillageRefs();
            var houses = Group(site, "Casas");
            // praça: igrejinha ao norte (+Z), casas em volta; o rio fica a +Z além do cais
            var specs = new (string name, float x, float z, float yaw, bool open)[]
            {
                ("Casa_Vigia", 20f, -6f, -100f, true), ("Casa_A", -19f, -8f, 95f, true), ("Casa_B", -24f, 9f, 110f, false),
                ("Casa_C", 9f, -24f, 10f, true), ("Casa_D", -8f, -27f, -8f, false), ("Casa_E", 25f, 12f, -120f, false),
                ("Casa_F", -30f, -22f, 60f, false), ("Casa_G", 32f, -20f, -60f, false),
            };
            Transform vigia = null;
            foreach (var sp in specs)
            {
                var hs = new HouseSpec { w = 6f, d = 5f, h = 2.5f, wall = sp.name == "Casa_C" ? "Whitewash" : "Taipa", roof = "Tin", floor = "Wood", gable = false, open = sp.open, glass = false, winX = new[] { 1.7f } };
                var h = House(houses, sp.name, sp.x, sp.z, sp.yaw, hs, out _);
                // janelas sem vidro: tábuas pregadas (casas abandonadas)
                for (int k = 0; k < 2; k++)
                    Part(h, "Tabua", new Vector3(1.7f, 1.8f + k * 0.3f, -2.6f), new Vector3(1.3f, 0.14f, 0.03f), "Wood", 0, false, 0, k == 0 ? 8f : -6f);
                if (sp.open) Wardrobe(h, "Armario", new Vector3(-1.9f, 0.24f, 1.75f), 180f, new Vector3(1.1f, 2.0f, 0.7f));
                if (sp.name == "Casa_Vigia") vigia = h;
            }
            // casa do vigia: abandonada (mesa caída, sem lampião)
            Piece(vigia, "FallenChair", new Vector3(1.0f, 0.26f, 0.6f), 30f, false);
            // igrejinha
            var chapel = House(houses, "Igrejinha", 0f, 14f, 0f, new HouseSpec { w = 7f, d = 12f, h = 4.2f, wall = "Whitewash", roof = "RoofTile", floor = "FloorTile", gable = true, open = true, glass = false, winX = new float[0] }, out _);
            for (int k = 0; k < 4; k++) Piece(chapel, "RowBench", new Vector3(k % 2 == 0 ? -1.5f : 1.5f, 0.24f, -2.5f + (k / 2) * 2.2f), 0f);
            Part(chapel, "Altar", new Vector3(0, 0.75f, 4.6f), new Vector3(1.8f, 1.0f, 0.8f), "Whitewash");
            MeshyProp("SaoBento", chapel, scene, new Vector3(0, 1.25f, 4.7f), Quaternion.Euler(0, 180f, 0), 1.05f, false);
            Piece(chapel, "ChapelCross", new Vector3(0, 4.2f + 0.24f + 2.65f, -6.1f), 0f, false);
            Piece(chapel, "ChapelBell", new Vector3(0, 4.2f + 0.24f + 0.2f, -6.3f), 0f, false);
            Wardrobe(chapel, "Sacristia", new Vector3(2.6f, 0.24f, 5.3f), 180f, new Vector3(1.2f, 2.1f, 0.75f));
            // (abandonada: nenhuma vela acesa)
            // galpão de redes (aberto) com caixote-esconderijo
            var shed = Group(site, "GalpaoDeRedes"); shed.position = G(site, -16f, 24f); shed.rotation = site.rotation * Quaternion.Euler(0, 15f, 0);
            foreach (var p in new[] { (-4f, -2.5f), (4f, -2.5f), (-4f, 2.5f), (4f, 2.5f) }) Part(shed, "Esteio", new Vector3(p.Item1, 1.4f, p.Item2), new Vector3(0.18f, 2.8f, 0.18f), "Wood");
            Part(shed, "Telhado", new Vector3(0, 2.95f, 0), new Vector3(9f, 0.06f, 6f), "Tin", 0, true, 6f);
            Piece(shed, "NetRack", new Vector3(0, 0, 1.6f), 0f);
            Piece(shed, "Buoys", new Vector3(2.6f, 0, -1.2f), 0f);
            Wardrobe(shed, "CaixoteDeRedes", new Vector3(-2.6f, 0, -1.0f), 0f, new Vector3(1.4f, 1.3f, 1.0f));
            // O GALÃO: no chão do galpão, ao lado das boias
            var can = Piece(shed, "Jerrycan", new Vector3(1.4f, 0.02f, 0.4f), 25f, false);
            r.can = can; r.canUse = Usable(can, "Pegar o galão", new Vector3(0.6f, 0.7f, 0.5f), new Vector3(0, 0.25f, 0), true);
            // cais podre (rumo ao rio, +Z) e a canoa encalhada
            var pier = Piece(site, "Pier", Vector3.zero, 0f, true);
            pier.transform.position = G(site, 6f, 36f, 0.05f); pier.transform.rotation = site.rotation;
            var boatGo = MeshyProp("Canoa", site, scene, Vector3.zero, Quaternion.identity, 6.2f, true);
            if (boatGo != null) { boatGo.transform.position = G(site, -6f, 31f, 0.15f); boatGo.transform.rotation = site.rotation * Quaternion.Euler(4f, 70f, 12f); }
            // o Lenin (copiado da cena do navio) + patrulha
            var patrolPts = new List<Transform>();
            var gp = Group(site, "PatrulhaDoLenin");
            foreach (var p in new[] { (0f, 0f), (14f, -12f), (22f, 4f), (8f, 22f), (-12f, 18f), (-22f, -2f), (-14f, -18f), (2f, -16f) })
            { var t = Group(gp, "P"); t.position = G(site, p.Item1, p.Item2, 0.05f); patrolPts.Add(t); }
            r.spawn = Group(site, "LeninSpawn"); r.spawn.position = G(site, 30f, 30f, 0.05f); r.spawn.rotation = site.rotation * Quaternion.Euler(0, 225f, 0);   // do lado do rio, longe da entrada
            r.lenin = CopyLenin(site, scene, patrolPts);
            // NavMesh só no volume da vila
            var navGo = new GameObject("NavMesh_Vila"); navGo.transform.SetParent(site, false);
            var surf = navGo.AddComponent<NavMeshSurface>();
            surf.collectObjects = CollectObjects.Volume; surf.size = new Vector3(110f, 60f, 110f); surf.center = new Vector3(0f, 5f, 0f);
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
            // a camionete DELE, parada na entrada (capô quente: o motor estala esfriando; luz de posição acesa)
            var truck = ParkedCar("CarPickup", site, G(site, 30f, -27f), site.eulerAngles.y + 30f);
            if (truck != null)
            {
                truck.name = "CamioneteDoLenin";
                var tick = new GameObject("MotorEsfriando").AddComponent<AudioSource>(); tick.transform.SetParent(truck.transform, false);
                tick.clip = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}/HwyTruckTickingLoop.wav"); tick.loop = true; tick.playOnAwake = false;
                tick.spatialBlend = 1f; tick.minDistance = 2f; tick.maxDistance = 22f; tick.rolloffMode = AudioRolloffMode.Linear; tick.volume = 0.7f;
                r.ticking = tick;
                PointLight(truck.transform, "LuzDePosicao", new Vector3(0, 0.8f, 0), new Color(1f, 0.55f, 0.2f), 0.35f, 3f);
            }
            DressAbandonedVillage(site, houses);
            return r;
        }

        /// <summary>VILA ABANDONADA (pedido 2026-12-01): telhados de zinco caídos/afundados, folhas de zinco e tábuas no chão,
        /// entulho de parede desabada, pneus, cadeiras tombadas, mato e capim invadindo as casas e a praça; nenhuma luz.</summary>
        private static void DressAbandonedVillage(Transform site, Transform houses)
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
                    else roof.localRotation = roof.localRotation * Quaternion.Euler(R(-6f, 6f), 0, R(-8f, 8f));
                }
                Piece(h, R(0, 1) < 0.5f ? "PlankPile" : "Rubble", new Vector3(R(-3.5f, 3.5f), 0.05f, -3.6f), R(0, 360), false);
                // o mato entrou: arbusto e capim encostados nas paredes, e dentro das casas sem telhado
                Veg(R(0, 1) < 0.6f ? "ShrubC" : "ShrubA", g, h.TransformPoint(new Vector3(R(-3f, 3f), 0f, -3.4f)), R(0, 360), R(0.6f, 0.95f));
                Veg("Banana", g, h.TransformPoint(new Vector3(3.6f, 0f, R(-1.5f, 1.5f))), R(0, 360), R(0.6f, 0.9f));
                for (int k = 0; k < 4; k++) Veg(R(0, 1) < 0.5f ? "GrassA" : "GrassB", g, h.TransformPoint(new Vector3(R(-3.4f, 3.4f), 0f, R(-3.2f, 3.2f))), R(0, 360), R(0.7f, 1.1f));
            }
            // a praça tomada pelo capim, pneus e lixo
            for (int i = 0; i < 70; i++)
            {
                float x = R(-38f, 38f), z = R(-34f, 30f);
                Veg(R(0, 1) < 0.55f ? "GrassB" : (R(0, 1) < 0.5f ? "GrassA" : "Fern"), g, G(site, x, z), R(0, 360), R(0.7f, 1.25f));
            }
            for (int i = 0; i < 6; i++) { var t = Piece(g, "OldTire", Vector3.zero, 0f, false); t.transform.position = G(site, R(-25f, 25f), R(-25f, 20f), 0.02f); t.transform.rotation = site.rotation * Quaternion.Euler(R(-10, 10), R(0, 360), 0); }
            for (int i = 0; i < 5; i++) { var p = Piece(g, R(0, 1) < 0.5f ? "PlankPile" : "FallenSheet", Vector3.zero, 0f, false); p.transform.position = G(site, R(-30f, 30f), R(-28f, 22f), 0.02f); p.transform.rotation = site.rotation * Quaternion.Euler(0, R(0, 360), 0); }
            for (int i = 0; i < 3; i++) { var c = Piece(g, "FallenChair", Vector3.zero, 0f, false); c.transform.position = G(site, R(-20f, 20f), R(-20f, 15f), 0.02f); c.transform.rotation = site.rotation * Quaternion.Euler(0, R(0, 360), 0); }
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
                log.AppendLine($"Lenin copiado de {src.name} ({go.GetComponentsInChildren<Component>(true).Length} componentes).");
            }
            finally { if (opened) EditorSceneManager.CloseScene(esc, true); }
            return copy;
        }

        // ================================================================ ESTAÇÃO
        private sealed class StationRefs
        {
            public Act6Usable mugUse, noteUse; public Transform entry, signal; public GameObject note, city;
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
            // portão da frente ARROMBADO: aberto, o cadeado cortado no chão
            var gFront = GateAt("PortaoFrente", -R, out var gPanel);
            gFront.localRotation = gFront.localRotation * Quaternion.Euler(0, -70f, 0);
            var lockOnGround = Piece(site, "Padlock", Vector3.zero, 0f, false); lockOnGround.transform.position = G(site, -0.6f, -R - 0.8f, 0.02f);
            lockOnGround.transform.rotation = site.rotation * Quaternion.Euler(90f, 30f, 0);
            GateAt("PortaoServico", R, out _);
            // a torre; o sinal pega na base dela
            var towerPos = site.InverseTransformPoint(G(site, 8f, 6f));
            Piece(site, "LatticeTower", towerPos, 45f, false, "Torre");
            Part(site, "BaseDaTorre", towerPos + new Vector3(0, -0.2f, 0), new Vector3(6.5f, 0.6f, 6.5f), "Concrete");
            r.signal = Group(site, "SinalDaTorre"); r.signal.position = G(site, 4f, 0f, 0.1f);
            // casa de equipamentos (escura, ninguém há dias): console do rádio, rack, a caneca fria
            var eh = House(site, "CasaDeEquipamentos", -8f, 4f, 0f, new HouseSpec { w = 6f, d = 5f, h = 3.0f, wall = "Concrete", roof = "Concrete", floor = "Concrete", gable = false, open = true, glass = true, winX = new[] { 1.8f } }, out _);
            var console = Piece(eh, "RadioConsole", new Vector3(0.6f, 0.24f, 1.95f), 180f);
            var mug = Piece(console.transform, "CoffeeMug", new Vector3(0.2f, 0.78f, 0.25f), 30f, false);
            r.mugUse = Usable(mug, "Caneca", new Vector3(0.2f, 0.2f, 0.2f), new Vector3(0, 0.05f, 0));
            Piece(eh, "EquipmentRack", new Vector3(-2.2f, 0.24f, 1.8f), 180f);
            // o gerador (onde o galão deveria estar) com o BILHETE preso — aparece depois da ligação
            var genGo = Piece(site, "Generator", site.InverseTransformPoint(G(site, -8f, -6f)), 90f, true);
            var note = Piece(genGo.transform, "StationNote", new Vector3(0f, 0.75f, -0.62f), 180f, false);
            r.note = note; r.noteUse = Usable(note, "Ler o bilhete", new Vector3(0.4f, 0.4f, 0.3f), Vector3.zero, true);
            // a marca do galão que estava ali (círculo de óleo no chão)
            var stain = Part(site, "ManchaDoGalao", site.InverseTransformPoint(G(site, -6.6f, -6.4f, 0.02f)), new Vector3(0.5f, 0.01f, 0.5f), "Dirt", 0, false);
            // refletor apagado e a guarita da estação
            var pole = Group(site, "Refletor"); pole.position = G(site, 2f, -10f); pole.rotation = site.rotation;
            Part(pole, "Haste", new Vector3(0, 3f, 0), new Vector3(0.14f, 6f, 0.14f), "Concrete");
            Part(site, "GuaritaEstacao", site.InverseTransformPoint(G(site, 9f, -14f)) + new Vector3(0, 1.3f, 0), new Vector3(2.2f, 2.6f, 2.2f), "Concrete");
            r.entry = Group(site, "StationEntry"); r.entry.position = G(site, 0f, -R - 8f, 0.1f); r.entry.rotation = site.rotation;
            r.city = BuildCity(site.parent, G(site, 0f, R + 700f), site.rotation);
            return r;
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
                int wins = (int)(h / 6f);
                for (int k = 0; k < wins; k++)
                    if (rnd.NextDouble() < 0.45)
                        lit.Add(new CombineInstance { mesh = cube, transform = Matrix4x4.TRS(new Vector3(x + (float)(rnd.NextDouble() - 0.5) * w * 0.6f, 3f + k * 6f, z - w / 2 - 0.1f), Quaternion.identity, new Vector3(1.6f, 1.2f, 0.2f)) });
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

        private static void TrailStrip(Transform parent, string name, List<Vector3> ctrl, float width)
        {
            var pts = Smooth(ctrl, 1.5f);
            var v = new List<Vector3>(); var uv = new List<Vector2>(); var tri = new List<int>(); float acc = 0f;
            for (int i = 0; i < pts.Count; i++)
            {
                Vector3 f = pts[Mathf.Min(i + 1, pts.Count - 1)] - pts[Mathf.Max(i - 1, 0)]; f.y = 0; f.Normalize();
                Vector3 r = new Vector3(f.z, 0, -f.x);
                if (i > 0) acc += Vector3.Distance(pts[i], pts[i - 1]);
                foreach (float s in new[] { -0.5f, 0.5f })
                {
                    Vector3 p = pts[i] + r * s * width;
                    v.Add(new Vector3(p.x, Ground(p.x, p.z) + 0.04f, p.z)); uv.Add(new Vector2(s * width / 4f, acc / 4f));
                }
                if (i > 0) { int b = v.Count - 4; tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
            }
            var m = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds();
            string p2 = $"{MeshDir}/{name}.asset"; AssetDatabase.DeleteAsset(p2); AssetDatabase.CreateAsset(m, p2);
            var go = new GameObject(name); go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = flat["Dirt"];
            // (2026-12-01) sem estacas: as balizas com o quadradinho branco pareciam marcadores de debug
        }
    }
}
