using System.Collections;
using TheDelivery.FX;
using UnityEngine;
using static TheDelivery.Narrative.DirectorUtility;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// BEAT TheWake (2026-12-24): a fuga acaba numa porta. Do outro lado, o corredor das que choram e a sala do pentagrama, sem
    /// criatura e sem corrida: o jogador só atravessa. Atrás da última porta está a criatura (TheRitual); sem
    /// <see cref="ritual"/> na cena, ela dá na beira do abismo e o desfecho é o antigo (TheGrab). Sem <see cref="wake"/> na cena, a fuga termina na beira, como antes.
    /// </summary>
    public sealed partial class NightmareDirector
    {
        [Header("O final: as que choram e o pentagrama")]
        [SerializeField] private NightmareWake wake;
        [Tooltip("Passo da Clear ali dentro (m/s).")] [SerializeField] private float wakeWalkSpeed = 1.45f;
        [Tooltip("Fração do passo quando ela está espremida entre os corpos.")] [Range(0.2f, 1f)] [SerializeField] private float wakeSqueeze = 0.5f;
        [Tooltip("Segundos até o som da fuga sumir depois que a porta bate.")] [SerializeField] private float wakeChaseFade = 1.4f;
        [Tooltip("Passo com que ela atravessa a última porta, sem controle.")] [SerializeField] private float wakeLeaveSpeed = 1.15f;
        public NightmareWake Wake => wake;

        private bool ChaseEnded => wake != null ? wake.Crossed : PlayerReached(abyssPoint);

        private IEnumerator BeatTheWake()
        {
            if (wake == null) { AdvanceToBeat(NightmareBeat.TheGrab); yield break; }
            StopPursuit(); EnsureDreamState(canRun: false); playerController.WalkSpeed = wakeWalkSpeed;
            if (wake.Along < 0f || wake.Along > 6f) { var e = wake.Entry.transform; PlaceAt(e.position + e.forward * 1.4f, e.eulerAngles.y); }   // salto de debug
            ExtinguishInSequence(corridorLights, 1f); wake.Begin(); StartCoroutine(WatchCollapse());
            yield return new WaitForSeconds(0.17f); if (creatureObject != null) creatureObject.SetActive(false);   // a folha já fechou
            float v0 = loopSource != null ? loopSource.volume : 0f; for (float t = 0f; t < wakeChaseFade; t += Time.deltaTime) { if (loopSource != null) loopSource.volume = v0 * (1f - t / wakeChaseFade); yield return null; }
            if (loopSource != null) loopSource.Stop();
            bool panting = true; float calm = 9f;
            while (!wake.Leaving) { if (panting && (calm -= Time.deltaTime) < 0f) { panting = false; StartCoroutine(CalmDown()); } playerController.WalkSpeed = wakeWalkSpeed * Mathf.Lerp(1f, wakeSqueeze, wake.Squeeze); yield return null; }

            if (ritual != null) { AdvanceToBeat(NightmareBeat.TheRitual); yield break; }
            // a última porta: ela atravessa sozinha até a marca da beira; o resto é do agarrão
            playerController.CanMove = false; playerController.CanLookOverride = false; if (playerInteraction != null) playerInteraction.InteractionEnabled = false; wake.Leave();
            Transform body = playerController.transform, cam = playerController.CameraHolder; float pitch = cam != null ? Mathf.DeltaAngle(0f, cam.localEulerAngles.x) : 0f, yaw0 = body.eulerAngles.y, t1 = 0f; Transform x = wake.Exit.transform; float yaw1 = x.eulerAngles.y;
            while (wake.Exit.OpenAmount < 0.62f || t1 < 0.9f) { t1 += Time.deltaTime; Look(Mathf.Clamp01(t1 / 1.1f)); yield return null; }
            Vector3 mark = abyssPoint != null ? abyssPoint.position : x.position + x.forward * 3f; float going = 0f;
            while (characterController != null && going < 9f)
            {
                going += Time.deltaTime; t1 += Time.deltaTime; Look(Mathf.Clamp01(t1 / 1.1f)); Vector3 p = body.position; float before = Vector3.Dot(x.position - p, x.forward); Vector3 goal = before > 0.25f ? x.position - x.forward * 0.1f : mark, to = goal - p; to.y = 0f;
                if (before <= 0.25f && to.magnitude < 0.12f) break; float pace = wakeLeaveSpeed * Mathf.Clamp01(going / 0.7f) * Mathf.Clamp(PlanarDistance(p, mark) / 0.7f, 0.35f, 1f); characterController.Move((to.normalized * pace + Vector3.down * 2f) * Time.deltaTime); yield return null;
            }
            AdvanceToBeat(NightmareBeat.TheGrab);

            void Look(float k) { k = Mathf.SmoothStep(0f, 1f, k); body.rotation = Quaternion.Euler(0f, yaw0 + Mathf.DeltaAngle(yaw0, yaw1) * k, 0f); if (cam != null) cam.localRotation = Quaternion.Euler(Mathf.Lerp(pitch, 0f, k), 0f, 0f); }
        }

        /// <summary>O fôlego dela baixa, mas não some: entre os corpos ela respira curto; só na sala a respiração acaba.</summary>
        private IEnumerator CalmDown()
        {
            float to = 0.45f; for (float t = 0f; t < 5f; t += Time.deltaTime) { if (CurrentBeat != NightmareBeat.TheWake) yield break; breathFade = Mathf.Lerp(1f, to, t / 5f); yield return null; }
            while (CurrentBeat == NightmareBeat.TheWake && Vector3.Dot(wake.Centre.position - playerController.transform.position, wake.Entry.transform.forward) > 11f) { breathFade = Mathf.Lerp(to, 0.75f, wake.Squeeze); yield return null; }
            for (float from = breathFade, t = 0f; t < 4f; t += Time.deltaTime) { if (CurrentBeat != NightmareBeat.TheWake) yield break; breathFade = from * (1f - t / 4f); yield return null; } StopBreathing();
        }
    }
}
