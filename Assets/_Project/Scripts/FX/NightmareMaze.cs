using System.Collections;
using System.Collections.Generic;
using TheDelivery.Narrative;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O labirinto do pesadelo (2026-12-23). O corredor reto virou uma planta com bifurcações, portas e becos; este
    /// componente sabe a planta (<see cref="path"/> = o caminho certo, <see cref="halls"/> = tudo o que é chão) e faz:
    /// <list type="bullet">
    /// <item>A LUZ QUE GUIA: em cada bifurcação a lâmpada do lado certo acende quando ela chega perto. Na fuga ela fica
    /// branca enquanto o resto avermelha.</item>
    /// <item>o escuro que vem atrás dela, medido pelo CAMINHO (e não em linha reta, que atravessaria paredes);</item>
    /// <item>o RASTRO: a criatura anda por onde a Clear andou, em vez de atravessar as paredes;</item>
    /// <item>o que despenca, as portas que a criatura arrebenta e o telefone atrás da porta.</item>
    /// </list>
    /// Montado pelo NightmareMazeSetup.
    /// </summary>
    public sealed class NightmareMaze : MonoBehaviour
    {
        [System.Serializable]
        public sealed class Lamp
        {
            public Light light;
            [Tooltip("Metros desde o elevador, pelo caminho certo.")] public float s;
            [Tooltip("Lâmpada que indica o lado certo de uma bifurcação.")] public bool hint;
            [Tooltip("A que distância da lâmpada (pelo caminho) ela acende.")] public float revealAt = 14f;
            [Tooltip("Segundos de escuro total antes de a luz se decidir.")] public float hesitate;
            [System.NonSerialized] public bool revealed, revealing, dead;
        }

        [SerializeField] private NightmareDirector director;
        [SerializeField] private Transform player;
        [SerializeField] private Transform creature;
        [SerializeField] private Vector3[] path = new Vector3[0];
        [Tooltip("Retângulos de chão em XZ do mundo.")] [SerializeField] private Rect[] halls = new Rect[0];
        [SerializeField] private Lamp[] lamps = new Lamp[0];
        [SerializeField] private NightmareMazeDoor[] doors = new NightmareMazeDoor[0];
        [SerializeField] private NightmareFaller[] fallers = new NightmareFaller[0];
        [Tooltip("Metros de luz que sobram atrás dela na fuga.")] [SerializeField] private float litBehind = 14f;
        [SerializeField] private AudioClip[] lampBuzz = new AudioClip[0];

        [Header("Telefone atrás da porta")]
        [SerializeField] private AudioSource phone;
        [SerializeField] private float phoneFromS;
        [SerializeField] private float phoneStopDistance = 3.2f;
        [Header("Batidas (o telefone que parou; o beco da 1ª bifurcação)")]
        [SerializeField] private AudioSource[] knockers = new AudioSource[0];
        [Tooltip("Arrebentar uma porta ou arremessar um móvel custa este tempo à criatura.")]
        [SerializeField] private float holdTime = 1.4f;
        private float heldUntil;
        /// <summary>Multiplica o passo da criatura.</summary>
        public float CreaturePace => Time.time < heldUntil ? 0.3f : OffPath > 2.4f && mercy > 0f ? 0.2f : 1f;
        [Tooltip("Segundos em que a criatura avança devagar enquanto a Clear está num beco (soma da fuga toda): errar custa caro, mas não é morte certa.")]
        [SerializeField] private float mercy = 9f;
        [Tooltip("Lâmpadas moribundas no fundo dos becos: só acordam com ela por perto.")]
        [SerializeField] private Light[] deadEndLights = new Light[0];
        /// <summary>Metros entre a Clear e o caminho certo.</summary>
        public float OffPath { get; private set; }
        [SerializeField] private float knockDistance = 4.5f;

        private readonly List<Vector3> trail = new List<Vector3>();
        private float[] cumulative;
        private bool phoneRang, phoneDone;
        private bool[] knocked;
        private float darkUntil = -1f, darkFrom, darkTo;

        public Vector3[] Path => path;
        public Lamp[] Lamps => lamps;
        public NightmareMazeDoor[] Doors => doors;
        public float PlayerS { get; private set; }
        public float Length => cumulative == null || cumulative.Length == 0 ? 0f : cumulative[cumulative.Length - 1];

        private void Awake()
        {
            cumulative = new float[path.Length];
            for (int i = 1; i < path.Length; i++) cumulative[i] = cumulative[i - 1] + Flat(path[i] - path[i - 1]).magnitude;
            knocked = new bool[knockers.Length];
            foreach (var l in lamps) if (l.hint && l.light != null) l.light.enabled = false;
        }

        private static Vector3 Flat(Vector3 v) { v.y = 0f; return v; }

        /// <summary>Posição de <paramref name="p"/> ao longo do caminho certo, em metros.</summary>
        public float PathS(Vector3 p)
        {
            return PathS(p, out _);
        }

        private float PathS(Vector3 p, out float off)
        {
            float best = float.MaxValue, s = 0f;
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 a = path[i - 1], ab = Flat(path[i] - a);
                float len = ab.magnitude; if (len < 0.01f) continue;
                float t = Mathf.Clamp01(Vector3.Dot(Flat(p - a), ab) / (len * len));
                float d = Flat(p - (a + ab * t)).sqrMagnitude;
                if (d < best) { best = d; s = cumulative[i - 1] + len * t; }
            }
            off = Mathf.Sqrt(best);
            return s;
        }

        /// <summary>O ponto do caminho a <paramref name="s"/> metros do elevador; as portas que ficam para trás saem do caminho.</summary>
        public void SkipTo(float s, out Vector3 position, out float yaw)
        {
            int i = 1; while (i < path.Length - 1 && cumulative[i] <= s) i++;
            Vector3 a = path[i - 1], dir = Flat(path[i] - a).normalized;
            position = a + dir * (s - cumulative[i - 1]); yaw = Quaternion.LookRotation(dir).eulerAngles.y;
            foreach (var d in doors) if (d != null && PathS(d.transform.position) < s + 1f) d.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (director == null || player == null) return;
            var beat = director.CurrentBeat;
            if (beat != NightmareBeat.Corridor && beat != NightmareBeat.TheGrowl && beat != NightmareBeat.TheChase) return;
            bool chase = beat == NightmareBeat.TheChase;
            PlayerS = PathS(player.position, out float off); OffPath = off;
            if (chase && off > 2.4f) mercy -= Time.deltaTime;
            foreach (var l in deadEndLights) if (l != null) l.enabled = off > 1.8f && Flat(l.transform.position - player.position).sqrMagnitude < 64f && Mathf.PerlinNoise(Time.time * 7f, l.transform.position.z) > 0.36f;

            bool dark = Time.time < darkUntil;
            foreach (var l in lamps)
            {
                if (l.light == null) continue;
                if (l.hint && !l.revealed && !l.revealing && PlayerS > l.s - l.revealAt) StartCoroutine(Reveal(l));
                if (l.revealing) continue;
                bool on = !l.dead && (!l.hint || l.revealed) && (!chase || l.s > PlayerS - litBehind) && !(dark && l.s >= darkFrom && l.s <= darkTo) && (Time.time > blackUntil || !blackDry && Time.time > blackUntil - 0.35f && Mathf.PerlinNoise(Time.time * 17f, 4f) > 0.52f);
                if (l.light.enabled != on) l.light.enabled = on;
            }

            foreach (var f in fallers) if (f != null && !f.Triggered && PlayerS > f.TriggerS && PlayerS < f.TriggerS + 9f && (chase || f.InCalm)) { f.Trigger(); Kill(f.Lamp); }
            foreach (var d in doors) if (d != null) d.Tick(player, !chase);
            Voices();

            if (creature != null && creature.gameObject.activeInHierarchy)
            {
                foreach (var d in doors) if (d != null && d.CreatureAt(creature.position)) heldUntil = Time.time + holdTime;
                foreach (var f in fallers) if (f != null && f.CreatureAt(creature.position)) heldUntil = Time.time + holdTime;
                Record();
            }
        }

        private float blackUntil = -1f;
        /// <summary>A criatura perde o passo por um instante (o susto da reta final não pode custar a fuga).</summary>
        public void HoldCreature(float seconds) => heldUntil = Mathf.Max(heldUntil, Time.time + seconds);
        /// <summary>Apaga todas as lâmpadas por um instante (os sustos); voltam falhando.</summary>
        public void Blackout(float seconds, bool dry = false) { blackUntil = Mathf.Max(blackUntil, Time.time + seconds); blackDry = dry; }
        private bool blackDry;   // seco: apaga e volta de uma vez, sem piscar

        private void Kill(Light light) { if (light == null) return; foreach (var l in lamps) if (l.light == light) l.dead = true; }

        /// <summary>A lâmpada do lado certo pega no tranco: falha duas vezes e firma.</summary>
        private IEnumerator Reveal(Lamp l)
        {
            l.revealing = true;
            l.light.enabled = false;
            if (l.hesitate > 0f)
            {
                darkFrom = l.s - 30f; darkTo = l.s + 25f; darkUntil = Time.time + l.hesitate;
                yield return new WaitForSeconds(l.hesitate);
            }
            if (lampBuzz.Length > 0) AudioSource.PlayClipAtPoint(lampBuzz[Random.Range(0, lampBuzz.Length)], l.light.transform.position, 0.9f);
            foreach (float wait in new[] { 0.06f, 0.13f, 0.05f, 0.09f })
            {
                l.light.enabled = !l.light.enabled;
                yield return new WaitForSeconds(wait);
            }
            l.light.enabled = true; l.revealed = true; l.revealing = false;
        }

        private void Voices()
        {
            if (phone != null && !phoneDone)
            {
                if (!phoneRang && PlayerS > phoneFromS) { phoneRang = true; phone.loop = true; phone.Play(); }
                if (phoneRang && Flat(player.position - phone.transform.position).magnitude < phoneStopDistance) { phoneDone = true; phone.Stop(); if (knockers.Length > 0) StartCoroutine(Knock(0, 1.4f)); }
                else if (phoneRang && PlayerS > phoneFromS + 30f) { phoneDone = true; phone.Stop(); }
            }
            for (int i = phone != null ? 1 : 0; i < knockers.Length; i++)
                if (!knocked[i] && knockers[i] != null && Flat(player.position - knockers[i].transform.position).magnitude < knockDistance) StartCoroutine(Knock(i, 0.5f));
        }

        private IEnumerator Knock(int i, float wait) { knocked[i] = true; yield return new WaitForSeconds(wait); if (knockers[i] != null) knockers[i].Play(); }

        // ------------------------------------------------------------------ o rastro
        private void Record()
        {
            Vector3 p = player.position;
            if (trail.Count == 0) { trail.Add(creature.position); trail.Add(p); return; }
            if (Flat(p - trail[trail.Count - 1]).sqrMagnitude < 0.36f) return;
            // entrou num beco e voltou: a criatura não refaz o beco, corta o laço
            for (int i = 0; i < trail.Count - 5; i++)
                if (Flat(trail[i] - p).sqrMagnitude < 1.2f) { trail.RemoveRange(i + 1, trail.Count - i - 1); break; }
            trail.Add(p);
        }

        /// <summary>Para onde a criatura anda agora: direto nela, se a vê; senão, pelo rastro.</summary>
        public Vector3 CreatureTarget(Vector3 from)
        {
            if (Sees(from, player.position)) { trail.Clear(); return player.position; }
            while (trail.Count > 1 && Flat(trail[0] - from).sqrMagnitude < 0.5f) trail.RemoveAt(0);
            return trail.Count > 0 ? trail[0] : player.position;
        }

        /// <summary>Há corredor livre em linha reta entre os dois pontos?</summary>
        public bool Sees(Vector3 a, Vector3 b)
        {
            float len = Flat(b - a).magnitude; int n = Mathf.Max(1, Mathf.CeilToInt(len / 0.35f));
            for (int i = 0; i <= n; i++) if (!Inside(Vector3.Lerp(a, b, i / (float)n), 0.25f)) return false;
            foreach (var d in doors) if (d != null && d.Blocks(a, b)) return false;
            return true;
        }

        private bool Inside(Vector3 p, float margin)
        {
            foreach (var r in halls) if (p.x > r.xMin + margin && p.x < r.xMax - margin && p.z > r.yMin + margin && p.z < r.yMax - margin) return true;
            return false;
        }

#if UNITY_EDITOR
        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.cyan; for (int i = 1; i < path.Length; i++) Gizmos.DrawLine(path[i - 1] + Vector3.up, path[i] + Vector3.up);
            Gizmos.color = Color.gray; foreach (var r in halls) Gizmos.DrawWireCube(new Vector3(r.center.x, path.Length > 0 ? path[0].y : 0f, r.center.y), new Vector3(r.width, 0.1f, r.height));
        }
#endif
    }
}
