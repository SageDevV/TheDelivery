using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Diagnóstico (2026-12-20, "rostos ofuscados"): mede a luz no rosto de cada NPC da cena, renderizando um close
    /// (lente do diálogo, 1,2 m) numa textura e lendo os pixels do rosto. Para achar o culpado, cada luz próxima é
    /// desligada sozinha e o rosto é medido de novo; por fim entra a luz de rosto do diálogo (DialogueFaceCamera).
    /// Temp/GameScreenshot.pending: "&lt;s&gt; Assets/Scenes/X.unity npcfacelight" → Temp/NpcFaceLight_&lt;cena&gt;.txt
    /// e os closes em Temp/NpcFaceLight/. Não muda nada na cena.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcFaceLightAudit
    {
        static NpcFaceLightAudit() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "npcfacelight") return;
            var host = new GameObject("NpcFaceLightAudit").AddComponent<Host>();
            Object.DontDestroyOnLoad(host.gameObject);
            host.StartCoroutine(Run(host));
        };

        private sealed class Host : MonoBehaviour { }

        public const float Dist = 1.2f, Fov = 24f;
        private const int Size = 256;

        private struct Shot { public float mean, p95, clip; public int n; }

        private static IEnumerator Run(Host host)
        {
            yield return new WaitForSeconds(3f);
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (pc != null) pc.CanMove = false;
            string scene = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name;
            var log = new StringBuilder();
            Directory.CreateDirectory("Temp/NpcFaceLight");

            var main = Camera.main;
            var go = new GameObject("FaceLightCam");
            var cam = go.AddComponent<Camera>();
            if (main != null) cam.CopyFrom(main);
            cam.nearClipPlane = 0.03f; cam.fieldOfView = Fov; cam.enabled = false;
            var dst = cam.GetUniversalAdditionalCameraData();
            var src = main != null ? main.GetComponent<UniversalAdditionalCameraData>() : null;
            if (src != null)
            {
                dst.renderPostProcessing = src.renderPostProcessing;
                dst.antialiasing = AntialiasingMode.None;
                dst.volumeLayerMask = src.volumeLayerMask;
                dst.renderShadows = src.renderShadows;
            }
            dst.volumeTrigger = go.transform;
            var rt = new RenderTexture(Size, Size, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            var tex = new Texture2D(Size, Size, TextureFormat.RGB24, false);

            // personagens: todo Animator com malha fora do Player (desligados entram como cópia sem scripts)
            var roots = Resources.FindObjectsOfTypeAll<Animator>()
                .Where(a => a.gameObject.scene.IsValid() && a.GetComponentInParent<PlayerController>(true) == null
                            && a.GetComponentInChildren<SkinnedMeshRenderer>(true) != null)
                .Select(a => a.gameObject).Distinct().Take(60).ToList();
            log.AppendLine($"cena {scene}: {roots.Count} personagens | ambiente {RenderSettings.ambientMode} {RenderSettings.ambientLight} ×{RenderSettings.ambientIntensity:0.00}");

            foreach (var srcRoot in roots)
            {
                if (srcRoot == null) continue;
                bool off = !srcRoot.activeInHierarchy;
                GameObject npc = srcRoot;
                if (off)
                {
                    var hold = new GameObject("FaceHold"); hold.SetActive(false);
                    npc = Object.Instantiate(srcRoot, hold.transform);
                    foreach (var mb in npc.GetComponentsInChildren<MonoBehaviour>(true)) if (!(mb is TheDelivery.FX.NpcFaceLightCap)) Object.Destroy(mb);
                    foreach (var c in npc.GetComponentsInChildren<Collider>(true)) Object.Destroy(c);
                    yield return null;
                    npc.transform.SetParent(null, false);
                    npc.transform.SetPositionAndRotation(srcRoot.transform.position, srcRoot.transform.rotation);
                    npc.transform.localScale = srcRoot.transform.lossyScale;
                    npc.SetActive(true);
                    foreach (var r in npc.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                        for (var t = r.transform; t != null && t != npc.transform; t = t.parent) t.gameObject.SetActive(true);
                    Object.Destroy(hold);
                    yield return null; yield return null;
                }
                var head = HeadOf(npc);
                var rends = npc.GetComponentsInChildren<SkinnedMeshRenderer>(true).ToList();
                if (head == null || rends.Count == 0) { if (off) Object.Destroy(npc); continue; }
                var wasEnabled = rends.Select(r => r.enabled).ToList();
                foreach (var r in rends) { r.enabled = true; r.forceRenderingOff = false; }
                yield return new WaitForEndOfFrame();
                TheDelivery.FX.NpcFaceLightCap.Sync(true);

                Vector3 fwd = Vector3.ProjectOnPlane(npc.transform.forward, Vector3.up).normalized;
                Vector3 face = head.position + Vector3.up * 0.07f + fwd * 0.03f;
                // ponto de vista: o primeiro sem colisor no caminho em que o rosto aparece mesmo no quadro
                Vector3 camPos = face + fwd * Dist; string view = "nenhum";
                var mask = new bool[Size * Size];
                Color[] withNpc = null;
                Shot baseShot = new Shot();
                foreach (float d in new[] { Dist, 0.9f, 0.7f })
                {
                    foreach (float a in new[] { 0f, 20f, -20f, 40f, -40f, 60f, -60f })
                    {
                        Vector3 p = face + Quaternion.Euler(0f, a, 0f) * fwd * d;
                        if (!Clear(face, p, npc.transform)) continue;
                        go.transform.position = p;
                        go.transform.rotation = Quaternion.LookRotation(face - p);
                        withNpc = Grab(cam, tex);
                        foreach (var r in rends) r.forceRenderingOff = true;
                        Color[] without = Grab(cam, tex);
                        foreach (var r in rends) r.forceRenderingOff = false;
                        System.Array.Clear(mask, 0, mask.Length);
                        for (int y = (int)(Size * 0.25f); y < (int)(Size * 0.88f); y++)
                            for (int x = (int)(Size * 0.25f); x < (int)(Size * 0.75f); x++)
                            {
                                int i = y * Size + x;
                                mask[i] = Mathf.Abs(L(withNpc[i]) - L(without[i])) > 0.012f;
                            }
                        baseShot = Measure(withNpc, mask);
                        camPos = p; view = $"{a:0}° {d:0.0} m";
                        if (baseShot.n >= 200) break;
                    }
                    if (baseShot.n >= 200) break;
                }
                if (baseShot.n < 200) { log.AppendLine($"- {srcRoot.name}: rosto não visível ({baseShot.n} px) | câmera {view} em {camPos:F2} | cabeça {head.name} {head.position:F2} | malhas {string.Join(", ", rends.Select(r => $"{r.name} {(r.enabled ? "lig" : "desl")} {r.bounds.center:F1} camada {LayerMask.LayerToName(r.gameObject.layer)}"))} | máscara da câmera {cam.cullingMask}"); Restore(rends, wasEnabled, off, npc); continue; }
                Grab(cam, tex);
                File.WriteAllBytes($"Temp/NpcFaceLight/{scene}_{Safe(srcRoot.name)}.png", tex.EncodeToPNG());

                // luzes candidatas (estimativa), depois a prova: desligar uma a uma
                var lights = Object.FindObjectsByType<Light>()
                    .Where(l => l.isActiveAndEnabled && l.intensity > 0f && l.gameObject != go && !l.name.EndsWith("_RostoNPC"))
                    .Select(l => (l, est: Estimate(l, face, fwd))).Where(x => x.est > 0.002f)
                    .OrderByDescending(x => x.est).Take(8).ToList();
                var parts = new List<string>();
                foreach (var (l, est) in lights)
                {
                    l.enabled = false;
                    TheDelivery.FX.NpcFaceLightCap.Sync(true);
                    var s = Measure(Grab(cam, tex), mask);
                    if (baseShot.mean - s.mean < -10f) File.WriteAllBytes($"Temp/NpcFaceLight/{scene}_{Safe(srcRoot.name)}_sem_{Safe(l.name)}.png", tex.EncodeToPNG());
                    l.enabled = true;
                    TheDelivery.FX.NpcFaceLightCap.Sync(true);
                    float d = Vector3.Distance(l.transform.position, face);
                    parts.Add($"{Path(l.transform)} [{l.type} {l.lightmapBakeType} ×{l.intensity:0.##} cor {Hex(l.color)} {(l.type == LightType.Directional ? "" : $"{d:0.0} m, alcance {l.range:0.#}, em {l.transform.position:F2}, pai {(l.transform.parent != null ? l.transform.parent.name : "-")}")}] tira {baseShot.mean - s.mean:+0.0;-0.0} (p95 {baseShot.p95 - s.p95:+0;-0})");
                }

                var again = Measure(Grab(cam, tex), mask);
                parts.Add($"(de novo, tudo ligado: média {again.mean:0} p95 {again.p95:0})");
                // luz de rosto do diálogo, como a DialogueFaceCamera monta
                var fl = new GameObject("FaceLightTest").AddComponent<Light>();
                fl.type = LightType.Spot; fl.spotAngle = 38f; fl.innerSpotAngle = 18f; fl.color = new Color(1f, 0.94f, 0.86f);
                fl.shadows = LightShadows.None;
                float fill = Mathf.Clamp(1f - TheDelivery.FX.NpcFaceLightCap.FaceExposure(face, npc.transform) / 2f, 0.25f, 1f);
                fl.intensity = 1.4f * fill;
                fl.GetUniversalAdditionalLightData().renderingLayers = 1u | TheDelivery.FX.NpcFaceLightCap.FaceLayer; fl.range = Dist + 1.5f;
                fl.transform.position = go.transform.TransformPoint(new Vector3(0.35f, 0.22f, 0f));
                fl.transform.LookAt(face);
                TheDelivery.FX.NpcFaceLightCap.Sync(true);
                var withFl = Measure(Grab(cam, tex), mask);
                File.WriteAllBytes($"Temp/NpcFaceLight/{scene}_{Safe(srcRoot.name)}_dialogo.png", tex.EncodeToPNG());
                Object.Destroy(fl.gameObject);

                string mats = string.Join(",", rends.SelectMany(r => r.sharedMaterials).Where(m => m != null).Select(m => m.name).Distinct().Take(3));
                log.AppendLine($"- {srcRoot.name}{(off ? " (desligado)" : "")} [{mats}] em {face:F1} | câmera {view}");
                log.AppendLine($"    rosto: média {baseShot.mean:0} p95 {baseShot.p95:0} estourado {baseShot.clip:0.0}% ({baseShot.n} px) | com luz de diálogo (×{fill:0.00}): média {withFl.mean:0} p95 {withFl.p95:0} estourado {withFl.clip:0.0}%");
                foreach (var s in parts) log.AppendLine("    " + s);
                Restore(rends, wasEnabled, off, npc);
                yield return null;
            }
            File.WriteAllText($"Temp/NpcFaceLight_{scene}.txt", log.ToString());
            Debug.Log("[NpcFaceLightAudit] fim " + scene);
            yield return new WaitForSeconds(0.5f);
            EditorApplication.isPlaying = false;
        }

        private static void Restore(List<SkinnedMeshRenderer> rends, List<bool> was, bool off, GameObject npc)
        {
            if (off) { Object.Destroy(npc); return; }
            for (int i = 0; i < rends.Count; i++) if (rends[i] != null) rends[i].enabled = was[i];
        }

        private static bool Clear(Vector3 from, Vector3 to, Transform self)
        {
            foreach (var h in Physics.RaycastAll(from, (to - from).normalized, Vector3.Distance(from, to), ~0, QueryTriggerInteraction.Ignore))
                if (!h.transform.IsChildOf(self) && !h.collider.bounds.Contains(from)) return false;
            return true;
        }

        private static float Estimate(Light l, Vector3 p, Vector3 n)
        {
            if (l.type == LightType.Directional) return l.intensity * Mathf.Max(0.15f, Vector3.Dot(-l.transform.forward, n));
            Vector3 to = p - l.transform.position;
            float d2 = Mathf.Max(0.04f, to.sqrMagnitude), d = Mathf.Sqrt(d2);
            if (d > l.range) return 0f;
            float win = Mathf.Clamp01(1f - Mathf.Pow(d / l.range, 4f)); win *= win;
            float cone = 1f;
            if (l.type == LightType.Spot)
            {
                float cos = Vector3.Dot(l.transform.forward, to / d);
                float outer = Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad), inner = Mathf.Cos(l.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
                cone = Mathf.Clamp01((cos - outer) / Mathf.Max(1e-3f, inner - outer));
            }
            else if (l.type != LightType.Point) return l.intensity * 0.05f; // área: só para não sumir da lista
            return l.intensity / d2 * win * cone * Mathf.Max(0.15f, Vector3.Dot(-to / d, n));
        }

        private static Color[] Grab(Camera cam, Texture2D tex)
        {
            cam.Render();
            var prev = RenderTexture.active;
            RenderTexture.active = cam.targetTexture;
            tex.ReadPixels(new Rect(0, 0, Size, Size), 0, 0);
            tex.Apply(false);
            RenderTexture.active = prev;
            return tex.GetPixels();
        }

        private static float L(Color c) => 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;

        private static Shot Measure(Color[] px, bool[] mask)
        {
            var v = new List<float>();
            for (int i = 0; i < px.Length; i++) if (mask[i]) v.Add(L(px[i]) * 255f);
            if (v.Count == 0) return new Shot();
            v.Sort();
            return new Shot { n = v.Count, mean = v.Average(), p95 = v[(int)(v.Count * 0.95f)], clip = 100f * v.Count(x => x >= 240f) / v.Count };
        }

        public static Transform HeadOf(GameObject root)
        {
            var anim = root.GetComponentInChildren<Animator>(true);
            if (anim != null && anim.isHuman)
            {
                var h = anim.GetBoneTransform(HumanBodyBones.Head);
                if (h != null) return h;
            }
            return root.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(x => { var n = x.name.ToLowerInvariant(); return n.EndsWith("head") && !n.Contains("top"); });
        }

        private static string Path(Transform t) => t.parent != null ? t.parent.name + "/" + t.name : t.name;
        private static string Hex(Color c) => ColorUtility.ToHtmlStringRGB(c);
        private static string Safe(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());
    }
}
