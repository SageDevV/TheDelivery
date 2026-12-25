using System.Collections.Generic; using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo em alta definição: troca, NO LUGAR, as malhas antigas (portas, impressos, relógio, quadros, extintor, garras, rachaduras, pedaços, tijolos, luz de emergência)
    /// pelas de NightmareHD.fbx (Blender/build_nightmare_hd.py) e subdivide a criatura e a Clear só nesta cena. Sempre o ÚLTIMO instalador do Nightmare; pode rodar de novo.
    /// Temp/NightmareHDSetup.pending → .txt
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareHDSetup
    {
        const string Marker = "Temp/NightmareHDSetup.pending", ScenePath = "Assets/Scenes/Nightmare.unity", Dir = "Assets/_Project/Models/Nightmare/", Fbx = Dir + "NightmareHD.fbx", Mats = Dir + "NightmareHD_materials/", Meshes = "Assets/_Project/Models/Generated/Nightmare/";
        static StringBuilder log;
        static NightmareHDSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker); Menu(); File.WriteAllText("Temp/NightmareHDSetup.txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Nightmare - Alta definição (malhas e texturas)")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        /// <summary>Impressos e estragos: textura própria 0..1. normalTile = fibra do papel (repetições); clip = recorte pelo alfa.</summary>
        static readonly Dictionary<string, (string tex, float smooth, bool clip)> Cards = new Dictionary<string, (string, float, bool)>
        {
            ["NmPoster"] = ("NhPoster", 0.12f, false), ["NmNotes"] = ("NhNotes", 0.10f, false), ["NmSheet"] = ("NhSheet", 0.12f, false), ["NmPhotoA"] = ("NhPhotoA", 0.62f, false), ["NmPhotoB"] = ("NhPhotoB", 0.62f, false), ["NmPhotoC"] = ("NhPhotoC", 0.62f, false),
            ["NmClock"] = ("NhClock", 0.45f, false), ["NmLabel"] = ("NhLabel", 0.42f, false), ["NmClaw"] = ("NhClaw", 0.06f, true), ["NmCrack"] = ("NhCrack", 0.06f, true),
        };
        static readonly Dictionary<string, (Color c, float s)> Flat = new Dictionary<string, (Color, float)> { ["NmPaper"] = (new Color(0.80f, 0.77f, 0.69f), 0.1f), ["NmTape"] = (new Color(0.62f, 0.54f, 0.36f), 0.55f), ["NmLens"] = (new Color(0.02f, 0.022f, 0.03f), 0.95f), ["NmInk"] = (new Color(0.012f, 0.012f, 0.014f), 0.3f), ["NmGreen"] = (new Color(0.12f, 0.42f, 0.14f), 0.4f) };
        static Material Mat(string n)
        {
            if (n == "NmExitLamp") return null;                      // mantém o do labirinto (acende e apaga com ele)
            if (!Cards.TryGetValue(n, out var k) && !Flat.ContainsKey(n)) return NightmareRealismSetup.Mat(n);
            var m = CafePhotorealSetup.Create(Mats + n + ".mat", Shader.Find("Universal Render Pipeline/Lit")); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); m.SetFloat("_Metallic", 0f);
            if (k.tex != null)
            {
                m.SetColor("_BaseColor", Color.white); m.SetFloat("_Smoothness", k.smooth); var c = NightmareRealismSetup.THd(k.tex + "_BaseColor", 2048, false, false); m.SetTexture("_BaseMap", c); m.SetTexture("_MainTex", c);
                if (k.clip) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.45f); m.EnableKeyword("_ALPHATEST_ON"); m.SetOverrideTag("RenderType", "TransparentCutout"); m.renderQueue = (int)RenderQueue.AlphaTest; m.SetTexture("_BumpMap", NightmareRealismSetup.THd(k.tex + "_Normal", 1024, true, true)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 1f); }
                else { m.SetTexture("_DetailNormalMap", NightmareRealismSetup.THd("NhPaper_Normal", 1024, true, true)); m.SetTexture("_BumpMap", NightmareRealismSetup.THd("NhPaper_Normal", 1024, true, true)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", k.smooth > 0.4f ? 0.15f : 0.6f); m.SetTexture("_DetailNormalMap", null); }
            }
            else { var f = Flat[n]; m.SetColor("_BaseColor", f.c); m.SetFloat("_Smoothness", f.s); if (n != "NmLens" && n != "NmInk") { m.SetTexture("_BumpMap", NightmareRealismSetup.THd("NhPaper_Normal", 1024, true, true)); m.EnableKeyword("_NORMALMAP"); m.SetFloat("_BumpScale", 0.6f); m.SetTextureScale("_BaseMap", Vector2.one * 3f); } }
            EditorUtility.SetDirty(m); return m;
        }

        static void Run()
        {
            AssetDatabase.Refresh(); Directory.CreateDirectory(Mats); Directory.CreateDirectory(Meshes);
            var a = (ModelImporter)AssetImporter.GetAtPath(Dir + "NightmareArch.fbx"); var b = (ModelImporter)AssetImporter.GetAtPath(Fbx);
            if (!b.generateMeshLods) { b.globalScale = a.globalScale; b.useFileScale = a.useFileScale; b.useFileUnits = a.useFileUnits; b.bakeAxisConversion = a.bakeAxisConversion; b.importNormals = ModelImporterNormals.Import; b.importTangents = ModelImporterTangents.CalculateMikk; b.materialImportMode = ModelImporterMaterialImportMode.ImportStandard; b.importAnimation = b.importCameras = b.importLights = false; b.generateMeshLods = true; b.SaveAndReimport(); }
            var hd = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx).GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.name); var mats = hd.Values.SelectMany(r => r.sharedMaterials).Select(m => m.name).Distinct().ToDictionary(n => n, Mat); foreach (var n in new[] { "NmEnamel", "NmBlack", "NmSteel", "NmRed", "NmCopper", "NmRubble", "NmRust", "NmTube", "NmPipe", "NmBrick", "NmConcrete", "NmPlaster", "NmPlasterPeel", "NmPetrol", "NmPetrolPeel", "NmFloor", "NmFloorDirty", "Nm_painted_wooden_bench", "Nm_painted_wooden_cabinet_02", "Nm_painted_wooden_chair_02" }) NightmareRealismSetup.Mat(n); AssetDatabase.SaveAssets();
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }

            var arch = AssetDatabase.LoadAssetAtPath<GameObject>(Dir + "NightmareArch.fbx").GetComponentsInChildren<MeshRenderer>(true).ToDictionary(r => r.GetComponent<MeshFilter>().sharedMesh, r => r.sharedMaterials.Select(x => x.name).ToArray()); int reord = 0;
            var old = new HashSet<string> { "Doors.fbx", "Hall.fbx", "Decay.fbx", "Decor.fbx" }; var done = new Dictionary<string, int>(); var far = new List<(MeshFilter, MeshRenderer, MeshRenderer)>(); var sizes = new Dictionary<string, string>();
            foreach (var mf in sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshFilter>(true)))
            {
                var m = mf.sharedMesh; if (!m || !mf.TryGetComponent<MeshRenderer>(out var r)) continue; if (mf.name == "Low") continue; string file = Path.GetFileName(AssetDatabase.GetAssetPath(m)), key = null;
                if (arch.TryGetValue(m, out var names)) { var cur = r.sharedMaterials; if (!cur.Select(x => x ? x.name : "").SequenceEqual(names)) { r.sharedMaterials = names.Select(x => cur.FirstOrDefault(c => c && c.name == x) ?? NightmareRealismSetup.Mat(x)).ToArray(); PrefabUtility.RecordPrefabInstancePropertyModifications(r); EditorUtility.SetDirty(r); reord++; } continue; }   // a ordem dos materiais muda quando a malha é regerada
                if (old.Contains(file) && hd.ContainsKey(m.name)) key = m.name; else if (mf.name == "Bit" && m.name == "Cube") key = "NhBit"; else if (m.name.StartsWith("NZ_") && m.name.EndsWith("_Lampiao")) key = "NhLampiao"; else if (file == "NightmareHD.fbx" && hd.ContainsKey(m.name)) { key = m.name; }
                if (key == null) { if (old.Contains(file)) { done.TryGetValue("SEM HD " + m.name, out var z); done["SEM HD " + m.name] = z + 1; } continue; }
                var src = hd[key]; var nm = src.GetComponent<MeshFilter>().sharedMesh;
                if (key == "NhLampiao" && m.name != nm.name) { var c = m.bounds.center; mf.transform.localPosition += mf.transform.localRotation * c; mf.transform.localRotation *= Quaternion.Euler(0, 180f, 0); }
                if (key != "NhBit") { if (!sizes.ContainsKey(key) && m != nm) sizes[key] = $"{m.bounds.min:F2}..{m.bounds.max:F2} → {nm.bounds.min:F2}..{nm.bounds.max:F2}"; var glow = key == "NhLampiao" ? r.sharedMaterials.First(x => x && x.name == "NmExitLamp") : null; r.sharedMaterials = src.sharedMaterials.Select(x => mats[x.name] ? mats[x.name] : glow).ToArray(); }
                mf.sharedMesh = nm; if (new[] { "MissingPoster", "StickyNotes", "PaperSheet", "WallCrack", "ClawMarks" }.Any(k => key.StartsWith(k))) r.shadowCastingMode = ShadowCastingMode.Off; if (hd.TryGetValue(key + "_Low", out var low)) far.Add((mf, r, low)); EditorUtility.SetDirty(mf); EditorUtility.SetDirty(r); PrefabUtility.RecordPrefabInstancePropertyModifications(mf); PrefabUtility.RecordPrefabInstancePropertyModifications(r); done.TryGetValue(key, out var q); done[key] = q + 1;
            }
            foreach (var (mf, r, low) in far)                         // longe (~7 m, já na névoa): a versão leve
            {
                var t = mf.transform.Find("Low"); if (!t) { t = new GameObject("Low").transform; t.SetParent(mf.transform, false); } t.gameObject.layer = mf.gameObject.layer; if (!t.TryGetComponent<MeshFilter>(out var f2)) f2 = t.gameObject.AddComponent<MeshFilter>(); if (!t.TryGetComponent<MeshRenderer>(out var r2)) r2 = t.gameObject.AddComponent<MeshRenderer>();
                f2.sharedMesh = low.GetComponent<MeshFilter>().sharedMesh; r2.sharedMaterials = low.sharedMaterials.Select(x => mats[x.name]).ToArray(); r2.shadowCastingMode = mf.name.StartsWith("Frame") ? ShadowCastingMode.Off : r.shadowCastingMode; r2.renderingLayerMask = r.renderingLayerMask; r2.receiveShadows = r.receiveShadows; r2.enabled = r.enabled;
                if (!mf.TryGetComponent<LODGroup>(out var g)) g = mf.gameObject.AddComponent<LODGroup>(); g.SetLODs(new[] { new LOD(0.72f, new Renderer[] { r }), new LOD(0.0001f, new Renderer[] { r2 }) }); g.RecalculateBounds(); EditorUtility.SetDirty(g);
            }
            foreach (var d in done.OrderBy(x => x.Key)) log.AppendLine($"{d.Key} x{d.Value}  {(sizes.TryGetValue(d.Key, out var s) ? s : "")}");
            log.AppendLine($"materiais reordenados em {reord} peças do NightmareArch"); Actors(sc); AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine("cena salva");
        }

        // ---------------------------------------------------------------- personagens
        static void Actors(UnityEngine.SceneManagement.Scene sc)
        {
            foreach (var r in sc.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<SkinnedMeshRenderer>(true)))
            {
                var m = r.sharedMesh; if (!m) continue; string path = AssetDatabase.GetAssetPath(m); if (m.name.StartsWith("NhSkin_")) { log.AppendLine($"{r.transform.parent.name}: já subdividido"); }
                else { log.AppendLine($"{m.name}: {m.vertexCount} vértices, {m.blendShapeCount} blend shapes"); if (m.triangles.Length > 200000) { log.AppendLine($"{m.name} em {path}: pulado"); continue; } string save = Meshes + "NhSkin_" + Path.GetFileNameWithoutExtension(path) + ".asset"; var s = Subdivide(m, save); r.sharedMesh = s; log.AppendLine($"{r.transform.parent.name}: {m.triangles.Length / 3} → {s.triangles.Length / 3} tri ({Path.GetFileName(path)})"); }
                var ms = r.sharedMaterials; for (int i = 0; i < ms.Length; i++) if (ms[i] && !ms[i].name.StartsWith("Nh")) ms[i] = Skin(ms[i]); r.sharedMaterials = ms; PrefabUtility.RecordPrefabInstancePropertyModifications(r); EditorUtility.SetDirty(r);
            }
        }
        /// <summary>Cópia do material só para esta cena, com microrrelevo (poros na criatura, trama discreta na Clear).</summary>
        internal static Material Skin(Material src)
        {
            if (!src.HasProperty("_DetailNormalMap") || src.renderQueue >= 3000) return src; string p = Mats + "Nh" + src.name + ".mat"; var m = AssetDatabase.LoadAssetAtPath<Material>(p); if (!m) { m = new Material(src); AssetDatabase.CreateAsset(m, p); }
            m.shader = src.shader; m.CopyPropertiesFromMaterial(src); m.shaderKeywords = src.shaderKeywords; m.name = "Nh" + src.name; bool beast = src.name.Contains("Stalker");
            m.SetTexture("_DetailNormalMap", NightmareRealismSetup.THd("NhSkin_Normal", 1024, true, true)); m.SetFloat("_DetailNormalMapScale", beast ? 0.9f : 0.3f); if (!m.GetTexture("_DetailAlbedoMap")) { m.SetTextureScale("_DetailAlbedoMap", Vector2.one * (beast ? 26f : 15f)); m.SetFloat("_DetailAlbedoMapScale", 1f); } m.EnableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(m); return m;
        }
        static Vector3[] swollen, swollenN, swollenT;
        /// <summary>A tangente gira junto com a normal: parada, o relevo da pele quebrava em lascas lisas onde a pálpebra dobra. Chamar depois de Bend.</summary>
        static Vector3[] Turn(int s, Vector3[] dn, List<Vector3> n, List<Vector4> t)
        {
            var r = new Vector3[dn.Length]; var T = new Vector3[dn.Length];
            for (int i = 0; i < r.Length; i++)
            {
                Vector3 bt = s == 0 ? (Vector3)t[i] : swollenT[i]; T[i] = bt; if (dn[i].sqrMagnitude < 1e-12f) continue; Vector3 N1 = s == 0 ? swollenN[i] : (swollenN[i] + dn[i]).normalized, N0 = s == 0 ? n[i] : swollenN[i]; Vector3 nt = Quaternion.FromToRotation(N0, N1) * bt; nt = Vector3.ProjectOnPlane(nt, N1);
                if (nt.sqrMagnitude < 1e-8f) nt = Vector3.Cross(N1, Mathf.Abs(N1.y) < 0.9f ? Vector3.up : Vector3.right); T[i] = nt.normalized; r[i] = T[i] - bt;
            }
            if (s == 0) swollenT = T; return r;
        }
        /// <summary>Normais da forma: a primeira (Incha) parte do repouso; as das pálpebras partem dela inchada.</summary>
        static Vector3[] Bend(List<Vector3> v, List<int[]> subs, int s, Vector3[] d, List<Vector3> n)
        {
            var p = new Vector3[v.Count]; for (int i = 0; i < p.Length; i++) p[i] = (s == 0 ? v[i] : swollen[i]) + d[i]; float q = 200000f / Mathf.Max(0.001f, new Bounds(v[0], Vector3.one).size.magnitude); var acc = new Vector3[p.Length]; var sum = new Dictionary<Vector3Int, Vector3>();
            // ×1e6: o .normalized do Unity devolve ZERO abaixo de 1e-5, e os triângulos do olho têm milímetros (a normal zerada virava lasca lisa na pele)
            foreach (var t in subs) for (int i = 0; i < t.Length; i += 3) { var f = Vector3.Cross((p[t[i + 1]] - p[t[i]]) * 1000f, (p[t[i + 2]] - p[t[i]]) * 1000f); acc[t[i]] += f; acc[t[i + 1]] += f; acc[t[i + 2]] += f; }
            Vector3Int K(int i) => Vector3Int.RoundToInt(p[i] * q); for (int i = 0; i < p.Length; i++) { sum.TryGetValue(K(i), out var o); sum[K(i)] = o + acc[i]; } var N = new Vector3[p.Length]; for (int i = 0; i < p.Length; i++) N[i] = sum[K(i)].normalized;
            var r = new Vector3[p.Length]; for (int i = 0; i < p.Length; i++) { bool on = d[i].sqrMagnitude > 1e-12f || s > 0 && (swollen[i] - v[i]).sqrMagnitude > 1e-12f; r[i] = on ? N[i] - (s == 0 ? n[i] : swollenN[i]) : Vector3.zero; } if (s == 0) { swollen = p; swollenN = N; } return r;
        }
        /// <summary>Cada triângulo vira quatro, com os pontos novos na superfície curva (Phong): arredonda silhueta, dedos e dobras. Pesos de osso interpolados.</summary>
        /// <remarks>fine: arestas menores que isto, na pele que tem formas (o olho da criatura já vem fino do Blender), não são divididas. As normais das formas saem da malha deformada.</remarks>
        internal static Mesh Subdivide(Mesh m, string save, float fine = 0f)
        {
            var v = m.vertices.ToList(); var n = m.normals.ToList(); var t = m.tangents.ToList(); var uv = m.uv.ToList(); var bw = m.boneWeights.ToList(); int c0 = v.Count;
            var sum = new Dictionary<Vector3Int, Vector3>(); Vector3Int K(Vector3 p) => Vector3Int.RoundToInt(p * (20000f / Mathf.Max(0.001f, m.bounds.size.magnitude))); for (int i = 0; i < c0; i++) { var k = K(v[i]); sum.TryGetValue(k, out var s); sum[k] = s + n[i]; } var g = new Vector3[c0]; for (int i = 0; i < c0; i++) g[i] = sum[K(v[i])].normalized;
            var mid = new Dictionary<long, int>(); var pa = new List<int>(); var pb = new List<int>(); BoneWeight Mix(BoneWeight a, BoneWeight b)
            {
                var d = new Dictionary<int, float>(); void A(int i, float w) { if (w <= 0) return; d.TryGetValue(i, out var o); d[i] = o + w; } foreach (var x in new[] { a, b }) { A(x.boneIndex0, x.weight0); A(x.boneIndex1, x.weight1); A(x.boneIndex2, x.weight2); A(x.boneIndex3, x.weight3); }
                var q = d.OrderByDescending(e => e.Value).ThenBy(e => e.Key).Take(4).ToArray(); float s = q.Sum(e => e.Value); var r = new BoneWeight(); if (q.Length > 0) { r.boneIndex0 = q[0].Key; r.weight0 = q[0].Value / s; } if (q.Length > 1) { r.boneIndex1 = q[1].Key; r.weight1 = q[1].Value / s; } if (q.Length > 2) { r.boneIndex2 = q[2].Key; r.weight2 = q[2].Value / s; } if (q.Length > 3) { r.boneIndex3 = q[3].Key; r.weight3 = q[3].Value / s; } return r;
            }
            var moved = new bool[c0]; if (fine > 0f) for (int s = 0; s < m.blendShapeCount; s++) { var d0 = new Vector3[c0]; m.GetBlendShapeFrameVertices(s, 0, d0, null, null); for (int i = 0; i < c0; i++) moved[i] |= d0[i].sqrMagnitude > 1e-12f; }
            int Mid(int a, int b)
            {
                if (fine > 0f && moved[a] && moved[b] && (v[a] - v[b]).sqrMagnitude < fine * fine) return -1;
                long k = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a; if (mid.TryGetValue(k, out var i)) return i; var p = (v[a] + v[b]) * 0.5f; Vector3 P(int e) => p - g[e] * Vector3.Dot(p - v[e], g[e]); float w = Mathf.Clamp01(Vector3.Dot(g[a], g[b]) * 2f - 0.4f);   // vinco forte não infla
                i = v.Count; v.Add(p + ((P(a) + P(b)) * 0.5f - p) * (0.75f * w)); n.Add((n[a] + n[b]).normalized); var tt = (Vector3)t[a] + (Vector3)t[b]; t.Add(new Vector4(tt.x, tt.y, tt.z, 0).normalized + new Vector4(0, 0, 0, t[a].w)); uv.Add((uv[a] + uv[b]) * 0.5f); bw.Add(Mix(bw[a], bw[b])); mid[k] = i; pa.Add(a); pb.Add(b); return i;
            }
            var subs = new List<int[]>(); for (int s = 0; s < m.subMeshCount; s++) { var o = new List<int>(); var q = m.GetTriangles(s); for (int i = 0; i < q.Length; i += 3) { int a = q[i], b = q[i + 1], c = q[i + 2], x = Mid(a, b), y = Mid(b, c), z = Mid(c, a); if (x >= 0 && y >= 0 && z >= 0) { o.AddRange(new[] { a, x, z, x, b, y, z, y, c, x, y, z }); continue; } for (int k = 0; k < 2 && !(x >= 0 && z < 0) && (x >= 0 || y >= 0 || z >= 0); k++) { (a, b, c, x, y, z) = (b, c, a, y, z, x); } if (x < 0) o.AddRange(new[] { a, b, c }); else if (y < 0) o.AddRange(new[] { a, x, c, x, b, c }); else o.AddRange(new[] { x, b, y, a, x, y, a, y, c }); } subs.Add(o.ToArray()); }
            var r2 = new Mesh { name = Path.GetFileNameWithoutExtension(save), indexFormat = v.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 }; r2.SetVertices(v); r2.SetNormals(n); r2.SetTangents(t); r2.SetUVs(0, uv); r2.boneWeights = bw.ToArray(); r2.bindposes = m.bindposes; r2.subMeshCount = subs.Count; for (int s = 0; s < subs.Count; s++) r2.SetTriangles(subs[s], s); r2.bounds = m.bounds;
            for (int s = 0; s < m.blendShapeCount; s++) for (int f = 0; f < m.GetBlendShapeFrameCount(s); f++)
            {
                var ds = new[] { new Vector3[c0], new Vector3[c0], new Vector3[c0] }; m.GetBlendShapeFrameVertices(s, f, ds[0], ds[1], ds[2]); for (int z = 0; z < 3; z++) { var o = new Vector3[v.Count]; System.Array.Copy(ds[z], o, c0); for (int i = 0; i < pa.Count; i++) o[c0 + i] = (o[pa[i]] + o[pb[i]]) * 0.5f; ds[z] = o; }
                if (fine > 0f) { ds[1] = Bend(v, subs, s, ds[0], n); ds[2] = Turn(s, ds[1], n, t); }
                r2.AddBlendShapeFrame(m.GetBlendShapeName(s), m.GetBlendShapeFrameWeight(s, f), ds[0], ds[1], ds[2]);
            }
            if (!AssetDatabase.LoadAssetAtPath<Mesh>(save)) { AssetDatabase.CreateAsset(r2, save); return r2; }
            // Já existe: troca o conteúdo pelo disco e reimporta (o guid fica). CopySerialized perde os vértices quando a quantidade muda, e o corpo some.
            string tmp = save.Replace(".asset", "_tmp.asset"); AssetDatabase.DeleteAsset(tmp); AssetDatabase.CreateAsset(r2, tmp); AssetDatabase.SaveAssetIfDirty(r2); string text = File.ReadAllText(tmp).Replace("m_Name: " + Path.GetFileNameWithoutExtension(tmp), "m_Name: " + Path.GetFileNameWithoutExtension(save)); File.WriteAllText(save, text); AssetDatabase.DeleteAsset(tmp);
            AssetDatabase.ImportAsset(save, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport); var ex = AssetDatabase.LoadAssetAtPath<Mesh>(save); if (!ex || ex.vertexCount != v.Count) Debug.LogError("[HD] " + save + ": malha gravada com " + (ex ? ex.vertexCount : 0) + " vértices, esperava " + v.Count); return ex;
        }
    }
}
