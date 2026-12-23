using System.Collections;
using TheDelivery.FX;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.Narrative
{
    // BEAT 0: O ELEVADOR (2026-12-23, pedido do usuário). O ato abre com a Clear dentro da cabine, descendo. Ela anda e
    // olha ali dentro; a cabine trava, despenca, bate no fundo e apaga. Ela acorda no chão com a porta aberta para o
    // corredor, levanta, e o controle volta: a caminhada de sempre (BeatCorridor) começa saindo do elevador.
    public sealed partial class NightmareDirector
    {
        [Header("Beat 0 - O elevador")]
        [Tooltip("A cabine (NightmareElevatorSetup). Vazio: o ato abre direto no corredor.")]
        [SerializeField] private NightmareElevator elevator;
        [Tooltip("Descida normal, com ela livre dentro da cabine (s).")]
        [SerializeField] private float elevatorRideDuration = 11f;
        [Tooltip("Andar em que a descida começa.")]
        [SerializeField] private int elevatorStartFloor = 12;
        [Tooltip("Velocidade normal (m/s).")]
        [SerializeField] private float elevatorRideSpeed = 1.35f;
        [Tooltip("Tempo travada entre os andares, antes de cair (s).")]
        [SerializeField] private float elevatorStallDuration = 2.1f;
        [Tooltip("Queda até a batida (s).")]
        [SerializeField] private float elevatorFallDuration = 3.6f;
        [Tooltip("Tela preta depois da batida (s).")]
        [SerializeField] private float elevatorBlackout = 3f;
        [SerializeField] private AudioClip elevatorStallSound;
        [SerializeField] private AudioClip elevatorGroanSound;
        [SerializeField] private AudioClip elevatorSnapSound;
        [SerializeField] private AudioClip elevatorScrapeSound;
        [SerializeField] private AudioClip elevatorCrashSound;
        [SerializeField] private AudioClip elevatorCrashGlass;
        [SerializeField] private AudioClip elevatorGaspSound;
        [SerializeField] private AudioClip elevatorScreamSound;
        [SerializeField] private AudioClip elevatorRingSound;
        [SerializeField] private AudioClip elevatorDoorsSound;
        [SerializeField] private AudioClip elevatorBreathSound;
        [SerializeField] private AudioClip[] elevatorRiseCloth;
        [SerializeField] private AudioClip elevatorFallSound;
        [SerializeField] private AudioClip elevatorSettleSound;
        [SerializeField] private AudioClip elevatorFogSound;
        [SerializeField] private AudioClip elevatorGetUpSound;      // o esforço dela, em dois arrancos

        private AudioSource elevatorVoice;      // zumbido e porta: precisam de tom e volume próprios
        private float elevatorFov = -1f;
        private Coroutine elevatorLampRoutine;

        private IEnumerator BeatElevator()
        {
            if (elevator == null) { AdvanceToBeat(NightmareBeat.Corridor); yield break; }

            Transform holder = playerController.CameraHolder, body = playerController.transform;
            Camera cam = ResolveDreamCamera();
            if (elevatorVoice == null) elevatorVoice = CreateSource();
            elevatorVoice.Stop();

            // --- a descida: ela é livre dentro da cabine
            PlaceAt(elevator.StandPoint.position, elevator.StandPoint.eulerAngles.y);
            playerController.SyncCameraState(0f, playerController.StandEyeHeight);
            EnsureDreamState(canRun: false);
            elevator.SetRiding(elevatorStartFloor);
            elevator.Speed = elevatorRideSpeed;
            for (float t = 0f; t < elevatorRideDuration; t += Time.deltaTime)
            {
                elevator.RideVolume = 0.95f * Mathf.Clamp01(t / 1.5f);
                // a lâmpada dá o primeiro aviso, sozinha, dois terços do caminho abaixo
                float w = t - elevatorRideDuration * 0.68f;
                elevator.Flicker = w > 0f && w < 0.7f ? 0.8f : 0f;
                holder.localRotation *= ElevatorShake(t, 0.10f);
                yield return null;
            }

            // --- o tranco: para entre dois andares
            playerController.CanMove = false;
            playerController.CanLookOverride = false;
            Vector3 fromPos = holder.localPosition; Quaternion fromRot = holder.localRotation;
            Quaternion bodyFrom = body.rotation, bodyTo = Quaternion.Euler(0f, elevator.StandPoint.eulerAngles.y, 0f);
            Vector3 stand = elevator.StandPoint.position, bodyAt = body.position;
            float eye = playerController.StandEyeHeight;
            PlaySfx(elevatorStallSound, 1f);
            PlaySfx(elevatorGaspSound, 0.8f);
            elevator.BurstSparks(10);
            bool groaned = false;
            for (float t = 0f; t < elevatorStallDuration; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 1.1f));
                elevator.Speed = Mathf.Lerp(elevatorRideSpeed, 0f, t / 0.12f);
                elevator.RideVolume = Mathf.Lerp(0.95f, 0f, t / 0.25f);
                elevator.Flicker = t < 0.5f ? 0.95f : 0.35f;
                if (!groaned && t > 0.75f) { groaned = true; elevator.Fx.Emergency = true; PlaySfx(elevatorGroanSound, 1f); }
                // joelhos cedem no tranco; depois ela olha para o teto, de onde vem o rangido
                float dip = -0.13f * Mathf.Exp(-t * 3.2f) * Mathf.Sin(Mathf.Clamp01(t / 0.14f) * Mathf.PI * 0.5f);
                float up = Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.6f);
                body.SetPositionAndRotation(ElevatorBodyAt(bodyAt, stand, k, body.position.y), Quaternion.Slerp(bodyFrom, bodyTo, k));
                holder.localPosition = Vector3.Lerp(fromPos, new Vector3(0f, eye, 0f), k) + Vector3.up * dip;
                holder.localRotation = Quaternion.Slerp(fromRot, Quaternion.Euler(-26f * up, -9f * up, 0f), k) * ElevatorShake(t, 1.6f * Mathf.Exp(-t * 3f) + 0.12f);
                yield return null;
            }

            // --- a queda
            if (cam != null) elevatorFov = cam.fieldOfView;
            PlaySfx(elevatorSnapSound, 1f);
            PlaySfx(elevatorFallSound, 1f);
            if (elevatorFallSound == null) StartWind(0.05f);   // o vento antigo só cobre a falta do som próprio da queda
            elevator.BurstSparks(40);
            bool screamed = false, scraped = false; float nextSpark = 0f;
            fromPos = holder.localPosition; fromRot = holder.localRotation;
            for (float t = 0f; t < elevatorFallDuration; t += Time.deltaTime)
            {
                float p = t / elevatorFallDuration;
                elevator.Speed = Mathf.Min(30f, 9.8f * t);
                elevator.RideVolume = Mathf.Lerp(0.2f, 0.9f, p); elevator.RidePitch = Mathf.Lerp(1.1f, 2.1f, p);
                elevator.Flicker = Mathf.Lerp(0.55f, 0.8f, p);
                windLevel = Mathf.Lerp(0.05f, 0.85f, p);
                elevator.Fx.Fall = Mathf.SmoothStep(0f, 0.65f, t / 1.1f) + 0.35f * p;
                if (!scraped && t > 0.25f) { scraped = true; PlaySfx(elevatorScrapeSound, 0.8f); }
                if (!screamed && t > 0.45f) { screamed = true; PlaySfx(elevatorScreamSound, 0.55f); }
                if (t > nextSpark) { nextSpark = t + Random.Range(0.12f, 0.3f); elevator.BurstSparks(Random.Range(14, 40)); }
                // sem peso: o corpo sobe, a cabeça vai do teto para o visor e os números, e no fim para o chão que vem
                float lift = Mathf.SmoothStep(0f, 1f, t / 0.7f), look = Mathf.SmoothStep(0f, 1f, (t - 0.2f) / 0.6f), down = Mathf.SmoothStep(0f, 1f, (t - elevatorFallDuration + 0.9f) / 0.7f);
                var pose = Quaternion.Euler(Mathf.Lerp(-2f, 34f, down), Mathf.Lerp(-13f, 0f, down), 7f * Mathf.Sin(t * 2.3f) * lift);
                holder.localPosition = Vector3.Lerp(fromPos, new Vector3(0.08f * Mathf.Sin(t * 3.1f), eye + 0.30f, 0.05f * Mathf.Sin(t * 2.2f)), lift);
                holder.localRotation = Quaternion.Slerp(fromRot, pose, look) * ElevatorShake(t, Mathf.Lerp(0.5f, 2.3f, p));
                if (cam != null) cam.fieldOfView = elevatorFov + 17f * Mathf.SmoothStep(0f, 1f, p);
                yield return null;
            }

            // --- a batida. Tudo o que tocava na queda é cortado no ato: o impacto entra sozinho, com o volume inteiro.
            // A cabine bate, quica e assenta (0 / 0,60 s, casados com o som); ela dobra os joelhos, é arremessada para
            // cima, vê o teto se abrir e cai de lado. Só então a vista apaga.
            StopWind();
            sfxSource.Stop();
            PlaySfx(elevatorCrashSound, 1f);
            elevator.Impact();
            const float bounceAt = 0.60f, hit = 1.45f;
            Vector3 lyingPos = new Vector3(0.16f, 0.17f, -0.30f); Quaternion lyingRot = Quaternion.Euler(-7f, 4f, 64f);
            fromPos = holder.localPosition; fromRot = holder.localRotation;
            var slam = new (float t, Vector3 p, Quaternion r)[]
            {
                (0f, fromPos, fromRot),
                (0.09f, new Vector3(0.02f, 0.62f, -0.06f), Quaternion.Euler(44f, -4f, 10f)),
                (0.16f, new Vector3(0.03f, 0.55f, -0.08f), Quaternion.Euler(40f, -3f, 14f)),
                (0.42f, new Vector3(0.12f, 1.12f, -0.20f), Quaternion.Euler(-38f, 9f, -16f)),
                (0.62f, new Vector3(0.18f, 0.42f, -0.28f), Quaternion.Euler(-20f, 8f, 40f)),
                (0.78f, lyingPos + Vector3.down * 0.03f, lyingRot * Quaternion.Euler(6f, 0f, 5f)),
                (hit, lyingPos, lyingRot),
            };
            bool bounced = false;
            for (float t = 0f; t < hit; t += Time.deltaTime)
            {
                int i = 0; while (i < slam.Length - 2 && t >= slam[i + 1].t) i++;
                float k = Mathf.Clamp01((t - slam[i].t) / (slam[i + 1].t - slam[i].t));
                k = i == 0 || i == 3 ? k * k : i == 2 ? 1f - (1f - k) * (1f - k) : Mathf.SmoothStep(0f, 1f, k);
                if (!bounced && t >= bounceAt) { bounced = true; elevator.Bounce(); PlaySfx(elevatorCrashGlass, 0.7f); }
                // tremor seco nos dois golpes: a cabine inteira vibra, a imagem salta alguns centímetros
                float jolt = Mathf.Exp(-t * 5.5f) + (bounced ? 0.6f * Mathf.Exp(-(t - bounceAt) * 6.5f) : 0f);
                var kick = new Vector3(Mathf.PerlinNoise(t * 37f, 1.3f) - 0.5f, Mathf.PerlinNoise(t * 41f, 8.2f) - 0.5f, 0f) * (0.16f * jolt);
                holder.localPosition = Vector3.Lerp(slam[i].p, slam[i + 1].p, k) + kick;
                holder.localRotation = Quaternion.Slerp(slam[i].r, slam[i + 1].r, k) * ElevatorShake(t * 2.2f, 15f * jolt);
                if (cam != null) cam.fieldOfView = elevatorFov + 17f * Mathf.Exp(-t * 30f) - 13f * Mathf.Exp(-t * 7f) * Mathf.Clamp01(t / 0.05f);
                SetBlink(Mathf.SmoothStep(0f, 1f, (t - 1.05f) / 0.38f));
                yield return null;
            }
            SetBlink(1f);
            if (cam != null) cam.fieldOfView = elevatorFov;
            holder.localPosition = lyingPos; holder.localRotation = lyingRot;
            elevator.SetWrecked(fogInside: false);
            PlaySfx(elevatorSettleSound, 0.95f);
            bool doors = false;
            for (float t = 0f; t < elevatorBlackout; t += Time.deltaTime)
            {
                if (t > 0.5f && !elevatorVoice.isPlaying && !doors) { elevatorVoice.clip = elevatorRingSound; elevatorVoice.pitch = 1f; if (elevatorRingSound != null) elevatorVoice.Play(); }
                elevatorVoice.volume = 0.5f * Mathf.Clamp01((t - 0.5f) / 0.6f);
                if (!doors && t > elevatorBlackout - 1.9f) { doors = true; PlaySfx(elevatorDoorsSound, 1f); }
                yield return null;
            }

            // --- no chão, a porta aberta: duas piscadas e a visão firma
            elevator.RaiseDust();
            elevator.LetFogIn();
            PlaySfx(elevatorFogSound, 0.4f);
            PlayLoop(corridorAmbience, corridorAmbienceVolume);
            PlaySfx(elevatorBreathSound, 1f);
            const float dazed = 4.6f;
            for (float t = 0f; t < dazed; t += Time.deltaTime)
            {
                float open = t < 1.1f ? Mathf.SmoothStep(0f, 0.45f, t / 0.7f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 0.8f) / 0.3f)) : t < 2.7f ? Mathf.SmoothStep(0f, 1f, (t - 1.3f) / 0.8f) * (1f - Mathf.SmoothStep(0f, 1f, (t - 2.45f) / 0.18f)) : Mathf.SmoothStep(0f, 1f, (t - 2.75f) / 0.4f);
                SetBlink(1f - open);
                elevatorVoice.volume = 0.5f * (1f - Mathf.Clamp01((t - 0.3f) / 2.4f));
                holder.localRotation = lyingRot * DazeSway(t);
                yield return null;
            }
            SetBlink(0f); elevatorVoice.Stop();

            // --- levantar: apoia o braço, cede um pouco, joelho, de pé olhando para a porta
            var keys = new (float t, Vector3 p, Vector3 r)[]
            {
                (0f, lyingPos, new Vector3(-7f, 4f, 64f)),
                (1.0f, new Vector3(0.13f, 0.46f, -0.24f), new Vector3(24f, 12f, 34f)),
                (1.45f, new Vector3(0.13f, 0.38f, -0.22f), new Vector3(36f, 8f, 29f)),
                (2.6f, new Vector3(0.05f, 0.86f, -0.10f), new Vector3(27f, -5f, 9f)),
                (3.1f, new Vector3(0.04f, 0.84f, -0.06f), new Vector3(12f, -3f, 6f)),
                (4.5f, new Vector3(0f, eye, 0f), new Vector3(1.5f, 0f, 0f)),
            };
            PlaySfx(elevatorGetUpSound, 0.9f);
            int cloth = 0; Quaternion startRot = holder.localRotation;
            for (float t = 0f; t < keys[^1].t; t += Time.deltaTime)
            {
                int i = 0; while (i < keys.Length - 2 && t >= keys[i + 1].t) i++;
                if (i >= cloth && i % 2 == 0) { cloth = i + 1; if (elevatorRiseCloth != null && elevatorRiseCloth.Length > 0) PlaySfx(elevatorRiseCloth[i / 2 % elevatorRiseCloth.Length], 0.7f); }
                float k = Mathf.SmoothStep(0f, 1f, (t - keys[i].t) / (keys[i + 1].t - keys[i].t));
                holder.localPosition = Vector3.Lerp(keys[i].p, keys[i + 1].p, k);
                holder.localRotation = Quaternion.Slerp(i == 0 ? startRot : Quaternion.Euler(keys[i].r), Quaternion.Euler(keys[i + 1].r), k) * ElevatorShake(t * 0.12f, 1.1f);
                yield return null;
            }

            playerController.SyncCameraState(1.5f, eye);
            AdvanceToBeat(NightmareBeat.Corridor);
        }

        /// <summary>Sair do beat (pelo caminho natural ou por salto de debug) deixa a cabine aberta e a câmera inteira.</summary>
        private void EndElevator()
        {
            if (elevator == null) return;
            if (CurrentBeat == NightmareBeat.Elevator)
            {
                Camera cam = ResolveDreamCamera();
                if (cam != null && elevatorFov > 0f) cam.fieldOfView = elevatorFov;
                elevatorFov = -1f;
                SetBlink(0f);
                if (elevatorVoice != null) elevatorVoice.Stop();
                playerController.SyncCameraState(playerController.Pitch, playerController.StandEyeHeight);
            }
            if (elevator.Riding || CurrentBeat == NightmareBeat.None) elevator.SetWrecked();
            if (elevatorLampRoutine == null) elevatorLampRoutine = StartCoroutine(ElevatorLampDies());
        }

        // sete metros corredor adentro, a luz da cabine apaga atrás dela: não há mais para onde voltar
        private IEnumerator ElevatorLampDies()
        {
            Vector3 at = elevator.StandPoint.position;
            while ((playerController.transform.position - at).sqrMagnitude < 81f) yield return null;
            elevator.KillLamp();
        }

        private static Vector3 ElevatorBodyAt(Vector3 from, Vector3 to, float k, float y) => new Vector3(Mathf.Lerp(from.x, to.x, k), y, Mathf.Lerp(from.z, to.z, k));

        private static Quaternion ElevatorShake(float t, float amp) => Quaternion.Euler(
            (Mathf.PerlinNoise(t * 13f, 0.3f) - 0.5f) * 2f * amp, (Mathf.PerlinNoise(t * 11f, 5.1f) - 0.5f) * 1.4f * amp, (Mathf.PerlinNoise(t * 15f, 9.7f) - 0.5f) * 1.2f * amp);
    }
}
