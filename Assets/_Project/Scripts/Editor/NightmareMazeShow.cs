using System.Collections; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Interaction; using TheDelivery.Narrative; using TheDelivery.Player;
using UnityEditor; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// O labirinto do pesadelo, para conferir e filmar. Preps (cena Nightmare): "mazestills" (um segundo por ponto, mais o
    /// mapa visto de cima em Temp/DemoFrames/mapa.png), "mazecalm" (a caminhada, do elevador ao rosnado), "mazechase" (do
    /// rosnado à beira, correndo, com controle simulado) e "mazewrong" (a fuga errando o 1º beco).
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareMazeShow
    {
        static NightmareMazeShow() => GameScreenshotTool.PlayReady += p => { if (p != "mazestills" && p != "mazecalm" && p != "mazechase" && p != "mazewrong") return; var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>(); Object.DontDestroyOnLoad(rec.gameObject); rec.RenderActiveCamera = true; rec.StartCoroutine(Run(rec, p)); };
        static NightmareDirector dir; static PlayerController pc; static NightmareMaze mz; static Gamepad pad; static StringBuilder log; static float t0;
        static void Ev(string s) { log.AppendLine($"{Time.time - t0,6:F1}  {s}"); if (Directory.Exists(DemoFrameRecorder.OutputDir)) Save(); Debug.Log("[MazeShow] " + s); }
        static void Save() { Directory.CreateDirectory(DemoFrameRecorder.OutputDir); File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString()); }
        static float ZE => mz.Path[0].z; static float XC => mz.Path[0].x; static Vector3 P(float u, float d) => new Vector3(XC + u, mz.Path[0].y + 0.05f, ZE - d);
        static string Here() { var q = pc.transform.position; return $"u {q.x - XC:F1} d {ZE - q.z:F1}"; }
        static void Tp(Vector3 p, float yaw, float pitch) { var cc = pc.GetComponent<CharacterController>(); cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; pc.SyncCameraState(pitch, pc.EyeHeight); }

        // u, d, giro (180 = em frente, 90 = u+, 270 = u-), inclinação
        static readonly (string n, float u, float d, float yaw, float pitch)[] Stops =
        {
            ("entrada", 0, 3, 180, 2), ("bifurcação 1", 0, 17, 180, 2), ("beco 1", -5, 24, 270, 0), ("porta 1", 14, 30, 180, 0), ("corredor igual 1", 0, 53, 180, 0), ("corredor igual 2", 0, 77, 180, 0), ("porta entreaberta", 0, 50.5f, 180, 0), ("porta entreaberta 2", 0, 53.5f, 200, 0), ("de cabeça para baixo", 0, 99.2f, 180, -12), ("de cabeça para baixo 2", 0, 109f, 180, -14),
            ("bifurcação 2", 0, 135, 180, 0), ("beco 2", 7, 142, 90, 0), ("armário", -14, 146, 180, 4), ("bifurcação 3", -14, 166, 180, 0), ("beco 3", -14, 179, 180, 0), ("trecho 7", -9, 172, 90, 0), ("porta que emperra", 8, 177, 180, 0), ("bifurcação 4", 8, 194, 180, 0), ("beco 4", 14, 200, 90, 0), ("reta final", 0, 203, 180, 0), ("reta final 2", 0, 240, 180, 0),
        };
        static IEnumerator Run(DemoFrameRecorder rec, string prep)
        {
            log = new StringBuilder(); yield return new WaitForSeconds(1f); dir = Object.FindFirstObjectByType<NightmareDirector>(); pc = Object.FindFirstObjectByType<PlayerController>(); mz = Object.FindFirstObjectByType<NightmareMaze>(); t0 = Time.time;
            if (prep == "mazestills")
            {
                Map(); while (dir.CurrentBeat != NightmareBeat.Corridor) yield return null; yield return new WaitForSeconds(1.5f); dir.StopAllCoroutines(); pc.CanMove = false; pc.CanLookOverride = false; rec.Begin(Stops.Length + 0.3f, 24, true); t0 = Time.time;
                foreach (var s in Stops) { Tp(P(s.u, s.d), s.yaw, s.pitch); yield return null; yield return null; Ev($"{s.n}: lâmpadas acesas {mz.Lamps.Count(l => l.light && l.light.enabled)}/{mz.Lamps.Length}, S {mz.PlayerS:F0}"); yield return new WaitForSeconds(0.95f); }
                Save(); rec.FinishEarly(); yield return Close(); yield break;
            }
            pad = InputSystem.AddDevice<Gamepad>("MazeGamepad"); bool calm = prep == "mazecalm";
            while (dir.CurrentBeat != NightmareBeat.Corridor) yield return null; yield return new WaitForSeconds(0.5f);
            rec.Begin(calm ? 150f : 260f, 24, true); t0 = Time.time; Ev($"beat {dir.CurrentBeat}, caminho {mz.Length:F0} m"); int leg = 1; bool looked = false;
            if (calm && File.Exists("Temp/MazeFromD1")) { Tp(P(14, 27f), 180, 2); leg = 3; }
            if (!calm) { foreach (var l in mz.Doors.Take(3)) l.gameObject.SetActive(false); Tp(P(0, 120f), 180, 2); leg = 5; }
            bool wrong = prep == "mazewrong"; var scares = Object.FindFirstObjectByType<NightmareScares>(); var br = StaminaSystem.Instance; float stuck = Time.time; Vector3 last = pc.transform.position; string beat = dir.CurrentBeat.ToString(); float sample = 0, noFocus = 0; int detour = 0;
            while (leg < mz.Path.Length && (dir.CurrentBeat == NightmareBeat.Corridor || dir.CurrentBeat == NightmareBeat.TheGrowl || dir.CurrentBeat == NightmareBeat.TheChase))
            {
                if (dir.CurrentBeat.ToString() != beat) { beat = dir.CurrentBeat.ToString(); Ev($"beat {beat} em {Here()}"); if (calm && beat == "TheChase") break; }
                if (calm && !looked && ZE - pc.transform.position.z > 105f)
                {   // olha para trás: a porta 3 já não existe
                    looked = true; InputSystem.QueueStateEvent(pad, new GamepadState()); Ev("olha para trás; portas: " + string.Join(", ", mz.Doors.Select(d => $"{d.name} {(d.IsSealed ? "parede" : d.IsOpen ? "aberta" : d.InteractionPrompt)}")));
                    foreach (float y in new[] { 0f, 180f }) for (float q = 0; q < 2.6f; q += Time.deltaTime) { pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.Euler(0, y, 0), 150f * Time.deltaTime); yield return null; }
                    stuck = Time.time;
                }
                if (File.Exists("Temp/BreathAB")) { var bm = GameObject.Find("Respiracao"); if (bm) foreach (var q in bm.GetComponents<AudioSource>()) q.mute = (int)((Time.time - t0) / 5f) % 2 == 1; if (Time.time - t0 > 62f) break; }   // teste: respiração 5 s sim, 5 s não
                Vector3 goal = mz.Path[leg]; if (wrong && leg == 6 && detour < 2) goal = detour == 0 ? P(9.5f, 142f) : P(0f, 142f);
                Vector3 me = pc.transform.position, to = goal - me; to.y = 0; if (to.magnitude < (detour == 0 && wrong && leg == 6 ? 0.8f : 0.55f)) { if (wrong && leg == 6 && detour < 2) { detour++; Ev(detour == 1 ? "fundo do beco 2, volta" : "de volta à bifurcação"); continue; } Ev($"ponto {leg} ({Here()})"); leg++; continue; }
                // desvia do móvel tombado
                Vector3 f = to.normalized, side = Vector3.Cross(Vector3.up, f); Vector3 eye = me + Vector3.up * 0.5f; if (Physics.SphereCast(eye, 0.32f, f, out var hit, 2.6f, ~(1 << pc.gameObject.layer), QueryTriggerInteraction.Ignore) && !hit.collider.GetComponentInParent<NightmareMazeDoor>() && hit.distance < to.magnitude) { float l = 0, r = 0; foreach (float x in new[] { 0.4f, 0.8f, 1.1f }) { if (l == 0 && !Physics.SphereCast(eye - side * x, 0.3f, f, out _, 2.6f, ~(1 << pc.gameObject.layer), QueryTriggerInteraction.Ignore) && !Physics.Raycast(eye, -side, x + 0.3f)) l = x; if (r == 0 && !Physics.SphereCast(eye + side * x, 0.3f, f, out _, 2.6f, ~(1 << pc.gameObject.layer), QueryTriggerInteraction.Ignore) && !Physics.Raycast(eye, side, x + 0.3f)) r = x; } if (l > 0 && (r == 0 || l <= r)) to = f * 1.2f - side * (l + 0.2f); else if (r > 0) to = f * 1.2f + side * (r + 0.2f); }
                NightmareMazeDoor door = mz.Doors.FirstOrDefault(d => d && d.gameObject.activeInHierarchy && !d.IsOpen && !d.IsSealed && Vector3.Dot(d.transform.position - me, f) > 0 && Vector3.Distance(Flat(d.transform.position), Flat(me)) < 1.9f); bool wait = false;
                if (door) { var dc = Flat(door.transform.position - f * 1.3f) - Flat(me); if (dc.magnitude > 0.35f && Vector3.Distance(Flat(door.transform.position), Flat(me)) > 1.35f) to = dc; else { wait = true; to = f; } if (wait && door.CanInteract && Vector3.Angle(pc.transform.forward, f) < 25f) { var pi = pc.GetComponent<PlayerInteraction>(); if (!ReferenceEquals(pi.Current, door)) { if (Time.time > noFocus) { noFocus = Time.time + 1f; var cm = Camera.main.transform; Physics.SphereCast(new Ray(cm.position, cm.forward), 0.1f, out var hh, 2.5f, LayerMask.GetMask("Default", "Interactable"), QueryTriggerInteraction.Collide); Ev($"porta {door.name} FORA da mira: atual {(pi.Current as Component)?.name ?? "nada"}, ligada {pi.InteractionEnabled} {pi.enabled}, raio {(hh.collider ? hh.collider.name + " a " + hh.distance.ToString("F2") : "nada")}, câmera {cm.position - door.transform.position:F2} olha {cm.forward:F2}"); } } else { Ev($"porta {door.name}: foco {(pi.Current as Component)?.name ?? "nada"}, liberada {pi.InteractionEnabled}, \"{door.InteractionPrompt}\""); door.Interact(pi); } } }
                bool run = !calm && dir.CurrentBeat == NightmareBeat.TheChase && !wait; pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.LookRotation(to.normalized), 260f * Time.deltaTime); bool mv = !wait && Vector3.Angle(pc.transform.forward, to) < 50f; var st = new GamepadState { leftStick = mv ? new Vector2(0, 1) : Vector2.zero }; if (run) st = st.WithButton(GamepadButton.LeftStick); InputSystem.QueueStateEvent(pad, st);
                if (Time.time > sample) { sample = Time.time + 2f; var cr = Object.FindFirstObjectByType<CreatureTag>(); var c = GameObject.Find("Creature"); Ev($"   {Here()} S {mz.PlayerS:F0} fôlego {(br ? br.Normalized * 100 : -1):F0}% criatura {(c ? Vector3.Distance(c.transform.position, me).ToString("F1") + $" m (u {c.transform.position.x - XC:F1} d {ZE - c.transform.position.z:F1})" : "-")} acesas {mz.Lamps.Count(l => l.light && l.light.enabled)}"); }
                if ((me - last).sqrMagnitude > 0.2f || scares && scares.Held) { last = me; stuck = Time.time; } else if (Time.time - stuck > 7f && dir.CurrentBeat != NightmareBeat.TheGrowl) { Ev("PRESA em " + Here()); break; }
                yield return null;
            }
            if (dir.CurrentBeat == NightmareBeat.TheWake) { Ev("beat TheWake em " + Here()); yield return NightmareWakeShow.Cross(pad, dir, pc, mz, Ev, false); }
            Ev($"fim: beat {dir.CurrentBeat}, {Here()}"); InputSystem.QueueStateEvent(pad, new GamepadState()); yield return new WaitForSeconds(calm || File.Exists("Temp/BreathAB") ? 1f : dir.CurrentBeat == NightmareBeat.TheGrab ? 42f : 9f); InputSystem.RemoveDevice(pad); Save(); rec.FinishEarly(); yield return Close();
        }
        static IEnumerator Close() { while (!File.Exists(Path.Combine(DemoFrameRecorder.OutputDir, "done.txt"))) yield return null; yield return new WaitForSecondsRealtime(0.5f); GameScreenshotTool.FinishNow = true; }
        static Vector3 Flat(Vector3 v) { v.y = 0; return v; }
        sealed class CreatureTag : MonoBehaviour { }
        /// <summary>A planta vista de cima (sem o teto), só para conferência.</summary>
        static void Map()
        {
            var ceil = mz.transform.Find("Surfaces/Ceiling").GetComponent<Renderer>(); ceil.enabled = false; var c = new GameObject("Mapa").AddComponent<Camera>(); c.orthographic = true; c.orthographicSize = 26f; c.aspect = 300f / 52f; c.transform.SetPositionAndRotation(P(2f, 141f) + Vector3.up * 40f, Quaternion.LookRotation(Vector3.down, Vector3.right)); c.nearClipPlane = 34.9f; c.farClipPlane = 60f; c.cullingMask = ~0; var amb = RenderSettings.ambientLight; var fog = RenderSettings.fog; RenderSettings.fog = false; RenderSettings.ambientLight = Color.white * 1.5f;
            var rt = new RenderTexture(3000, 520, 24); c.targetTexture = rt; c.Render(); RenderTexture.active = rt; var t = new Texture2D(3000, 520); t.ReadPixels(new Rect(0, 0, 3000, 520), 0, 0); t.Apply(); RenderTexture.active = null; Directory.CreateDirectory("Temp"); File.WriteAllBytes("Temp/NightmareMazeMapa.png", t.EncodeToPNG()); Object.Destroy(c.gameObject); ceil.enabled = true; RenderSettings.ambientLight = amb; RenderSettings.fog = fog;
        }
    }
}
