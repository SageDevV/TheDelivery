using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.FX
{
    /// <summary>
    /// A QUEDA DO ELEVADOR, na imagem (2026-12-23). O <see cref="NightmareElevator"/> diz a que ponto a queda está
    /// (<see cref="Fall"/>) e este componente a mostra:
    /// <list type="bullet">
    /// <item>fachos de luz dos andares varrendo a cabine pelas janelas da porta (na descida também, devagar);</item>
    /// <item>riscos de poeira subindo, puxados pelo ar que entra pelas frestas do piso, e cacos e parafusos sem peso;</item>
    /// <item>luz de emergência, clarão laranja das faíscas, alçapão do teto batendo;</item>
    /// <item>lente: borrão de movimento, aberração, distorção e vinheta, por um Volume próprio que também faz o
    /// atordoamento depois da batida (<see cref="Daze"/>).</item>
    /// </list>
    /// </summary>
    public sealed class NightmareElevatorFallFx : MonoBehaviour
    {
        [SerializeField] private Light emergency;
        [SerializeField] private Renderer emergencyLens;
        [SerializeField] private Light sparkGlow;
        [SerializeField] private Transform hatch;
        [SerializeField] private GameObject cable;
        [SerializeField] private ParticleSystem streaks;
        [SerializeField] private ParticleSystem floaters;
        [SerializeField] private ParticleSystem shards;
        [SerializeField] private MeshFilter beams;
        [SerializeField] private ParticleSystem blast;        // poeira expulsa pelo golpe

        /// <summary>0 = descida normal, 1 = no fim da queda.</summary>
        public float Fall { get; set; }
        /// <summary>1 logo depois da batida, some até ela ficar de pé.</summary>
        public float Daze { get; set; }
        public bool Emergency { get; set; }

        private static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");
        private const float WindowX0 = 0.215f, WindowX1 = 0.325f, WindowY0 = 0.95f, WindowY1 = 1.85f, WindowZ = -0.20f;
        private const int XSlices = 4, YSlices = 7;

        private Volume volume;
        private ChromaticAberration aberration; private LensDistortion lens; private MotionBlur blur; private Vignette vignette; private ColorAdjustments color;
        private Mesh beamMesh; private Vector3[] verts; private Color[] cols;
        private MaterialPropertyBlock block; private Color lensEmission; private float emergencyIntensity, emergencyLevel, glow, glowIntensity, flash;
        private Quaternion hatchHome; private bool floated, ready;

        private void Awake() => Prepare();

        public void Prepare()
        {
            if (ready) return;
            ready = true;
            block = new MaterialPropertyBlock();
            hatchHome = hatch.localRotation;
            // a peça tem dois materiais: a caixa preta e a lente, que é a que brilha
            foreach (var m in emergencyLens.sharedMaterials) if (m.IsKeywordEnabled("_EMISSION")) lensEmission = m.GetColor(EmissionId);
            emergencyIntensity = emergency.intensity; glowIntensity = sparkGlow.intensity;

            var go = new GameObject("FallVolume"); go.transform.SetParent(transform, false);
            volume = go.AddComponent<Volume>(); volume.isGlobal = true; volume.priority = 60f; volume.weight = 0f;
            var p = volume.profile;
            aberration = p.Add<ChromaticAberration>(); aberration.intensity.Override(0f);
            lens = p.Add<LensDistortion>(); lens.intensity.Override(0f); lens.scale.Override(1f);
            blur = p.Add<MotionBlur>(); blur.intensity.Override(0f); blur.clamp.Override(0.08f);
            vignette = p.Add<Vignette>(); vignette.intensity.Override(0f); vignette.smoothness.Override(0.55f);
            color = p.Add<ColorAdjustments>(); color.postExposure.Override(0f); color.saturation.Override(0f);
            BuildBeams();
        }

        private void OnDestroy()
        {
            if (beamMesh != null) Destroy(beamMesh);
        }

        // --- chamadas da peça ----------------------------------------------

        public void Riding()
        {
            Prepare();
            Fall = Daze = flash = glow = 0f; Emergency = false; emergencyLevel = 0f; floated = false;
            hatchFall = -1f; hatch.localRotation = hatchHome; cable.SetActive(false); beams.gameObject.SetActive(true);
        }

        public void Wrecked()
        {
            Prepare();
            Fall = 0f; flash = 0f; hatchFall = -1f;
            hatch.localRotation = hatchHome * Quaternion.Euler(83f, 0f, 3f); cable.SetActive(true); beams.gameObject.SetActive(false);
            foreach (var p in new[] { streaks, floaters, shards }) p.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            color.postExposure.value = 0f;
        }

        public void Glow(int sparks) => glow = Mathf.Max(glow, Mathf.Clamp01(sparks / 30f));

        /// <summary>O instante da batida: clarão, e tudo o que boiava despenca.</summary>
        public void Impact()
        {
            hatchFall = 0f; cable.SetActive(true); blast.Play();
            streaks.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Fall = 0f; flash = 1f; Daze = 1f; glow = 1f;
            var m = floaters.main; m.gravityModifier = 3f;
            shards.Emit(130);
        }

        public void Bounce() { flash = 0.35f; glow = 1f; shards.Emit(50); }
        private float hatchFall = -1f;

        // --- quadro a quadro -----------------------------------------------

        /// <param name="lightAt">Posição local da luz do andar que passa.</param>
        /// <param name="level">0..1: quanto dela entra pelas janelas agora.</param>
        public void Tick(Vector3 lightAt, float level, bool riding)
        {
            float dt = Time.deltaTime, f = Mathf.Clamp01(Fall);

            emergencyLevel = Mathf.MoveTowards(emergencyLevel, Emergency ? 1f : 0f, dt * 4f);
            float pulse = emergencyLevel * (riding ? 0.72f + 0.28f * Mathf.Sin(Time.time * 7f) : 0.34f + 0.10f * Mathf.PerlinNoise(Time.time * 3f, 0.2f));
            emergency.intensity = emergencyIntensity * pulse; emergency.enabled = pulse > 0.002f;
            block.SetColor(EmissionId, lensEmission * Mathf.Max(pulse, 0.01f)); emergencyLens.SetPropertyBlock(block);

            glow = Mathf.MoveTowards(glow, 0f, dt * 5f);
            sparkGlow.intensity = glowIntensity * glow * Random.Range(0.55f, 1f); sparkGlow.enabled = glow > 0.01f;

            var em = streaks.emission; em.rateOverTime = 240f * f;
            var sm = streaks.main; sm.startSpeed = new ParticleSystem.MinMaxCurve(4f + 8f * f, 7f + 13f * f);
            if (riding && f > 0.01f && !streaks.isPlaying) streaks.Play();
            if (riding && f > 0.12f && !floated) { floated = true; var m = floaters.main; m.gravityModifier = -0.02f; floaters.Emit(46); }

            if (hatchFall >= 0f)
            {   // arrancado da moldura, cai e balança na dobradiça
                hatchFall += dt; float a = Mathf.Min(1f, hatchFall / 0.20f);
                hatch.localRotation = hatchHome * Quaternion.Euler(83f * a * a + 26f * a * Mathf.Exp(-hatchFall * 2f) * Mathf.Sin(hatchFall * 9f), 0f, 3f * a);
            }
            if (riding && f > 0f)
            {
                // o alçapão bate na moldura, cada vez mais aberto
                float open = Mathf.Abs(Mathf.Sin(Time.time * 17f)) * Mathf.PerlinNoise(Time.time * 5f, 7f) * 26f * f;
                hatch.localRotation = hatchHome * Quaternion.Euler(open, 0f, 0f);
            }

            Daze = Mathf.MoveTowards(Daze, 0f, dt / 9f);
            flash = Mathf.MoveTowards(flash, 0f, dt * 7f);
            float d = Daze * Daze, tremble = 0.85f + 0.3f * Mathf.PerlinNoise(Time.time * 11f, 3f);
            volume.weight = f > 0f || d > 0.001f || flash > 0f ? 1f : 0f;
            aberration.intensity.value = Mathf.Clamp01(0.42f * f * tremble + 0.6f * d);
            lens.intensity.value = -0.30f * f * tremble + 0.16f * d * Mathf.Sin(Time.time * 1.7f);
            lens.scale.value = 1f + 0.06f * f;
            blur.intensity.value = 0.75f * f + 0.5f * d;
            vignette.intensity.value = Mathf.Max(0.42f * f, 0.45f * d);
            color.postExposure.value = 3.2f * flash;
            color.saturation.value = -45f * d;

            if (riding) UpdateBeams(lightAt, level, f);
        }

        // --- fachos --------------------------------------------------------

        // lâminas finas que saem do vidro no sentido da luz: 4 em pé e 7 deitadas por janela
        private void BuildBeams()
        {
            int quads = 2 * (XSlices + YSlices);
            verts = new Vector3[quads * 4]; cols = new Color[quads * 4];
            var tris = new int[quads * 6]; var uv = new Vector2[quads * 4];
            for (int i = 0; i < quads; i++)
            {
                int v = i * 4, t = i * 6;
                tris[t] = v; tris[t + 1] = v + 1; tris[t + 2] = v + 2; tris[t + 3] = v; tris[t + 4] = v + 2; tris[t + 5] = v + 3;
                uv[v] = uv[v + 1] = uv[v + 2] = uv[v + 3] = new Vector2(0.5f, 0.5f);
            }
            beamMesh = new Mesh { name = "ElevatorBeams" }; beamMesh.MarkDynamic();
            beamMesh.vertices = verts; beamMesh.uv = uv; beamMesh.triangles = tris;
            beamMesh.bounds = new Bounds(new Vector3(0f, 1.2f, -1.1f), new Vector3(3f, 4f, 3f));
            beams.sharedMesh = beamMesh;
        }

        private void UpdateBeams(Vector3 lightAt, float level, float f)
        {
            float alpha = level * Mathf.Lerp(0.026f, 0.050f, f);
            Color near = new Color(1f, 1f, 1f, alpha), far = new Color(1f, 1f, 1f, 0f);
            int v = 0;
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 0; i < XSlices; i++)
                {
                    float x = side * Mathf.Lerp(WindowX0, WindowX1, (i + 0.5f) / XSlices);
                    Quad(new Vector3(x, WindowY0, WindowZ), new Vector3(x, WindowY1, WindowZ));
                }
                for (int i = 0; i < YSlices; i++)
                {
                    float y = Mathf.Lerp(WindowY0, WindowY1, (i + 0.5f) / YSlices);
                    Quad(new Vector3(side * WindowX0, y, WindowZ), new Vector3(side * WindowX1, y, WindowZ));
                }
            }
            beamMesh.vertices = verts; beamMesh.colors = cols;

            void Quad(Vector3 a, Vector3 b)
            {
                verts[v] = a; verts[v + 1] = b; verts[v + 2] = Far(b); verts[v + 3] = Far(a);
                cols[v] = cols[v + 1] = near; cols[v + 2] = cols[v + 3] = far;
                v += 4;
            }
            Vector3 Far(Vector3 p)
            {
                Vector3 dir = (p - lightAt).normalized;
                return p + dir * 1.35f;
            }
        }
    }
}
