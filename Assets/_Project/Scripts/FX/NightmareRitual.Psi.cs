using System.Collections.Generic;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// A força (2026-12-25, a pedido: "mais efeitos especiais quando ele usa a telecinese"). Tudo dentro do que a ordem é: magnetismo e estática.
    /// O olho da testa acende; a limalha do piso sobe e desenha as linhas de campo em volta dela; o vidro das TVs descarrega em arcos para o que
    /// flutua; cacos giram em vórtice; a cada fechada da mão (Grips) tudo implode um pouco; no golpe o campo inteiro é varrido e as TVs do caminho estouram.
    /// Nada disso passa na frente do olho dele (PsiKeep.hlsl).
    /// </summary>
    public sealed partial class NightmareRitual
    {
        [Header("O olho da testa")]
        [SerializeField] private StalkerEye eye;
        [Header("A força")]
        [SerializeField] private Renderer filings; [SerializeField] private Renderer arcs; [SerializeField] private Light spark;
        [SerializeField] private ParticleSystem sparks, glass; [SerializeField] private Mesh[] shards = new Mesh[0]; [SerializeField] private Material shardMat;
        [SerializeField, Tooltip("Descargas: estalos curtos, sorteados.")] private AudioClip[] zaps = new AudioClip[0]; [SerializeField, Tooltip("A pele da testa se descolando.")] private AudioClip lidTear; [SerializeField, Tooltip("O instante em que ele acha a Clear.")] private AudioClip lidLock;

        private const int ArcN = 14, ShardN = 210; private const float PsiAt = 4.36f, WakeAt = 2.74f;
        private static readonly int BodyId = Shader.PropertyToID("_Body"), AxisId = Shader.PropertyToID("_Axis"), RiseId = Shader.PropertyToID("_Rise"), TightId = Shader.PropertyToID("_Tight"), FadeId = Shader.PropertyToID("_Fade"), BlowId = Shader.PropertyToID("_Blow"), KeepId = Shader.PropertyToID("_Keep"), ArcAId = Shader.PropertyToID("_ArcA"), ArcBId = Shader.PropertyToID("_ArcB");
        private Material filingMat, arcMat; private readonly Vector4[] arcA = new Vector4[ArcN], arcB = new Vector4[ArcN]; private readonly float[] arcDie = new float[ArcN]; private float nextArc, nextZap, flash, tight, tightVel, tear, gripAt = -9f; private int gripN; private bool saidTear, saidLock;
        private struct Shard { public Vector3 p, v; public Quaternion q; public Vector3 spin; public float r, h, a, w, size, late; public int kind; } private Shard[] shard; private readonly List<Matrix4x4>[] draw = { new List<Matrix4x4>(), new List<Matrix4x4>(), new List<Matrix4x4>() };
        private struct Burst { public float at; public Vector3 p, n; } private readonly List<Burst> bursts = new List<Burst>();
        /// <summary>A força, de 0 a 1: do dedo erguido até o golpe.</summary>
        private float Psi => S(PsiAt, 5.3f, T) * (T < flickAt ? 1f : 0f);
        /// <summary>O relógio quase para enquanto o olho abre: o resto da coreografia (clipes e sons) continua presa a <see cref="T"/>.</summary>
        private float Pace => 1f - 0.88f * S(2.74f, 2.82f, T) * (1f - S(2.98f, 3.06f, T));
        /// <summary>A atenção dela no olho que abre.</summary>
        private float Stare => eye != null && eye.Awake_ && T < InAt ? S(0f, 0.55f, eye.Age) * (1f - S(2.15f, 3.0f, eye.Age)) : 0f;

        private void PsiAwake()
        {
            if (filings != null) { filings.GetComponent<MeshFilter>().sharedMesh = FilingMesh(); filingMat = filings.material; } if (arcs != null) { arcs.GetComponent<MeshFilter>().sharedMesh = ArcMesh(); arcMat = arcs.material; } PsiRest();
        }
        private void PsiRest()
        {
            if (eye != null) eye.Hide(); if (filings != null) filings.enabled = false; if (arcs != null) arcs.enabled = false; if (spark != null) spark.enabled = false; foreach (var p in new[] { sparks, glass }) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            for (int i = 0; i < ArcN; i++) { arcA[i] = arcB[i] = Vector4.zero; arcDie[i] = -1f; } shard = null; bursts.Clear(); nextArc = nextZap = flash = tight = tightVel = tear = 0f; gripAt = -9f; gripN = 0; saidTear = saidLock = false;
        }

        // ------------------------------------------------------------------------------------------------ o olho
        private void Eye_(float dt)
        {
            if (eye == null || !creature.gameObject.activeSelf) return; if (!eye.Awake_) { if (T < WakeAt) return; eye.Wake(); if (bones.Length > 1) Say(bones[1], 0.50f, 0.62f); }
            if (!saidTear && eye.Age > 0.56f) { saidTear = true; Say(lidTear != null ? lidTear : bones.Length > 2 ? bones[2] : null, 0.85f, lidTear != null ? 1f : 0.70f); Kick(0.10f); } if (!saidLock && eye.Age > StalkerEye.Lock - 0.02f) { saidLock = true; Say(lidLock, 0.80f); Say(gasp, 0.55f, 1.10f); Kick(0.22f); }
            // olha para a cara dela: na porta, a câmera; depois, a cabeça. O olho acha primeiro; o crânio vem atrás
            Vector3 at = T < InAt ? cam.transform.position : head.position; float turn = T < InAt ? 0.66f * S(StalkerEye.Lock - 0.05f, StalkerEye.Lock + 0.75f, eye.Age) : T < flickAt ? 0.50f : 0.50f * (1f - S(flickAt, landAt, T)) + 0.35f * S(13.4f, 14.4f, T); if (turn > 0f) creatureHead.rotation = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(eye.Facing, at - eye.Centre), turn) * creatureHead.rotation;
            eye.Tick(dt, at, T < InAt ? S(4.20f, 4.55f, T) : T < flickAt + 0.10f ? 1f : T < landAt ? 0.55f : T < offAt ? Mathf.Lerp(0.45f, 0.16f, S(14f, 15.5f, T)) : 0f);
        }

        // ------------------------------------------------------------------------------------------------ a força
        private void Power()
        {
            if (eye == null && filings == null) return; float dt = Time.deltaTime; if (dt <= 0f) return; Eye_(dt); if (T < PsiAt - 0.02f || T > landAt + 3f) { if (filings != null && filings.enabled && T > landAt + 3f) filings.enabled = arcs.enabled = false; if (spark != null && T > landAt + 3f) spark.enabled = false; return; }
            float psi = Psi; bool pov = T < InAt; Vector3 body = pov ? cam.transform.position - Vector3.up * 0.35f - fwd * 0.05f : chest.position, tip = finger.position; Vector4 keep = eye != null ? (Vector4)eye.Ball.position : Vector4.zero; keep.w = pov ? 0.24f : shotName == "o dedo" ? 0.42f : 0f; if (strandMat != null) strandMat.SetVector(KeepId, keep);
            // a mão fecha: o campo aperta de uma vez e volta com inércia
            while (gripN < Grips.Length && T >= Grips[gripN]) { gripN++; gripAt = T; tightVel = 13f; tear = 0.10f; if (eye != null) eye.Pinch(); Implode(body); for (int i = 0; i < 5; i++) Strike_(body, true); }
            float pull = 0.12f * psi + 0.35f * S(9.05f, flickAt - 0.1f, T); tightVel += ((pull - tight) * 95f - tightVel * 9f) * dt; tight = Mathf.Clamp(tight + tightVel * dt, -0.4f, 1.6f); tear = Mathf.MoveTowards(tear, 0f, dt * 0.55f);
            if (filingMat != null)
            {
                filings.enabled = true; float blown = T > flickAt ? T - flickAt : -1f; if (blown < 0f || lastBody == Vector3.zero) lastBody = pov ? cam.transform.position + fwd * 0.80f - Vector3.up * 0.20f : body; filingMat.SetVector(BodyId, new Vector4(lastBody.x, lastBody.y, lastBody.z, centre.y)); if (blown < 0f) filingMat.SetVector(AxisId, ((tip - body).normalized + Vector3.up * 0.35f).normalized); filingMat.SetFloat(RiseId, pov ? S(PsiAt, 5.7f, T) * 0.92f : S(InAt - 0.7f, InAt + 1.15f, T)); filingMat.SetFloat(TightId, tight); filingMat.SetFloat(FadeId, S(PsiAt, PsiAt + 0.35f, T)); filingMat.SetVector(BlowId, new Vector4(-fwd.x, -fwd.y + 0.10f, -fwd.z, blown)); filingMat.SetVector(KeepId, keep); if (blown > 1.5f) filings.enabled = false;
            }
            Arcs(dt, body, psi); Swirl(dt, body, psi); Pop();
        }
        private Vector3 lastBody;

        /// <summary>O ar fecha em cima dela: um anel que vem de fora, poeira rasa que corre para baixo dos pés, um clarão nas TVs.</summary>
        private void Implode(Vector3 body)
        {
            rings.Add(new Ringlet { at = body, born = T, speed = -5.2f, start = 1.9f, width = 0.07f, power = 0.040f, life = 0.34f }); if (land == null || T < InAt) return; if (!land.isPlaying) { var e = land.emission; e.enabled = false; land.Play(); }
            Vector3 g = new Vector3(body.x, centre.y + 0.07f, body.z); for (int i = 0; i < 16; i++) { float a = (i + Random.value) / 16f * 6.2832f; Vector3 d = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)); land.Emit(new ParticleSystem.EmitParams { position = g + d * Random.Range(1.0f, 1.5f), velocity = -d * Random.Range(1.2f, 2.4f) + Vector3.up * Random.Range(0.05f, 0.35f), startSize = Random.Range(0.18f, 0.40f), startLifetime = Random.Range(0.8f, 1.5f), startColor = new Color(1f, 1f, 1f, 0.55f), applyShapeToPosition = false }, 1); }
        }

        /// <summary>De onde a estática sai (o vidro de uma TV perto) e onde ela bate (o que flutua, ou a borda do campo; nunca o corpo dela).</summary>
        private void Strike_(Vector3 body, bool strong)
        {
            int slot = -1; for (int i = 0; i < ArcN; i++) if (arcDie[i] < T) { slot = i; break; } if (slot < 0) return; Vector3 a, b;
            if (T < InAt)
            {   // na porta: rasteja pelo batente e pela verga, longe da mão e da cara
                Vector3 F(float s, float h) => door.position + side * s - fwd * 0.13f + Vector3.up * h; float h0 = Random.Range(0.5f, 2.3f); int k = Random.Range(0, 4); a = k == 0 ? F(-0.66f, h0) : k == 1 ? F(-0.64f, 2.72f) : k == 2 ? F(Random.Range(-0.5f, 0.1f), 2.78f) : F(Random.Range(0.8f, 1.6f), Random.Range(0.4f, 1.3f)); b = k == 0 ? F(-0.66f + Random.Range(-0.5f, 0.05f), Mathf.Clamp(h0 + Random.Range(-0.8f, 0.8f), 0.1f, 2.7f)) : k == 1 ? F(-0.66f, Random.Range(1.5f, 2.3f)) : k == 2 ? F(Random.Range(-0.9f, 0.7f), 3.05f) : a + side * Random.Range(-0.5f, 0.6f) + Vector3.up * Random.Range(-0.4f, 0.5f);
            }
            else
            {
                Vector3 far = Vector3.zero; bool got = false; for (int tries = 0; tries < 14 && !got; tries++) { far = Source(out Vector3 n); Vector3 v = cam.WorldToViewportPoint(far); got = v.z > 0.5f && v.x > -0.1f && v.x < 1.1f && v.y > -0.1f && v.y < 1.1f && (far - body).sqrMagnitude < 30f; } if (!got) return; a = far;
                Vector3 best = Vector3.zero; float bd = 99f; if (Random.value < 0.62f) for (int i = 0; i < 10; i++) { Vector3 q = Bits[Random.Range(0, Bits.Count)].position; float d = (q - a).magnitude; if (d > 0.5f && d < bd) { bd = d; best = q; } } if (bd > 3.2f) { Vector3 d = (a - body).normalized; best = body + Quaternion.Euler(Random.Range(-35f, 35f), Random.Range(-50f, 50f), 0f) * d * Random.Range(0.85f, 1.15f); } b = best;
            }
            if (T > InAt && ((b - a).magnitude > 3.0f || Covers(a, b))) return; float life = Random.Range(0.07f, strong ? 0.30f : 0.20f); arcA[slot] = new Vector4(a.x, a.y, a.z, strong ? 1f : Random.Range(0.45f, 0.95f)); arcB[slot] = new Vector4(b.x, b.y, b.z, Random.value); arcDie[slot] = T + life; if (sparks != null && Random.value < 0.6f) Spit(b, (b - a).normalized * 0.6f + Vector3.up * 0.4f, 4, 1.6f);
            if (spark != null) { spark.transform.position = Vector3.Lerp(a, b, 0.35f) - fwd * 0.1f; flash = Mathf.Max(flash, strong ? 1f : 0.6f); } if (zaps.Length > 0 && T > nextZap) { nextZap = T + Random.Range(0.16f, 0.42f); Say(zaps[Random.Range(0, zaps.Length)], (strong ? 0.58f : 0.33f), Random.Range(0.86f, 1.35f)); }
        }
        /// <summary>Este arco passaria na frente da cara ou da mão dele?</summary>
        private bool Covers(Vector3 a, Vector3 b)
        {
            Vector2 V(Vector3 w) { Vector3 v = cam.WorldToViewportPoint(w); return new Vector2(v.x * cam.aspect, v.y); } Vector2 p = V(a), d = V(b) - p; float l = Mathf.Max(d.sqrMagnitude, 1e-5f); foreach (var k in new[] { creatureHead.position, finger.position }) { if (cam.WorldToViewportPoint(k).z < 0f) continue; Vector2 q = V(k) - p; if ((q - d * Mathf.Clamp01(Vector2.Dot(q, d) / l)).magnitude < 0.13f) return true; } return false;
        }
        private Vector3 Source(out Vector3 n)
        {
            var w = wake.Tvs; int loose = w.Loose.Length; if (loose > 0 && Random.value < 0.35f) { var l = w.Loose[Random.Range(0, loose)]; n = l.forward; return l.position + Vector3.up * 0.18f; } if (w.Stack.Count == 0) { n = Vector3.up; return centre; } var s = w.Stack[Random.Range(0, w.Stack.Count)]; Vector3 p = w.transform.TransformPoint(s.at), c = centre - p; c.y = 0f; n = c.normalized; return p + n * 0.24f + Vector3.up * 0.2f;
        }
        private void Spit(Vector3 at, Vector3 dir, int n, float speed) { if (sparks == null) return; for (int i = 0; i < n; i++) sparks.Emit(new ParticleSystem.EmitParams { position = at, velocity = (dir + Random.insideUnitSphere * 0.8f) * (speed * Random.Range(0.4f, 1.5f)), startSize = Random.Range(0.006f, 0.016f), startLifetime = Random.Range(0.25f, 0.8f), applyShapeToPosition = false }, 1); }

        private void Arcs(float dt, Vector3 body, float psi)
        {
            if (arcMat == null) return; if (psi > 0.15f && T > nextArc) { nextArc = T + Random.Range(0.02f, Mathf.Lerp(0.26f, 0.09f, S(5f, flickAt, T))); Strike_(body, false); }
            bool any = false; for (int i = 0; i < ArcN; i++) { if (arcDie[i] < T) { arcA[i].w = 0f; continue; } any = true; Vector4 v = arcA[i]; v.w = Mathf.Max(0.05f, v.w * (Random.value < 0.18f ? 0.25f : 1f)); arcA[i] = v.w < 0.1f ? new Vector4(v.x, v.y, v.z, 0.3f) : v; } arcs.enabled = any; if (any) { arcMat.SetVectorArray(ArcAId, arcA); arcMat.SetVectorArray(ArcBId, arcB); arcMat.SetVector(KeepId, eye != null ? new Vector4(eye.Ball.position.x, eye.Ball.position.y, eye.Ball.position.z, T < InAt ? 0.30f : 0f) : Vector4.zero); }
            flash = Mathf.MoveTowards(flash, 0f, dt * 9f); if (spark != null) { spark.enabled = flash > 0.01f; spark.intensity = 5.5f * flash * (0.5f + 0.8f * Random.value); }
        }

        /// <summary>Cacos miúdos em vórtice: sobem do piso, giram em volta dela e, no golpe, passam por ela como estilhaço.</summary>
        private void Swirl(float dt, Vector3 body, float psi)
        {
            if (shards.Length < 3 || shardMat == null || T < InAt) return;
            if (shard == null) { shard = new Shard[ShardN]; for (int i = 0; i < ShardN; i++) { float u = Random.value; shard[i] = new Shard { r = Mathf.Lerp(0.70f, 2.1f, Mathf.Sqrt(u)), h = Random.Range(-1.35f, 1.25f), a = Random.value * 6.2832f, w = Mathf.Lerp(2.7f, 0.9f, u) * Random.Range(0.8f, 1.2f), size = Mathf.Lerp(0.07f, 0.46f, Mathf.Pow(Random.value, 3f)), late = Random.value * 0.9f, q = Random.rotation, spin = Random.insideUnitSphere * 260f, kind = Random.Range(0, 3) }; } }
            foreach (var l in draw) l.Clear(); bool gone = T > flickAt; float floor = centre.y + 0.015f;
            for (int i = 0; i < ShardN; i++)
            {
                var s = shard[i];
                if (!gone) { float up = S(InAt - 0.5f + s.late, InAt + 1.1f + s.late, T); s.a += s.w * dt * (0.35f + 0.65f * up) * (1f + 0.7f * Mathf.Max(0f, tight)); float r = Mathf.Lerp(s.r * 1.25f, s.r * (1f - 0.26f * tight), up); Vector3 q = new Vector3(body.x + Mathf.Cos(s.a) * r, Mathf.Max(floor, Mathf.Lerp(floor, body.y + s.h + 0.10f * Mathf.Sin(T * 2f + i), up)), body.z + Mathf.Sin(s.a) * r); s.v = s.p == Vector3.zero ? Vector3.zero : (q - s.p) / dt; s.p = q; s.q = Quaternion.Euler(s.spin * (dt * up)) * s.q; }
                else { if (s.late >= 0f) { s.late = -1f; s.v = s.v * 0.4f - fwd * Random.Range(5f, 15f) + (s.p - body) * 1.6f + Vector3.up * Random.Range(-0.5f, 2.5f); s.spin *= 4f; } if (s.v != Vector3.zero) { s.v += Physics.gravity * dt; s.p += s.v * dt; s.q = Quaternion.Euler(s.spin * dt) * s.q; if (s.p.y < floor) { s.p.y = floor; if (s.v.y < -1.2f) { s.v = new Vector3(s.v.x * 0.55f, -s.v.y * 0.25f, s.v.z * 0.55f); s.spin *= 0.4f; } else s.v = Vector3.zero; } } }
                shard[i] = s; Vector3 eyeTo = s.p - cam.transform.position; if (eyeTo.sqrMagnitude < 0.36f) continue; draw[s.kind].Add(Matrix4x4.TRS(s.p, s.q, Vector3.one * s.size));
            }
            var rp = new RenderParams(shardMat) { layer = gameObject.layer, receiveShadows = true, shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, renderingLayerMask = 3u, worldBounds = new Bounds(body, Vector3.one * 40f) }; for (int k = 0; k < 3; k++) if (draw[k].Count > 0) for (int sub = 0; sub < shards[k].subMeshCount; sub++) Graphics.RenderMeshInstanced(rp, shards[k], sub, draw[k]);
        }

        /// <summary>O golpe corre pelas pilhas dos dois lados do caminho dela e estoura os tubos quando passa.</summary>
        private void Blast()
        {
            var w = wake.Tvs; Vector3 from = finger.position; bursts.Clear(); int tries = 0; while (bursts.Count < 18 && tries++ < 900 && w.Stack.Count > 0) { var s = w.Stack[Random.Range(0, w.Stack.Count)]; if (s.dead) continue; Vector3 p = w.transform.TransformPoint(s.at), q = p - centre; float u = Vector3.Dot(q, side), z = Vector3.Dot(q, fwd); if (z < -2.5f || z > 8.5f || Mathf.Abs(u) > 5.2f || q.y > 2.9f) continue; bool near = false; foreach (var b in bursts) near |= (b.p - p).sqrMagnitude < 0.5f; if (near) continue; Vector3 n = -side * Mathf.Sign(u); bursts.Add(new Burst { at = flickAt + 0.10f + (p - from).magnitude / 17f, p = p + n * 0.26f + Vector3.up * 0.2f, n = n }); }
            for (int i = 0; i < 26 && land != null; i++) { float a = (i + Random.value) / 26f * 6.2832f; Vector3 d = side * Mathf.Cos(a) + Vector3.up * Mathf.Sin(a); land.Emit(new ParticleSystem.EmitParams { position = from + d * 0.35f - fwd * 0.4f, velocity = d * Random.Range(5.5f, 7.5f) - fwd * Random.Range(4f, 7f), startSize = Random.Range(0.22f, 0.45f), startLifetime = Random.Range(0.45f, 0.85f), startColor = new Color(1f, 1f, 1f, 0.8f), applyShapeToPosition = false }, 1); }   // o ar se parte num anel
            tear = 0.16f; rings.Add(new Ringlet { at = from, born = T, speed = 6f, width = 0.05f, power = 0.05f, life = 0.8f }); if (eye != null) eye.Pinch();
        }
        private void Pop()
        {
            for (int i = bursts.Count - 1; i >= 0; i--)
            {
                var b = bursts[i]; if (T < b.at) continue; bursts.RemoveAt(i); Spit(b.p, b.n * 0.9f + Vector3.up * 0.35f - fwd * 0.4f, 22, 3.6f); if (glass != null) for (int k = 0; k < 12; k++) glass.Emit(new ParticleSystem.EmitParams { position = b.p + Random.insideUnitSphere * 0.12f, velocity = (b.n + Random.insideUnitSphere * 0.55f + Vector3.up * 0.25f) * Random.Range(1.2f, 4.2f), startSize = Random.Range(0.02f, 0.075f), startLifetime = 3f, rotation3D = Random.insideUnitSphere * 360f, angularVelocity3D = Random.insideUnitSphere * 700f, applyShapeToPosition = false }, 1);
                if (spark != null) { spark.transform.position = b.p + b.n * 0.3f; flash = 1.5f; } if (zaps.Length > 0 && T > nextZap) { nextZap = T + 0.05f; Say(zaps[Random.Range(0, zaps.Length)], 0.62f, Random.Range(0.7f, 1.0f)); }
            }
        }

        // ------------------------------------------------------------------------------------------------ malhas (só números; a posição nasce no shader)
        private static Mesh FilingMesh()
        {
            const int N = 18000; var u = new Vector2[N * 4]; var k = new Vector2[N * 4]; var k2 = new Vector2[N * 4]; var t = new int[N * 6]; var rs = new System.Random(5); float R() => (float)rs.NextDouble();
            for (int i = 0; i < N; i++) { var a = new Vector2(R(), Mathf.Floor(R() * 20f) / 20f + R() * 0.010f); var b = new Vector2(Mathf.Floor(R() * 7f) / 6.5f + R() * 0.02f, R()); for (int j = 0; j < 4; j++) { int q = i * 4 + j; u[q] = new Vector2(j & 1, j < 2 ? -1 : 1); k[q] = a; k2[q] = b; } int o = i * 6, s = i * 4; t[o] = s; t[o + 1] = s + 1; t[o + 2] = s + 2; t[o + 3] = s + 2; t[o + 4] = s + 1; t[o + 5] = s + 3; }   // 20 gomos e 7 cascas: linhas que se leem, não uma nuvem
            var m = new Mesh { name = "PsiFilings", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 }; m.vertices = new Vector3[N * 4]; m.uv = u; m.uv2 = k; m.uv3 = k2; m.triangles = t; m.bounds = new Bounds(Vector3.zero, Vector3.one * 900f); return m;
        }
        private static Mesh ArcMesh()
        {
            const int S0 = 44, S1 = 16; var u = new List<Vector2>(); var k = new List<Vector2>(); var t = new List<int>(); for (int a = 0; a < ArcN; a++) for (int g = 0; g < 4; g++) { int n = g == 0 ? S0 : S1; for (int i = 0; i <= n; i++) { for (int q = -1; q <= 1; q += 2) { u.Add(new Vector2(i / (float)n, q)); k.Add(new Vector2(a, g)); } if (i == n) continue; int b = u.Count - 2; t.AddRange(new[] { b, b + 1, b + 2, b + 2, b + 1, b + 3 }); } }
            var m = new Mesh { name = "PsiArcs" }; m.vertices = new Vector3[u.Count]; m.SetUVs(0, u); m.SetUVs(1, k); m.SetTriangles(t, 0); m.bounds = new Bounds(Vector3.zero, Vector3.one * 900f); return m;
        }
    }
}
