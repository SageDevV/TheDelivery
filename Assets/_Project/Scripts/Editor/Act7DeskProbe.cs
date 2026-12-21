using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-19: medição SÓ DE LEITURA do vão sob a mesa do delegado (Esconderijo_MesaDelegado na Finale), no espaço
    /// local do esconderijo: limites da malha, mapa do vão livre (altura da primeira superfície acima do chão) e cortes
    /// horizontais em z. Serve para pôr a câmera do esconderijo de fato debaixo do tampo.
    /// Marcador Temp/Act7DeskProbe.pending → Temp/Act7DeskProbe.txt. Não altera nem salva a cena.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7DeskProbe
    {
        private const string Marker = "Temp/Act7DeskProbe.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";

        static Act7DeskProbe() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7DeskProbe.txt", log.ToString());
        }

        private static void Run(StringBuilder log)
        {
            var scene = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = false;
            if (!scene.IsValid() || !scene.isLoaded) { scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive); openedHere = true; }
            try
            {
                Transform host = null;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var t in root.GetComponentsInChildren<Transform>(true))
                        if (t.name == "Esconderijo_MesaDelegado") { host = t; break; }
                if (host == null) { log.AppendLine("host não encontrado"); return; }
                log.AppendLine($"host {host.position.ToString("F3")} yaw {host.eulerAngles.y:F1}");
                foreach (Transform c in host)
                    log.AppendLine($"  filho {c.name} local {c.localPosition.ToString("F3")} rot {c.localEulerAngles.ToString("F0")}");

                // triângulos da mesa no espaço local do esconderijo
                var tris = new List<Vector3>();
                foreach (var mf in host.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf.sharedMesh == null || mf.GetComponent<MeshRenderer>() == null) continue;
                    var m = mf.sharedMesh;
                    if (!m.isReadable) { log.AppendLine($"malha {m.name} não legível"); continue; }
                    var v = m.vertices; var idx = m.triangles;
                    var w = new Vector3[v.Length];
                    for (int i = 0; i < v.Length; i++) w[i] = host.InverseTransformPoint(mf.transform.TransformPoint(v[i]));
                    for (int i = 0; i < idx.Length; i++) tris.Add(w[idx[i]]);
                    log.AppendLine($"malha {mf.name}/{m.name} {idx.Length / 3} tri");
                }
                if (tris.Count == 0) return;
                var b = new Bounds(tris[0], Vector3.zero);
                foreach (var p in tris) b.Encapsulate(p);
                log.AppendLine($"limites locais {b.min.ToString("F3")} .. {b.max.ToString("F3")}");

                // mapa: primeira superfície acima de y=0.03 numa vertical (x,z); '.' = nada (aberto), dígitos = decímetros
                log.AppendLine("MAPA vão livre (dm) — linhas = z (de max p/ min), colunas = x (de min p/ max), passo 0.1");
                for (float z = Mathf.Ceil(b.max.z * 10f) / 10f + 0.1f; z >= b.min.z - 0.15f; z -= 0.1f)
                {
                    var row = new StringBuilder($"z{z,6:F2} ");
                    for (float x = Mathf.Floor(b.min.x * 10f) / 10f - 0.1f; x <= b.max.x + 0.15f; x += 0.1f)
                    {
                        float y = FirstUp(tris, new Vector3(x, 0.03f, z));
                        row.Append(y > 50f ? " ." : $"{Mathf.Min(99, Mathf.RoundToInt(y * 10f)),2}");
                    }
                    log.AppendLine(row.ToString());
                }

                // cortes em z a várias alturas, em x=0 e x=±0.3: onde há parede (painel, pedestal) ao longo de z
                foreach (float x in new[] { -0.3f, 0f, 0.3f })
                    foreach (float y in new[] { 0.25f, 0.45f, 0.60f })
                    {
                        var hits = AlongZ(tris, new Vector3(x, y, b.min.z - 0.5f), b.max.z - b.min.z + 1f);
                        log.AppendLine($"corte z em x={x:F2} y={y:F2}: " + string.Join(" ", hits.ConvertAll(h => h.ToString("F3"))));
                    }
                foreach (float z in new[] { -0.2f, 0f, 0.2f })
                    foreach (float y in new[] { 0.45f })
                    {
                        var hits = AlongX(tris, new Vector3(b.min.x - 0.5f, y, z), b.max.x - b.min.x + 1f);
                        log.AppendLine($"corte x em z={z:F2} y={y:F2}: " + string.Join(" ", hits.ConvertAll(h => h.ToString("F3"))));
                    }
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static float FirstUp(List<Vector3> tris, Vector3 o)
        {
            float best = 99f;
            for (int i = 0; i < tris.Count; i += 3)
                if (Ray(o, Vector3.up, tris[i], tris[i + 1], tris[i + 2], out float t) && t < best) best = t;
            return best > 50f ? 99f : o.y + best;
        }

        private static List<float> AlongZ(List<Vector3> tris, Vector3 o, float len)
        {
            var r = new List<float>();
            for (int i = 0; i < tris.Count; i += 3)
                if (Ray(o, Vector3.forward, tris[i], tris[i + 1], tris[i + 2], out float t) && t < len) r.Add(o.z + t);
            r.Sort();
            return Dedup(r);
        }

        private static List<float> AlongX(List<Vector3> tris, Vector3 o, float len)
        {
            var r = new List<float>();
            for (int i = 0; i < tris.Count; i += 3)
                if (Ray(o, Vector3.right, tris[i], tris[i + 1], tris[i + 2], out float t) && t < len) r.Add(o.x + t);
            r.Sort();
            return Dedup(r);
        }

        private static List<float> Dedup(List<float> s)
        {
            var r = new List<float>();
            foreach (var v in s) if (r.Count == 0 || v - r[r.Count - 1] > 0.004f) r.Add(v);
            return r;
        }

        // Möller–Trumbore, dos dois lados
        private static bool Ray(Vector3 o, Vector3 d, Vector3 a, Vector3 b, Vector3 c, out float t)
        {
            t = 0f;
            Vector3 e1 = b - a, e2 = c - a, p = Vector3.Cross(d, e2);
            float det = Vector3.Dot(e1, p);
            if (Mathf.Abs(det) < 1e-9f) return false;
            float inv = 1f / det;
            Vector3 s = o - a;
            float u = Vector3.Dot(s, p) * inv;
            if (u < 0f || u > 1f) return false;
            Vector3 q = Vector3.Cross(s, e1);
            float v = Vector3.Dot(d, q) * inv;
            if (v < 0f || u + v > 1f) return false;
            t = Vector3.Dot(e2, q) * inv;
            return t > 1e-5f;
        }
    }
}
