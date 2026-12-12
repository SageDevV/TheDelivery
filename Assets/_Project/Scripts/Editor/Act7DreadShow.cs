using System.Collections;
using TheDelivery.Act7;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo da PRESENÇA SOMBRIA do Lenin (2026-12-11, "act7dreadshow"): no ferro-velho, isqueiro aceso, ele sai de trás do
    /// monte de sucata, passa debaixo do refletor (que gagueja e apaga), atravessa a pista até a Clear e para a dois passos —
    /// a chama engasga, a imagem fecha, a fumaça preta e as brasas do corpo aparecem no breu. IA e captura desligadas.
    /// Temp/GameScreenshot.pending: "40 Assets/Scenes/Finale.unity act7dreadshow" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7DreadShow
    {
        static Act7DreadShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7dreadshow") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1600, 900);
            rec.StartCoroutine(Show(rec));
        }

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7DreadShow] faltam diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.ScrapyardGateEscape);
            yield return new WaitForSeconds(1.0f);

            GameObject lenin = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == "Act7_LeninStalker" && t.gameObject.scene.IsValid()) { lenin = t.gameObject; break; }
            if (lenin == null) { Debug.LogWarning("[Act7DreadShow] Lenin não encontrado"); yield break; }
            lenin.SetActive(true);
            Pacify();
            var agent = lenin.GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;
            var anim = lenin.GetComponentInChildren<Animator>();
            var dread = lenin.GetComponent<Act7KillerDread>();
            if (dread != null) dread.Suppressed = false;

            var lighter = Object.FindAnyObjectByType<Act7Lighter>();
            Vector3 clear = new Vector3(45.3f, 0.02f, 283.0f);   // na pista, ao lado das caçambas: a visão passa entre o monte e as caçambas até a passagem oeste
            Vector3 a = new Vector3(42.7f, 0.02f, 308.5f), b = new Vector3(42.7f, 0.02f, 295.8f), b2 = new Vector3(44.9f, 0.02f, 293.5f), c = new Vector3(45.1f, 0.02f, 285.7f);
            lenin.transform.position = Ground(a);
            Place(pc, clear, new Vector3(43.2f, 2.4f, 306.0f));
            if (lighter != null && !lighter.On) lighter.Toggle();
            yield return new WaitForSeconds(1.2f);

            const float calm = 2.0f, walk1 = 7.0f, walk2 = 9.0f, stare = 6.0f;
            rec.Begin(calm + walk1 + walk2 + stare + 0.5f, 24, recordAudio: true);
            Debug.Log($"[Act7DreadShow] início — Dread={Act7KillerDread.Level:0.00}");

            // 1) silêncio: o monte, o refletor aceso
            for (float t = 0f; t < calm; t += Time.deltaTime)
            {
                Place(pc, clear, Vector3.Lerp(new Vector3(43.2f, 2.4f, 306.0f), new Vector3(42.7f, 1.5f, 313.0f), t / calm));
                Pacify();
                yield return null;
            }
            // 2) ele vem pela passagem entre o monte e o desmonte, debaixo do refletor
            yield return WalkLenin(lenin, anim, a, b, walk1, pc, clear);
            Debug.Log($"[Act7DreadShow] sob o refletor — Dread={Act7KillerDread.Level:0.00}");
            // 3) atravessa a pista até ela
            yield return WalkLenin(lenin, anim, b, b2, walk2 * 0.4f, pc, clear);   // contorna o poste e as caçambas
            yield return WalkLenin(lenin, anim, b2, c, walk2 * 0.6f, pc, clear);
            // 4) para a dois passos e encara
            for (float t = 0f; t < stare; t += Time.deltaTime)
            {
                if (anim != null) anim.SetFloat("Speed", 0f);
                lenin.transform.rotation = Quaternion.LookRotation(Flat(clear - lenin.transform.position));
                Place(pc, clear, Head(lenin) + Vector3.down * Mathf.Lerp(0.35f, 0.05f, Mathf.SmoothStep(0f, 1f, t / stare)));
                Pacify();
                yield return null;
            }
            Debug.Log($"[Act7DreadShow] fim — Dread={Act7KillerDread.Level:0.00}");
            rec.FinishEarly();
        }

        private static IEnumerator WalkLenin(GameObject lenin, Animator anim, Vector3 from, Vector3 to, float dur, PlayerController pc, Vector3 clear)
        {
            for (float t = 0f; t < dur; t += Time.deltaTime)
            {
                Vector3 p = Ground(Vector3.Lerp(from, to, t / dur));
                lenin.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(to - from)));
                if (anim != null) { anim.SetFloat("Speed", 1.2f); anim.SetBool("IsChasing", false); }
                Place(pc, clear, Head(lenin) + Vector3.down * 0.4f);
                Pacify();
                yield return null;
            }
        }

        private static Vector3 Head(GameObject lenin)
        {
            var anim = lenin.GetComponentInChildren<Animator>();
            var head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            return head != null ? head.position + Vector3.up * 0.06f : lenin.transform.position + Vector3.up * 1.6f;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v.sqrMagnitude > 1e-4f ? v.normalized : Vector3.forward; }

        private static Vector3 Ground(Vector3 p)
        {
            int ant = LayerMask.NameToLayer("Antagonist"), pl = LayerMask.NameToLayer("Player");
            int mask = ~((1 << 2) | (ant >= 0 ? 1 << ant : 0) | (pl >= 0 ? 1 << pl : 0));
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, mask, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            return p;
        }

        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor" || n == "HideSpotPullOut")
                    mb.enabled = false;
            }
        }

        private static void Place(PlayerController pc, Vector3 pos, Vector3 look)
        {
            float eh = pc.StandEyeHeight;
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            Vector3 to = look - (pos + Vector3.up * eh);
            Vector3 flat = new Vector3(to.x, 0f, to.z);
            float yaw = flat.sqrMagnitude > 0.001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : 0f;
            float pitch = -Mathf.Atan2(to.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
            pc.transform.SetPositionAndRotation(pos, Quaternion.Euler(0f, yaw, 0f));
            if (cc != null) cc.enabled = true;
            if (pc.CameraHolder != null)
            {
                pc.CameraHolder.localPosition = new Vector3(0f, eh, 0f);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch, 0f, 0f);
            }
            pc.SyncCameraState(pitch, eh);
        }
    }
}
