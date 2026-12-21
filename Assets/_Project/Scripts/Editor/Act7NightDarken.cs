using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act7;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-20 — pedido do usuário para o Ato 7:
    /// 1. "no ferro velho ... retire as luzes amarelas suspensas": sai o refletor de preenchimento que flutuava sem poste
    ///    na entrada do pátio (RefletorPatioEntrada) e as 3 luminárias penduradas do galpão (DP_ShedLamp + LuzGalpaoA/B/C).
    ///    Os construtores (Act7SlumsBuilder / Act7DepotDressing) também deixaram de criá-las.
    /// 2. "reduza a iluminação do cenário ... o ambiente está com muita luz mesmo sendo durante uma noite": lua, ambiente,
    ///    névoa de distância, reflexo e céu mais escuros; luzes do cenário × <see cref="WorldLightScale"/>. Ficam de fora o
    ///    isqueiro e o corpo da Clear (criados em jogo), luzes de rosto/orientação dos diálogos e as luzes que scripts
    ///    acendem com valores próprios (cutscene da batida, fogo do carro, faíscas, sinalizadores de portão/teclado/caixa).
    ///    O interior da delegacia também fica como está (refúgio iluminado — "Luz... luz de verdade").
    ///    A névoa iluminada e a rasteira escurecem em <see cref="ActVolumetricFogSetup"/> (valores do Ato 7).
    /// Idempotente: cada luz guarda a intensidade original em <see cref="Act7NightGradeMark"/> (intensidade = original × fator),
    /// então pode rodar de novo depois de qualquer construtor — luz nova entra com o valor atual como original.
    /// Marcador Temp/Act7NightDarken.pending (conteúdo "dry" = só relatório) → Temp/Act7NightDarken.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7NightDarken
    {
        private const string Marker = "Temp/Act7NightDarken.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";

        // ---- noite do Ato 7 (2026-12-20). Act7SceneSetup usa estes mesmos números ao remontar o ato.
        public const float WorldLightScale = 0.6f;
        public const float MoonIntensity = 0.22f;                                    // era 0,42
        public static readonly Color Ambient = new Color(0.024f, 0.034f, 0.055f);    // era (0,040; 0,056; 0,092)
        public static readonly Color FogColor = new Color(0.017f, 0.023f, 0.036f);   // era (0,028; 0,038; 0,058)
        public const float ReflectionIntensity = 0.09f;                              // era 0,14
        public const float SkyExposure = 0.22f;                                      // era 0,34

        private static readonly string[] DepotRemove = { "RefletorPatioEntrada", "LuzGalpaoA", "LuzGalpaoB", "LuzGalpaoC", "DP_ShedLamp" };
        private static readonly string[] KeepNames = { "DialogueFaceLight", "Orientation", "Orientacao", "Capture key" };
        // interior da delegacia: é o refúgio "Luz... luz de verdade" da Clear — o contraste com a rua escura é o ponto da cena
        private static readonly string[] KeepUnder = { "Delegacia_Interior" };
        // scripts que acendem as próprias luzes com valores fixos (escalar a luz na cena não adiantaria)
        private static readonly string[] SelfDrivenTypes =
            { "Act7CrashCutscene", "Act7VehicleFireFX", "Act7LiveWireHazard", "Act7CityAtmosphereFX", "Act7ElectricGate", "Act7GateKeypad", "Act7PowerBox" };

        static Act7NightDarken() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            bool dry = File.ReadAllText(Marker).Trim() == "dry";
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log, dry); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/Act7NightDarken.txt", log.ToString());
        }

        private static string PathOf(Transform t)
        {
            var sb = new StringBuilder(t.name);
            for (var p = t.parent; p != null; p = p.parent) sb.Insert(0, p.name + "/");
            return sb.ToString();
        }

        private static void Run(StringBuilder log, bool dry)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool openedHere = !(scene.IsValid() && scene.isLoaded);
            if (openedHere) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var prev = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);
                RemoveDepotLights(scene, log, dry);
                ApplyAtmosphere(scene, log, dry);
                ApplyWorldLights(scene, log, dry);
                if (!dry)
                {
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    AssetDatabase.SaveAssets();
                }
            }
            finally
            {
                if (prev.IsValid() && prev.isLoaded && prev != scene) SceneManager.SetActiveScene(prev);
                if (openedHere) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static bool InDepot(Vector3 p) => p.x > 15f && p.x < 95f && p.z > 255f && p.z < 347f;

        public static void RemoveDepotLights(Scene scene, StringBuilder log, bool dry)
        {
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            var targets = all.Where(t => DepotRemove.Any(n => t.name == n || t.name.StartsWith(n + " ")) && InDepot(t.position)).ToList();
            targets = targets.Where(t => !targets.Any(o => o != t && t.IsChildOf(o))).ToList();
            var doomed = new HashSet<Object>();
            foreach (var t in targets)
                foreach (var c in t.GetComponentsInChildren<Component>(true)) { if (c == null) continue; doomed.Add(c); doomed.Add(c.gameObject); }
            if (targets.Count > 0)
                foreach (var mb in all.SelectMany(t => t.GetComponents<MonoBehaviour>()).Where(m => m != null && !doomed.Contains(m)))
                {
                    var so = new SerializedObject(mb);
                    var it = so.GetIterator();
                    bool changed = false;
                    while (it.Next(true))
                    {
                        if (it.propertyType != SerializedPropertyType.ObjectReference || it.objectReferenceValue == null || !doomed.Contains(it.objectReferenceValue)) continue;
                        log.AppendLine($"  referência zerada: {PathOf(mb.transform)} {mb.GetType().Name}.{it.propertyPath} → {it.objectReferenceValue.name}");
                        if (!dry) { it.objectReferenceValue = null; changed = true; }
                    }
                    if (changed) so.ApplyModifiedPropertiesWithoutUndo();
                }
            foreach (var t in targets)
            {
                var l = t.GetComponentInChildren<Light>(true);
                log.AppendLine($"  {(dry ? "sairia" : "removida")}: {PathOf(t)} ({t.position.x:0.0}, {t.position.y:0.0}, {t.position.z:0.0})" +
                               (l != null ? $" luz #{ColorUtility.ToHtmlStringRGB(l.color)} int {l.intensity:0.##} alcance {l.range:0.#}" : " luminária"));
                if (!dry) Object.DestroyImmediate(t.gameObject);
            }
            log.AppendLine($"ferro-velho: {targets.Count} luzes/luminárias suspensas {(dry ? "a remover" : "removidas")}");
        }

        public static void ApplyAtmosphere(Scene scene, StringBuilder log, bool dry)
        {
            Color oldFog = RenderSettings.fogColor;
            log.AppendLine($"ambiente {RenderSettings.ambientLight} → {Ambient} | névoa {oldFog} → {FogColor} | reflexo {RenderSettings.reflectionIntensity:0.###} → {ReflectionIntensity}");
            if (!dry) { RenderSettings.ambientLight = Ambient; RenderSettings.fogColor = FogColor; RenderSettings.reflectionIntensity = ReflectionIntensity; }
            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Exposure"))
            {
                log.AppendLine($"céu {sky.name} exposição {sky.GetFloat("_Exposure"):0.###} → {SkyExposure}");
                if (!dry) { sky.SetFloat("_Exposure", SkyExposure); EditorUtility.SetDirty(sky); }
            }
            var moon = RenderSettings.sun;
            if (moon != null)
            {
                log.AppendLine($"lua {moon.name} {moon.intensity:0.###} → {MoonIntensity}");
                if (!dry) moon.intensity = MoonIntensity;
            }
            foreach (var cam in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Camera>(true)))
                if (cam.clearFlags == CameraClearFlags.SolidColor && Vector4.Distance(cam.backgroundColor, oldFog) < 0.004f)
                {
                    log.AppendLine($"  fundo da câmera {PathOf(cam.transform)} segue a névoa");
                    if (!dry) cam.backgroundColor = FogColor;
                }
        }

        public static void ApplyWorldLights(Scene scene, StringBuilder log, bool dry)
        {
            var roots = scene.GetRootGameObjects();
            var selfDriven = new HashSet<Light>();
            foreach (var mb in roots.SelectMany(g => g.GetComponentsInChildren<MonoBehaviour>(true)).Where(m => m != null && SelfDrivenTypes.Contains(m.GetType().Name)))
            {
                var it = new SerializedObject(mb).GetIterator();
                while (it.Next(true))
                    if (it.propertyType == SerializedPropertyType.ObjectReference && it.objectReferenceValue is Light l) selfDriven.Add(l);
            }
            int n = 0, moonOrSun = 0, player = 0, keep = 0, inside = 0, driven = 0, multi = 0;
            float before = 0f, after = 0f;
            foreach (var l in roots.SelectMany(g => g.GetComponentsInChildren<Light>(true)))
            {
                if (l.type == LightType.Directional) { moonOrSun++; continue; }
                if (l.GetComponentInParent<Player.PlayerController>(true) != null) { player++; continue; }
                if (KeepNames.Any(k => l.name.Contains(k))) { keep++; continue; }
                if (KeepUnder.Any(k => PathOf(l.transform).Contains("/" + k + "/"))) { inside++; continue; }
                if (selfDriven.Contains(l)) { driven++; continue; }
                if (l.GetComponents<Light>().Length > 1) { multi++; log.AppendLine($"  2+ luzes no mesmo objeto, fica: {PathOf(l.transform)}"); continue; }
                var mark = l.GetComponent<Act7NightGradeMark>();
                float original = mark != null && Mathf.Abs(l.intensity - mark.originalIntensity * mark.appliedScale) <= 0.001f + 0.001f * Mathf.Abs(l.intensity)
                    ? mark.originalIntensity
                    : l.intensity;   // luz nova (ou mexida por um construtor depois): o valor atual é o original
                before += l.intensity; after += original * WorldLightScale;
                if (!dry)
                {
                    if (mark == null) mark = l.gameObject.AddComponent<Act7NightGradeMark>();
                    mark.originalIntensity = original;
                    mark.appliedScale = WorldLightScale;
                    l.intensity = original * WorldLightScale;
                }
                n++;
            }
            log.AppendLine($"luzes do cenário: {n} × {WorldLightScale} (soma {before:0} → {after:0}) | fora: direcional {moonOrSun}, Clear {player}, rosto/orientação {keep}, interior da delegacia {inside}, controladas por script {driven}, duplas {multi}");
        }
    }
}
