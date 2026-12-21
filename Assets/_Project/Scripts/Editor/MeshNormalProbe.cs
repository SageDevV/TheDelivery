using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>2026-12-19: sonda só de leitura — confere malha/UV/material das peças _Fit (Temp/MeshNormalProbe.pending com
    /// nomes, um por linha) e, na cena Finale (aberta em modo aditivo e fechada sem salvar), o material e as luzes perto delas.</summary>
    [InitializeOnLoad]
    public static class MeshNormalProbe
    {
        static MeshNormalProbe() { EditorApplication.update += Tick; }

        private static void Tick()
        {
            const string p = "Temp/MeshNormalProbe.pending";
            if (!File.Exists(p)) return;
            var names = File.ReadAllLines(p); File.Delete(p);
            var sb = new StringBuilder();
            var fin = EditorSceneManager.OpenScene("Assets/Scenes/Finale.unity", OpenSceneMode.Additive);
            foreach (var raw in names)
            {
                string n = raw.Trim(); if (n.Length == 0) continue;
                var m = AssetDatabase.LoadAssetAtPath<Mesh>($"Assets/_Project/Models/Act7/Meshy/{n}/{n}_Fit.asset");
                if (m == null) { sb.AppendLine(n + ": sem mesh"); continue; }
                var uv = m.uv; Vector2 mn = new Vector2(9, 9), mx = new Vector2(-9, -9);
                foreach (var u in uv) { mn = Vector2.Min(mn, u); mx = Vector2.Max(mx, u); }
                sb.AppendLine($"{n}: verts {m.vertexCount} uv {uv.Length} min {mn} max {mx}");
                var mat = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Models/Act7/Meshy/{n}/{n}_Mat.mat");
                if (mat != null)
                {
                    var bt = mat.GetTexture("_BaseMap");
                    sb.AppendLine($"  mat asset: basemap {(bt ? bt.name + " " + bt.width + "x" + bt.height : "NULO")} cor {mat.GetColor("_BaseColor")} kw {string.Join(",", mat.shaderKeywords)}");
                }
                foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                {
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null || !mf.sharedMesh.name.StartsWith(n)) continue;
                    var sm = mr.sharedMaterial;
                    var bt = sm ? sm.GetTexture("_BaseMap") : null;
                    sb.AppendLine($"  cena: {mr.name} mesh {mf.sharedMesh.name} ({AssetDatabase.GetAssetPath(mf.sharedMesh)}) uv {mf.sharedMesh.uv.Length} mat {(sm ? sm.name : "-")} ({AssetDatabase.GetAssetPath(sm)}) basemap {(bt ? bt.name : "NULO")} mats {mr.sharedMaterials.Length} pos {mr.transform.position}");
                }
            }
            EditorSceneManager.CloseScene(fin, true);
            File.WriteAllText("Temp/MeshNormalProbe.txt", sb.ToString());
        }
    }
}
