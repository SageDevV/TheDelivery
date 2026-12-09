using System.Collections;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Vídeo de evidência do Lenin queimado (Ato 7, 2026-12-08): no pátio do Cortiço ele vem mancando na direção da
    /// Clear, para a dois passos dela e a câmera contorna o rosto (queimadura do lado esquerdo, olho atingido).
    /// A IA e a captura ficam desligadas só na gravação; a luz é a lanterna do celular (spot preso à câmera).
    /// Temp/GameScreenshot.pending: "90 Assets/Scenes/Finale.unity act7leninburned" → Temp/DemoFrames.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7LeninBurnedShow
    {
        static Act7LeninBurnedShow() { GameScreenshotTool.PlayReady += OnPlayReady; }

        private static void OnPlayReady(string prep)
        {
            if (prep != "act7leninburned") return;
            var rec = new GameObject("DemoFrameRecorder").AddComponent<DemoFrameRecorder>();
            Object.DontDestroyOnLoad(rec.gameObject);
            rec.RenderActiveCamera = true;
            rec.RenderSize = new Vector2Int(1920, 1080);
            rec.StartCoroutine(Show(rec));
        }

        private static IEnumerator Show(DemoFrameRecorder rec)
        {
            yield return new WaitForSeconds(1.5f);
            var dir = Object.FindAnyObjectByType<Act7Director>();
            var pc = Object.FindAnyObjectByType<PlayerController>();
            if (dir == null || pc == null) { Debug.LogWarning("[Act7LeninBurnedShow] sem diretor/jogador"); yield break; }
            dir.AdvanceToBeat(Act7Beat.SlumCourtyardStalk);
            yield return new WaitForSeconds(1.0f);

            GameObject lenin = null;
            foreach (var t in Resources.FindObjectsOfTypeAll<Transform>())
                if (t.name == "Act7_LeninStalker" && t.gameObject.scene.IsValid()) { lenin = t.gameObject; break; }
            if (lenin == null) { Debug.LogWarning("[Act7LeninBurnedShow] Lenin não encontrado"); yield break; }
            lenin.SetActive(true);
            foreach (Transform c in lenin.transform) c.gameObject.SetActive(true);
            Pacify();
            var agent = lenin.GetComponent<NavMeshAgent>(); if (agent != null) agent.enabled = false;
            var anim = lenin.GetComponentInChildren<Animator>();

            // lanterna do celular
            var cam = Camera.main != null ? Camera.main : Object.FindAnyObjectByType<Camera>();
            var lamp = new GameObject("ShowFlashlight").AddComponent<Light>();
            lamp.type = LightType.Spot; lamp.spotAngle = 48f; lamp.innerSpotAngle = 20f; lamp.range = 16f;
            lamp.intensity = 5.5f; lamp.color = new Color(0.92f, 0.95f, 1f); lamp.shadows = LightShadows.Soft;
            lamp.transform.SetParent(cam.transform, false); lamp.transform.localPosition = new Vector3(0.18f, -0.22f, 0.1f);

            Vector3 clear = new Vector3(33f, 0.02f, 166f);
            Vector3 from = new Vector3(34.5f, 0.02f, 178f), to = new Vector3(33.2f, 0.02f, 168.0f);
            const float walk = 9f, hold = 3f, orbit = 6f;
            rec.Begin(walk + hold + orbit + 0.5f, 24, recordAudio: true);

            // 1) ele vem mancando
            for (float t = 0f; t < walk; t += Time.deltaTime)
            {
                float k = t / walk;
                Vector3 p = Ground(Vector3.Lerp(from, to, k));
                lenin.transform.SetPositionAndRotation(p, Quaternion.LookRotation(Flat(clear - p)));
                if (anim != null) { anim.SetFloat("Speed", 1.2f); anim.SetBool("IsChasing", false); }
                Place(pc, clear, Head(lenin) + Vector3.down * 0.25f);
                Pacify();
                yield return null;
            }
            // 2) para a dois passos e encara
            for (float t = 0f; t < hold; t += Time.deltaTime)
            {
                if (anim != null) anim.SetFloat("Speed", 0f);
                Place(pc, clear, Vector3.Lerp(Head(lenin) + Vector3.down * 0.25f, Head(lenin), Mathf.SmoothStep(0f, 1f, t / hold)));
                Pacify();
                yield return null;
            }
            // 3) a câmera contorna o rosto (do lado queimado ao lado são)
            Vector3 h = Head(lenin);
            Vector3 fwd = Flat(clear - h), right = Vector3.Cross(Vector3.up, fwd);
            for (float t = 0f; t < orbit; t += Time.deltaTime)
            {
                lamp.intensity = Mathf.Lerp(1.6f, 0.9f, t / orbit);   // de perto a lanterna estoura
                float a = Mathf.Lerp(-55f, 50f, Mathf.SmoothStep(0f, 1f, t / orbit)) * Mathf.Deg2Rad;
                float r = Mathf.Lerp(2.1f, 1.6f, t / orbit);
                Vector3 eye = h + (fwd * Mathf.Cos(a) + right * Mathf.Sin(a)) * r;
                Vector3 feet = new Vector3(eye.x, 0.02f, eye.z);
                Place(pc, feet, h + Vector3.down * Mathf.Lerp(0.15f, 0.40f, Mathf.Sin(Mathf.PI * t / orbit)), eye.y - feet.y);   // rosto → dorso → rosto
                Pacify();
                yield return null;
            }
            Debug.Log("[Act7LeninBurnedShow] concluído");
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
            if (Physics.Raycast(p + Vector3.up * 2f, Vector3.down, out var hit, 5f, ~0, QueryTriggerInteraction.Ignore)) p.y = hit.point.y;
            return p;
        }

        private static void Pacify()
        {
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>())
            {
                string n = mb.GetType().Name;
                if (n == "AntagonistAI" || n == "KillerCapture" || n == "Act7SlumStalkerController" || n == "MicrophoneNoiseSensor" || n == "HideSpotPullOut")
                    mb.enabled = false;
            }
        }

        private static void Place(PlayerController pc, Vector3 pos, Vector3 look, float eyeH = -1f)
        {
            float eh = eyeH > 0f ? eyeH : pc.StandEyeHeight;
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
