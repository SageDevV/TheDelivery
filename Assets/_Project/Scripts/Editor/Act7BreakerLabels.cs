using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-17: o quadro de disjuntores do Ato 7 passou a ser montado com peças da Meshy (gabinete aberto, 3 disjuntores,
    /// alavancas). A Meshy embaralha letras, então o TEXTO continua o do quadro original: esta ferramenta recorta da malha
    /// original (Act7_BreakerPanel, kit Act7CloseProps) só as partes que ficam — placa "QUADRO GERAL" com a legenda,
    /// conduítes/abraçadeiras, etiquetas "1: OFICINA / 2: POSTE / 3: PLACA" e os aros cromados dos LEDs — e salva em
    /// Models/Act7/Act7_BreakerLabels.asset (mesmo atlas/material do kit). Caixa, porta e disjuntores antigos ficam de fora.
    /// </summary>
    public static class Act7BreakerLabels
    {
        public const string AssetPath = "Assets/_Project/Models/Act7/Act7_BreakerLabels.asset";

        public static Mesh Build(StringBuilder log)
        {
            var src = Act7BakedKit.GetOriginalMesh("Act7_BreakerPanel");
            if (src == null) { log?.AppendLine("[Act7BreakerLabels] sem Act7_BreakerPanel no kit"); return null; }

            Vector3[] v = src.vertices; Vector3[] nrm = src.normals; Vector2[] uv = src.uv;
            int n = v.Length;

            // partes soltas: solda por posição (as costuras de UV separam vértices) + união pelos triângulos
            var weld = new Dictionary<Vector3Int, int>();
            var rep = new int[n];
            for (int i = 0; i < n; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 10000f), Mathf.RoundToInt(v[i].y * 10000f), Mathf.RoundToInt(v[i].z * 10000f));
                if (!weld.TryGetValue(k, out int r)) { r = i; weld[k] = i; }
                rep[i] = r;
            }
            var par = new int[n];
            for (int i = 0; i < n; i++) par[i] = i;
            int Find(int a) { while (par[a] != a) { par[a] = par[par[a]]; a = par[a]; } return a; }
            void Union(int a, int b) { a = Find(a); b = Find(b); if (a != b) par[a] = b; }

            var subTris = new List<int[]>();
            for (int s = 0; s < src.subMeshCount; s++)
            {
                int[] t = src.GetTriangles(s);
                subTris.Add(t);
                for (int i = 0; i < t.Length; i += 3) { Union(rep[t[i]], rep[t[i + 1]]); Union(rep[t[i + 1]], rep[t[i + 2]]); }
            }
            var comp = new Dictionary<int, Bounds>();
            for (int i = 0; i < n; i++)
            {
                int r = Find(rep[i]);
                if (comp.TryGetValue(r, out var b)) { b.Encapsulate(v[i]); comp[r] = b; }
                else comp[r] = new Bounds(v[i], Vector3.zero);
            }

            var keep = new Dictionary<int, bool>();
            int kept = 0;
            foreach (var kv in comp)
            {
                bool k = Keep(kv.Value);
                keep[kv.Key] = k;
                if (k) kept++;
            }

            // malha nova só com os triângulos das partes que ficam
            var map = new Dictionary<int, int>();
            var ov = new List<Vector3>(); var on = new List<Vector3>(); var ouv = new List<Vector2>(); var ot = new List<int>();
            foreach (var t in subTris)
                for (int i = 0; i < t.Length; i += 3)
                {
                    if (!keep[Find(rep[t[i]])]) continue;
                    for (int j = 0; j < 3; j++)
                    {
                        int a = t[i + j];
                        if (!map.TryGetValue(a, out int na))
                        {
                            na = ov.Count; map[a] = na;
                            ov.Add(v[a]);
                            on.Add(nrm.Length == n ? nrm[a] : Vector3.forward);
                            ouv.Add(uv.Length == n ? uv[a] : Vector2.zero);
                        }
                        ot.Add(na);
                    }
                }

            var mesh = new Mesh { name = "Act7_BreakerLabels" };
            mesh.SetVertices(ov); mesh.SetNormals(on); mesh.SetUVs(0, ouv); mesh.SetTriangles(ot, 0);
            mesh.RecalculateTangents(); mesh.RecalculateBounds();

            var old = AssetDatabase.LoadAssetAtPath<Mesh>(AssetPath);
            if (old != null) { EditorUtility.CopySerialized(mesh, old); EditorUtility.SetDirty(old); mesh = old; }
            else AssetDatabase.CreateAsset(mesh, AssetPath);
            AssetDatabase.SaveAssets();
            log?.AppendLine($"[Act7BreakerLabels] {kept}/{comp.Count} partes do quadro original mantidas (texto, placa, conduítes, aros), {ot.Count / 3} tri");
            return mesh;
        }

        /// <summary>Espaço local do quadro: x largura, y altura (0 = base da caixa), z para fora da parede.</summary>
        private static bool Keep(Bounds b)
        {
            Vector3 c = b.center, s = b.size;
            if (c.y >= 0.785f) return true;                                                  // placa QUADRO GERAL, conduítes, abraçadeiras
            if (c.y < 0f) return true;                                                       // conduíte de baixo
            if (c.y >= 0.14f && c.y <= 0.21f && c.z >= 0.140f && c.z <= 0.175f && s.y <= 0.07f) return true;   // etiquetas + letras
            if (c.y >= 0.60f && c.y <= 0.67f && c.z >= 0.07f && c.z <= 0.11f && s.x <= 0.07f) return true;     // aros dos LEDs
            return false;
        }
    }
}
