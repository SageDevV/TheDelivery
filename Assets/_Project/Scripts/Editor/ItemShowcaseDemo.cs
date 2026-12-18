using System.Collections;
using System.Linq;
using System.Reflection;
using System.Text;
using TheDelivery.Act5;
using TheDelivery.Act6;
using TheDelivery.Act7;
using TheDelivery.Core;
using TheDelivery.Interaction;
using TheDelivery.Items;
using TheDelivery.Narrative;
using TheDelivery.Player;
using TheDelivery.UI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using UnityEditor;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// "itemshowcase" (2026-12-17): evidência da vitrine de item novo. Passa pelos atos com itens e pega cada um
    /// pelo caminho real do jogo (a interação de F do objeto): Ato 5 (barra, arame, gancho montado, chave),
    /// Ato 3 (a sacola que o entregador estende), Ato 6 (o galão), Ato 7 (isqueiro no bolso, pé-de-cabra,
    /// fusível, revólver). Marcador: "400 Assets/Scenes/Boot.unity itemshowcase".
    /// </summary>
    [InitializeOnLoad]
    public static class ItemShowcaseDemo
    {
        static ItemShowcaseDemo() => GameScreenshotTool.PlayReady += p =>
        {
            if (p != "itemshowcase" && p != "itemshowcase5" && p != "inventory" && p != "inventorylook" && p != "combine") return;
            onlyAct5 = p == "itemshowcase5";
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.StartCoroutine(p == "combine" ? RunCombine(rec) : p == "inventorylook" ? RunLook(rec) : p == "inventory" ? RunInventory(rec) : Run(rec));
        };

        private static Text caption;
        private static bool onlyAct5;   // "itemshowcase5": só a cela do Ato 5 (gravação curta)
        private static readonly StringBuilder log = new StringBuilder();
        private const BindingFlags NP = BindingFlags.NonPublic | BindingFlags.Instance;

        private static void BuildOverlay()
        {
            var go = new GameObject("ItemDemoOverlay");
            Object.DontDestroyOnLoad(go);
            var cv = go.AddComponent<Canvas>(); cv.renderMode = RenderMode.ScreenSpaceOverlay; cv.sortingOrder = 200;
            var sc = go.AddComponent<CanvasScaler>(); sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; sc.referenceResolution = new Vector2(1920, 1080);
            caption = new GameObject("Caption").AddComponent<Text>(); caption.transform.SetParent(go.transform, false);
            caption.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); caption.fontSize = 34;
            caption.alignment = TextAnchor.UpperCenter; caption.color = Color.white;
            var sh = caption.gameObject.AddComponent<Outline>(); sh.effectColor = new Color(0, 0, 0, 0.9f); sh.effectDistance = new Vector2(2, -2);
            var r = caption.rectTransform; r.anchorMin = r.anchorMax = new Vector2(0.5f, 1f); r.pivot = new Vector2(0.5f, 1f);
            r.sizeDelta = new Vector2(1800, 120); r.anchoredPosition = new Vector2(0, -30);
        }

        private static void Say(string s) { caption.text = s; log.AppendLine($"[{Time.unscaledTime:0.0}] {s.Replace('\n', ' ')}"); }

        private static PlayerController Pc => Object.FindAnyObjectByType<PlayerController>();
        private static PlayerInteraction Pi => Object.FindAnyObjectByType<PlayerInteraction>();

        /// <summary>Põe a Clear a ~dist do alvo, num ponto de navmesh com vista livre, olhando para ele.</summary>
        private static void Aim(Vector3 target, float dist = 1.1f, Transform ignore = null, Vector3? avoid = null)
        {
            var pc = Pc; var cc = pc.GetComponent<CharacterController>();
            Vector3 best = pc.transform.position; float bestScore = float.MaxValue;
            for (int i = 0; i < 16; i++)
            {
                float a = i / 16f * Mathf.PI * 2f;
                Vector3 c = target + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * dist;
                if (!NavMesh.SamplePosition(new Vector3(c.x, target.y, c.z), out var h, 1.5f, NavMesh.AllAreas)) continue;
                Vector3 eye = h.position + Vector3.up * 1.55f;
                float off = Vector3.Distance(new Vector3(h.position.x, 0, h.position.z), new Vector3(c.x, 0, c.z));
                float score = off + Mathf.Abs(h.position.y - (target.y - 0.8f)) * 0.3f;
                if (Physics.Linecast(eye, target, out var hit, ~0, QueryTriggerInteraction.Ignore)
                    && (ignore == null || !hit.transform.IsChildOf(ignore)) && hit.distance < Vector3.Distance(eye, target) - 0.25f) score += 5f;
                if (avoid.HasValue && Vector3.Distance(h.position, avoid.Value) < Vector3.Distance(target, avoid.Value)) score += 8f;
                if (score < bestScore) { bestScore = score; best = h.position; }
            }
            Vector3 flat = Vector3.ProjectOnPlane(target - best, Vector3.up);
            float yaw = flat.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(flat).eulerAngles.y : pc.transform.eulerAngles.y;
            cc.enabled = false; pc.transform.SetPositionAndRotation(best, Quaternion.Euler(0f, yaw, 0f)); cc.enabled = true;
            float eyeH = pc.EyeHeight > 0.5f ? pc.EyeHeight : 1.55f;
            float pitch = Mathf.Atan2(best.y + eyeH - target.y, Mathf.Max(0.2f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.SyncCameraState(pitch, eyeH);
            var cam = Camera.main; if (cam != null && cam.transform.parent != null) cam.transform.parent.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            log.AppendLine($"   aim: clear {best} yaw {yaw:0} pitch {pitch:0} -> alvo {target} (score {bestScore:0.00})");
        }

        private static Vector3 Center(Component c)
        {
            var rs = c.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) { var col = c.GetComponentInChildren<Collider>(true); return col != null ? col.bounds.center : c.transform.position; }
            Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds); return b.center;
        }

        /// <summary>Mira, espera o HUD mostrar o prompt e "aperta F" (chama a interação do objeto, como o PlayerInteraction faz).</summary>
        private static IEnumerator Take(IInteractable target, Vector3 at, string label, float dist = 1.1f)
        {
            var comp = target as Component;
            Aim(at, dist, comp != null ? comp.transform : null);
            float until = Time.unscaledTime + 1.6f;
            while (Time.unscaledTime < until) yield return null;
            var pi = Pi;
            log.AppendLine($"   foco do HUD: {(pi.Current == target ? "no alvo" : pi.Current == null ? "nada" : (pi.Current as Component)?.name)} · prompt \"{target.InteractionPrompt}\" · pode={target.CanInteract}");
            target.Interact(pi);
            yield return WaitShowcase(label);
        }

        private static IEnumerator WaitShowcase(string label)
        {
            float t = Time.unscaledTime + 3f;
            while (!ItemShowcase.IsShowing && Time.unscaledTime < t) yield return null;
            log.AppendLine($"   vitrine {(ItemShowcase.IsShowing ? "ABRIU" : "NÃO abriu")} ({label}) · timeScale {Time.timeScale}");
            while (ItemShowcase.IsShowing) yield return null;
            log.AppendLine($"   vitrine fechou · timeScale {Time.timeScale} · CanMove {Pc.CanMove}");
            float u = Time.unscaledTime + 0.8f;
            while (Time.unscaledTime < u) yield return null;
        }

        private static IEnumerator WaitScripted(string label, float timeout = 60f)
        {
            float t = Time.unscaledTime + timeout;
            ScriptedItemPrompt p = null;
            while (Time.unscaledTime < t)
            {
                p = Object.FindObjectsByType<ScriptedItemPrompt>(FindObjectsSortMode.None).FirstOrDefault(x => x.CanInteract);
                if (p != null) break;
                yield return null;
            }
            if (p == null) { log.AppendLine($"   prompt de roteiro NÃO apareceu ({label})"); yield break; }
            log.AppendLine($"   prompt de roteiro: \"{p.InteractionPrompt}\" · foco do HUD {(Pi.Current == (IInteractable)p ? "no alvo" : "outro")}");
            float u = Time.unscaledTime + 1.8f;
            while (Time.unscaledTime < u) yield return null;
            p.Interact(Pi);
            yield return WaitShowcase(label);
        }

        private static IEnumerator Load(GameAct act, GameScene scene, string sceneName)
        {
            GameManager.Instance.GoToAct(act, scene);
            yield return new WaitUntil(() => SceneManager.GetActiveScene().name == sceneName && Pc != null);
            float u = Time.unscaledTime + 1.5f;
            while (Time.unscaledTime < u) yield return null;
        }

        private static IEnumerator Wait(float s) { float u = Time.unscaledTime + s; while (Time.unscaledTime < u) yield return null; }

        private static void LogJourney(string when)
        {
            var sb = new StringBuilder($"   inventário ({when}):");
            foreach (var it in JourneyItems.All)
            {
                var st = JourneyItems.StateOf(it.Id);
                if (st != JourneyState.NotFound) sb.Append($" {it.Id}={st}");
            }
            log.AppendLine(sb.ToString());
        }

        /// <summary>Abre o inventário (tecla I, mesmas travas), passa pelos itens pedidos e fecha.</summary>
        private static IEnumerator ShowInventory(string text, params string[] ids)
        {
            var pc = Pc; if (pc != null) pc.CanMove = true;
            yield return Wait(0.4f);
            Say(text);
            LogJourney(text.Split('\n')[0]);
            bool ok = InventoryMenu.TryOpen();
            log.AppendLine($"   inventário abriu: {ok}");
            if (!ok) yield break;
            yield return Wait(1.4f);
            foreach (var id in ids) { InventoryMenu.SelectItem(id); yield return Wait(2.2f); }
            InventoryMenu.RequestClose();
            yield return Wait(0.8f);
        }

        /// <summary>Abre o inventário, marca <paramref name="a"/>, junta com <paramref name="b"/> e espera a vitrine + a volta.</summary>
        private static IEnumerator CombineInInventory(string a, string b)
        {
            yield return Wait(3.5f);
            var pc = Pc; if (pc != null) pc.CanMove = true;
            bool ok = InventoryMenu.TryOpen();
            log.AppendLine($"   inventário abriu (combinar): {ok}");
            if (!ok) yield break;
            yield return Wait(1.2f);
            InventoryMenu.SelectItem(a);
            yield return Wait(0.8f);
            InventoryMenu.PressCombine();
            yield return Wait(0.8f);
            InventoryMenu.SelectItem(b);
            yield return Wait(1.0f);
            InventoryMenu.PressCombine();
            { float u = Time.unscaledTime + 4f; while (Time.unscaledTime < u && !ItemShowcase.IsShowing) yield return null; }
            while (ItemShowcase.IsShowing) yield return null;
            { float u = Time.unscaledTime + 5f; while (Time.unscaledTime < u && !InventoryMenu.IsOpen) yield return null; }
            yield return Wait(1.2f);
            InventoryMenu.RequestClose();
            yield return Wait(0.8f);
        }

        /// <summary>Usa um objeto que exige item (sem vitrine: nada novo entra).</summary>
        private static IEnumerator Use(IInteractable target, Vector3 at, float dist = 1.0f)
        {
            var comp = target as Component;
            Aim(at, dist, comp != null ? comp.transform : null);
            yield return Wait(1.4f);
            log.AppendLine($"   usar \"{target.InteractionPrompt}\" · pode={target.CanInteract}");
            target.Interact(Pi);
            yield return Wait(1.2f);
        }

        /// <summary>
        /// "inventory" (2026-12-17): o inventário da jornada. Ato 5: barra + arame → abre (os dois NA BOLSA); monta o
        /// gancho → abre (barra e arame CONSUMIDOS); puxa a chave e destranca a cela → abre (gancho e chave CONSUMIDOS).
        /// Ato 6: o galão. Ato 7: isqueiro (EQUIPÁVEL), pé-de-cabra, fusível e revólver → abre e percorre a lista toda.
        /// Marcador: "420 Assets/Scenes/Boot.unity inventory".
        /// </summary>
        private static IEnumerator RunInventory(DemoFrameRecorder rec)
        {
            ItemShowcase.Opened += n => log.AppendLine($"   >> vitrine: {n}");
            yield return new WaitForSeconds(2f);
            TheDelivery.Persistence.SaveManager.ResetSession();
            BuildOverlay();

            yield return Load(GameAct.ActEscape, GameScene.Escape, "Escape");
            var d5 = Object.FindAnyObjectByType<Act5Director>();
            while (d5.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            typeof(Act5Director).GetMethod("SetLids", NP)?.Invoke(d5, new object[] { 0f });
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) { fl.LowBattery = false; fl.On = true; }
            rec.Begin(600f, 24, true);
            log.AppendLine("== Ato 5");
            var pz = Object.FindObjectsByType<PuzzleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            PuzzleInteractable P(string id) => pz.First(x => x.Id == id);
            Say("ATO 5 — ela pega a barra de ferro");
            yield return Take(P("LoosePanel"), Center(P("LoosePanel")), "barra");
            yield return ShowInventory("INVENTÁRIO (tecla I) — a barra está NA BOLSA", "rod");
            Say("ATO 5 — e o arame do balde");
            // o gancho é montado logo depois do arame: abre o inventário antes do prompt de montar
            yield return Take(P("Bucket"), Center(P("Bucket")) + Vector3.up * 0.1f, "arame");
            Say("ATO 5 — ela combina o gancho com a barra e o arame (I, C)");
            yield return CombineInInventory("rod", "wire");
            yield return ShowInventory("INVENTÁRIO — a barra e o arame viraram o gancho: CONSUMIDOS", "rod", "wire", "hook");
            Say("ATO 5 — o gancho puxa a chave pelas grades");
            var key = P("KeyReach");
            yield return Take(key, Center(key), "chave", 0.9f);
            Say("ATO 5 — a chave destranca a cela");
            var lockP = P("CellLock");
            yield return Use(lockP, Center(lockP), 0.9f);
            yield return ShowInventory("INVENTÁRIO — o gancho e a chave já foram usados: CONSUMIDOS", "hook", "key");

            yield return Load(GameAct.ActHighway, GameScene.Highway, "Highway");
            log.AppendLine("== Ato 6");
            var d6 = Object.FindAnyObjectByType<Act6Director>();
            d6.AdvanceToBeat(Act6Beat.Village);
            yield return Wait(2.5f);
            var can = typeof(Act6Director).GetField("jerrycanUse", NP)?.GetValue(d6) as Act6Usable;
            var canGo = typeof(Act6Director).GetField("jerrycanInVillage", NP)?.GetValue(d6) as GameObject;
            var fl6 = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl6 != null) { fl6.LowBattery = false; fl6.On = true; }
            Say("ATO 6 — o galão de gasolina na vila");
            if (can != null) yield return Take(can, canGo != null ? Center(canGo.transform) : Center(can), "galão", 1.0f);

            yield return Load(GameAct.ActFinal, GameScene.Finale, "Finale");
            log.AppendLine("== Ato 7");
            var d7 = Object.FindAnyObjectByType<Act7Director>();
            d7.AdvanceToBeat(Act7Beat.PostCrashWake);
            Say("ATO 7 — o isqueiro do bolso");
            yield return WaitScripted("isqueiro", 90f);
            yield return ShowInventory("INVENTÁRIO — o isqueiro é EQUIPÁVEL (vai na mão como luz)", "lighter", "jerrycan");
            var picks = Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wp in picks.OrderBy(w => w.InteractionPrompt.Contains("cabra") ? 0 : 1))
            {
                if (!wp.gameObject.activeSelf) wp.gameObject.SetActive(true);
                Say("ATO 7 — " + wp.InteractionPrompt);
                yield return Take(wp, Center(wp), wp.InteractionPrompt, 1.0f);
            }
            d7.AdvanceToBeat(Act7Beat.PrecinctArmory);
            Act7WeaponPickup gp = null;
            { float u = Time.unscaledTime + 20f; while (Time.unscaledTime < u && (gp == null || !gp.CanInteract)) { gp = Object.FindAnyObjectByType<Act7WeaponPickup>(); yield return null; } }
            Say("ATO 7 — o revólver do agente morto");
            if (gp != null && gp.CanInteract) yield return Take(gp, Center(gp.WorldModel != null ? gp.WorldModel.transform : gp.transform), "revólver", 1.0f);
            var lenin = Object.FindAnyObjectByType<TheDelivery.AI.AntagonistAI>();
            if (lenin != null) lenin.SuspendForDirector();
            yield return ShowInventory("INVENTÁRIO — a jornada inteira até aqui",
                "rod", "wire", "hook", "key", "jerrycan", "lighter", "crowbar", "fuse", "revolver");
            Say("");
            yield return Wait(1.0f);
            LogJourney("fim");
            System.IO.Directory.CreateDirectory("Temp/DemoFrames");
            System.IO.File.WriteAllText("Temp/DemoFrames/log.txt", log.ToString());
            rec.FinishEarly();
        }

        /// <summary>
        /// "inventorylook" (2026-12-17): o visual do inventário ao lado da referência. Abre o caderno de anotações
        /// (Tab) e depois o inventário (I) com os 12 itens nas quatro situações (equipável, na bolsa, consumido,
        /// quebrado), percorrendo a lista. Marcador: "60 Assets/Scenes/Boot.unity inventorylook".
        /// </summary>
        private static IEnumerator RunLook(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(2f);
            TheDelivery.Persistence.SaveManager.ResetSession();
            BuildOverlay();
            yield return Load(GameAct.ActEscape, GameScene.Escape, "Escape");
            var d5 = Object.FindAnyObjectByType<Act5Director>();
            while (d5.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            typeof(Act5Director).GetMethod("SetLids", NP)?.Invoke(d5, new object[] { 0f });
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) { fl.LowBattery = false; fl.On = true; }
            foreach (var it in JourneyItems.All) JourneyItems.Grant(it.Id);
            foreach (var id in new[] { "food_bag", "burger", "rod", "wire", "hook", "key", "jerrycan" }) JourneyItems.Consume(id);
            JourneyItems.Break("phone");
            var lore = TheDelivery.Narrative.LoreCatalog.Instance;
            for (int i = 0; i < lore.Entries.Count && i < 4; i++) lore.Entries[i].Collect();
            LogJourney("estado montado");
            var pc = Pc; if (pc != null) pc.CanMove = true;
            yield return Wait(1.0f);
            rec.Begin(120f, 24, true);
            Say("REFERÊNCIA — o caderno de anotações (Tab)");
            yield return Wait(1.2f);
            Say("");
            typeof(PauseMenu).GetMethod("OpenMenu", NP)?.Invoke(PauseMenu.Instance, new object[] { true });
            yield return Wait(3.5f);
            PauseMenu.Instance.Resume();
            yield return Wait(1.0f);
            Say("INVENTÁRIO (I) — no mesmo caderno");
            yield return Wait(1.2f);
            Say("");
            bool ok = InventoryMenu.TryOpen();
            log.AppendLine($"   inventário abriu: {ok}");
            yield return Wait(2.6f);
            foreach (var id in new[] { "revolver", "crowbar", "fuse", "jerrycan", "phone", "key", "hook", "burger", "food_bag" })
            { InventoryMenu.SelectItem(id); yield return Wait(2.0f); }
            InventoryMenu.RequestClose();
            yield return Wait(1.0f);
            System.IO.Directory.CreateDirectory("Temp/DemoFrames");
            System.IO.File.WriteAllText("Temp/DemoFrames/log.txt", log.ToString());
            rec.FinishEarly();
        }

        /// <summary>
        /// "combine" (2026-12-17): COMBINAR itens no inventário, na cela do Ato 5. Pega a barra → abre o inventário e
        /// tenta combinar (sozinha, não tem com o que juntar) → pega o arame (pensamento + dica das teclas) → abre o
        /// inventário, marca a barra (C) e junta com o arame (C) → vitrine do gancho ("Barra de ferro + Arame") →
        /// volta ao inventário no gancho (barra e arame CONSUMIDOS) → o gancho puxa a chave → destranca a cela.
        /// Marcador: "150 Assets/Scenes/Boot.unity combine".
        /// </summary>
        private static IEnumerator RunCombine(DemoFrameRecorder rec)
        {
            ItemShowcase.Opened += n => log.AppendLine($"   >> vitrine: {n}");
            yield return new WaitForSeconds(2f);
            TheDelivery.Persistence.SaveManager.ResetSession();
            BuildOverlay();
            yield return Load(GameAct.ActEscape, GameScene.Escape, "Escape");
            var d5 = Object.FindAnyObjectByType<Act5Director>();
            while (d5.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            typeof(Act5Director).GetMethod("SetLids", NP)?.Invoke(d5, new object[] { 0f });
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) { fl.LowBattery = false; fl.On = true; }
            rec.Begin(150f, 24, true);
            log.AppendLine("== Ato 5 — combinar");
            var pz = Object.FindObjectsByType<PuzzleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            PuzzleInteractable P(string id) => pz.First(x => x.Id == id);

            Say("ATO 5 — a barra de ferro atrás da chapa solta");
            yield return Take(P("LoosePanel"), Center(P("LoosePanel")), "barra");
            Say("INVENTÁRIO — só com a barra, [C] Combinar não tem com o que juntar");
            yield return Wait(1.6f);
            Say("");
            { var pc = Pc; if (pc != null) pc.CanMove = true; }
            log.AppendLine($"   inventário abriu: {InventoryMenu.TryOpen()}");
            yield return Wait(1.8f);
            InventoryMenu.PressCombine();
            yield return Wait(2.6f);
            InventoryMenu.RequestClose();
            yield return Wait(0.8f);

            Say("ATO 5 — o arame do balde");
            yield return Take(P("Bucket"), Center(P("Bucket")) + Vector3.up * 0.1f, "arame");
            Say("");
            // o diretor: pensamento da dica + a tira "[I] Inventário · [C] Combinar" no alto da tela
            { float u = Time.unscaledTime + 15f; while (Time.unscaledTime < u && !InventoryMenu.HintShowing) yield return null; }
            log.AppendLine($"   dica das teclas na tela: {InventoryMenu.HintShowing}");
            yield return Wait(3.2f);
            log.AppendLine($"   Act5Inventory: {string.Join(", ", Act5Inventory.Items.Select(i => i.id))} · gancho? {Act5Inventory.Has("hook")}");
            Say("INVENTÁRIO — marca a barra (C) e junta com o arame (C)");
            yield return Wait(1.6f);
            Say("");
            { var pc = Pc; if (pc != null) pc.CanMove = true; }
            log.AppendLine($"   inventário abriu: {InventoryMenu.TryOpen()}");
            yield return Wait(1.6f);
            InventoryMenu.SelectItem("rod");
            yield return Wait(1.6f);
            InventoryMenu.PressCombine();
            yield return Wait(2.4f);
            InventoryMenu.PressCombine();
            { float u = Time.unscaledTime + 4f; while (Time.unscaledTime < u && !ItemShowcase.IsShowing) yield return null; }
            log.AppendLine($"   vitrine do resultado: {ItemShowcase.IsShowing}");
            while (ItemShowcase.IsShowing) yield return null;
            { float u = Time.unscaledTime + 5f; while (Time.unscaledTime < u && !InventoryMenu.IsOpen) yield return null; }
            log.AppendLine($"   voltou ao inventário: {InventoryMenu.IsOpen}");
            LogJourney("depois de combinar");
            log.AppendLine($"   Act5Inventory: {string.Join(", ", Act5Inventory.Items.Select(i => i.id))} · gancho? {Act5Inventory.Has("hook")}");
            yield return Wait(2.6f);
            InventoryMenu.SelectItem("rod");
            yield return Wait(1.8f);
            InventoryMenu.SelectItem("wire");
            yield return Wait(1.8f);
            InventoryMenu.SelectItem("hook");
            yield return Wait(1.2f);
            InventoryMenu.RequestClose();
            yield return Wait(0.8f);

            Say("ATO 5 — o gancho alcança a chave pelas grades");
            var key = P("KeyReach");
            yield return Take(key, Center(key), "chave", 0.9f);
            Say("ATO 5 — a chave destranca a cela");
            var lockP = P("CellLock");
            yield return Use(lockP, Center(lockP), 0.9f);
            Say("");
            yield return Wait(1.5f);
            LogJourney("fim");
            System.IO.Directory.CreateDirectory("Temp/DemoFrames");
            System.IO.File.WriteAllText("Temp/DemoFrames/log.txt", log.ToString());
            rec.FinishEarly();
        }

        private static IEnumerator Run(DemoFrameRecorder rec)
        {
            ItemShowcase.Opened += n => log.AppendLine($"   >> vitrine: {n}");
            yield return new WaitForSeconds(2f);
            TheDelivery.Persistence.SaveManager.ResetSession();
            BuildOverlay();

            // ------------------------------------------------ Ato 5
            yield return Load(GameAct.ActEscape, GameScene.Escape, "Escape");
            var d5 = Object.FindAnyObjectByType<Act5Director>();
            while (d5.CurrentBeat != Act5Beat.CellPuzzle) yield return null;
            typeof(Act5Director).GetMethod("SetLids", NP)?.Invoke(d5, new object[] { 0f });
            var fl = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl != null) { fl.LowBattery = false; fl.On = true; }
            rec.Begin(400f, 24, true);
            log.AppendLine("== Ato 5");
            var pz = Object.FindObjectsByType<PuzzleInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            PuzzleInteractable P(string id) => pz.First(x => x.Id == id);
            Say("ATO 5 — a cela do navio\nPuxar a chapa solta: a barra de ferro");
            yield return Take(P("LoosePanel"), Center(P("LoosePanel")), "barra");
            Say("ATO 5 — Revirar o balde: o arame");
            yield return Take(P("Bucket"), Center(P("Bucket")) + Vector3.up * 0.1f, "arame");
            Say("ATO 5 — com a barra e o arame, ela COMBINA o gancho no inventário (I, C)");
            yield return CombineInInventory("rod", "wire");
            Say("ATO 5 — Alcançar a chave pelas grades com o gancho");
            var key = P("KeyReach");
            yield return Take(key, Center(key), "chave", 0.9f);
            if (onlyAct5)
            {
                // o carimbo de item EQUIPÁVEL (vermelho): o isqueiro do Ato 7, mostrado aqui só como exemplo
                Say("EXEMPLO — item equipável (o isqueiro do Ato 7)");
                yield return Wait(1.0f);
                JourneyItems.Pick("lighter", Resources.Load<GameObject>("ItemShowcase/lighter"), "Isqueiro");
                yield return Wait(2.2f);
                // [I] Inventário na vitrine: fecha e abre o inventário
                Say("");
                ItemShowcase.ContinueToInventory();
                { float u = Time.unscaledTime + 5f; while (Time.unscaledTime < u && !InventoryMenu.IsOpen) yield return null; }
                log.AppendLine($"   [I] na vitrine -> inventário aberto: {InventoryMenu.IsOpen}");
                yield return Wait(2.4f);
                InventoryMenu.SelectItem("key");
                yield return Wait(1.8f);
                InventoryMenu.SelectItem("rod");
                yield return Wait(1.8f);
                InventoryMenu.RequestClose();
                { float u = Time.unscaledTime + 1.0f; while (Time.unscaledTime < u) yield return null; }
                System.IO.Directory.CreateDirectory("Temp/DemoFrames");
                System.IO.File.WriteAllText("Temp/DemoFrames/log.txt", log.ToString());
                rec.FinishEarly();
                yield break;
            }

            // ------------------------------------------------ Ato 3
            yield return Load(GameAct.Act3, GameScene.Apartment, "Apartment");
            log.AppendLine("== Ato 3");
            var d3 = Object.FindAnyObjectByType<Act3Director>();
            d3.AdvanceToBeat(Act3Beat.Delivery);
            var door = typeof(Act3Director).GetField("apartmentDoor", NP)?.GetValue(d3) as Door;
            Say("ATO 3 — a campainha: o entregador chega com o lanche");
            float waitBell = Time.unscaledTime + 40f;
            var dm = typeof(Act3Director).GetField("deliveryman", NP)?.GetValue(d3) as GameObject;
            while (Time.unscaledTime < waitBell && !(dm != null && dm.activeInHierarchy && door != null && Vector3.Distance(dm.transform.position, door.transform.position) < 2.2f)) yield return null;
            if (door != null)
            {
                Aim(Center(door), 1.2f, door.transform, dm != null ? dm.transform.position : (Vector3?)null);
                float u = Time.unscaledTime + 1.0f; while (Time.unscaledTime < u) yield return null;
                if (!door.IsOpen) door.Interact(Pi);
                log.AppendLine($"   porta aberta: {door.IsOpen}");
            }
            Say("ATO 3 — depois da conversa ele estende a sacola: F para pegar");
            yield return WaitScripted("sacola", 90f);

            // ------------------------------------------------ Ato 6
            yield return Load(GameAct.ActHighway, GameScene.Highway, "Highway");
            log.AppendLine("== Ato 6");
            var d6 = Object.FindAnyObjectByType<Act6Director>();
            d6.AdvanceToBeat(Act6Beat.Village);
            { float u = Time.unscaledTime + 2.5f; while (Time.unscaledTime < u) yield return null; }
            var can = typeof(Act6Director).GetField("jerrycanUse", NP)?.GetValue(d6) as Act6Usable;
            var canGo = typeof(Act6Director).GetField("jerrycanInVillage", NP)?.GetValue(d6) as GameObject;
            var fl6 = Object.FindAnyObjectByType<PhoneFlashlight>(); if (fl6 != null) { fl6.LowBattery = false; fl6.On = true; }
            Say("ATO 6 — a vila abandonada: o galão de gasolina no galpão");
            if (can != null) yield return Take(can, canGo != null ? Center(canGo.transform) : Center(can), "galão", 1.0f);
            else log.AppendLine("   jerrycanUse ausente");

            // ------------------------------------------------ Ato 7
            yield return Load(GameAct.ActFinal, GameScene.Finale, "Finale");
            log.AppendLine("== Ato 7");
            var d7 = Object.FindAnyObjectByType<Act7Director>();
            d7.AdvanceToBeat(Act7Beat.PostCrashWake);
            Say("ATO 7 — depois da batida o celular morre: ela pega o isqueiro no bolso (F)");
            yield return WaitScripted("isqueiro", 90f);
            var picks = Object.FindObjectsByType<WorldItemPickup>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            foreach (var wp in picks.OrderBy(w => w.InteractionPrompt.Contains("cabra") ? 0 : 1))
            {
                if (!wp.gameObject.activeSelf) wp.gameObject.SetActive(true);
                Say("ATO 7 — " + wp.InteractionPrompt);
                yield return Take(wp, Center(wp), wp.InteractionPrompt, 1.0f);
            }
            d7.AdvanceToBeat(Act7Beat.PrecinctArmory);
            Act7WeaponPickup gp = null;
            { float u = Time.unscaledTime + 20f; while (Time.unscaledTime < u && (gp == null || !gp.CanInteract)) { gp = Object.FindAnyObjectByType<Act7WeaponPickup>(); yield return null; } }
            Say("ATO 7 — a delegacia: o revólver do agente morto");
            if (gp != null && gp.CanInteract) yield return Take(gp, Center(gp.WorldModel != null ? gp.WorldModel.transform : gp.transform), "revólver", 1.0f);
            else log.AppendLine("   revólver indisponível");
            Say("");
            { float u = Time.unscaledTime + 1.0f; while (Time.unscaledTime < u) yield return null; }
            System.IO.Directory.CreateDirectory("Temp/DemoFrames");
            System.IO.File.WriteAllText("Temp/DemoFrames/log.txt", log.ToString());
            rec.FinishEarly();
        }
    }
}
