using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// O KILLER APARECE MAIS ADIANTE (Prólogo, 18/12/2026; pedido: "o killer deve spawnar um pouco mais à frente, e não
    /// tão cedo"). O rosnado (growlPoint do diretor) era a ~45 m do início da caminhada (fim da zona 1) — o killer vinha
    /// cedo demais. Agora o rosnado fica a <see cref="GrowlFromSpawn"/> m do spawnPoint, já na zona 2, e o ponto onde o
    /// killer nasce (creatureSpawnPoint) vai junto, MANTENDO a distância atrás dela que já tinha. Idempotente (posição
    /// absoluta pela distância ao spawn, no eixo spawn→beira). Confere se o killer não nasce dentro de algum objeto.
    /// Marcador: Temp/NightmareGrowlMove.pending → Temp/NightmareGrowlMove.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareGrowlMoveSetup
    {
        private const string Marker = "Temp/NightmareGrowlMove.pending";
        private const string Report = "Temp/NightmareGrowlMove.txt";
        private const string ScenePath = "Assets/Scenes/Nightmare.unity";
        private const float GrowlFromSpawn = 75f;   // era ~45 m

        static NightmareGrowlMoveSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isCompiling || EditorApplication.isPlayingOrWillChangePlaymode) return;
            File.Delete(Marker);
            Run();
        }

        [MenuItem("Tools/The Delivery/Nightmare - Killer aparece mais adiante")]
        public static void Run()
        {
            var log = new StringBuilder();
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !(scene.IsValid() && scene.isLoaded);
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var director = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<NightmareDirector>(true)).FirstOrDefault();
                if (director == null) { log.AppendLine("diretor não encontrado"); return; }
                var so = new SerializedObject(director);
                Transform T(string n) => so.FindProperty(n).objectReferenceValue as Transform;
                Transform spawn = T("spawnPoint"), growl = T("growlPoint"), cspawn = T("creatureSpawnPoint"), abyss = T("abyssPoint");
                if (spawn == null || growl == null || abyss == null) { log.AppendLine("spawn/rosnado/beira ausentes"); return; }

                Vector3 axis = abyss.position - spawn.position; axis.y = 0f; axis.Normalize();
                float Along(Vector3 p) => Vector3.Dot(p - spawn.position, axis);
                float oldGrowl = Along(growl.position);
                float behind = cspawn != null ? oldGrowl - Along(cspawn.position) : 0f;
                // distância atrás dela que o killer já tinha (idempotente: na 2ª execução ela é a mesma)
                log.AppendLine($"antes: rosnado a {oldGrowl:0.0} m do início; killer nasce {behind:0.0} m atrás dela (a {oldGrowl - behind:0.0} m do início)");

                Vector3 g = growl.position; g += axis * (GrowlFromSpawn - oldGrowl);
                Undo.RecordObject(growl, "growl"); growl.position = g;
                if (cspawn != null)
                {
                    Vector3 c = cspawn.position; c += axis * ((GrowlFromSpawn - behind) - Along(c));
                    Undo.RecordObject(cspawn, "cspawn"); cspawn.position = c;
                    // nasce dentro de algo? (cápsula do tamanho dela, acima do piso)
                    var hits = Physics.OverlapCapsule(c + Vector3.up * 0.6f, c + Vector3.up * 1.9f, 0.45f, ~0, QueryTriggerInteraction.Ignore)
                        .Select(h => h.name).Distinct().ToArray();
                    log.AppendLine($"killer nasce em z {c.z:0.0} — colisores em volta: {(hits.Length == 0 ? "nenhum" : string.Join(", ", hits))}");
                }
                var gh = Physics.OverlapCapsule(g + Vector3.up * 0.6f, g + Vector3.up * 1.6f, 0.35f, ~0, QueryTriggerInteraction.Ignore).Select(h => h.name).Distinct().ToArray();
                log.AppendLine($"depois: rosnado a {Along(growl.position):0.0} m do início (z {growl.position.z:0.0}); colisores no ponto: {(gh.Length == 0 ? "nenhum" : string.Join(", ", gh))}");
                log.AppendLine($"fuga: {Vector3.Distance(new Vector3(growl.position.x, 0, growl.position.z), new Vector3(abyss.position.x, 0, abyss.position.z)):0} m até a beira");

                EditorUtility.SetDirty(growl); if (cspawn != null) EditorUtility.SetDirty(cspawn);
                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena salva");
            }
            finally
            {
                if (openedHere) EditorSceneManager.CloseScene(scene, removeScene: true);
                log.AppendLine("FIM");
                File.WriteAllText(Report, log.ToString());
                Debug.Log("[NightmareGrowlMoveSetup]\n" + log);
            }
        }
    }
}
