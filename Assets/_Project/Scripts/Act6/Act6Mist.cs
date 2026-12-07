using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>
    /// NEBLINA DO ATO 6 (pedido 2026-12-02: "utilize neblina nesse ato 6"). Duas camadas trabalham juntas:
    ///   1. o fog do RenderSettings (cinza-azulado de luar, não preto): apaga a distância e dá o "branco" no fundo;
    ///   2. ESTE componente: bancos de névoa rasteira de verdade, que a Clear atravessa. Billboards grandes e quase
    ///      transparentes num material de partícula ILUMINADO — os faróis, os postes e a lanterna do celular acendem a
    ///      névoa por onde passam (o cone de luz aparece), e no escuro ela fica só um véu do luar.
    /// A fábrica acompanha a câmera (no carro ou a pé) só no plano XZ; as nuvens já criadas ficam no mundo (simulação em
    /// espaço de mundo), então andar ou dirigir ATRAVESSA a névoa em vez de arrastá-la junto. Emissão por distância repõe a
    /// névoa à frente quando o carro corre.
    /// </summary>
    [RequireComponent(typeof(ParticleSystem))]
    public sealed class Act6Mist : MonoBehaviour
    {
        [Tooltip("Meia largura (m) da caixa onde as nuvens nascem, em volta da câmera.")]
        public float radius = 46f;
        [Tooltip("Altura (m) da camada: as nuvens nascem entre o chão e esta altura.")]
        public float layerHeight = 2.6f;
        [Tooltip("Quanto abaixo da câmera fica o centro da camada (rente ao chão).")]
        public float belowCamera = 0.9f;
        public int count = 230;
        public Vector2 size = new Vector2(7f, 13f);
        public float lifetime = 18f;
        [Range(0f, 1f)] public float peakAlpha = 0.13f;
        public Color tint = new Color(0.40f, 0.43f, 0.49f, 1f);   // albedo baixo: sob os faróis a névoa acende sem estourar
        public Vector3 drift = new Vector3(0.35f, 0f, 0.12f);
        [Tooltip("Multiplicador geral (0 = sem névoa) — o diretor pode engrossar ou afinar num beat.")]
        [Range(0f, 2f)] public float intensity = 1f;

        private ParticleSystem ps;
        private Transform follow;
        private float runtimeMult = 1f;

        private void Awake()
        {
            ps = GetComponent<ParticleSystem>();
            Apply();
        }

        /// <summary>Engrossa ou afina a névoa em tempo de execução sem reiniciar nem apagar as nuvens já visíveis.</summary>
        public void SetRuntimeMultiplier(float mult)
        {
            mult = Mathf.Clamp(mult, 0f, 2.5f);
            if (Mathf.Abs(mult - runtimeMult) < 0.02f) return;
            runtimeMult = mult;
            if (ps == null) ps = GetComponent<ParticleSystem>();
            if (ps == null) return;
            var em = ps.emission;
            float target = count * Mathf.Max(0f, intensity * runtimeMult);
            em.rateOverTime = target / Mathf.Max(0.1f, lifetime);
            em.rateOverDistance = target / Mathf.Max(1f, radius * 2f);
            var col = ps.colorOverLifetime;
            float a = Mathf.Clamp01(peakAlpha * Mathf.Max(0f, intensity * runtimeMult));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a, 0.3f), new GradientAlphaKey(a, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        private void LateUpdate()
        {
            if (follow == null) { var c = Camera.main; if (c != null) follow = c.transform; else return; }
            Vector3 p = follow.position;
            transform.position = new Vector3(p.x, p.y - belowCamera, p.z);
        }

        public void Apply()
        {
            if (ps == null) ps = GetComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.loop = true; main.playOnAwake = true; main.prewarm = true;
            main.duration = lifetime;
            main.startLifetime = new ParticleSystem.MinMaxCurve(lifetime * 0.7f, lifetime * 1.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(size.x, size.y);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.startSpeed = 0f; main.gravityModifier = 0f;
            main.startColor = Color.white;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.maxParticles = Mathf.CeilToInt(count * 2.2f);

            var sh = ps.shape; sh.enabled = true; sh.shapeType = ParticleSystemShapeType.Box;
            sh.scale = new Vector3(radius * 2f, layerHeight, radius * 2f); sh.position = new Vector3(0f, layerHeight * 0.5f - 0.4f, 0f);

            var em = ps.emission; em.enabled = true;
            float target = count * Mathf.Max(0f, intensity);
            em.rateOverTime = target / lifetime;
            // repõe o volume novo que a caixa varre andando/dirigindo (densidade × seção / comprimento)
            em.rateOverDistance = target / (radius * 2f);

            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = drift.x; vel.y = drift.y; vel.z = drift.z;
            var noise = ps.noise; noise.enabled = true; noise.strength = new ParticleSystem.MinMaxCurve(0.15f, 0.35f);
            noise.frequency = 0.08f; noise.scrollSpeed = 0.1f; noise.damping = true; noise.octaveCount = 1; noise.quality = ParticleSystemNoiseQuality.Low;
            var rot = ps.rotationOverLifetime; rot.enabled = true; rot.z = new ParticleSystem.MinMaxCurve(-0.12f, 0.12f);
            var sz = ps.sizeOverLifetime; sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.75f), new Keyframe(1f, 1.1f)));

            var col = ps.colorOverLifetime; col.enabled = true;
            float a = Mathf.Clamp01(peakAlpha * Mathf.Max(0f, intensity));
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(tint, 0f), new GradientColorKey(tint, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(a, 0.3f), new GradientAlphaKey(a, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;

            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard; r.alignment = ParticleSystemRenderSpace.View;
            r.sortMode = ParticleSystemSortMode.Distance;
            r.maxParticleSize = 3f; r.minParticleSize = 0f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off; r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
            if (Application.isPlaying) ps.Play(true);
        }
    }
}
