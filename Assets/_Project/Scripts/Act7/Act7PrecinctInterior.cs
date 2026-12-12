using System.Collections;
using TheDelivery.AI;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// ATO 7 — INTERIOR DA DELEGACIA (4º DP). Hub de referências do confronto final montado por
    /// <c>Act7PrecinctInteriorBuilder</c>: luzes fluorescentes (apagão), iluminação de emergência,
    /// porta de aço da antessala (amassa com os socos), policial do balcão, revólver no arsenal,
    /// esconderijos e os pontos de spawn/fuga/retorno da criatura no NavMesh.
    /// </summary>
    public sealed class Act7PrecinctInterior : MonoBehaviour
    {
        [Header("Energia")]
        [SerializeField] private Light[] fluorescentLights;
        [SerializeField] private Renderer[] fluorescentTubes;
        [SerializeField] private Light[] emergencyLights;
        [SerializeField] private Renderer[] emergencyLamps;
        [SerializeField] private Color tubeEmission = new Color(2.2f, 2.45f, 2.6f);
        [SerializeField] private Color emergencyEmission = new Color(3.0f, 0.25f, 0.12f);
        [Tooltip("Volume local que neutraliza o azul noturno sob as fluorescentes; no apagão volta a esfriar.")]
        [SerializeField] private UnityEngine.Rendering.Volume interiorVolume;
        [Range(0f, 1f)] [SerializeField] private float blackoutVolumeWeight = 0.2f;

        [Header("Antessala")]
        [SerializeField] private Transform securityDoorHinge;
        [SerializeField] private MeshFilter securityDoorLeaf;
        [SerializeField] private float securityDoorOpenYaw = -100f;
        [SerializeField] private Act7ZoneTrigger interiorEntryTrigger;
        [Tooltip("Porta de aço interativa (começa fechada; o jogador abre; fecha quando o policial pede).")]
        [SerializeField] private Act7SwingDoor securityDoor;
        [Tooltip("Porta dupla de vidro da entrada (o jogador abre para entrar).")]
        [SerializeField] private Act7SwingDoor glassDoor;

        [Header("Policial do balcão")]
        [SerializeField] private Transform copRoot;
        [SerializeField] private Animator copAnimator;
        [SerializeField] private Transform copHeadBone;
        [SerializeField] private Transform counterTalkPoint;

        [Header("Arma")]
        [SerializeField] private Transform gunPickupPoint;
        [SerializeField] private GameObject gunWorldModel;

        [Header("Criatura")]
        [SerializeField] private Transform killerRevealPoint;
        [SerializeField] private Transform[] huntPatrolPoints;
        [SerializeField] private Transform[] retreatPoints;
        [SerializeField] private Transform[] returnPoints;

        [Header("Esconderijos")]
        [SerializeField] private HideSpot[] hideSpots;

        [Header("Jogador")]
        [SerializeField] private Transform lobbySpawnPoint;

        public Act7ZoneTrigger InteriorEntryTrigger => interiorEntryTrigger;
        public Transform LobbySpawnPoint => lobbySpawnPoint;
        public Transform CounterTalkPoint => counterTalkPoint;
        public Transform CopRoot => copRoot;
        public Animator CopAnimator => copAnimator;
        public Transform CopHeadBone => copHeadBone;
        public Transform GunPickupPoint => gunPickupPoint;
        public GameObject GunWorldModel => gunWorldModel;
        public Transform KillerRevealPoint => killerRevealPoint;
        public Transform[] HuntPatrolPoints => huntPatrolPoints;
        public Transform[] RetreatPoints => retreatPoints;
        public Transform[] ReturnPoints => returnPoints;
        public HideSpot[] HideSpots => hideSpots;
        public Transform SecurityDoorHinge => securityDoorHinge;
        public MeshFilter SecurityDoorLeaf => securityDoorLeaf;
        public Act7SwingDoor SecurityDoor => securityDoor;
        public Act7SwingDoor GlassDoor => glassDoor;
        public bool PowerOn { get; private set; } = true;
        /// <summary>Nível atual das fluorescentes (0..1): o room tone e o rádio seguem por aqui.</summary>
        public float MainLevel { get; private set; } = 1f;

        /// <summary>Posição da fluorescente mais perto de <paramref name="p"/> (zumbido da piscada sai dela).</summary>
        public Vector3 NearestLamp(Vector3 p)
        {
            Vector3 best = p + Vector3.up * 2f; float bd = float.MaxValue;
            if (fluorescentLights != null)
                foreach (var l in fluorescentLights)
                    if (l != null) { float d = (l.transform.position - p).sqrMagnitude; if (d < bd) { bd = d; best = l.transform.position; } }
            return best;
        }

        private Coroutine flickerRoutine;

        /// <summary>
        /// Engasgo curto das fluorescentes (soco na porta, trovão): mergulha e volta, sem apagar de vez.
        /// Ignorado sem energia ou durante o apagão/religamento.
        /// </summary>
        public void Flicker(float depth = 0.6f, int blinks = 2)
        {
            if (!PowerOn || powerRoutine != null || !isActiveAndEnabled) return;
            if (flickerRoutine != null) StopCoroutine(flickerRoutine);
            flickerRoutine = StartCoroutine(FlickerRoutine(Mathf.Clamp01(depth), Mathf.Max(1, blinks)));
        }

        private IEnumerator FlickerRoutine(float depth, int blinks)
        {
            for (int i = 0; i < blinks; i++)
            {
                if (!PowerOn || powerRoutine != null) { flickerRoutine = null; yield break; }
                ApplyPower(1f - depth * Random.Range(0.75f, 1f), 0f);
                yield return new WaitForSeconds(Random.Range(0.03f, 0.07f));
                ApplyPower(Random.Range(0.85f, 1f), 0f);
                yield return new WaitForSeconds(Random.Range(0.04f, 0.11f));
            }
            if (PowerOn && powerRoutine == null) ApplyPower(1f, 0f);
            flickerRoutine = null;
        }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private MaterialPropertyBlock mpb;
        private float[] baseIntensities;
        private float[] emergencyBase;
        private Coroutine powerRoutine;

        private void Awake()
        {
            mpb = new MaterialPropertyBlock();
            baseIntensities = new float[fluorescentLights != null ? fluorescentLights.Length : 0];
            for (int i = 0; i < baseIntensities.Length; i++)
                baseIntensities[i] = fluorescentLights[i] != null ? fluorescentLights[i].intensity : 0f;
            emergencyBase = new float[emergencyLights != null ? emergencyLights.Length : 0];
            for (int i = 0; i < emergencyBase.Length; i++)
                emergencyBase[i] = emergencyLights[i] != null ? emergencyLights[i].intensity : 0f;
            ApplyPower(1f, emergency: 0f);
        }

        /// <summary>Liga/desliga a energia. Desligando: as fluorescentes piscam e morrem; a de emergência acende.</summary>
        public void SetPower(bool on, bool instant = false)
        {
            if (powerRoutine != null) StopCoroutine(powerRoutine);
            if (flickerRoutine != null) { StopCoroutine(flickerRoutine); flickerRoutine = null; }
            PowerOn = on;
            if (instant || !isActiveAndEnabled) { ApplyPower(on ? 1f : 0f, on ? 0f : 1f); return; }
            powerRoutine = StartCoroutine(on ? PowerUpRoutine() : BlackoutRoutine());
        }

        public void SetSecurityDoorOpen01(float open01)
        {
            if (securityDoor != null) { securityDoor.SetImmediate(open01); return; }
            if (securityDoorHinge != null)
                securityDoorHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(0f, securityDoorOpenYaw, Mathf.Clamp01(open01)), 0f);
        }

        private Mesh dentMesh;
        private Vector3[] dentVerts;

        /// <summary>
        /// Um soco do outro lado: empurra os vértices da folha para dentro do saguão (+Z local) em volta de
        /// <paramref name="leafPoint"/> (x 0..1 a partir da dobradiça, y 0..2,1 a partir do piso), com queda suave.
        /// A primeira chamada troca a malha compartilhada por uma cópia (a malha do FBX precisa ser Read/Write).
        /// </summary>
        public void DentSecurityDoor(Vector2 leafPoint, float depth, float radius)
        {
            if (securityDoorLeaf == null) return;
            if (dentMesh == null)
            {
                var src = securityDoorLeaf.sharedMesh;
                if (src == null || !src.isReadable) return;
                dentMesh = Instantiate(src);
                dentMesh.name = src.name + "_Amassada";
                dentMesh.MarkDynamic();
                securityDoorLeaf.sharedMesh = dentMesh;
                dentVerts = dentMesh.vertices;
            }
            float r2 = radius * radius;
            // a folha vem espelhada do Blender (x local 0..-1) e fecha girada 180°: mede a distância da dobradiça por |x|
            // e empurra para o lado do saguão (+Z do mundo), seja qual for o +Z local
            float push = Mathf.Sign(securityDoorLeaf.transform.InverseTransformDirection(Vector3.forward).z);
            for (int i = 0; i < dentVerts.Length; i++)
            {
                Vector3 v = dentVerts[i];
                float hx = Mathf.Abs(v.x);
                float dx = hx - leafPoint.x, dy = v.y - leafPoint.y;
                float d2 = dx * dx + dy * dy;
                if (d2 > r2) continue;
                // borda presa pelo batente: quase não cede junto ao quadro
                float edge = Mathf.Clamp01(Mathf.Min(hx, 1f - hx, v.y, 2.1f - v.y) / 0.12f);
                float fall = 1f - d2 / r2;
                v.z += depth * fall * fall * edge * push;
                dentVerts[i] = v;
            }
            dentMesh.vertices = dentVerts;
            dentMesh.RecalculateNormals();
            dentMesh.RecalculateBounds();
        }

        private IEnumerator BlackoutRoutine()
        {
            // três engasgos da fluorescente e o breu total; 1,2 s depois a emergência vermelha entra fraca
            float[] pattern = { 0.15f, 1f, 0.07f, 0.0f, 0.6f, 0.05f, 0.0f, 0.35f, 0.04f, 0f };
            float[] hold = { 0.06f, 0.08f, 0.05f, 0.12f, 0.05f, 0.04f, 0.22f, 0.04f, 0.03f, 0f };
            for (int i = 0; i < pattern.Length; i++)
            {
                ApplyPower(pattern[i], 0f);
                if (hold[i] > 0f) yield return new WaitForSeconds(hold[i]);
            }
            yield return new WaitForSeconds(1.2f);
            for (float t = 0f; t < 0.6f; t += Time.deltaTime)
            {
                ApplyPower(0f, Mathf.Clamp01(t / 0.6f) * (0.6f + 0.4f * Mathf.PerlinNoise(t * 9f, 0.3f)));
                yield return null;
            }
            ApplyPower(0f, 1f);
            powerRoutine = null;
        }

        private IEnumerator PowerUpRoutine()
        {
            float[] pattern = { 0.4f, 0f, 0.8f, 0.1f, 1f };
            foreach (float p in pattern)
            {
                ApplyPower(p, 1f - p);
                yield return new WaitForSeconds(0.07f);
            }
            ApplyPower(1f, 0f);
            powerRoutine = null;
        }

        private void ApplyPower(float main01, float emergency)
        {
            MainLevel = main01;
            if (fluorescentLights != null)
                for (int i = 0; i < fluorescentLights.Length; i++)
                    if (fluorescentLights[i] != null)
                    {
                        fluorescentLights[i].intensity = baseIntensities[i] * main01;
                        fluorescentLights[i].enabled = main01 > 0.001f;
                    }
            SetEmission(fluorescentTubes, tubeEmission * main01);
            if (interiorVolume != null) interiorVolume.weight = Mathf.Lerp(blackoutVolumeWeight, 1f, main01);
            if (emergencyLights != null)
                for (int i = 0; i < emergencyLights.Length; i++)
                    if (emergencyLights[i] != null)
                    {
                        emergencyLights[i].intensity = emergencyBase[i] * emergency;
                        emergencyLights[i].enabled = emergency > 0.001f;
                    }
            SetEmission(emergencyLamps, emergencyEmission * emergency);
        }

        private void SetEmission(Renderer[] rs, Color c)
        {
            if (rs == null) return;
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var r in rs)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetColor(EmissionId, c);
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
