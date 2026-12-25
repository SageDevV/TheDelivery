using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Narrative; using TheDelivery.Player;
using UnityEditor; using UnityEngine; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vitrine de closes do pesadelo: a câmera passa a um palmo de cada asset, sempre do mesmo ângulo, para comparar antes e
    /// depois. Prep "nmcloseups" (cena Nightmare). Uma lanterninha neutra acompanha a câmera (só aqui, não no jogo).
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareCloseups
    {
        static NightmareCloseups() => GameScreenshotTool.PlayReady += p => { if (p != "nmcloseups") return; var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>(); Object.DontDestroyOnLoad(rec.gameObject); rec.StartCoroutine(Run(rec)); };
        const float Each = 2f;
        // malha, direção da câmera no espaço da peça (x lado, y cima, z frente), foco (0..1 na caixa da peça), distância, índice
        static readonly (string mesh, Vector3 dir, Vector3 at, float dist, int pick)[] Shots =
        {
            ("Door_302", V(0.45f, 0.1f, 1f), V(0.5f, 0.5f, 0.5f), 2.6f, 0), ("Door_302", V(0.7f, 0.15f, 1f), V(0.12f, 0.49f, 1f), 0.5f, 0), ("Door_302", V(-0.8f, 0.1f, 1f), V(0.5f, 0.84f, 1f), 0.5f, 0), ("Frame_Apt", V(-0.6f, 0.2f, 1f), V(0.98f, 0.93f, 1f), 0.6f, 0),
            ("NZ_UpClean", V(0, 0, 0), V(0, 0, 0), 0f, 0), ("NZ_LowPeel", V(0, 0, 0), V(0, 0, 0), 0f, 0), ("NZ_FloorDirty", V(0, 0, 0), V(0, 0, 0), 0f, 0),
            ("MissingPoster", V(0.35f, 0.05f, 1f), V(0.5f, 0.5f, 1f), 0.42f, 0), ("PictureFrame_B", V(-0.4f, 0.05f, 1f), V(0.5f, 0.5f, 1f), 0.55f, 0), ("StickyNotes", V(0.4f, 0.1f, 1f), V(0.5f, 0.5f, 1f), 0.4f, 0), ("WallClock", V(0.5f, 0.1f, 1f), V(0.5f, 0.5f, 1f), 0.5f, 0), ("Extinguisher", V(0.6f, 0.2f, 1f), V(0.5f, 0.6f, 0.5f), 0.9f, 0),
            ("Nm_painted_wooden_cabinet_02", V(0.7f, 0.15f, 1f), V(0.6f, 0.6f, 1f), 1.1f, 0), ("Nm_painted_wooden_bench", V(0.7f, 0.5f, 1f), V(0.5f, 0.6f, 0.5f), 1.2f, 0), ("Nm_painted_wooden_chair_02", V(0.7f, 0.5f, 1f), V(0.5f, 0.55f, 0.5f), 1.2f, 0),
            ("NmFixture", V(0.35f, -0.35f, 1f), V(0.7f, 0.05f, 0.5f), 0.9f, 0), ("NmPipes", V(0.8f, -0.3f, 1f), V(0.62f, 0.5f, 1f), 0.8f, 0), ("NmPilasterA", V(0.8f, 0.05f, 1f), V(0.5f, 0.5f, 1f), 1.6f, 0), ("NmPilasterB", V(0.8f, 0.05f, 1f), V(0.5f, 0.22f, 1f), 0.9f, 0), ("NmRubbleA", V(0.6f, 0.8f, 1f), V(0.5f, 0.5f, 0.5f), 0.8f, 0),
            ("ClawMarks", V(0.6f, 0.05f, 1f), V(0.5f, 0.5f, 1f), 0.6f, 0), ("WallCrack", V(0.6f, 0.05f, 1f), V(0.5f, 0.5f, 1f), 0.7f, 0), ("PaperSheet", V(0.2f, 1.3f, 1f), V(0.5f, 0.5f, 0.5f), 0.4f, 0),
            ("#criatura", V(0.35f, 0f, 1f), V(0, 0, 0), 0.9f, 0), ("#clear", V(0.4f, 0.05f, 1f), V(0, 0, 0), 0.75f, 0),
        };
        static Vector3 V(float x, float y, float z) => new Vector3(x, y, z);
        static IEnumerator Run(DemoFrameRecorder rec)
        {
            var log = new StringBuilder(); yield return new WaitForSeconds(1f); var dir = Object.FindFirstObjectByType<NightmareDirector>(); var pc = Object.FindFirstObjectByType<PlayerController>(); var mz = Object.FindFirstObjectByType<NightmareMaze>();
            while (dir.CurrentBeat != NightmareBeat.Corridor) yield return null; yield return new WaitForSeconds(1f); dir.StopAllCoroutines(); pc.CanMove = false; pc.CanLookOverride = false;
            var src = Camera.main; var cam = new GameObject("Closes").AddComponent<Camera>(); cam.CopyFrom(src); cam.fieldOfView = 42f; cam.nearClipPlane = 0.03f; cam.depth = 50; { var a = cam.GetUniversalAdditionalCameraData(); a.renderPostProcessing = true; a.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; a.volumeLayerMask = src.GetUniversalAdditionalCameraData().volumeLayerMask; } src.gameObject.tag = "Untagged"; cam.tag = "MainCamera";
            Light L(Vector3 p, float i, Color c) { var l = new GameObject("Lanterna").AddComponent<Light>(); l.transform.SetParent(cam.transform, false); l.transform.localPosition = p; l.type = LightType.Point; l.range = 5f; l.intensity = i; l.color = c; l.GetUniversalAdditionalLightData().renderingLayers = ~0u; return l; }
            var key = L(V(-0.75f, 0.45f, 0.1f), 1f, new Color(1f, 0.93f, 0.85f)); var rim = L(V(0.9f, 0.2f, 0.3f), 0.3f, new Color(0.7f, 0.82f, 1f));
            var fx = Object.FindObjectsByType<Renderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None).Where(r => r.enabled && r.TryGetComponent<MeshFilter>(out var f) && f.sharedMesh).ToList();
            float ZE = mz.Path[0].z, XC = mz.Path[0].x, FY = mz.Path[0].y; Vector3 P(float u, float y, float d) => new Vector3(XC + u, FY + y, ZE - d);
            GameObject Doll(Component c, float d) { if (!c) return null; var g = Object.Instantiate(c.gameObject); foreach (var m in g.GetComponentsInChildren<MonoBehaviour>(true)) if (m && !(m is UniversalAdditionalLightData)) Object.DestroyImmediate(m); foreach (var a in g.GetComponentsInChildren<AudioSource>(true)) Object.Destroy(a); foreach (var k in g.GetComponentsInChildren<Collider>(true)) Object.Destroy(k); g.SetActive(true); foreach (var r in g.GetComponentsInChildren<Renderer>(true)) { r.enabled = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; r.renderingLayerMask = ~0u; r.gameObject.layer = 0; } g.transform.SetPositionAndRotation(P(0.2f, 0f, d), Quaternion.identity); return g; }
            var so = new SerializedObject(dir); var cr = so.FindProperty("creatureObject").objectReferenceValue as GameObject; var sk = Object.FindObjectsByType<SkinnedMeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var clear = sk.Where(s => s.sharedMaterial && s.sharedMaterial.name.Contains("Clear")).Select(s => s.GetComponentInParent<Animator>(true)).Where(a => a).OrderBy(a => a.name == "ClearBody" ? 1 : 0).FirstOrDefault(); log.AppendLine($"criatura {(cr ? cr.name : "-")}, clear {(clear ? clear.name : "-")}; malhas com ossos: {string.Join(", ", sk.Select(s => $"{s.transform.root.name}/{s.name} {(s.sharedMesh ? s.sharedMesh.triangles.Length / 3 : 0)} {s.sharedMaterial?.name}"))}");
            var dolls = new Dictionary<string, GameObject> { ["#criatura"] = Doll(cr ? cr.transform : null, 12f), ["#clear"] = Doll(clear, 15f) }; yield return null; yield return null;
            var only = File.Exists("Temp/CloseOnly") ? File.ReadAllText("Temp/CloseOnly").Trim().Split(',') : null; var shots = Shots.Where(s => only == null || only.Any(o => s.mesh.StartsWith(o))).ToArray(); rec.RenderCamera = cam; rec.Begin(shots.Length * Each + 1f, 24, false); float t0 = Time.time;
            foreach (var s in shots)
            {
                Vector3 look, from, side; float dist = s.dist;
                if (s.mesh.StartsWith("NZ_")) { bool low = s.mesh == "NZ_LowPeel", fl = s.mesh == "NZ_FloorDirty"; if (fl) { look = P(0.3f, 0f, 131f); from = P(-0.35f, 0.5f, 129.9f); side = Vector3.right; } else { float d = low ? 131f : 22.0f; float y = low ? 1.0f : 1.75f; look = P(-1.635f, y, d); from = P(-1.05f, y + 0.05f, d - 0.75f); side = Vector3.back; } }
                else if (s.mesh[0] == '#') { var g = dolls[s.mesh]; if (!g) continue; var h = g.GetComponentsInChildren<Transform>().FirstOrDefault(t => t.name.EndsWith("Head") || t.name == "head"); look = h ? h.position + Vector3.up * 0.03f : g.transform.position + Vector3.up * 1.6f; var f = h ? Vector3.Scale(g.transform.forward, V(1, 0, 1)).normalized : g.transform.forward; from = look + (f + Vector3.Cross(Vector3.up, f) * s.dir.x).normalized * dist; side = Vector3.Cross(Vector3.up, f); }
                else
                {
                    var r = fx.Where(q => q && q.GetComponent<MeshFilter>().sharedMesh.name.StartsWith(s.mesh) && q.isVisible | true && q.transform.up.y > 0.7f && !q.GetComponentInParent<TheDelivery.FX.NightmareMazeDoor>()).OrderByDescending(q => q.transform.position.z).Skip(s.pick).FirstOrDefault(); if (!r) { log.AppendLine("sem " + s.mesh); continue; }
                    var b = r.GetComponent<MeshFilter>().sharedMesh.bounds; var t = r.transform; bool door = s.mesh.StartsWith("Door_") || s.mesh.StartsWith("Frame"); Vector3 fwd = door ? t.parent.forward : t.forward, rt = Vector3.Cross(Vector3.up, fwd).normalized; look = t.TransformPoint(b.min + Vector3.Scale(b.size, s.at)); if (door && s.at.z > 0.9f) { var c = t.TransformPoint(b.center); look += fwd * (Vector3.Dot(c - look, fwd) + 0.06f); } var dv = (fwd * s.dir.z + rt * s.dir.x + Vector3.up * s.dir.y).normalized; from = look + dv * dist; side = rt;
                    log.AppendLine($"{Time.time - t0:F1} {s.mesh}: {r.GetComponent<MeshFilter>().sharedMesh.triangles.Length / 3} tri em {t.position}");
                }
                pc.transform.position = new Vector3(from.x, FY - 3f, from.z); key.intensity = rim.intensity = 0; float D = Vector3.Distance(from, look); key.intensity = 0.9f * Mathf.Max(0.35f, D * D * 0.9f + 0.35f); rim.intensity = key.intensity * 0.35f;
                for (float k = 0; k < Each; k += Time.deltaTime) { cam.transform.position = from + side * Mathf.Lerp(-0.1f, 0.1f, k / Each) * Mathf.Max(0.6f, D); cam.transform.rotation = Quaternion.LookRotation(look - cam.transform.position); yield return null; }
            }
            Directory.CreateDirectory(DemoFrameRecorder.OutputDir); File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString()); rec.FinishEarly(); while (!File.Exists(DemoFrameRecorder.DoneMarker)) yield return null; yield return new WaitForSecondsRealtime(0.5f); GameScreenshotTool.FinishNow = true;
        }
    }
}
