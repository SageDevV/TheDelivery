using System;
using System.Collections;
using TheDelivery.AI;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — VIDA DO LENIN NO CONFRONTO FINAL. Cada acerto do revólver soma em <see cref="HitCount"/>: ele reage
    /// (clipe de impacto/cambaleio), foge correndo pelo NavMesh para o ponto de fuga mais longe da Clear, some, e
    /// depois de <see cref="returnDelay"/> segundos volta por um dos pontos de retorno, caçando. Enquanto foge e está
    /// fora de cena ele não conta acertos. O <see cref="maxHits"/>º acerto o mata (clipe de morte) e dispara <see cref="Died"/>.
    /// Depois de cada acerto ele NÃO volta atrás dela: reaparece parado num cômodo longe, rosnando — ela tem de ir caçá-lo.
    /// Fica no hub da delegacia; <see cref="Arm"/> põe a <see cref="CreatureHitbox"/> no corpo do Lenin.
    /// </summary>
    public sealed class CreatureHealth : MonoBehaviour
    {
        [Header("Regras")]
        [SerializeField] private int maxHits = 5;
        [Tooltip("Segundos fora de cena depois de fugir, antes de voltar a caçar.")]
        [SerializeField] private float returnDelay = 14f;
        [SerializeField] private float fleeSpeed = 4.4f;
        [SerializeField] private float huntSpeed = 2.2f;
        [Tooltip("Tempo máximo correndo até o ponto de fuga (se travar no caminho, some assim mesmo).")]
        [SerializeField] private float maxFleeSeconds = 7f;

        [Header("Depois do acerto (2026-12-12)")]
        [Tooltip("Ele reaparece parado num cômodo a pelo menos esta distância dela.")]
        [SerializeField] private float lurkMinDistance = 9f;
        [Tooltip("Parado, ele só pega a Clear se ela chegar a menos disto.")]
        [SerializeField] private float lurkGrabDistance = 1.3f;

        [Header("Animações (Meshy no rig do Lenin carbonizado)")]
        [SerializeField] private AnimationClip hitClip;
        [SerializeField] private AnimationClip staggerClip;
        [SerializeField] private AnimationClip deathClip;
        [SerializeField] private AnimationClip screamClip;

        [Header("Sons (ElevenLabs)")]
        [SerializeField] private AudioClip hitSound;
        [SerializeField] private AudioClip deathSound;
        [SerializeField] private AudioClip returnRoar;

        [Header("Sangue")]
        [SerializeField] private Material bloodParticleMat;

        public int HitCount { get; private set; }
        public int MaxHits => maxHits;
        public bool Dead { get; private set; }
        public bool Vulnerable { get; private set; }
        /// <summary>Acerto que contou: (acertos, máximo).</summary>
        public event Action<int, int> Hit;
        public event Action Fled;
        public event Action Returned;
        public event Action Died;
        private Act7SlumStalkerController stalker;
        private Act7PrecinctInterior interior;
        private Transform player;
        private GameObject lenin;
        private Animator anim;
        private NavMeshAgent agent;
        private AudioSource voice;
        private PlayableGraph graph;
        private Coroutine routine;
        private static readonly int SpeedId = Animator.StringToHash("Speed");
        private static readonly int ChasingId = Animator.StringToHash("IsChasing");

        public float ReturnDelay { get => returnDelay; set => returnDelay = Mathf.Max(0f, value); }

        public void Arm(Act7SlumStalkerController stalkerController, Act7PrecinctInterior hub, Transform playerTransform)
        {
            stalker = stalkerController; interior = hub; player = playerTransform;
            lenin = stalker != null ? stalker.LeninRoot : null;
            if (lenin == null) return;
            anim = stalker.BodyAnimator;
            agent = lenin.GetComponent<NavMeshAgent>();
            HitCount = 0; Dead = false; Vulnerable = true;

            if (lenin.GetComponentInChildren<CreatureHitbox>(true) == null)
            {
                var hb = new GameObject("CreatureHitbox");
                hb.transform.SetParent(lenin.transform, false);
                hb.layer = lenin.layer;
                var cap = hb.AddComponent<CapsuleCollider>();
                cap.isTrigger = true; cap.center = new Vector3(0f, 0.95f, 0f); cap.height = 1.85f; cap.radius = 0.34f;
                hb.AddComponent<CreatureHitbox>().Owner = this;
            }
            else lenin.GetComponentInChildren<CreatureHitbox>(true).Owner = this;

            if (voice == null)
            {
                var v = new GameObject("LeninVoz");
                v.transform.SetParent(lenin.transform, false);
                v.transform.localPosition = Vector3.up * 1.6f;
                voice = v.AddComponent<AudioSource>();
                voice.playOnAwake = false; voice.spatialBlend = 1f; voice.minDistance = 2f; voice.maxDistance = 35f;
                voice.rolloffMode = AudioRolloffMode.Linear;
            }
        }

        /// <summary>Chamado pela hitbox quando uma bala acerta. Devolve true se o acerto contou.</summary>
        public bool ApplyHit(Vector3 point, Vector3 direction)
        {
            if (Dead || lenin == null) return false;
            SpawnBlood(point, -direction, Vulnerable ? 1f : 0.45f);
            if (!Vulnerable)
            {
                if (hitSound != null) voice.PlayOneShot(hitSound, 0.35f);
                return false;
            }
            HitCount++;
            Hit?.Invoke(HitCount, maxHits);
            if (routine != null) StopCoroutine(routine);
            routine = StartCoroutine(HitCount >= maxHits ? DieRoutine(direction) : HitAndFlee());
            return true;
        }

        // ------------------------------------------------------------------ reação → fuga → retorno

        private IEnumerator HitAndFlee()
        {
            Vulnerable = false;
            Freeze();
            if (hitSound != null) voice.PlayOneShot(hitSound, 0.55f);
            var clip = (HitCount % 2 == 0 && staggerClip != null) ? staggerClip : hitClip;
            float len = clip != null ? Mathf.Min(clip.length, HitCount % 2 == 0 ? 2.2f : 1.4f) : 0.9f;
            PlayClip(clip);
            FacePlayer();
            yield return new WaitForSeconds(len);
            StopClip();

            // foge correndo para o ponto de fuga mais longe dela
            Transform target = Farthest(interior != null ? interior.RetreatPoints : null);
            if (agent != null && target != null)
            {
                agent.enabled = true;
                if (agent.isOnNavMesh)
                {
                    agent.isStopped = false;
                    agent.speed = fleeSpeed;
                    agent.acceleration = 14f;
                    agent.SetDestination(target.position);
                }
            }
            float t = 0f;
            while (t < maxFleeSeconds)
            {
                t += Time.deltaTime;
                if (anim != null) { anim.SetFloat(SpeedId, agent != null ? agent.velocity.magnitude : fleeSpeed); anim.SetBool(ChasingId, true); }
                if (agent != null && agent.isOnNavMesh && !agent.pathPending && agent.remainingDistance < 0.8f) break;
                yield return null;
            }
            // some (lá fora, no escuro, ou no fundo de uma sala)
            if (stalker != null) stalker.SetVisible(false);
            if (agent != null && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); }
            Fled?.Invoke();

            for (float waited = 0f; waited < returnDelay; waited += Time.deltaTime) yield return null;
            if (Dead) yield break;

            // 2026-12-12 (pedido): ele NÃO vem atrás dela. Reaparece parado num cômodo longe dela e fica ali,
            // rosnando de tempos em tempos — ela é que tem de ir atrás dele. Só pega se ela chegar colada nele.
            Transform spot = LurkSpot();
            Vector3 at = spot != null ? spot.position : lenin.transform.position;
            if (NavMesh.SamplePosition(at, out var hit, 3f, NavMesh.AllAreas)) at = hit.position;
            Vector3 look = player != null ? player.position - at : lenin.transform.forward; look.y = 0f;
            if (stalker != null) stalker.StageForCutscene(at, Quaternion.LookRotation(look.sqrMagnitude > 0.01f ? look.normalized : Vector3.forward, Vector3.up), true);
            if (anim != null) { anim.SetFloat(SpeedId, 0f); anim.SetBool(ChasingId, false); }
            if (returnRoar != null) voice.PlayOneShot(returnRoar, 0.7f);
            Vulnerable = true;
            Returned?.Invoke();
            routine = StartCoroutine(Lurk());
        }

        /// <summary>Parado no cômodo: vira devagar para ela, rosna a cada poucos segundos (para ela achar pelo som)
        /// e só ataca se ela encostar nele.</summary>
        private IEnumerator Lurk()
        {
            float nextGrowl = UnityEngine.Random.Range(5f, 8f);
            while (!Dead && Vulnerable && lenin != null && player != null)
            {
                Vector3 d = player.position - lenin.transform.position; d.y = 0f;
                if (d.sqrMagnitude > 0.01f)
                    lenin.transform.rotation = Quaternion.RotateTowards(lenin.transform.rotation, Quaternion.LookRotation(d.normalized, Vector3.up), 40f * Time.deltaTime);
                if (d.magnitude < lurkGrabDistance && Mathf.Abs(player.position.y - lenin.transform.position.y) < 1.5f
                    && stalker != null && stalker.Capture != null)
                {
                    stalker.Capture.enabled = true;
                    stalker.Capture.Capture("Lenin parado (ela encostou)", null);
                    yield break;
                }
                nextGrowl -= Time.deltaTime;
                if (nextGrowl <= 0f && hitSound != null)
                {
                    voice.pitch = 0.82f; voice.PlayOneShot(hitSound, 0.45f);
                    nextGrowl = UnityEngine.Random.Range(6f, 10f);
                }
                yield return null;
            }
            if (voice != null) voice.pitch = 1f;
        }

        /// <summary>Um cômodo longe dela (pontos de patrulha do interior), sorteado entre os que estão a mais de
        /// <see cref="lurkMinDistance"/>; senão o mais longe.</summary>
        private Transform LurkSpot()
        {
            var pts = interior != null ? interior.HuntPatrolPoints : null;
            if (pts == null || pts.Length == 0) return Farthest(interior != null ? interior.ReturnPoints : null);
            var far = new System.Collections.Generic.List<Transform>();
            foreach (var t in pts)
                if (t != null && player != null && Vector3.Distance(t.position, player.position) > lurkMinDistance) far.Add(t);
            return far.Count > 0 ? far[UnityEngine.Random.Range(0, far.Count)] : Farthest(pts);
        }

        private IEnumerator DieRoutine(Vector3 direction)
        {
            Dead = true; Vulnerable = false;
            Freeze();
            FacePlayer();
            if (deathSound != null) voice.PlayOneShot(deathSound, 0.7f);
            if (deathClip != null) { PlayClip(deathClip); }
            float len = deathClip != null ? deathClip.length : 2f;
            // termina caído: congela no último quadro
            for (float t = 0f; t < len; t += Time.deltaTime) yield return null;
            if (graph.IsValid())
            {
                var p = (AnimationClipPlayable)graph.GetOutput(0).GetSourcePlayable();
                p.SetTime(len - 0.02f); p.Pause();
            }
            var breath = lenin.GetComponentsInChildren<AudioSource>(true);
            foreach (var s in breath) if (s != voice && s.loop) s.Stop();
            Died?.Invoke();
        }

        private void Freeze()
        {
            if (stalker != null)
            {
                if (stalker.AI != null) stalker.AI.SuspendForDirector();
                if (stalker.Capture != null) stalker.Capture.enabled = false;
            }
            if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.ResetPath(); agent.velocity = Vector3.zero; }
            if (anim != null) { anim.SetFloat(SpeedId, 0f); anim.SetBool(ChasingId, false); }
        }

        private void FacePlayer()
        {
            if (player == null || lenin == null) return;
            Vector3 d = player.position - lenin.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) lenin.transform.rotation = Quaternion.LookRotation(d.normalized, Vector3.up);
        }

        private Transform Farthest(Transform[] pts)
        {
            if (pts == null || pts.Length == 0) return null;
            Transform best = null; float bd = -1f;
            Vector3 p = player != null ? player.position : Vector3.zero;
            foreach (var t in pts)
            {
                if (t == null) continue;
                float d = (t.position - p).sqrMagnitude;
                if (d > bd) { bd = d; best = t; }
            }
            return best;
        }

        private void PlayClip(AnimationClip clip)
        {
            StopClip();
            if (clip == null || anim == null) return;
            graph = PlayableGraph.Create("LeninCombate");
            graph.SetTimeUpdateMode(DirectorUpdateMode.GameTime);
            var o = AnimationPlayableOutput.Create(graph, "LeninCombate", anim);
            var p = AnimationClipPlayable.Create(graph, clip);
            p.SetApplyFootIK(true);
            o.SetSourcePlayable(p);
            graph.Play();
        }

        private void StopClip()
        {
            if (graph.IsValid()) graph.Destroy();
        }

        private void OnDestroy() => StopClip();

        private void SpawnBlood(Vector3 point, Vector3 normal, float amount)
        {
            var go = new GameObject("SangueTiro");
            go.transform.position = point;
            go.transform.rotation = Quaternion.LookRotation(normal.sqrMagnitude > 0.001f ? normal : Vector3.up);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.duration = 0.2f; main.loop = false;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.4f, 0.9f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.2f, 3.5f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.06f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.45f, 0.05f, 0.03f), new Color(0.75f, 0.12f, 0.06f));
            main.gravityModifier = 1.2f;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.stopAction = ParticleSystemStopAction.Destroy;
            var em = ps.emission; em.rateOverTime = 0f;
            em.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)(40 * amount), (short)(70 * amount)) });
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Cone; sh.angle = 30f; sh.radius = 0.02f;
            var col = ps.collision; col.enabled = true; col.type = ParticleSystemCollisionType.World; col.bounce = 0f; col.lifetimeLoss = 0.7f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            if (bloodParticleMat != null) r.sharedMaterial = bloodParticleMat;
            r.renderMode = ParticleSystemRenderMode.Stretch; r.velocityScale = 0.04f; r.lengthScale = 1.5f;
            ps.Play();
        }
    }

    /// <summary>Colisor do corpo do Lenin que recebe as balas do <see cref="PlayerGun"/>.</summary>
    public sealed class CreatureHitbox : MonoBehaviour
    {
        public CreatureHealth Owner;
    }
}
