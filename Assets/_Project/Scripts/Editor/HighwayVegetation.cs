using System.Collections.Generic;
using System.IO;
using System.Linq;
using TheDelivery.Act6;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ATO 6 — AJUSTES DE DESIGN (2026-12-01):
    ///  1. O carro: a Clear dirige com as mãos no volante, igual ao fim do Ato 5 (mãos ClearLeft/RightHand, volante que
    ///     gira, luz do painel) e os faróis acesos com a lente brilhando (<see cref="OutfitCar"/>).
    ///  2. Vegetação densa de Mata Atlântica/restinga cobrindo todas as laterais (<see cref="Plant"/>): árvores, coqueiros,
    ///     bananeiras e arbustos como árvores do terreno (LOD + colisão no tronco) e capim/samambaia como detalhes.
    ///     Modelos: Blender/build_vegetation.py → Models/Highway/Vegetation/Vegetation.fbx.
    /// Marcador Temp/HighwayVegetation.pending → Temp/HighwayVegetation.txt. O HighwaySetup também chama os dois.
    /// </summary>
    [InitializeOnLoad]
    public static class HighwayVegetation
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private const string VegDir = "Assets/_Project/Models/Highway/Vegetation";
        private const string PrefabDir = "Assets/_Project/Prefabs/Highway/Vegetation";
        private static double next;

        static HighwayVegetation() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/HighwayVegetation.pending")) return;
            File.Delete("Temp/HighwayVegetation.pending"); Run();
        };

        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            var open = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            Scene scene = open;
            if (!(open.IsValid() && open.isLoaded)) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            var previousActive = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                var car = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<DrivableCar>(true)).FirstOrDefault();
                if (car != null) OutfitCar(car, log); else log.AppendLine("CARRO? não achei o DrivableCar");
                Plant(scene, log);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene, ScenePath);
                log.AppendLine("Cena salva: " + ScenePath);
            }
            catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            finally
            {
                if (previousActive.IsValid() && previousActive.isLoaded && previousActive != scene) SceneManager.SetActiveScene(previousActive);
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/HighwayVegetation.txt", log.ToString());
                Debug.Log("[HighwayVegetation] " + log);
            }
        }

        // =============================================================== 1. o carro
        private static T Asset<T>(string p) where T : Object => AssetDatabase.LoadAssetAtPath<T>("Assets/_Project/" + p);

        /// <summary>Mãos da Clear no volante (como o ShipDockSetup monta o EscapeCar), luz do painel, lentes dos faróis.
        /// Idempotente: refaz o que já existir.</summary>
        public static void OutfitCar(DrivableCar car, System.Text.StringBuilder log)
        {
            var root = car.transform;
            var tocus = root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.Find("Tocus_Salon") != null);
            if (tocus == null) { log.AppendLine("CARRO? sem Tocus_Salon"); return; }
            Renderer Part(string n) => tocus.Find("Tocus_" + n).GetComponent<Renderer>();
            foreach (string old in new[] { "Left Hand", "Right Hand", "Luz do painel", "Eixo da porta do motorista", "Suporte do montante", "Pino fixo", "Foley" })
            {
                Transform t;
                while ((t = root.Find(old)) != null) Object.DestroyImmediate(t.gameObject);
            }
            var so = new SerializedObject(car);
            var seat = (Transform)so.FindProperty("seat").objectReferenceValue;
            seat.localRotation = Quaternion.Euler(15f, 0f, 0f);
            so.FindProperty("cabin").objectReferenceValue = Part("Salon").GetComponent<MeshFilter>();
            so.FindProperty("steeringFinish").objectReferenceValue = Asset<Material>("Materials/DockCar/Wheel.mat");
            // porta animada + cinto de segurança (mesma coreografia do fim do Ato 5, sem ligação direta)
            so.FindProperty("hinge").objectReferenceValue = ShipDockSetup.BuildDriverDoorHinge(root);
            so.FindProperty("doorLeaf").objectReferenceValue = Part("Door_Left_Front").transform;
            so.FindProperty("doorGlass").objectReferenceValue = Part("Win_Door_Left_Front").transform;
            so.FindProperty("windshield").objectReferenceValue = Part("Win_Front");
            so.FindProperty("beltModel").objectReferenceValue = Asset<GameObject>("Models/Clear/DriverSeatBelt.fbx");
            so.FindProperty("beltDraw").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockBeltDraw.wav");
            so.FindProperty("beltLatch").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockBeltLatch.wav");
            so.FindProperty("unlatch").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockCarDoorOpen.wav");
            so.FindProperty("shut").objectReferenceValue = Asset<AudioClip>("SoundEffects/DockCarDoorShut.wav");
            so.FindProperty("rustle").objectReferenceValue = Asset<AudioClip>("SoundEffects/ClearClothRustle_02.wav");
            var foleyGo = new GameObject("Foley"); foleyGo.transform.SetParent(root, false);
            var foley = foleyGo.AddComponent<AudioSource>(); foley.playOnAwake = false; foley.spatialBlend = 0.15f;
            so.FindProperty("foley").objectReferenceValue = foley;
            foreach (string side in new[] { "Left", "Right" })
            {
                var hand = new GameObject(side + " Hand").transform; hand.SetParent(root, false);
                var handModel = (GameObject)PrefabUtility.InstantiatePrefab(Asset<GameObject>("Models/Clear/Clear" + side + "Hand.fbx"), hand);
                var skin = handModel.GetComponentInChildren<SkinnedMeshRenderer>();
                skin.sharedMaterial = Asset<Material>("Models/Clear/Clear_Mat.mat");
                for (int pose = 0; pose < skin.sharedMesh.blendShapeCount; pose++) skin.SetBlendShapeWeight(pose, 0f);
                PrefabUtility.RecordPrefabInstancePropertyModifications(skin);
                hand.gameObject.SetActive(false);
                so.FindProperty(side.ToLowerInvariant() + "Hand").objectReferenceValue = hand;
            }
            var dash = new GameObject("Luz do painel").AddComponent<Light>(); dash.transform.SetParent(root, false);
            dash.transform.localPosition = seat.localPosition + new Vector3(.12f, -.29f, .08f);
            dash.color = new Color(1f, .81f, .61f); dash.intensity = .23f * .42f; dash.range = .88f; dash.enabled = false;   // a intensidade do Ato 5 já dirigindo
            so.FindProperty("dashLight").objectReferenceValue = dash;
            var lenses = so.FindProperty("headlightLenses"); lenses.arraySize = 2;
            lenses.GetArrayElementAtIndex(0).objectReferenceValue = Part("Light_Front_Left");
            lenses.GetArrayElementAtIndex(1).objectReferenceValue = Part("Light_Front_Right");
            // faróis: mesmo feixe do Ato 5, um pouco mais longo para a estrada escura
            var hl = so.FindProperty("headlights");
            for (int i = 0; i < hl.arraySize; i++)
            {
                var l = hl.GetArrayElementAtIndex(i).objectReferenceValue as Light; if (l == null) continue;
                l.range = 95f; l.intensity = 820f; l.spotAngle = 68f; l.innerSpotAngle = 46f;
                l.shadows = LightShadows.None;   // desempenho (2026-12-01): a sombra dos faróis sobre a mata custava metade do quadro
                l.transform.rotation = root.rotation * Quaternion.Euler(3.6f, i == 0 ? -4f : 4f, 0f);
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("Carro: mãos no volante, luz do painel, lentes dos faróis, faróis 820/95 m");
        }

        // =============================================================== 2. a vegetação
        private sealed class Species { public string name; public bool tree = true, collider; public float trunk, shadowLod; }

        private static readonly string[] TreeNames = { "MataA", "MataB", "MataC", "PalmA", "PalmB", "Banana", "ShrubA", "ShrubB", "ShrubC" };
        private static readonly string[] DetailNames = { "GrassA", "GrassB", "Fern" };

        private static void ImportSettings()
        {
            string tex = VegDir + "/Vegetation_textures";
            void Tex(string n, bool normal, bool alpha)
            {
                var ti = (TextureImporter)AssetImporter.GetAtPath($"{tex}/{n}.png"); if (ti == null) return;
                bool dirty = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; dirty = true; }
                if (alpha && (!ti.alphaIsTransparency || !ti.mipMapsPreserveCoverage))
                { ti.alphaIsTransparency = true; ti.mipMapsPreserveCoverage = true; ti.alphaTestReferenceValue = 0.5f; dirty = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; dirty = true; }
                if (dirty) ti.SaveAndReimport();
            }
            Tex("FoliageAtlas", false, true); Tex("Bark", false, false); Tex("Bark_normal", true, false);
            var mi = (ModelImporter)AssetImporter.GetAtPath(VegDir + "/Vegetation.fbx");
            if (mi != null && (mi.importNormals != ModelImporterNormals.Import || mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.isReadable))
            {
                mi.importNormals = ModelImporterNormals.Import;     // as normais "da copa" vêm do Blender
                mi.materialImportMode = ModelImporterMaterialImportMode.None;
                mi.isReadable = false;
                mi.SaveAndReimport();
            }
        }

        private static Material VegMaterial(string name, bool leaf)
        {
            string dir = "Assets/_Project/Materials/Highway"; string path = $"{dir}/{name}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, path); }
            string tex = VegDir + "/Vegetation_textures";
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}/{(leaf ? "FoliageAtlas" : "Bark")}.png"));
            m.SetColor("_BaseColor", leaf ? new Color(0.92f, 0.95f, 0.9f) : Color.white);
            m.SetFloat("_Smoothness", leaf ? 0.12f : 0.05f); m.SetFloat("_Metallic", 0f);
            m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");
            if (leaf)
            {
                m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.5f); m.EnableKeyword("_ALPHATEST_ON");
                m.SetFloat("_Cull", (float)CullMode.Off); m.doubleSidedGI = true;
                m.DisableKeyword("_NORMALMAP"); m.SetTexture("_BumpMap", null);
            }
            else
            {
                var n = AssetDatabase.LoadAssetAtPath<Texture2D>($"{tex}/Bark_normal.png");
                m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", 1f); m.EnableKeyword("_NORMALMAP");
                m.SetFloat("_Cull", (float)CullMode.Back);
            }
            m.SetTextureScale("_BaseMap", Vector2.one);
            m.enableInstancing = true;
            m.renderQueue = leaf ? (int)RenderQueue.AlphaTest : -1;
            EditorUtility.SetDirty(m);
            return m;
        }

        private static Dictionary<string, GameObject> BuildPrefabs(System.Text.StringBuilder log)
        {
            ImportSettings();
            var bark = VegMaterial("VegBark", false); var leaf = VegMaterial("VegFoliage", true);
            var meshes = AssetDatabase.LoadAllAssetsAtPath(VegDir + "/Vegetation.fbx").OfType<Mesh>().ToDictionary(m => m.name, m => m);
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(VegDir + "/Vegetation.fbx");
            if (!Directory.Exists(PrefabDir)) Directory.CreateDirectory(PrefabDir);
            var result = new Dictionary<string, GameObject>();
            Material[] Mats(string obj, Mesh mesh)
            {
                // o FBX importa com MaterialImportMode.None (os slots vêm como Lit/Default-Material, nunca "Bark"),
                // então a convenção fixa de build_vegetation.py (BARK = 0, LEAF = 1) define o mapeamento:
                // 2 submalhas = [tronco, folhagem]; 1 submalha = só folhagem (arbustos, bananeira, capim, samambaia).
                return mesh.subMeshCount == 2 ? new[] { bark, leaf } : new[] { leaf };
            }
            GameObject Part(Transform parent, string obj, bool shadows)
            {
                if (!meshes.TryGetValue(obj, out var mesh)) { log.AppendLine("MALHA? " + obj); return null; }
                var go = new GameObject(obj); go.transform.SetParent(parent, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = Mats(obj, mesh);
                r.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                return go;
            }
            foreach (var n in TreeNames)
            {
                var root = new GameObject("Veg_" + n);
                bool shrub = n.StartsWith("Shrub");
                var l0 = Part(root.transform, n + "_LOD0", !shrub); var l1 = Part(root.transform, n + "_LOD1", false);
                var lg = root.AddComponent<LODGroup>();
                lg.SetLODs(new[]
                {
                    new LOD(shrub ? 0.09f : 0.16f, new[] { l0.GetComponent<Renderer>() }),
                    new LOD(shrub ? 0.016f : 0.011f, new[] { l1.GetComponent<Renderer>() }),
                });
                lg.fadeMode = LODFadeMode.None;
                lg.RecalculateBounds();
                if (n.StartsWith("Mata") || n.StartsWith("Palm"))
                {
                    // colisão só no tronco: ninguém atravessa a árvore, mas a copa não prende
                    var cap = root.AddComponent<CapsuleCollider>();
                    cap.radius = n.StartsWith("Palm") ? 0.25f : n == "MataB" ? 0.25f : 0.4f; cap.height = 4f; cap.center = new Vector3(0, 2f, 0);
                }
                result[n] = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Veg_{n}.prefab");
                // a mesma árvore SEM colisão, para a mata longe da estrada/trilhas (ninguém chega lá a pé)
                var cap0 = root.GetComponent<CapsuleCollider>();
                if (cap0 != null)
                {
                    Object.DestroyImmediate(cap0);
                    result[n + "_NC"] = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Veg_{n}_NC.prefab");
                }
                Object.DestroyImmediate(root);
            }
            foreach (var n in DetailNames)
            {
                var root = new GameObject("Veg_" + n);
                if (!meshes.TryGetValue(n, out var mesh)) { log.AppendLine("MALHA? " + n); Object.DestroyImmediate(root); continue; }
                // capim/samambaia também vão como "árvores" do terreno (os detalhes instanciados do terreno não
                // desenhavam o material URP Lit): uma LOD só, que some a ~45 m
                var part = new GameObject(n); part.transform.SetParent(root.transform, false);
                part.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = part.AddComponent<MeshRenderer>(); r.sharedMaterials = Mats(n, mesh); r.shadowCastingMode = ShadowCastingMode.Off;
                r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var lg = root.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.022f, new Renderer[] { r }) }); lg.fadeMode = LODFadeMode.None; lg.RecalculateBounds();
                result[n] = PrefabUtility.SaveAsPrefabAsset(root, $"{PrefabDir}/Veg_{n}.prefab");
                Object.DestroyImmediate(root);
            }
            foreach (var kv in meshes.Where(k => k.Key.EndsWith("LOD0") || DetailNames.Contains(k.Key)))
                log.AppendLine($"  {kv.Key}: {kv.Value.bounds.size.x:0.0}×{kv.Value.bounds.size.y:0.0}×{kv.Value.bounds.size.z:0.0} m, {kv.Value.subMeshCount} sub");
            return result;
        }

        /// <summary>Campo de distância (grade de 4 m) para estrada, trilhas e rio.</summary>
        private sealed class DistField
        {
            public readonly float[,] d; readonly Vector3 o; readonly float cell; readonly int n;
            public DistField(Vector3 origin, float size, float cellSize)
            {
                o = origin; cell = cellSize; n = Mathf.CeilToInt(size / cell) + 1; d = new float[n, n];
                for (int z = 0; z < n; z++) for (int x = 0; x < n; x++) d[z, x] = 1e6f;
            }
            public void Stamp(Vector3 p, float radius)
            {
                int cx = Mathf.RoundToInt((p.x - o.x) / cell), cz = Mathf.RoundToInt((p.z - o.z) / cell), r = Mathf.CeilToInt(radius / cell);
                for (int dz = -r; dz <= r; dz++) for (int dx = -r; dx <= r; dx++)
                {
                    int x = cx + dx, z = cz + dz; if (x < 0 || z < 0 || x >= n || z >= n) continue;
                    float dd = Vector2.Distance(new Vector2(o.x + x * cell, o.z + z * cell), new Vector2(p.x, p.z));
                    if (dd < d[z, x]) d[z, x] = dd;
                }
            }
            public void StampLine(Vector3 a, Vector3 b, float radius)
            {
                int k = Mathf.Max(1, Mathf.CeilToInt(Vector3.Distance(a, b) / (cell * 0.5f)));
                for (int i = 0; i <= k; i++) Stamp(Vector3.Lerp(a, b, i / (float)k), radius);
            }
            public float At(float wx, float wz)
            {
                float fx = (wx - o.x) / cell, fz = (wz - o.z) / cell;
                int x = Mathf.Clamp(Mathf.FloorToInt(fx), 0, n - 2), z = Mathf.Clamp(Mathf.FloorToInt(fz), 0, n - 2);
                float tx = Mathf.Clamp01(fx - x), tz = Mathf.Clamp01(fz - z);
                return Mathf.Lerp(Mathf.Lerp(d[z, x], d[z, x + 1], tx), Mathf.Lerp(d[z + 1, x], d[z + 1, x + 1], tx), tz);
            }
        }

        public static void Plant(Scene scene, System.Text.StringBuilder log)
        {
            var prefabs = BuildPrefabs(log);
            var roots = scene.GetRootGameObjects();
            Transform Find(string n) => roots.SelectMany(g => g.GetComponentsInChildren<Transform>(true)).FirstOrDefault(t => t.name == n);
            var terrain = roots.SelectMany(g => g.GetComponentsInChildren<Terrain>(true)).First();
            var td = terrain.terrainData; Vector3 to = terrain.transform.position; Vector3 size = td.size;
            var road = roots.SelectMany(g => g.GetComponentsInChildren<RoadPath>(true)).First().points;

            // ---- exclusões
            var roadD = new DistField(to, size.x, 4f);
            for (int i = 1; i < road.Length; i++) roadD.StampLine(road[i - 1], road[i], 40f);
            var trailD = new DistField(to, size.x, 4f);
            var trails = Find("Trilhas");
            if (trails != null)
                foreach (var mf in trails.GetComponentsInChildren<MeshFilter>(true))
                {
                    var v = mf.sharedMesh.vertices;
                    for (int i = 2; i + 1 < v.Length; i += 2)
                        trailD.StampLine(mf.transform.TransformPoint((v[i - 2] + v[i - 1]) * 0.5f), mf.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f), 14f);
                }
            // a entrada de terra da estrada até o condomínio é caminho de carro: mata aberta dos dois lados
            var accD = new DistField(to, size.x, 4f);
            if (trails != null)
                foreach (var mf in trails.GetComponentsInChildren<MeshFilter>(true).Where(m => m.name.StartsWith("Acesso")))
                {
                    var v = mf.sharedMesh.vertices;
                    for (int i = 2; i + 1 < v.Length; i += 2)
                        accD.StampLine(mf.transform.TransformPoint((v[i - 2] + v[i - 1]) * 0.5f), mf.transform.TransformPoint((v[i] + v[i + 1]) * 0.5f), 20f);
                }
            var riverD = new DistField(to, size.x, 4f);
            var rio = Find("Rio");
            if (rio != null) { var mf = rio.GetComponent<MeshFilter>(); foreach (var p in mf.sharedMesh.vertices) riverD.Stamp(rio.TransformPoint(p), 24f); }
            var sites = new List<(Vector3 c, float r)>();
            void Site(string n, float r) { var t = Find(n); if (t != null) sites.Add((t.position, r)); else log.AppendLine("LUGAR? " + n); }
            Site("Condominio_Mirante", 50f); Site("Vila_SaoBento", 60f); Site("Estacao_MorroDoFacho", 34f);
            var dawn = Find("DawnEntry");
            var village = Find("Vila_SaoBento");
            Vector3 cityDir = dawn != null ? (dawn.rotation * Vector3.forward) : Vector3.forward; cityDir.y = 0; cityDir.Normalize();

            td.SetTreeInstances(new TreeInstance[0], false);   // as árvores antigas (e as colisões delas) saem antes dos raios
            Physics.SyncTransforms();
            bool Blocked(float x, float z)
            {
                // casas, muros, placas, postes...: só planta onde o primeiro contato de cima é o próprio terreno
                var hits = Physics.RaycastAll(new Vector3(x, to.y + size.y + 50f, z), Vector3.down, size.y + 120f, ~0, QueryTriggerInteraction.Ignore);
                float best = float.MaxValue; Collider first = null;
                foreach (var h in hits) if (h.collider.gameObject.scene == scene && h.distance < best) { best = h.distance; first = h.collider; }
                return first != null && !(first is TerrainCollider);
            }
            float Height(float x, float z) => td.GetInterpolatedHeight((x - to.x) / size.x, (z - to.z) / size.z) + to.y;
            float Slope(float x, float z) => td.GetSteepness((x - to.x) / size.x, (z - to.z) / size.z);

            // zona: 0 = nada, 1 = só capim, 2 = arbusto, 3 = árvore
            int Zone(float x, float z, out float roadDist)
            {
                roadDist = roadD.At(x, z);
                if (roadDist < 5.2f) return 0;
                float h = Height(x, z);
                if (h < 1.0f) return 0;                                   // mar
                foreach (var s in sites)
                {
                    float d = Vector2.Distance(new Vector2(x, z), new Vector2(s.c.x, s.c.z));
                    if (d < s.r) return 0;
                    if (d < s.r + 6f) return 1;
                }
                if (dawn != null)
                {
                    Vector3 rel = new Vector3(x - dawn.position.x, 0, z - dawn.position.z);
                    if (rel.magnitude < 22f) return 1;
                    // a vista do amanhecer para a cidade fica livre de árvores altas
                    if (rel.magnitude < 160f && Vector3.Angle(rel, cityDir) < 32f) return 2;
                }
                float ac = accD.At(x, z);
                if (ac < 4.0f) return 0;
                if (ac < 7.0f) return 1;
                if (ac < 11.0f) return 2;
                float tr = trailD.At(x, z);
                // (rodada 3) clareira mais larga: chão limpo até 2,8 m do eixo, só capim baixo até 4,8 m, sem árvore alta até 8,5 m
                if (tr < 2.8f) return 0;
                if (tr < 4.8f) return 1;
                if (tr < 8.5f) return 2;
                float rv = riverD.At(x, z);
                if (rv < 6f) return 0;
                if (rv < 12f) return 1;
                if (roadDist < 8.5f) return 1;
                if (roadDist < 13f) return 2;
                if (Slope(x, z) > 38f) return 2;
                return 3;
            }

            var allNames = TreeNames.Concat(DetailNames).Concat(TreeNames.Where(n => prefabs.ContainsKey(n + "_NC")).Select(n => n + "_NC")).ToArray();
            int Proto(string n) => System.Array.IndexOf(allNames, n);
            td.treePrototypes = allNames.Select(n => new TreePrototype { prefab = prefabs[n], bendFactor = 0f }).ToArray();
            var rnd = new System.Random(606);
            float R() => (float)rnd.NextDouble();
            var trees = new List<TreeInstance>(160000);
            void Add(string n, float x, float z, float scale)
            {
                if (Blocked(x, z)) return;
                // colisão no tronco só perto de onde ela anda (estrada, trilhas, lugares); longe, a variante sem colisão
                if (prefabs.ContainsKey(n + "_NC") && roadD.At(x, z) > 30f && trailD.At(x, z) > 30f &&
                    !sites.Any(st => Vector2.Distance(new Vector2(x, z), new Vector2(st.c.x, st.c.z)) < st.r + 30f)) n = n + "_NC";
                float y = (Height(x, z) - to.y) / size.y;
                trees.Add(new TreeInstance
                {
                    prototypeIndex = Proto(n), position = new Vector3((x - to.x) / size.x, y, (z - to.z) / size.z),
                    rotation = R() * Mathf.PI * 2f, heightScale = scale * (0.92f + 0.16f * R()), widthScale = scale,
                    color = Color.Lerp(new Color(0.85f, 0.88f, 0.82f), Color.white, R()), lightmapColor = Color.white,
                });
            }
            int[] count = new int[allNames.Length];
            const float cell = 4.6f;
            int nCells = Mathf.FloorToInt(size.x / cell);
            for (int iz = 0; iz < nCells; iz++)
                for (int ix = 0; ix < nCells; ix++)
                {
                    float x = to.x + (ix + 0.1f + 0.8f * R()) * cell, z = to.z + (iz + 0.1f + 0.8f * R()) * cell;
                    int zone = Zone(x, z, out float rd);
                    if (zone == 0) continue;
                    float h = Height(x, z);
                    float vd = village != null ? Vector2.Distance(new Vector2(x, z), new Vector2(village.position.x, village.position.z)) : 1e6f;
                    bool coast = h < 6f, nearVillage = vd < 170f;
                    // floresta densa até 220 m da estrada/trilhas/lugares; depois fica mais aberta
                    float far = Mathf.InverseLerp(220f, 500f, Mathf.Min(rd, trailD.At(x, z) + 40f));
                    if (zone == 3 && R() < Mathf.Lerp(0.62f, 0.16f, far))
                    {
                        float p = R(); string n;
                        if (coast) n = p < 0.55f ? (R() < 0.5f ? "PalmA" : "PalmB") : p < 0.8f ? "MataB" : "ShrubB";
                        else if (nearVillage) n = p < 0.32f ? (R() < 0.5f ? "PalmA" : "PalmB") : p < 0.46f ? "Banana" : p < 0.78f ? "MataB" : "MataA";
                        else n = p < 0.30f ? "MataA" : p < 0.68f ? "MataB" : p < 0.88f ? "MataC" : p < 0.95f ? "PalmB" : "Banana";
                        Add(n, x, z, 0.78f + 0.45f * R()); count[Proto(n)]++;
                    }
                    // samambaias no chão da mata perto de onde ela passa
                    if (zone == 3 && Mathf.Min(rd, trailD.At(x, z)) < 90f && R() < 0.3f)
                    { Add("Fern", x + (R() - 0.5f) * cell, z + (R() - 0.5f) * cell, 0.8f + 0.5f * R()); count[Proto("Fern")]++; }
                    // sub-bosque: arbustos entre as árvores e fazendo a parede da beira da estrada
                    float shrubP = zone == 2 ? 0.75f : zone == 3 ? Mathf.Lerp(0.5f, 0.06f, far) : 0f;
                    if (shrubP > 0f && R() < shrubP)
                    {
                        float sx = x + (R() - 0.5f) * cell * 0.9f, sz = z + (R() - 0.5f) * cell * 0.9f;
                        if (Zone(sx, sz, out _) >= 2)
                        {
                            float p = R(); string n = p < 0.4f ? "ShrubA" : p < 0.75f ? "ShrubB" : "ShrubC";
                            if (coast && R() < 0.5f) n = "ShrubC";
                            Add(n, sx, sz, 0.75f + 0.6f * R()); count[Proto(n)]++;
                        }
                    }
                }
            // ---- ADENSAMENTO NAS MARGENS (pedido 2026-12-01: "aumentar significativamente a densidade de árvores ao longo do
            // percurso, especialmente nas margens próximas à estrada"): mais uma grade de 3,2 m só nos primeiros 60 m de cada
            // lado — árvores logo depois da parede de arbustos, fechando o céu sobre a pista.
            const float mcell = 3.2f;
            int mn = Mathf.FloorToInt(size.x / mcell);
            for (int iz = 0; iz < mn; iz++)
                for (int ix = 0; ix < mn; ix++)
                {
                    float x = to.x + (ix + R()) * mcell, z = to.z + (iz + R()) * mcell;
                    float rd0 = roadD.At(x, z);
                    if (rd0 < 10f || rd0 > 60f) continue;
                    int zone = Zone(x, z, out float rd);
                    if (zone < 2) continue;
                    float near = 1f - Mathf.InverseLerp(14f, 60f, rd);          // mais denso colado à estrada
                    if (zone == 3 && R() < 0.30f + 0.35f * near)
                    {
                        float p = R(); string n = p < 0.35f ? "MataA" : p < 0.75f ? "MataB" : p < 0.92f ? "MataC" : "PalmB";
                        Add(n, x, z, 0.8f + 0.45f * R()); count[Proto(n)]++;
                    }
                    else if (R() < 0.35f + 0.3f * near)
                    {
                        string n = R() < 0.5f ? "ShrubB" : "ShrubA";
                        Add(n, x, z, 0.8f + 0.6f * R()); count[Proto(n)]++;
                    }
                }
            // ---- capim: grade de 2,3 m nas faixas onde ela anda ou olha (beira da estrada, trilhas, bordas dos lugares)
            const float gcell = 2.3f;
            int gn = Mathf.FloorToInt(size.x / gcell);
            for (int iz = 0; iz < gn; iz++)
                for (int ix = 0; ix < gn; ix++)
                {
                    float x = to.x + (ix + R()) * gcell, z = to.z + (iz + R()) * gcell;
                    float rd0 = roadD.At(x, z), tr0 = trailD.At(x, z);
                    bool siteEdge = sites.Any(st => { float d = Vector2.Distance(new Vector2(x, z), new Vector2(st.c.x, st.c.z)); return d > st.r - 2f && d < st.r + 25f; });
                    if (rd0 > 32f && tr0 > 22f && !siteEdge) continue;
                    int zone = Zone(x, z, out float rd);
                    if (zone == 0) continue;
                    float edge = 1f - Mathf.InverseLerp(5f, 30f, Mathf.Min(rd, tr0 + 3f));
                    if (R() < 0.35f + 0.5f * edge) { string n = R() < 0.6f ? "GrassA" : "GrassB"; Add(n, x, z, 0.8f + 0.55f * R()); count[Proto(n)]++; }
                }
            td.SetTreeInstances(trees.ToArray(), false);
            log.AppendLine($"Árvores do terreno: {trees.Count} — " + string.Join(", ", allNames.Select((n, i) => $"{n} {count[i]}")));
            td.detailPrototypes = new DetailPrototype[0];

            terrain.treeDistance = 240f; terrain.treeBillboardDistance = 240f; terrain.treeMaximumFullLODCount = 400;   // a névoa já some com o resto
            terrain.treeLODBiasMultiplier = 1f;
            terrain.detailObjectDistance = 0f;
            terrain.drawTreesAndFoliage = true;

            EditorUtility.SetDirty(td); EditorUtility.SetDirty(terrain);
            AssetDatabase.SaveAssets();
        }
    }
}
