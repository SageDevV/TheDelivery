using System.Collections.Generic;
using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// As sombras que andam no pesadelo (2026-12-24). Cada <see cref="Walk"/> espera a Clear chegar perto do gatilho e solta
    /// uma vez: um VULTO de corpo inteiro que atravessa o corredor, ou uma SOMBRA SEM DONO andando pela parede. Regra do
    /// jogo: elas sempre vão para o lado ERRADO da bifurcação (a luz continua sendo quem diz a verdade). Desfazem-se em
    /// fumaça quando ela chega perto. Não encostam nela nem na criatura. Montado pelo NightmareShadesSetup.
    /// </summary>
    public sealed class NightmareShades : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Walk
        {
            public string name;
            public Vector3 trigger, from, to;
            public float radius = 2f, delay, speed = 1.2f, height = 1.8f;
            [Tooltip("Só na fuga.")] public bool chaseOnly;
            [Tooltip("Na parede (true) ou vulto de corpo inteiro.")] public bool wall;
            [Tooltip("Normal da parede, apontando para o corredor.")] public Vector3 normal;
            [Tooltip("Anda de cabeça para baixo (o corredor virado).")] public bool upsideDown;
            [Tooltip("Qual silhueta/corpo.")] public int look;
            [Tooltip("Distância da Clear em que se desfaz (0 = nunca).")] public float flee = 3f;
            [Tooltip("Contraluz na parede do fundo, acesa só enquanto o vulto passa.")] public Light back; public float backPower;
            [System.NonSerialized] public int state;   // 0 espera, 1 atraso, 2 andando, 3 acabou
            [System.NonSerialized] public float clock, s, fade, phase;
            [System.NonSerialized] public GameObject body; [System.NonSerialized] public Renderer[] rends; [System.NonSerialized] public Animator anim; [System.NonSerialized] public Transform hips;
            public bool Playing => state == 2;
        }

        [SerializeField] private NightmareDirector director;
        [SerializeField] private Transform player;
        [SerializeField] private Walk[] walks = new Walk[0];
        [Tooltip("Corpos dos vultos (desligados na cena; um por silhueta).")] [SerializeField] private GameObject[] bodies = new GameObject[0];
        [Tooltip("Metros que cada corpo anda por segundo de clipe.")] [SerializeField] private float stride = 1.35f;
        [SerializeField] private Material[] wallMaterials = new Material[0];
        [Tooltip("Segundos de um ciclo da caminhada em cada atlas.")] [SerializeField] private float[] cycle = new float[0];
        [SerializeField] private Mesh cube;
        [Tooltip("As lâmpadas comuns a até tantos metros da linha gatilho→vulto enfraquecem enquanto ele passa (a que guia, nunca): sem isso a névoa acesa apaga o vulto.")] [SerializeField] private float dimRange = 8f;
        [SerializeField] private NightmareMaze maze;
        private readonly Dictionary<Light, (float power, float level)> dimmed = new Dictionary<Light, (float, float)>();

        private const int Frames = 32;
        private static readonly int CellId = Shader.PropertyToID("_Cell"), FadeId = Shader.PropertyToID("_Fade"), FlipId = Shader.PropertyToID("_Flip"), SeedId = Shader.PropertyToID("_Seed");
        private MaterialPropertyBlock mpb;
        private readonly Dictionary<int, Stack<GameObject>> free = new Dictionary<int, Stack<GameObject>>();
        public Walk[] Walks => walks;

        private void Awake() { mpb = new MaterialPropertyBlock(); foreach (var b in bodies) if (b) b.SetActive(false); }

        private void Update()
        {
            if (director == null || player == null) return;
            var beat = director.CurrentBeat; bool chase = beat == NightmareBeat.TheChase, on = chase || beat == NightmareBeat.Corridor || beat == NightmareBeat.TheGrowl;
            if (!on) { foreach (var w in walks) { if (w.state == 1 || w.state == 2) End(w); if (beat == NightmareBeat.Elevator) w.state = 0; } return; }
            foreach (var w in walks)
            {
                if (w.state == 3) continue;
                Vector3 p = player.position;
                if (w.state == 0) { if (w.chaseOnly && !chase || Flat(p - w.trigger) > w.radius) continue; w.state = 1; w.clock = 0f; }
                w.clock += Time.deltaTime;
                if (w.state == 1) { if (w.clock < w.delay) continue; Begin(w); }
                Step(w, p);
            }
        }

        private static float Flat(Vector3 v) { v.y = 0f; return v.magnitude; }

        private void Begin(Walk w)
        {
            w.state = 2; w.s = 0f; w.fade = 0f; w.phase = Random.value;
            if (w.wall)
            {
                w.body = new GameObject("Sombra " + w.name) { layer = gameObject.layer }; w.body.transform.SetParent(transform, false);
                w.body.AddComponent<MeshFilter>().sharedMesh = cube; var r = w.body.AddComponent<MeshRenderer>(); r.sharedMaterial = wallMaterials[w.look % wallMaterials.Length]; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; w.rends = new Renderer[] { r };
            }
            else
            {
                int k = w.look % bodies.Length; if (!free.TryGetValue(k, out var pool)) free[k] = pool = new Stack<GameObject>();
                w.body = pool.Count > 0 ? pool.Pop() : Instantiate(bodies[k], transform); w.body.name = "Vulto " + w.name; w.rends = w.body.GetComponentsInChildren<Renderer>(true); w.anim = w.body.GetComponentInChildren<Animator>(true); w.hips = Hips(w.body.transform);
            }
            Pose(w); w.body.SetActive(true); if (w.anim != null) { w.anim.speed = Cadence(w) ; w.anim.Play(0, 0, w.phase); }
        }

        /// <summary>O passo acompanha a velocidade, mas não passa de 1,9×: daí para cima a sombra só desliza, que é pior.</summary>
        private float Cadence(Walk w) => Mathf.Min(1.9f, w.speed / (stride * w.height / 1.75f));

        private void Step(Walk w, Vector3 p)
        {
            float len = Flat(w.to - w.from); w.s += w.speed * Time.deltaTime; Vector3 at = Vector3.Lerp(w.from, w.to, w.s / Mathf.Max(0.01f, len));
            bool leaving = w.s > len - w.speed * 0.6f || w.flee > 0f && Flat(p - at) < w.flee || w.clock < 0f; if (leaving && w.clock > 0f) w.clock = -10f;   // começou a se desfazer: não volta
            if (w.clock < 0f) w.clock = Mathf.Min(w.clock, -1f);
            w.fade = Mathf.MoveTowards(w.fade, leaving ? 0f : 1f, Time.deltaTime / (leaving ? 0.7f : 0.45f));
            if (leaving && w.fade <= 0f) { End(w); return; }
            if (w.back != null) { w.back.enabled = true; w.back.intensity = w.backPower * w.fade * (Mathf.PerlinNoise(Time.time * 6f, w.phase * 9f) > 0.3f ? 1f : 0.55f); }
            Pose(w);
        }

        private void Pose(Walk w)
        {
            float len = Flat(w.to - w.from), k = Mathf.Clamp01(w.s / Mathf.Max(0.01f, len)); Vector3 at = Vector3.LerpUnclamped(w.from, w.to, w.s / Mathf.Max(0.01f, len)), dir = w.to - w.from; dir.y = 0f; dir.Normalize();
            var t = w.body.transform;
            if (w.wall)
            {
                float h = w.height * 2f / 1.75f, side; // a célula do atlas tem 2,0 m de altura para um corpo de 1,75
                Vector3 up = w.upsideDown ? Vector3.down : Vector3.up; t.rotation = Quaternion.LookRotation(-w.normal, up); side = Vector3.Dot(t.right, dir) > 0f ? 1f : -1f;
                t.position = at + up * (h * 0.5f + 0.01f); t.localScale = new Vector3(h * 0.75f, h, 0.8f);
                int c = Mathf.FloorToInt((w.phase + w.s / w.speed * Cadence(w) / cycle[w.look % cycle.Length]) * Frames) % Frames;
                w.rends[0].GetPropertyBlock(mpb); mpb.SetFloat(CellId, c); mpb.SetFloat(FlipId, side); mpb.SetFloat(FadeId, w.fade); mpb.SetFloat(SeedId, w.phase * 20f); w.rends[0].SetPropertyBlock(mpb);
            }
            else
            {
                t.SetPositionAndRotation(at, Quaternion.LookRotation(dir)); t.localScale = Vector3.one * (w.height / 1.75f);
                foreach (var r in w.rends) { r.GetPropertyBlock(mpb); mpb.SetFloat(FadeId, w.fade); r.SetPropertyBlock(mpb); }
            }
        }

        private static Transform Hips(Transform t) { foreach (var c in t.GetComponentsInChildren<Transform>(true)) if (c.name.EndsWith("Hips")) return c; return null; }

        /// <summary>O clipe traz o avanço no quadril: depois do Animator, o quadril volta para cima do pé do vulto.</summary>
        private void LateUpdate()
        {
            foreach (var w in walks) if (w.state == 2 && w.hips != null) { Vector3 h = w.hips.position, b = w.body.transform.position; w.hips.position = new Vector3(b.x, h.y, b.z); }
            Dim();
        }

        private void Dim()
        {
            if (maze == null) return;
            foreach (var l in maze.Lamps)
            {
                if (l.light == null || l.hint) continue; bool near = false; Vector3 p = l.light.transform.position;
                foreach (var w in walks) if (w.state == 2 && !w.wall && w.clock >= 0f && Line(p, w.trigger, w.body.transform.position) < dimRange) { near = true; break; }
                if (near && !dimmed.ContainsKey(l.light)) dimmed[l.light] = (l.light.intensity, 1f);
                if (!dimmed.TryGetValue(l.light, out var d)) continue;
                d.level = Mathf.MoveTowards(d.level, near ? 0f : 1f, Time.deltaTime / (near ? 0.35f : 1.4f)); float flick = Mathf.PerlinNoise(Time.time * 9f, p.x + p.z) > 0.62f ? 2.2f : 1f;
                if (d.level >= 1f) { l.light.intensity = d.power; dimmed.Remove(l.light); continue; }
                l.light.intensity = d.power * Mathf.Min(1f, Mathf.Lerp(0.09f * flick, 1f, d.level * d.level)); dimmed[l.light] = d;
            }
        }

        private static float Line(Vector3 p, Vector3 a, Vector3 b) { p.y = a.y = b.y = 0f; Vector3 ab = b - a; return (p - a - ab * Mathf.Clamp01(Vector3.Dot(p - a, ab) / Mathf.Max(0.01f, ab.sqrMagnitude))).magnitude; }

        private void End(Walk w)
        {
            w.state = 3; if (w.back != null) w.back.enabled = false; if (w.body == null) return;
            if (w.wall) Destroy(w.body); else { w.body.SetActive(false); free[w.look % bodies.Length].Push(w.body); }
            w.body = null; w.anim = null; w.hips = null;
        }

        private void OnDisable() { foreach (var w in walks) if (w.state == 2) End(w); foreach (var d in dimmed) if (d.Key != null) d.Key.intensity = d.Value.power; dimmed.Clear(); }
    }
}
