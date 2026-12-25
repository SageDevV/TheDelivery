using System.Collections; using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using TheDelivery.FX; using TheDelivery.Interaction; using TheDelivery.Narrative; using TheDelivery.Player;
using UnityEditor; using UnityEngine; using UnityEngine.InputSystem; using UnityEngine.InputSystem.LowLevel;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// O final do pesadelo, para conferir e filmar (cena Nightmare). "mournstills": pontos parados, ~1 s cada. "mournshow": o fim da
    /// fuga, a porta, as que choram, o pentagrama, a última porta e o começo do agarrão, com controle simulado. "mournfps": o mesmo
    /// percurso sem gravar, mede o desempenho (Temp/WakeFps.txt).
    /// </summary>
    [InitializeOnLoad]
    public static class NightmareWakeShow
    {
        static NightmareWakeShow() => GameScreenshotTool.PlayReady += p => { if (p != "mournstills" && p != "techstills" && p != "mournshow" && p != "mournfps" && p != "mournend" && p != "ritualend" && p != "ritualthrow" && p != "collapseshow" && p != "tvtour" && p != "tvwalk" && p != "cocoonstills" && p != "ritualfps" && p != "ritualfpsoff") return; say = null; endOnly = p == "mournend"; var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>(); Object.DontDestroyOnLoad(rec.gameObject); rec.RenderActiveCamera = true; rec.Direct = !p.StartsWith("ritualfps") && p != "mournfps"; rec.StartCoroutine(Run(rec, p)); };
        static StringBuilder log; static float t0; static NightmareDirector dir; static PlayerController pc; static NightmareMaze mz;
        static System.Action<string> say; static void Ev(string s) { if (say != null) { say(s); return; } log.AppendLine($"{Time.time - t0,6:F1}  {s}"); Debug.Log("[MournShow] " + s); if (Directory.Exists(DemoFrameRecorder.OutputDir)) File.WriteAllText(Path.Combine(DemoFrameRecorder.OutputDir, "log.txt"), log.ToString()); }
        static Vector3 P(float u, float d) => new Vector3(mz.Path[0].x + u, mz.Path[0].y + 0.05f, mz.Path[0].z - d);
        static void Tp(Vector3 p, float yaw, float pitch) { var cc = pc.GetComponent<CharacterController>(); cc.enabled = false; pc.transform.SetPositionAndRotation(p, Quaternion.Euler(0, yaw, 0)); cc.enabled = true; pc.SyncCameraState(pitch, pc.EyeHeight); }
        const float F = NightmareMazeSetup.Fim, R = NightmareMazeSetup.Sala;
        static readonly (string n, float u, float d, float yaw, float pitch)[] Stops =
        {
            ("entrada do corredor", 0, F + 1.4f, 180, 0), ("a primeira de perto", -.6f, F + 4.4f, 215, 0), ("a mão estendida", .5f, F + 11.4f, 160, 6), ("no meio", .2f, F + 17f, 180, 0), ("de costas para a parede", 1f, F + 14f, 125, 0), ("para trás", 0, F + 22f, 0, 0),
            ("fim do corredor", .5f, F + 31f, 180, 0), ("boca da sala", 0, R - 1.5f, 180, 0), ("entrando na sala", 0, R + 2.5f, 180, 4), ("beira do círculo", 0, R + 7.2f, 180, 22), ("TVs de lado", -1.6f, R + 9f, 230, 8), ("TV de perto", -2.6f, R + 11.3f, 270, 16), ("sala de lado", 9f, R + 8f, 235, 4), ("última porta", 0, R + 21f, 180, 0),
            ("transmissor do lado", 3.3f, R + 10f, 90, 14), ("transmissor do fundo", 1.55f, R + 14.7f, 137, 8), ("o terminal", 2.3f, R + 10.3f, 95, 42), ("a antena de quadro", 0f, R + 7f, 180, -42), ("olhando para cima", 0f, R + 11.5f, 180, -80), ("cabos na entrada", .6f, R + 3.2f, 170, 26), ("coluna", 4f, R + 8.5f, 62, -18),
        };
        static readonly (string n, float u, float d, float yaw, float pitch)[] CocoonStops =
        {
            ("da porta da sala", 0, R + 1.2f, 180, -4), ("no meio do caminho", .3f, R + 5f, 180, -18), ("beira do círculo", 0, R + 7.4f, 180, -38), ("de lado", 3.4f, R + 9.6f, 241, -40), ("quase embaixo", -1.1f, R + 10.3f, 137, -60), ("embaixo", .2f, R + 11.1f, 190, -78), ("por trás", -.8f, R + 15.2f, 13, -36), ("a ponta de baixo", .55f, R + 11.0f, 228, -52),
        };

        static IEnumerator Run(DemoFrameRecorder rec, string prep)
        {
            log = new StringBuilder(); yield return new WaitForSeconds(1f); dir = Object.FindFirstObjectByType<NightmareDirector>(); pc = Object.FindFirstObjectByType<PlayerController>(); mz = Object.FindFirstObjectByType<NightmareMaze>(); t0 = Time.time;
            while (dir.CurrentBeat != NightmareBeat.Corridor) yield return null; yield return new WaitForSeconds(0.6f);
            if (prep == "mournstills" || prep == "techstills" || prep == "cocoonstills")
            {
                dir.AdvanceToBeat(NightmareBeat.TheWake); yield return new WaitForSeconds(7.5f); pc.CanMove = false; pc.CanLookOverride = false; float hold = prep == "cocoonstills" ? 4.2f : 1.6f; var stops = prep == "cocoonstills" ? CocoonStops : prep == "techstills" ? Stops.Skip(7).ToArray() : Stops; rec.Begin(stops.Length * hold + 1f, 24, true); t0 = Time.time;
                foreach (var s in stops) { Tp(P(s.u, s.d), s.yaw, s.pitch); Ev(s.n + $": {dir.Wake.Along:F1} m"); yield return new WaitForSeconds(hold); }
                rec.FinishEarly(); yield return Close(); yield break;
            }
            if (prep == "tvtour")
            {   // os pontos escolhidos pelo NightmareTvAudit, para comparar antes e depois do mesmo lugar
                dir.AdvanceToBeat(NightmareBeat.TheWake); yield return new WaitForSeconds(7.5f); pc.CanMove = false; pc.CanLookOverride = false; var pts = File.ReadAllLines("Temp/TvViews.txt").Select(l => l.Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).ToArray(); rec.Begin(pts.Length * 3f + 1f, 24, true); t0 = Time.time;
                foreach (var v in pts) { Ev($"vista {v[0]:F1} {v[1]:F1}"); for (float t = 0f; t < 3f; t += Time.deltaTime) { Tp(new Vector3(v[0], mz.Path[0].y + 0.05f, v[1]), v[2] + Mathf.Lerp(-9f, 9f, t / 3f), v[3]); yield return null; } }
                rec.FinishEarly(); yield return Close(); yield break;
            }
            if (prep == "tvwalk")
            {   // anda de verdade por trás das fileiras de TVs, com colisão, pelo caminho do NightmareTvAudit
                dir.AdvanceToBeat(NightmareBeat.TheWake); yield return new WaitForSeconds(7.5f); var way = File.ReadAllLines("Temp/TvWalk.txt").Select(l => l.Split(' ').Select(x => float.Parse(x, System.Globalization.CultureInfo.InvariantCulture)).ToArray()).Select(v => new Vector3(v[0], mz.Path[0].y + 0.05f, v[1])).ToList(); Tp(way[0], 0, 0); pc.CanMove = true; float slow = pc.WalkSpeed; pc.WalkSpeed = 2.6f; var stick = InputSystem.AddDevice<Gamepad>("WakeGamepad"); var wall = dir.Wake.Tvs; var cam = Camera.main.transform; yield return new WaitForSeconds(.5f);
                rec.Begin(75f, 24, true); t0 = Time.time; int i = 0, inside = 0, frames = 0; float stuck = Time.time, walked = 0f; Vector3 last = pc.transform.position, prev = last;
                while (i < way.Count && Time.time - t0 < 73f)
                {
                    Vector3 me = pc.transform.position, to = way[i] - me; to.y = 0; if (to.magnitude < .45f) { i++; continue; } Steer(stick, way[Mathf.Min(i + 1, way.Count - 1)] - me, true, false); frames++; if (NightmareTvAudit.Inside(wall, cam.position)) inside++; walked += Vector3.Distance(me, prev); prev = me;
                    if ((me - last).sqrMagnitude > .09f) { last = me; stuck = Time.time; } else if (Time.time - stuck > 4f) { Ev($"PRESA no passo {i} de {way.Count}: " + string.Join(", ", Physics.OverlapCapsule(me + Vector3.up * .35f, me + Vector3.up * 1.5f, .5f, -1, QueryTriggerInteraction.Ignore).Select(c => c.name).Distinct())); break; } yield return null;
                }
                Ev($"passo {i} de {way.Count}, andou {walked:F0} m, olho dentro de TV em {inside} de {frames} quadros"); InputSystem.QueueStateEvent(stick, new GamepadState()); InputSystem.RemoveDevice(stick); pc.WalkSpeed = slow; rec.FinishEarly(); yield return Close(); yield break;
            }
            if (prep.StartsWith("ritualfps"))   // desempenho do ritual, plano a plano (Temp/RitualFps.txt); "ritualfpsoff": sem o casulo
            {
                QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; var by = typeof(NightmareRitual).GetField("shotName", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance); if (prep.EndsWith("off")) foreach (var x in dir.Wake.Cocoon.GetComponentsInChildren<Renderer>(true)) x.enabled = false;
                dir.AdvanceToBeat(NightmareBeat.TheRitual); while (!dir.Ritual.Running) yield return null; var got = new List<(string s, float dt, float T)>(); var rt = new RenderTexture(1920, 1080, 24, RenderTextureFormat.DefaultHDR); while (dir.CurrentBeat == NightmareBeat.TheRitual && got.Count < 9000) { foreach (var c in Camera.allCameras) if (c.targetTexture == null) c.targetTexture = rt; yield return null; got.Add(((string)by.GetValue(dir.Ritual) ?? "-", Time.unscaledDeltaTime, dir.Ritual.T)); }
                File.WriteAllText("Temp/RitualFps.txt", $"{prep}: média {got.Count / got.Sum(q => q.dt):F0} fps em 1920x1080\n" + string.Join("\n", got.GroupBy(q => q.s).Select(g => $"  {g.Count() / g.Sum(q => q.dt),4:F0} fps, pior {g.Max(q => q.dt) * 1000f,4:F0} ms  {g.Key}")) + "\n  quadros mais lentos (relógio: ms): " + string.Join("  ", got.Skip(3).OrderByDescending(q => q.dt).Take(12).OrderBy(q => q.T).Select(q => $"{q.T:F2}: {q.dt * 1000f:F0}")));  GameScreenshotTool.FinishNow = true; yield break;
            }
            if (prep == "ritualthrow") { dir.AdvanceToBeat(NightmareBeat.TheRitual); while (!dir.Ritual.Running) yield return null; rec.Begin(24f, 24, true); t0 = Time.time; while (dir.Ritual.Running && dir.Ritual.T < 17.9f) yield return null; rec.FinishEarly(); yield return Close(); yield break; }   // da porta até ela esticada no símbolo
            if (prep == "ritualend") { dir.AdvanceToBeat(NightmareBeat.TheRitual); while (!dir.Ritual.Running) yield return null; rec.Begin(52f, 24, true); t0 = Time.time; yield return WaitEnd(dir); rec.FinishEarly(); yield return Close(); yield break; }
            if (endOnly)
            {   // da sala até o fim do agarrão
                dir.AdvanceToBeat(NightmareBeat.TheWake); yield return new WaitForSeconds(6.8f); Tp(P(0, R - 1.5f), 180, 0); yield return new WaitForSeconds(0.6f); rec.Begin(95f, 24, true); t0 = Time.time; var pd = InputSystem.AddDevice<Gamepad>("WakeGamepad"); yield return Cross(pd, dir, pc, mz, Ev, false); InputSystem.RemoveDevice(pd); yield return WaitEnd(dir); Ev("fim"); rec.FinishEarly(); yield return Close(); yield break;
            }
            // o fim da reta, com a criatura no encalço
            var cr = new SerializedObject(dir).FindProperty("creatureObject").objectReferenceValue as GameObject; cr.SetActive(true); cr.transform.SetPositionAndRotation(P(0, 209f), Quaternion.Euler(0, 180, 0)); dir.AdvanceToBeat(NightmareBeat.TheChase); while (dir.CurrentBeat != NightmareBeat.TheChase) yield return null; yield return null; Tp(P(0, 222f), 180, 0); cr.transform.position = P(0, 209f); yield return new WaitForSeconds(0.3f);
            bool fps = prep == "mournfps"; if (!fps) rec.Begin(130f, 24, true); t0 = Time.time; var pad = InputSystem.AddDevice<Gamepad>("WakeGamepad"); if (fps) { QualitySettings.vSyncCount = 0; Application.targetFrameRate = -1; }
            var door = dir.Wake.Entry; float lim = Time.time + 30f; while (dir.CurrentBeat == NightmareBeat.TheChase && Time.time < lim) { Vector3 me = pc.transform.position; float left = me.z - door.transform.position.z; bool go = left > 1.25f || door.OpenAmount > 0.85f; Steer(pad, P(0, F + 3f) - me, go, true); if (!go) Use(door); yield return null; }
            Ev($"beat {dir.CurrentBeat}"); if (fps) dir.StartCoroutine(Hitch(dir.Wake.Collapse)); if (prep == "collapseshow") { InputSystem.QueueStateEvent(pad, new GamepadState()); dir.StartCoroutine(PopCheck(dir.Wake.Collapse)); for (float q = 0f; q < 11.5f; q += Time.deltaTime) { if (Mathf.Repeat(q, 1f) < Time.deltaTime) Ev($"a {dir.Wake.Along:F2} m da porta, controle {pc.CanMove}, D6 {(dir.Wake.Entry.IsSealed ? "soterrada" : "")}"); yield return null; } InputSystem.RemoveDevice(pad); rec.FinishEarly(); yield return Close(); yield break; }
            yield return Cross(pad, dir, pc, mz, Ev, fps); InputSystem.QueueStateEvent(pad, new GamepadState()); InputSystem.RemoveDevice(pad); if (!fps) yield return WaitEnd(dir); Ev("fim"); if (!fps) { rec.FinishEarly(); yield return Close(); } else GameScreenshotTool.FinishNow = true;
        }

        /// <summary>Tempo de quadro de verdade durante o desabamento: um engasgo faria os pedaços pularem para o meio da queda.</summary>
        static IEnumerator Hitch(NightmareCollapse c) { while (c != null && !c.Fallen) yield return null; var l = new List<float>(); for (float t = 0f; t < 7f; t += Time.unscaledDeltaTime) { yield return null; l.Add(Time.unscaledDeltaTime); } float acc = 0f; var bad = new List<string>(); foreach (var q in l) { acc += q; if (q > 0.04f) bad.Add($"{acc:F2}s:{q * 1000f:F0}"); } int at = l.IndexOf(l.Max()); Ev("quadros lentos (s:ms): " + string.Join(" ", bad)); Ev($"desabamento em tempo real: {l.Count / l.Sum():F0} fps, pior quadro {l.Max() * 1000f:F0} ms aos {l.Take(at).Sum():F2} s, {l.Count(q => q > 0.05f)} quadros acima de 50 ms"); }

        /// <summary>Nada pode surgir à vista: acusa todo pedaço que aparece já abaixo do forro, some, ou salta mais do que a queda explica.</summary>
        static IEnumerator PopCheck(NightmareCollapse c)
        {
            const float H = 5.285f; var rs = c.GetComponentsInChildren<MeshRenderer>(true).Where(r => r.transform.parent && (r.transform.parent.name.StartsWith("P_") || r.transform.parent.name.StartsWith("M_"))).ToArray(); var was = new Vector3[rs.Length]; var seen = new bool[rs.Length]; var chips = c.GetComponentsInChildren<ParticleSystem>(true).First(p => p.name == "Cacos"); var buf = new ParticleSystem.Particle[400]; var old = new Dictionary<uint, Vector3>(); int bad = 0, entered = 0, chipIn = 0; float t = 0f, near = 99f; var cam = Camera.main;
            while (t < 11f && c != null)
            {
                float dt = Time.deltaTime; t += dt; for (int i = 0; i < rs.Length; i++) { bool on = rs[i].enabled && rs[i].gameObject.activeInHierarchy; Vector3 p = c.transform.InverseTransformPoint(rs[i].transform.position); if (on && !seen[i] && p.y < H - 0.05f) { bad++; Ev($"SURGIU {rs[i].transform.parent.name} a {p.y:F2} m do chão"); } if (seen[i] && !on) { bad++; Ev($"SUMIU {rs[i].transform.parent.name}"); } if (seen[i] && on && (p - was[i]).magnitude > 15f * dt + 0.12f) { bad++; Ev($"SALTOU {rs[i].transform.parent.name} {(p - was[i]).magnitude:F2} m"); } if (seen[i] && on && was[i].y >= H && p.y < H) entered++; seen[i] = on; was[i] = p; if (on && p.y < H) near = Mathf.Min(near, Vector3.Distance(rs[i].bounds.center, cam.transform.position)); }
                int n = chips.GetParticles(buf); var now = new Dictionary<uint, Vector3>(); for (int k = 0; k < n; k++) { Vector3 p = c.transform.InverseTransformPoint(buf[k].position); now[buf[k].randomSeed] = p; if (!old.TryGetValue(buf[k].randomSeed, out var q)) { chipIn++; if (p.y < H - 0.45f) { bad++; Ev($"CACO SURGIU a {p.y:F2} m do chão"); } } else if ((p - q).magnitude > 15f * dt + 0.12f) { bad++; Ev($"CACO SALTOU {(p - q).magnitude:F2} m"); } } foreach (var k in old.Keys) if (!now.ContainsKey(k)) { bad++; Ev("CACO SUMIU"); } old = now; yield return null;
            }
            Ev($"verificador: {bad} aparições erradas; {entered} de {rs.Length} pedaços e {chipIn} cacos entraram caindo do forro; o mais perto do rosto ficou a {near:F2} m");
        }

        /// <summary>Do ritual até alguns segundos de cafeteria (ou só o fim, sem GameManager).</summary>
        static IEnumerator WaitEnd(NightmareDirector d) { float w = Time.time; while (d != null && d.Ritual != null && d.CurrentBeat == NightmareBeat.TheRitual && Time.time - w < 45f) yield return null; Ev(d != null ? $"beat {d.CurrentBeat}, relógio do ritual {d.Ritual.T:F2}" : "a cena já trocou"); yield return new WaitForSeconds(7.5f); Ev("cena " + UnityEngine.SceneManagement.SceneManager.GetActiveScene().name); }
        static bool endOnly;
        static float noUse; static void Use(NightmareMazeDoor door) { var pi = pc.GetComponent<PlayerInteraction>(); if (Time.time < noUse || !door.CanInteract) return; noUse = Time.time + 0.6f; if (!ReferenceEquals(pi.Current, door)) { Ev($"porta {door.name} fora da mira: {(pi.Current as Component)?.name ?? "nada"}, interação {pi.InteractionEnabled}"); return; } Ev($"porta {door.name}: \"{door.InteractionPrompt}\""); door.Interact(pi); }
        static void Steer(Gamepad pad, Vector3 to, bool go, bool run) { to.y = 0; if (to.sqrMagnitude > 0.001f) pc.transform.rotation = Quaternion.RotateTowards(pc.transform.rotation, Quaternion.LookRotation(to), 150f * Time.deltaTime); var st = new GamepadState { leftStick = go && Vector3.Angle(pc.transform.forward, to) < 50f ? Vector2.up : Vector2.zero }; if (run && go) st = st.WithButton(GamepadButton.LeftStick); InputSystem.QueueStateEvent(pad, st); }

        /// <summary>Da porta que bateu até a última: espera a luz, atravessa entre as que choram, para no pentagrama e abre a D7.</summary>
        internal static IEnumerator Cross(Gamepad pad, NightmareDirector d, PlayerController p, NightmareMaze m, System.Action<string> ev, bool fps)
        {
            dir = d; pc = p; mz = m; var wk = d.Wake; if (log == null) say = ev; if (d.CurrentBeat != NightmareBeat.TheWake) { ev("NÃO chegou ao TheWake"); yield break; } var ft = new List<(string where, float dt)>();
            float q0 = Time.time; while (!endOnly && Time.time - q0 < 0.5f) { Steer(pad, P(0, F + 6f) - pc.transform.position, wk.Along < 1.6f, false); yield return null; } if (!endOnly) InputSystem.QueueStateEvent(pad, new GamepadState()); while (!endOnly && (Time.time - q0 < 2f || !pc.CanMove) && Time.time - q0 < 16f) yield return null; ev($"controle de volta em {Time.time - q0:F1} s");
            var way = wk.Lane.Where((q, k) => k % 3 == 0 && Vector3.Dot(q - wk.Entry.transform.position, wk.Entry.transform.forward) > Mathf.Max(2.2f, wk.Along - 0.3f)).ToList(); if (endOnly) way.Clear(); way.Add(P(0, R + 1f)); ev("tocando: " + string.Join(", ", Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None).Where(a => a.isPlaying && a.volume > 0.01f).GroupBy(a => a.clip ? a.clip.name : "?").Select(g => $"{g.Key} ×{g.Count()} vol {g.Max(a => a.volume):F2} ({g.First().name}, a {g.Min(a => Vector3.Distance(a.transform.position, pc.transform.position)):F0} m)"))); ev($"fresta: {way.Count} pontos, {wk.Mourners.Length} corpos"); float squeezed = 0f; bool looked = false; way.Add(P(0, R + 11.2f)); int i = 0; float stuck = Time.time, tick = 0; Vector3 last = pc.transform.position;
            while (i < way.Count && d.CurrentBeat == NightmareBeat.TheWake)
            {
                if (wk.Squeeze > 0.3f) squeezed += Time.deltaTime; if (!looked && !endOnly && !fps && wk.Along > 23.4f) { looked = true; ev("olha para trás"); for (float q = 0f; q < 3.1f; q += Time.deltaTime) { Steer(pad, wk.Entry.transform.position - pc.transform.position, false, false); yield return null; } stuck = Time.time; }
                Vector3 me = pc.transform.position, to = way[i] - me; to.y = 0; if (to.magnitude < 0.22f || (!endOnly && i < way.Count - 2 && Vector3.Dot(to, wk.Entry.transform.forward) < 0.08f)) { i++; continue; } Vector3 ahead = way[Mathf.Min(i + 1, way.Count - 1)] - me; Steer(pad, to.magnitude < 0.6f ? Vector3.Lerp(ahead, to, to.magnitude / 0.6f) : to, true, false);
                if (Time.time > tick) { tick = Time.time + 4f; ev($"   {wk.Along:F1} m depois da porta, aperto {wk.Squeeze:F1}, passo {pc.WalkSpeed:F2} m/s"); } if ((me - last).sqrMagnitude > 0.09f) { last = me; stuck = Time.time; } else if (Time.time - stuck > 6f) { ev($"PRESA a {wk.Along:F1} m, u {me.x - P(0, 0).x:F2}, alvo {i} u {way[i].x - P(0, 0).x:F2} a {to.magnitude:F2} m, encostada em: " + string.Join(", ", Physics.OverlapCapsule(me + Vector3.up * 0.35f, me + Vector3.up * 1.5f, 0.55f, ~0, QueryTriggerInteraction.Ignore).Select(c => c.name).Distinct())); yield break; }
                if (fps) ft.Add((wk.Along < R - F ? "corredor" : "sala", Time.unscaledDeltaTime)); yield return null;
            }
            ev($"espremida por {squeezed:F0} s"); ev("no pentagrama"); float w = Time.time; while (Time.time - w < 6.2f) { float k = Time.time - w; Steer(pad, k < 2.2f ? P(-3f, R + 13f) - pc.transform.position : P(0, R + 30f) - pc.transform.position, false, false); if (fps) ft.Add(("sala", Time.unscaledDeltaTime)); yield return null; }
            var door = wk.Exit; w = Time.time; while (d.CurrentBeat == NightmareBeat.TheWake && Time.time - w < 40f) { Vector3 me = pc.transform.position; bool go = me.z - door.transform.position.z > 1.25f; if (!wk.Leaving) { Steer(pad, P(0, R + 30f) - me, go, false); if (!go) Use(door); } else InputSystem.QueueStateEvent(pad, new GamepadState()); if (fps) ft.Add(("sala", Time.unscaledDeltaTime)); yield return null; }
            ev($"beat {d.CurrentBeat}, a {Vector3.Distance(pc.transform.position, wk.Exit.transform.position):F2} m da última porta");
            if (fps) { var sb = new StringBuilder(); foreach (var g in ft.GroupBy(k => k.where)) { var o = g.Select(k => k.dt).OrderByDescending(k => k).ToList(); sb.AppendLine($"{g.Key}: média {o.Count / o.Sum():F0} fps, 1% pior {1f / o[o.Count / 100]:F0} fps, pior quadro {o[0] * 1000:F0} ms, {o.Count} quadros"); } File.WriteAllText("Temp/WakeFps.txt", sb.ToString()); }
        }

        static IEnumerator Close() { while (!File.Exists(Path.Combine(DemoFrameRecorder.OutputDir, "done.txt"))) yield return null; yield return new WaitForSecondsRealtime(0.5f); GameScreenshotTool.FinishNow = true; }
    }
}
