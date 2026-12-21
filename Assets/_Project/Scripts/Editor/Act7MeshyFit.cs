using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-12: encaixa as peças refeitas na Meshy (Models/Act7/Meshy/&lt;Nome&gt;/&lt;Nome&gt;.fbx + texturas limpas no
    /// Blender) na caixa da peça original do kit: escolhe o giro (0/90/180/270, ou yaw.txt), estica por eixo até o
    /// tamanho exato e centraliza no mesmo lugar — o jogo coloca a peça nova onde a antiga estava sem mexer em nada.
    /// Gera &lt;Nome&gt;_Fit.asset + &lt;Nome&gt;_Mat.mat (URP Lit). Marcador Temp/Act7MeshyFit.pending → Temp/Act7MeshyFit.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7MeshyFit
    {
        private const string Marker = "Temp/Act7MeshyFit.pending";

        static Act7MeshyFit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7MeshyFit.txt", log.ToString());
        }

        private static Bounds? ReadBox(string path)
        {
            if (!File.Exists(path)) return null;
            var v = File.ReadAllText(path).Trim().Split(new[] { ' ', '\t', '\n', '\r' }, System.StringSplitOptions.RemoveEmptyEntries)
                .Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
            if (v.Length < 6) return null;
            var b = new Bounds(); b.SetMinMax(new Vector3(v[0], v[1], v[2]), new Vector3(v[3], v[4], v[5]));
            return b;
        }

        public static void Run(StringBuilder log)
        {
            string root = Act7BakedKit.MeshyDir;
            if (!Directory.Exists(root)) { log.AppendLine("sem pasta Meshy"); return; }
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);   // fbx/texturas regravados pelo Blender
            Act7BakedKit.LoadAll(null);
            foreach (var d in Directory.GetDirectories(root))
            {
                string name = Path.GetFileName(d);
                string dir = $"{root}/{name}";
                var orig = name == "Revolver38Frame" ? RevolverFrame() : Act7BakedKit.GetOriginalMesh(name);
                // 2026-12-17: box.txt ("x0 y0 z0 x1 y1 z1", espaço local da peça) define a caixa-alvo — serve para peças
                // novas sem original no kit (gabinete/disjuntor do quadro) e para encaixar só o corpo (porta aberta fora)
                Bounds? boxTarget = ReadBox($"{dir}/box.txt");
                if (orig == null && boxTarget == null) { log.AppendLine($"{name}: sem peça original no kit"); continue; }
                string fbx = $"{dir}/{name}.fbx";
                if (!File.Exists(fbx)) { log.AppendLine($"{name}: sem fbx"); continue; }
                // peça recém-copiada: importa já (a pasta pode ter chegado depois do último refresh)
                if (AssetImporter.GetAtPath(fbx) == null)
                {
                    foreach (var f in Directory.GetFiles(dir).Where(f => !f.EndsWith(".meta")))
                        AssetDatabase.ImportAsset(f.Replace('\\', '/'), ImportAssetOptions.ForceSynchronousImport);
                }
                if (AssetImporter.GetAtPath(fbx) is ModelImporter mi)
                {
                    bool dirty = false;
                    if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                    if (!mi.isReadable) { mi.isReadable = true; dirty = true; }
                    if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                    if (dirty) mi.SaveAndReimport();
                }
                Tex($"{dir}/{name}_Base.png", srgb: true, normal: false);
                Tex($"{dir}/{name}_Normal.png", srgb: false, normal: true);
                Tex($"{dir}/{name}_MetallicSmoothness.png", srgb: false, normal: false);

                // malha da Meshy no espaço da raiz do fbx
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(fbx);
                if (prefab == null) { log.AppendLine($"{name}: fbx não importou"); continue; }
                var verts = new List<Vector3>(); var norms = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();
                foreach (var mf in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    var m = mf.sharedMesh; if (m == null) continue;
                    Matrix4x4 M = prefab.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
                    int b0 = verts.Count;
                    var v = m.vertices; var nn = m.normals; var uv = m.uv;
                    for (int i = 0; i < v.Length; i++)
                    {
                        verts.Add(M.MultiplyPoint3x4(v[i]));
                        norms.Add(nn.Length == v.Length ? M.inverse.transpose.MultiplyVector(nn[i]).normalized : Vector3.up);
                        uvs.Add(uv.Length == v.Length ? uv[i] : Vector2.zero);
                    }
                    foreach (var t in m.triangles) tris.Add(t + b0);
                }
                if (verts.Count == 0) { log.AppendLine($"{name}: fbx sem malha"); continue; }

                // giro: yaw.txt manda; senão o que melhor casa a pegada (x,z) com a original
                Bounds ob = boxTarget ?? orig.bounds;
                float yaw = 0f;
                string yawFile = $"{dir}/yaw.txt";
                if (File.Exists(yawFile)) float.TryParse(File.ReadAllText(yawFile).Trim(), System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out yaw);
                else
                {
                    float best = float.MaxValue;
                    foreach (float y in new[] { 0f, 90f })
                    {
                        var bb = BoundsOf(verts, Quaternion.Euler(0f, y, 0f));
                        float sc = Mathf.Abs(Mathf.Log(Mathf.Max(1e-4f, bb.size.x) / Mathf.Max(1e-4f, ob.size.x) / (Mathf.Max(1e-4f, bb.size.z) / Mathf.Max(1e-4f, ob.size.z))));
                        if (sc < best - 0.05f) { best = sc; yaw = y; }
                    }
                }
                var rot = Quaternion.Euler(0f, yaw, 0f);
                string rotFile = $"{dir}/rot.txt";
                if (File.Exists(rotFile))
                {
                    var e = File.ReadAllText(rotFile).Trim().Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                    rot = Quaternion.Euler(e[0], e[1], e[2]);
                }
                else if (name == "Revolver38Frame") rot = BestAxisRotation(verts, ob.size);
                var nb = BoundsOf(verts, rot);
                Vector3 k = new Vector3(ob.size.x / Mathf.Max(1e-4f, nb.size.x), ob.size.y / Mathf.Max(1e-4f, nb.size.y), ob.size.z / Mathf.Max(1e-4f, nb.size.z));
                // 2026-12-18: uniform.txt = mantém a proporção da Meshy (escala pela altura, centrada na pegada original)
                if (File.Exists($"{dir}/uniform.txt")) k = Vector3.one * k.y;
                Vector3 kInvT = new Vector3(1f / k.x, 1f / k.y, 1f / k.z);
                var outV = new Vector3[verts.Count]; var outN = new Vector3[verts.Count];
                for (int i = 0; i < verts.Count; i++)
                {
                    Vector3 p = rot * verts[i] - nb.center;
                    outV[i] = Vector3.Scale(p, k) + ob.center;
                    outN[i] = Vector3.Scale(rot * norms[i], kInvT).normalized;
                }
                var mesh = new Mesh { name = name, indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                mesh.vertices = outV; mesh.normals = outN; mesh.uv = uvs.ToArray(); mesh.triangles = tris.ToArray();
                mesh.RecalculateTangents(); mesh.RecalculateBounds();
                mesh.RecalculateUVDistributionMetrics();   // 2026-12-19: sem isto o mipmap streaming escolhe o mip errado (Act7RenderBudget)
                string fitPath = $"{dir}/{name}_Fit.asset";
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(fitPath);
                if (old != null) { EditorUtility.CopySerialized(mesh, old); EditorUtility.SetDirty(old); }
                else AssetDatabase.CreateAsset(mesh, fitPath);

                string matPath = $"{dir}/{name}_Mat.mat";
                var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
                if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, matPath); }
                mat.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_Base.png"));
                mat.SetColor("_BaseColor", Color.white);
                var nrm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_Normal.png");
                if (nrm != null) { mat.SetTexture("_BumpMap", nrm); mat.SetFloat("_BumpScale", 1f); mat.EnableKeyword("_NORMALMAP"); }
                var ms = AssetDatabase.LoadAssetAtPath<Texture2D>($"{dir}/{name}_MetallicSmoothness.png");
                if (ms != null) { mat.SetTexture("_MetallicGlossMap", ms); mat.SetFloat("_Smoothness", 1f); mat.EnableKeyword("_METALLICSPECGLOSSMAP"); }
                if (File.Exists($"{dir}/doublesided.txt")) mat.SetFloat("_Cull", 0f);
                // 2026-12-17: partes que brilham (ex.: vidro aceso da janela da moradora) — máscara feita no Blender
                string emPath = $"{dir}/{name}_Emission.png";
                if (File.Exists(emPath))
                {
                    Tex(emPath, srgb: true, normal: false);
                    mat.SetTexture("_EmissionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(emPath));
                    // 2026-12-19: emissioncolor.txt ("r g b", HDR) — máscara já colorida (lentes azul/vermelha da viatura)
                    Color emc = new Color(1.0f, 0.68f, 0.32f) * 0.9f;
                    string ecFile = $"{dir}/emissioncolor.txt";
                    if (File.Exists(ecFile))
                    {
                        var c = File.ReadAllText(ecFile).Trim().Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray();
                        emc = new Color(c[0], c[1], c[2]);
                    }
                    mat.SetColor("_EmissionColor", emc);
                    mat.EnableKeyword("_EMISSION");
                    mat.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
                EditorUtility.SetDirty(mat);
                log.AppendLine($"{name}: giro {yaw}°, escala ({k.x:0.00}, {k.y:0.00}, {k.z:0.00}), {tris.Count / 3} tri (original {(orig != null ? orig.triangles.Length / 3 : 0)})"
                    + (boxTarget != null ? $", caixa {mesh.bounds.min.ToString("F3")}..{mesh.bounds.max.ToString("F3")}, x médio da frente {outV.Where(q => q.z > mesh.bounds.max.z - 0.15f * mesh.bounds.size.z).Average(q => q.x):0.000}" : ""));
            }
            AssetDatabase.SaveAssets();
        }

        public const string Revolver38Fbx = "Assets/_Project/Models/Act7/Act7Revolver38.fbx";
        public static Mesh RevolverFrame() => AssetDatabase.LoadAllAssetsAtPath(Revolver38Fbx).OfType<Mesh>().FirstOrDefault(m => m.name == "Frame");

        /// <summary>Entre as 24 rotações de 90°, a que melhor casa as três medidas com a original.</summary>
        private static Quaternion BestAxisRotation(List<Vector3> v, Vector3 target)
        {
            Quaternion best = Quaternion.identity; float bs = float.MaxValue;
            foreach (float x in new[] { 0f, 90f, 180f, 270f })
            foreach (float y in new[] { 0f, 90f, 180f, 270f })
            foreach (float z in new[] { 0f, 90f })
            {
                var q = Quaternion.Euler(x, y, z);
                var b = BoundsOf(v, q);
                float s = 0f;
                for (int i = 0; i < 3; i++) s += Mathf.Abs(Mathf.Log(Mathf.Max(1e-4f, b.size[i]) / Mathf.Max(1e-4f, target[i])));
                if (s < bs - 1e-3f) { bs = s; best = q; }
            }
            return best;
        }

        private static Bounds BoundsOf(List<Vector3> v, Quaternion r)
        {
            var b = new Bounds(r * v[0], Vector3.zero);
            for (int i = 1; i < v.Count; i++) b.Encapsulate(r * v[i]);
            return b;
        }

        private static void Tex(string path, bool srgb, bool normal)
        {
            if (!(AssetImporter.GetAtPath(path) is TextureImporter ti)) { AssetDatabase.ImportAsset(path); ti = AssetImporter.GetAtPath(path) as TextureImporter; if (ti == null) return; }
            bool dirty = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; dirty = true; }
            if (ti.sRGBTexture != srgb) { ti.sRGBTexture = srgb; dirty = true; }
            // 2026-12-19: só limita (nunca sobe). Metal/brilho até 1024 — ver Act7RenderBudget (memória da placa no Ato 7)
            int cap = (!srgb && !normal) ? 1024 : 2048;
            if (ti.maxTextureSize > cap) { ti.maxTextureSize = cap; dirty = true; }
            if (ti.mipmapEnabled && !ti.streamingMipmaps) { ti.streamingMipmaps = true; dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
    }
}
