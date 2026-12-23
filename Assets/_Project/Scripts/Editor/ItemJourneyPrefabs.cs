using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.UI;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Modelos do INVENTÁRIO DA JORNADA (2026-12-17): o inventário mostra itens de cenas que já não estão
    /// carregadas, então cada item precisa de um prefab próprio em Resources/ItemShowcase/&lt;id&gt; (só malha +
    /// material, sem scripts). Barra, arame e gancho vêm do <see cref="ItemShowcaseAssetsSetup"/>; este monta os
    /// outros 9 a partir dos mesmos assets que o jogo usa (FBX/prefabs e o kit assado do Ato 7).
    /// Menu "Tools/The Delivery/Inventário - modelos dos itens"; marcador <c>Temp/ItemJourneyPrefabs.pending</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class ItemJourneyPrefabs
    {
        private const string MarkerPath = "Temp/ItemJourneyPrefabs.pending";
        private const string Dir = "Assets/_Project/Resources/ItemShowcase";
        private static double nextPoll;

        // id, asset (FBX/prefab) ou "kit:<malha do Act7BakedKit>" ou "<FBX>#<filho>" (só uma peça do FBX), material opcional que substitui todos os slots
        private static readonly (string id, string source, string mat)[] Specs =
        {
            ("phone_cafe", "Assets/_Project/Models/Cafe/Tables.fbx#Phone", "Assets/_Project/Models/Cafe/Tables_Mat.mat"),   // (2026-12-21) o celular da mesa do Ato 1
            ("notes_cafe", "Assets/_Project/Models/Cafe/Tables.fbx#StudyNotes", "Assets/_Project/Models/Cafe/Tables_Mat.mat"),   // (2026-12-22) as anotações da Clear (estudo do Ato 1)
            ("food_bag", "Assets/_Project/Models/FoodBag.fbx", null),
            ("burger", "Assets/_Project/Prefabs/Food.prefab", null),
            ("key", "Assets/_Project/Models/Ship/CellProps/Key/Key.fbx", "Assets/_Project/Models/Ship/CellProps/Key/Key.mat"),
            ("phone", "Assets/_Project/Models/Cellphone.fbx", null),
            ("jerrycan", "Assets/_Project/Prefabs/Highway/HeldJerrycan.prefab", null),
            ("lighter", "Assets/_Project/Models/Act7/Act7Lighter.fbx", "Assets/_Project/Models/Act7/Act7Lighter_Mat.mat"),
            ("crowbar", "kit:Act7_Crowbar", null),
            ("fuse", "kit:FuseCartridge", null),
            ("revolver", "Assets/_Project/Models/Act7/Act7Revolver38.fbx", "Assets/_Project/Models/Act7/Act7Revolver38_Mat.mat"),
        };

        static ItemJourneyPrefabs() => EditorApplication.update += AutoRun;

        private static void AutoRun()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(MarkerPath) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(MarkerPath);
            Run();
        }

        [MenuItem("Tools/The Delivery/Inventário - modelos dos itens")]
        public static void Run()
        {
            var log = new StringBuilder();
            Directory.CreateDirectory(Dir);
            bool kitLoaded = false;
            foreach (var (id, source, matPath) in Specs)
            {
                GameObject src = null;
                var temp = new GameObject("tmp_" + id);
                if (source.StartsWith("kit:"))
                {
                    if (!kitLoaded) { Act7BakedKit.LoadAll(null); kitLoaded = true; }
                    src = Act7BakedKit.PlaceLocal(temp.transform, source.Substring(4), Vector3.zero, Quaternion.identity, 1f);
                }
                else if (source.Contains("#"))
                {
                    // uma peça só de um FBX com várias (o celular é um filho do Tables.fbx da Cafeteria)
                    string path = source.Substring(0, source.IndexOf('#')), child = source.Substring(source.IndexOf('#') + 1);
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                    if (asset != null)
                    {
                        var whole = (GameObject)Object.Instantiate(asset);
                        var part = whole.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == child);
                        if (part != null)
                        {
                            part.SetParent(temp.transform, true);
                            src = part.gameObject;
                            // peça deitada na cena (o celular em cima da mesa): fica de pé para a foto, com a tela
                            // inclinada para cima, senão gira de lado como uma lâmina
                            var pr = part.GetComponentInChildren<Renderer>();
                            if (pr != null)
                            {
                                Vector3 sz = pr.bounds.size;
                                if (sz.y < 0.25f * Mathf.Min(sz.x, sz.z))
                                    part.rotation = Quaternion.AngleAxis(sz.z >= sz.x ? 75f : -75f, sz.z >= sz.x ? Vector3.right : Vector3.forward) * part.rotation;
                            }
                        }
                        Object.DestroyImmediate(whole);
                    }
                }
                else
                {
                    var asset = AssetDatabase.LoadAssetAtPath<GameObject>(source);
                    if (asset != null) src = (GameObject)Object.Instantiate(asset, temp.transform);
                }
                if (src == null) { log.AppendLine($"[{id}] FONTE AUSENTE: {source}"); Object.DestroyImmediate(temp); continue; }
                src.transform.localPosition = Vector3.zero;   // a rotação de importação do FBX fica (a cópia é feita a partir do temp)
                src.SetActive(true);                          // o Food.prefab é salvo com a raiz desligada
                if (!string.IsNullOrEmpty(matPath))
                {
                    var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                    if (mat != null)
                        foreach (var r in src.GetComponentsInChildren<Renderer>(true))
                        {
                            var ms = r.sharedMaterials;
                            for (int k = 0; k < ms.Length; k++) ms[k] = mat;
                            r.sharedMaterials = ms;
                        }
                }
                var copy = ItemStudio.CopyVisual(temp, null);
                copy.name = id;
                copy.SetActive(true);
                int parts = 0; string mats = "";
                var bounds = new Bounds(); bool any = false;
                foreach (var r in copy.GetComponentsInChildren<MeshRenderer>())
                {
                    parts++;
                    foreach (var m in r.sharedMaterials) mats += (m != null ? m.name : "null") + " ";
                    if (!any) { bounds = r.bounds; any = true; } else bounds.Encapsulate(r.bounds);
                }
                PrefabUtility.SaveAsPrefabAsset(copy, $"{Dir}/{id}.prefab");
                Object.DestroyImmediate(copy);
                Object.DestroyImmediate(temp);
                log.AppendLine($"[{id}] {parts} peças · {bounds.size.x:0.000}×{bounds.size.y:0.000}×{bounds.size.z:0.000} m · {mats.Trim()}");
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Temp/ItemJourneyPrefabs.log", log.ToString());
            Debug.Log("[ItemJourneyPrefabs]\n" + log);
        }
    }
}
