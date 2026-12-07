using System.Globalization;
using System.IO;
using System.Linq;
using TheDelivery.Act6;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Fotos de INSPEÇÃO da cena Highway no Editor (2026-12-01) — não é evidência de jogo. Temp/HwyShots.pending com linhas
    /// "lugar|saída.png|px,py,pz|tx,ty,tz|fov|luz" (posições LOCAIS ao objeto "lugar", ex.: Condominio_Mirante).
    /// luz = 1 acende uma luz de inspeção (a cena é noite) além das luzes da cena; 0 = só as da cena.
    /// Renderiza 1600×900 com uma câmera temporária; não salva a cena.
    /// </summary>
    [InitializeOnLoad]
    public static class HighwayInspectShots
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private static double next;

        static HighwayInspectShots() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists("Temp/HwyShots.pending")) return;
            var lines = File.ReadAllLines("Temp/HwyShots.pending"); File.Delete("Temp/HwyShots.pending");
            var log = new System.Text.StringBuilder();
            Run(lines, log);
            File.WriteAllText("Temp/HwyShots.done", log.Length > 0 ? log.ToString() : "ok");
        };

        private static Vector3 V(string s) { var p = s.Split(','); return new Vector3(F(p[0]), F(p[1]), F(p[2])); }
        private static float F(string s) => float.Parse(s.Trim(), CultureInfo.InvariantCulture);

        private static void Run(string[] lines, System.Text.StringBuilder log = null)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var prevActive = SceneManager.GetActiveScene();
            try
            {
                SceneManager.SetActiveScene(scene);   // névoa/ambiente da cena Highway
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                // luzes de lugar ligadas como no jogo (o diretor liga no Start)
                foreach (var l in all.Select(t => t.GetComponent<Light>()).Where(l => l != null)) l.enabled = true;
                foreach (var line in lines.Where(x => x.Contains("|")))
                {
                    var a = line.Split('|');
                    // "Grupo#n" = o n-ésimo filho do grupo (ex.: Placas#2)
                    string sname = a[0].Split('#')[0];
                    var site = all.FirstOrDefault(t => t.name == sname);
                    if (site != null && a[0].Contains("#")) site = site.GetChild(int.Parse(a[0].Split('#')[1]));
                    if (site == null) { Debug.LogWarning("[HwyShots] sem " + a[0]); continue; }
                    // Campo opcional 7 (ex.: "Idle", "Walking", "Running"): avalia o estado do Animator + pose de duas mãos
                    if (a.Length > 6 && !string.IsNullOrWhiteSpace(a[6]))
                    {
                        string st = a[6].Trim();
                        var an = site.GetComponentInChildren<Animator>(true);
                        var saw = site.GetComponentInChildren<Act6LeninChainsaw>(true);
                        if (an != null)
                        {
                            an.Rebind();
                            an.SetFloat("Speed", st == "Idle" ? 0f : (st == "Running" ? 3.5f : 2.0f));
                            an.SetBool("IsChasing", st == "Running");
                            an.Play(st, 0, 0.35f);
                            an.Update(0f);
                        }
                        if (saw != null)
                        {
                            float walkW = st == "Walking" ? 1f : 0f;
                            float runW = st == "Running" ? 1f : 0f;
                            saw.ApplyPoseForPreview(walkW, runW, 0.4f);
                        }
                        var sack = site.GetComponentInChildren<Act6LeninHeadSack>(true);
                        if (sack != null) sack.SyncToHead();
                        // Força o SkinnedMeshRenderer a recalcular as matrizes de skinning na GPU antes de cam.Render()
                        // (evita renderizar pose do shot anterior quando múltiplos estados são capturados no mesmo frame!)
                        foreach (var smr in site.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                            smr.forceMatrixRecalculationPerRender = true;
                    }
                    var go = new GameObject("InspectCam"); SceneManager.MoveGameObjectToScene(go, scene);
                    var cam = go.AddComponent<Camera>();
                    cam.transform.position = site.TransformPoint(V(a[2]));
                    cam.transform.LookAt(site.TransformPoint(V(a[3])));
                    cam.fieldOfView = F(a[4]); cam.nearClipPlane = 0.03f; cam.farClipPlane = 900f;
                    GameObject lg = null;
                    if (a.Length > 5 && a[5].Trim() == "1")
                    {
                        lg = new GameObject("InspectLight"); SceneManager.MoveGameObjectToScene(lg, scene);
                        var l = lg.AddComponent<Light>(); l.type = LightType.Directional; l.intensity = 1.1f; l.color = new Color(1f, 0.97f, 0.92f);
                        lg.transform.rotation = Quaternion.Euler(50f, cam.transform.eulerAngles.y + 35f, 0f); l.shadows = LightShadows.Soft;
                    }
                    var rt = new RenderTexture(1600, 900, 24);
                    cam.targetTexture = rt; cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(1600, 900, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, 1600, 900), 0, 0); tex.Apply();
                    File.WriteAllBytes(a[1], tex.EncodeToJPG(88));
                    RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
                    if (lg != null) Object.DestroyImmediate(lg);
                    if (a.Length > 6 && !string.IsNullOrWhiteSpace(a[6]))
                    {
                        var anReset = site.GetComponentInChildren<Animator>(true);
                        if (anReset != null) { anReset.Rebind(); anReset.Update(0f); }
                    }
                }
            }
            finally
            {
                if (prevActive.IsValid() && prevActive.isLoaded && prevActive != scene) SceneManager.SetActiveScene(prevActive);
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
