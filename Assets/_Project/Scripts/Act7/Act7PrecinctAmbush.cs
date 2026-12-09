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
        [SerializeField] private AudioClip jumpscareHit;

        [Header("Lenin")]
        [SerializeField] private AnimationClip leninScream;
        [SerializeField] private AnimationClip leninSlash;
        [SerializeField] private float slashImpact01 = 0.42f;

        [Header("Sangue")]
        [SerializeField] private Material bloodParticleMat;
        [SerializeField] private Material bloodPoolMat;
        [SerializeField] private Material stumpMat;

        public bool Playing { get; private set; }

        private PlayerController pc;
        private float yaw, pitch;
        private Vector3 shake;
        private float shakeAmp;
        private AudioSource doorSrc, foleySrc;

        private static DialogueData.Line L(string who, string text, float extra = 0f) =>
            new DialogueData.Line { speaker = who, text = text, extraHold = extra };

        public IEnumerator Play(PlayerController player, Act7SlumStalkerController stalker)
        {
            if (interior == null || player == null) yield break;
            Playing = true;
            pc = player;
            pc.CanMove = false;
            pc.CanLookOverride = false;
            yaw = pc.transform.eulerAngles.y;
            pitch = pc.Pitch;
            var dlg = DialogueSystem.Instance;
            var cop = interior.CopAnimator;
            if (jumpscareHit != null) JumpscareAudio.Preload(jumpscareHit);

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
            CrossFade(cop, "Talk", 0.3f);
            dlg?.ShowLines(L("Policial", "Boa noite. Fecha essa porta aí, moça, que tá entrando chuva."));
            yield return Hold(3.2f, CopHead);

            // ela vira e a porta de aço se fecha
            yield return Look(() => new Vector3(50f, 1.55f, 415f), 0.7f);
            for (float t = 0f; t < 0.9f; t += Time.deltaTime)
            {
                interior.SetSecurityDoorOpen01(1f - Mathf.SmoothStep(0f, 1f, t / 0.9f));
                Apply();
                yield return null;
            }
            interior.SetSecurityDoorOpen01(0f);
            if (doorClose != null) doorSrc.PlayOneShot(doorClose, 1f);
            yield return Hold(0.6f, () => new Vector3(50f, 1.55f, 415f));
            yield return Look(CopHead, 0.7f);

            CrossFade(cop, "SitIdle", 0.4f);
            dlg?.ShowLines(
                L("Clear", "Moço, por favor... tem um homem atrás de mim. Ele tá me seguindo desde a avenida."),
                L("Policial", "Hum. Nome completo e RG. Foi furto ou roubo?", 0.2f));
            yield return WaitDialogue(CopHead);
            dlg?.ShowLines(L("Clear", "Não roubaram nada! Ele é o assassino... o da camionete. Ele saiu do fogo!", 0.3f));
            yield return Hold(2.4f, CopHead);

            // 2) ela fala do assassino: o primeiro soco
            Punch(new Vector2(0.52f, 1.35f), 0.055f, punchB, 1.0f);
            dlg?.CutOff();
            yield return Look(() => new Vector3(50f, 1.5f, 415f), 0.35f);
            yield return Hold(0.7f, DoorAim);
            if (muffledScream != null) doorSrc.PlayOneShot(muffledScream, 0.75f);
            yield return Hold(0.9f, DoorAim);
            var dents = new[] { new Vector2(0.38f, 1.55f), new Vector2(0.66f, 1.12f), new Vector2(0.45f, 1.0f), new Vector2(0.60f, 1.62f) };
            float[] gaps = { 0.85f, 0.6f, 1.1f, 0.5f };
            for (int i = 0; i < dents.Length; i++)
            {
                Punch(dents[i], 0.04f + 0.012f * i, (i % 2 == 0) ? punchA : punchB, 0.9f + 0.05f * i);
                yield return Hold(gaps[i], DoorAim);
            }

            // 3) o policial debocha
            yield return Look(CopHead, 0.6f);
            CrossFade(cop, "Mock", 0.4f);
            dlg?.ShowLines(L("Policial", "Ihhh... é o Zé do 102 de novo, bêbado. Relaxa, princesa: essa porta aí é blindada."));
            yield return Hold(1.4f, CopHead);
            Punch(new Vector2(0.50f, 1.30f), 0.08f, punchB, 1.0f);
            yield return WaitDialogue(CopHead);
            dlg?.ShowLines(L("Clear", "Você não tá entendendo! Ele vai entrar!"));
            yield return Hold(0.6f, CopHead);
            Punch(new Vector2(0.42f, 1.45f), 0.07f, punchA, 1.0f);
            yield return WaitDialogue(CopHead);
            CrossFade(cop, "Talk", 0.4f);
            dlg?.ShowLines(L("Policial", "Assassino que saiu do fogo... tá vendo muito filme, hein? Senta lá e espera."));
            yield return WaitDialogue(CopHead);
            CrossFade(cop, "SitIdle", 0.5f);

            // 4) silêncio. Os socos pararam.
            yield return Look(() => new Vector3(50f, 1.5f, 415f), 1.2f);
            dlg?.ShowLines(L("Clear", "...Parou?"));
            yield return Hold(2.6f, DoorAim);

            // 5) apagão
            if (powerFailure != null) foleySrc.PlayOneShot(powerFailure, 1f);
            interior.SetPower(false);
            StartCoroutine(CounterEmergencyLight(1.3f));
            yield return Hold(1.0f, DoorAim);
            yield return Look(CopHead, 0.9f);
            dlg?.ShowLines(L("Policial", "Ué... caiu a luz. Calma aí que o gerador já—"));
            if (stalker != null)
            {
                stalker.StageForCutscene(revealPos, revealRot, visible: true);
            }
            yield return Hold(1.6f, CopHead);

            // 6) a luz vermelha revela o Lenin atrás dele
            dlg?.CutOff();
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
            if (jumpscareHit != null) JumpscareAudio.Play(jumpscareHit, 1f);
            shakeAmp = 0.03f;
            Vector3 LeninHead() => lenin != null ? lenin.position + Vector3.up * 1.55f : revealPos + Vector3.up * 1.6f;
            yield return Look(() => Vector3.Lerp(CopHead(), LeninHead(), 0.55f), 0.25f);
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

            // devolve o controle olhando para ele
            shakeAmp = 0f;
            Apply(LeninHead());
            pc.SyncCameraState(pitch, pc.StandEyeHeight);
            pc.CanMove = true;
            Playing = false;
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

        private void SpawnBlood(Transform parent, Vector3 localOffset, float speed, float rate, float duration)
        {
            var go = new GameObject("Sangue");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = localOffset;
            go.transform.rotation = Quaternion.LookRotation(Vector3.up + Vector3.back * 0.35f);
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
        }

        private Vector3 DoorAim() => new Vector3(50f, 1.55f, 415f);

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

        private void ApplyRaw()
        {
            shake = shakeAmp > 0f ? Random.insideUnitSphere * shakeAmp : Vector3.zero;
            shakeAmp = Mathf.MoveTowards(shakeAmp, 0f, Time.deltaTime * 0.05f);
            pc.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
            if (pc.CameraHolder != null)
            {
                pc.CameraHolder.localPosition = new Vector3(shake.x, pc.StandEyeHeight + shake.y, 0f);
                pc.CameraHolder.localRotation = Quaternion.Euler(pitch + shake.z * 40f, 0f, 0f);
            }
        }

        private void Angles(Vector3 target, out float ty, out float tp)
        {
            Vector3 eye = pc.transform.position + Vector3.up * pc.StandEyeHeight;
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
}
