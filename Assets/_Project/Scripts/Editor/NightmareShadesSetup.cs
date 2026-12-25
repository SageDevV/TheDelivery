using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using Object = UnityEngine.Object;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Prólogo: as sombras que andam (vultos e sombras sem dono nas paredes) e a respiração da criatura. Lê a planta do
    /// labirinto já montado na cena (roda DEPOIS do NightmareMazeSetup; não depende do NightmareHDSetup). As silhuetas das
    /// sombras de parede são tiradas da caminhada dos pedestres da Road. Idempotente. Temp/NightmareShadesSetup.pending → .txt
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareShadesSetup
    {
        const string Marker = "Temp/NightmareShadesSetup.pending", ScenePath = "Assets/Scenes/Nightmare.unity", Dir = "Assets/_Project/Models/Nightmare/Shades/", Sfx = "Assets/_Project/SoundEffects/";
        const float HW = 1.635f, Stride = 1.35f; const int Cols = 8, Rows = 4, CW = 256, CH = 340;
        /// <summary>0 = homem de casaco, 1 = a moça, 2 = homem.</summary>
        static readonly string[] Looks = { "NPC4", "NPC3", "NPC1" };
        static StringBuilder log;
        static NightmareShadesSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker); Menu(); File.WriteAllText("Temp/NightmareShadesSetup.txt", log.ToString());
        };
        [MenuItem("Tools/The Delivery/Nightmare - Sombras e respiração da criatura")]
        static void Menu() { log = new StringBuilder(); try { Run(); } catch (System.Exception e) { log.AppendLine("ERRO " + e); } log.AppendLine("FIM"); Debug.Log(log); }

        static float XC, FY, ZE;
        static Vector3 P(float u, float d, float y = 0f) => new Vector3(XC + u, FY + y, ZE - d);
        static NightmareShades.Walk Body(string n, float tu, float td, float r, float fu, float fd, float u, float d, float speed, int look, float height, float delay = 0f, float flee = 3f, bool chase = false) => new NightmareShades.Walk { name = n, trigger = P(tu, td), radius = r, from = P(fu, fd), to = P(u, d), speed = speed, look = look, height = height, delay = delay, flee = flee, chaseOnly = chase };
        /// <summary>Sombra na parede: (fu,fd)→(u,d) sobre o plano da parede; nu/nd = para onde a parede olha.</summary>
        static NightmareShades.Walk Wall(string n, float tu, float td, float r, float fu, float fd, float u, float d, float nu, float nd, float speed, int look, float height, float delay = 0f, bool chase = false, bool flip = false, float ceil = 0f) => new NightmareShades.Walk { name = n, trigger = P(tu, td), radius = r, from = P(fu, fd, flip ? ceil : 0f), to = P(u, d, flip ? ceil : 0f), normal = new Vector3(nu, 0, -nd), wall = true, speed = speed, look = look, height = height, delay = delay, flee = 0f, chaseOnly = chase, upsideDown = flip };

        static void Run()
        {
            Directory.CreateDirectory(Dir); AssetDatabase.Refresh();
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            foreach (var g in sc.GetRootGameObjects().Where(o => o.name == "NightmareShades")) Object.DestroyImmediate(g);
            var roots = sc.GetRootGameObjects(); var mz = roots.SelectMany(g => g.GetComponentsInChildren<NightmareMaze>(true)).First(); var dir = roots.SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).First();
            XC = mz.Path[0].x; FY = mz.Path[0].y; ZE = mz.Path[0].z; float ceilY = mz.transform.Find("Surfaces/Ceiling").GetComponent<Renderer>().bounds.min.y - FY; var ds = new SerializedObject(dir);
            GameObject Ref(string f) { var o = ds.FindProperty(f).objectReferenceValue; return o is GameObject g ? g : (o as Component)?.gameObject; }
            var player = Ref("playerController").transform; var beast = Ref("creatureObject"); log.AppendLine($"u0 {XC:F2} piso {FY:F2} elevador z {ZE:F2} teto {ceilY:F2}");

            var root = new GameObject("NightmareShades") { layer = mz.gameObject.layer }; var sh = root.AddComponent<NightmareShades>();
            var pm = new Material(Shader.Find("TheDelivery/ShadePerson")); pm = Keep(pm, Dir + "ShadePerson.mat"); var bodies = new List<GameObject>(); var walls = new List<Material>(); var cycles = new List<float>();
            foreach (var n in Looks)
            {
                string path = $"Assets/_Project/Models/{n}/{n}_Walking.fbx"; var src = AssetDatabase.LoadAssetAtPath<GameObject>(path); var clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().First(c => !c.name.StartsWith("__preview__"));
                var hold = new GameObject("Vulto_" + n) { layer = root.layer }; hold.transform.SetParent(root.transform, false); var g = (GameObject)PrefabUtility.InstantiatePrefab(src, hold.transform); g.transform.localPosition = Vector3.zero; g.transform.localRotation = Quaternion.identity;
                var an = g.GetComponent<Animator>(); if (!an) an = g.AddComponent<Animator>(); an.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>($"Assets/_Project/Models/{n}/{n}_Walk.controller"); an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                foreach (var t in g.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = root.layer; foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.sharedMaterials = r.sharedMaterials.Select(_ => pm).ToArray(); if (r is SkinnedMeshRenderer s) { s.updateWhenOffscreen = false; } }
                var fw = hold.AddComponent<FogWakeSource>(); fw.strength = 0.8f;
                float h = Atlas(src, clip, Dir + n + "_Sombra.png"); g.transform.localScale *= 1.75f / h; log.AppendLine($"{n}: {h:F2} m, ciclo {clip.length:F2} s, {g.GetComponentsInChildren<SkinnedMeshRenderer>().Sum(s => s.sharedMesh.triangles.Length / 3)} triângulos, animador {an.runtimeAnimatorController != null}"); hold.SetActive(false); bodies.Add(hold); cycles.Add(clip.length);
                var wm = new Material(Shader.Find("TheDelivery/ShadeWall")); wm.SetTexture("_Atlas", AssetDatabase.LoadAssetAtPath<Texture2D>(Dir + n + "_Sombra.png")); walls.Add(Keep(wm, Dir + n + "_Parede.mat"));
            }

            // u = lado, d = metros desde o elevador. As bifurcações: 1 em (0,24) → certo u+; 2 em (0,142) → certo u−; 3 em (−14,172) → certo u+; 4 em (8,200) → certo u−.
            var w = new List<NightmareShades.Walk>
            {
                Body("bifurcação 1", 0, 16.8f, 2f, 2.9f, 24f, -9.6f, 24.1f, 1.15f, 0, 1.92f), Wall("bifurcação 1", 0, 16.8f, 2f, 3.4f, 24 + HW, -8f, 24 + HW, 0, -1, 1.15f, 0, 2.5f, 0.5f),
                Body("beco 1", -4, 24, 2f, -6.8f, 24.2f, -13f, 24f, 1.0f, 1, 1.7f, 0.2f),
                Wall("curva 2", 14, 44f, 2f, 15.4f, 50 + HW, 3f, 50 + HW, 0, -1, 1.3f, 2, 2.3f),
                Wall("corredor 1", 0, 51.2f, 1.9f, HW, 61.5f, HW, 51f, -1, 0, 1.25f, 0, 2.3f),
                Wall("corredor 3 (de cabeça para baixo)", 0, 102.5f, 1.8f, -HW, 111f, -HW, 102f, 1, 0, 1.2f, 0, 3.1f, 0f, false, true, ceilY),
                Body("bifurcação 2 a", 0, 129f, 2.4f, -3.8f, 141.6f, 9.6f, 142f, 1.7f, 0, 1.95f), Body("bifurcação 2 b", 0, 129f, 2.4f, -4.2f, 142.6f, 9.6f, 142.4f, 1.5f, 1, 1.7f, 1.1f), Wall("bifurcação 2", 0, 129f, 2.4f, -4.5f, 142 + HW, 9f, 142 + HW, 0, -1, 1.7f, 2, 2.6f, 0.4f),
                Body("beco 2", 4, 142, 2f, 7.4f, 141.7f, 14.5f, 142f, 1.2f, 2, 1.85f),
                Wall("corredor 4", -12, 142, 2f, -14 + HW, 153.5f, -14 + HW, 143.8f, -1, 0, 1.5f, 2, 2.4f, 0.8f),
                Body("bifurcação 3", -14, 164.6f, 1.6f, -16.0f, 171.2f, -13.7f, 184.6f, 1.7f, 0, 1.95f, 0f, 2.4f), Wall("corredor 5", -11, 172, 2.4f, -10f, 172 + HW, 5.5f, 172 + HW, 0, -1, 3.6f, 1, 2.3f),
                Body("bifurcação 4 a", 8, 192.8f, 1.6f, 4.6f, 199.7f, 18f, 200f, 2.2f, 2, 1.88f, 0f, 2.4f), Body("bifurcação 4 b", 8, 192.8f, 1.6f, 4.2f, 200.6f, 18f, 200.4f, 2.0f, 1, 1.7f, 0.7f, 2.4f),
                Body("beco 4", 12, 200, 2f, 15f, 200.3f, 21.5f, 200f, 1.3f, 0, 1.9f),
                Wall("reta final 2", 0, 215, 2.5f, -HW, 228f, -HW, 216f, 1, 0, 1.0f, 1, 2.4f), Wall("reta final 3", 0, 226, 2.5f, -HW, 239f, -HW, 227f, 1, 0, 1.0f, 2, 2.6f), Wall("reta final 4", 0, 237, 2.5f, HW, 250f, HW, 238f, -1, 0, 1.0f, 0, 2.6f),
            };
            foreach (var (n, u, d, tu, td, ty) in new[] { ("bifurcação 2 a", -0.4f, 141.0f, -0.2f, 143.6f, 1.5f), ("bifurcação 3", -14f, 174f, -14f, 180f, 0.6f), ("bifurcação 4 a", 8.4f, 199.0f, 8.2f, 201.6f, 1.5f) })
            {
                var l = new GameObject("Contraluz " + n) { layer = root.layer }.AddComponent<Light>(); l.transform.SetParent(root.transform, false); l.type = LightType.Spot; l.transform.position = P(u, d, ceilY - 0.5f); l.transform.rotation = Quaternion.LookRotation(P(tu, td, ty) - l.transform.position); l.spotAngle = 125f; l.innerSpotAngle = 50f; l.range = 10f; l.color = new Color(1f, 0.16f, 0.10f); l.shadows = LightShadows.None; l.enabled = false; UnityEngine.Rendering.Universal.LightExtensions.GetUniversalAdditionalLightData(l).renderingLayers = 3u; var k = w.First(q => q.name == n && !q.wall); k.back = l; k.backPower = 45f;
            }
            var cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx"); var so = new SerializedObject(sh);
            void Refs(string f, IEnumerable<Object> l) { var p = so.FindProperty(f); var a = l.ToList(); p.arraySize = a.Count; for (int i = 0; i < a.Count; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = a[i]; }
            so.FindProperty("director").objectReferenceValue = dir; so.FindProperty("player").objectReferenceValue = player; so.FindProperty("cube").objectReferenceValue = cube; so.FindProperty("maze").objectReferenceValue = mz; so.FindProperty("stride").floatValue = Stride; Refs("bodies", bodies); Refs("wallMaterials", walls); { var p = so.FindProperty("cycle"); p.arraySize = cycles.Count; for (int i = 0; i < cycles.Count; i++) p.GetArrayElementAtIndex(i).floatValue = cycles[i]; }
            { var p = so.FindProperty("walks"); p.arraySize = w.Count; for (int i = 0; i < w.Count; i++) { var q = p.GetArrayElementAtIndex(i); var k = w[i]; q.FindPropertyRelative("name").stringValue = k.name; foreach (var (f, v) in new[] { ("trigger", k.trigger), ("from", k.from), ("to", k.to), ("normal", k.normal) }) q.FindPropertyRelative(f).vector3Value = v; foreach (var (f, v) in new[] { ("radius", k.radius), ("delay", k.delay), ("speed", k.speed), ("height", k.height), ("flee", k.flee) }) q.FindPropertyRelative(f).floatValue = v; foreach (var (f, v) in new[] { ("chaseOnly", k.chaseOnly), ("wall", k.wall), ("upsideDown", k.upsideDown) }) q.FindPropertyRelative(f).boolValue = v; q.FindPropertyRelative("look").intValue = k.look; q.FindPropertyRelative("back").objectReferenceValue = k.back; q.FindPropertyRelative("backPower").floatValue = k.backPower; } }
            so.ApplyModifiedPropertiesWithoutUndo(); log.AppendLine($"{w.Count(k => !k.wall)} vultos, {w.Count(k => k.wall)} sombras de parede");
            { var fh = ds.FindProperty("fallHideObjects"); var l = new List<Object>(); for (int i = 0; i < fh.arraySize; i++) { var o = fh.GetArrayElementAtIndex(i).objectReferenceValue; if (o) l.Add(o); } l.Add(root); fh.arraySize = l.Count; for (int i = 0; i < l.Count; i++) fh.GetArrayElementAtIndex(i).objectReferenceValue = l[i]; ds.FindProperty("chaseLoopVolume").floatValue = 0.6f; /* era 0,9: a trilha engolia a respiração */ ds.ApplyModifiedPropertiesWithoutUndo(); }

            // ---------------- a respiração da criatura
            var br = beast.GetComponent<NightmareCreatureBreath>(); if (!br) br = beast.AddComponent<NightmareCreatureBreath>(); var bones = beast.GetComponentsInChildren<SkinnedMeshRenderer>(true).SelectMany(r => r.bones).Where(b => b).Distinct().ToList(); log.AppendLine("ossos: " + string.Join(", ", bones.Select(b => b.name)));
            Transform Bone(params string[] n) => n.Select(x => bones.FirstOrDefault(b => b.name.ToLower().EndsWith(x))).FirstOrDefault(b => b); var bs = new SerializedObject(br);
            foreach (var (f, o) in new (string, Object)[] { ("director", dir), ("maze", mz), ("listener", player), ("head", Bone("head")), ("chest", Bone("spine02", "spine2", "chest", "spine01", "spine1", "spine")), ("farLoop", AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "Nightmare_CreatureBreathFar.wav")), ("nearLoop", AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "Nightmare_CreatureBreathNear.wav")) }) { if (!o) log.AppendLine("ERRO falta " + f); bs.FindProperty(f).objectReferenceValue = o; }
            bs.FindProperty("farVolume").floatValue = 1f; bs.FindProperty("nearVolume").floatValue = 1f; bs.FindProperty("maxDistance").floatValue = 32f; bs.ApplyModifiedPropertiesWithoutUndo(); PrefabUtility.RecordPrefabInstancePropertyModifications(br);
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); log.AppendLine("cena salva");
        }
        static Material Keep(Material m, string p) { var e = AssetDatabase.LoadAssetAtPath<Material>(p); if (e) { e.shader = m.shader; e.CopyPropertiesFromMaterial(m); EditorUtility.SetDirty(e); return e; } AssetDatabase.CreateAsset(m, p); return m; }

        /// <summary>32 quadros da caminhada vista de lado (andando para a direita), branco no preto. Devolve a altura do modelo.</summary>
        internal static float Atlas(GameObject src, AnimationClip clip, string save)
        {
            var g = Object.Instantiate(src); g.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var sk = g.GetComponentsInChildren<SkinnedMeshRenderer>(); var hips = g.GetComponentsInChildren<Transform>().First(t => t.name.EndsWith("Hips")); var m = new Mesh(); int W = Cols * CW, H = Rows * CH; var px = new byte[W * H]; float tall = 0f; var frames = new List<List<Vector3[]>>(); var tris = sk.Select(s => s.sharedMesh.triangles).ToArray();
            for (int f = 0; f < Cols * Rows; f++)
            {
                clip.SampleAnimation(g, clip.length * f / (Cols * Rows)); var hp = hips.position; var l = new List<Vector3[]>();
                foreach (var s in sk) { s.BakeMesh(m, true); var mx = s.transform.localToWorldMatrix; var v = m.vertices.Select(q => mx.MultiplyPoint3x4(q) - new Vector3(hp.x, 0, hp.z)).ToArray(); l.Add(v); tall = Mathf.Max(tall, v.Max(q => q.y)); } frames.Add(l);
            }
            float k = CH / 2.0f * (1.75f / tall);   // célula = 2,0 m de altura para um corpo de 1,75 m
            for (int f = 0; f < frames.Count; f++) for (int s = 0; s < sk.Length; s++)
            {
                int ox = f % Cols * CW, oy = f / Cols * CH; var v = frames[f][s]; var t = tris[s]; Vector2 Q(int i) => new Vector2(CW / 2f + v[i].z * k, v[i].y * k);
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector2 a = Q(t[i]), b = Q(t[i + 1]), c = Q(t[i + 2]); float ar = (b.x - a.x) * (c.y - a.y) - (b.y - a.y) * (c.x - a.x); if (Mathf.Abs(ar) < 1e-5f) continue;
                    int x0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.x, b.x, c.x))), x1 = Mathf.Min(CW - 1, Mathf.CeilToInt(Mathf.Max(a.x, b.x, c.x))), y0 = Mathf.Max(0, Mathf.FloorToInt(Mathf.Min(a.y, b.y, c.y))), y1 = Mathf.Min(CH - 1, Mathf.CeilToInt(Mathf.Max(a.y, b.y, c.y)));
                    for (int y = y0; y <= y1; y++) for (int x = x0; x <= x1; x++) { float e0 = ((b.x - a.x) * (y - a.y) - (b.y - a.y) * (x - a.x)) / ar, e1 = ((c.x - b.x) * (y - b.y) - (c.y - b.y) * (x - b.x)) / ar, e2 = ((a.x - c.x) * (y - c.y) - (a.y - c.y) * (x - c.x)) / ar; if (e0 >= -0.01f && e1 >= -0.01f && e2 >= -0.01f) px[(oy + y) * W + ox + x] = 255; }
                }
            }
            Object.DestroyImmediate(g); Object.DestroyImmediate(m); var tx = new Texture2D(W, H, TextureFormat.RGB24, false); tx.SetPixels32(px.Select(b => new Color32(b, b, b, 255)).ToArray()); File.WriteAllBytes(save, tx.EncodeToPNG()); Object.DestroyImmediate(tx); AssetDatabase.ImportAsset(save);
            var im = (TextureImporter)AssetImporter.GetAtPath(save); im.sRGBTexture = false; im.npotScale = TextureImporterNPOTScale.None; im.mipmapEnabled = true; im.wrapMode = TextureWrapMode.Clamp; im.filterMode = FilterMode.Trilinear; im.maxTextureSize = 2048; im.textureCompression = TextureImporterCompression.CompressedHQ; im.SaveAndReimport(); return tall;
        }
    }
}
