using System.Collections;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// A entrada do corredor das que choram desaba depois das pancadas: o teto abre em cima da porta, a laje cai em três levas, e a poeira
    /// sobe com os destroços (jorro do rombo, nuvem que se levanta do impacto, onda rente ao chão que avança pelo corredor, cacos quicando e
    /// o pó que fica no ar). NADA é ligado à vista: lajes, cacos e o monte que soterra a porta já esperam acima do forro e só entram em
    /// cena caindo pelo rombo (antes o monte aparecia pronto dentro da nuvem, e se via). Uma luz fria entra pelo rombo e morre. Física de verdade nos pedaços, congelada quando assenta. Montado pelo NightmareWakeSetup.
    /// </summary>
    public sealed class NightmareCollapse : MonoBehaviour
    {
        [SerializeField] private Rigidbody[] pieces = new Rigidbody[0];
        [Tooltip("Segundos de cada pedaço depois de o teto abrir.")] [SerializeField] private float[] delays = new float[0];
        [SerializeField] private GameObject hole; [Tooltip("O monte que soterra a porta, peça por peça, já na pose final; cada uma cai até ela.")] [SerializeField] private Transform[] heap = new Transform[0]; [Tooltip("Segundo em que cada peça do monte bate no lugar, depois de o teto abrir.")] [SerializeField] private float[] heapAt = new float[0]; [Tooltip("Altura do forro (m) acima da porta.")] [SerializeField] private float roof = 5.285f;
        [SerializeField] private ParticleSystem grit, spill, plume, wave, chips, motes, sparks;
        [SerializeField] private Light shaft, bounce; [Tooltip("O vermelho que vaza por baixo da porta enquanto ela apanha.")] [SerializeField] private Light leak;
        [Tooltip("O que morre junto: a luzinha em cima da porta.")] [SerializeField] private GameObject[] lamp = new GameObject[0];
        [SerializeField] private Collider block;
        [SerializeField] private AudioSource source;
        [SerializeField] private AudioClip crack, crash, debris;
        private Vector3[] home, rest; private Quaternion[] turn, pose; private Renderer[] looks = new Renderer[0]; private float shaftPower, bouncePower, leakPower, jolt; private bool threat;
        /// <summary>Tranco da câmera, 0..1.</summary>
        public float Shake { get; private set; }
        public bool Fallen { get; private set; }

        private void Awake() { home = new Vector3[pieces.Length]; turn = new Quaternion[pieces.Length]; for (int i = 0; i < pieces.Length; i++) { home[i] = pieces[i].transform.position; turn[i] = pieces[i].transform.rotation; } rest = new Vector3[heap.Length]; pose = new Quaternion[heap.Length]; for (int i = 0; i < heap.Length; i++) { rest[i] = heap[i].localPosition; pose[i] = heap[i].localRotation; } var l = new System.Collections.Generic.List<Renderer>(); foreach (var p in pieces) l.AddRange(p.GetComponentsInChildren<Renderer>(true)); foreach (var h in heap) l.AddRange(h.GetComponentsInChildren<Renderer>(true)); looks = l.ToArray(); if (shaft != null) shaftPower = shaft.intensity; if (bounce != null) bouncePower = bounce.intensity; if (leak != null) leakPower = leak.intensity; ResetAll(); }

        public void ResetAll()
        {
            StopAllCoroutines(); Fallen = false; Shake = 0f; if (hole != null) hole.SetActive(false); if (block != null) block.enabled = false; if (shaft != null) shaft.enabled = false; if (bounce != null) bounce.enabled = false;
            threat = false; jolt = 0f; if (leak != null) leak.gameObject.SetActive(false);
            for (int i = 0; i < pieces.Length; i++) { pieces[i].gameObject.SetActive(true); pieces[i].isKinematic = true; pieces[i].detectCollisions = false; pieces[i].transform.SetPositionAndRotation(home[i], turn[i]); }
            for (int i = 0; i < heap.Length; i++) heap[i].localPosition = Above(i); foreach (var r in looks) r.enabled = false;
            foreach (var p in new[] { grit, spill, plume, wave, chips, motes, sparks }) if (p != null) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        private Vector3 Above(int i) => new Vector3(rest[i].x * 0.75f, roof + 1.7f, Mathf.Lerp(rest[i].z, 1.3f, 0.6f));
        /// <summary>O entulho entra em cena acima do forro fechado, onde ninguém vê.</summary>
        private void Arm() { foreach (var r in looks) r.enabled = true; }

        /// <summary>A porta apanha do outro lado: luz vermelha por baixo e pelas frestas, mais forte a cada pancada.</summary>
        public void Threaten(bool hit) { if (!threat) Arm(); threat = true; if (leak != null) leak.gameObject.SetActive(true); if (bounce != null) bounce.enabled = true; if (hit) { jolt = 1f; Shake = Mathf.Max(Shake, 0.32f); } }
        private void Update()
        {
            if (!threat) return; jolt = Mathf.MoveTowards(jolt, 0f, Time.deltaTime * 2.6f); if (leak != null) leak.intensity = leakPower * (0.45f + 0.35f * Mathf.PerlinNoise(Time.time * 7f, 3f) + 1.3f * jolt); if (bounce != null && shaft != null && !shaft.enabled) bounce.intensity = bouncePower * (0.16f + 0.25f * jolt); if (Shake > 0f && !Fallen) Shake = Mathf.MoveTowards(Shake, 0f, Time.deltaTime * 0.8f);
        }

        public void Begin() { if (!Fallen) StartCoroutine(Fall()); }

        private IEnumerator Fall()
        {
            Fallen = true; Arm(); if (grit != null) grit.Play(); Say(crack, 0.9f, 0.72f); Shake = 0.25f; StartCoroutine(Settle());
            for (float t = 0f; t < 0.55f; t += Time.deltaTime) { Shake = 0.20f + 0.15f * t; yield return null; }
            if (hole != null) hole.SetActive(true); foreach (var o in lamp) if (o != null) o.SetActive(false); if (sparks != null) sparks.Play(); if (spill != null) spill.Play(); threat = false; if (leak != null) leak.gameObject.SetActive(false); if (shaft != null) shaft.enabled = true; if (bounce != null) bounce.enabled = true; StartCoroutine(Dying());
            if (chips != null) chips.Play(); StartCoroutine(Drop()); StartCoroutine(Bury()); yield return new WaitForSeconds(0.80f);
            Say(crash, 1f, 0.86f); Say(debris, 1f, 0.9f); Shake = 1f; if (plume != null) plume.Play(); if (wave != null) wave.Play(); yield return new WaitForSeconds(0.34f); Shake = 0.95f; if (wave != null) wave.Emit(14); yield return new WaitForSeconds(0.5f); Say(debris, 0.9f, 0.7f); Shake = Mathf.Max(Shake, 0.5f); if (motes != null) motes.Play();
        }
        private IEnumerator Drop()
        {
            float t = 0f, end = 0f; int left = pieces.Length; var out_ = new bool[pieces.Length]; foreach (var d in delays) end = Mathf.Max(end, d);
            while (t < end + 3.6f) { if (left > 0) for (int i = 0; i < pieces.Length; i++) { if (out_[i] || t < delays[i]) continue; out_[i] = true; left--; var b = pieces[i]; b.isKinematic = false; b.maxDepenetrationVelocity = 1.5f; b.linearVelocity = Vector3.down * Random.Range(2.2f, 3.2f) + transform.forward * Random.Range(-0.3f, 0.5f) + transform.right * Random.Range(-0.35f, 0.35f); b.angularVelocity = Random.insideUnitSphere * (b.mass > 60f ? 1.6f : 5f); } foreach (var b in pieces) if (!b.detectCollisions && !b.isKinematic && transform.InverseTransformPoint(b.position).y < roof - 0.12f) b.detectCollisions = true; t += Time.deltaTime; yield return null; }
            if (chips != null) chips.Pause(true);   // antes da barreira: ligada em cima deles, ela os cuspia para baixo do piso
            foreach (var b in pieces) { b.isKinematic = true; if (b.mass < 20f || transform.InverseTransformPoint(b.position).z > 2.1f) foreach (var c in b.GetComponentsInChildren<Collider>()) c.enabled = false; } if (block != null) block.enabled = true;
        }
        /// <summary>O monte: cada peça despenca pelo rombo e bate exatamente no lugar dela, de baixo para cima, até soterrar a porta.</summary>
        private IEnumerator Bury()
        {
            const float V = 3f, G = 9.81f; int n = heap.Length; var fall = new float[n]; var from = new Vector3[n]; var axis = new Vector3[n]; var spin = new float[n]; var hit = new bool[n]; float last = 0f;
            for (int i = 0; i < n; i++) { from[i] = Above(i); fall[i] = (-V + Mathf.Sqrt(V * V + 2f * G * (from[i].y - rest[i].y))) / G; axis[i] = Random.onUnitSphere; spin[i] = Random.Range(40f, 110f); last = Mathf.Max(last, heapAt[i]); }
            for (float t = 0f; t < last + 0.7f; t += Time.deltaTime)
            {
                for (int i = 0; i < n; i++)
                {
                    float s = t - (heapAt[i] - fall[i]); if (s <= 0f) continue; float k = s / fall[i];
                    if (k < 1f) { Vector3 p = Vector3.Lerp(from[i], rest[i], k); p.y = from[i].y - V * s - 0.5f * G * s * s; heap[i].localPosition = p; heap[i].localRotation = pose[i] * Quaternion.AngleAxis(spin[i] * (1f - k), axis[i]); continue; }
                    if (!hit[i]) { hit[i] = true; Shake = Mathf.Max(Shake, 0.42f); if (plume != null) plume.Emit(new ParticleSystem.EmitParams { position = transform.TransformPoint(rest[i]), applyShapeToPosition = true }, 2); if (i % 5 == 3) Say(debris, 0.6f, 0.62f + 0.05f * (i % 4)); }
                    float u = s - fall[i], e = u < 0.6f ? Mathf.Exp(-8f * u) * Mathf.Cos(24f * u) : 0f; heap[i].localPosition = rest[i] + Vector3.up * (0.03f * Mathf.Abs(e) * (u > 0f ? 1f : 0f)); heap[i].localRotation = pose[i] * Quaternion.AngleAxis(4f * (e - Mathf.Exp(-60f * u) * Mathf.Cos(24f * u)), axis[i]);
                }
                yield return null;
            }
            for (int i = 0; i < n; i++) { heap[i].localPosition = rest[i]; heap[i].localRotation = pose[i]; }
        }
        private IEnumerator Settle() { while (true) { Shake = Mathf.MoveTowards(Shake, 0f, Time.deltaTime * (Shake > 0.5f ? 1.1f : 0.35f)); yield return null; } }
        /// <summary>A luz do andar de cima treme, falha e apaga: sobra o escuro com o pó no ar.</summary>
        private IEnumerator Dying()
        {
            for (float t = 0f; t < 6.4f; t += Time.deltaTime) { float k = Mathf.Clamp01(t / 0.12f) * (t < 3.6f ? 1f : Mathf.Lerp(1f, 0.35f, (t - 3.6f) / 2.8f)) * (0.86f + 0.14f * Mathf.PerlinNoise(t * 9f, 1f)); if (t > 4.2f && Mathf.PerlinNoise(t * 15f, 7f) < 0.42f) k *= 0.08f; if (shaft != null) shaft.intensity = shaftPower * k; if (bounce != null) bounce.intensity = bouncePower * k; yield return null; }
            if (shaft != null) shaft.enabled = false; if (bounce != null) bounce.enabled = false;
        }
        private void Say(AudioClip c, float v, float pitch) { if (c == null || source == null) return; var s = source; if (s.isPlaying && !Mathf.Approximately(s.pitch, pitch)) { var g = new GameObject("Sfx_" + c.name); g.transform.position = source.transform.position; s = g.AddComponent<AudioSource>(); s.spatialBlend = source.spatialBlend; s.minDistance = source.minDistance; s.maxDistance = source.maxDistance; Destroy(g, c.length / pitch + 0.2f); } s.pitch = pitch; s.PlayOneShot(c, v); }
    }
}
