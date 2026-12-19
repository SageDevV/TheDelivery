using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// RASTRO NA NÉVOA (2026-12-18, branch neblina-volumetrica; pedidos: "ao passar pela névoa, ela deve reagir conforme o
    /// movimento do personagem" e, depois, "não está muito evidente o rastro"). Fica na camada rastejante e mantém um MAPA
    /// visto de cima (<see cref="size"/> m, <see cref="resolution"/>² texels) que acompanha a câmera. A cada quadro
    /// (Hidden/TheDelivery/FogWakeMap, ping-pong):
    ///  - cada <see cref="FogWakeSource"/> é pintada como um segmento (onde estava → onde está): R = abrir, A = anel onde a
    ///    névoa empurrada se amontoa, GB = arrasto do ruído no sentido do passo;
    ///  - o mapa espalha um pouco (o corredor aberto alarga e amolece) e fecha de forma LINEAR em <see cref="life"/> s —
    ///    os shaders o mantêm todo aberto até ~45%, então o rastro fica nítido por uns segundos e depois se fecha devagar.
    /// Globais: _FogWakeMap, _FogWakeMapRect (origem, 1/tamanho, ligado), _FogWakeFloorY. Desligado: _FogWakeMapRect.w = 0.
    /// </summary>
    [DefaultExecutionOrder(500)]
    public class FogWakeField : MonoBehaviour
    {
        private const int SplatMax = 8;   // = SPLAT_MAX no FogWakeMap.shader

        [SerializeField] private Shader mapShader;
        [Tooltip("Lado do mapa (m), centrado na câmera.")]
        [SerializeField] private float size = 28f;
        [SerializeField] private int resolution = 320;
        [Tooltip("Segundos até um rastro recém-aberto se fechar por completo.")]
        [SerializeField] private float life = 10f;
        [Tooltip("Quanto o corredor aberto se espalha por segundo (0..1 por quadro a 60 fps ≈ isto/60).")]
        [SerializeField] private float diffusion = 3f;
        [Tooltip("Segundos de velocidade que o ruído é arrastado no sentido do passo.")]
        [SerializeField] private float drag = 0.45f;
        [Tooltip("Meia-vida (s) do arrasto.")]
        [SerializeField] private float dragLife = 1.6f;
        [Tooltip("Velocidade (m/s) do redemoinho que traz a névoa de volta para o corredor aberto.")]
        [SerializeField] private float swirlSpeed = 0.25f;
        [Tooltip("Escala (1/m) do redemoinho: menor = rodamoinhos maiores.")]
        [SerializeField] private float swirlScale = 0.8f;
        [Tooltip("Quanto a borda do rastro é irregular (0 = tubo liso).")]
        [SerializeField, Range(0f, 0.8f)] private float edgeRoughness = 0.45f;

        private RenderTexture a, b;
        private Material mat;
        private Vector2 origin;
        private bool hasOrigin;

        private static readonly int MapId = Shader.PropertyToID("_FogWakeMap");
        private static readonly int RectId = Shader.PropertyToID("_FogWakeMapRect");
        private static readonly int FloorId = Shader.PropertyToID("_FogWakeFloorY");
        private static readonly int ScrollId = Shader.PropertyToID("_Scroll");
        private static readonly int MapParId = Shader.PropertyToID("_Map");
        private static readonly int FadeId = Shader.PropertyToID("_Fade");
        private static readonly int SegId = Shader.PropertyToID("_SplatSeg");
        private static readonly int ParId = Shader.PropertyToID("_SplatPar");
        private static readonly int CountId = Shader.PropertyToID("_SplatCount");
        private static readonly int SwirlId = Shader.PropertyToID("_Swirl");
        private readonly Vector4[] seg = new Vector4[SplatMax];
        private readonly Vector4[] par = new Vector4[SplatMax];

        /// <summary>Apaga o rastro (teleporte, corte, antes/depois de vídeo).</summary>
        public void Clear()
        {
            Wipe(a); Wipe(b);
            foreach (var s in FogWakeSource.All) s.primed = false;
        }

        private static void Wipe(RenderTexture rt)
        {
            if (rt == null) return;
            var prev = RenderTexture.active;
            RenderTexture.active = rt; GL.Clear(false, true, Color.clear); RenderTexture.active = prev;
        }

        private RenderTexture MakeRT()
        {
            var rt = new RenderTexture(resolution, resolution, 0, RenderTextureFormat.ARGBHalf)
            { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, name = "FogWakeMap" };
            rt.Create(); Wipe(rt);
            return rt;
        }

        private void OnEnable()
        {
            if (mapShader == null) mapShader = Shader.Find("Hidden/TheDelivery/FogWakeMap");
            if (mapShader == null) { Debug.LogWarning("[FogWakeField] shader do mapa ausente"); enabled = false; return; }
            mat = new Material(mapShader) { hideFlags = HideFlags.HideAndDontSave };
            a = MakeRT(); b = MakeRT();
            hasOrigin = false;
            foreach (var s in FogWakeSource.All) s.primed = false;
        }

        private void OnDisable()
        {
            Shader.SetGlobalVector(RectId, Vector4.zero);
            if (a != null) { a.Release(); Destroy(a); a = null; }
            if (b != null) { b.Release(); Destroy(b); b = null; }
            if (mat != null) { Destroy(mat); mat = null; }
        }

        private void LateUpdate()
        {
            if (mat == null) return;
            float dt = Mathf.Max(Time.deltaTime, 1e-4f);
            var cam = Camera.main;
            Vector3 c = cam != null ? cam.transform.position : transform.position;

            // origem presa à grade de texels (sem tremer), seguindo a câmera
            float texel = size / resolution;
            Vector2 want = new Vector2(Mathf.Floor((c.x - size * 0.5f) / texel) * texel, Mathf.Floor((c.z - size * 0.5f) / texel) * texel);
            Vector2 scroll = hasOrigin ? (want - origin) / size : Vector2.zero;
            if (!hasOrigin || scroll.sqrMagnitude > 0.25f) { Wipe(a); scroll = Vector2.zero; }   // primeiro quadro ou salto grande
            origin = want; hasOrigin = true;

            // fontes → segmentos
            int n = 0; float floorY = c.y - 1.6f, bestD = float.MaxValue;   // piso = o da fonte mais perto da câmera (Atos 5-7: o killer longe, noutra altura)
            foreach (var s in FogWakeSource.All)
            {
                if (s == null || !s.isActiveAndEnabled) continue;
                Vector3 p = s.FootPosition;
                if (!s.primed || (p - s.lastPos).sqrMagnitude > 4f)
                {
                    s.lastPos = p; s.velocity = Vector3.zero; s.primed = true;
                }
                Vector3 v = (p - s.lastPos) / dt; v.y = 0f;
                s.velocity = Vector3.Lerp(s.velocity, v, 1f - Mathf.Exp(-10f * dt));
                float dc = (p.x - c.x) * (p.x - c.x) + (p.z - c.z) * (p.z - c.z);
                if (dc < bestD) { floorY = p.y; bestD = dc; }
                if (dc > size * size) { s.lastPos = p; continue; }   // fora do mapa: não gasta segmento
                if (n < SplatMax)
                {
                    float k = Mathf.Clamp01(s.velocity.magnitude / Mathf.Max(s.fullSpeed, 0.1f));
                    seg[n] = new Vector4(s.lastPos.x, s.lastPos.z, p.x, p.z);
                    par[n] = new Vector4(s.radius * (0.8f + 0.35f * k), s.strength * (0.7f + 0.3f * k),
                        s.velocity.x * drag, s.velocity.z * drag);
                    n++;
                }
                s.lastPos = p;
            }

            mat.SetVector(ScrollId, scroll);
            mat.SetVector(MapParId, new Vector4(origin.x, origin.y, size, dt));
            mat.SetVector(FadeId, new Vector4(dt / Mathf.Max(life, 0.1f), Mathf.Pow(0.5f, dt / Mathf.Max(dragLife, 0.05f)),
                Mathf.Clamp01(diffusion * dt), Time.time));
            mat.SetVector(SwirlId, new Vector4(swirlSpeed, swirlScale, edgeRoughness, 0f));
            mat.SetVectorArray(SegId, seg);
            mat.SetVectorArray(ParId, par);
            mat.SetFloat(CountId, n);
            Graphics.Blit(a, b, mat);
            var t = a; a = b; b = t;

            Shader.SetGlobalTexture(MapId, a);
            Shader.SetGlobalVector(RectId, new Vector4(origin.x, origin.y, 1f / size, 1f));
            Shader.SetGlobalFloat(FloorId, floorY);
        }
    }
}
