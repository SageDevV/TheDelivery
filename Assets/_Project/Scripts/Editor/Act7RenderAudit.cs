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
    /// 2026-12-19: auditoria de renderização do Ato 7 (só leitura). Abre a Finale aditiva, soma a memória de GPU das texturas
    /// usadas pelos renderers, os triângulos, as luzes em tempo real (com e sem sombra) e lista os maiores consumidores.
    /// Marcador Temp/Act7RenderAudit.pending → Temp/Act7RenderAudit.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7RenderAudit
    {
        private const string Marker = "Temp/Act7RenderAudit.pending";
        static Act7RenderAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7RenderAudit.txt", log.ToString());
        }

        private static float Bpp(TextureFormat f)
        {
            switch (f)
            {
                case TextureFormat.DXT1: case TextureFormat.DXT1Crunched: case TextureFormat.BC4: return 4f;
                case TextureFormat.DXT5: case TextureFormat.DXT5Crunched: case TextureFormat.BC5: case TextureFormat.BC7: case TextureFormat.BC6H: return 8f;
                case TextureFormat.RGBA32: case TextureFormat.ARGB32: case TextureFormat.BGRA32: return 32f;
                case TextureFormat.RGB24: return 24f;
                case TextureFormat.RGBAHalf: return 64f;
                case TextureFormat.RGBAFloat: return 128f;
                case TextureFormat.R8: case TextureFormat.Alpha8: return 8f;
                case TextureFormat.R16: case TextureFormat.RHalf: return 16f;
                default: return 32f;
            }
        }

        public static void Run(StringBuilder log)
        {
            var path = "Assets/Scenes/Finale.unity";
            var scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var rends = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).ToList();
                var active = rends.Where(r => r.enabled && r.gameObject.activeInHierarchy).ToList();
                var texUse = new Dictionary<Texture, int>();
                long tris = 0; int shadowCasters = 0;
                var meshTris = new Dictionary<Mesh, (long tris, int count)>();
                foreach (var r in active)
                {
                    if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shadowCasters++;
                    Mesh m = r is SkinnedMeshRenderer s ? s.sharedMesh : (r.TryGetComponent<MeshFilter>(out var mf) ? mf.sharedMesh : null);
                    if (m != null)
                    {
                        long t = 0; for (int i = 0; i < m.subMeshCount; i++) t += m.GetIndexCount(i) / 3;
                        tris += t;
                        meshTris[m] = meshTris.TryGetValue(m, out var e) ? (e.tris + t, e.count + 1) : (t, 1);
                    }
                    foreach (var mat in r.sharedMaterials)
                    {
                        if (mat == null) continue;
                        foreach (var id in mat.GetTexturePropertyNameIDs())
                        {
                            var tx = mat.GetTexture(id);
                            if (tx == null) continue;
                            texUse[tx] = texUse.TryGetValue(tx, out var c) ? c + 1 : 1;
                        }
                    }
                }
                long totalTex = 0;
                var rows = new List<(string name, long bytes, string info, string path)>();
                foreach (var kv in texUse)
                {
                    var tx = kv.Key;
                    long b = 0; string info = tx.GetType().Name;
                    if (tx is Texture2D t2)
                    {
                        b = (long)(t2.width * (long)t2.height * Bpp(t2.format) / 8f * (t2.mipmapCount > 1 ? 1.333f : 1f));
                        info = $"{t2.width}x{t2.height} {t2.format} mips {t2.mipmapCount}";
                    }
                    else b = UnityEngine.Profiling.Profiler.GetRuntimeMemorySizeLong(tx);
                    totalTex += b;
                    rows.Add((tx.name, b, info, AssetDatabase.GetAssetPath(tx)));
                }
                var lights = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Light>(true)).Where(l => l.enabled && l.gameObject.activeInHierarchy).ToList();
                log.AppendLine($"renderers ativos {active.Count} (de {rends.Count}), sombra {shadowCasters}, triângulos {tris:N0}");
                log.AppendLine($"texturas únicas {texUse.Count}, GPU estimada {totalTex / 1048576f:F0} MB");
                log.AppendLine($"luzes ativas {lights.Count}: realtime {lights.Count(l => l.lightmapBakeType != LightmapBakeType.Baked)}, com sombra {lights.Count(l => l.shadows != LightShadows.None)}, pontuais/spot com sombra {lights.Count(l => l.shadows != LightShadows.None && l.type != LightType.Directional)}");
                var bySize = rows.GroupBy(r => r.info).Select(g => (g.Key, g.Count(), g.Sum(x => x.bytes))).OrderByDescending(x => x.Item3).Take(12);
                log.AppendLine("== por tamanho/formato");
                foreach (var g in bySize) log.AppendLine($"  {g.Key} ×{g.Item2} = {g.Item3 / 1048576f:F0} MB");
                log.AppendLine("== por pasta");
                foreach (var g in rows.GroupBy(r => Path.GetDirectoryName(r.path)?.Replace('\\', '/') ?? "?").Select(g => (g.Key, g.Count(), g.Sum(x => x.bytes))).OrderByDescending(x => x.Item3).Take(25))
                    log.AppendLine($"  {g.Item3 / 1048576f,6:F0} MB  ×{g.Item2,3}  {g.Key}");
                log.AppendLine("== malhas com mais triângulos no total");
                foreach (var kv in meshTris.OrderByDescending(k => k.Value.tris).Take(25))
                    log.AppendLine($"  {kv.Value.tris,10:N0} tri  ×{kv.Value.count,3}  {kv.Key.name}  {AssetDatabase.GetAssetPath(kv.Key)}");
                long meshyTot = 0; var meshyRows = meshTris.Where(k => AssetDatabase.GetAssetPath(k.Key).Contains("/Models/Act7/Meshy/")).OrderByDescending(k => k.Value.tris).ToList();
                foreach (var kv in meshyRows) meshyTot += kv.Value.tris;
                log.AppendLine($"== peças Meshy/Tripo: {meshyRows.Count} malhas, {meshyTot:N0} triângulos no total");
                foreach (var kv in meshyRows) log.AppendLine($"  MESHY {kv.Value.tris / kv.Value.count,8} tri x{kv.Value.count,3} = {kv.Value.tris,9:N0}  {AssetDatabase.GetAssetPath(kv.Key)}");
                var shadowLights = lights.Where(l => l.shadows != LightShadows.None).ToList();
                log.AppendLine("== luzes com sombra");
                foreach (var l in shadowLights.Take(60)) log.AppendLine($"  {l.type} {l.name} int {l.intensity:F1} range {l.range:F0} pos {l.transform.position}");
            }
            finally { EditorSceneManager.CloseScene(scene, true); }
        }
    }
}
