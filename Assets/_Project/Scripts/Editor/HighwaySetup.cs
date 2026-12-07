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
            new Vector2(-40, -520), new Vector2(-10, -380), new Vector2(-70, -230), new Vector2(-40, -100),
            new Vector2(-60, 0), new Vector2(60, 90), new Vector2(220, 150), new Vector2(380, 260), new Vector2(470, 430),
            new Vector2(470, 620), new Vector2(400, 800), new Vector2(470, 980), new Vector2(640, 1060), new Vector2(830, 1050),
            new Vector2(980, 1130), new Vector2(1080, 1280), new Vector2(1130, 1420), new Vector2(1165, 1530), new Vector2(1215, 1610),
        };
        private static readonly Vector3 TerrainOrigin = new Vector3(-560f, -24f, -760f);
        private const float TerrainSize = 2400f, TerrainHeight = 200f;
        private const int Res = 513;
        private static readonly Vector2 Station = new Vector2(1430f, 1180f);
        private static readonly Vector2 Condo = new Vector2(985f, 1330f);
        private static readonly Vector2 Village = new Vector2(1290f, 1330f);
        // orientação de cada lugar (yaw do +Z local): condomínio de costas para a ponte, vila de frente para o rio,
        // estação com o portão virado para a vila
        private const float CondoYaw = -121.8f, VillageYaw = 36.87f, StationYaw = 136.97f;
        // (2026-12-03) a vila emenda com o morro da estação em 60 m (com 30 m virava um paredão de ~75° na chegada da trilha)
        // (2026-12-03) o plano da vila vai até 56 m: as ruas e os quintais passam dos 44 m (fora do plano, ficavam na encosta)
        private static readonly (Vector2 c, float r, float blend)[] Pads = { (Condo, 46f, 30f), (Village, 56f, 60f), (Station, 30f, 30f) };
        private static float PadBlend(float x, float z, float h)
        {
            foreach (var pd in Pads)
            {
                float d = Vector2.Distance(new Vector2(x, z), pd.c);
                if (d > pd.r + pd.blend) continue;
                float ph = NaturalRaw(pd.c.x, pd.c.y);
                h = Mathf.Lerp(ph, h, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(pd.r, pd.r + pd.blend, d)));
            }
            return h;
        }

        private static float CoastX(float z) => -170f + 80f * Mathf.Sin(z / 260f);

        /// <summary>Altura natural do terreno (mundo), antes de assentar a estrada.</summary>
        private static float Natural(float x, float z) => PadBlend(x, z, NaturalRaw(x, z));

        private static float NaturalRaw(float x, float z)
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
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(8.0f, 24f, roadD[z, x]));
                        h = Mathf.Lerp(roadH[z, x] - 0.04f, h, k);
                    }
                    heights[z, x] = Mathf.Clamp01((h - TerrainOrigin.y) / TerrainHeight);
                }
                td.SetHeights(0, 0, heights);
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Materials/Highway")) AssetDatabase.CreateFolder("Assets/_Project/Materials", "Highway");
                string texPath = "Assets/_Project/Materials/Highway/GroundNight.asset";
                // o Terrain/Lit do URP lê a SUAVIDADE no alfa do difuso: alfa baixo = chão fosco (alfa 1 virava espelho)
                AssetDatabase.DeleteAsset(texPath);
                var gtex = new Texture2D(128, 128, TextureFormat.RGBA32, true);
                for (int py = 0; py < 128; py++) for (int px = 0; px < 128; px++)
                {
                    float n = Mathf.PerlinNoise(px * 0.11f, py * 0.11f) * 0.5f + Random.value * 0.5f;
                    var c = Color.Lerp(new Color(0.10f, 0.12f, 0.07f), new Color(0.17f, 0.18f, 0.11f), n); c.a = 0.06f;
                    gtex.SetPixel(px, py, c);
                }
                gtex.Apply(); AssetDatabase.CreateAsset(gtex, texPath);
                var grass = new TerrainLayer { diffuseTexture = gtex, tileSize = new Vector2(6, 6), smoothness = 0f, metallic = 0f };
                string tlPath = "Assets/_Project/Materials/Highway/HighwayGround.terrainlayer";
                AssetDatabase.DeleteAsset(tlPath); AssetDatabase.CreateAsset(grass, tlPath);
                td.terrainLayers = new[] { grass };
                string tdPath = "Assets/_Project/Materials/Highway/HighwayTerrain.asset";
                AssetDatabase.DeleteAsset(tdPath); AssetDatabase.CreateAsset(td, tdPath);
                var terrainGo = Terrain.CreateTerrainGameObject(td); terrainGo.name = "Terreno";
                terrainGo.transform.SetParent(root, false); terrainGo.transform.position = TerrainOrigin;
                var terrain = terrainGo.GetComponent<Terrain>();
                var tmatPath = "Assets/_Project/Materials/Highway/TerrainLit.mat";
                var tmat = AssetDatabase.LoadAssetAtPath<Material>(tmatPath);
                if (tmat == null) { tmat = new Material(Shader.Find("Universal Render Pipeline/Terrain/Lit")); AssetDatabase.CreateAsset(tmat, tmatPath); }
                terrain.materialTemplate = tmat;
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
                // (2026-12-05) taludes/saias laterais colando as bordas do asfalto no terreno (fora da ponte do rio):
                // impede qualquer fresta visual sob a pista ao atravessar a estrada a pé (ex.: trilha Condomínio → Torre)
                {
                    Vector2 raS = new Vector2(900f, 1700f), rbS = new Vector2(1500f, 1250f);
                    var sv = new List<Vector3>(); var stri = new List<int>(); var suv = new List<Vector2>();
                    foreach (float sd in new[] { -1f, 1f })
                    {
                        float acc = 0f; int segStart = -1;
                        for (int i = 0; i < road.Length; i++)
                        {
                            bool onBridge = DistSeg(new Vector2(road[i].x, road[i].z), raS, rbS) < 31f;
                            if (onBridge) { segStart = -1; continue; }
                            Vector3 f = (road[Mathf.Min(i + 1, road.Length - 1)] - road[Mathf.Max(i - 1, 0)]); f.y = 0f; f.Normalize();
                            Vector3 r = new Vector3(f.z, 0f, -f.x);
                            if (i > 0) acc += Vector3.Distance(road[i], road[i - 1]);
                            Vector3 inner = road[i] + r * sd * 3.78f + Vector3.up * 0.012f;
                            Vector3 outer = road[i] + r * sd * 5.25f;
                            outer.y = Mathf.Min(inner.y - 0.25f, Ground(outer.x, outer.z) - 0.45f);
                            int b0 = sv.Count;
                            sv.Add(inner); sv.Add(outer);
                            suv.Add(new Vector2(0f, acc / 4f)); suv.Add(new Vector2(1f, acc / 4f));
                            if (segStart >= 0)
                            {
                                int p = b0 - 2;
                                if (sd > 0f) stri.AddRange(new[] { p, b0, p + 1, p + 1, b0, b0 + 1 });
                                else stri.AddRange(new[] { p, p + 1, b0, p + 1, b0 + 1, b0 });
                            }
                            else segStart = b0;
                        }
                    }
                    var sm = new Mesh { name = "Acostamento", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                    sm.SetVertices(sv); sm.SetUVs(0, suv); sm.SetTriangles(stri, 0); sm.RecalculateNormals(); sm.RecalculateBounds();
                    MeshObj("Acostamento", sm, Mat("RoadShoulder", new Color(0.11f, 0.10f, 0.085f), 0.12f), false);
                }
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

                // ---- (2026-12-01) SEM a ponte caída: a estrada segue e cruza o rio numa ponte INTEIRA. Quem para o carro
                // é a gasolina, que acaba perto do condomínio (FuelOutPoint); CarRest = onde o carro costuma parar (retomada/fuga).
                var concrete = Mat("ConcreteOld", new Color(0.32f, 0.31f, 0.29f), 0.15f);
                var gBridge = Group(root, "PonteDoRio");
                {
                    Vector2 ra = new Vector2(900f, 1700f), rb = new Vector2(1500f, 1250f);
                    for (int i = 1; i < road.Length; i++)
                    {
                        Vector2 q = new Vector2(road[i].x, road[i].z);
                        if (DistSeg(q, ra, rb) > 30f) continue;
                        Vector3 a0 = road[i - 1], a1 = road[i], mid = (a0 + a1) * 0.5f, f = a1 - a0; float seg = f.magnitude; f.y = 0f; f.Normalize();
                        float y = Quaternion.LookRotation(f).eulerAngles.y; Vector3 r = new Vector3(f.z, 0f, -f.x);
                        Box(gBridge, "Tabuleiro", mid + Vector3.up * -0.28f, new Vector3(8.6f, 0.5f, seg + 0.05f), concrete, y);
                        foreach (int sd in new[] { -1, 1 })
                        {
                            Box(gBridge, "GuardaCorpo", mid + r * sd * 4.25f + Vector3.up * 0.45f, new Vector3(0.18f, 0.9f, seg + 0.05f), concrete, y);
                            Box(gBridge, "Viga", mid + r * sd * 4.1f + Vector3.up * -1.2f, new Vector3(0.5f, 1.6f, seg + 0.05f), concrete, y, false);
                        }
                    }
                }
                int idxCondo = 0; float bestCd = float.MaxValue;
                for (int i = 0; i < road.Length; i++) { float dd = Vector2.Distance(new Vector2(road[i].x, road[i].z), Condo); if (dd < bestCd) { bestCd = dd; idxCondo = i; } }
                Transform RoadMarker(string n, int i)
                {
                    i = Mathf.Clamp(i, 1, road.Length - 2);
                    var t = Group(root, n); t.position = road[i]; Vector3 f = road[i + 1] - road[i - 1]; f.y = 0f; t.rotation = Quaternion.LookRotation(f.normalized); return t;
                }
                var fuelOut = RoadMarker("FuelOutPoint", idxCondo - 45);           // ~90 m antes: o motor começa a engasgar
                var bridgeStop = RoadMarker("CarRest", idxCondo + 4);             // onde o carro para (retomada e fuga)
                log.AppendLine($"Condomínio a {bestCd:0} m da estrada (ponto {idxCondo}/{road.Length}); a gasolina acaba a partir do ponto {idxCondo - 45}.");

                // ---- placas
                var gSigns = Group(root, "Placas");
                var signs = new List<Transform>(); var thoughts = new List<string>();
                // (2026-12-01) placas com os lugares REAIS do mapa e distâncias medidas pela estrada até a entrada do
                // condomínio (a entrada de terra que sai da pista até o portão). A vila velha não tem acesso pela estrada
                // (só pela trilha dos fundos do condomínio), então não tem placa; a torre aparece como ponto de referência.
                var cum = new float[road.Length];
                for (int i = 1; i < road.Length; i++) cum[i] = cum[i - 1] + Vector3.Distance(road[i], road[i - 1]);
                Vector2 entryXZ = Condo + new Vector2(-Mathf.Sin(CondoYaw * Mathf.Deg2Rad), -Mathf.Cos(CondoYaw * Mathf.Deg2Rad)) * 39f;
                int idxAccess = 0; float bestAc = float.MaxValue;
                for (int i = 0; i < road.Length; i++) { float dd = Vector2.Distance(new Vector2(road[i].x, road[i].z), entryXZ); if (dd < bestAc) { bestAc = dd; idxAccess = i; } }
                string Km(float m) => m >= 1000f ? (Mathf.Round(m / 100f) / 10f).ToString("0.0", System.Globalization.CultureInfo.GetCultureInfo("pt-BR")) + " km" : (Mathf.Round(m / 50f) * 50f).ToString("0") + " m";
                int IdxBefore(float meters) { int i = idxAccess; while (i > 2 && cum[idxAccess] - cum[i] < meters) i--; return i; }
                Transform SignAtIdx(int i, string text, string thought, Color board, float side = 1f)
                {
                    i = Mathf.Clamp(i, 2, road.Length - 3);
                    Vector3 f = road[i + 2] - road[i - 2]; f.y = 0f; f.Normalize(); Vector3 r = new Vector3(f.z, 0f, -f.x);
                    var t = MakeSign(gSigns, road[i] + r * side * 5.4f, Quaternion.LookRotation(-f).eulerAngles.y, text, board, Ground);
                    if (thought != null) { signs.Add(t); thoughts.Add(thought); }
                    return t;
                }
                var green = new Color(0.05f, 0.32f, 0.16f); var brown = new Color(0.30f, 0.17f, 0.08f);
                int iA = Mathf.RoundToInt(0.16f * (road.Length - 1));
                int CityKm(int i) => Mathf.RoundToInt(38f + (cum[road.Length - 1] - cum[i]) / 1000f);
                SignAtIdx(iA, $"CIDADE  {CityKm(iA)} km", $"{CityKm(iA)} quilômetros... até a cidade.", green);
                int iB = IdxBefore(1800f);
                SignAtIdx(iB, $"Residencial Mirante  {Km(cum[idxAccess] - cum[iB])}\nCIDADE  {CityKm(iB)} km", "Um condomínio... no meio desse mato todo.", green);
                SignAtIdx(IdxBefore(950f), "Morro do Facho\nEstação Repetidora", "Morro do Facho... a torre com a luz vermelha.", brown);
                int iD = IdxBefore(420f);
                SignAtIdx(iD, $"Residencial Mirante  {Km(cum[idxAccess] - cum[iD])}", "Um condomínio. Gente. Um telefone.", green);
                // na entrada de terra: placa do lado do condomínio, com a seta para ele
                {
                    int j = Mathf.Clamp(idxAccess - 5, 2, road.Length - 3);
                    Vector3 f = road[j + 2] - road[j - 2]; f.y = 0f; f.Normalize(); Vector3 r = new Vector3(f.z, 0f, -f.x);
                    float side = Vector3.Dot(new Vector3(entryXZ.x - road[j].x, 0f, entryXZ.y - road[j].z), r) >= 0f ? 1f : -1f;
                    SignAtIdx(j, side > 0f ? "Residencial Mirante  →" : "←  Residencial Mirante", null, green, side);
                }
                RoadMarker("CondoAccess", idxAccess);
                log.AppendLine($"Placas: entrada do condomínio no ponto {idxAccess} ({bestAc:0} m da entrada); placas em {iA}, {iB}, {IdxBefore(950f)}, {iD}.");

                // ---- o rio (o que derrubou a ponte) e o chão distante (sem borda à vista no amanhecer)
                {
                    var v = new List<Vector3>(); var tri = new List<int>();
                    Vector2 ra = new Vector2(820f, 1760f), rb = new Vector2(1580f, 1190f);
                    Vector2 rd = (rb - ra).normalized, rn = new Vector2(-rd.y, rd.x);
                    for (int i = 0; i <= 80; i++)
                    {
                        Vector2 c = Vector2.Lerp(ra, rb, i / 80f);
                        float wy = Ground(c.x, c.y) + 0.8f;
                        foreach (float sd in new[] { -11f, 11f }) { Vector2 q = c + rn * sd; v.Add(new Vector3(q.x, wy, q.y)); }
                        if (i > 0) { int b0 = v.Count - 4; tri.AddRange(new[] { b0, b0 + 2, b0 + 1, b0 + 1, b0 + 2, b0 + 3 }); }
                    }
                    var rm = new Mesh { name = "Rio" }; rm.SetVertices(v); rm.SetTriangles(tri, 0); rm.RecalculateNormals(); rm.RecalculateBounds();
                    string rp = "Assets/_Project/Materials/Highway/Rio.asset"; AssetDatabase.DeleteAsset(rp); AssetDatabase.CreateAsset(rm, rp);
                    var river = new GameObject("Rio"); river.transform.SetParent(root, false);
                    river.AddComponent<MeshFilter>().sharedMesh = rm; river.AddComponent<MeshRenderer>().sharedMaterial = Mat("SeaNight", new Color(0.015f, 0.025f, 0.035f), 0.92f);
                    var far = GameObject.CreatePrimitive(PrimitiveType.Plane); far.name = "ChaoDistante"; far.transform.SetParent(root, false);
                    far.transform.position = new Vector3(600f, -22f, 500f); far.transform.localScale = new Vector3(800f, 1f, 800f);
                    far.GetComponent<Renderer>().sharedMaterial = Mat("FarGround", new Color(0.06f, 0.07f, 0.05f), 0.05f);
                    Object.DestroyImmediate(far.GetComponent<Collider>());
                }

                // ---- a luz vermelha no topo da torre (a torre é montada pelo HighwayLocations, em (8, 6) do lugar)
                Vector3 towerBase = new Vector3(Station.x, 0f, Station.y) + Quaternion.Euler(0f, StationYaw, 0f) * new Vector3(8f, 0f, 6f);
                float sy = Ground(towerBase.x, towerBase.z);
                var bulb = GameObject.CreatePrimitive(PrimitiveType.Sphere); bulb.name = "LuzDaTorre"; bulb.transform.SetParent(root, false);
                bulb.transform.position = new Vector3(towerBase.x, sy + 81f, towerBase.z); bulb.transform.localScale = Vector3.one * 1.4f;
                Object.DestroyImmediate(bulb.GetComponent<Collider>());
                bulb.GetComponent<Renderer>().sharedMaterial = Mat("TowerLamp", new Color(1f, 0.1f, 0.05f), 0.5f, new Color(12f, 0.6f, 0.36f));
                var lamp = new GameObject("LuzVermelha").AddComponent<Light>(); lamp.transform.SetParent(bulb.transform, false);
                lamp.type = LightType.Point; lamp.range = 60f; lamp.intensity = 40f; lamp.color = new Color(1f, 0.08f, 0.05f);
                var blink = bulb.AddComponent<BlinkingLight>(); blink.lamp = lamp; blink.bulb = bulb.GetComponent<Renderer>();
                log.AppendLine($"Torre: topo a {sy + 81f:0} m (base a {sy:0} m)");

                // ---- marcadores
                Transform Marker(string n, Vector2 p) { var t = Group(root, n); t.position = new Vector3(p.x, Ground(p.x, p.y), p.y); return t; }
                var condoZone = Marker("CondoZone", Condo); var villageZone = Marker("VillageZone", Village); var stationZone = Marker("StationZone", Station);

                // ---- a noite
                var moon = new GameObject("Lua").AddComponent<Light>(); moon.transform.SetParent(root, false);
                moon.type = LightType.Directional; moon.intensity = NightMoon; moon.color = new Color(0.58f, 0.66f, 0.9f);
                moon.transform.rotation = Quaternion.Euler(32f, 205f, 0f); moon.shadows = LightShadows.Soft;
                RenderSettings.skybox = null;
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = NightAmbient;
                // NEBLINA (pedido 2026-12-02): antes o fog era quase preto e ralo (0.0042) — só escurecia, não lia como névoa.
                // Agora é cinza-azulado de luar e bem mais denso (a 60 m sobra ~2/3, a 120 m quase nada), e a névoa rasteira
                // de partículas (Act6Mist) segue a câmera: os faróis, os postes e a lanterna acendem a névoa por onde passam.
                RenderSettings.fog = true; RenderSettings.fogMode = FogMode.ExponentialSquared; RenderSettings.fogDensity = NightFogDensity;
                RenderSettings.fogColor = NightFogColor;
                RenderSettings.sun = moon;
                RenderSettings.defaultReflectionMode = UnityEngine.Rendering.DefaultReflectionMode.Custom;
                RenderSettings.customReflectionTexture = null;
                RenderSettings.reflectionIntensity = 0.06f;
                NightVolume(root);
                BuildMist(root);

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
                so.FindProperty("fuelOutPoint").objectReferenceValue = fuelOut;
                so.FindProperty("condoZone").objectReferenceValue = condoZone;
                so.FindProperty("villageZone").objectReferenceValue = villageZone;
                so.FindProperty("stationZone").objectReferenceValue = stationZone;
                var sp = so.FindProperty("signs"); sp.arraySize = signs.Count; for (int i = 0; i < signs.Count; i++) sp.GetArrayElementAtIndex(i).objectReferenceValue = signs[i];
                var st = so.FindProperty("signThoughts"); st.arraySize = thoughts.Count; for (int i = 0; i < thoughts.Count; i++) st.GetArrayElementAtIndex(i).stringValue = thoughts[i];
                so.ApplyModifiedPropertiesWithoutUndo();

                // ---- os três lugares a pé (condomínio, vila, estação) + amanhecer
                HighwayLocations.Assemble(root, scene, Ground, log, director,
                    new HighwayLocations.Sites { condo = Condo, village = Village, station = Station, condoYaw = CondoYaw, villageYaw = VillageYaw, stationYaw = StationYaw }, moon);

                // ajustes de design de 2026-12-01: mãos no volante + faróis, vegetação densa nas laterais
                HighwayVegetation.OutfitCar(car, log);
                HighwayVegetation.Plant(scene, log);
                HighwayPhotoTextures.Apply(scene, log);   // texturas fotográficas (Meshy) nos materiais e no terreno
                // (2026-12-03) nada flutuando: assenta no terreno o que ficou no ar (troncos/pedras de trilha, carros em declive...)
                HighwayGroundAudit.Fix(scene, log);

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

        // ---------------------------------------------------------------- placas (2026-12-02)
        // "As letras estão muito brancas e fluorescentes... faça algo mais natural e que faça sentido na composição do asset":
        // o texto era TextMeshPro (sem luz: brilhava no escuro) sobre um painel emissivo. Agora cada placa é uma peça do
        // Blender (CondoSigns.fbx: chapa de alumínio, película verde/marrom, filete e letras em película branca-gelo, com
        // sujeira, escorridos e desbotado assados juntos, trilhos e grampos em U atrás, postes de tubo galvanizado). Nada
        // emite luz: de noite a placa só aparece quando os faróis a pegam, como na estrada de verdade.
        private const string SignFbx = "Assets/_Project/Models/Highway/CondoSigns.fbx";
        private static Dictionary<string, Mesh> signMeshes; private static Material signMat;
        private static readonly Dictionary<string, string> SignByText = new Dictionary<string, string>
        {
            { "CIDADE  40 km", "SignCidade40" },
            { "Residencial Mirante  1,8 km\nCIDADE  40 km", "SignMirante1800" },
            { "Morro do Facho\nEstação Repetidora", "SignFacho" },
            { "Residencial Mirante  400 m", "SignMirante400" },
            { "←  Residencial Mirante", "SignMiranteEsq" },
        };
        private static void LoadSignModels()
        {
            signMeshes = new Dictionary<string, Mesh>();
            if (!(AssetImporter.GetAtPath(SignFbx) is ModelImporter mi)) { Debug.LogWarning("[HighwaySetup] falta " + SignFbx); return; }
            bool dirty = false;
            if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
            if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
            if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; dirty = true; }
            if (dirty) mi.SaveAndReimport();
            signMat = RoadCarModelsSetup.BuildMaterial("CondoSigns", "Assets/_Project/Models/Highway");
            // película refletiva: devolve um pouco da luz dos faróis. Simulado com emissão FRACA da própria textura (a
            // película branca-gelo fica legível de perto, o verde continua escuro; nada de branco estourado)
            if (signMat != null) { signMat.EnableKeyword("_EMISSION"); signMat.SetTexture("_EmissionMap", signMat.GetTexture("_BaseMap")); signMat.SetColor("_EmissionColor", new Color(0.42f, 0.42f, 0.4f)); signMat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; EditorUtility.SetDirty(signMat); }
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(SignFbx).OfType<Mesh>()) signMeshes[m.name] = m;
        }
        private static GameObject MeshPiece(Transform parent, string name, Mesh mesh, Vector3 lpos)
        {
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.transform.localPosition = lpos;
            go.AddComponent<MeshFilter>().sharedMesh = mesh; go.AddComponent<MeshRenderer>().sharedMaterial = signMat;
            return go;
        }

        private static Transform MakeSign(Transform parent, Vector3 basePos, float yaw, string text, Color board, System.Func<float, float, float> ground)
        {
            var g = new GameObject("Placa").transform; g.SetParent(parent, false);
            float gy = ground(basePos.x, basePos.z);
            g.position = new Vector3(basePos.x, gy, basePos.z); g.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (signMeshes == null) LoadSignModels();
            if (SignByText.TryGetValue(text, out var key) && signMeshes.TryGetValue(key, out var boardMesh) && signMeshes.TryGetValue("SignPost", out var postMesh))
            {
                // postes atrás do painel (z −0,08), topo a 3,3 m; o tubo tem 4,6 m e desce o que precisar para dentro do chão
                foreach (float x in new[] { -1.1f, 1.1f }) MeshPiece(g, "Poste", postMesh, new Vector3(x, 3.3f, -0.08f));
                MeshPiece(g, "Painel", boardMesh, new Vector3(0f, 2.75f, 0f));
                return g;
            }
            Debug.LogWarning($"[HighwaySetup] placa sem peça do Blender (texto novo?): \"{text}\" — usando a de reserva");
            var post = Mat("SignPost", new Color(0.4f, 0.4f, 0.42f), 0.4f);
            // painel "refletivo": acende um pouco com os faróis à noite (emissão fraca da própria cor), com borda branca
            var face = Mat("SignBoard_" + ColorUtility.ToHtmlStringRGB(board), board, 0.4f);
            var rim = Mat("SignRim", new Color(0.62f, 0.62f, 0.58f), 0.4f);
            // postes ATRÁS do painel (antes atravessavam a face e cortavam as letras)
            foreach (float x in new[] { -1.1f, 1.1f })
            {
                Vector3 pb = g.TransformPoint(new Vector3(x, 0f, -0.08f)); float py = ground(pb.x, pb.z) - 0.5f, top = gy + 3.3f;
                Box(g, "Poste", new Vector3(pb.x, (py + top) / 2f, pb.z), new Vector3(0.09f, top - py, 0.09f), post, yaw, false);
            }
            Box(g, "Borda", g.TransformPoint(new Vector3(0f, 2.75f, -0.012f)), new Vector3(3.22f, 1.57f, 0.05f), rim, yaw, false);
            Box(g, "Painel", g.TransformPoint(new Vector3(0f, 2.75f, 0f)), new Vector3(3.1f, 1.45f, 0.06f), face, yaw, false);
            var tgo = new GameObject("Texto"); tgo.transform.SetParent(g, false);
            // o texto vai na face virada para quem vem pela estrada (antes ficava atrás do painel: a placa parecia vazia)
            tgo.transform.localPosition = new Vector3(0f, 2.75f, 0.045f); tgo.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var tmp = tgo.AddComponent<TextMeshPro>();
            tmp.text = text; tmp.alignment = TextAlignmentOptions.Center; tmp.color = new Color(0.5f, 0.5f, 0.47f);
            tmp.enableAutoSizing = true; tmp.fontSizeMin = 1.0f; tmp.fontSizeMax = 2.8f; tmp.fontStyle = FontStyles.Bold;
            tmp.rectTransform.sizeDelta = new Vector2(2.8f, 1.25f); tmp.enableWordWrapping = false;
            return g;
        }

        /// <summary>Névoa rasteira (Act6Mist): material de partícula ILUMINADO (os faróis e os postes acendem a névoa), copiado
        /// do DreamFog (mesma textura macia), com partícula suave no chão e esmaecendo perto da câmera.</summary>
        // NOITE OPRESSIVA (2026-12-03, pedido: a cena estava clara demais para a noite). Antes: lua 0,24, ambiente
        // (0,05/0,058/0,082), névoa exp² 0,0105 (cor 0,066/0,074/0,092), sem pós. Agora a lua e o ambiente caem ~60%,
        // a névoa fecha (a 45 m sobra ~1/2, a 80 m quase nada) e um volume global escurece/dessatura e fecha as bordas.
        // O que é aceso (lampiões das trilhas, postes, varandas, faróis, lanterna) continua lendo por cima.
        private const float NightMoon = 0.1f, NightFogDensity = 0.0185f;
        private static readonly Color NightAmbient = new Color(0.021f, 0.025f, 0.036f);
        private static readonly Color NightFogColor = new Color(0.036f, 0.041f, 0.054f);

        /// <summary>Volume global só da cena Highway: exposição −0,6, contraste +12, menos saturação, leve tom de luar e vinheta.</summary>
        private static void NightVolume(Transform root)
        {
            const string ap = "Assets/_Project/Settings/HighwayNightVolume.asset";
            AssetDatabase.DeleteAsset(ap);
            var prof = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>();
            AssetDatabase.CreateAsset(prof, ap);
            var ca = prof.Add<UnityEngine.Rendering.Universal.ColorAdjustments>(true);
            ca.postExposure.Override(-0.6f); ca.contrast.Override(12f); ca.saturation.Override(-22f);
            ca.colorFilter.Override(new Color(0.9f, 0.95f, 1.06f));
            var vg = prof.Add<UnityEngine.Rendering.Universal.Vignette>(true);
            vg.intensity.Override(0.36f); vg.smoothness.Override(0.5f); vg.color.Override(Color.black);
            foreach (var c in prof.components) { c.name = c.GetType().Name; AssetDatabase.AddObjectToAsset(c, prof); }
            EditorUtility.SetDirty(prof); AssetDatabase.SaveAssets();
            var go = new GameObject("NoiteVolume"); go.transform.SetParent(root, false);
            var v = go.AddComponent<UnityEngine.Rendering.Volume>(); v.isGlobal = true; v.priority = 5f; v.sharedProfile = prof;
        }

        private static void BuildMist(Transform root)
        {
            const string path = "Assets/_Project/Materials/Highway/Act6Mist.mat";
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/FX/DreamFog.mat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, path); }
            var lit = Shader.Find("Universal Render Pipeline/Particles/Lit");
            if (lit != null) m.shader = lit;
            // textura própria: a do DreamFog não chega a alfa ZERO na borda do quad — sob os faróis (820) esse resto virava
            // retângulos acesos. Esta é um puff com ruído que vai a 0 antes da borda.
            m.SetTexture("_BaseMap", MistPuff());
            m.SetFloat("_Surface", 1f); m.SetFloat("_Blend", 0f); m.SetFloat("_SrcBlend", 5f); m.SetFloat("_DstBlend", 10f);
            m.SetFloat("_SrcBlendAlpha", 1f); m.SetFloat("_DstBlendAlpha", 10f); m.SetFloat("_ZWrite", 0f); m.SetFloat("_Cull", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT"); m.SetOverrideTag("RenderType", "Transparent"); m.renderQueue = 3000;
            m.SetFloat("_SoftParticlesEnabled", 1f); m.SetFloat("_SoftParticlesNearFadeDistance", 0f); m.SetFloat("_SoftParticlesFarFadeDistance", 1.8f);
            m.SetVector("_SoftParticleFadeParams", new Vector4(0f, 1f / 1.8f, 0f, 0f)); m.EnableKeyword("_SOFTPARTICLES_ON");
            m.SetFloat("_CameraFadingEnabled", 1f); m.SetFloat("_CameraNearFadeDistance", 0.8f); m.SetFloat("_CameraFarFadeDistance", 5f);
            m.SetVector("_CameraFadeParams", new Vector4(0.8f, 1f / (5f - 0.8f), 0f, 0f)); m.EnableKeyword("_FADING_ON");
            m.SetFloat("_Smoothness", 0f); m.SetFloat("_Metallic", 0f); m.SetColor("_BaseColor", Color.white);
            // SEM "preservar especular": nesse modo o brilho especular dos faróis ignora o alfa e acendia o quad INTEIRO da nuvem
            m.SetFloat("_BlendModePreserveSpecular", 0f); m.DisableKeyword("_ALPHAPREMULTIPLY_ON"); m.SetFloat("_SpecularHighlights", 0f); m.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");
            m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", RenderSettings.fogColor);   // sem luz, a névoa fica da cor do fog (não escurece o chão aceso)
            m.SetShaderPassEnabled("ShadowCaster", false); m.SetShaderPassEnabled("DepthOnly", false);
            EditorUtility.SetDirty(m);
            var go = new GameObject("Neblina"); go.transform.SetParent(root, false);
            go.AddComponent<ParticleSystem>();
            go.GetComponent<ParticleSystemRenderer>().sharedMaterial = m;
            go.AddComponent<Act6Mist>().Apply();
        }

        /// <summary>Cópia do DippedBeam.png com as bordas indo a zero devagar (2026-12-02): na névoa o facho aparece também
        /// no ar, e as bordas da máscara original (clara até a beira da textura) desenhavam retângulos duros nas nuvens.</summary>
        private static Texture2D SoftBeamCookie()
        {
            const string src = "Assets/_Project/Materials/DockCar/DippedBeam.png", path = "Assets/_Project/Materials/Highway/Act6DippedBeamSoft.png";
            if (!File.Exists(path))
            {
                var t = new Texture2D(2, 2); t.LoadImage(File.ReadAllBytes(src));
                int w = t.width, h = t.height; var px = t.GetPixels();
                float S(float e0, float e1, float x) { float k = Mathf.Clamp01((x - e0) / (e1 - e0)); return k * k * (3f - 2f * k); }
                for (int y = 0; y < h; y++)
                    for (int x = 0; x < w; x++)
                    {
                        float u = (x + 0.5f) / w, v = (y + 0.5f) / h;
                        float win = S(0f, 0.3f, u) * S(1f, 0.7f, u) * S(0f, 0.3f, v) * S(1f, 0.75f, v);
                        var c = px[y * w + x]; float g = c.grayscale * c.a * win;
                        px[y * w + x] = new Color(g, g, g, g);
                    }
                var o = new Texture2D(w, h, TextureFormat.RGBA32, false); o.SetPixels(px); o.Apply();
                File.WriteAllBytes(path, o.EncodeToPNG()); Object.DestroyImmediate(t); Object.DestroyImmediate(o);
                AssetDatabase.ImportAsset(path);
                var srcImp = (TextureImporter)AssetImporter.GetAtPath(src); var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                var settings = new TextureImporterSettings(); srcImp.ReadTextureSettings(settings); ti.SetTextureSettings(settings);
                ti.wrapMode = TextureWrapMode.Clamp; ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
        }

        private static Texture2D MistPuff()
        {
            const string path = "Assets/_Project/Materials/Highway/Act6MistPuff.png";
            if (!File.Exists(path))
            {
                const int N = 256; var t = new Texture2D(N, N, TextureFormat.RGBA32, false);
                var px = new Color32[N * N];
                for (int y = 0; y < N; y++)
                    for (int x = 0; x < N; x++)
                    {
                        float u = (x + 0.5f) / N - 0.5f, v = (y + 0.5f) / N - 0.5f, r = Mathf.Sqrt(u * u + v * v) / 0.5f;
                        float fall = Mathf.Clamp01(1f - r); fall = fall * fall * (3f - 2f * fall); fall *= fall;
                        float n = 0.5f * Mathf.PerlinNoise(x * 0.018f + 3.1f, y * 0.018f + 7.7f) + 0.3f * Mathf.PerlinNoise(x * 0.045f + 11f, y * 0.045f + 2f) + 0.2f * Mathf.PerlinNoise(x * 0.1f + 5f, y * 0.1f + 9f);
                        float a = fall * Mathf.Clamp01(0.25f + n * 1.1f);
                        if (r > 0.97f) a = 0f;
                        px[y * N + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f));
                    }
                t.SetPixels32(px); t.Apply();
                File.WriteAllBytes(path, t.EncodeToPNG()); Object.DestroyImmediate(t);
                AssetDatabase.ImportAsset(path);
                var ti = (TextureImporter)AssetImporter.GetAtPath(path);
                ti.alphaIsTransparency = true; ti.wrapMode = TextureWrapMode.Clamp; ti.mipmapEnabled = true; ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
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
            var cookie = SoftBeamCookie();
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
