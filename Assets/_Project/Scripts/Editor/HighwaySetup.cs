using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheDelivery.Act6;
using TheDelivery.Narrative;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 6 — A ESTRADA, FASE 1 (greybox, 2026-12-01). Monta (ou remonta) a cena Assets/Scenes/Highway.unity:
    /// terreno costeiro 2,2 × 2,2 km (mar a oeste, morros, o MORRO DO FACHO a nordeste), a estrada de ~2,3 km
    /// (Catmull-Rom; asfalto, faixas, balizadores refletivos a cada 20 m), a PONTE CAÍDA no fim (barreira + vão do rio),
    /// placas, os placeholders do condomínio / vila / estação, a TORRE de rádio (80 m) com a luz vermelha piscando,
    /// a noite (lua fraca, névoa), o carro dirigível (Tocus do cais + DrivableCar) com a Clear no banco e o Act6Director.
    /// Marcador Temp/HighwaySetup.pending → Temp/HighwaySetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class HighwaySetup
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private const string RootName = "Highway_Greybox";
        private static double next;
        static HighwaySetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/HighwaySetup.pending")) return;
            File.Delete("Temp/HighwaySetup.pending"); Run();
        };

        // ---------------------------------------------------------------- geografia
        private static readonly Vector2[] Control =
        {
            new Vector2(-60, 0), new Vector2(60, 90), new Vector2(220, 150), new Vector2(380, 260), new Vector2(470, 430),
            new Vector2(470, 620), new Vector2(400, 800), new Vector2(470, 980), new Vector2(640, 1060), new Vector2(830, 1050),
            new Vector2(980, 1130), new Vector2(1080, 1280), new Vector2(1130, 1420),
        };
        private static readonly Vector3 TerrainOrigin = new Vector3(-500f, -24f, -500f);
        private const float TerrainSize = 2200f, TerrainHeight = 200f;
        private const int Res = 513;
        private static readonly Vector2 Station = new Vector2(1430f, 1180f);
        private static readonly Vector2 Condo = new Vector2(985f, 1330f);
        private static readonly Vector2 Village = new Vector2(1250f, 1560f);

        private static float CoastX(float z) => -170f + 80f * Mathf.Sin(z / 260f);

        /// <summary>Altura natural do terreno (mundo), antes de assentar a estrada.</summary>
        private static float Natural(float x, float z)
        {
            float h = 7f + 32f * Mathf.PerlinNoise(x / 470f + 3.1f, z / 470f + 7.7f) + 9f * Mathf.PerlinNoise(x / 110f + 11f, z / 110f + 5f);
            float c = CoastX(z);
            h = Mathf.Lerp(h, -10f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(c + 60f, c - 50f, x)));
            float ds = Vector2.Distance(new Vector2(x, z), Station);
            h += 120f * Mathf.Exp(-(ds / 190f) * (ds / 190f));
            // o rio que derrubou a ponte: um vale de norte-oeste a sudeste passando pelo fim da estrada
            Vector2 p = new Vector2(x, z), a = new Vector2(900f, 1700f), b = new Vector2(1500f, 1250f);
            float dr = DistSeg(p, a, b);
            h -= 14f * Mathf.Exp(-(dr / 26f) * (dr / 26f));
            return h;
        }

        private static float DistSeg(Vector2 p, Vector2 a, Vector2 b)
        {
            Vector2 ab = b - a; float t = Mathf.Clamp01(Vector2.Dot(p - a, ab) / ab.sqrMagnitude);
            return Vector2.Distance(p, a + ab * t);
        }

        private static List<Vector2> SampleRoad(float spacing)
        {
            var pts = new List<Vector2>();
            for (int i = 0; i < Control.Length - 1; i++)
            {
                Vector2 p0 = Control[Mathf.Max(0, i - 1)], p1 = Control[i], p2 = Control[i + 1], p3 = Control[Mathf.Min(Control.Length - 1, i + 2)];
                int n = Mathf.CeilToInt(Vector2.Distance(p1, p2) / spacing);
                for (int k = 0; k < n; k++)
                {
                    float t = k / (float)n, t2 = t * t, t3 = t2 * t;
                    pts.Add(0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t2 + (-p0 + 3f * p1 - 3f * p2 + p3) * t3));
                }
            }
            pts.Add(Control[Control.Length - 1]);
            return pts;
        }

        // ---------------------------------------------------------------- materiais
        private static Material Mat(string name, Color c, float smooth = 0.2f, Color? emission = null)
        {
            string dir = "Assets/_Project/Materials/Highway";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Highway");
            string path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            m.SetColor("_BaseColor", c); m.SetFloat("_Smoothness", smooth); m.SetFloat("_Metallic", 0f);
            if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            else m.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(m);
            return m;
        }

        private static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, float yaw = 0f, bool collider = true)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = name; go.transform.SetParent(parent, false);
            go.transform.position = pos; go.transform.rotation = Quaternion.Euler(0f, yaw, 0f); go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = m;
            if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
            GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        private static Transform Group(Transform parent, string name) { var t = new GameObject(name).transform; t.SetParent(parent, false); return t; }

        // ---------------------------------------------------------------- montagem
        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            Scene scene;
            bool existed = File.Exists(ScenePath);
            var open = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (open.IsValid() && open.isLoaded) scene = open;
            else if (existed) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            else
            {
                scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Additive);
                EditorSceneManager.SaveScene(scene, ScenePath); openedHere = true;
            }
            var previousActive = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);   // RenderSettings e objetos novos vão para a Highway, nunca para a Boot
                foreach (var g in scene.GetRootGameObjects()) Object.DestroyImmediate(g);
                var root = new GameObject(RootName).transform;
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);

                // ---- estrada (linha central e alturas suavizadas)
                var road2 = SampleRoad(2f);
                var hs = road2.Select(p => Natural(p.x, p.y)).ToArray();
                var road = new Vector3[road2.Count];
                for (int i = 0; i < road2.Count; i++)
                {
                    float sum = 0f; int n = 0;
                    for (int k = -35; k <= 35; k++) { int j = Mathf.Clamp(i + k, 0, hs.Length - 1); sum += hs[j]; n++; }
                    road[i] = new Vector3(road2[i].x, Mathf.Max(3f, sum / n), road2[i].y);
                }
                // o trecho final (ponte) fica reto e alto sobre o vale
                float len = 0f; for (int i = 1; i < road.Length; i++) len += Vector3.Distance(road[i - 1], road[i]);
                log.AppendLine($"Estrada: {road.Length} pontos, {len:0} m");

                // ---- terreno
                var td = new TerrainData { heightmapResolution = Res, size = new Vector3(TerrainSize, TerrainHeight, TerrainSize) };
                var heights = new float[Res, Res];
                var roadH = new float[Res, Res]; var roadD = new float[Res, Res];
                for (int y = 0; y < Res; y++) for (int x = 0; x < Res; x++) roadD[y, x] = float.MaxValue;
                float cell = TerrainSize / (Res - 1);
                foreach (var p in road)
                {
                    int cx = Mathf.RoundToInt((p.x - TerrainOrigin.x) / cell), cz = Mathf.RoundToInt((p.z - TerrainOrigin.z) / cell);
                    int r = Mathf.CeilToInt(24f / cell);
                    for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++)
                    {
                        int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= Res || z >= Res) continue;
                        float wx = TerrainOrigin.x + x * cell, wz = TerrainOrigin.z + z * cell;
                        float d = Vector2.Distance(new Vector2(wx, wz), new Vector2(p.x, p.z));
                        if (d < roadD[z, x]) { roadD[z, x] = d; roadH[z, x] = p.y; }
                    }
                }
                for (int z = 0; z < Res; z++) for (int x = 0; x < Res; x++)
                {
                    float wx = TerrainOrigin.x + x * cell, wz = TerrainOrigin.z + z * cell;
                    float h = Natural(wx, wz);
                    if (roadD[z, x] < float.MaxValue)
                    {
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(6.5f, 22f, roadD[z, x]));
                        h = Mathf.Lerp(roadH[z, x] - 0.12f, h, k);
                    }
                    heights[z, x] = Mathf.Clamp01((h - TerrainOrigin.y) / TerrainHeight);
                }
                td.SetHeights(0, 0, heights);
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Materials/Highway")) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Highway");
                string texPath = "Assets/_Project/Materials/Highway/GroundNight.asset";
                var gtex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
                if (gtex == null)
                {
                    gtex = new Texture2D(64, 64, TextureFormat.RGBA32, true);
                    for (int py = 0; py < 64; py++) for (int px = 0; px < 64; px++)
                    {
                        float n = Mathf.PerlinNoise(px * 0.21f, py * 0.21f) * 0.5f + Random.value * 0.5f;
                        gtex.SetPixel(px, py, Color.Lerp(new Color(0.10f, 0.12f, 0.07f), new Color(0.17f, 0.18f, 0.11f), n));
                    }
                    gtex.Apply(); AssetDatabase.CreateAsset(gtex, texPath);
                }
                var grass = new TerrainLayer { diffuseTexture = gtex, tileSize = new Vector2(6, 6) };
                string tlPath = "Assets/_Project/Materials/Highway/HighwayGround.terrainlayer";
                AssetDatabase.DeleteAsset(tlPath); AssetDatabase.CreateAsset(grass, tlPath);
                td.terrainLayers = new[] { grass };
                string tdPath = "Assets/_Project/Materials/Highway/HighwayTerrain.asset";
                AssetDatabase.DeleteAsset(tdPath); AssetDatabase.CreateAsset(td, tdPath);
                var terrainGo = Terrain.CreateTerrainGameObject(td); terrainGo.name = "Terreno";
                terrainGo.transform.SetParent(root, false); terrainGo.transform.position = TerrainOrigin;
                var terrain = terrainGo.GetComponent<Terrain>();
                float Ground(float x, float z) => terrain.SampleHeight(new Vector3(x, 0, z)) + TerrainOrigin.y;

                // ---- mar
                var sea = GameObject.CreatePrimitive(PrimitiveType.Plane); sea.name = "Mar"; sea.transform.SetParent(root, false);
                sea.transform.position = new Vector3(-700f, 0f, 700f); sea.transform.localScale = new Vector3(120f, 1f, 260f);
                sea.GetComponent<Renderer>().sharedMaterial = Mat("SeaNight", new Color(0.015f, 0.025f, 0.035f), 0.92f);
                Object.DestroyImmediate(sea.GetComponent<Collider>());

                // ---- malha da estrada (asfalto + faixas)
                var gRoad = Group(root, "Estrada");
                Mesh Strip(float offset, float width, bool dashed)
                {
                    var v = new List<Vector3>(); var tri = new List<int>(); var uv = new List<Vector2>();
                    float acc = 0f;
                    for (int i = 0; i < road.Length; i++)
                    {
                        Vector3 f = (road[Mathf.Min(i + 1, road.Length - 1)] - road[Mathf.Max(i - 1, 0)]); f.y = 0f; f.Normalize();
                        Vector3 r = new Vector3(f.z, 0f, -f.x);
                        if (i > 0) acc += Vector3.Distance(road[i], road[i - 1]);
                        Vector3 c = road[i] + r * offset + Vector3.up * (dashed || offset != 0f || width < 1f ? 0.025f : 0.015f);
                        v.Add(c - r * width * 0.5f); v.Add(c + r * width * 0.5f);
                        uv.Add(new Vector2(0, acc / 4f)); uv.Add(new Vector2(1, acc / 4f));
                        if (i > 0)
                        {
                            bool on = !dashed || (acc % 8f) < 3f;
                            if (on) { int b = v.Count - 4; tri.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 }); }
                        }
                    }
                    var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    m.SetVertices(v); m.SetUVs(0, uv); m.SetTriangles(tri, 0); m.RecalculateNormals(); m.RecalculateBounds();
                    return m;
                }
                GameObject MeshObj(string name, Mesh m, Material mat, bool col)
                {
                    string mp = $"Assets/_Project/Materials/Highway/{name}.asset";
                    AssetDatabase.DeleteAsset(mp); AssetDatabase.CreateAsset(m, mp);
                    var go = new GameObject(name); go.transform.SetParent(gRoad, false);
                    go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterial = mat;
                    if (col) go.AddComponent<MeshCollider>().sharedMesh = m;
                    return go;
                }
                MeshObj("Asfalto", Strip(0f, 7.6f, false), Mat("AsphaltWet", new Color(0.055f, 0.055f, 0.06f), 0.55f), true);
                var lineMat = Mat("RoadLineYellow", new Color(0.75f, 0.6f, 0.2f), 0.4f, new Color(0.04f, 0.03f, 0.01f));
                var edgeMat = Mat("RoadLineWhite", new Color(0.7f, 0.7f, 0.7f), 0.4f, new Color(0.03f, 0.03f, 0.03f));
                MeshObj("FaixaCentral", Strip(0f, 0.13f, true), lineMat, false);
                MeshObj("BordaEsquerda", Strip(-3.55f, 0.12f, false), edgeMat, false);
                MeshObj("BordaDireita", Strip(3.55f, 0.12f, false), edgeMat, false);

                // ---- balizadores refletivos a cada 20 m (guiam a direção no escuro)
                var gPosts = Group(root, "Balizadores");
                var postMat = Mat("PostWhite", new Color(0.75f, 0.75f, 0.72f), 0.3f);
                var reflMat = Mat("Reflector", new Color(0.9f, 0.5f, 0.1f), 0.8f, new Color(0.5f, 0.22f, 0.03f));
                float run = 0f;
                for (int i = 1; i < road.Length - 15; i++)
                {
                    run += Vector3.Distance(road[i], road[i - 1]);
                    if (run < 20f) continue; run = 0f;
                    Vector3 f = road[i + 1] - road[i - 1]; f.y = 0f; f.Normalize(); Vector3 r = new Vector3(f.z, 0f, -f.x);
                    foreach (int s in new[] { -1, 1 })
                    {
                        Vector3 p = road[i] + r * s * 4.6f; p.y = Ground(p.x, p.z);
                        float yaw = Quaternion.LookRotation(f).eulerAngles.y;
                        Box(gPosts, "Balizador", p + Vector3.up * 0.45f, new Vector3(0.1f, 0.9f, 0.1f), postMat, yaw, false);
                        Box(gPosts, "Refletor", p + Vector3.up * 0.78f + f * -0.051f, new Vector3(0.07f, 0.12f, 0.01f), reflMat, yaw, false);
                    }
                }

                // ---- a ponte caída (fim da estrada)
                var gBridge = Group(root, "PonteCaida");
                Vector3 end = road[road.Length - 1], pre = road[road.Length - 12];
                Vector3 dir = end - pre; dir.y = 0f; dir.Normalize();
                float byaw = Quaternion.LookRotation(dir).eulerAngles.y;
                var concrete = Mat("ConcreteOld", new Color(0.32f, 0.31f, 0.29f), 0.15f);
                Box(gBridge, "Tabuleiro", end + dir * 9f + Vector3.up * -0.3f, new Vector3(8.5f, 0.6f, 18f), concrete, byaw);
                var stub = Box(gBridge, "TabuleiroCaido", end + dir * 30f + Vector3.up * -6f, new Vector3(8.5f, 0.6f, 20f), concrete, byaw);
                stub.transform.rotation = Quaternion.Euler(-24f, byaw, 6f);
                var stripe = Mat("BarrierStripe", new Color(0.75f, 0.12f, 0.08f), 0.3f, new Color(0.15f, 0.01f, 0.0f));
                Box(gBridge, "Barreira", end - dir * 6f + Vector3.up * 0.6f, new Vector3(8f, 1.2f, 0.25f), stripe, byaw);
                var bridgeStop = Group(root, "BridgeStop"); bridgeStop.position = end - dir * 8f;
                MakeSign(gBridge, end - dir * 12f + new Vector3(dir.z, 0, -dir.x) * 4.8f, byaw, "PONTE\nINTERDITADA", new Color(0.7f, 0.1f, 0.05f), Ground);

                // ---- placas
                var gSigns = Group(root, "Placas");
                var signs = new List<Transform>(); var thoughts = new List<string>();
                void SignAt(float frac, string text, string thought)
                {
                    int i = Mathf.Clamp(Mathf.RoundToInt(frac * (road.Length - 1)), 2, road.Length - 3);
                    Vector3 f = road[i + 2] - road[i - 2]; f.y = 0f; f.Normalize(); Vector3 r = new Vector3(f.z, 0f, -f.x);
                    var t = MakeSign(gSigns, road[i] + r * 5.4f, Quaternion.LookRotation(-f).eulerAngles.y, text, new Color(0.05f, 0.32f, 0.16f), Ground);
                    signs.Add(t); thoughts.Add(thought);
                }
                SignAt(0.16f, "CIDADE  41 km", "Quarenta e um quilômetros... até a cidade.");
                SignAt(0.42f, "Vila de São Bento  3 km", "Uma vila. Talvez alguém...");
                SignAt(0.66f, "Estação Repetidora\nMorro do Facho", "Estação repetidora... a torre com a luz vermelha.");
                SignAt(0.80f, "Residencial Mirante  800 m", "Um condomínio. Gente. Um telefone.");

                // ---- placeholders: condomínio, vila, estação + torre
                var house = Mat("HouseGrey", new Color(0.35f, 0.34f, 0.32f), 0.15f);
                var unfinished = Mat("HouseBlock", new Color(0.42f, 0.38f, 0.33f), 0.1f);
                var lit = Mat("WindowLit", new Color(0.9f, 0.7f, 0.4f), 0.2f, new Color(1.6f, 1.05f, 0.5f));
                var gCondo = Group(root, "Condominio_Placeholder");
                for (int i = 0; i < 7; i++)
                {
                    Vector2 c2 = Condo + new Vector2((i % 4) * 16f - 24f, (i / 4) * 22f - 10f);
                    float gy = Ground(c2.x, c2.y);
                    Box(gCondo, i == 2 ? "CasaAcesa" : "Casa", new Vector3(c2.x, gy + 3f, c2.y), new Vector3(9f, 6f, 7f), i == 2 ? house : unfinished, 12f);
                    if (i == 2)
                    {
                        Box(gCondo, "JanelaAcesa", new Vector3(c2.x, gy + 3.2f, c2.y) + Quaternion.Euler(0, 12f, 0) * new Vector3(0, 0, -3.52f), new Vector3(1.6f, 1.2f, 0.05f), lit, 12f, false);
                        var l = new GameObject("LuzDaCasa").AddComponent<Light>(); l.transform.SetParent(gCondo, false);
                        l.transform.position = new Vector3(c2.x, gy + 3.2f, c2.y) + Quaternion.Euler(0, 12f, 0) * new Vector3(0, 0, -4.5f);
                        l.type = LightType.Point; l.range = 14f; l.intensity = 6f; l.color = new Color(1f, 0.75f, 0.45f);
                    }
                }
                Box(gCondo, "Muro", new Vector3(Condo.x, Ground(Condo.x, Condo.y - 30f) + 1.1f, Condo.y - 30f), new Vector3(80f, 2.2f, 0.3f), concrete, 12f);
                var gVillage = Group(root, "Vila_Placeholder");
                for (int i = 0; i < 11; i++)
                {
                    Vector2 c2 = Village + new Vector2(Mathf.Sin(i * 2.4f) * (30f + i * 4f), Mathf.Cos(i * 2.4f) * (30f + i * 4f));
                    Box(gVillage, "Casa", new Vector3(c2.x, Ground(c2.x, c2.y) + 2.2f, c2.y), new Vector3(6f, 4.4f, 5f), unfinished, i * 33f);
                }
                Box(gVillage, "Igrejinha", new Vector3(Village.x, Ground(Village.x, Village.y) + 5f, Village.y), new Vector3(8f, 10f, 14f), house, 20f);
                var gStation = Group(root, "Estacao_Placeholder");
                float sy = Ground(Station.x, Station.y);
                Box(gStation, "CasaDeEquipamentos", new Vector3(Station.x + 14f, sy + 2f, Station.y), new Vector3(8f, 4f, 6f), house);
                var steel = Mat("TowerSteel", new Color(0.45f, 0.12f, 0.1f), 0.3f);
                for (int k = 0; k < 8; k++)   // torre afinando: 8 trechos de 10 m
                {
                    float w = Mathf.Lerp(3.2f, 0.5f, k / 7f);
                    Box(gStation, "Torre", new Vector3(Station.x, sy + 5f + k * 10f, Station.y), new Vector3(w, 10f, w), steel, 45f);
                }
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); bulb.name = "LuzDaTorre"; bulb.transform.SetParent(gStation, false);
                bulb.transform.position = new Vector3(Station.x, sy + 81f, Station.y); bulb.transform.localScale = Vector3.one * 1.4f;
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.GetComponent<Renderer>().sharedMaterial = Mat("TowerLamp", new Color(1f, 0.1f, 0.05f), 0.5f, new Color(12f, 0.6f, 0.36f));
                var lamp = new GameObject("LuzVermelha").AddComponent<Light>(); lamp.transform.SetParent(bulb.transform, false);
                lamp.type = LightType.Point; lamp.range = 60f; lamp.intensity = 40f; lamp.color = new Color(1f, 0.08f, 0.05f);
                var blink = bulb.AddComponent<BlinkingLight>(); blink.lamp = lamp; blink.bulb = bulb.GetComponent<Renderer>();
                log.AppendLine($"Torre: topo a {sy + 81f:0} m (estação a {sy:0} m)");

                // ---- marcadores
                Transform Marker(string n, Vector2 p) { var t = Group(root, n); t.position = new Vector3(p.x, Ground(p.x, p.y), p.y); return t; }
                var condoZone = Marker("CondoZone", Condo); var villageZone = Marker("VillageZone", Village); var stationZone = Marker("StationZone", Station);

                // ---- a noite
                var moon = new GameObject("Lua").AddComponent<Light>(); moon.transform.SetParent(root, false);
                moon.type = LightType.Directional; moon.intensity = 0.16f; moon.color = new Color(0.58f, 0.66f, 0.9f);
                moon.transform.rotation = Quaternion.Euler(32f, 205f, 0f); moon.shadows = LightShadows.Soft;
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = new Color(0.028f, 0.034f, 0.05f);
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = 0.0042f;
                RenderSettings.fogColor = new Color(0.025f, 0.03f, 0.045f);
                RenderSettings.sun = moon;

                // ---- caminho (para o diretor e o piloto automático das demos)
                var path = root.gameObject.AddComponent<RoadPath>();
                path.points = road; path.length = len;

                // ---- o carro
                Vector3 s0 = road[6], s1 = road[14];
                var car = BuildCar(root, s0 + Vector3.up * 0.25f, Quaternion.LookRotation(new Vector3(s1.x - s0.x, 0f, s1.z - s0.z)));

                // ---- a Clear
                var playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/_Project/Prefabs/Player.prefab");
                var player = (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab, scene);
                player.transform.position = s0 + new Vector3(-3f, 0.2f, 0f);

                // ---- o diretor
                var dirGo = new GameObject("Act6Director"); dirGo.transform.SetParent(root, false);
                var director = dirGo.AddComponent<Act6Director>();
                var so = new SerializedObject(director);
                so.FindProperty("playerController").objectReferenceValue = player.GetComponent<TheDelivery.Player.PlayerController>();
                so.FindProperty("car").objectReferenceValue = car;
                so.FindProperty("road").objectReferenceValue = path;
                so.FindProperty("bridgeStop").objectReferenceValue = bridgeStop;
                so.FindProperty("condoZone").objectReferenceValue = condoZone;
                so.FindProperty("villageZone").objectReferenceValue = villageZone;
                so.FindProperty("stationZone").objectReferenceValue = stationZone;
                var sp = so.FindProperty("signs"); sp.arraySize = signs.Count; for (int i = 0; i < signs.Count; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = signs[i];
                var st = so.FindProperty("signThoughts"); st.arraySize = thoughts.Count; for (int i = 0; i < thoughts.Count; i++) st.GetArrayElementAtIndex(i).stringValue = thoughts[i];
                so.ApplyModifiedPropertiesWithoutUndo();

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                log.AppendLine("Cena salva: " + ScenePath);
            }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded && previousActive != scene) SceneManager.SetActiveScene(previousActive);
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                BootSceneListSetup.RunSilent();
                File.WriteAllText("Temp/HighwaySetup.txt", log.ToString());
                Debug.Log("[HighwaySetup] " + log);
            }
        }

        private static Transform MakeSign(Transform parent, Vector3 basePos, float yaw, string text, Color board, System.Func<float, float, float> ground)
        {
            var g = new GameObject("Placa").transform; g.SetParent(parent, false);
            float gy = ground(basePos.x, basePos.z);
            g.position = new Vector3(basePos.x, gy, basePos.z); g.rotation = Quaternion.Euler(0f, yaw, 0f);
            var post = Mat("SignPost", new Color(0.4f, 0.4f, 0.42f), 0.4f);
            var face = Mat("SignBoard_" + ColorUtility.ToHtmlStringRGB(board), board, 0.5f, board * 0.08f);
            foreach (float x in new[] { -1.1f, 1.1f })
                Box(g, "Poste", g.TransformPoint(new Vector3(x, 1.4f, 0f)), new Vector3(0.09f, 2.8f, 0.09f), post, yaw, false);
            Box(g, "Painel", g.TransformPoint(new Vector3(0f, 2.75f, 0f)), new Vector3(3.1f, 1.45f, 0.06f), face, yaw, false);
            var tgo = new GameObject("Texto"); tgo.transform.SetParent(g, false);
            tgo.transform.localPosition = new Vector3(0f, 2.75f, -0.04f); tgo.transform.localRotation = Quaternion.identity;
            var tmp = tgo.AddComponent<TextMeshPro>();
            tmp.text = text; tmp.fontSize = 3.2f; tmp.alignment = TextAlignmentOptions.Center; tmp.color = new Color(0.95f, 0.95f, 0.92f);
            tmp.rectTransform.sizeDelta = new Vector2(2.9f, 1.3f); tmp.enableWordWrapping = true;
            return g;
        }

        private static DrivableCar BuildCar(Transform root, Vector3 pos, Quaternion rot)
        {
            var carRoot = new GameObject("Carro").transform; carRoot.SetParent(root, false);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imports/Car_Low/Tocus/Prafab/Tocus.prefab"), carRoot);
            var finishes = new Dictionary<string, Material>
            {
                { "Tocus_Salon", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Cabin.mat") },
                { "Tocus_Steering_wheel", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Wheel.mat") },
                { "Tocus_Body", AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/DockCar/Body.mat") },
            };
            foreach (var r in model.GetComponentsInChildren<Renderer>(true))
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] && finishes.TryGetValue(mats[i].name, out var f) && f != null) mats[i] = f;
                r.sharedMaterials = mats;
            }
            Renderer Part(string n) => model.transform.Find("Tocus_" + n).GetComponent<Renderer>();
            Vector3 nose = Part("Bamper_Front").bounds.center - Part("Bamper_Back").bounds.center;
            model.transform.rotation = Quaternion.Inverse(Quaternion.LookRotation(Vector3.ProjectOnPlane(nose, Vector3.up)));
            model.transform.position -= Vector3.up * Part("Wheel_Left_Font").bounds.min.y;
            foreach (var c in model.GetComponentsInChildren<Collider>(true)) Object.DestroyImmediate(c);
            var door = Part("Door_Left_Front").bounds.center;
            var seat = new GameObject("Olhos do motorista").transform; seat.SetParent(carRoot, false);
            Vector3 localDoor = carRoot.InverseTransformPoint(door);
            seat.localPosition = new Vector3(localDoor.x * 0.53f, 1.18f, localDoor.z - 0.36f);
            carRoot.SetPositionAndRotation(pos, rot);
            // carroceria: colide com o mundo, mas os raios das rodas a ignoram
            var shell = new GameObject("Carroceria"); shell.transform.SetParent(carRoot, false);
            shell.layer = LayerMask.NameToLayer("Ignore Raycast");
            var body = shell.AddComponent<BoxCollider>(); body.center = new Vector3(0, 1.0f, 0); body.size = new Vector3(1.67f, 0.8f, 4.3f);
            var rb = carRoot.gameObject.AddComponent<Rigidbody>();
            var engine = carRoot.gameObject.AddComponent<AudioSource>(); engine.playOnAwake = false; engine.spatialBlend = 0.2f;
            var lights = new List<Light>();
            var cookie = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/_Project/Materials/DockCar/DippedBeam.png");
            foreach (var lensName in new[] { "Light_Front_Left", "Light_Front_Right" })
            {
                var l = new GameObject("Farol").AddComponent<Light>(); l.transform.SetParent(carRoot, false);
                l.transform.position = Part(lensName).bounds.center + carRoot.forward * 0.14f;
                l.transform.rotation = carRoot.rotation * Quaternion.Euler(4f, lensName.EndsWith("Left") ? -3f : 3f, 0f);
                l.type = LightType.Spot; l.range = 70f; l.spotAngle = 70f; l.innerSpotAngle = 46f; l.intensity = 520f;
                l.cookie = cookie; l.color = new Color(1f, 0.91f, 0.73f); l.shadows = LightShadows.Soft; l.enabled = false;
                lights.Add(l);
            }
            var car = carRoot.gameObject.AddComponent<DrivableCar>();
            var so = new SerializedObject(car);
            so.FindProperty("seat").objectReferenceValue = seat;
            so.FindProperty("engine").objectReferenceValue = engine;
            so.FindProperty("engineLoop").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/DockCarEngine.wav");
            so.FindProperty("starter").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/DockCarStarter.wav");
            var hl = so.FindProperty("headlights"); hl.arraySize = lights.Count; for (int i = 0; i < lights.Count; i++) hl.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
            so.ApplyModifiedPropertiesWithoutUndo();
            return car;
        }
    }
}
