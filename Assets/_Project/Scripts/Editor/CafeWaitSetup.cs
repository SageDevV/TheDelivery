using System.IO;
using System.Linq;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ESPERA PELA MARINA (Ato 1, 2026-12-22, pedido): depois da ligação a Clear anda livre pela cafeteria, sem precisar
    /// ficar parada na mesa. Ajusta os textos: o pensamento depois de desligar deixa de mandar "esperar na mesa", e um
    /// pensamento novo chama a Clear de volta quando a Marina entra (o <c>sitDownThought</c> do Act1Director, que estava
    /// vazio). Marcador <c>Temp/CafeWaitSetup.pending</c>; log em <c>Temp/CafeWaitSetup.txt</c>.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeWaitSetup
    {
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";
        private const string Marker = "Temp/CafeWaitSetup.pending";
        public const string AfterCallText = "Ela tá vindo. Até ela chegar, dá pra dar uma volta por aqui.";
        public const string SitText = "A Marina chegou. Vou sentar com ela.";
        private static double next;

        static CafeWaitSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists(Marker)) return;
            File.Delete(Marker); Run();
        };

        private static ThoughtData Thought(string path, string text)
        {
            var t = AssetDatabase.LoadAssetAtPath<ThoughtData>(path);
            if (t == null) { t = ScriptableObject.CreateInstance<ThoughtData>(); AssetDatabase.CreateAsset(t, path); }
            var so = new SerializedObject(t); var arr = so.FindProperty("lines"); arr.arraySize = 1;
            var e = arr.GetArrayElementAtIndex(0);
            e.FindPropertyRelative("text").stringValue = text;
            e.FindPropertyRelative("duration").floatValue = 0f;
            e.FindPropertyRelative("delay").floatValue = 0.4f;
            so.ApplyModifiedPropertiesWithoutUndo(); EditorUtility.SetDirty(t);
            return t;
        }

        [MenuItem("Tools/The Delivery/Ato 1 - Espera livre pela Marina")]
        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            Thought("Assets/_Project/ScriptableObjects/Thoughts/Thought_Act1-AfterCall.asset", AfterCallText);
            var sit = Thought("Assets/_Project/ScriptableObjects/Thoughts/Thought_Act1-SitWithMarina.asset", SitText);
            AssetDatabase.SaveAssets();
            log.AppendLine($"Thought_Act1-AfterCall: \"{AfterCallText}\"");
            log.AppendLine($"Thought_Act1-SitWithMarina: \"{SitText}\"");

            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var dir = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Act1Director>(true)).FirstOrDefault();
                if (dir == null) { log.AppendLine("FALTANDO: Act1Director na cena"); return; }
                var so = new SerializedObject(dir);
                so.FindProperty("sitDownThought").objectReferenceValue = sit;
                so.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"Act1Director.sitDownThought = Thought_Act1-SitWithMarina (nudge {so.FindProperty("sitNudgeDelay").floatValue:0.#} s, repete a cada {so.FindProperty("callReminderInterval").floatValue:0.#} s; Marina chega {so.FindProperty("marinaArrivalDelay").floatValue:0.#} s depois)");
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena salva");
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/CafeWaitSetup.txt", log.ToString());
                Debug.Log("[CafeWaitSetup] " + log);
            }
        }
    }
}
