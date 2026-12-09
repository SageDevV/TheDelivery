using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Fábrica de materiais PBR fotográficos (Albedo + NormalMap + AO/Smoothness) e malhas
    /// arquitetônicas com UV em escala real (metros), eliminando superfícies chapadas ou
    /// texturas esticadas nos trechos da periferia até a Delegacia do Ato 7.
    ///
    /// Usa exclusivamente texturas fotográficas reais já presentes no projeto
    /// (<c>Assets/_Project/Materials/Highway/Photo/</c> e <c>Assets/_Project/Textures/</c>)
    /// sobre o shader nativo <c>Universal Render Pipeline/Lit</c> (100% seguro para URP HDR).
    /// </summary>
    public static class Act7PbrFactory
    {
        private const string MatDir = "Assets/_Project/Materials/Act7/Pbr";
        private const string MeshDir = "Assets/_Project/Materials/Act7/SlumMeshes";
        private const string PhotoDir = "Assets/_Project/Materials/Highway/Photo";

        public sealed class MaterialPalette
        {
            public Material alleyPavers;
            public Material wetAsphalt;
            public Material sidewalk;
            public Material scrapDirt;
            public Material barFloorTile;
            public Material brick;
            public Material ochrePlaster;
            public Material taipaPlaster;
            public Material whitewash;
            public Material rawConcrete;
            public Material corrugatedTin;
            public Material roofTile;
            public Material woodPlanks;
            public Material rustedIron;
            public Material darkIron;
            public Material shutterMetal;
            public Material waterSurface;
            public Material rainPuddle;
            public Material grimeOverlay;
            public Material plasterLoss;
            public Material bloodTrail;
            public Material hazardYellow;
            public Material barNeonRed;
            public Material precinctFacade;
            public Material precinctConcrete;
            public Material precinctBlue;
            public Material precinctSignGlow;
            public Material precinctGlassDoor;
            public Material warmWindowGlow;
            public Material breakerMetal;
            public Material crowbarRed;
            public Material fuseCopper;
            public Material wireCable;
        }

        private static readonly Dictionary<string, Mesh> MeshCache = new Dictionary<string, Mesh>();

        public static void ResetMeshCache() => MeshCache.Clear();

        public static MaterialPalette LoadOrBuildPalette()
        {
            Directory.CreateDirectory(MatDir);
            Directory.CreateDirectory(MeshDir);
            EnsureNormalImportSettings();

            var p = new MaterialPalette
            {
                alleyPavers = BuildPhotoMat("Pbr_AlleyPavers",
                    $"{PhotoDir}/pavers_base.png", $"{PhotoDir}/pavers_normal.png", null,
                    new Color(0.56f, 0.56f, 0.58f), smoothness: 0.64f, metallic: 0.0f, bumpScale: 1.35f),

                wetAsphalt = BuildPhotoMat("Pbr_WetAsphalt",
                    "Assets/_Project/Textures/Street/Street_BaseColor.jpg",
                    "Assets/_Project/Textures/Street/Street_NormalGL.jpg",
                    "Assets/_Project/Textures/Street/Street_AO.jpg",
                    new Color(0.52f, 0.54f, 0.58f), smoothness: 0.78f, metallic: 0.0f, bumpScale: 1.25f,
                    fallbackBase: $"{PhotoDir}/asphalt_base.png", fallbackNormal: $"{PhotoDir}/asphalt_normal.png"),

                sidewalk = BuildPhotoMat("Pbr_Sidewalk",
                    "Assets/_Project/Textures/Sidewalk/Sidewalk_BaseColor.jpg",
                    "Assets/_Project/Textures/Sidewalk/Sidewalk_NormalGL.jpg",
                    "Assets/_Project/Textures/Sidewalk/Sidewalk_AO.jpg",
                    new Color(0.62f, 0.62f, 0.60f), smoothness: 0.42f, metallic: 0.0f, bumpScale: 1.15f,
                    fallbackBase: $"{PhotoDir}/concrete_base.png", fallbackNormal: $"{PhotoDir}/concrete_normal.png"),

                scrapDirt = BuildPhotoMat("Pbr_ScrapDirt",
                    $"{PhotoDir}/dirt_base.png", $"{PhotoDir}/dirt_normal.png", null,
                    new Color(0.46f, 0.42f, 0.38f), smoothness: 0.52f, metallic: 0.0f, bumpScale: 1.40f),

                barFloorTile = BuildPhotoMat("Pbr_BarFloorTile",
                    $"{PhotoDir}/floortile_base.png", $"{PhotoDir}/floortile_normal.png", null,
                    new Color(0.48f, 0.46f, 0.44f), smoothness: 0.55f, metallic: 0.0f, bumpScale: 1.15f),

                brick = BuildPhotoMat("Pbr_SlumBrick",
                    $"{PhotoDir}/brick_base.png", $"{PhotoDir}/brick_normal.png", null,
                    new Color(0.68f, 0.54f, 0.48f), smoothness: 0.24f, metallic: 0.0f, bumpScale: 1.45f),

                ochrePlaster = BuildPhotoMat("Pbr_SlumOchrePlaster",
                    $"{PhotoDir}/plaster_base.png", $"{PhotoDir}/plaster_normal.png", null,
                    new Color(0.72f, 0.62f, 0.48f), smoothness: 0.22f, metallic: 0.0f, bumpScale: 1.30f),

                taipaPlaster = BuildPhotoMat("Pbr_SlumTaipa",
                    $"{PhotoDir}/taipa_base.png", $"{PhotoDir}/taipa_normal.png", null,
                    new Color(0.58f, 0.52f, 0.45f), smoothness: 0.20f, metallic: 0.0f, bumpScale: 1.45f),

                whitewash = BuildPhotoMat("Pbr_SlumWhitewash",
                    $"{PhotoDir}/whitewash_base.png", $"{PhotoDir}/whitewash_normal.png", null,
                    new Color(0.62f, 0.63f, 0.60f), smoothness: 0.25f, metallic: 0.0f, bumpScale: 1.25f),

                rawConcrete = BuildPhotoMat("Pbr_RawConcrete",
                    $"{PhotoDir}/concrete_base.png", $"{PhotoDir}/concrete_normal.png", null,
                    new Color(0.54f, 0.55f, 0.54f), smoothness: 0.30f, metallic: 0.0f, bumpScale: 1.30f),

                corrugatedTin = BuildPhotoMat("Pbr_CorrugatedTin",
                    $"{PhotoDir}/tin_base.png", $"{PhotoDir}/tin_normal.png", null,
                    new Color(0.50f, 0.47f, 0.44f), smoothness: 0.56f, metallic: 0.68f, bumpScale: 1.55f),

                roofTile = BuildPhotoMat("Pbr_RoofTile",
                    $"{PhotoDir}/rooftile_base.png", $"{PhotoDir}/rooftile_normal.png", null,
                    new Color(0.64f, 0.46f, 0.38f), smoothness: 0.32f, metallic: 0.0f, bumpScale: 1.45f),

                woodPlanks = BuildPhotoMat("Pbr_WoodPlanks",
                    "Assets/_Project/Textures/Planks025C/Planks025C_BaseColor.jpg",
                    "Assets/_Project/Textures/Planks025C/Planks025C_NormalGL.jpg",
                    "Assets/_Project/Textures/Planks025C/Planks025C_AO.jpg",
                    new Color(0.62f, 0.52f, 0.42f), smoothness: 0.30f, metallic: 0.0f, bumpScale: 1.35f,
                    fallbackBase: $"{PhotoDir}/wood_base.png", fallbackNormal: $"{PhotoDir}/wood_normal.png"),

                rustedIron = BuildPhotoMat("Pbr_RustedIron",
                    $"{PhotoDir}/tin_base.png", $"{PhotoDir}/tin_normal.png", null,
                    new Color(0.32f, 0.24f, 0.20f), smoothness: 0.46f, metallic: 0.72f, bumpScale: 1.20f),

                darkIron = BuildPhotoMat("Pbr_DarkIron",
                    $"{PhotoDir}/concrete_base.png", $"{PhotoDir}/concrete_normal.png", null,
                    new Color(0.18f, 0.19f, 0.21f), smoothness: 0.58f, metallic: 0.78f, bumpScale: 0.85f),

                precinctFacade = BuildPhotoMat("Pbr_PrecinctFacade",
                    "Assets/_Project/Textures/BuildingFacade/BuildingFacade_BaseColor.jpg",
                    "Assets/_Project/Textures/BuildingFacade/BuildingFacade_NormalGL.jpg",
                    null,
                    new Color(0.68f, 0.72f, 0.76f), smoothness: 0.38f, metallic: 0.12f, bumpScale: 1.15f,
                    fallbackBase: $"{PhotoDir}/concrete_base.png", fallbackNormal: $"{PhotoDir}/concrete_normal.png"),

                precinctConcrete = BuildPhotoMat("Pbr_PrecinctConcrete",
                    $"{PhotoDir}/concrete_base.png", $"{PhotoDir}/concrete_normal.png", null,
                    new Color(0.68f, 0.70f, 0.72f), smoothness: 0.34f, metallic: 0.0f, bumpScale: 1.05f),

                precinctBlue = BuildPhotoMat("Pbr_PrecinctBlue",
                    $"{PhotoDir}/plaster_base.png", $"{PhotoDir}/plaster_normal.png", null,
                    new Color(0.10f, 0.24f, 0.52f), smoothness: 0.48f, metallic: 0.15f, bumpScale: 0.70f,
                    emission: new Color(0.05f, 0.14f, 0.36f)),

                precinctGlassDoor = BuildPhotoMat("Pbr_PrecinctGlassDoor",
                    "Assets/_Project/Textures/GlassDoor/GlassDoor_BaseColor.png",
                    "Assets/_Project/Textures/GlassDoor/GlassDoor_Normal.png",
                    null,
                    new Color(0.92f, 0.90f, 0.82f), smoothness: 0.88f, metallic: 0.15f, bumpScale: 0.95f,
                    emission: new Color(1.15f, 1.02f, 0.78f)),

                breakerMetal = BuildPhotoMat("Pbr_BreakerMetal",
                    $"{PhotoDir}/concrete_base.png", $"{PhotoDir}/concrete_normal.png", null,
                    new Color(0.48f, 0.50f, 0.52f), smoothness: 0.46f, metallic: 0.55f, bumpScale: 0.75f),

                shutterMetal = Act7SceneSetup.MakeRollerShutterMaterial(),
                waterSurface = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyRiverWater.mat")
                               ?? Act7SceneSetup.MakeMat("Act7AlleyFloodWater", new Color(0.04f, 0.07f, 0.10f), 0.96f),
                rainPuddle = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyRainPuddle.mat")
                             ?? AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyPuddle.mat")
                             ?? Act7SceneSetup.MakeMat("Act7RainPuddleFallback", new Color(0.06f, 0.08f, 0.10f), 0.96f),
                grimeOverlay = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyGrimeStreaksV2.mat"),
                plasterLoss = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyPlasterLoss_v2.mat"),
                bloodTrail = Act7SceneSetup.MakeBloodTrailMaterial(),
                hazardYellow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/BarrierStripe.mat")
                               ?? Act7SceneSetup.MakeMat("Act7HazardYellow", new Color(0.84f, 0.62f, 0.10f), 0.35f, new Color(0.20f, 0.14f, 0.02f)),
                barNeonRed = Act7SceneSetup.MakeMat("Act7SlumBarNeon", new Color(1.0f, 0.22f, 0.14f), 0.35f, new Color(3.0f, 0.45f, 0.22f)),
                precinctSignGlow = Act7SceneSetup.MakeMat("Act7PrecinctSignGlow", new Color(0.86f, 0.93f, 1.0f), 0.35f, new Color(2.4f, 2.9f, 3.6f)),
                warmWindowGlow = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyCurtainLit.mat")
                                 ?? Act7SceneSetup.MakeMat("Act7WarmWinFallback", new Color(0.95f, 0.82f, 0.58f), 0.4f, new Color(1.6f, 1.15f, 0.58f)),
                crowbarRed = BuildPhotoMat("Pbr_CrowbarRed",
                    $"{PhotoDir}/tin_base.png", $"{PhotoDir}/tin_normal.png", null,
                    new Color(0.74f, 0.14f, 0.10f), smoothness: 0.55f, metallic: 0.72f, bumpScale: 0.65f,
                    emission: new Color(0.16f, 0.03f, 0.02f)),
                fuseCopper = BuildPhotoMat("Pbr_FuseCopper",
                    $"{PhotoDir}/tin_base.png", $"{PhotoDir}/tin_normal.png", null,
                    new Color(0.90f, 0.60f, 0.24f), smoothness: 0.74f, metallic: 0.85f, bumpScale: 0.55f,
                    emission: new Color(0.32f, 0.20f, 0.06f)),
                wireCable = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Highway/HwyWire.mat")
                            ?? Act7SceneSetup.MakeMat("Act7OverheadWire", new Color(0.05f, 0.05f, 0.06f), 0.35f),
            };

            return p;
        }

        private static void EnsureNormalImportSettings()
        {
            string[] normalPaths =
            {
                "Assets/_Project/Textures/Street/Street_NormalGL.jpg",
                "Assets/_Project/Textures/Sidewalk/Sidewalk_NormalGL.jpg",
                "Assets/_Project/Textures/Planks025C/Planks025C_NormalGL.jpg",
                "Assets/_Project/Textures/BuildingFacade/BuildingFacade_NormalGL.jpg",
                "Assets/_Project/Textures/GlassDoor/GlassDoor_Normal.png",
            };
            foreach (string np in normalPaths)
            {
                if (AssetImporter.GetAtPath(np) is TextureImporter ti && ti.textureType != TextureImporterType.NormalMap)
                {
                    ti.textureType = TextureImporterType.NormalMap;
                    ti.wrapMode = TextureWrapMode.Repeat;
                    ti.anisoLevel = 8;
                    ti.SaveAndReimport();
                }
            }
        }

        internal static Material BuildPhotoMat(
            string matName,
            string basePath,
            string normalPath,
            string aoPath,
            Color tint,
            float smoothness,
            float metallic,
            float bumpScale,
            Color? emission = null,
            string fallbackBase = null,
            string fallbackNormal = null)
        {
            string path = $"{MatDir}/{matName}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader sh = Shader.Find("Universal Render Pipeline/Lit");
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, path);
            }
            else if (m.shader != sh)
            {
                m.shader = sh;
            }

            Texture2D baseTex = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath)
                                ?? (string.IsNullOrEmpty(fallbackBase) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackBase));
            Texture2D normTex = AssetDatabase.LoadAssetAtPath<Texture2D>(normalPath)
                                ?? (string.IsNullOrEmpty(fallbackNormal) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackNormal));
            Texture2D aoTex = string.IsNullOrEmpty(aoPath) ? null : AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath);

            m.SetTexture("_BaseMap", baseTex);
            m.SetColor("_BaseColor", tint);
            m.SetFloat("_Smoothness", smoothness);
            m.SetFloat("_Metallic", metallic);

            if (normTex != null)
            {
                m.SetTexture("_BumpMap", normTex);
                m.SetFloat("_BumpScale", bumpScale);
                m.EnableKeyword("_NORMALMAP");
            }
            else
            {
                m.DisableKeyword("_NORMALMAP");
            }

            if (aoTex != null)
            {
                m.SetTexture("_OcclusionMap", aoTex);
                m.SetFloat("_OcclusionStrength", 0.85f);
                m.EnableKeyword("_OCCLUSIONMAP");
            }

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

        // ------------------------------------------------------------------ Malhas PBR com UV em Escala Real (metros)

        /// <summary>
        /// Cria um bloco arquitetônico cuja malha tem UVs reais proporcionais às dimensões em metros
        /// (cada face repete <paramref name="tilesPerMeter"/> vezes por metro) — textura nítida, zero esticamento!
        /// </summary>
        public static GameObject TiledBox(
            Transform parent,
            string name,
            Vector3 worldPos,
            Vector3 size,
            Material mat,
            float tilesPerMeter = 0.45f,
            float yaw = 0f,
            bool collider = true,
            bool batchStatic = true)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

            Mesh mesh = GetOrCreateTiledBoxMesh(size, tilesPerMeter);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = mat;

            if (collider)
            {
                var bc = go.AddComponent<BoxCollider>();
                bc.size = size;
            }
            if (batchStatic)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            return go;
        }

        /// <summary>
        /// Constrói um muro arquitetônico detalhado de periferia: corpo texturizado em escala real,
        /// rodapé de concreto na base, pingadeira superior e pilastras de concreto espaçadas!
        /// </summary>
        public static Transform DetailedWall(
            Transform parent,
            string name,
            Vector3 startPos,
            Vector3 endPos,
            float height,
            float thickness,
            Material wallMat,
            Material concreteTrimMat,
            Material grimeMat = null,
            float pillarEvery = 6.5f)
        {
            Vector3 delta = endPos - startPos;
            delta.y = 0f;
            float length = delta.magnitude;
            if (length < 0.1f) return null;

            Vector3 mid = (startPos + endPos) * 0.5f;
            float yaw = Mathf.Atan2(delta.x, delta.z) * Mathf.Rad2Deg;

            var host = new GameObject(name).transform;
            host.SetParent(parent, false);
            host.SetPositionAndRotation(new Vector3(mid.x, startPos.y, mid.z), Quaternion.Euler(0f, yaw, 0f));

            // Corpo principal do muro (eixo local Z = comprimento)
            var body = TiledBox(host, "Corpo", Vector3.zero, new Vector3(thickness, height, length), wallMat, tilesPerMeter: 0.42f, collider: true);
            body.transform.localPosition = new Vector3(0f, height * 0.5f, 0f);
            body.transform.localRotation = Quaternion.identity;

            // Rodapé / baldrame de concreto manchado na base
            var plinth = TiledBox(host, "Rodape", Vector3.zero, new Vector3(thickness + 0.10f, 0.34f, length + 0.06f), concreteTrimMat, tilesPerMeter: 0.5f, collider: false);
            plinth.transform.localPosition = new Vector3(0f, 0.17f, 0f);
            plinth.transform.localRotation = Quaternion.identity;

            // Pingadeira de concreto no topo
            var coping = TiledBox(host, "Pingadeira", Vector3.zero, new Vector3(thickness + 0.14f, 0.12f, length + 0.10f), concreteTrimMat, tilesPerMeter: 0.5f, collider: false);
            coping.transform.localPosition = new Vector3(0f, height + 0.06f, 0f);
            coping.transform.localRotation = Quaternion.identity;

            // Pilastras estruturais espaçadas ao longo do muro (quebram silhueta chapada!)
            int count = Mathf.Max(1, Mathf.FloorToInt(length / pillarEvery));
            for (int i = 0; i <= count; i++)
            {
                float lz = Mathf.Lerp(-length * 0.5f + 0.25f, length * 0.5f - 0.25f, count == 0 ? 0.5f : i / (float)count);
                var pil = TiledBox(host, "Pilastra_" + i, Vector3.zero, new Vector3(thickness + 0.16f, height + 0.18f, 0.36f), concreteTrimMat, tilesPerMeter: 0.5f, collider: false);
                pil.transform.localPosition = new Vector3(0f, (height + 0.18f) * 0.5f, lz);
                pil.transform.localRotation = Quaternion.identity;
            }

            // Manchas verticais de chuva/umidade nas duas faces (opcional)
            if (grimeMat != null && length >= 4f)
            {
                int strips = Mathf.Clamp(Mathf.FloorToInt(length / 7f), 1, 5);
                for (int s = 0; s < strips; s++)
                {
                    float lz = Mathf.Lerp(-length * 0.4f, length * 0.4f, (s + 0.5f) / strips);
                    foreach (float side in new[] { -1f, 1f })
                    {
                        var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                        Object.DestroyImmediate(q.GetComponent<Collider>());
                        q.name = "ManchaChuva_" + s;
                        q.transform.SetParent(host, false);
                        q.transform.localPosition = new Vector3(side * (thickness * 0.5f + 0.015f), height * 0.48f, lz);
                        q.transform.localRotation = Quaternion.Euler(0f, side > 0 ? -90f : 90f, 0f);
                        q.transform.localScale = new Vector3(Mathf.Min(3.4f, length * 0.4f), height * 0.92f, 1f);
                        q.GetComponent<Renderer>().sharedMaterial = grimeMat;
                    }
                }
            }

            return host;
        }

        /// <summary>Cria um cabo aéreo com catenária orgânica entre dois pontos (fiação urbana de periferia).</summary>
        public static void OverheadCable(Transform parent, string name, Vector3 a, Vector3 b, float sag, Material mat)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            const int N = 11;
            lr.positionCount = N;
            lr.useWorldSpace = true;
            lr.startWidth = 0.026f;
            lr.endWidth = 0.026f;
            lr.sharedMaterial = mat;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            for (int i = 0; i < N; i++)
            {
                float u = i / (float)(N - 1);
                Vector3 p = Vector3.Lerp(a, b, u);
                p.y -= Mathf.Sin(u * Mathf.PI) * sag;
                lr.SetPosition(i, p);
            }
        }

        /// <summary>Carrega um pool diversificado de prédios altos BCG para o horizonte distante da Avenida 4º DP.</summary>
        public static List<GameObject> LoadBcgApartmentPool()
        {
            var list = new List<GameObject>();
            string dir = "Assets/BCG/BuildingGen/Generated/Prefabs";
            if (!Directory.Exists(dir)) return list;

            var files = Directory.GetFiles(dir, "BCG_Building_Apartment_*.prefab");
            int step = Mathf.Max(1, files.Length / 14);
            for (int i = 0; i < files.Length && list.Count < 14; i += step)
            {
                string assetPath = files[i].Replace('\\', '/');
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab != null) list.Add(prefab);
            }
            return list;
        }

        /// <summary>Carrega um pool diversificado de casas reais BCG (1 e 2 andares) para compor a periferia.</summary>
        public static List<GameObject> LoadBcgHousePool()
        {
            var list = new List<GameObject>();
            string dir = "Assets/BCG/BuildingGen/Generated/Prefabs";
            if (!Directory.Exists(dir)) return list;

            // Seleciona 16 casas distintas de 1 e 2 andares com variantes A/B/C/D
            var files = Directory.GetFiles(dir, "BCG_Building_House_*.prefab");
            int step = Mathf.Max(1, files.Length / 16);
            for (int i = 0; i < files.Length && list.Count < 16; i += step)
            {
                string assetPath = files[i].Replace('\\', '/');
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(assetPath);
                if (prefab != null) list.Add(prefab);
            }
            return list;
        }

        /// <summary>
        /// Sanitiza qualquer casa/prédio BCG para Unity 6 URP/HDR (Float32, sem BatchingStatic)
        /// e ainda aplica as texturas Improved (Albedo + Normal) nos materiais BCG URP/Lit quando existirem!
        /// </summary>
        public static void SanitizeAndEnhanceBcg(GameObject inst)
        {
            if (inst == null) return;
            Act7SceneSetup.SanitizeBcgInstanceForUrp(inst);
        }

        internal static Mesh GetOrCreateTiledBoxMesh(Vector3 size, float tilesPerMeter)
        {
            string key = $"Box_{Mathf.RoundToInt(size.x * 20)}_{Mathf.RoundToInt(size.y * 20)}_{Mathf.RoundToInt(size.z * 20)}_{Mathf.RoundToInt(tilesPerMeter * 100)}";
            if (MeshCache.TryGetValue(key, out Mesh cached) && cached != null)
                return cached;

            string assetPath = $"{MeshDir}/{key}.asset";
            var existing = AssetDatabase.LoadAssetAtPath<Mesh>(assetPath);
            if (existing != null && existing.vertexCount == 24)
            {
                MeshCache[key] = existing;
                return existing;
            }

            float hx = size.x * 0.5f;
            float hy = size.y * 0.5f;
            float hz = size.z * 0.5f;
            float ux = Mathf.Max(0.15f, size.x * tilesPerMeter);
            float uy = Mathf.Max(0.15f, size.y * tilesPerMeter);
            float uz = Mathf.Max(0.15f, size.z * tilesPerMeter);

            var verts = new Vector3[24];
            var norms = new Vector3[24];
            var uvs = new Vector2[24];
            var tris = new int[36];

            int vi = 0, ti = 0;
            void AddFace(Vector3 p0, Vector3 p1, Vector3 p2, Vector3 p3, Vector3 n, float uScale, float vScale)
            {
                int b = vi;
                verts[vi] = p0; norms[vi] = n; uvs[vi] = new Vector2(0f, 0f); vi++;
                verts[vi] = p1; norms[vi] = n; uvs[vi] = new Vector2(uScale, 0f); vi++;
                verts[vi] = p2; norms[vi] = n; uvs[vi] = new Vector2(uScale, vScale); vi++;
                verts[vi] = p3; norms[vi] = n; uvs[vi] = new Vector2(0f, vScale); vi++;
                tris[ti++] = b; tris[ti++] = b + 2; tris[ti++] = b + 1;
                tris[ti++] = b; tris[ti++] = b + 3; tris[ti++] = b + 2;
            }

            // +Z (Norte)
            AddFace(new Vector3( hx, -hy,  hz), new Vector3(-hx, -hy,  hz), new Vector3(-hx,  hy,  hz), new Vector3( hx,  hy,  hz), Vector3.forward, ux, uy);
            // -Z (Sul)
            AddFace(new Vector3(-hx, -hy, -hz), new Vector3( hx, -hy, -hz), new Vector3( hx,  hy, -hz), new Vector3(-hx,  hy, -hz), Vector3.back, ux, uy);
            // +X (Leste)
            AddFace(new Vector3( hx, -hy, -hz), new Vector3( hx, -hy,  hz), new Vector3( hx,  hy,  hz), new Vector3( hx,  hy, -hz), Vector3.right, uz, uy);
            // -X (Oeste)
            AddFace(new Vector3(-hx, -hy,  hz), new Vector3(-hx, -hy, -hz), new Vector3(-hx,  hy, -hz), new Vector3(-hx,  hy,  hz), Vector3.left, uz, uy);
            // +Y (Topo)
            AddFace(new Vector3(-hx,  hy, -hz), new Vector3( hx,  hy, -hz), new Vector3( hx,  hy,  hz), new Vector3(-hx,  hy,  hz), Vector3.up, ux, uz);
            // -Y (Base)
            AddFace(new Vector3(-hx, -hy,  hz), new Vector3( hx, -hy,  hz), new Vector3( hx, -hy, -hz), new Vector3(-hx, -hy, -hz), Vector3.down, ux, uz);

            var mesh = new Mesh { name = key };
            mesh.SetVertices(verts);
            mesh.SetNormals(norms);
            mesh.SetUVs(0, uvs);
            mesh.SetTriangles(tris, 0);
            mesh.RecalculateTangents();
            mesh.RecalculateBounds();

            if (existing != null) AssetDatabase.DeleteAsset(assetPath);
            AssetDatabase.CreateAsset(mesh, assetPath);
            MeshCache[key] = mesh;
            return mesh;
        }
    }
}
