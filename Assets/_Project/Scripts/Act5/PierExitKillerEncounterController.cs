using System.Collections;
using TheDelivery.AI;
using TheDelivery.Interaction;
using TheDelivery.Player;
using TheDelivery.Narrative;
using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act5
{
    public sealed class PierExitKillerEncounterController : MonoBehaviour
    {
        [SerializeField] private Transform crossing, hidingPlace;
        [SerializeField] private AudioClip laugh, carOffer;
        private bool played, ownsView, previousLook, previousMove, previousInteraction;
        private PlayerController player;
        private PlayerInteraction interaction;
        private GameObject actor;
        private AudioSource voice;
        private Transform chest, head, glanceTarget;
        private float glanceWeight, glanceSide;

        public IEnumerator Play(PlayerController clear, GameObject killer, Transform doorway, Transform car)
        {
            if (played) yield break;
            played = true;
            player = clear;
            actor = killer;
            actor.GetComponent<AntagonistAI>().SuspendForDirector();
            var patrol = actor.GetComponent<PatrolBehavior>();
            if (patrol) patrol.enabled = false;
            actor.GetComponent<NavMeshAgent>().enabled = false;
            var capture = actor.GetComponent<KillerCapture>();
            if (capture) capture.enabled = false;
            var animator = actor.GetComponentInChildren<Animator>(true);
            animator.SetBool("IsChasing", false);
            animator.SetFloat("Speed", 0f);
            interaction = clear.GetComponent<PlayerInteraction>();
            while (Vector3.Dot(clear.transform.position - crossing.position, crossing.forward) < 0f ||
                   !clear.CanMove || !interaction.InteractionEnabled || Time.timeScale == 0f) yield return null;

            previousLook = clear.CanLookOverride;
            previousMove = clear.CanMove;
            previousInteraction = interaction.InteractionEnabled;
            ownsView = true;
            clear.CanMove = false;
            clear.CanLookOverride = false;
            interaction.InteractionEnabled = false;
            Vector3 forward = crossing.forward;
            Vector3 eye = clear.CameraHolder.position;
            var camera = Camera.main;
            Vector3 aim = doorway.position + Vector3.up * 1.35f;
            // If the player backed through the exit, stage the reveal behind their shoulder.
            if (Visible(camera, doorway.position) || (actor.activeSelf && Visible(camera, actor.transform.position)))
                yield return Turn(eye + forward * 12f, 1.3f);
            // A pursuer already in view on the pier can first leave frame as Clear looks sideways.
            if (actor.activeSelf && Visible(camera, actor.transform.position))
                yield return Turn(eye + crossing.right * 10f, 1f);
            actor.transform.SetPositionAndRotation(doorway.position, Quaternion.LookRotation(
                Vector3.ProjectOnPlane(clear.transform.position - doorway.position, Vector3.up)));
            actor.SetActive(true);
            animator.Play("Idle", 0, 0f);
            voice = new GameObject("Risada do Lenin").AddComponent<AudioSource>();
            voice.transform.SetParent(actor.transform, false);
            voice.transform.localPosition = Vector3.up * 1.55f;
            voice.playOnAwake = false;
            voice.spatialBlend = 1f;
            voice.rolloffMode = AudioRolloffMode.Linear;
            voice.minDistance = 5f;
            voice.maxDistance = 30f;
            voice.dopplerLevel = 0f;
            yield return Turn(aim, 1.55f);
            yield return new WaitForSeconds(0.7f);
            // (2026-12-13) diálogo presencial: corte para o rosto dele, de baixo (ameaça), na risada.
            // Ele NÃO olha para a câmera — o olhar dele é da cena (Clear, depois o carro).
            var dlg = DialogueSystem.Instance;
            dlg?.FocusOn(actor.transform, false, true, LeninAngle, false);
            yield return new WaitForSeconds(0.35f);
            voice.PlayOneShot(laugh);
            yield return null;
            while (voice.isPlaying || Time.timeScale == 0f) yield return null;
            yield return EndClose(dlg);
            ThoughtSystem.Instance?.ShowImmediate("Por que ele não vem atrás de mim?");

            yield return GlanceAtCar(animator, car);

            Transform body = actor.transform;
            Vector3 start = body.position;
            Vector3 end = hidingPlace.position;
            Quaternion facing = body.rotation;
            Quaternion away = Quaternion.LookRotation(Vector3.ProjectOnPlane(end - start, Vector3.up));
            animator.SetFloat("Speed", 1f);
            for (float t = 0; t < 2.65f; t += Time.deltaTime)
            {
                body.rotation = Quaternion.Slerp(facing, away, Mathf.SmoothStep(0, 1, t / .8f));
                body.position = Vector3.Lerp(start, end, Mathf.SmoothStep(0, 1, t / 2.65f));
                yield return null;
            }
            body.position = end;
            animator.SetFloat("Speed", 0f);
            yield return Turn(eye + forward * 16f, 1.35f);
            actor.SetActive(false);
            RestoreView();
        }

        private IEnumerator GlanceAtCar(Animator animator, Transform car)
        {
            if (!animator.isHuman || !car) yield break;
            head = animator.GetBoneTransform(HumanBodyBones.Head);
            chest = animator.GetBoneTransform(HumanBodyBones.Chest);
            if (!head) yield break;
            glanceTarget = car;
            glanceSide = Mathf.Sign(Vector3.Dot(car.position - head.position, actor.transform.right));
            var dlg = DialogueSystem.Instance;
            dlg?.FocusOn(actor.transform, false, true, LeninAngle, false);
            yield return new WaitForSeconds(0.3f);
            yield return BlendGlance(0f, 1f, .38f);
            // Keep the line at full level at Clear's listening position on the gangway.
            voice.minDistance = Vector3.Distance(voice.transform.position, player.CameraHolder.position);
            voice.maxDistance = Mathf.Max(voice.maxDistance, voice.minDistance + 1f);
            voice.priority = 32;
            voice.clip = carOffer;
            voice.Play();
            dlg?.ShowLines(new DialogueData.Line { speaker = "Lenin", text = "Pode usar meu carro." });
            yield return null;
            while (voice.isPlaying || Time.timeScale == 0f) yield return null;
            while (dlg != null && dlg.IsShowing) yield return null;
            yield return BlendGlance(1f, 0f, .30f);
            glanceTarget = null;
            yield return EndClose(dlg);
        }

        private const float LeninAngle = -8f;

        private static IEnumerator EndClose(DialogueSystem dlg)
        {
            if (dlg == null) yield break;
            dlg.EndFocus();
            var fc = DialogueFaceCamera.Current;
            float t0 = Time.time;
            while (fc != null && fc.Busy && Time.time - t0 < 3f) yield return null;
        }

        private IEnumerator BlendGlance(float from, float to, float seconds)
        {
            for (float t = 0f; t < seconds; t += Time.deltaTime)
            {
                glanceWeight = Mathf.SmoothStep(from, to, t / seconds);
                yield return null;
            }
            glanceWeight = to;
        }

        private void LateUpdate()
        {
            if (!glanceTarget || Time.deltaTime <= 0f) return;
            Transform body = actor.transform;
            // The car lies almost behind Clear. Lean just past her silhouette before
            // settling the gaze on the driver's window, over the animated idle pose.
            Vector3 target = glanceTarget.TransformPoint(new Vector3(-.6f, 1.1f, .25f));
            if (chest)
                chest.rotation = Quaternion.AngleAxis(-11f * glanceSide * glanceWeight, body.forward) * chest.rotation;
            Quaternion gaze = Quaternion.FromToRotation(body.forward, (target - head.position).normalized);
            head.rotation = Quaternion.Slerp(Quaternion.identity, gaze, glanceWeight) *
                Quaternion.AngleAxis(-4f * glanceWeight, body.right) * head.rotation;
        }

        private static bool Visible(Camera camera, Vector3 feet) =>
            GeometryUtility.TestPlanesAABB(GeometryUtility.CalculateFrustumPlanes(camera),
                new Bounds(feet + Vector3.up, new Vector3(2.2f, 2.6f, 2.2f)));

        private IEnumerator Turn(Vector3 target, float seconds)
        {
            Vector3 direction = target - player.CameraHolder.position;
            Quaternion from = player.transform.rotation;
            Quaternion to = Quaternion.LookRotation(Vector3.ProjectOnPlane(direction, Vector3.up));
            float pitch = Mathf.DeltaAngle(0, player.CameraHolder.localEulerAngles.x);
            float endPitch = -Mathf.Atan2(direction.y, new Vector2(direction.x, direction.z).magnitude) * Mathf.Rad2Deg;
            for (float t = 0; t < seconds; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0, 1, t / seconds);
                player.transform.rotation = Quaternion.Slerp(from, to, u);
                player.CameraHolder.localRotation = Quaternion.Euler(Mathf.Lerp(pitch, endPitch, u), 0, 0);
                yield return null;
            }
            player.transform.rotation = to;
            player.CameraHolder.localRotation = Quaternion.Euler(endPitch, 0, 0);
        }

        private void RestoreView()
        {
            if (!ownsView) return;
            ownsView = false;
            if (player)
            {
                player.SyncCameraState(Mathf.DeltaAngle(0, player.CameraHolder.localEulerAngles.x), player.EyeHeight);
                player.CanLookOverride = previousLook;
                player.CanMove = previousMove;
            }
            if (interaction) interaction.InteractionEnabled = previousInteraction;
        }

        public void Cancel()
        {
            glanceTarget = null;
            StopAllCoroutines();
            if (voice) voice.Stop();
            if (ownsView) DialogueSystem.Instance?.EndFocus();
            if (ownsView && actor) actor.SetActive(false);
            RestoreView();
        }

        private void OnDisable() => Cancel();
    }
}
