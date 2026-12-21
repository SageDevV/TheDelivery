using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.FX;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Carregador central de toda a biblioteca de malhas assadas em Blender Cycles PBR 2K do projeto
    /// (grupos exclusivos do Ato 7 em <c>Assets/_Project/Models/Act7/</c> + catálogo brasileiro de
    /// <c>Highway/</c> e <c>Street/</c> + viatura policial real <c>Interceptor.prefab</c> convertida para URP/Lit).
    /// </summary>
    public static class Act7BakedKit
    {
        private static readonly Dictionary<string, Mesh> Meshes = new Dictionary<string, Mesh>();
        public static bool IsKitMesh(Mesh m) => m != null && Meshes.ContainsValue(m);
        public static IEnumerable<string> Names => Meshes.Keys;
        private static readonly Dictionary<string, Material> Mats = new Dictionary<string, Material>();
        private static readonly Dictionary<string, Mesh> Originals = new Dictionary<string, Mesh>();
        /// <summary>Malha original do kit (antes da troca pela versão Meshy).</summary>
        public static Mesh GetOriginalMesh(string meshName) => Originals.TryGetValue(meshName, out var m) ? m : GetMesh(meshName);
        public const string MeshyDir = "Assets/_Project/Models/Act7/Meshy";
        /// <summary>Viatura da Meshy que substitui o Interceptor importado na frente da delegacia (2026-12-19).</summary>
        public const string PoliceCarMeshy = "Act7_PoliceCar";

        public static void LoadAll(StringBuilder log)
        {
            Meshes.Clear();
            Mats.Clear();

            int loaded = 0;
            // 1. Ativos heróis (close-ups em atlas 2K dedicado + portas/letreiros grandes) e arquitetura exclusivos do Ato 7
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7CloseProps", log);
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7LargeProps", log);
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7Precinct", log);      // delegacia em atlas próprio (2026-12-08)
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7Architecture", log);
            // a porta de aço amassa em runtime: a malha precisa ser Read/Write
            if (AssetImporter.GetAtPath("Assets/_Project/Models/Act7/Act7PrecinctInterior.fbx") is ModelImporter pim && !pim.isReadable)
            { pim.isReadable = true; pim.SaveAndReimport(); }
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7PrecinctInterior", log);   // interior da delegacia (2026-12-08)
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7Lighter", log);            // isqueiro da Clear (o celular quebrou na batida)
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7FavelaParts", log);        // peças das casas do preenchimento urbano
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7BarFurniture", log);       // kit de boteco: mobiliário do bar (2026-12-10)
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7BarSmall", log);           // kit de boteco: garrafas, copos, placas, miúdos
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotContainers", log);    // ferro-velho: contêineres e caçambas
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotMachines", log);      // ferro-velho: prensados, empilhadeira, balança, guarita
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotBays", log);          // ferro-velho: cargas e placas das baias, letreiro
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotProps", log);          // ferro-velho: estantes, oficina, iluminação, placas
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotHeap", log);
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotRows1", log);
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotRows2", log);
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotYard", log);
            loaded += LoadPack("Assets/_Project/Models/Act7", "Act7DepotExtras", log);         // ferro-velho nível 2: monte+guindaste, fileiras, contêineres/cercas, peças únicas

            // 2. Catálogo brasileiro Cycles PBR já assado no projeto (Highway + Street)
            string[] highwayPacks =
            {
                "Condo", "CondoArch", "CondoProps", "CondoExtra", "CondoLife", "Extra",
                "Station", "StationBig", "StationDetail", "StationYard",
                "VillageDetail", "VillageFacade", "VillageInterior"
            };
            foreach (var g in highwayPacks)
                loaded += LoadPack("Assets/_Project/Models/Highway", g, log);

            string[] streetPacks = { "Furniture", "Shops", "Signs", "Entrance" };
            foreach (var g in streetPacks)
                loaded += LoadPack("Assets/_Project/Models/Street", g, log);

            log?.AppendLine($"[Act7BakedKit] {loaded} malhas Cycles PBR carregadas (Act7 + Highway + Street).");
            LoadMeshyOverrides(log);
        }

        /// <summary>2026-12-12: peças refeitas na Meshy (Models/Act7/Meshy/&lt;Nome&gt;/&lt;Nome&gt;_Fit.asset + _Mat.mat, geradas
        /// pelo Act7MeshyFit no tamanho e na posição da peça original) substituem a malha do kit de mesmo nome.</summary>
        private static void LoadMeshyOverrides(StringBuilder log)
        {
            Originals.Clear();
            if (!Directory.Exists(MeshyDir)) return;
            int n = 0;
            foreach (var d in Directory.GetDirectories(MeshyDir))
            {
                string name = Path.GetFileName(d);
                var fit = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshyDir}/{name}/{name}_Fit.asset");
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MeshyDir}/{name}/{name}_Mat.mat");
                if (fit == null || mat == null || !Meshes.ContainsKey(name)) continue;
                Originals[name] = Meshes[name];
                Meshes[name] = fit; Mats[name] = mat; n++;
            }
            log?.AppendLine($"[Act7BakedKit] {n} peças trocadas pela versão Meshy.");
        }

        private static int LoadPack(string dir, string groupName, StringBuilder log)
        {
            string fbxPath = $"{dir}/{groupName}.fbx";
            if (!File.Exists(fbxPath))
            {
                log?.AppendLine($"[Act7BakedKit] AVISO: pack ausente: {fbxPath}");
                return 0;
            }

            if (AssetImporter.GetAtPath(fbxPath) is ModelImporter mi)
            {
                bool dirty = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }

            Material mat = RoadCarModelsSetup.BuildMaterial(groupName, dir);
            int count = 0;
            foreach (var m in AssetDatabase.LoadAllAssetsAtPath(fbxPath).OfType<Mesh>())
            {
                // Mantém prioridade para packs carregados primeiro (Act7 > Condo > Station > Village > Street)
                if (!Meshes.ContainsKey(m.name))
                {
                    Meshes[m.name] = m;
                    Mats[m.name] = mat;
                    count++;
                }
            }
            return count;
        }

        public static bool Has(string meshName) => Meshes.ContainsKey(meshName);
        public static Mesh GetMesh(string meshName) => Meshes.TryGetValue(meshName, out var m) ? m : null;
        public static Material GetMaterial(string meshName) => Mats.TryGetValue(meshName, out var m) ? m : null;

        /// <summary>2026-12-17: peça Meshy sem equivalente no kit (Models/Act7/Meshy/&lt;Nome&gt;/&lt;Nome&gt;_Fit.asset + _Mat.mat,
        /// encaixada pelo Act7MeshyFit na caixa do box.txt). Devolve null se a peça não existir.</summary>
        public static bool HasMeshyPart(string name) =>
            AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshyDir}/{name}/{name}_Fit.asset") != null &&
            AssetDatabase.LoadAssetAtPath<Material>($"{MeshyDir}/{name}/{name}_Mat.mat") != null;

        public static GameObject PlaceMeshyPart(Transform parent, string name, Vector3 localPos, Quaternion localRot, Vector3 localScale,
            string customName = null, bool batchStatic = false)
        {
            var mesh = AssetDatabase.LoadAssetAtPath<Mesh>($"{MeshyDir}/{name}/{name}_Fit.asset");
            var mat = AssetDatabase.LoadAssetAtPath<Material>($"{MeshyDir}/{name}/{name}_Mat.mat");
            if (mesh == null || mat == null) return null;
            var go = new GameObject(string.IsNullOrEmpty(customName) ? name : customName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = localScale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = mat;
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;
            if (batchStatic) GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
            return go;
        }

        public static GameObject Place(
            Transform parent,
            string meshName,
            Vector3 worldPos,
            float yaw = 0f,
            float scale = 1f,
            bool collider = true,
            bool batchStatic = true,
            string customName = null,
            bool meshCollider = false)
        {
            if (!Meshes.TryGetValue(meshName, out var mesh))
                return null;

            var go = new GameObject(string.IsNullOrEmpty(customName) ? meshName : customName);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats[meshName];
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            if (collider)
            {
                if (meshCollider)
                {
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mesh;
                }
                else
                {
                    go.AddComponent<BoxCollider>();
                }
            }

            if (batchStatic)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            return go;
        }

        public static GameObject PlaceLocal(
            Transform parent,
            string meshName,
            Vector3 localPos,
            Quaternion localRot,
            float scale = 1f,
            bool collider = false,
            bool batchStatic = false,
            string customName = null)
        {
            if (!Meshes.TryGetValue(meshName, out var mesh))
                return null;

            var go = new GameObject(string.IsNullOrEmpty(customName) ? meshName : customName);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localPos;
            go.transform.localRotation = localRot;
            go.transform.localScale = Vector3.one * scale;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = Mats[meshName];
            mr.shadowCastingMode = ShadowCastingMode.On;
            mr.receiveShadows = true;

            if (collider)
                go.AddComponent<BoxCollider>();

            if (batchStatic)
                GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);

            return go;
        }

        /// <summary>Monta uma linha contínua de alambrado real (<c>FencePanel</c> 3 m) com arame farpado (<c>BarbedWire3m</c>).</summary>
        public static void PlaceChainLinkRow(Transform parent, string name, Vector3 a, Vector3 b, bool withBarbedWire = true, bool collider = true)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.25f) return;
            float yaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg - 90f;
            int count = Mathf.Max(1, Mathf.RoundToInt(len / 3.0f));
            float segLen = len / count;
            float scaleX = segLen / 3.0f;

            var grp = Act7SceneSetup.Group(parent, name);
            for (int i = 0; i < count; i++)
            {
                Vector3 mid = Vector3.Lerp(a, b, (i + 0.5f) / count);
                var fp = Place(grp, "FencePanel", mid, yaw, 1f, collider, batchStatic: true, customName: $"{name}_Seg{i}");
                if (fp != null) fp.transform.localScale = new Vector3(scaleX, 1.15f, 1f);
                if (withBarbedWire && Has("BarbedWire3m"))
                {
                    // BarbedWire3m já tem sua malha modelada em Y = 2.26..2.47 m (encaixa direto no topo do FencePanel!)
                    var bw = Place(grp, "BarbedWire3m", mid + Vector3.up * 0.12f, yaw, 1f, collider: false, batchStatic: true, customName: $"{name}_Barb{i}");
                    if (bw != null) bw.transform.localScale = new Vector3(scaleX, 1f, 1f);
                }
            }
        }

        /// <summary>Monta uma linha contínua de mureta + grade de ferro com pontas de lança (<c>FenceGrille</c> 3 m).</summary>
        public static void PlaceWroughtFenceRow(Transform parent, string name, Vector3 a, Vector3 b, Material lowWallMat, bool withBarbedWire = true)
        {
            Vector3 diff = b - a;
            float len = diff.magnitude;
            if (len < 0.25f) return;
            float yaw = Mathf.Atan2(diff.x, diff.z) * Mathf.Rad2Deg - 90f;
            int count = Mathf.Max(1, Mathf.RoundToInt(len / 3.0f));
            float segLen = len / count;
            float scaleX = segLen / 3.0f;

            var grp = Act7SceneSetup.Group(parent, name);
            Vector3 center = (a + b) * 0.5f;
            // Mureta de concreto PBR sob a grade (0..1.05 m)
            Act7PbrFactory.TiledBox(grp, name + "_Mureta", center + Vector3.up * 0.525f, new Vector3(len, 1.05f, 0.34f), lowWallMat, 0.5f, yaw, collider: true);
            for (int i = 0; i < count; i++)
            {
                Vector3 mid = Vector3.Lerp(a, b, (i + 0.5f) / count);
                var fg = Place(grp, "FenceGrille", mid + Vector3.up * 1.04f, yaw, 1f, collider: true, batchStatic: true, customName: $"{name}_Grade{i}");
                if (fg != null) fg.transform.localScale = new Vector3(scaleX, 1.55f, 1f);
                if (withBarbedWire && Has("BarbedWire3m"))
                {
                    // Encaixa exatamente sobre o topo da grade (1.04 + 1.55*1.12 = 2.78 m -> offset +0.52 m)
                    var bw = Place(grp, "BarbedWire3m", mid + Vector3.up * 0.52f, yaw, 1f, collider: false, batchStatic: true, customName: $"{name}_Barb{i}");
                    if (bw != null) bw.transform.localScale = new Vector3(scaleX, 1f, 1f);
                }
            }
        }

        /// <summary>
        /// Instancia a viatura policial real <c>Assets/Imports/Police Car &amp; Helicopter/Prefabs/Interceptor.prefab</c>
        /// com material convertido para URP/Lit PBR (<c>car.tif</c>) e giroflex azul/vermelho funcional (<see cref="SirenLightEffect"/>).
        /// </summary>
        public static SirenLightEffect PlacePoliceInterceptor(
            Transform parent,
            string name,
            Vector3 worldPos,
            float yaw,
            float phaseOffset,
            float flashRate,
            List<Transform> audit)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            go.transform.SetPositionAndRotation(worldPos, Quaternion.Euler(0f, yaw, 0f));

            var interceptorPrefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Imports/Police Car & Helicopter/Prefabs/Interceptor.prefab");
            Material urpPoliceMat = GetOrCreatePoliceInterceptorMaterial();
            float roofY = 1.66f;
            // centro e meia largura do giroflex no teto (espaço local da viatura) e a frente (farol)
            float barZ = -0.08f, barHalfX = 0.30f, frontZ = 2.45f;

            // 2026-12-19: viatura genérica preta e branca da Meshy (Act7_PoliceCar) no lugar do Interceptor importado;
            // adesivos "POLÍCIA CIVIL" (Act7TextureRealism) e giroflex/luzes continuam os do jogo, medidos na malha nova
            if (HasMeshyPart(PoliceCarMeshy))
            {
                var car = PlaceMeshyPart(go.transform, PoliceCarMeshy, Vector3.zero, Quaternion.identity, Vector3.one, "ViaturaMeshy", batchStatic: true);
                var mesh = car.GetComponent<MeshFilter>().sharedMesh;
                Bounds mb = mesh.bounds;
                var bc = car.AddComponent<BoxCollider>();
                bc.center = mb.center; bc.size = new Vector3(mb.size.x * 0.92f, mb.size.y, mb.size.z);   // retrovisores fora
                roofY = mb.max.y;
                // giroflex = o que está a até 8 cm do topo
                var top = mesh.vertices.Where(v => v.y > mb.max.y - 0.08f).ToList();
                if (top.Count > 0)
                {
                    barZ = (top.Min(v => v.z) + top.Max(v => v.z)) * 0.5f;
                    barHalfX = Mathf.Clamp((top.Max(v => v.x) - top.Min(v => v.x)) * 0.25f, 0.18f, 0.40f);
                }
                frontZ = mb.max.z - 0.45f;
                audit?.Add(car.transform);
            }
            else if (interceptorPrefab != null)
            {
                var inst = Act7SceneSetup.PlacePrefabGrounded(go.transform, interceptorPrefab, worldPos, yaw, 1.0f, 0f);
                if (inst != null)
                {
                    inst.name = "ViaturaInterceptor";
                    // Atualiza qualquer material Legacy/Standard para URP/Lit mantendo a textura policial real car.tif!
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        var shared = r.sharedMaterials;
                        for (int i = 0; i < shared.Length; i++)
                            shared[i] = urpPoliceMat;
                        r.sharedMaterials = shared;
                    }
                    // Garante collider sólido na viatura
                    if (inst.GetComponentInChildren<Collider>(true) == null)
                    {
                        var bc = inst.gameObject.AddComponent<BoxCollider>();
                        bc.center = new Vector3(0f, 0.80f, 0f);
                        bc.size = new Vector3(1.95f, 1.55f, 4.75f);
                    }
                    // Mede a altura real do topo do giroflex da viatura
                    var bounds = new Bounds(inst.position, Vector3.zero);
                    bool init = false;
                    foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                    {
                        if (!init) { bounds = r.bounds; init = true; }
                        else bounds.Encapsulate(r.bounds);
                    }
                    if (init) roofY = Mathf.Clamp(bounds.max.y - worldPos.y, 1.45f, 2.05f);
                    audit?.Add(inst);
                }
            }

            // Luzes emissivas discretas + fontes de luz azul e vermelha posicionadas exatamente no giroflex real do teto
            var redMat = Act7SceneSetup.MakeMat("Act7PoliceBarRed", new Color(1f, 0.14f, 0.10f), 0.2f, new Color(5.5f, 0.6f, 0.4f));
            var blueMat = Act7SceneSetup.MakeMat("Act7PoliceBarBlue", new Color(0.14f, 0.45f, 1f), 0.2f, new Color(0.5f, 2.2f, 6.2f));
            if (!HasMeshyPart(PoliceCarMeshy) || !File.Exists($"{MeshyDir}/{PoliceCarMeshy}/{PoliceCarMeshy}_Emission.png"))
            {   // a viatura da Meshy acende as lentes pela máscara de emissão; o Interceptor usa as caixas
                Act7SceneSetup.Box(go.transform, "GiroflexGlowEsq", go.transform.TransformPoint(new Vector3(-barHalfX, roofY - 0.03f, barZ)), new Vector3(0.42f, 0.11f, 0.20f), blueMat, yaw, collider: false);
                Act7SceneSetup.Box(go.transform, "GiroflexGlowDir", go.transform.TransformPoint(new Vector3( barHalfX, roofY - 0.03f, barZ)), new Vector3(0.42f, 0.11f, 0.20f), redMat, yaw, collider: false);
            }

            // no Interceptor o vermelho fica à direita (+x); na viatura da Meshy a lente azul é a da direita
            float redSide = HasMeshyPart(PoliceCarMeshy) ? -1f : 1f;
            var redL = new GameObject("SirenRed").AddComponent<Light>();
            redL.transform.SetParent(go.transform, false);
            redL.transform.localPosition = new Vector3(redSide * (barHalfX + 0.02f), roofY + 0.14f, barZ);
            redL.type = LightType.Point;
            redL.color = new Color(1.0f, 0.14f, 0.12f);
            redL.range = 24f;
            redL.intensity = 18f;
            redL.shadows = LightShadows.None;

            var blueL = new GameObject("SirenBlue").AddComponent<Light>();
            blueL.transform.SetParent(go.transform, false);
            blueL.transform.localPosition = new Vector3(-redSide * (barHalfX + 0.02f), roofY + 0.14f, barZ);
            blueL.type = LightType.Point;
            blueL.color = new Color(0.14f, 0.46f, 1.0f);
            blueL.range = 24f;
            blueL.intensity = 18f;
            blueL.shadows = LightShadows.None;

            // Faróis baixos acesos da viatura estacionada
            var headL = new GameObject("FarolViatura").AddComponent<Light>();
            headL.transform.SetParent(go.transform, false);
            headL.transform.localPosition = new Vector3(0f, 0.72f, frontZ);
            headL.transform.localRotation = Quaternion.Euler(10f, 0f, 0f);
            headL.type = LightType.Spot;
            headL.color = new Color(0.95f, 0.96f, 1.0f);
            headL.range = 18f;
            headL.intensity = 14f;
            headL.spotAngle = 62f;
            headL.shadows = LightShadows.None;

            var siren = go.AddComponent<SirenLightEffect>();
            var so = new SerializedObject(siren);
            so.FindProperty("redLight").objectReferenceValue = redL;
            so.FindProperty("blueLight").objectReferenceValue = blueL;
            so.FindProperty("maxIntensity").floatValue = 22f;
            so.FindProperty("flashesPerSecond").floatValue = flashRate;
            so.FindProperty("phaseOffset").floatValue = phaseOffset;
            so.ApplyModifiedPropertiesWithoutUndo();
            return siren;
        }

        private static Material GetOrCreatePoliceInterceptorMaterial()
        {
            const string dir = "Assets/_Project/Materials/Act7/Pbr";
            if (!AssetDatabase.IsValidFolder(dir))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Materials/Act7"))
                    AssetDatabase.CreateFolder("Assets/_Project/Materials", "Act7");
                AssetDatabase.CreateFolder("Assets/_Project/Materials/Act7", "Pbr");
            }
            const string path = dir + "/Act7_PoliceInterceptor.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null)
            {
                mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
                AssetDatabase.CreateAsset(mat, path);
            }
            else if (mat.shader == null || !mat.shader.name.Contains("Universal Render Pipeline"))
            {
                mat.shader = Shader.Find("Universal Render Pipeline/Lit");
            }

            var tex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Imports/Police Car & Helicopter/Textures/car.tif");
            if (tex != null) mat.SetTexture("_BaseMap", tex);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Metallic", 0.32f);
            mat.SetFloat("_Smoothness", 0.76f);
            mat.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
