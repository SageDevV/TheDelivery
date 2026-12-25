using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative; using TheDelivery.Player;
using UnityEditor; using UnityEditor.Animations; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal; using Object = UnityEngine.Object;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo, o final (2026-12-24): põe no corredor largo as que choram (ShadeMourner.fbx) e, na sala, o pentagrama, as TVs no
    /// chuvisco e a única luz; liga tudo no NightmareWake e no diretor (beat TheWake). A obra vem do NightmareMazeSetup.Wake.cs.
    /// ÚLTIMO de todos: Maze → HD → Shades → Scares → este. Idempotente. Temp/NightmareWakeSetup.pending → .txt
    /// </summary>
    [InitializeOnLoad]
    public static partial class NightmareWakeSetup
    {
        const string Name = "NightmareWakeSetup", ScenePath = "Assets/Scenes/Nightmare.unity", Dir = "Assets/_Project/Models/Nightmare/Wake/", Fbx = Dir + "ShadeMourner.fbx", Sfx = "Assets/_Project/SoundEffects/";
        static StringBuilder log;
        static NightmareWakeSetup() => EditorApplication.update += () => { if (!File.Exists("Temp/" + Name + ".pending") || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return; File.Delete("Temp/" + Name + ".pending"); Menu(); File.WriteAllText("Temp/" + Name + ".txt", log.ToString()); };
        [MenuItem("Tools/The Delivery/Nightmare - Final (as que choram e o pentagrama)")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        internal const float Fim = NightmareMazeSetup.Fim, Sala = NightmareMazeSetup.Sala, SalaH = NightmareMazeSetup.SalaH, Centro = Sala + 11.5f;
        // a fresta: metros depois da porta, lado. O resto do corredor é corpo contra corpo.
        static readonly Vector2[] LanePts = { new(0, 0), new(4.0f, .1f), new(7f, -1.3f), new(10.5f, .9f), new(13.5f, 1.7f), new(17f, -.2f), new(20.5f, -1.7f), new(24f, -.5f), new(27.5f, 1.5f), new(31f, .6f), new(34f, -1.5f), new(37.5f, -1.2f), new(41f, .9f), new(44f, 1.2f), new(47.5f, .2f), new(49.5f, 0) };
        static List<Vector2> LaneCurve() { var l = new List<Vector2>(); for (int i = 0; i < LanePts.Length - 1; i++) { Vector2 a = LanePts[Mathf.Max(i - 1, 0)], b = LanePts[i], c = LanePts[i + 1], e = LanePts[Mathf.Min(i + 2, LanePts.Length - 1)]; int n = Mathf.CeilToInt((c - b).magnitude / 0.2f); for (int k = 0; k < n; k++) { float t = k / (float)n; l.Add(0.5f * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - e) * t * t + (3 * b - a - 3 * c + e) * t * t * t)); } } l.Add(LanePts[LanePts.Length - 1]); return l; }
        /// <summary>A multidão: primeiro as duas fileiras que apertam a fresta, viradas para ela; depois o resto, até não caber mais ninguém.</summary>
        static List<(float d, float u, float yaw, string clip, float k, bool edge)> Pack(List<Vector2> lane)
        {
            const float Edge = 0.61f, From = 4.7f, To = 47.4f, Wall = 2.42f; var rs = new System.Random(11); float R(float a, float b) => a + (float)rs.NextDouble() * (b - a); var o = new List<(float d, float u, float yaw, string clip, float k, bool edge)>(); string[] still = { "Hang", "Face", "Hug", "Pray", "Hang", "Face", "Skull" };
            (float dist, Vector2 p) Near(Vector2 q) { float b = 1e9f; Vector2 p = default; foreach (var l in lane) { float m = (l - q).sqrMagnitude; if (m < b) { b = m; p = l; } } return (Mathf.Sqrt(b), p); }
            bool Free(Vector2 q, float gap) { if (q.x < From || q.x > To || Mathf.Abs(q.y) > Wall) return false; foreach (var e in o) if ((new Vector2(e.d, e.u) - q).sqrMagnitude < gap * gap) return false; return true; }
            void Put(Vector2 q, bool edge)
            {
                var n = Near(q); float k = R(.82f, .97f); Vector2 to = (n.p - q).normalized; float yaw = edge && rs.NextDouble() < .8 ? Yaw(to) + R(-32, 32) : R(-180, 180); string c = still[rs.Next(still.Length)]; if (Mathf.Abs(Wall - Mathf.Abs(q.y)) < .35f && !edge && rs.NextDouble() < .5) yaw = Yaw(new Vector2(0, Mathf.Sign(q.y))) + R(-25, 25);
                // a mão estendida só onde ela não atravessa ninguém nem fecha a fresta
                if (rs.NextDouble() < (edge ? .55 : .1)) for (int t = 0; t < 12; t++) { float y = R(-180, 180), a = y * Mathf.Deg2Rad; var f = new Vector2(-Mathf.Cos(a), Mathf.Sin(a)); var hand = q + f * .62f * k; if (Near(hand).dist < .30f || Near(hand).dist > .75f || Mathf.Abs(hand.y) > Wall + .1f || o.Any(e => (new Vector2(e.d, e.u) - hand).sqrMagnitude < .09f)) continue; yaw = y; c = "Plead"; break; }
                o.Add((q.x, q.y, yaw, c, k, edge));
            }
            // direção no plano (d, u) → giro do corpo (0 = de frente para quem chega, isto é, −d)
            float Yaw(Vector2 v) => Mathf.Atan2(v.y, -v.x) * Mathf.Rad2Deg;
            // os apertos: um par fecha a fresta e só abre no empurrão
            foreach (float g in new[] { 9.2f, 17.6f, 26f, 33.2f, 41.8f }) { int i = lane.FindIndex(l => l.x >= g); var t = (lane[i + 1] - lane[i]).normalized; var nr = new Vector2(-t.y, t.x); foreach (float s in new[] { -1f, 1f }) { var q = lane[i] + nr * s * .36f + t * s * .10f; o.Add((q.x, q.y, Yaw(-t) + R(-22, 22), s > 0 ? "Hang" : "Face", R(.88f, .97f), true)); } }
            for (int i = 0; i < lane.Count - 1; i++) { var t = (lane[i + 1] - lane[i]).normalized; var nr = new Vector2(-t.y, t.x); foreach (float s in new[] { -1f, 1f }) { var q = lane[i] + nr * s * R(Edge + .01f, Edge + .07f); if (Near(q).dist >= Edge && Free(q, .70f)) Put(q, true); } }
            for (int i = 0; i < 9000; i++) { var q = new Vector2(R(From, To), R(-Wall, Wall)); if (Near(q).dist > Edge + .05f && Free(q, .68f)) Put(q, false); }
            return o.OrderBy(e => e.d).ToList();
        }
        static Material Screen() { var m = new Material(Shader.Find("TheDelivery/TvStatic")); m.SetFloat("_Gain", 2.8f); m.SetTexture("_Sigil", Sigil()); return m; }
        static float XC, FY, ZE; static int layer; static Transform root;
        static Vector3 P(float u, float d, float y = 0f) => new Vector3(XC + u, FY + y, ZE - d);
        static Transform G(string n, Transform p = null) { var g = new GameObject(n) { layer = layer }; g.transform.SetParent(p ? p : root, false); return g.transform; }
        static AudioClip Clip(params string[] names) { foreach (var n in names) foreach (var e in new[] { ".wav", ".mp3" }) { var c = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + n + e); if (c) { if (n != names[0]) log.AppendLine($"provisório: {n} no lugar de {names[0]}"); return c; } } log.AppendLine("ainda sem som: " + names[0]); return null; }
        static AudioSource Src(Transform p, AudioClip c, float vol, float min, float max, bool loop) { var s = p.gameObject.AddComponent<AudioSource>(); s.clip = c; s.volume = vol; s.loop = loop; s.playOnAwake = false; s.spatialBlend = 1f; s.minDistance = min; s.maxDistance = max; s.rolloffMode = AudioRolloffMode.Logarithmic; s.dopplerLevel = 0f; s.spread = 20f; return s; }
        static Material Keep(Material m, string p) { var e = AssetDatabase.LoadAssetAtPath<Material>(p); if (e) { e.shader = m.shader; e.CopyPropertiesFromMaterial(m); e.shaderKeywords = m.shaderKeywords; e.renderQueue = m.renderQueue; EditorUtility.SetDirty(e); return e; } AssetDatabase.CreateAsset(m, p); return m; }
        static Texture2D Tex(string n, bool normal, bool srgb, int max) { string p = Dir + n + ".png"; var im = (TextureImporter)AssetImporter.GetAtPath(p); if (!im) throw new System.Exception("falta " + p); if (im.maxTextureSize != max || normal != (im.textureType == TextureImporterType.NormalMap) || im.sRGBTexture != srgb && !normal) { im.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default; im.sRGBTexture = srgb; im.maxTextureSize = max; im.anisoLevel = 8; im.mipmapEnabled = true; im.streamingMipmaps = true; im.alphaIsTransparency = n.EndsWith("Pentagram_Base"); im.mipMapsPreserveCoverage = n.EndsWith("Pentagram_Base"); im.alphaTestReferenceValue = 0.4f; im.textureCompression = TextureImporterCompression.CompressedHQ; im.SaveAndReimport(); } return AssetDatabase.LoadAssetAtPath<Texture2D>(p); }
        static Material Lit(string n, bool cut, int size) { var m = new Material(Shader.Find("Universal Render Pipeline/Lit")); var b = Tex(n + "_Base", false, true, size); m.SetTexture("_BaseMap", b); m.SetTexture("_MainTex", b); m.SetTexture("_BumpMap", Tex(n + "_Normal", true, false, 2048)); m.EnableKeyword("_NORMALMAP"); m.SetTexture("_MetallicGlossMap", Tex(n + "_Mask", false, false, 2048)); m.EnableKeyword("_METALLICSPECGLOSSMAP"); m.SetFloat("_Smoothness", 1f); m.SetFloat("_EnvironmentReflections", 0f); m.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF"); if (cut) { m.SetFloat("_AlphaClip", 1f); m.SetFloat("_Cutoff", 0.4f); m.EnableKeyword("_ALPHATEST_ON"); m.renderQueue = 2450; } return m; }

        static void Run()
        {
            Directory.CreateDirectory(Dir); AssetDatabase.Refresh();
            { var im = (ModelImporter)AssetImporter.GetAtPath(Fbx); if (!im) throw new System.Exception("falta " + Fbx); im.animationType = ModelImporterAnimationType.Generic; im.materialImportMode = ModelImporterMaterialImportMode.None; im.importCameras = im.importLights = false; im.meshCompression = ModelImporterMeshCompression.Off; im.animationCompression = ModelImporterAnimationCompression.Optimal; var cl = im.defaultClipAnimations; foreach (var c in cl) { c.loopTime = true; c.name = c.name.Split('|').Last(); } im.clipAnimations = cl; im.SaveAndReimport(); }
            ImportRitual(); ImportCocoon();
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            foreach (var g in sc.GetRootGameObjects().Where(o => o.name == "NightmareWake")) Object.DestroyImmediate(g);
            var roots = sc.GetRootGameObjects(); var mz = roots.SelectMany(g => g.GetComponentsInChildren<NightmareMaze>(true)).First(); var dir = roots.SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).First(); var ds = new SerializedObject(dir); var ob = mz.transform.Find("Wake"); if (!ob) throw new System.Exception("sem a obra: rode antes o NightmareMazeSetup");
            XC = mz.Path[0].x; FY = mz.Path[0].y; ZE = mz.Path[0].z; layer = mz.gameObject.layer; root = new GameObject("NightmareWake") { layer = layer }.transform; var wk = root.gameObject.AddComponent<NightmareWake>(); var so = new SerializedObject(wk);
            var player = ds.FindProperty("playerController").objectReferenceValue as Component; var ab = ds.FindProperty("abyssPoint").objectReferenceValue as Transform; log.AppendLine($"marca da beira em u {ab.position.x - XC:F2} d {ZE - ab.position.z:F2}, sala até {NightmareMazeSetup.SalaFim}");
            void Ref(string f, Object o) { if (!o) log.AppendLine("ERRO falta " + f); so.FindProperty(f).objectReferenceValue = o; } void Refs(string f, IEnumerable<Object> l) { var p = so.FindProperty(f); var a = l.Where(o => o).ToList(); p.arraySize = a.Count; for (int i = 0; i < a.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = a[i]; }
            Ref("director", dir); Ref("player", player.transform); var d6 = mz.Doors.First(d => d.name == "D6"); var d7 = mz.Doors.First(d => d.name == "D7"); Ref("entry", d6); Ref("exit", d7);

            // ---------------- luzes: as quatro calhas do corredor e o único ponto de luz da sala
            var calhas = Enumerable.Range(0, 4).Select(i => ob.Find("Calhas/Calha" + i)).ToList(); foreach (var c in calhas) foreach (var l in c.GetComponentsInChildren<Light>(true)) { l.intensity = (l.name.StartsWith("Fill_") ? 0.35f : 0.62f) * NightmareRealismSetup.LampPower * (l.name.StartsWith("Fill_") ? 0.2f : 1f); l.color = new Color(0.80f, 0.92f, 1f); EditorUtility.SetDirty(l); } Refs("lamps", calhas); Refs("lampBuzz", Enumerable.Range(1, 4).Select(i => Clip($"FlickerBuzz_{i:00}")));
            var salaL = ob.Find("Calhas/CalhaSala"); foreach (var l in salaL.GetComponentsInChildren<Light>(true)) l.gameObject.SetActive(false);
            var sp = G("Luz").gameObject.AddComponent<Light>(); sp.type = LightType.Spot; sp.transform.position = P(0, Centro, SalaH - 0.45f); sp.transform.rotation = Quaternion.Euler(90, 0, 0); sp.spotAngle = 66f; sp.innerSpotAngle = 30f; sp.range = 13f; sp.intensity = 210f; sp.color = new Color(0.92f, 0.96f, 1f); sp.shadows = LightShadows.Soft; sp.shadowStrength = 1f; Layers(sp);
            { var va = sp.gameObject.AddComponent<VolumetricAdditionalLight>(); va.Scattering = 0.16f; va.Anisotropy = 0.35f; va.Radius = 0.2f; } Ref("spot", sp); foreach (var fg in salaL.GetComponentsInChildren<FixtureGlow>(true)) { fg.Configure(sp, false); EditorUtility.SetDirty(fg); }
            var cen = G("Centro"); cen.position = P(0, Centro); Ref("centre", cen);
            void Layers(Light l) { var u = l.GetUniversalAdditionalLightData(); u.renderingLayers = 3u; }

            // ---------------- as TVs
            var wall = Walls(cen); var tvs = wall.transform; var glows = new List<Object>(); var stat = new List<Object>(); var noise = Clip("Nightmare_TvStatic", "Highway/HwyRadioStaticLoop");
            // o brilho das telas: catorze pontos sem sombra, dos dois lados, em três alturas; o chiado sai de oito
            for (int i = 0; i < 14; i++) { float a = Mathf.Lerp(32f, 150f, (i / 2) / 6f) * Mathf.Deg2Rad * (i % 2 == 0 ? 1f : -1f); var l = G("Brilho", tvs).gameObject.AddComponent<Light>(); l.type = LightType.Point; l.transform.position = P(Mathf.Sin(a) * (i % 4 < 2 ? 4.4f : 6.2f), Centro + Mathf.Cos(a) * (i % 4 < 2 ? 4.4f : 6.2f), i % 4 < 2 ? 1.0f : 2.7f); l.range = 7.5f; l.intensity = 1.55f; l.color = new Color(0.66f, 0.80f, 1f); l.shadows = LightShadows.None; Layers(l); glows.Add(l); if (i < 8) stat.Add(Src(G("Chiado", l.transform), noise, 0.34f, 1.4f, 24f, true)); }
            Ref("ambience", roots.SelectMany(g => g.GetComponentsInChildren<AudioSource>(true)).FirstOrDefault(a => a.name == "AmbientMusic"));
            Ref("tvs", wall); Refs("glows", glows); Refs("statics", stat); { var h = Src(G("Zumbido"), Clip("Nightmare_RoomHum", "NightmareCorridorHum"), 0.55f, 9f, 60f, true); h.transform.position = P(0, Centro, 3f); Ref("hum", h); }

            // ---------------- as que choram
            var clips = AssetDatabase.LoadAllAssetsAtPath(Fbx).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToDictionary(c => c.name); log.AppendLine("poses: " + string.Join(", ", clips.Values.Select(c => $"{c.name} {c.length:F1}s")));
            var ctrl = new Dictionary<string, RuntimeAnimatorController>(); foreach (var c in clips.Values) { string cp = Dir + "Mourner_" + c.name + ".controller"; AssetDatabase.DeleteAsset(cp); var ac = AnimatorController.CreateAnimatorControllerAtPath(cp); ac.layers[0].stateMachine.AddState(c.name).motion = c; ctrl[c.name] = ac; }
            var sm = new Material(Shader.Find("TheDelivery/ShadeEntity")); sm.SetFloat("_Boil", 0.006f); sm.SetFloat("_Rim", 0.35f); sm = Keep(sm, Dir + "ShadeMourner.mat"); var src = AssetDatabase.LoadAssetAtPath<GameObject>(Fbx); var crowd = G("AsQueChoram"); var weep = Enumerable.Range(1, 4).Select(i => Clip($"Nightmare_Weep_{i:00}")).Where(c => c).ToArray(); var whisper = Enumerable.Range(1, 3).Select(i => Clip($"Nightmare_Whisper_{i:00}")).Where(c => c).ToArray(); var plea = Enumerable.Range(1, 3).Select(i => Clip($"Nightmare_Moan_{i:00}")).Where(c => c).ToArray(); AudioClip Of(AudioClip[] a, int i) => a.Length > 0 ? a[i % a.Length] : null;   // só sons PRÓPRIOS delas, sem palavra nenhuma: nada de voz reaproveitada, nada de frase (pedido do usuário)
             var laneD = LaneCurve(); var people = Pack(laneD); { var lp = so.FindProperty("lane"); lp.arraySize = laneD.Count; for (int i = 0; i < laneD.Count; i++) lp.GetArrayElementAtIndex(i).vector3Value = P(laneD[i].y, Fim + laneD[i].x, 0.05f); }
            var rim = Enumerable.Range(0, people.Count).Where(i => people[i].edge).ToList(); int[] Pick(int n, float shift) => Enumerable.Range(0, n).Select(k => rim[Mathf.Min(rim.Count - 1, (int)((k + shift) / n * rim.Count))]).Distinct().ToArray(); var weeper = Pick(20, .3f).ToList(); var hiss = Pick(12, .55f).Where(i => !weeper.Contains(i)).ToList(); int[] speak = Pick(plea.Length > 1 ? 9 : 4, .8f); log.AppendLine($"multidão: {people.Count} ({rim.Count} na beira da fresta), folga mínima {people.Skip(0).Min(e => laneD.Min(l => (l - new Vector2(e.d, e.u)).magnitude)):F2} m, poses " + string.Join(" ", people.GroupBy(e => e.clip).Select(g => $"{g.Key} {g.Count()}")));
            var ms = so.FindProperty("mourners"); ms.arraySize = people.Count; int tri = 0;
            for (int i = 0; i < people.Count; i++)
            {
                var c = people[i]; var h = G($"Chora_{i:00}_{c.clip}", crowd); h.SetPositionAndRotation(P(c.u, Fim + c.d), Quaternion.Euler(0, c.yaw, 0)); h.localScale = Vector3.one * c.k; var e = (GameObject)PrefabUtility.InstantiatePrefab(src, h); e.transform.localPosition = Vector3.zero; e.transform.localRotation = Quaternion.identity; var an = e.GetComponent<Animator>(); if (!an) an = e.AddComponent<Animator>(); an.runtimeAnimatorController = ctrl[c.clip]; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
                foreach (var t in e.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer; var all = e.GetComponentsInChildren<SkinnedMeshRenderer>(true); foreach (var x in all) { x.sharedMaterials = Enumerable.Repeat(sm, x.sharedMesh.subMeshCount).ToArray(); x.quality = SkinQuality.Bone2; x.localBounds = new Bounds(x.localBounds.center, x.localBounds.size * 1.25f); } var sk = all.First(x => x.name == "MournerBody"); var fr = all.First(x => x.name == "MournerFar"); var lg = h.gameObject.AddComponent<LODGroup>(); lg.SetLODs(new[] { new LOD(0.62f, new Renderer[] { sk }), new LOD(0.02f, new Renderer[] { fr }) }); lg.RecalculateBounds(); tri += fr.sharedMesh.triangles.Length / 3; var cc = h.gameObject.AddComponent<CapsuleCollider>(); cc.radius = 0.24f; cc.height = 1.9f; cc.center = Vector3.up * 0.95f; if (i == 0) log.AppendLine($"frente do modelo {e.transform.forward:F1}, altura {sk.bounds.size.y:F2}");
                var q = ms.GetArrayElementAtIndex(i); q.FindPropertyRelative("body").objectReferenceValue = h; int wIx = weeper.IndexOf(i), hIx = hiss.IndexOf(i); bool cries = wIx >= 0, mutters = hIx >= 0; q.FindPropertyRelative("whispers").boolValue = mutters; var mo = G("Boca", h); mo.localPosition = new Vector3(0, 1.62f, 0.2f); q.FindPropertyRelative("cry").objectReferenceValue = cries ? Src(mo, Of(weep, wIx), 0.85f, 1.3f, 20f, true) : mutters ? Src(mo, Of(whisper, hIx), 0.8f, 0.7f, 8f, true) : null; int sIx = System.Array.IndexOf(speak, i); q.FindPropertyRelative("plea").objectReferenceValue = sIx >= 0 ? Of(plea, sIx) : null; if (sIx >= 0) q.FindPropertyRelative("mouth").objectReferenceValue = Src(G("Voz", mo), null, 0.95f, 1.3f, 14f, false); if (sIx >= 0) mo.Find("Voz").GetComponent<AudioSource>().pitch = 0.86f + 0.2f * ((sIx * 5) % 9) / 8f; else q.FindPropertyRelative("mouth").objectReferenceValue = null; { if (cries || mutters) { var cs = mo.GetComponent<AudioSource>(); cs.pitch = cries ? 0.84f + 0.32f * ((wIx * 3) % 7) / 6f : 0.88f + 0.2f * (hIx % 4) / 3f; } }
            }
            log.AppendLine($"{people.Count} entidades, {tri} triângulos");

            // ---------------- a poeira, a entrada que desaba e o ritual
            { var m = new Material(Shader.Find("TheDelivery/DustPuff")); m.SetTexture("_MainTex", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + "RitualDust.png")); dustMat = Keep(m, Dir + "RitualDust.mat"); }
            var roof = roots.SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).FirstOrDefault(r => r.TryGetComponent<MeshFilter>(out var q) && q.sharedMesh && q.sharedMesh.name == "NZ_Ceiling"); Ref("collapse", Collapse(d6, roof)); var rit = Ritual(wk, dir, ds, wall, sp); ds.FindProperty("ritual").objectReferenceValue = rit; DoorGrab(rit, d7); Psi(rit); var coc = Cocoon(cen); var tech = Tech(cen, tvs, rit.transform.Find("Velas"), coc); Ref("tech", tech);

            // ---------------- as superfícies: piso (com o Receptor, símbolo da ordem, dentro do concreto), colunas, miudezas e, por último, o reflexo
            Floor(roots); Columns(ob); Litter(cen, rit.transform.Find("Velas")); { var rp = Reflection(roots, sp, rit.transform); Set(tech, (one, many, x) => one("room", rp)); }

            // ---------------- a última porta só se acende depois do pentagrama
            Refs("exitLamp", new[] { d7.transform.GetComponentsInChildren<Transform>(true).First(t => t.name == "D7_Lampiao").gameObject, d7.transform.GetComponentsInChildren<Transform>(true).First(t => t.name == "Luz").gameObject }); so.ApplyModifiedPropertiesWithoutUndo();

            // ---------------- o resto da cena fica sabendo
            ds.FindProperty("wake").objectReferenceValue = wk; ds.FindProperty("wakeSqueeze").floatValue = 0.5f; { var fh = ds.FindProperty("fallHideObjects"); var l = new List<Object>(); for (int i = 0; i < fh.arraySize; i++) { var o = fh.GetArrayElementAtIndex(i).objectReferenceValue; if (o) l.Add(o); } l.Add(root.gameObject); fh.arraySize = l.Count; for (int i = 0; i < l.Count; i++) fh.GetArrayElementAtIndex(i).objectReferenceValue = l[i]; } ds.ApplyModifiedPropertiesWithoutUndo();
            foreach (var am in roots.SelectMany(g => g.GetComponentsInChildren<NightmareCorridorAmbient>(true))) { var s2 = new SerializedObject(am); var p = s2.FindProperty("otherRoots"); p.arraySize = 2; p.GetArrayElementAtIndex(0).objectReferenceValue = mz.transform; p.GetArrayElementAtIndex(1).objectReferenceValue = root; s2.ApplyModifiedPropertiesWithoutUndo(); }
            foreach (var na in roots.SelectMany(g => g.GetComponentsInChildren<NightmareAbyss>(true))) { var s2 = new SerializedObject(na); s2.FindProperty("wakeDistance").floatValue = 14f; s2.ApplyModifiedPropertiesWithoutUndo(); }   // atrás da última porta: só acorda com ela por perto
            foreach (var cf in roots.SelectMany(g => g.GetComponentsInChildren<CreepingFogLightFollow>(true))) { var s2 = new SerializedObject(cf); var p = s2.FindProperty("lights"); var l = new List<Object>(); for (int i = 0; i < p.arraySize; i++) { var o = p.GetArrayElementAtIndex(i).objectReferenceValue; if (o) l.Add(o); } foreach (var x in calhas.SelectMany(c => c.GetComponentsInChildren<Light>(true)).Where(x => !x.name.StartsWith("Fill_")).Append(sp)) if (!l.Contains(x)) l.Add(x); p.arraySize = l.Count; for (int i = 0; i < l.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = l[i]; s2.ApplyModifiedPropertiesWithoutUndo(); }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine("cena salva");
        }


    }
}
