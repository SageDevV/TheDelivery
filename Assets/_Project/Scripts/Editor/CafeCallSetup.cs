using System.IO;
using System.Linq;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.UI;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// LIGAÇÃO PARA A MARINA (Ato 1, 2026-11-30): o celular da mesa da Clear (CafeteriaFinish/Tables/Phone) vira
    /// interativo (DeadPhone, "Ligar para a Marina"), a cena ganha a tela do celular (PhoneOrderCutscene) e os textos
    /// (pensamento do objetivo, a conversa ao telefone, o pensamento depois). Marcador Temp/CafeCallSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeCallSetup
    {
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";
        private const string SfxDir = "Assets/_Project/SoundEffects/";
        private static double next;

        static CafeCallSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/CafeCallSetup.pending")) return;
            File.Delete("Temp/CafeCallSetup.pending"); Run();
        };

        private static ThoughtData Thought(string path, params string[] lines)
        {
            var t = AssetDatabase.LoadAssetAtPath<ThoughtData>(path);
            if (t == null) { t = ScriptableObject.CreateInstance<ThoughtData>(); AssetDatabase.CreateAsset(t, path); }
            var so = new SerializedObject(t); var arr = so.FindProperty("lines"); arr.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("text").stringValue = lines[i];
                e.FindPropertyRelative("duration").floatValue = 0f;
                e.FindPropertyRelative("delay").floatValue = i == 0 ? 0.4f : 0.2f;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(t);
            return t;
        }

        private static DialogueData Dialogue(string path, params (string who, string text)[] lines)
        {
            var d = AssetDatabase.LoadAssetAtPath<DialogueData>(path);
            if (d == null) { d = ScriptableObject.CreateInstance<DialogueData>(); AssetDatabase.CreateAsset(d, path); }
            var so = new SerializedObject(d); var arr = so.FindProperty("lines"); arr.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                var e = arr.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("speaker").stringValue = lines[i].who;
                e.FindPropertyRelative("text").stringValue = lines[i].text;
                e.FindPropertyRelative("extraHold").floatValue = 0f;
                e.FindPropertyRelative("sfx").objectReferenceValue = null;
            }
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(d);
            return d;
        }

        [MenuItem("Tools/The Delivery/Ato 1 - Ligação para a Marina")]
        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            const string me = "Você (Clear)";
            var callThought = Thought("Assets/_Project/ScriptableObjects/Thoughts/Thought_Act1-CallMarina.asset",
                "Ainda dá tempo de estudar com alguém...",
                "Vou ligar pra Marina e chamar ela pra cá.");
            var afterThought = Thought("Assets/_Project/ScriptableObjects/Thoughts/Thought_Act1-AfterCall.asset",
                CafeWaitSetup.AfterCallText);   // (2026-12-22) ela anda livre até a Marina chegar
            var call = Dialogue("Assets/_Project/ScriptableObjects/Dialogues/Dialogue_Act1-Call.asset",
                ("Marina", "Alô? Clear?"),
                (me, "Oi, Marina! Tô aqui no Grão do Porto. Tá livre agora?"),
                ("Marina", "Tô saindo da aula agora. Por quê?"),
                (me, "Vem tomar um café comigo? A gente aproveita e revisa pra prova de algoritmos."),
                ("Marina", "Fechou! Vou pegar o ônibus, chego rapidinho."),
                (me, "Te espero aqui. Beijo!"));
            AssetDatabase.SaveAssets();
            log.AppendLine("Textos: Thought_Act1-CallMarina, Thought_Act1-AfterCall, Dialogue_Act1-Call.");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                var dir = all.Select(t => t.GetComponent<Act1Director>()).FirstOrDefault(c => c != null);
                var phoneT = all.FirstOrDefault(t => t.name == "Phone" && t.parent != null && t.parent.name == "Tables");
                if (dir == null || phoneT == null) { log.AppendLine($"FALTANDO: diretor={dir != null} celular={phoneT != null}"); return; }

                // o celular da mesa: interativo
                var dp = phoneT.GetComponent<DeadPhone>(); if (dp == null) dp = phoneT.gameObject.AddComponent<DeadPhone>();
                var dso = new SerializedObject(dp);
                dso.FindProperty("interactionPrompt").stringValue = "Pegar o celular";   // (2026-12-21) a ligação é pelo inventário (Usar)
                dso.ApplyModifiedPropertiesWithoutUndo();
                var bc = phoneT.GetComponent<BoxCollider>(); if (bc == null) bc = phoneT.gameObject.AddComponent<BoxCollider>();
                var mf = phoneT.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null)
                {
                    var b = mf.sharedMesh.bounds;
                    bc.center = b.center + Vector3.up * 0.03f;
                    bc.size = Vector3.Max(b.size + new Vector3(0.08f, 0.08f, 0.08f), new Vector3(0.18f, 0.08f, 0.22f));
                }
                log.AppendLine($"Celular: DeadPhone + BoxCollider em {phoneT.name}.");

                // a tela do celular: no mesmo Canvas do aviso de levantar
                var so = new SerializedObject(dir);
                var prompt = so.FindProperty("standUpPrompt").objectReferenceValue as GameObject;
                Canvas canvas = prompt != null ? prompt.GetComponentInParent<Canvas>(true) : null;
                if (canvas != null) canvas = canvas.rootCanvas;
                if (canvas == null) canvas = all.Select(t => t.GetComponent<Canvas>()).FirstOrDefault(c => c != null && c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay);
                PhoneOrderCutscene cut = null;
                if (canvas != null)
                {
                    var ovT = canvas.transform.Find("CallPhoneOverlay");
                    var ov = ovT != null ? ovT.gameObject : new GameObject("CallPhoneOverlay", typeof(RectTransform));
                    ov.transform.SetParent(canvas.transform, false);
                    var rt = (RectTransform)ov.transform;
                    rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
                    rt.SetAsLastSibling();
                    cut = ov.GetComponent<PhoneOrderCutscene>(); if (cut == null) cut = ov.AddComponent<PhoneOrderCutscene>();
                    if (ov.GetComponent<CanvasGroup>() == null) ov.AddComponent<CanvasGroup>();
                    var cso = new SerializedObject(cut);
                    cso.FindProperty("roundedSprite").objectReferenceValue = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
                    cso.FindProperty("circleSprite").objectReferenceValue = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
                    cso.FindProperty("font").objectReferenceValue = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>("Assets/Imports/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF.asset");
                    var taps = cso.FindProperty("tapClips"); taps.arraySize = 3;
                    for (int i = 0; i < 3; i++) taps.GetArrayElementAtIndex(i).objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>($"{SfxDir}PhoneTap_{i + 1:00}.wav");
                    cso.FindProperty("clock").stringValue = "17:52";
                    cso.ApplyModifiedPropertiesWithoutUndo();
                    ov.SetActive(false);
                    log.AppendLine($"Tela do celular: CallPhoneOverlay em {canvas.name}.");
                }
                else log.AppendLine("SEM Canvas overlay: a ligação fica só com a conversa.");

                so.FindProperty("marinaCallPhone").objectReferenceValue = dp;
                so.FindProperty("callCutscene").objectReferenceValue = cut;
                so.FindProperty("callMarinaThought").objectReferenceValue = callThought;
                so.FindProperty("callDialogue").objectReferenceValue = call;
                so.FindProperty("afterCallThought").objectReferenceValue = afterThought;
                so.FindProperty("callRingback").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "PhoneDialRing.wav");
                so.FindProperty("callPocketSound").objectReferenceValue = AssetDatabase.LoadAssetAtPath<AudioClip>(SfxDir + "ClearClothRustle_02.wav");
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine("Act1Director: campos da ligação preenchidos.");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/CafeCallSetup.txt", log.ToString());
                Debug.Log("[CafeCallSetup] " + log);
            }
        }
    }
}
