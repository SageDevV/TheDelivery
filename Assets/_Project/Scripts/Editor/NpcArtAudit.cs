using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-20: auditoria de arte dos NPCs (só leitura), base do passe de realismo de pele/rosto/roupa.
    /// Abre cada cena aditiva e agrupa todo SkinnedMeshRenderer fora do Player pela malha de origem:
    /// cenas e instâncias, triângulos, blendshapes, LOD, altura, materiais (shader, mapas PBR presentes,
    /// tamanho importado × tamanho da fonte, compressão, mipmap, streaming). No fim lista prefabs com
    /// personagem que não aparecem nas cenas e a configuração de qualidade de textura.
    /// Marcador Temp/NpcArtAudit.pending (vazio = todas as cenas) → Temp/NpcArtAudit.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcArtAudit
    {
        private const string Marker = "Temp/NpcArtAudit.pending";
        private const string Out = "Temp/NpcArtAudit.txt";
        private static readonly string[] AllScenes = { "Nightmare", "Cafeteria", "Road", "Reception", "Apartment", "Escape", "Highway", "Finale" };

        private static readonly string[] Slots =
            { "_BaseMap", "_BumpMap", "_MetallicGlossMap", "_SpecGlossMap", "_OcclusionMap", "_EmissionMap", "_DetailMask", "_DetailAlbedoMap", "_DetailNormalMap", "_ParallaxMap" };

        private sealed class Model
        {
            public string key, mesh, path;
            public readonly Dictionary<string, int> scenes = new Dictionary<string, int>();
            public readonly SortedSet<string> examples = new SortedSet<string>();
            public readonly SortedSet<string> mats = new SortedSet<string>();
            public int tris, subs, blend, bones;
            public string blendNames = "";
            public bool lod, human;
            public float height;
        }

        static NpcArtAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            string arg = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            var log = new StringBuilder();
            var models = new Dictionary<string, Model>();
            var matDesc = new Dictionary<string, string>();
            foreach (var s in string.IsNullOrEmpty(arg) ? AllScenes : arg.Split(' '))
            {
                try { Scan(s, models, matDesc); }
                catch (System.Exception e) { log.AppendLine($"ERRO {s}: {e.Message}"); }
            }

            log.AppendLine($"== {models.Count} malhas de personagem fora do Player");
            foreach (var m in models.Values.OrderBy(m => m.scenes.Keys.Min()).ThenBy(m => m.mesh))
            {
                log.AppendLine($"MODELO {m.mesh} | {m.path}");
                log.AppendLine($"    cenas {string.Join(", ", m.scenes.Select(kv => $"{kv.Key}×{kv.Value}"))} | ex.: {string.Join("; ", m.examples.Take(3))}");
                log.AppendLine($"    {m.tris} tri, {m.subs} submalhas, {m.bones} ossos, {(m.human ? "humanoide" : "generic")}, altura {m.height:0.00} m, LOD {(m.lod ? "sim" : "não")}, blendshapes {m.blend}{(m.blend > 0 ? " (" + m.blendNames + ")" : "")}");
                foreach (var k in m.mats) log.AppendLine("    MAT " + matDesc[k]);
            }

            // Prefabs com personagem que não entraram em nenhuma cena (spawn em jogo ou sobra).
            log.AppendLine("== prefabs com SkinnedMeshRenderer fora das cenas");
            var seen = new HashSet<string>(models.Keys);
            foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/_Project" }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(p);
                if (go == null) continue;
                var smrs = go.GetComponentsInChildren<SkinnedMeshRenderer>(true).Where(r => r.sharedMesh != null).ToArray();
                if (smrs.Length == 0) continue;
                var fresh = smrs.Where(r => !seen.Contains(Key(r.sharedMesh))).Select(r => r.sharedMesh.name).Distinct().ToArray();
                if (fresh.Length > 0) log.AppendLine($"    {p}: {string.Join(", ", fresh)}");
            }

            log.AppendLine("== qualidade");
            log.AppendLine($"    nível {QualitySettings.names[QualitySettings.GetQualityLevel()]} | limite global de mip {QualitySettings.globalTextureMipmapLimit} | anisotrópico {QualitySettings.anisotropicFiltering} | streaming {QualitySettings.streamingMipmapsActive} orçamento {QualitySettings.streamingMipmapsMemoryBudget:0} MB");
            log.AppendLine("FIM");
            File.WriteAllText(Out, log.ToString());
        }

        private static string Key(Mesh mesh)
        {
            string p = AssetDatabase.GetAssetPath(mesh);
            return string.IsNullOrEmpty(p) ? "gerada:" + mesh.name : p + "|" + mesh.name;
        }

        private static void Scan(string name, Dictionary<string, Model> models, Dictionary<string, string> matDesc)
        {
            string path = $"Assets/Scenes/{name}.unity";
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
                {
                    if (r.sharedMesh == null) continue;
                    if (r.GetComponentInParent<TheDelivery.Player.PlayerController>(true) != null) continue;
                    string key = Key(r.sharedMesh);
                    if (!models.TryGetValue(key, out var m))
                    {
                        var mesh = r.sharedMesh;
                        m = new Model { key = key, mesh = mesh.name, path = AssetDatabase.GetAssetPath(mesh), subs = mesh.subMeshCount, blend = mesh.blendShapeCount, bones = r.bones?.Length ?? 0 };
                        for (int i = 0; i < mesh.subMeshCount; i++) m.tris += (int)(mesh.GetIndexCount(i) / 3);
                        m.blendNames = string.Join(",", Enumerable.Range(0, Mathf.Min(mesh.blendShapeCount, 12)).Select(mesh.GetBlendShapeName))
                                       + (mesh.blendShapeCount > 12 ? ",…" : "");
                        models[key] = m;
                    }
                    m.scenes[name] = m.scenes.TryGetValue(name, out int c) ? c + 1 : 1;
                    var anim = r.GetComponentInParent<Animator>(true);
                    var root = anim != null ? anim.transform : r.transform.root;
                    if (m.examples.Count < 6) m.examples.Add($"{root.name}{(root.gameObject.activeInHierarchy ? "" : " (off)")}");
                    m.human |= anim != null && anim.avatar != null && anim.avatar.isHuman;
                    m.lod |= r.GetComponentInParent<LODGroup>(true) != null;
                    m.height = Mathf.Max(m.height, r.bounds.size.y);
                    foreach (var mat in r.sharedMaterials)
                    {
                        if (mat == null) continue;
                        string mp = AssetDatabase.GetAssetPath(mat);
                        string mk = (string.IsNullOrEmpty(mp) ? "cena:" + name : mp) + "|" + mat.name;
                        m.mats.Add(mk);
                        if (!matDesc.ContainsKey(mk)) matDesc[mk] = Describe(mat, mp);
                    }
                }
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static string Describe(Material m, string matPath)
        {
            var sb = new StringBuilder();
            sb.Append($"{m.name} [{m.shader.name}] {(string.IsNullOrEmpty(matPath) ? "(instância da cena)" : matPath)}");
            var f = System.Globalization.CultureInfo.InvariantCulture;
            string Num(string p) => m.HasProperty(p) ? m.GetFloat(p).ToString("0.##", f) : "-";
            sb.Append($" | metal {Num("_Metallic")} liso {Num("_Smoothness")} normal× {Num("_BumpScale")} AO× {Num("_OcclusionStrength")}");
            if (m.HasProperty("_BaseColor")) sb.Append($" cor #{ColorUtility.ToHtmlStringRGB(m.GetColor("_BaseColor"))}");
            var listed = new HashSet<string>();
            foreach (var s in Slots)
            {
                if (!m.HasProperty(s)) continue;
                listed.Add(s);
                var t = m.GetTexture(s);
                sb.Append($"\n        {s}: {(t == null ? "—" : Tex(t))}");
            }
            foreach (var n in m.GetTexturePropertyNames())
            {
                if (listed.Contains(n) || n == "_MainTex" || n.StartsWith("unity_")) continue;
                var t = m.GetTexture(n);
                if (t != null) sb.Append($"\n        {n}: {Tex(t)}");
            }
            return sb.ToString();
        }

        private static string Tex(Texture t)
        {
            string p = AssetDatabase.GetAssetPath(t);
            if (string.IsNullOrEmpty(p)) return $"{t.width}x{t.height} (gerada em código) {t.name}";
            var ti = AssetImporter.GetAtPath(p) as TextureImporter;
            if (ti == null) return $"{t.width}x{t.height} (embutida em {Path.GetFileName(p)}) {t.name}";
            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            var pc = ti.GetPlatformTextureSettings("Standalone");
            int max = pc.overridden ? pc.maxTextureSize : ti.maxTextureSize;
            string comp = pc.overridden ? pc.format.ToString() : ti.textureCompression.ToString();
            return $"{t.width}x{t.height} (fonte {w}x{h}, máx {max}{(pc.overridden ? " PC" : "")}, {comp}{(ti.crunchedCompression ? " crunch " + ti.compressionQuality : "")}" +
                   $"{(ti.mipmapEnabled ? "" : ", SEM mip")}{(ti.streamingMipmaps ? ", stream" : "")}, {ti.textureType}{(ti.sRGBTexture ? "" : " linear")}) {p}";
        }
    }
}
