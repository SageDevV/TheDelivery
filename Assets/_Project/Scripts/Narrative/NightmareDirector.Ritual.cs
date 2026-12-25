using System.Collections;
using TheDelivery.FX;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// BEAT TheRitual (2026-12-24): o fim NOVO do pesadelo, no lugar do agarrão na beira. A última porta abre, a criatura está ali e, com o
    /// dedo, arremessa a Clear no pentagrama; velas, TVs, gritos, a visão que vira chuvisco, e ela acorda na cafeteria. A cena inteira vive no
    /// <see cref="NightmareRitual"/>; aqui só se tira o controle e se corta. O agarrão antigo (TheGrab) continua no jogo pela tecla 5.
    /// Também aqui: o desabamento da entrada, que ela assiste sem controle por uns segundos.
    /// </summary>
    public sealed partial class NightmareDirector
    {
        [Header("O fim: a telecinese e o ritual")]
        [SerializeField] private NightmareRitual ritual;
        [Tooltip("A que distância da porta (m) ela para para olhar o desabamento.")] [SerializeField] private float collapseStand = 3.75f;
        public NightmareRitual Ritual => ritual;

        private IEnumerator BeatTheRitual()
        {
            if (ritual == null || wake == null) { AdvanceToBeat(NightmareBeat.TheGrab); yield break; }
            StopPursuit(); playerController.CanMove = false; playerController.CanLookOverride = false; if (playerInteraction != null) playerInteraction.InteractionEnabled = false; if (creatureObject != null) creatureObject.SetActive(false); StopBreathing(); if (loopSource != null) loopSource.Stop();
            if (!wake.Leaving) { var x = wake.Exit.transform; PlaceAt(x.position - x.forward * 1.3f, x.eulerAngles.y); wake.Handover(); yield return new WaitForSeconds(1.2f); wake.Exit.Interact(playerInteraction); }   // salto de debug
            yield return ritual.Play(ResolveDreamCamera());
            AdvanceToBeat(NightmareBeat.TheCut);
        }

        private void EndRitual() { if (ritual != null) ritual.End(); if (wake != null && wake.Ritual) wake.End(); }

        /// <summary>
        /// A porta bateu atrás dela: ela se vira, recua até a marca e vê a entrada vir abaixo. O controle volta com a poeira no ar.
        /// </summary>
        private IEnumerator WatchCollapse()
        {
            var c = wake.Collapse; if (c == null) yield break; playerController.CanMove = false; playerController.CanLookOverride = false; if (playerInteraction != null) playerInteraction.InteractionEnabled = false;
            Transform body = playerController.transform, cam = playerController.CameraHolder, x = wake.Entry.transform; Vector3 stand = x.position + x.forward * collapseStand; float yaw0 = body.eulerAngles.y, pitch0 = cam != null ? Mathf.DeltaAngle(0f, cam.localEulerAngles.x) : 0f, yaw1 = x.eulerAngles.y + 180f, t = 0f, after = 0f, flinch = 0f, pitch = pitch0; Camera eye = ResolveDreamCamera(); Quaternion rest = eye != null ? eye.transform.localRotation : Quaternion.identity; float seed = Random.value * 30f;
            while (after < 5.5f && CurrentBeat == NightmareBeat.TheWake)
            {
                float dt = Time.deltaTime; t += dt; if (c.Fallen) after += dt; Vector3 to = stand + x.forward * (0.55f * Mathf.SmoothStep(0f, 1f, (after - 1.0f) / 0.7f)) - body.position; to.y = 0f; float pace = Mathf.Min(to.magnitude / Mathf.Max(dt, 0.001f), Mathf.Clamp(to.magnitude * 2.6f, 0.15f, 3.1f)); if (characterController != null) characterController.Move((to.sqrMagnitude > 1e-4f ? to.normalized * pace : Vector3.zero) * dt + Vector3.down * 2f * dt);
                // olha a porta; quando o teto estala, sobe os olhos; na queda desce com os destroços; na poeira encolhe
                float want = after <= 0f ? 1f : after < 0.98f ? -20f : after < 2.2f ? 5f : 1.5f; pitch = Mathf.Lerp(pitch, want, 1f - Mathf.Exp(-dt * (after > 0f && after < 1.7f ? 6f : 3.5f))); flinch = Mathf.MoveTowards(flinch, after > 1.45f && after < 2.9f ? 1f : 0f, dt * 2f);
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.15f) / 1.05f)); body.rotation = Quaternion.Euler(0f, yaw0 + Mathf.DeltaAngle(yaw0, yaw1) * turn, 0f); if (cam != null) cam.localRotation = Quaternion.Euler(pitch + flinch * 3f, 0f, 0f);
                if (eye != null) { float s = c.Shake, f = Time.time * 19f + seed; eye.transform.localRotation = rest * Quaternion.Euler((Mathf.PerlinNoise(f, 1f) - 0.5f) * 5.5f * s, (Mathf.PerlinNoise(2f, f) - 0.5f) * 4.5f * s, (Mathf.PerlinNoise(f, 6f) - 0.5f) * 4f * s + flinch * 2f); } yield return null;
            }
            if (eye != null) eye.transform.localRotation = rest; if (CurrentBeat != NightmareBeat.TheWake) yield break; playerController.SyncCameraState(pitch, playerController.EyeHeight); playerController.CanMove = true; if (playerInteraction != null) playerInteraction.InteractionEnabled = true;
        }
    }
}
