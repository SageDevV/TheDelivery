#if UNITY_EDITOR
using System.Collections.Generic; using System.Linq; using UnityEditor; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using TheDelivery.FX;
namespace TheDelivery.EditorTools
{
    /// <summary>O olho da testa da criatura e os efeitos da telecinese (NightmareRitual.Psi). Modelo: Blender/stalker_eye.py. Nenhum crédito gasto.</summary>
    public static partial class NightmareWakeSetup
    {
        /// <summary>O globo: esfera de raio 1 com +Z para a frente e a córnea saltada; mais malha na frente, onde a luz corre.</summary>
        static Mesh Eyeball()
        {
            const int A = 96, B = 72; const float limb = .53f; Vector3 At(float th, float ph) { float r = 1f + (th < limb ? .055f * Mathf.Pow(Mathf.Cos(th / limb * Mathf.PI * .5f), 2f) : 0f); return new Vector3(Mathf.Sin(th) * Mathf.Cos(ph), Mathf.Sin(th) * Mathf.Sin(ph), Mathf.Cos(th)) * r; }
            var v = new List<Vector3>(); var n = new List<Vector3>(); var t = new List<int>(); for (int j = 0; j <= B; j++) for (int i = 0; i <= A; i++) { float th = Mathf.Max(.0005f, Mathf.Pow(j / (float)B, 1.35f) * Mathf.PI * .999f), ph = i / (float)A * Mathf.PI * 2f; v.Add(At(th, ph)); var a = At(th + .002f, ph) - At(th - .002f, ph); var b = At(th, ph + .01f) - At(th, ph - .01f); var c = Vector3.Cross(a, b).normalized; if (Vector3.Dot(c, v[^1]) < 0) c = -c; n.Add(j == 0 ? Vector3.forward : c); }
            for (int j = 0; j < B; j++) for (int i = 0; i < A; i++) { int k = j * (A + 1) + i; foreach (var (p, q, r) in new[] { (k, k + 1, k + A + 1), (k + 1, k + A + 2, k + A + 1) }) { if (Vector3.Dot(Vector3.Cross(v[q] - v[p], v[r] - v[p]), v[p]) >= 0f) t.AddRange(new[] { p, q, r }); else t.AddRange(new[] { p, r, q }); } }
            var m = new Mesh { name = "RitualEyeball" }; m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds(); string f = Dir + "RitualEyeball.asset"; AssetDatabase.DeleteAsset(f); AssetDatabase.CreateAsset(m, f); return m;
        }
        static Mesh GlassBit()
        {
            var p = new[] { new Vector3(-.5f, -.32f, 0), new Vector3(.38f, -.5f, .04f), new Vector3(.5f, .16f, -.03f), new Vector3(-.08f, .5f, .05f) }; var m = new Mesh { name = "RitualGlass" }; m.vertices = p.Concat(p.Select(x => x + Vector3.forward * .05f)).ToArray(); m.uv = m.vertices.Select(x => (Vector2)x + Vector2.one * .5f).ToArray(); m.triangles = new[] { 0, 2, 1, 0, 3, 2, 4, 5, 6, 4, 6, 7, 0, 1, 5, 0, 5, 4, 1, 2, 6, 1, 6, 5, 2, 3, 7, 2, 7, 6, 3, 0, 4, 3, 4, 7 }; m.RecalculateNormals(); m.RecalculateTangents(); m.RecalculateBounds(); string f = Dir + "RitualGlass.asset"; AssetDatabase.DeleteAsset(f); AssetDatabase.CreateAsset(m, f); return m;
        }
        static void Psi(NightmareRitual rit)
        {
            var t = rit.transform; var cr = t.Find("RitualStalker"); var sk = cr.GetComponentInChildren<SkinnedMeshRenderer>(true);
            // a carne da beira das pálpebras: segunda parte da malha
            var flesh = Skin("RitualEyelid", null, new Color(.17f, .020f, .017f), .90f, m => { m.SetTexture("_BumpMap", NightmareRealismSetup.THd("NhSkin_Normal", 1024, true, true)); m.SetTextureScale("_BumpMap", new Vector2(1.6f, .8f)); m.SetFloat("_BumpScale", .5f); m.EnableKeyword("_NORMALMAP"); }); { var ms = sk.sharedMaterials; if (ms.Length != 2) log.AppendLine($"ERRO olho: a malha tem {ms.Length} partes, esperava pele e beira"); else { ms[1] = flesh; sk.sharedMaterials = ms; } }
            Transform c = Bone(cr, "Eye"), f = Bone(cr, "EyeFront"), u = Bone(cr, "EyeTop"); var ball = G("Globo", c); ball.gameObject.AddComponent<MeshFilter>().sharedMesh = Eyeball(); var br = ball.gameObject.AddComponent<MeshRenderer>(); br.sharedMaterial = Keep(new Material(Shader.Find("TheDelivery/RitualEye")), Dir + "RitualEye.mat"); br.shadowCastingMode = ShadowCastingMode.Off; br.receiveShadows = true; br.enabled = false; br.renderingLayerMask = 1u; sk.renderingLayerMask |= 2u;
            float R = Vector3.Distance(c.position, f.position); ball.position = c.position; ball.rotation = Quaternion.LookRotation(f.position - c.position, u.position - c.position); { var ls = c.lossyScale; ball.localScale = new Vector3(R / ls.x, R / ls.y, R / ls.z); } var glow = Lamp(c, "LuzDoOlho", LightType.Point, new Color(1f, .15f, .08f), 2.0f, 1.7f); glow.enabled = false; glow.GetUniversalAdditionalLightData().renderingLayers = 2u;   // a luz é do rosto, não do globo: nele ela estouraria
            var eye = cr.gameObject.AddComponent<StalkerEye>(); Set(eye, (one, many, so) => { one("skin", sk); one("centre", c); one("front", f); one("top", u); one("ball", br); one("glow", glow); }); log.AppendLine($"olho: globo de {R * 200f:F1} cm, formas {string.Join(", ", Enumerable.Range(0, sk.sharedMesh.blendShapeCount).Select(sk.sharedMesh.GetBlendShapeName))}, malha com {sk.sharedMesh.vertexCount} vértices, altura {sk.sharedMesh.bounds.size.y:F2}");

            MeshRenderer Free(string n, string sh) { var r = G(n, t).gameObject.AddComponent<MeshRenderer>(); r.gameObject.AddComponent<MeshFilter>(); r.sharedMaterial = Keep(new Material(Shader.Find("TheDelivery/" + sh)), Dir + "Ritual" + n + ".mat"); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.enabled = false; return r; }
            var filings = Free("Limalha", "PsiFiling"); var arcs = Free("Arcos", "PsiArc"); var spark = Lamp(t, "Descarga", LightType.Point, new Color(.70f, .85f, 1f), 5.5f, 4.6f); spark.enabled = false; var fx = G("Descargas", t);
            var sparks = Fx(fx, "Faiscas", Vector3.zero, FindMat("NmElSpark"), p => { Main(p, 1f, new(.3f, .8f), new(1f, 3f), new(.008f, .016f), 1f, new Color(.80f, .90f, 1f)); var e = p.emission; e.enabled = false; var m = p.main; m.maxParticles = 900; var r = p.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = .030f; r.lengthScale = 1.3f; }, false);
            var gm = Skin("RitualGlassBit", null, new Color(.30f, .36f, .37f), .96f, m => { m.SetFloat("_Metallic", .55f); }); var glass = Fx(fx, "Vidro", Vector3.zero, gm, p => { Main(p, 1f, new(3f, 3f), new(1f, 3f), new(.02f, .07f), 1f, Color.white); var e = p.emission; e.enabled = false; var m = p.main; m.startRotation3D = true; var ro = p.rotationOverLifetime; ro.enabled = false; var r = p.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Mesh; r.mesh = GlassBit(); r.SetActiveVertexStreams(new List<ParticleSystemVertexStream> { ParticleSystemVertexStream.Position, ParticleSystemVertexStream.Normal, ParticleSystemVertexStream.Tangent, ParticleSystemVertexStream.Color, ParticleSystemVertexStream.UV }); }, false);
            var chip = Concrete("RitualChip"); chip.enableInstancing = true; EditorUtility.SetDirty(chip);
            Set(rit, (one, many, so) => { one("eye", eye); one("filings", filings); one("arcs", arcs); one("spark", spark); one("sparks", sparks); one("glass", glass); many("shards", new[] { "Chip_A", "Chip_B", "Chip_C" }.Select(n => (Object)Part("RitualRubble", n))); one("shardMat", chip); many("zaps", Enumerable.Range(1, 4).Select(i => (Object)Clip($"Nightmare_StaticZap_{i:00}", $"FlickerBuzz_{i:00}")).Where(x => x)); one("lidTear", Clip("Nightmare_EyeOpen", "Nightmare_CocoonTape_01")); one("lidLock", Clip("Nightmare_EyeLock", "Nightmare_CocoonPulse_01")); });
            var sz = Part("RitualRubble", "Chip_A").bounds.size; log.AppendLine($"caco solto: {sz * 100f:F0} cm");
        }
    }
}
#endif
