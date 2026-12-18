using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TheDelivery.Act7;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Fotos isoladas dos assets complexos do Ato 7 (2026-12-12). Marcador Temp/Act7AssetShots.pending →
    /// Temp/Act7Assets/NN_Nome.png + Temp/Act7AssetShots.txt. Renderiza numa cena de pré-visualização (não mexe na
    /// cena aberta), com os materiais do jogo.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7AssetShots
    {
        private const string Marker = "Temp/Act7AssetShots.pending";
        private const string Dir = "Assets/_Project/Models/Act7/";

        // (arquivo, malha | null = modelo inteiro, rótulo)
        private static readonly (string fbx, string mesh, string label)[] Items =
        {
            ("LeninCharred/LeninCharred.fbx", null, "Lenin carbonizado"),
            ("PrecinctCop/PrecinctCop.fbx", null, "Policial do balcão"),
            ("PrecinctCop2/PrecinctCop2.fbx", null, "Agente (sala do Delegado)"),
            ("Act7Revolver38.fbx", null, "Revólver .38"),
            ("Act7Lighter.fbx", "LT_Lighter", "Isqueiro"),
            ("Act7Precinct.fbx", "Act7_PrecinctFacade", "Fachada da Delegacia (4º DP)"),
            ("Act7Architecture.fbx", "PeriferiaSobrado_A", "Sobrado da periferia A"),
            ("Act7Architecture.fbx", "PeriferiaSobrado_B", "Sobrado da periferia B"),
            ("Act7CloseProps.fbx", "Act7_BreakerPanel", "Quadro de disjuntores"),
            ("Act7CloseProps.fbx", "Act7_GatePowerBox", "Caixa de força do portão"),
            ("Act7CloseProps.fbx", "Act7_ResidentWindow", "Janela da moradora"),
            ("Act7LargeProps.fbx", "Act7_SlidingGate", "Portão de correr (ferro-velho)"),
            ("Act7LargeProps.fbx", "Act7_DepotGantrySign", "Pórtico do ferro-velho"),
            ("Act7LargeProps.fbx", "Act7_BarShutter", "Porta de enrolar do bar"),
            ("Act7BarFurniture.fbx", "BB_WCDoor", "Porta do banheiro do bar"),
            ("Act7BarFurniture.fbx", "BB_BackBarShelf", "Prateleira de bebidas"),
            ("Act7BarFurniture.fbx", "BB_ChestFreezer", "Freezer horizontal"),
            ("Act7BarFurniture.fbx", "BB_SlotMachine", "Caça-níquel"),
            ("Act7BarFurniture.fbx", "BB_CueRack", "Suporte de tacos"),
            ("Act7BarFurniture.fbx", "BB_PoolTable", "Mesa de sinuca"),
            ("Act7BarFurniture.fbx", "BB_CrateRedFull", "Engradado cheio (vermelho)"),
            ("Act7BarFurniture.fbx", "BB_CrateYellowFull", "Engradado cheio (amarelo)"),
            ("Act7BarSmall.fbx", "BS_SnackDisplay", "Estufa de salgados"),
            ("Act7BarSmall.fbx", "BS_BottleRowA", "Fileira de garrafas A"),
            ("Act7BarSmall.fbx", "BS_BottleRowC", "Fileira de garrafas C"),
            ("Act7BarSmall.fbx", "BS_PoolBalls", "Bolas de sinuca"),
            ("Act7DepotHeap.fbx", "DP_ScrapHeap", "Monte de sucata"),
            ("Act7DepotHeap.fbx", "DP_MagnetCrane", "Guindaste eletroímã"),
            ("Act7DepotContainers.fbx", "DP_Container20A", "Contêiner 20' A"),
            ("Act7DepotContainers.fbx", "DP_Container20B", "Contêiner 20' B"),
            ("Act7DepotContainers.fbx", "DP_Container20C", "Contêiner 20' C"),
            ("Act7DepotContainers.fbx", "DP_CacambaEntulho", "Caçamba de entulho"),
            ("Act7DepotContainers.fbx", "DP_CacambaSucata", "Caçamba de sucata"),
            ("Act7DepotYard.fbx", "DP_Container40", "Contêiner 40'"),
            ("Act7DepotYard.fbx", "DP_ContainerOpen", "Contêiner aberto (abrigo)"),
            ("Act7DepotYard.fbx", "DP_FenceZincA", "Cerca de zinco"),
            ("Act7DepotYard.fbx", "DP_FencePallet", "Cerca de paletes"),
            ("Act7DepotYard.fbx", "DP_FenceMesh", "Cerca de tela"),
            ("Act7DepotMachines.fbx", "DP_ScaleKiosk", "Guarita da balança"),
            ("Act7DepotMachines.fbx", "DP_Weighbridge", "Balança rodoviária"),
            ("Act7DepotMachines.fbx", "DP_Forklift", "Empilhadeira"),
            ("Act7DepotMachines.fbx", "DP_CrushedStackA", "Pilha de carros prensados A"),
            ("Act7DepotMachines.fbx", "DP_CrushedStackB", "Pilha de carros prensados B"),
            ("Act7DepotMachines.fbx", "DP_CrushedStackC", "Pilha de carros prensados C"),
            ("Act7DepotRows1.fbx", "DP_CarRowA", "Fileira de carcaças A"),
            ("Act7DepotRows1.fbx", "DP_CarRowB", "Fileira de carcaças B"),
            ("Act7DepotRows2.fbx", "DP_CarRowC", "Fileira de carcaças C"),
            ("Act7DepotRows2.fbx", "DP_CarRowD", "Fileira de carcaças D"),
            ("Act7DepotBays.fbx", "DP_FillAluminio", "Baia de alumínio"),
            ("Act7DepotBays.fbx", "DP_FillCobre", "Baia de cobre"),
            ("Act7DepotBays.fbx", "DP_FillFerro", "Baia de ferro"),
            ("Act7DepotBays.fbx", "DP_FillMista", "Baia mista"),
            ("Act7DepotExtras.fbx", "DP_RimPile", "Pilha de rodas"),
            ("Act7DepotExtras.fbx", "DP_BatteryPallet", "Palete de baterias"),
            ("Act7DepotExtras.fbx", "DP_CatadorCart", "Carroça de catador"),
            ("Act7DepotExtras.fbx", "DP_CableCoils", "Bobinas de cabo"),
            ("Act7DepotProps.fbx", "DP_PalletRackA", "Porta-palete A"),
            ("Act7DepotProps.fbx", "DP_PalletRackB", "Porta-palete B"),
            ("Act7DepotProps.fbx", "DP_TireWall", "Parede de pneus"),
            ("Act7DepotProps.fbx", "DP_GasCage", "Gaiola de botijões"),
            ("Act7PrecinctInterior.fbx", "PI_ArchiveShelf", "Estante do arquivo (delegacia)"),
            // lote 3 (2026-12-18): móveis comuns do interior da delegacia
            ("Act7PrecinctInterior.fbx", "PI_Counter", "Balcão do saguão (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_OfficeDesk", "Mesa de escritório (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_OfficeChair", "Cadeira de escritório (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_WaitingBench", "Banco de espera (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_FilingCabinet", "Arquivo de aço (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_CrtMonitor", "Monitor CRT (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_DeskClutter", "Objetos de mesa (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_LampHousing", "Calha fluorescente (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_Bunk", "Beliche da cela (delegacia)"),
            ("Act7PrecinctInterior.fbx", "PI_LockerBank", "Armários do vestiário (delegacia)"),
        };

        static Act7AssetShots() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            filter = File.ReadAllText(Marker).Split(new[] { ',', '\n', '\r', ' ' }, System.StringSplitOptions.RemoveEmptyEntries);
            File.Delete(Marker);
            var log = new System.Text.StringBuilder();
            try { Run(log); }
            catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            File.WriteAllText("Temp/Act7AssetShots.txt", log.ToString());
        }

        private static string[] filter = new string[0];
        private static string OutDir => filter.Length > 0 ? "Temp/Act7AssetsNew" : "Temp/Act7Assets";

        private static void Run(System.Text.StringBuilder log)
        {
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
            Act7BakedKit.LoadAll(new System.Text.StringBuilder());
            var scene = EditorSceneManager.NewPreviewScene();
            try
            {
                var camGo = new GameObject("Cam");
                SceneManager.MoveGameObjectToScene(camGo, scene);
                var cam = camGo.AddComponent<Camera>();
                cam.scene = scene;
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.17f, 0.17f, 0.18f);
                cam.fieldOfView = 28f;
                cam.nearClipPlane = 0.005f; cam.farClipPlane = 500f;
                AddLight(scene, Quaternion.Euler(38f, -35f, 0f), 1.6f, new Color(1f, 0.96f, 0.9f));
                AddLight(scene, Quaternion.Euler(20f, 150f, 0f), 0.7f, new Color(0.8f, 0.87f, 1f));
                AddLight(scene, Quaternion.Euler(-60f, 40f, 0f), 0.35f, Color.white);
                var rt = new RenderTexture(1400, 1000, 24, RenderTextureFormat.ARGB32) { antiAliasing = 8 };
                cam.targetTexture = rt;
                var tex = new Texture2D(rt.width, rt.height, TextureFormat.RGB24, false);

                int n = 0;
                foreach (var it in Items)
                {
                    n++;
                    string key = it.mesh ?? (it.fbx.Contains("Revolver") ? "Revolver38Frame" : it.fbx);
                    if (filter.Length > 0 && !filter.Contains(key)) continue;
                    GameObject go; List<Renderer> rends;
                    if (it.mesh != null && Act7BakedKit.Has(it.mesh))
                    {
                        // peça de kit: a malha e o material exatamente como o jogo coloca
                        go = new GameObject(it.mesh);
                        SceneManager.MoveGameObjectToScene(go, scene);
                        go.AddComponent<MeshFilter>().sharedMesh = Act7BakedKit.GetMesh(it.mesh);
                        go.AddComponent<MeshRenderer>().sharedMaterial = Act7BakedKit.GetMaterial(it.mesh);
                        rends = new List<Renderer> { go.GetComponent<Renderer>() };
                    }
                    else
                    {
                        var asset = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + it.fbx);
                        if (asset == null) { log.AppendLine($"{n:00} FALTA {it.fbx}"); continue; }
                        go = (GameObject)Object.Instantiate(asset);
                        SceneManager.MoveGameObjectToScene(go, scene);
                        go.transform.position = Vector3.zero;
                        foreach (var a in go.GetComponentsInChildren<Animator>(true)) a.enabled = false;
                        string matPath = Dir + it.fbx.Replace(".fbx", it.fbx.Contains("/") ? ".mat" : "_Mat.mat");
                        var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                        rends = go.GetComponentsInChildren<Renderer>(true).ToList();
                        if (mat != null) foreach (var r in rends) { var m = r.sharedMaterials; for (int k = 0; k < m.Length; k++) m[k] = mat; r.sharedMaterials = m; }
                        else log.AppendLine($"   sem material {matPath}");
                        if (it.mesh != null)
                        {
                            foreach (var r in rends) r.enabled = r.name == it.mesh;
                            rends = rends.Where(r => r.name == it.mesh).ToList();
                        }
                        if (it.fbx.Contains("Revolver")) Act7WeaponPickup.ApplyFrame(go.transform, AssetDatabase.LoadAssetAtPath<Mesh>(Act7BakedKit.MeshyDir + "/Revolver38Frame/Revolver38Frame_Fit.asset"), AssetDatabase.LoadAssetAtPath<Material>(Act7BakedKit.MeshyDir + "/Revolver38Frame/Revolver38Frame_Mat.mat"));
                        if (it.fbx.Contains("Revolver")) { foreach (var r in rends) if (r.name == "Casing") r.enabled = false; rends = rends.Where(r => r.enabled).ToList(); }
                    }
                    if (rends.Count == 0) { log.AppendLine($"{n:00} SEM MALHA {it.mesh} em {it.fbx}"); Object.DestroyImmediate(go); continue; }
                    foreach (var r in rends) if (r is SkinnedMeshRenderer s) s.updateWhenOffscreen = true;
                    Bounds b = rends[0].bounds;
                    foreach (var r in rends) b.Encapsulate(r.bounds);
                    // vista 3/4 de frente (−Z é a frente na maioria dos kits), um pouco de cima
                    // "+costas" no marcador: também fotografa o lado +Z (para saber onde fica a frente da peça)
                    string safe = new string(it.label.Select(c => char.IsLetterOrDigit(c) ? c : '_').ToArray());
                    float baseYaw = it.mesh == "Act7_PrecinctFacade" ? 215f : 35f;
                    int views = filter.Contains("+costas") ? 2 : 1;
                    for (int v = 0; v < views; v++)
                    {
                        Vector3 dir = Quaternion.Euler(18f, baseYaw + v * 180f, 0f) * Vector3.back;
                        float radius = b.extents.magnitude;
                        float dist = radius / Mathf.Sin(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 0.92f;
                        cam.transform.position = b.center - dir.normalized * -dist;
                        cam.transform.LookAt(b.center);
                        cam.Render();
                        RenderTexture.active = rt;
                        tex.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
                        tex.Apply();
                        RenderTexture.active = null;
                        File.WriteAllBytes($"{OutDir}/{n:00}_{safe}{(v == 1 ? "_costas" : "")}.png", tex.EncodeToPNG());
                    }
                    int faces = rends.Sum(r => { var m = r is SkinnedMeshRenderer s ? s.sharedMesh : r.GetComponent<MeshFilter>()?.sharedMesh; return m != null ? (int)(m.triangles.Length / 3) : 0; });
                    log.AppendLine($"{n:00}|{it.label}|{it.fbx}|{it.mesh ?? "(inteiro)"}|{faces} tri|{b.size.x:0.00}x{b.size.y:0.00}x{b.size.z:0.00} m");
                    Object.DestroyImmediate(go);
                }
                cam.targetTexture = null;
                Object.DestroyImmediate(rt);
            }
            finally { EditorSceneManager.ClosePreviewScene(scene); }
            log.AppendLine("FIM");
        }

        private static void AddLight(Scene scene, Quaternion rot, float intensity, Color c)
        {
            var go = new GameObject("Luz");
            SceneManager.MoveGameObjectToScene(go, scene);
            go.transform.rotation = rot;
            var l = go.AddComponent<Light>();
            l.type = LightType.Directional; l.intensity = intensity; l.color = c; l.shadows = LightShadows.Soft;
        }
    }
}
