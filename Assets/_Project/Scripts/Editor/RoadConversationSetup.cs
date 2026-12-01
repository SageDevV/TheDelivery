using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.AI;
using TheDelivery.FX;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// DUPLAS CONVERSANDO NO INTERLÚDIO (2026-11-30). Importa os 4 NPCs da Meshy (NPC8 estivador, NPC9 lojista, NPC10
    /// estudante, NPC11 moça de jaqueta jeans — FBX com Idle + 2 clipes de conversa cada), monta um Animator com um estado
    /// por clipe e põe duas duplas na calçada, de frente uma para a outra diante de uma fachada: a dupla 1 no trecho D
    /// (longe do beco do estranho) e a dupla 2 no trecho C, antes do ponto de ônibus. <see cref="StreetConversation"/>
    /// alterna a fala e vira as cabeças para a Clear; <see cref="NightfallCurfew"/> tira todos da rua com a noite.
    /// FBX de origem: Temp/NpcSource/NPCn/NPCn_Talk.fbx (copiados para Assets/_Project/Models/NPCn).
    /// Marcador Temp/RoadConversationSetup.pending → Temp/RoadConversationSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class RoadConversationSetup
    {
        private const string ScenePath = "Assets/Scenes/Road.unity";
        private static double next;
        static RoadConversationSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/RoadConversationSetup.pending")) return;
            File.Delete("Temp/RoadConversationSetup.pending"); Run();
        };

        private static string Clean(string clip) => clip.Contains("|") ? clip.Substring(clip.LastIndexOf('|') + 1) : clip;

        /// <summary>Importa o NPC (Generic, clipes em loop, material URP) e cria o Animator com um estado por clipe.</summary>
        private static (string path, AnimatorController ctrl, string[] states) Prepare(string name, StringBuilder log)
        {
            string dir = $"Assets/_Project/Models/{name}";
            string path = $"{dir}/{name}_Talk.fbx";
            if (!AssetDatabase.IsValidFolder(dir)) AssetDatabase.CreateFolder("Assets/_Project/Models", name);
            string src = $"Temp/NpcSource/{name}/{name}_Talk.fbx";
            if (!File.Exists(path) && File.Exists(src)) { File.Copy(src, path); AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport); }
            var importer = AssetImporter.GetAtPath(path) as ModelImporter;
            if (importer == null) { log.AppendLine($"{name}: FALTA {path}"); return (null, null, null); }
            importer.animationType = ModelImporterAnimationType.Generic;
            importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            var clips = (importer.clipAnimations.Length > 0 ? importer.clipAnimations : importer.defaultClipAnimations);
            foreach (var c in clips) { c.loopTime = true; c.name = Clean(c.name); }
            importer.clipAnimations = clips;
            importer.SaveAndReimport();
            RoadPedestrianSetup.AssignMaterial(name, path, importer);

            var anims = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview__")).ToArray();
            string ctrlPath = $"{dir}/{name}_Talk.controller";
            var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(ctrlPath) ?? AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
            var sm = ctrl.layers[0].stateMachine;
            foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
            foreach (var clip in anims)
            {
                var st = sm.AddState(clip.name); st.motion = clip;
                if (clip.name == "Idle") sm.defaultState = st;
            }
            EditorUtility.SetDirty(ctrl); AssetDatabase.SaveAssets();
            log.AppendLine($"{name}: clipes [{string.Join(", ", anims.Select(c => c.name))}]");
            return (path, ctrl, anims.Select(c => c.name).ToArray());
        }

        private static Vector3 Grounded(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 5f, Vector3.down, out RaycastHit hit, 20f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        private static GameObject Spawn(string name, (string path, AnimatorController ctrl, string[] states) prep, Transform parent, Vector3 pos, Vector3 face, NightfallController nf)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(prep.path);
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, parent.gameObject.scene);
            go.name = name; go.transform.SetParent(parent, true);
            go.transform.SetPositionAndRotation(Grounded(pos), Quaternion.LookRotation(Vector3.ProjectOnPlane(face, Vector3.up), Vector3.up));
            var an = go.GetComponent<Animator>(); if (an == null) an = go.AddComponent<Animator>();
            an.runtimeAnimatorController = prep.ctrl; an.applyRootMotion = false; an.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
            var cur = go.AddComponent<NightfallCurfew>();
            var cso = new SerializedObject(cur); cso.FindProperty("nightfall").objectReferenceValue = nf; cso.ApplyModifiedPropertiesWithoutUndo();
            return go;
        }

        private static void Pair(string label, Transform facade, Transform root, NightfallController nf,
            (string, GameObject, string[], string[], string) A, (string, GameObject, string[], string[], string) B, StringBuilder log)
        {
            Vector3 n = facade.forward, t = facade.right;
            Vector3 c = facade.position + n * 0.9f;
            var g = new GameObject(label).transform; g.SetParent(root, false); g.position = Grounded(c);
            Vector3 fa = Quaternion.AngleAxis(-22f, Vector3.up) * t, fb = Quaternion.AngleAxis(22f, Vector3.up) * -t;
            // as duas viradas um pouco para a rua (o "U" de quem conversa na calçada)
            if (Vector3.Dot(fa, n) < 0f) fa = Quaternion.AngleAxis(44f, Vector3.up) * fa;
            if (Vector3.Dot(fb, n) < 0f) fb = Quaternion.AngleAxis(-44f, Vector3.up) * fb;
            A.Item2.transform.SetParent(g, true); B.Item2.transform.SetParent(g, true);
            A.Item2.transform.SetPositionAndRotation(Grounded(c - t * 0.5f), Quaternion.LookRotation(fa));
            B.Item2.transform.SetPositionAndRotation(Grounded(c + t * 0.5f), Quaternion.LookRotation(fb));
            var conv = g.gameObject.AddComponent<StreetConversation>();
            var so = new SerializedObject(conv);
            void SetMember(string prop, (string, GameObject, string[], string[], string) m)
            {
                var p = so.FindProperty(prop);
                p.FindPropertyRelative("animator").objectReferenceValue = m.Item2.GetComponent<Animator>();
                var tk = p.FindPropertyRelative("talkStates"); tk.arraySize = m.Item3.Length; for (int i = 0; i < m.Item3.Length; i++) tk.GetArrayElementAtIndex(i).stringValue = m.Item3[i];
                var ls = p.FindPropertyRelative("listenStates"); ls.arraySize = m.Item4.Length; for (int i = 0; i < m.Item4.Length; i++) ls.GetArrayElementAtIndex(i).stringValue = m.Item4[i];
                p.FindPropertyRelative("phoneState").stringValue = m.Item5 ?? "";
            }
            SetMember("a", A); SetMember("b", B);
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine($"{label}: diante de {facade.name} em {facade.position:F1} (calçada {g.position:F1})");
        }

        public static void Run()
        {
            var log = new StringBuilder();
            var p8 = Prepare("NPC8", log); var p9 = Prepare("NPC9", log); var p10 = Prepare("NPC10", log); var p11 = Prepare("NPC11", log);
            if (p8.path == null || p9.path == null || p10.path == null || p11.path == null) { File.WriteAllText("Temp/RoadConversationSetup.txt", log.ToString()); return; }

            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var old in scene.GetRootGameObjects().Where(g => g.name == "RoadConversations")) Object.DestroyImmediate(old);
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var nf = all.Select(t => t.GetComponent<NightfallController>()).FirstOrDefault(x => x != null);
                var jd = all.Select(t => t.GetComponent<JourneyDirector>()).FirstOrDefault(x => x != null);
                Transform lean = null;
                if (jd != null) lean = new SerializedObject(jd).FindProperty("leaningActor").objectReferenceValue as Transform;
                Vector3 leanPos = lean != null ? lean.position : new Vector3(9999, 0, 9999);
                var facades = all.Where(t => t.parent != null && t.parent.name == "Facades" && t.gameObject.activeInHierarchy
                                             && (t.name.StartsWith("Shop_") || t.name == "Shutter")).ToArray();
                // dupla 1: trecho D (z 92,7..104 é a pista), longe do beco do estranho
                var fD = facades.Where(f => f.position.x > -140f && f.position.x < -50f && (f.position.z < 92f || f.position.z > 105f) && Mathf.Abs(f.position.z - 98f) < 12f)
                                .Where(f => Vector3.Distance(f.position, leanPos) > 20f)
                                .OrderByDescending(f => Vector3.Distance(f.position, leanPos)).FirstOrDefault();
                // dupla 2: trecho C (x -33,3..-21,9 é a pista), antes do ponto de ônibus (z 288..318)
                var fC = facades.Where(f => f.position.z > 230f && f.position.z < 282f && (f.position.x < -34f || f.position.x > -21f) && Mathf.Abs(f.position.x + 27.6f) < 10f)
                                .Where(f => Vector3.Distance(f.position, leanPos) > 20f)
                                .OrderBy(f => Mathf.Abs(f.position.z - 262f)).FirstOrDefault();
                log.AppendLine($"fachadas candidatas: {facades.Length}; estranho em {leanPos:F1}");
                var root = new GameObject("RoadConversations").transform;
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);
                string[] S(params string[] s) => s;
                if (fD != null)
                {
                    var a = Spawn("NPC8_Estivador", p8, root, fD.position, fD.forward, nf);
                    var b = Spawn("NPC9_Lojista", p9, root, fD.position, fD.forward, nf);
                    Pair("Conversa_D", fD, root, nf,
                        ("NPC8", a, S("Talk_with_Hands_Open", "Talk_Passionately"), S("Idle"), null),
                        ("NPC9", b, S("Talk_with_Left_Hand_on_Hip"), S("Listening_Gesture", "Idle"), null), log);
                }
                else log.AppendLine("SEM fachada no trecho D para a dupla 1");
                if (fC != null)
                {
                    var a = Spawn("NPC10_Estudante", p10, root, fC.position, fC.forward, nf);
                    var b = Spawn("NPC11_Moca", p11, root, fC.position, fC.forward, nf);
                    Pair("Conversa_C", fC, root, nf,
                        ("NPC10", a, S("Talk_with_Right_Hand_Open"), S("Listening_Gesture", "Idle"), null),
                        ("NPC11", b, S("Talk_with_Left_Hand_Raised"), S("Idle"), "Phone_Conversation"), log);
                }
                else log.AppendLine("SEM fachada no trecho C para a dupla 2");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/RoadConversationSetup.txt", log.ToString());
                Debug.Log("[RoadConversationSetup] " + log);
            }
        }
    }
}
