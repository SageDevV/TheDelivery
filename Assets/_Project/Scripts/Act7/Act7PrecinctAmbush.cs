using System.Collections;
using System.Collections.Generic;
using TheDelivery.FX;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — Beat 10: EMBOSCADA NO BALCÃO (cutscene em primeira pessoa, só legendas).
    /// Clear conta tudo ao policial relapso; quando ela fala do assassino, os socos começam a amassar a porta de aço,
    /// ele debocha, o silêncio, o apagão, a luz de emergência revela o Lenin atrás dele — e a decapitação.
    /// Em coroutine (sem Timeline), no padrão do <see cref="Act7LeninEmergeCutscene"/>.
    /// </summary>
    public sealed class Act7PrecinctAmbush : MonoBehaviour
    {
        [SerializeField] private Act7PrecinctInterior interior;

        [Header("Sons (ElevenLabs)")]
        [SerializeField] private AudioClip punchA;
        [SerializeField] private AudioClip punchB;
        [SerializeField] private AudioClip muffledScream;
        [SerializeField] private AudioClip powerFailure;
        [SerializeField] private AudioClip decapitation;
        [SerializeField] private AudioClip headBodyFall;
        [SerializeField] private AudioClip doorClose;
        [SerializeField] private AudioClip jumpscareHit;   // 2026-12-11: não toca mais (aparição silenciosa)
        [Tooltip("Drone grave da aparição atrás do policial (ElevenLabs, o mesmo da presença dele).")]
        [SerializeField] private AudioClip revealDrone;
        [SerializeField] private float revealDroneVolume = 0.9f;
        [Tooltip("Grito do Lenin junto da animação de grito (agacha, inclina o tronco e grita) — 2026-12-12.")]
        [SerializeField] private AudioClip leninRevealScream;
        [SerializeField] private float leninRevealScreamVolume = 1f;
        [Tooltip("Atraso do grito em relação ao início da animação (a boca abre um pouco depois).")]
        [SerializeField] private float leninRevealScreamDelay = 0.12f;

        [Header("Som da cena (takes ElevenLabs reaproveitados, 2026-12-12: mais realismo e tensão, sem vozes)")]
        [SerializeField] private AudioClip handleRattle;      // maçaneta trancada testada do outro lado
        [SerializeField] private AudioClip doorScrape;        // arrasto lento de metal na folha
        [SerializeField] private AudioClip doorStrain;        // a porta de aço gemendo no batente
        [SerializeField] private AudioClip glassDoorOutside;  // a porta de vidro da entrada abrindo/batendo
        [SerializeField] private AudioClip[] outsideSteps;    // botas indo embora pela calçada
        [SerializeField] private AudioClip distantSiren;      // sirene longe, passando (ninguém vem)
        [SerializeField] private AudioClip distantDog;        // o cachorro dos fundos late e cala
        [SerializeField] private AudioClip thunder;
        [SerializeField] private AudioClip backDoorSlam;      // porta batendo nos fundos do prédio
        [SerializeField] private AudioClip chairCreak;        // a cadeira do policial
        [SerializeField] private AudioClip[] flickerBuzz;     // engasgo das fluorescentes
        [SerializeField] private AudioClip emergencyThunk;    // relé da luz de emergência
        [SerializeField] private AudioClip clearBreath;       // respiração contida da Clear (sem fala)
        [Tooltip("Batimento da Clear (ElevenLabs, o mesmo da caçada) — sobe da decapitação até o fim da cutscene.")]
        [SerializeField] private AudioClip heartbeat;
        [Tooltip("Respiração úmida do Lenin (ElevenLabs, Ato 7) — no silêncio entre um susto e outro, só se ouve ele.")]
        [SerializeField] private AudioClip leninBreath;
        [SerializeField] private AudioClip[] clothRustle;     // a roupa da Clear quando ela se encolhe nos tiros
        [SerializeField] private Material dustMat;            // poeira do batente a cada soco

        [Header("Lenin")]
        [SerializeField] private AnimationClip leninScream;
        [SerializeField] private AnimationClip leninSlash;
        [SerializeField] private float slashImpact01 = 0.42f;

        [Header("Sangue")]
        [SerializeField] private Material bloodParticleMat;
        [SerializeField] private Material bloodPoolMat;
        [SerializeField] private Material stumpMat;

        [Header("Segundo policial (2026-12-12): sai da sala do Delegado, saca, atira e morre")]
        [SerializeField] private Transform cop2Root;
        [SerializeField] private Animator cop2Animator;
        [SerializeField] private GameObject cop2Gun;
        [SerializeField] private AudioClip revolverShot;
        [SerializeField] private AudioClip revolverHandling;
        [SerializeField] private AudioClip creatureHit;
        [SerializeField] private AudioClip tinnitus;
        [SerializeField] private AudioClip bodyFall;
        [SerializeField] private AudioClip flashlightClick;
        [SerializeField] private AudioClip[] cop2Radio;
        [SerializeField] private AnimationClip leninHit;
        [SerializeField] private AnimationClip leninRun;

        public bool Playing { get; private set; }
        /// <summary>A cutscene devolveu o andar para a Clear fechar a porta de aço (o policial pediu).</summary>
        public bool WaitingForDoor { get; private set; }

        private PlayerController pc;
        private float yaw, pitch;
        private Vector3 shake;
        private float shakeAmp;
        private AudioSource doorSrc, foleySrc;

        private static DialogueData.Line L(string who, string text, float extra = 0f) =>
            new DialogueData.Line { speaker = who, text = text, extraHold = extra };

        /// <summary>Atalho de teste (beat PrecinctArmory): pula a emboscada — os dois policiais saem de cena e a porta de
        /// aço fica fechada, como depois do apagão.</summary>
        public void SkipToAftermath()
        {
            if (interior != null && interior.CopRoot != null) interior.CopRoot.gameObject.SetActive(false);
            if (cop2Gun != null) cop2Gun.SetActive(false);
            var sd = interior != null ? interior.SecurityDoor : null;
            if (sd != null) { sd.SetImmediate(0f); sd.AllowOpen = false; sd.AllowClose = false; }
            // o agente já caído na porta da sala do Delegado, o revólver ao lado da mão
            if (cop2Root != null && cop2Animator != null && interior != null)
            {
                float F = interior.CopRoot.position.y;
                cop2Root.SetPositionAndRotation(new Vector3(56.2f, F, 417.0f), Quaternion.Euler(0f, 90f, 0f));
                cop2Root.gameObject.SetActive(true);
                cop2Animator.speed = 1f;
                cop2Animator.Play("Fall", 0, 0.999f);
                cop2Animator.Update(0f);
                cop2Animator.speed = 0f;
                DropCop2Gun();
            }
        }

        /// <summary>2026-12-12: a arma do jogo é a do agente morto. Quando ele cai, o revólver escapa da mão e fica no
        /// chão ao lado dele — o "Pegar o revólver" (modelo .38 e gatilho de interação) vai para lá.</summary>
        public void DropCop2Gun()
        {
            if (interior == null) return;
            var pickup = interior.GetComponentInChildren<Act7WeaponPickup>(true);
            if (pickup == null || pickup.Taken) return;
            float F = interior.CopRoot != null ? interior.CopRoot.position.y : 0.5f;
            Transform hand = cop2Animator != null ? cop2Animator.GetBoneTransform(HumanBodyBones.RightHand) : null;
            Transform hips = cop2Animator != null ? cop2Animator.GetBoneTransform(HumanBodyBones.Hips) : null;
            Vector3 hp = hand != null ? hand.position : (cop2Root != null ? cop2Root.position : pickup.transform.position);
            Vector3 hb = hips != null ? hips.position : hp;
            Vector3 away = Flat(hp - hb);
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.left;
            Vector3 p = new Vector3(hp.x, F, hp.z) + away * 0.22f;
            if (Physics.Raycast(p + Vector3.up * 0.6f, Vector3.down, out var rh, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                && rh.collider.GetComponentInParent<Act7SlumStalkerController>() == null) p.y = rh.point.y;
            if (cop2Gun != null) cop2Gun.SetActive(false);
            var wm = pickup.WorldModel;
            if (wm != null)
            {
                Transform holder = wm.transform.parent != null ? wm.transform.parent : wm.transform;
                holder.SetPositionAndRotation(p + Vector3.up * 0.02f, Quaternion.Euler(0f, Random.Range(0f, 360f), 90f));
                wm.SetActive(true);
            }
            pickup.transform.position = p + Vector3.up * 0.15f;
        }

        public IEnumerator Play(PlayerController player, Act7SlumStalkerController stalker)
        {
            if (interior == null || player == null) yield break;
            Playing = true;
            { var pk = interior.GetComponentInChildren<Act7WeaponPickup>(true); if (pk != null && !pk.Taken && pk.WorldModel != null) pk.WorldModel.SetActive(false); }   // a arma ainda está na mão do agente
            pc = player;
            pc.CanMove = false;
            pc.CanLookOverride = false;
            yaw = pc.transform.eulerAngles.y;
            pitch = pc.Pitch;
            var dlg = DialogueSystem.Instance;
            var cop = interior.CopAnimator;
            // sem filtro de ruído / vinheta / drone de proximidade durante toda a conversa e a aparição
            if (stalker != null) stalker.SetCutsceneSilence(true);
            // nem o "raio de terror" (batimento por proximidade + granulado FearGrain): o Lenin fica escondido a ~5 m,
            // atrás da parede do corredor. Só volta quando a caçada começa (fim da cutscene).
            ProximityHeartbeat.ScriptedSilence = true;
            soundscape = interior.GetComponent<Act7PrecinctSoundscape>();
            if (soundscape != null) soundscape.RadioIdle = false;   // o rádio da mesa fala quando o roteiro quer
            tension = 0.12f; swayOn = true;

            // fontes: porta (3D na antessala) e foley do balcão
            doorSrc = MakeSource("PortaAcoAudio", new Vector3(50f, 1.6f, 414.6f), 1f, 2f, 28f);
            foleySrc = MakeSource("BalcaoAudio", interior.CopRoot.position + Vector3.up * 1.1f, 0.85f, 1.5f, 20f);

            // Lenin escondido atrás da parede do corredor até o apagão
            Vector3 revealPos = interior.KillerRevealPoint.position;
            Quaternion revealRot = interior.KillerRevealPoint.rotation;
            if (stalker != null) stalker.StageForCutscene(revealPos + Vector3.forward * 1.3f, revealRot, visible: false);

            // 1) caminha até o balcão
            Vector3 talkPos = interior.CounterTalkPoint.position;
            yield return MoveTo(talkPos, Mathf.Clamp(Vector3.Distance(pc.transform.position, talkPos) / 1.25f, 0.4f, 4f), CopHead);
            if (soundscape != null) soundscape.RadioBurst(0.9f);   // o rádio da mesa chia; ele nem olha
            yield return Hold(0.5f, CopHead);
            CrossFade(cop, "Talk", 0.3f);
            // Diálogo presencial: close no rosto do policial nas falas no balcão (FocusOn/EndFocus).
            dlg?.FocusOn(interior.CopRoot, true, false);
            yield return Hold(0.8f, CopHead);
            dlg?.ShowLines(L("Policial", "Boa noite. Fecha essa porta aí, moça, que tá entrando chuva."));
            yield return WaitDialogue(CopHead);
            dlg?.EndFocus();
            yield return Hold(1.0f, CopHead);

            // ela mesma vai até a porta de aço e fecha (o controle volta só para isso)
            yield return PlayerClosesDoor(dlg);
            yield return Hold(0.4f, DoorAim);
            yield return MoveTo(talkPos, Mathf.Clamp(Vector3.Distance(pc.transform.position, talkPos) / 1.25f, 0.6f, 4f), CopHead);
            yield return Look(CopHead, 0.5f);

            CrossFade(cop, "SitIdle", 0.4f);
            tension = 0.25f;
            dlg?.FocusOn(interior.CopRoot, true, false);
            yield return Hold(0.8f, CopHead);
            dlg?.ShowLines(
                L("Clear", "Moço, por favor... tem um homem atrás de mim. Ele tá me seguindo desde a avenida."),
                L("Policial", "Hum. Nome completo e RG. Foi furto ou roubo?", 0.2f));
            // lá fora uma sirene passa longe e some — ninguém vem pra cá
            StartCoroutine(SirenPass(new Vector3(-30f, 3f, 372f), new Vector3(130f, 3f, 372f), 0.42f));
            StartCoroutine(After(4.2f, () => { if (soundscape != null) soundscape.RadioBurst(0.7f); }));
            yield return WaitDialogue(CopHead);
            dlg?.ShowLines(L("Clear", "Não roubaram nada! Ele é o assassino... o da camionete. Ele saiu do fogo!", 0.3f));
            yield return Hold(2.0f, CopHead);

            // 2) do outro lado, a maçaneta da porta de aço gira devagar — trancada. Silêncio. E o primeiro soco.
            if (handleRattle != null) doorSrc.PlayOneShot(handleRattle, 0.95f);
            if (interior.SecurityDoor != null) interior.SecurityDoor.Jolt(-0.35f, 0.5f);
            tension = 0.5f;
            yield return Hold(0.5f, CopHead);
            dlg?.CutOff();
            dlg?.EndFocus();
            yield return Look(DoorAim, 0.6f);
            yield return Hold(1.5f, DoorAim);
            Punch(new Vector2(0.52f, 1.35f), 0.055f, punchB, 1.0f);
            tension = 0.75f;
            yield return Hold(1.6f, DoorAim);   // 2026-12-11: sem o grito/risada abafado do outro lado
            var dents = new[] { new Vector2(0.38f, 1.55f), new Vector2(0.66f, 1.12f), new Vector2(0.45f, 1.0f), new Vector2(0.60f, 1.62f) };
            float[] gaps = { 0.85f, 0.6f, 1.1f, 0.5f };
            for (int i = 0; i < dents.Length; i++)
            {
                Punch(dents[i], 0.04f + 0.012f * i, (i % 2 == 0) ? punchA : punchB, 0.9f + 0.05f * i);
                if (i == 2) Sfx(doorStrain, doorSrc.transform.position, 0.32f, 2200f, 1.12f, 1f, 1.5f, 18f);   // o batente geme
                yield return Hold(gaps[i], DoorAim);
            }

            // 3) o policial debocha
            yield return Look(CopHead, 0.6f);
            dlg?.FocusOn(interior.CopRoot, true, false);
            CrossFade(cop, "Mock", 0.4f);
            Sfx(chairCreak, interior.CopRoot.position + Vector3.up * 0.5f, 0.42f, 0f, 0.88f, 1f, 1.2f, 12f);   // ele se recosta
            dlg?.ShowLines(L("Policial", "Ihhh... é o Zé do 102 de novo, bêbado. Relaxa, princesa: essa porta aí é blindada."));
            yield return Hold(1.4f, CopHead);
            Punch(new Vector2(0.50f, 1.30f), 0.08f, punchB, 1.0f);
            yield return WaitDialogue(CopHead);
            dlg?.ShowLines(L("Clear", "Você não tá entendendo! Ele vai entrar!"));
            yield return Hold(0.6f, CopHead);
            Punch(new Vector2(0.42f, 1.45f), 0.07f, punchA, 1.0f);
            yield return WaitDialogue(CopHead);
            CrossFade(cop, "Wag", 0.4f);
            dlg?.ShowLines(L("Policial", "Assassino que saiu do fogo... tá vendo muito filme, hein? Senta lá e espera."));
            StartCoroutine(After(1.6f, () => { if (soundscape != null) soundscape.RadioBurst(0.65f); }));
            yield return WaitDialogue(CopHead);
            dlg?.EndFocus();
            CrossFade(cop, "SitIdle", 0.5f);

            // 4) os socos param. Um arrasto lento de metal na folha; a porta de vidro lá fora; passos indo embora.
            tension = 0.85f;
            yield return Look(DoorAim, 1.2f);
            Sfx(doorScrape, doorSrc.transform.position, 0.5f, 3600f, 0.8f, 1f, 1.5f, 20f);
            yield return Hold(3.4f, DoorAim);
            Sfx(glassDoorOutside, new Vector3(50f, 1.4f, 412.5f), 0.8f, 1100f, 1f, 1f, 2f, 24f);
            yield return Hold(1.2f, DoorAim);
            // os passos vão embora pela calçada — o olhar acompanha, rente à parede
            StartCoroutine(StepsAway(new Vector3(50.6f, 0.6f, 411.6f), new Vector3(61.5f, 0.6f, 410.4f), 7, 0.62f, 1f, 950f));
            System.Func<Vector3> stepsWall = () => new Vector3(51.4f, 1.35f, 415f);
            yield return Look(stepsWall, 2.6f);
            yield return Hold(0.8f, stepsWall);
            StartCoroutine(Breath(0.2f, 3f));
            yield return Look(DoorAim, 0.9f);
            dlg?.ShowLines(L("Clear", "...Parou?"));
            yield return Hold(1.6f, DoorAim);
            // ele contorna o prédio: o cachorro dos fundos late... e cala de repente. Ela vira a cabeça.
            Sfx(distantDog, new Vector3(76f, 1.5f, 436f), 0.6f, 1500f, 1f, 0.8f, 25f, 80f);
            yield return Hold(0.5f, DoorAim);
            System.Func<Vector3> dogSide = () => new Vector3(53.5f, 1.8f, 415.6f);
            yield return Look(dogSide, 0.9f);
            yield return Hold(2.0f, dogSide);
            // o policial, atrás do balcão
            CrossFade(cop, "Talk", 0.4f);
            dlg?.FocusOn(interior.CopRoot, true, false);
            dlg?.ShowLines(L("Policial", "Viu? Cansou. Bêbado é assim mesmo... daqui a pouco tá dormindo na calçada."));
            yield return Look(CopHead, 1.0f);
            yield return WaitDialogue(CopHead);
            dlg?.EndFocus();
            CrossFade(cop, "SitIdle", 0.5f);
            // trovão abafado; as fluorescentes engasgam e o rádio chia — ela olha para a lâmpada
            Sfx(thunder, pc.transform.position + Vector3.up * 2f, 0.85f, 900f, 0.92f, 0f, 1f, 50f);
            yield return Hold(1.1f, CopHead);
            interior.Flicker(0.75f, 3);
            FlickerBuzz(0.42f);
            if (soundscape != null) soundscape.RadioBurst(1f);
            Vector3 lamp = interior.NearestLamp(Vector3.Lerp(pc.transform.position, interior.CopRoot.position, 0.6f) + Vector3.up * 1.6f);
            yield return Look(() => lamp, 0.6f);
            yield return Hold(1.1f, () => lamp);
            // lá no fundo, à esquerda (carceragem), uma porta bate. Ela vira de supetão — e prende a respiração.
            Sfx(backDoorSlam, new Vector3(40.5f, 1.6f, 427.6f), 0.95f, 2000f, 0.95f, 1f, 6f, 30f);
            tension = 1f;
            StartCoroutine(Breath(0.34f, 0.6f));
            yield return Look(RegistroDoor, 0.45f);
            yield return Hold(1.3f, RegistroDoor);

            // 5) apagão — ela está olhando para a esquerda (a porta do Registro, de onde veio a batida), com o ponto
            // atrás do policial a 90° fora do quadro: é aí que ele chega. Quando ela se vira de volta, ele já está lá.
            if (powerFailure != null) foleySrc.PlayOneShot(powerFailure, 1f);
            interior.SetPower(false);
            if (stalker != null)
            {
                stalker.StageForCutscene(revealPos, revealRot, visible: true);
                stalker.SetCutsceneSilence(true);
            }
            StartCoroutine(RevealDrone(true, 3.5f));
            StartCoroutine(CounterEmergencyLight(1.9f));
            yield return Hold(1.3f, RegistroDoor);
            yield return Look(CopHead, 1.1f);
            dlg?.ShowLines(L("Policial", "Ué... caiu a luz. Calma aí que o gerador já—"));
            yield return Hold(2.2f, CopHead);

            // 6) a luz vermelha revela o Lenin atrás dele — ela prende a respiração
            dlg?.CutOff();
            StartCoroutine(Breath(0f, 0.25f));
            Transform lenin = stalker != null && stalker.LeninRoot != null ? stalker.LeninRoot.transform : null;
            Animator la = stalker != null ? stalker.BodyAnimator : null;
            PlayableGraph g = default;
            AnimationClipPlayable screamP = default, slashP = default;
            AnimationMixerPlayable mix = default;
            if (la != null && leninScream != null && leninSlash != null)
            {
                g = PlayableGraph.Create("LeninDecap");
                g.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var o = AnimationPlayableOutput.Create(g, "LeninDecap", la);
                mix = AnimationMixerPlayable.Create(g, 2);
                screamP = AnimationClipPlayable.Create(g, leninScream);
                slashP = AnimationClipPlayable.Create(g, leninSlash); slashP.Pause();
                g.Connect(screamP, 0, mix, 0); g.Connect(slashP, 0, mix, 1);
                mix.SetInputWeight(0, 1f); mix.SetInputWeight(1, 0f);
                o.SetSourcePlayable(mix);
                g.Play();
            }
            // sem susto: nada de JumpscareHit nem tranco de câmera — só o drone grave crescendo
            Vector3 LeninHead() => lenin != null ? lenin.position + Vector3.up * 1.55f : revealPos + Vector3.up * 1.6f;
            yield return Look(() => Vector3.Lerp(CopHead(), LeninHead(), 0.55f), 0.25f);
            // o grito sai da cabeça dele, junto da animação (2026-12-12: antes ela gritava em silêncio)
            if (leninRevealScream != null)
                StartCoroutine(After(leninRevealScreamDelay, () =>
                    Sfx(leninRevealScream, LeninHead(), leninRevealScreamVolume, 0f, 1f, 0.8f, 2.5f, 26f)));
            float screamDur = leninScream != null ? Mathf.Min(leninScream.length, 1.9f) : 1.6f;
            yield return Hold(screamDur, () => Vector3.Lerp(CopHead(), LeninHead(), 0.5f));

            // 7) golpe: ele avança e arranca a cabeça
            Vector3 strikePos = interior.CopRoot.position + Vector3.forward * 0.62f;
            strikePos.y = revealPos.y;
            if (slashP.IsValid()) { slashP.SetTime(0); slashP.Play(); }
            float slashLen = leninSlash != null ? leninSlash.length : 1.2f;
            bool cut = false;
            for (float t = 0f; t < slashLen; t += Time.deltaTime)
            {
                float k = t / slashLen;
                if (mix.IsValid()) { float w = Mathf.Clamp01(t / 0.15f); mix.SetInputWeight(0, 1f - w); mix.SetInputWeight(1, w); }
                if (lenin != null) lenin.position = Vector3.Lerp(revealPos, strikePos, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k / slashImpact01)));
                if (!cut && k >= slashImpact01)
                {
                    cut = true;
                    Decapitate();
                    shakeAmp = 0.06f;
                    // o coração dela dispara; a respiração dele entra quando o grito acaba
                    BodyOn(lenin);
                    heartVol = 0.42f; heartPitch = 1.12f;
                }
                Apply(CopHead());
                yield return null;
            }

            // 8) a cabeça cai; ela recua
            float back = 0f;
            for (float t = 0f; t < 2.6f; t += Time.deltaTime)
            {
                shakeAmp = Mathf.MoveTowards(shakeAmp, 0.008f, Time.deltaTime * 0.04f);
                back = Mathf.Min(back + Time.deltaTime * 0.6f, 0.9f);
                MoveBody(talkPos + Vector3.back * back);
                Vector3 look = head != null ? head.position : CopHead();
                Apply(Vector3.Lerp(LeninHead(), look, Mathf.Clamp01(t / 0.6f) * 0.85f));
                yield return null;
            }
            if (g.IsValid()) g.Destroy();
            yield return Look(LeninHead, 0.35f);
            if (muffledScream != null) foleySrc.PlayOneShot(muffledScream, 0.6f);
            yield return Hold(0.6f, LeninHead);
            // silêncio: só o coração dela, a respiração molhada dele por cima do corpo e o rádio do morto chamando
            leninBreathVol = 0.55f;
            tension = 0.9f;
            yield return Hold(1.3f, LeninHead);
            if (soundscape != null) soundscape.RadioBurst(0.85f);
            dlg?.ShowLines(L("Rádio", "...Moura? Base chamando Moura. Na escuta?"));
            yield return Hold(2.0f, () => Vector3.Lerp(LeninHead(), CopHead(), 0.3f));

            // 9) o agente da sala do Delegado aparece na porta da direita, saca, atira — e morre (2026-12-12)
            yield return SecondCop(lenin, la, talkPos + Vector3.back * back);

            // devolve o controle olhando para ele
            BodyOff();
            crouch = crouchT = 0f; flinch = 0f;
            StartCoroutine(RevealDrone(false, 4f));
            if (stalker != null) stalker.SetCutsceneSilence(false);
            ProximityHeartbeat.ScriptedSilence = false;   // começa a caçada final: o terror volta
            StartCoroutine(Breath(0f, 1.5f));               // a respiração da caçada assume
            if (soundscape != null) soundscape.RadioIdle = true;
            swayOn = false; tension = 0f;
            shakeAmp = 0f;
            Apply(LeninHead());
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            pc.CanMove = true;
            Playing = false;
        }

        // ------------------------------------------------------------------ 9) o segundo policial (2026-12-12)

        private PlayableGraph g2;
        private AnimationMixerPlayable mix2;
        private AnimationClipPlayable hitP2, slashP2;
        private AnimatorControllerPlayable ctrlP2;
        private readonly float[] lw = new float[4], lwT = new float[4];
        private float lwFade = 0.2f;
        private Light muzzleLight;
        private Transform muzzleFx;
        private Act7HeldGun held;
        private const int LIdle = 0, LHit = 1, LRun = 2, LSlash = 3;

        private static float YawTo(Vector3 from, Vector3 to) => Mathf.Atan2(to.x - from.x, to.z - from.z) * Mathf.Rad2Deg;
        private static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);
        private static AudioClip Pick(AudioClip[] a) => a != null && a.Length > 0 ? a[Random.Range(0, a.Length)] : null;

        private void LeninTo(int idx, float fade)
        {
            for (int i = 0; i < lwT.Length; i++) lwT[i] = i == idx ? 1f : 0f;
            lwFade = Mathf.Max(0.01f, fade);
        }

        private void TickLenin()
        {
            if (!mix2.IsValid()) return;
            float sum = 0f;
            for (int i = 0; i < lw.Length; i++) { lw[i] = Mathf.MoveTowards(lw[i], lwT[i], Time.deltaTime / lwFade); sum += lw[i]; }
            for (int i = 0; i < lw.Length; i++) mix2.SetInputWeight(i, sum > 0.0001f ? lw[i] / sum : (i == LIdle ? 1f : 0f));
        }

        private void LeninSteps(bool on) { if (ctrlP2.IsValid()) ctrlP2.SetFloat("Speed", on ? 0.6f : 0f); }

        /// <summary>Depois da decapitação: o agente da sala do Delegado (a porta da direita) sai com a lanterna de peito,
        /// vê o corpo sem cabeça e o Lenin, se apavora, saca o revólver e recua para a porta atirando. As balas sacodem a
        /// criatura mas não a param: ela atravessa o saguão e o abate. Silêncio, zumbido no ouvido — e ela se vira para a Clear.
        /// Só legendas (sem vozes).</summary>
        private IEnumerator SecondCop(Transform lenin, Animator la, Vector3 clearFrom)
        {
            if (cop2Root == null || cop2Animator == null || lenin == null) yield break;
            var dlg = DialogueSystem.Instance;
            float F = interior.CopRoot.position.y;
            Vector3 start = new Vector3(58.7f, F, 417.0f), stop = new Vector3(55.35f, F, 417.0f);
            // a Clear recua na diagonal, para longe da criatura: dali os dois cabem no quadro
            Vector3 clearTo = new Vector3(47.6f, clearFrom.y, 415.7f);

            cop2Root.SetPositionAndRotation(start, Quaternion.Euler(0f, -90f, 0f));
            cop2Root.gameObject.SetActive(true);
            if (cop2Gun != null) cop2Gun.SetActive(false);
            cop2Animator.speed = 1f;
            cop2Animator.Play("Walk", 0, 0.2f);
            held = cop2Root.GetComponent<Act7HeldGun>();
            if (held == null) held = cop2Root.gameObject.AddComponent<Act7HeldGun>();
            held.Setup(cop2Animator, cop2Gun != null ? cop2Gun.transform : null);

            // grafo do Lenin: 0 controlador (parado/passos), 1 tranco da bala, 2 corrida, 3 golpe
            if (la != null && la.runtimeAnimatorController != null)
            {
                g2 = PlayableGraph.Create("LeninAgente");
                g2.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
                var o = AnimationPlayableOutput.Create(g2, "LeninAgente", la);
                mix2 = AnimationMixerPlayable.Create(g2, 4);
                ctrlP2 = AnimatorControllerPlayable.Create(g2, la.runtimeAnimatorController);
                g2.Connect(ctrlP2, 0, mix2, LIdle);
                Playable P(AnimationClip c) => c != null ? (Playable)AnimationClipPlayable.Create(g2, c) : AnimatorControllerPlayable.Create(g2, la.runtimeAnimatorController);
                var hp = P(leninHit); var rp = P(leninRun); var sp = P(leninSlash);
                g2.Connect(hp, 0, mix2, LHit); g2.Connect(rp, 0, mix2, LRun); g2.Connect(sp, 0, mix2, LSlash);
                if (leninHit != null) hitP2 = (AnimationClipPlayable)hp;
                if (leninSlash != null) slashP2 = (AnimationClipPlayable)sp;
                for (int i = 0; i < 4; i++) { lw[i] = lwT[i] = i == LIdle ? 1f : 0f; mix2.SetInputWeight(i, lw[i]); }
                o.SetSourcePlayable(mix2);
                g2.Play();
            }

            Transform c2Head = cop2Animator.GetBoneTransform(HumanBodyBones.Head);
            Transform c2Hips = cop2Animator.GetBoneTransform(HumanBodyBones.Hips);
            Transform c2Chest = cop2Animator.GetBoneTransform(HumanBodyBones.Chest) ?? cop2Animator.GetBoneTransform(HumanBodyBones.Spine);
            Vector3 C2Head() => c2Head != null ? c2Head.position : cop2Root.position + Vector3.up * 1.62f;
            Vector3 C2Body() => c2Hips != null ? c2Hips.position : cop2Root.position + Vector3.up * 0.9f;
            Vector3 LHead() => lenin.position + Vector3.up * 1.55f;
            Vector3 LChest() => lenin.position + Vector3.up * 1.22f;
            Vector3 Doorway() => new Vector3(56f, F + 1.5f, 417f);
            // enquadra os dois na altura do peito (com a cabeça no centro sobrava teto)
            Vector3 Both(float k) => Vector3.Lerp(lenin.position + Vector3.up * 1.3f, C2Head() + Vector3.down * 0.3f, k);

            // A) passos apressados na sala do Delegado, o clique da lanterna, o rádio dele — o facho entra antes dele
            Sfx(flashlightClick, start + Vector3.up * 1.3f, 0.5f, 0f, 1f, 1f, 1.5f, 16f);
            StartCoroutine(After(0.3f, () => Sfx(Pick(cop2Radio), C2Head() + Vector3.down * 0.2f, 0.5f, 0f, 1f, 1f, 1.5f, 18f)));
            StartCoroutine(After(0.25f, () => dlg?.ShowLines(L("Agente", "Moura?! Que gritaria foi essa?"))));
            const float walkV = 1.55f;
            float walkT = Vector3.Distance(start, stop) / walkV;
            float yawScene = YawTo(stop, interior.CopRoot.position);
            float stepIn = 0.12f;
            tension = 0.85f;
            for (float t = 0f; t < walkT; t += Time.deltaTime)
            {
                cop2Root.position = Vector3.MoveTowards(start, stop, walkV * t);
                float turn = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(walkT - 0.9f, walkT, t));
                cop2Root.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(-90f, yawScene, turn), 0f);
                if ((stepIn -= Time.deltaTime) <= 0f)
                {
                    stepIn = 0.4f;
                    Sfx(Pick(outsideSteps), cop2Root.position + Vector3.up * 0.05f, 0.5f, 0f, Random.Range(0.95f, 1.06f), 1f, 1.5f, 18f);
                }
                MoveBody(Vector3.Lerp(clearFrom, clearTo, Mathf.SmoothStep(0f, 1f, t / walkT)));
                TickLenin();
                Vector3 look = t < 0.35f ? LHead()
                    : t < 1.25f ? Vector3.Lerp(LHead(), Doorway(), Mathf.SmoothStep(0f, 1f, (t - 0.35f) / 0.9f))
                    : Vector3.Lerp(Doorway(), Both(0.62f), Mathf.SmoothStep(0f, 1f, (t - 1.25f) / 0.7f));
                Apply(look, 7f);
                yield return null;
            }
            cop2Root.position = stop;
            MoveBody(clearTo);

            // B) ele trava — o facho no corpo sem cabeça, na criatura — e recua num tranco; o Lenin se vira para ele
            CrossFade(cop2Animator, "Dodge", 0.12f);
            held.Tremble = 0.55f;
            heartVol = 0.52f; heartPitch = 1.2f;
            dlg?.ShowLines(L("Agente", "Moura...? ...Meu Deus. MEU DEUS!"));
            StartCoroutine(Breath(0.34f, 0.6f));
            float ly0 = lenin.eulerAngles.y, ly1 = YawTo(lenin.position, stop);
            for (float t = 0f; t < 1.45f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f, 1.25f, t));
                LeninSteps(k > 0.02f && k < 0.98f);
                lenin.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(ly0, ly1, k), 0f);
                TickLenin();
                Apply(Both(Mathf.Lerp(0.62f, 0.5f, t / 1.45f)), 6f);
                yield return null;
            }
            LeninSteps(false);

            // C) "tenta sacar": a mão no coldre, o revólver sai, o cão engatilha
            CrossFade(cop2Animator, "Draw", 0.18f);
            held.Tremble = 0.85f;
            dlg?.ShowLines(L("Agente", "PARADO! PARADO, PORRA!"));
            var hs = Sfx(revolverHandling, C2Body(), 0.95f, 0f, 1.05f, 1f, 1.5f, 16f);
            if (hs != null) hs.time = Mathf.Min(0.38f, revolverHandling.length * 0.5f);
            bool shown = false;
            for (float t = 0f; t < 0.95f; t += Time.deltaTime)
            {
                if (!shown && t >= 0.3f) { shown = true; if (cop2Gun != null) cop2Gun.SetActive(true); }
                cop2Root.rotation = Quaternion.RotateTowards(cop2Root.rotation, Quaternion.Euler(0f, YawTo(cop2Root.position, lenin.position), 0f), 160f * Time.deltaTime);
                TickLenin();
                Apply(Both(0.52f), 6f);
                yield return null;
            }
            if (cop2Gun != null) cop2Gun.SetActive(true);

            // D) recua para a porta atirando: cada bala sacode a criatura, nenhuma a para — ela atravessa o saguão
            CrossFade(cop2Animator, "AimBack", 0.25f);
            cop2Animator.speed = 0.65f;
            const float backV = 0.81f * 0.65f;   // passo do take (0,81 m/s) na velocidade reduzida
            float[] shotT = { 0.32f, 0.86f, 1.42f, 1.95f, 2.5f };   // 5 tiros aqui + 1 no golpe = o tambor inteiro
            int fired = 0; bool charging = false; float runV = 0f; int wp = 0;
            Vector3[] path = { new Vector3(52.45f, F, 419.55f), new Vector3(54.1f, F, 417.3f) };
            tension = 1f;
            for (float t = 0f; t < 6f; t += Time.deltaTime)
            {
                held.AimWeight = Mathf.Clamp01(t / 0.3f);
                held.AimTarget = LChest();
                if (cop2Root.position.x < 56.75f) cop2Root.position += Vector3.right * backV * Time.deltaTime;
                cop2Root.rotation = Quaternion.RotateTowards(cop2Root.rotation, Quaternion.Euler(0f, YawTo(cop2Root.position, lenin.position), 0f), 220f * Time.deltaTime);

                if (fired < shotT.Length && t >= shotT[fired])
                {
                    Vector3 hitPt = LChest() + Random.insideUnitSphere * 0.12f;
                    Vector3 dir = (hitPt - held.Muzzle).normalized;
                    Fire(held.Muzzle, dir, fired == 0);
                    Sfx(creatureHit, hitPt, charging ? 0.4f : 0.52f, 9000f, Random.Range(0.9f, 1.06f), 1f, 2f, 24f);
                    HitBurst(hitPt, dir);
                    Vector3 push = Flat(dir).normalized;
                    if (!charging)
                    {
                        LeninTo(LHit, 0.06f);
                        if (hitP2.IsValid()) { hitP2.SetTime(fired == 0 ? 0.0 : 0.12); hitP2.Play(); }
                        lenin.position += push * 0.08f;
                    }
                    else { lenin.position += push * 0.14f; runV *= 0.4f; }
                    fired++;
                }
                if (!charging && t >= 1.18f) { charging = true; LeninTo(LRun, 0.22f); }
                if (charging)
                {
                    runV = Mathf.MoveTowards(runV, 4.1f, 11f * Time.deltaTime);
                    Vector3 target = wp < path.Length ? path[wp] : cop2Root.position + Vector3.left * 1.0f;
                    Vector3 d = Flat(target - lenin.position);
                    if (d.sqrMagnitude > 0.0004f) lenin.rotation = Quaternion.RotateTowards(lenin.rotation, Quaternion.LookRotation(d), 520f * Time.deltaTime);
                    lenin.position = Vector3.MoveTowards(lenin.position, new Vector3(target.x, lenin.position.y, target.z), runV * Time.deltaTime);
                    if (wp < path.Length && d.magnitude < 0.3f) wp++;
                    if (wp >= path.Length && Vector3.Distance(Flat(lenin.position), Flat(cop2Root.position)) < 1.2f) break;
                }
                TickLenin();
                Apply(charging ? Both(0.48f) : Both(fired <= 1 ? 0.55f : 0.45f), 6f);
                yield return null;
            }

            // E) o golpe na porta; o dedo dele ainda aperta o gatilho uma última vez, para o alto
            LeninTo(LSlash, 0.1f);
            const float slashFrom = 0.18f;
            if (slashP2.IsValid()) { slashP2.SetTime(slashFrom); slashP2.Play(); }
            float sLen = leninSlash != null ? leninSlash.length : 1.5f;
            float impactT = Mathf.Max(0.08f, sLen * slashImpact01 - slashFrom);
            Vector3 l0 = lenin.position;
            bool struck = false, reflex = false;
            for (float t = 0f; t < sLen - slashFrom + 0.5f; t += Time.deltaTime)
            {
                Vector3 toCop = Flat(cop2Root.position - l0);
                if (toCop.sqrMagnitude < 0.0001f) toCop = Vector3.right;
                toCop.Normalize();
                if (!struck)
                {
                    Vector3 hitPos = cop2Root.position - toCop * 0.62f; hitPos.y = l0.y;
                    lenin.position = Vector3.Lerp(l0, hitPos, Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / impactT)));
                    held.AimTarget = LChest();
                }
                lenin.rotation = Quaternion.RotateTowards(lenin.rotation, Quaternion.LookRotation(toCop), 360f * Time.deltaTime);
                if (!struck && t >= impactT) { struck = true; held.AimWeight = 0f; held.Tremble = 0.2f; StrikeCop2(c2Chest, toCop); }
                if (struck && !reflex && t >= impactT + 0.12f) { reflex = true; Fire(held.Muzzle, held.Barrel, false, 0.42f); }
                if (t >= sLen - slashFrom - 0.1f) LeninTo(LIdle, 0.5f);
                TickLenin();
                Apply(struck ? Vector3.Lerp(Both(0.55f), C2Body(), Mathf.Clamp01((t - impactT) / 0.8f) * 0.5f) : Both(0.55f), 5f);
                yield return null;
            }

            // F) silêncio — o zumbido, o facho do morto no teto; ela se vira para a Clear
            // 2026-12-12: ela continua encolhida, o coração não baixa; ele se vira e dá dois passos na direção dela
            float fy0 = lenin.eulerAngles.y, fy1 = YawTo(lenin.position, pc.transform.position);
            Vector3 fp0 = lenin.position, fp1 = fp0 + Flat(pc.transform.position - fp0).normalized * 0.9f;
            held.Tremble = 0f;
            leninBreathVol = 0.62f;
            heartVol = 0.6f; heartPitch = 1.22f;
            for (float t = 0f; t < 5.0f; t += Time.deltaTime)
            {
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.6f, 3.0f, t));
                float w = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(3.0f, 4.7f, t));
                if (t > 3.0f && heartPitch < 1.3f) { heartPitch = 1.34f; heartVol = 0.6f; leninBreathVol = 0.7f; }
                if (t > 3.6f) crouchT = 0f;   // ela se levanta para fugir
                LeninSteps((k > 0.02f && k < 0.98f) || (w > 0.01f && w < 0.99f));
                lenin.rotation = Quaternion.Euler(0f, Mathf.LerpAngle(fy0, fy1, k), 0f);
                lenin.position = Vector3.Lerp(fp0, fp1, w);
                TickLenin();
                Apply(Vector3.Lerp(Vector3.Lerp(LHead(), C2Body(), 0.4f), LHead(), Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1.2f, 2.6f, t))), 4f);
                yield return null;
            }
            LeninSteps(false);
            if (g2.IsValid()) g2.Destroy();
            tension = 0.6f;
        }

        private void Fire(Vector3 muzzle, Vector3 dir, bool first, float vol = 0.62f)
        {
            // o estampido passa por cima do filtro do ouvido (é ele que o estoura); o resto da sala abafa em seguida
            var s = Sfx(revolverShot, muzzle, vol, 0f, Random.Range(0.96f, 1.04f), 0.7f, 3f, 45f);
            if (s != null) s.bypassListenerEffects = true;
            StartCoroutine(MuzzleFlash(muzzle, dir));
            GunSmoke(muzzle, dir);
            shakeAmp = Mathf.Max(shakeAmp, 0.024f);
            Flinch(first ? 1f : 0.7f);
            heartVol = Mathf.Max(heartVol, 0.5f); heartPitch = 1.28f;
            if (first) StartCoroutine(Tinnitus());
        }

        private void StrikeCop2(Transform chest, Vector3 dir)
        {
            Vector3 c = chest != null ? chest.position : cop2Root.position + Vector3.up * 1.3f;
            Sfx(decapitation, c, 0.6f, 0f, 0.94f, 1f, 2f, 28f);
            shakeAmp = Mathf.Max(shakeAmp, 0.045f);
            cop2Animator.speed = 1.15f;
            CrossFade(cop2Animator, "Fall", 0.1f);
            if (chest != null) SpawnBlood(chest, Vector3.up * 0.1f, 2.4f, 200f, 1.3f, dir + Vector3.up * 0.6f);
            StartCoroutine(Breath(0.36f, 0.4f));
            StartCoroutine(Cop2Down(dir));
        }

        private IEnumerator Cop2Down(Vector3 dir)
        {
            yield return new WaitForSeconds(2.25f);
            Transform hips = cop2Animator.GetBoneTransform(HumanBodyBones.Hips);
            Vector3 p = hips != null ? hips.position : cop2Root.position + dir * 1.1f;
            Sfx(bodyFall, p, 1f, 0f, 0.95f, 1f, 2f, 24f);
            shakeAmp = Mathf.Max(shakeAmp, 0.012f);
            Pool(new Vector3(p.x, interior.CopRoot.position.y + 0.013f, p.z), 1.15f, 3.5f);
            DropCop2Gun();   // o revólver escapa da mão dele no chão
        }

        private IEnumerator MuzzleFlash(Vector3 pos, Vector3 dir)
        {
            if (muzzleLight == null)
            {
                var go = new GameObject("ClaraoAgente");
                go.transform.SetParent(transform, false);
                muzzleLight = go.AddComponent<Light>();
                muzzleLight.type = LightType.Point; muzzleLight.color = new Color(1f, 0.78f, 0.45f);
                muzzleLight.range = 9f; muzzleLight.shadows = LightShadows.None; muzzleLight.enabled = false;
                var fx = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(fx.GetComponent<Collider>());
                fx.name = "Chama";
                fx.transform.SetParent(go.transform, false);
                var sh = Shader.Find("Universal Render Pipeline/Unlit");
                if (sh != null) { var m = new Material(sh); m.SetColor("_BaseColor", new Color(1f, 0.86f, 0.55f)); fx.GetComponent<Renderer>().sharedMaterial = m; }
                fx.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                fx.SetActive(false);
                muzzleFx = fx.transform;
            }
            if (dir.sqrMagnitude < 0.0001f) dir = Vector3.forward;
            muzzleLight.transform.position = pos;
            muzzleFx.SetPositionAndRotation(pos + dir * 0.07f, Quaternion.LookRotation(dir) * Quaternion.Euler(0f, 0f, Random.Range(0f, 360f)));
            muzzleFx.localScale = new Vector3(0.06f, 0.06f, 0.17f) * Random.Range(0.85f, 1.2f);
            muzzleLight.enabled = true; muzzleFx.gameObject.SetActive(true);
            for (float t = 0f; t < 0.075f; t += Time.deltaTime)
            {
                muzzleLight.intensity = (1f - t / 0.075f) * 10f;
                if (t > 0.035f) muzzleFx.gameObject.SetActive(false);
                yield return null;
            }
            muzzleLight.enabled = false; muzzleFx.gameObject.SetActive(false);
        }

        /// <summary>Zumbido no ouvido depois do primeiro tiro na sala fechada (take ElevenLabs; o anel começa aos ~2,7 s).</summary>
        private IEnumerator Tinnitus()
        {
            if (tinnitus == null) yield break;
            var go = new GameObject("ZumbidoOuvido");
            go.transform.SetParent(transform, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = tinnitus; s.playOnAwake = false; s.spatialBlend = 0f; s.volume = 0f; s.priority = 50;
            s.bypassListenerEffects = true;   // o zumbido é no ouvido, não na sala
            s.Play();
            s.time = Mathf.Min(2.4f, tinnitus.length * 0.3f);
            float total = Mathf.Min(8f, tinnitus.length - s.time - 0.1f);
            for (float t = 0f; t < total && s != null; t += Time.deltaTime)
            {
                float k = t < 0.12f ? t / 0.12f : Mathf.Exp(-Mathf.Max(0f, t - 1.6f) / 2.4f);
                s.volume = 0.36f * k;
                yield return null;
            }
            if (go != null) Destroy(go);
        }

        /// <summary>A bala entrando na criatura: um jorro curto de sangue escuro, quase preto.</summary>
        private void HitBurst(Vector3 pos, Vector3 dir)
        {
            var go = new GameObject("TiroNaCriatura");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(Vector3.Lerp(dir, Vector3.up, 0.25f)));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.1f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.4f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.012f, 0.04f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.22f, 0.03f, 0.02f), new Color(0.55f, 0.12f, 0.04f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 80;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)34) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 28f; sh.radius = 0.02f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.bounce = 0.02f; col.lifetimeLoss = 0.7f; col.dampen = 0.9f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (bloodParticleMat != null) r.sharedMaterial = bloodParticleMat;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.4f;
            ps.Play();
            Destroy(go, 1.6f);
        }

        // ------------------------------------------------------------------ "fecha essa porta aí"

        /// <summary>Devolve o andar até a Clear fechar a porta de aço. Se demorar, o policial insiste.</summary>
        private IEnumerator PlayerClosesDoor(DialogueSystem dlg)
        {
            var door = interior.SecurityDoor;
            if (door == null || door.IsClosed) yield break;
            door.AllowOpen = false;
            door.AllowClose = true;
            WaitingForDoor = true;
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            pc.CanMove = true;
            TheDelivery.Narrative.ThoughtSystem.Instance?.ShowImmediate("A porta de aço... é melhor fechar.");
            string[] nags = { "A porta, moça. Tá molhando tudo aqui.", "Ô, moça... a porta. Fecha aí, faz favor." };
            float nag = 0f; int n = 0;
            while (!door.IsClosed)
            {
                nag += Time.deltaTime;
                if (nag > 13f && (dlg == null || !dlg.IsShowing)) { nag = 0f; dlg?.ShowLines(L("Policial", nags[n++ % nags.Length])); }
                yield return null;
            }
            door.AllowClose = false;
            WaitingForDoor = false;
            pc.CanMove = false;
            yaw = pc.transform.eulerAngles.y;
            pitch = pc.Pitch;
        }

        // ------------------------------------------------------------------ drone da aparição

        private AudioSource droneSrc;

        // cutscene interrompida (troca de beat/checkpoint/cena): não deixa o batimento travado
        private void OnDisable() { if (Playing) ProximityHeartbeat.ScriptedSilence = false; }

        private IEnumerator RevealDrone(bool on, float secs)
        {
            if (revealDrone == null) yield break;
            if (droneSrc == null)
            {
                if (!on) yield break;
                droneSrc = gameObject.AddComponent<AudioSource>();
                droneSrc.clip = revealDrone; droneSrc.loop = true; droneSrc.playOnAwake = false;
                droneSrc.spatialBlend = 0f; droneSrc.volume = 0f; droneSrc.pitch = 0.9f; droneSrc.priority = 30;
            }
            if (on && !droneSrc.isPlaying) droneSrc.Play();
            float from = droneSrc.volume, to = on ? revealDroneVolume : 0f;
            for (float t = 0f; t < secs && droneSrc != null; t += Time.deltaTime)
            {
                float k = t / secs;
                droneSrc.volume = Mathf.Lerp(from, to, on ? k * k : Mathf.SmoothStep(0f, 1f, k));
                yield return null;
            }
            if (droneSrc == null) yield break;
            droneSrc.volume = to;
            if (!on) droneSrc.Stop();
        }

        // ------------------------------------------------------------------ decapitação

        private Transform head;

        private void Decapitate()
        {
            if (decapitation != null) foleySrc.PlayOneShot(decapitation, 1f);
            var anim = interior.CopAnimator;
            if (anim == null) return;
            Transform headBone = anim.GetBoneTransform(HumanBodyBones.Head);
            Transform neck = anim.GetBoneTransform(HumanBodyBones.Neck) ?? headBone;
            SkinnedMeshRenderer smr = null; int best = 0;
            foreach (var s in anim.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (s.sharedMesh != null && s.sharedMesh.vertexCount > best && s.gameObject.activeInHierarchy) { best = s.sharedMesh.vertexCount; smr = s; }

            if (smr != null && headBone != null && smr.sharedMesh.isReadable)
            {
                var headMesh = ExtractHead(smr, headBone);
                if (headMesh != null)
                {
                    var go = new GameObject("CabecaPolicial");
                    go.transform.SetPositionAndRotation(smr.transform.position, smr.transform.rotation);
                    go.transform.localScale = Vector3.one;
                    go.AddComponent<MeshFilter>().sharedMesh = headMesh;
                    go.AddComponent<MeshRenderer>().sharedMaterials = smr.sharedMaterials;
                    // pivô no centro da cabeça para girar bonito
                    var pivot = new GameObject("CabecaPivot").transform;
                    pivot.position = go.GetComponent<MeshRenderer>().bounds.center;
                    go.transform.SetParent(pivot, true);
                    var rb = pivot.gameObject.AddComponent<Rigidbody>();
                    rb.mass = 4.5f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    var col = pivot.gameObject.AddComponent<SphereCollider>(); col.radius = 0.11f;
                    rb.linearVelocity = (Vector3.back * 1.7f + Vector3.up * 1.6f + Vector3.right * 0.35f);
                    rb.angularVelocity = new Vector3(6f, 2f, 3f);
                    head = pivot;
                    // trilha de sangue saindo do pescoço da cabeça
                    SpawnBlood(pivot, Vector3.down * 0.1f, 0.9f, 60f, 1.2f);
                }
            }
            if (headBone != null)
            {
                var hider = headBone.gameObject.AddComponent<Act7BoneCollapse>();
                hider.Target = headBone;
            }
            // toco do pescoço + jorro
            if (neck != null)
            {
                var stump = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                Destroy(stump.GetComponent<Collider>());
                stump.name = "TocoPescoco";
                stump.transform.SetParent(neck, false);
                stump.transform.localPosition = Vector3.zero;
                stump.transform.localScale = Vector3.one * 0.12f / Mathf.Max(0.001f, neck.lossyScale.x);
                if (stumpMat != null) stump.GetComponent<Renderer>().sharedMaterial = stumpMat;
                SpawnBlood(neck, Vector3.up * 0.04f, 3.2f, 260f, 2.6f);
            }
            // poças no balcão e no chão
            Pool(new Vector3(49.85f, 1.612f, 418.42f), 0.9f, 1.4f);
            Pool(new Vector3(50.2f, 0.512f, 419.6f), 1.3f, 3.0f);
            Pool(new Vector3(49.7f, 0.512f, 417.6f), 0.55f, 2.2f);
            StartCoroutine(BodyFall(anim));
        }

        private IEnumerator BodyFall(Animator anim)
        {
            yield return new WaitForSeconds(0.55f);
            CrossFade(anim, "Death", 0.35f);
            yield return new WaitForSeconds(0.45f);
            if (headBodyFall != null) foleySrc.PlayOneShot(headBodyFall, 1f);
        }

        /// <summary>Copia os triângulos pesados no osso da cabeça (pose atual) para uma malha solta.</summary>
        private static Mesh ExtractHead(SkinnedMeshRenderer smr, Transform headBone)
        {
            var bones = smr.bones;
            var headSet = new HashSet<int>();
            for (int i = 0; i < bones.Length; i++)
                if (bones[i] != null && bones[i].IsChildOf(headBone)) headSet.Add(i);
            if (headSet.Count == 0) return null;

            var baked = new Mesh();
            smr.BakeMesh(baked, true);
            var src = smr.sharedMesh;
            var bw = src.boneWeights;
            var v = baked.vertices; var n = baked.normals; var uv = src.uv;
            bool[] isHead = new bool[v.Length];
            for (int i = 0; i < v.Length && i < bw.Length; i++)
            {
                float w = 0f;
                if (headSet.Contains(bw[i].boneIndex0)) w += bw[i].weight0;
                if (headSet.Contains(bw[i].boneIndex1)) w += bw[i].weight1;
                if (headSet.Contains(bw[i].boneIndex2)) w += bw[i].weight2;
                if (headSet.Contains(bw[i].boneIndex3)) w += bw[i].weight3;
                isHead[i] = w > 0.5f;
            }
            var map = new Dictionary<int, int>();
            var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nuv = new List<Vector2>();
            var subTris = new List<int>[src.subMeshCount];
            for (int s = 0; s < src.subMeshCount; s++)
            {
                subTris[s] = new List<int>();
                var tris = src.GetTriangles(s);
                for (int t = 0; t < tris.Length; t += 3)
                {
                    int a = tris[t], b = tris[t + 1], c = tris[t + 2];
                    if (!(isHead[a] && isHead[b] && isHead[c])) continue;
                    foreach (int idx in new[] { a, b, c })
                    {
                        if (!map.TryGetValue(idx, out int ni))
                        {
                            ni = nv.Count; map[idx] = ni;
                            nv.Add(v[idx]); nn.Add(n.Length > idx ? n[idx] : Vector3.up); nuv.Add(uv.Length > idx ? uv[idx] : Vector2.zero);
                        }
                        subTris[s].Add(ni);
                    }
                }
            }
            Destroy(baked);
            if (nv.Count < 10) return null;
            var m = new Mesh { name = "CabecaPolicial" };
            if (nv.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, nuv);
            m.subMeshCount = src.subMeshCount;
            for (int s = 0; s < src.subMeshCount; s++) m.SetTriangles(subTris[s], s);
            m.RecalculateBounds();
            return m;
        }

        private void SpawnBlood(Transform parent, Vector3 localOffset, float speed, float rate, float duration, Vector3? dir = null)
        {
            var go = new GameObject("Sangue");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.rotation = Quaternion.LookRotation(dir ?? (Vector3.up + Vector3.back * 0.35f));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = duration; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(speed * 0.45f, speed);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.05f, 0.04f), new Color(0.95f, 0.14f, 0.10f));
            main.gravityModifier = 1.1f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 600;
            var em = ps.emission;
            em.rateOverTime = new ParticleSystem.MinMaxCurve(rate, AnimationCurve.Linear(0f, 1f, 1f, 0.1f));
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 22f; sh.radius = 0.03f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.bounce = 0.02f; col.lifetimeLoss = 0.6f; col.dampen = 0.9f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (bloodParticleMat != null) r.sharedMaterial = bloodParticleMat;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.05f; r.lengthScale = 1.6f;
            ps.Play();
        }

        private void Pool(Vector3 pos, float size, float grow)
        {
            if (bloodPoolMat == null) return;
            var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(q.GetComponent<Collider>());
            q.name = "PocaSangue";
            q.transform.SetPositionAndRotation(pos, Quaternion.Euler(90f, Random.Range(0f, 360f), 0f));
            q.transform.localScale = Vector3.one * 0.05f;
            q.GetComponent<Renderer>().sharedMaterial = bloodPoolMat;
            StartCoroutine(Grow(q.transform, size, grow));
        }

        private static IEnumerator Grow(Transform t, float size, float secs)
        {
            yield return new WaitForSeconds(0.25f);
            for (float k = 0f; k < secs && t != null; k += Time.deltaTime)
            {
                t.localScale = Vector3.one * Mathf.Lerp(0.05f, size, 1f - Mathf.Pow(1f - k / secs, 2f));
                yield return null;
            }
        }

        /// <summary>A luz de emergência sobre o balcão: entra com as outras e banha policial e Lenin de vermelho
        /// (sem ela o golpe vira silhueta no breu).</summary>
        private IEnumerator CounterEmergencyLight(float delay)
        {
            yield return new WaitForSeconds(delay);
            var go = new GameObject("LuzEmergenciaBalcao");
            go.transform.SetParent(transform, false);
            go.transform.position = new Vector3(50.35f, 2.85f, 418.2f);
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = new Color(1f, 0.28f, 0.2f); l.range = 5.5f; l.intensity = 0f;
            l.shadows = LightShadows.Soft;
            Sfx(emergencyThunk, go.transform.position, 0.6f, 7000f, 0.9f, 1f, 1.5f, 16f);
            for (float t = 0f; t < 0.8f; t += Time.deltaTime)
            {
                l.intensity = Mathf.Lerp(0f, 3.2f, t / 0.8f) * (Random.value > 0.15f ? 1f : 0.4f);
                yield return null;
            }
            l.intensity = 3.2f;
        }

        // ------------------------------------------------------------------ porta de aço

        private void Punch(Vector2 leafPoint, float depth, AudioClip clip, float vol)
        {
            if (clip != null) doorSrc.PlayOneShot(clip, vol);
            interior.DentSecurityDoor(leafPoint, depth, 0.24f);
            shakeAmp = Mathf.Max(shakeAmp, 0.018f);
            // a folha dá um tranco no trinco, o batente solta poeira, as fluorescentes engasgam
            if (interior.SecurityDoor != null) interior.SecurityDoor.Jolt(-0.6f - depth * 8f, 0.4f);
            Dust(new Vector3(50f, 2.62f, 415.12f), 0.6f + depth * 6f);
            if (Random.value < 0.7f) { interior.Flicker(0.35f + depth * 3f, Random.Range(1, 3)); FlickerBuzz(0.28f); }
        }

        // ------------------------------------------------------------------ som da cena

        private Act7PrecinctSoundscape soundscape;
        private AudioSource breathSrc;

        // ---- o corpo da Clear depois da decapitação (2026-12-12): coração, a respiração dele, ouvido estourado, encolher
        private AudioSource heartSrc, leninBreathSrc;
        private AudioLowPassFilter deafFilter;
        private Transform leninBreathAt;
        private float heartVol, heartPitch = 1f, leninBreathVol, deaf, crouch, crouchT, flinch, flinchYaw;

        /// <summary>Liga o "corpo" (coração 2D + respiração do Lenin 3D + filtro do ouvido no listener).</summary>
        private void BodyOn(Transform leninHead)
        {
            leninBreathAt = leninHead;
            if (heartbeat != null && heartSrc == null)
            {
                var go = new GameObject("CoracaoClear");
                go.transform.SetParent(transform, false);
                heartSrc = go.AddComponent<AudioSource>();
                heartSrc.clip = heartbeat; heartSrc.loop = true; heartSrc.playOnAwake = false;
                heartSrc.spatialBlend = 0f; heartSrc.volume = 0f; heartSrc.priority = 20;
                heartSrc.bypassListenerEffects = true;   // é dentro dela: o tiro não abafa o coração
                heartSrc.Play();
            }
            if (leninBreath != null && leninBreathSrc == null)
            {
                var go = new GameObject("RespiracaoLenin");
                go.transform.SetParent(transform, false);
                leninBreathSrc = go.AddComponent<AudioSource>();
                leninBreathSrc.clip = leninBreath; leninBreathSrc.loop = true; leninBreathSrc.playOnAwake = false;
                leninBreathSrc.spatialBlend = 1f; leninBreathSrc.minDistance = 1.2f; leninBreathSrc.maxDistance = 14f;
                leninBreathSrc.rolloffMode = AudioRolloffMode.Linear; leninBreathSrc.dopplerLevel = 0f; leninBreathSrc.volume = 0f;
                leninBreathSrc.pitch = 0.86f;
                leninBreathSrc.Play();
                leninBreathSrc.time = Random.Range(0f, leninBreath.length * 0.6f);
            }
            var listener = FindFirstObjectByType<AudioListener>();
            if (listener != null && deafFilter == null)
            {
                deafFilter = listener.GetComponent<AudioLowPassFilter>();
                if (deafFilter == null) deafFilter = listener.gameObject.AddComponent<AudioLowPassFilter>();
                deafFilter.cutoffFrequency = 22000f; deafFilter.lowpassResonanceQ = 1f;
            }
        }

        private void BodyOff()
        {
            heartVol = 0f; leninBreathVol = 0f; crouchT = 0f; deaf = 0f;
            StartCoroutine(After(2.5f, () =>
            {
                if (heartSrc != null) Destroy(heartSrc.gameObject);
                if (leninBreathSrc != null) Destroy(leninBreathSrc.gameObject);
                if (deafFilter != null) Destroy(deafFilter);
                heartSrc = null; leninBreathSrc = null; deafFilter = null;
            }));
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            if (heartSrc != null)
            {
                heartSrc.volume = Mathf.MoveTowards(heartSrc.volume, heartVol, dt * (heartVol <= 0f ? 0.9f : 0.35f));
                heartSrc.pitch = Mathf.MoveTowards(heartSrc.pitch, heartPitch, dt * 0.18f);
            }
            if (leninBreathSrc != null)
            {
                if (leninBreathAt != null) leninBreathSrc.transform.position = leninBreathAt.position + Vector3.up * 1.5f;
                leninBreathSrc.volume = Mathf.MoveTowards(leninBreathSrc.volume, leninBreathVol, dt * 0.4f);
            }
            // o ouvido volta devagar depois de cada tiro na sala fechada
            deaf = Mathf.MoveTowards(deaf, 0f, dt / 5.5f);
            if (deafFilter != null) deafFilter.cutoffFrequency = Mathf.Lerp(22000f, 650f, Mathf.Pow(deaf, 0.6f));
            crouch = Mathf.MoveTowards(crouch, crouchT, dt * (crouchT > crouch ? 0.9f : 0.3f));
            flinch = Mathf.MoveTowards(flinch, 0f, dt * 4.5f);
        }

        /// <summary>A Clear se encolhe no estampido: pisca a cabeça para baixo e para o lado, abaixa o corpo.</summary>
        private void Flinch(float amount)
        {
            flinch = Mathf.Max(flinch, amount);
            flinchYaw = Random.Range(-1f, 1f);
            crouchT = Mathf.Max(crouchT, 0.24f);
            deaf = 1f;
            if (clothRustle != null && clothRustle.Length > 0 && pc != null)
            {
                var a = Sfx(clothRustle[Random.Range(0, clothRustle.Length)], pc.transform.position + Vector3.up * 1.1f, 0.35f, 0f, Random.Range(0.95f, 1.08f), 0f, 1f, 5f);
                if (a != null) a.bypassListenerEffects = true;
            }
        }

        /// <summary>Fumaça da pólvora: fica pairando no facho da lanterna depois de cada tiro.</summary>
        private void GunSmoke(Vector3 pos, Vector3 dir)
        {
            if (dustMat == null) return;
            var go = new GameObject("FumacaTiro");
            go.transform.SetParent(transform, false);
            go.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(dir.sqrMagnitude > 0.0001f ? dir : Vector3.forward));
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(2.2f, 3.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.25f, 0.9f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.62f, 0.6f, 0.58f, 0.22f), new Color(0.78f, 0.76f, 0.72f, 0.34f));
            main.gravityModifier = -0.015f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 40;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)16), new ParticleSystem.Burst(0.05f, (short)6) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 18f; sh.radius = 0.015f;
            var lim = ps.limitVelocityOverLifetime; lim.enabled = true; lim.limit = 0.08f; lim.dampen = 0.35f;
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.06f; noise.frequency = 0.6f;
            var col = ps.colorOverLifetime; col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.08f), new GradientAlphaKey(0.45f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var size = ps.sizeOverLifetime; size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.6f, 1f, 3.2f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dustMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 4.5f);
        }

        /// <summary>One-shot posicionado (3D) com passa-baixa opcional: o que vem de trás de parede/porta sai abafado.</summary>
        private AudioSource Sfx(AudioClip clip, Vector3 pos, float vol, float lowpass = 0f, float pitch = 1f, float spatial = 1f, float min = 2f, float max = 30f)
        {
            if (clip == null) return null;
            var go = new GameObject("Sfx_" + clip.name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = spatial; s.minDistance = min; s.maxDistance = max;
            s.rolloffMode = AudioRolloffMode.Linear; s.dopplerLevel = 0f;
            s.clip = clip; s.volume = vol; s.pitch = pitch;
            if (lowpass > 0f) { var f = go.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = lowpass; f.lowpassResonanceQ = 1f; }
            s.Play();
            Destroy(go, clip.length / Mathf.Max(0.1f, pitch) + 0.3f);
            return s;
        }

        private void FlickerBuzz(float vol)
        {
            if (flickerBuzz == null || flickerBuzz.Length == 0) return;
            Vector3 eye = pc != null ? pc.transform.position + Vector3.up * 1.6f : interior.CopRoot.position;
            Sfx(flickerBuzz[Random.Range(0, flickerBuzz.Length)], interior.NearestLamp(eye), vol, 6000f, Random.Range(0.9f, 1.05f), 1f, 2f, 14f);
        }

        private IEnumerator After(float secs, System.Action a)
        {
            yield return new WaitForSeconds(secs);
            a?.Invoke();
        }

        private IEnumerator StepsAway(Vector3 from, Vector3 to, int count, float interval, float vol, float lowpass)
        {
            if (outsideSteps == null || outsideSteps.Length == 0) yield break;
            for (int i = 0; i < count; i++)
            {
                float k = count > 1 ? i / (count - 1f) : 0f;
                var clip = outsideSteps[(i * 5 + 1) % outsideSteps.Length];
                Sfx(clip, Vector3.Lerp(from, to, k), vol * Mathf.Lerp(1f, 0.5f, k), lowpass * Mathf.Lerp(1f, 0.7f, k), Random.Range(0.9f, 0.98f), 1f, 2f, 22f);
                yield return new WaitForSeconds(interval * Random.Range(0.9f, 1.12f));
            }
        }

        private IEnumerator SirenPass(Vector3 a, Vector3 b, float vol)
        {
            var s = Sfx(distantSiren, a, 0f, 1500f, 1f, 0.55f, 30f, 140f);
            if (s == null) yield break;
            float len = distantSiren.length;
            for (float t = 0f; t < len && s != null; t += Time.deltaTime)
            {
                s.transform.position = Vector3.Lerp(a, b, t / len);
                s.volume = vol * Mathf.Clamp01(t / 2f) * Mathf.Clamp01((len - t) / 2.5f);
                yield return null;
            }
        }

        /// <summary>Respiração contida da Clear (2D, sem fala): sobe no silêncio, prende na aparição.</summary>
        private IEnumerator Breath(float to, float secs)
        {
            if (clearBreath == null) yield break;
            if (breathSrc == null)
            {
                if (to <= 0f) yield break;
                var go = new GameObject("RespiracaoClear");
                go.transform.SetParent(transform, false);
                breathSrc = go.AddComponent<AudioSource>();
                breathSrc.clip = clearBreath; breathSrc.loop = true; breathSrc.playOnAwake = false;
                breathSrc.spatialBlend = 0f; breathSrc.volume = 0f; breathSrc.priority = 40;
                breathSrc.bypassListenerEffects = true;
                var f = go.AddComponent<AudioLowPassFilter>(); f.cutoffFrequency = 7500f;
            }
            if (to > 0f && !breathSrc.isPlaying) breathSrc.Play();
            float from = breathSrc.volume;
            for (float t = 0f; t < secs && breathSrc != null; t += Time.deltaTime)
            {
                breathSrc.volume = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / secs));
                yield return null;
            }
            if (breathSrc == null) yield break;
            breathSrc.volume = to;
            if (to <= 0f) breathSrc.Stop();
        }

        /// <summary>Poeira de reboco caindo do batente da porta de aço.</summary>
        private void Dust(Vector3 pos, float amount)
        {
            if (dustMat == null) return;
            var go = new GameObject("PoeiraBatente");
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.3f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.4f, 2.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(0.02f, 0.18f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.13f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.5f, 0.48f, 0.44f, 0.28f), new Color(0.66f, 0.63f, 0.57f, 0.45f));
            main.gravityModifier = 0.06f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = 120;
            var em = ps.emission;
            em.rateOverTime = 0f;
            int n = Mathf.Clamp(Mathf.RoundToInt(26f * amount), 10, 90);
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)n), new ParticleSystem.Burst(0.12f, (short)(n / 2)) });
            var sh = ps.shape;
            sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(1.05f, 0.04f, 0.12f);
            sh.rotation = Vector3.zero;
            var vel = ps.velocityOverLifetime;
            vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.12f);
            vel.z = new ParticleSystem.MinMaxCurve(0.02f, 0.14f);
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var gr = new Gradient();
            gr.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                       new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.6f, 0.6f), new GradientAlphaKey(0f, 1f) });
            col.color = gr;
            var size = ps.sizeOverLifetime;
            size.enabled = true; size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.8f));
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = dustMat;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
            Destroy(go, 3.2f);
        }

        private Vector3 DoorAim() => new Vector3(50f, 1.55f, 415f);
        /// <summary>A passagem do saguão para o Registro de Ocorrências (parede oeste).</summary>
        private Vector3 RegistroDoor() => new Vector3(44f, 1.5f, 417f);

        // ------------------------------------------------------------------ câmera em primeira pessoa

        private Vector3 CopHead()
        {
            var h = interior.CopHeadBone;
            if (h != null && h.gameObject.activeInHierarchy && h.localScale.x > 0.01f) return h.position + Vector3.up * 0.02f;
            return interior.CopRoot.position + Vector3.up * 1.25f;
        }

        private IEnumerator MoveTo(Vector3 pos, float secs, System.Func<Vector3> look)
        {
            Vector3 from = pc.transform.position;
            for (float t = 0f; t < secs; t += Time.deltaTime)
            {
                MoveBody(Vector3.Lerp(from, pos, Mathf.SmoothStep(0f, 1f, t / secs)));
                Apply(look(), 4f);
                yield return null;
            }
            MoveBody(pos);
        }

        private void MoveBody(Vector3 pos)
        {
            var cc = pc.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            pc.transform.position = pos;
            if (cc != null) cc.enabled = true;
        }

        private IEnumerator Look(System.Func<Vector3> target, float secs)
        {
            float y0 = yaw, p0 = pitch;
            for (float t = 0f; t < secs; t += Time.deltaTime)
            {
                Angles(target(), out float ty, out float tp);
                float k = Mathf.SmoothStep(0f, 1f, t / secs);
                yaw = Mathf.LerpAngle(y0, ty, k); pitch = Mathf.Lerp(p0, tp, k);
                ApplyRaw();
                yield return null;
            }
        }

        private IEnumerator Hold(float secs, System.Func<Vector3> look)
        {
            for (float t = 0f; t < secs; t += Time.deltaTime) { Apply(look()); yield return null; }
        }

        private IEnumerator WaitDialogue(System.Func<Vector3> look)
        {
            yield return null;
            var d = DialogueSystem.Instance;
            float guard = 0f;
            while (d != null && d.IsShowing && guard < 20f) { guard += Time.deltaTime; Apply(look()); yield return null; }
        }

        private void Apply() => ApplyRaw();

        private void Apply(Vector3 target, float follow = 7f)
        {
            Angles(target, out float ty, out float tp);
            float k = 1f - Mathf.Exp(-follow * Time.deltaTime);
            yaw = Mathf.LerpAngle(yaw, ty, k); pitch = Mathf.Lerp(pitch, tp, k);
            ApplyRaw();
        }

        // câmera "na mão": balanço lento + respiração, mais forte e mais rápida conforme a tensão sobe
        private float tension, swayPhase;
        private bool swayOn;

        private void ApplyRaw()
        {
            shake = shakeAmp > 0f ? Random.insideUnitSphere * shakeAmp : Vector3.zero;
            shakeAmp = Mathf.MoveTowards(shakeAmp, 0f, Time.deltaTime * 0.05f);
            float swayYaw = 0f, swayPitch = 0f, bob = 0f;
            if (swayOn)
            {
                swayPhase += Time.deltaTime * Mathf.Lerp(0.22f, 0.45f, tension);
                float amp = Mathf.Lerp(0.25f, 0.85f, tension);
                float breath = Mathf.Sin(swayPhase * Mathf.PI * 2f);
                swayYaw = (Mathf.PerlinNoise(Time.time * 0.31f, 3.7f) - 0.5f) * amp * 1.3f;
                swayPitch = (Mathf.PerlinNoise(8.1f, Time.time * 0.27f) - 0.5f) * amp + breath * Mathf.Lerp(0.1f, 0.28f, tension);
                bob = breath * Mathf.Lerp(0.0025f, 0.006f, tension);
            }
            pc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (pc.CameraHolder != null)
            {
                float fl = flinch * flinch;
                pc.CameraHolder.localPosition = new Vector3(shake.x, pc.StandEyeHeight - crouch - fl * 0.05f + shake.y + bob, 0f);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch + shake.z * 40f + swayPitch + fl * 4.5f, swayYaw + fl * flinchYaw * 3f, fl * flinchYaw * 2.5f);
            }
        }

        private void Angles(Vector3 target, out float ty, out float tp)
        {
            Vector3 eye = pc.transform.position + Vector3.up * (pc.StandEyeHeight - crouch);
            Vector3 d = target - eye;
            Vector3 flat = new Vector3(d.x, 0f, d.z);
            ty = flat.sqrMagnitude > 0.0001f ? Mathf.Atan2(flat.x, flat.z) * Mathf.Rad2Deg : yaw;
            tp = -Mathf.Atan2(d.y, Mathf.Max(0.01f, flat.magnitude)) * Mathf.Rad2Deg;
        }

        private static void CrossFade(Animator a, string state, float t)
        {
            if (a != null && a.isActiveAndEnabled) a.CrossFadeInFixedTime(state, t);
        }

        private AudioSource MakeSource(string n, Vector3 pos, float spatial, float min, float max)
        {
            var go = new GameObject(n);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var s = go.AddComponent<AudioSource>();
            s.playOnAwake = false; s.spatialBlend = spatial; s.minDistance = min; s.maxDistance = max;
            s.rolloffMode = AudioRolloffMode.Linear;
            return s;
        }
    }

    /// <summary>Mantém um osso colapsado (escala zero) por cima da animação — some com a cabeça do corpo.</summary>
    public sealed class Act7BoneCollapse : MonoBehaviour
    {
        public Transform Target;
        private void LateUpdate() { if (Target != null) Target.localScale = Vector3.zero; }
    }

    /// <summary>O revólver do agente segue a mão direita (aponta pelo antebraço ou, mirando, para o alvo) e a lanterna de
    /// peito acompanha o tronco — caído de costas, o facho fica no teto. Sem filho de osso: o corpo tem escala própria.</summary>
    public sealed class Act7HeldGun : MonoBehaviour
    {
        public float AimWeight;
        public Vector3 AimTarget;
        [Tooltip("Mãos tremendo de medo: o cano e o facho da lanterna balançam (0..1).")]
        public float Tremble;
        private Quaternion Shake(float deg, float seed) =>
            Quaternion.Euler((Mathf.PerlinNoise(Time.time * 9f, seed) - 0.5f) * deg * 2f, (Mathf.PerlinNoise(seed, Time.time * 8f) - 0.5f) * deg * 2f, 0f);
        public Vector3 Muzzle { get; private set; }
        public Vector3 Barrel { get; private set; } = Vector3.forward;
        private Transform gun, hand, fore, lArm, rArm, hips, neck;
        private Light beam, bounce;
        private float barrelEnd = 0.12f;

        public void Setup(Animator a, Transform gunT)
        {
            gun = gunT;
            hand = a.GetBoneTransform(HumanBodyBones.RightHand);
            fore = a.GetBoneTransform(HumanBodyBones.RightLowerArm);
            lArm = a.GetBoneTransform(HumanBodyBones.LeftUpperArm);
            rArm = a.GetBoneTransform(HumanBodyBones.RightUpperArm);
            hips = a.GetBoneTransform(HumanBodyBones.Hips);
            neck = a.GetBoneTransform(HumanBodyBones.Neck) ?? a.GetBoneTransform(HumanBodyBones.Head);
            if (gun != null)
            {
                var mf = gun.GetComponentInChildren<MeshFilter>(true);
                if (mf != null && mf.sharedMesh != null) barrelEnd = mf.sharedMesh.bounds.max.z;
            }
            Muzzle = hand != null ? hand.position : transform.position + Vector3.up * 1.2f;
            if (beam != null) return;
            var go = new GameObject("LanternaPeito");
            go.transform.SetParent(transform, false);
            beam = go.AddComponent<Light>();
            beam.type = LightType.Spot; beam.color = new Color(1f, 0.95f, 0.86f);
            beam.intensity = 12f; beam.range = 18f; beam.spotAngle = 56f; beam.innerSpotAngle = 26f;
            beam.shadows = LightShadows.Soft; beam.shadowStrength = 0.9f; beam.shadowNearPlane = 0.1f;
            var body = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(body.GetComponent<Collider>());
            body.name = "Lanterna";
            body.transform.SetParent(go.transform, false);
            body.transform.localPosition = new Vector3(0f, 0f, -0.04f);
            body.transform.localScale = new Vector3(0.045f, 0.045f, 0.07f);
            var sh = Shader.Find("Universal Render Pipeline/Unlit");
            if (sh != null) { var m = new Material(sh); m.SetColor("_BaseColor", new Color(0.92f, 0.9f, 0.82f)); body.GetComponent<Renderer>().sharedMaterial = m; }
            body.GetComponent<Renderer>().shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            // o que o facho devolve do chão/parede na frente dele: sem isso ele some atrás da própria lanterna
            var bo = new GameObject("RebateLanterna");
            bo.transform.SetParent(transform, false);
            bounce = bo.AddComponent<Light>();
            bounce.type = LightType.Point; bounce.color = new Color(1f, 0.93f, 0.84f);
            bounce.intensity = 0.45f; bounce.range = 2.4f; bounce.shadows = LightShadows.None;
        }

        private void LateUpdate()
        {
            if (gun != null && gun.gameObject.activeInHierarchy && hand != null && fore != null)
            {
                Vector3 arm = (hand.position - fore.position).normalized;
                Vector3 grip = hand.position + arm * 0.07f;
                Vector3 dir = AimWeight > 0.001f ? Vector3.Slerp(arm, (AimTarget - grip).normalized, AimWeight) : arm;
                if (Tremble > 0.001f) dir = Shake(2.4f * Tremble, 1.7f) * dir;
                Vector3 up = Vector3.ProjectOnPlane(Vector3.up, dir);
                if (up.sqrMagnitude < 0.0004f) up = Vector3.ProjectOnPlane(transform.forward, dir);
                var rot = Quaternion.LookRotation(dir, up.normalized);
                // origem do modelo no centro do tambor; o cabo fica ~5 cm abaixo e ~4,5 cm atrás
                gun.SetPositionAndRotation(grip + rot * new Vector3(0f, 0.05f, 0.045f), rot);
                Barrel = dir;
                Muzzle = gun.position + rot * new Vector3(0f, 0.022f, barrelEnd + 0.02f);
            }
            if (beam != null && lArm != null && rArm != null && hips != null && neck != null)
            {
                Vector3 right = rArm.position - lArm.position, up = (neck.position - hips.position).normalized;
                Vector3 fwd = Vector3.Cross(right, up);
                fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : transform.forward;
                Vector3 p = (lArm.position + rArm.position) * 0.5f - up * 0.16f + fwd * 0.15f - right.normalized * 0.07f;
                Vector3 aim = (fwd - up * 0.06f).normalized;
                beam.transform.SetPositionAndRotation(p, Quaternion.LookRotation(aim, up) * (Tremble > 0.001f ? Shake(1.6f * Tremble, 5.3f) : Quaternion.identity));
                if (bounce != null) bounce.transform.position = p + aim * 0.75f;
            }
        }
    }
}
