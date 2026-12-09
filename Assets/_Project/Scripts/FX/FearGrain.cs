using TheDelivery.Core;
using TheDelivery.Player;
using UnityEngine;
using UnityEngine.UI;

namespace TheDelivery.FX
{
    /// <summary>
    /// GRANULADO DO MEDO (2026-11-30, Atos 4 e 5): um grão grosso de película/VHS por cima da tela que cresce com o
    /// batimento do <see cref="ProximityHeartbeat"/> (quanto mais perto o killer, mais forte) e dá um "soco" a cada batida.
    /// Longe de qualquer ameaça, some. Fica no Player.prefab (ao lado do ProximityHeartbeat); só age nos atos listados em
    /// <see cref="IsGrainAct"/>. Desenha num Canvas overlay de ordem baixa — pensamentos e HUD ficam por cima, legíveis.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FearGrain : MonoBehaviour
    {
        [Tooltip("Shader TheDelivery/UI/FearGrain (referenciado aqui para entrar no build).")]
        [SerializeField] private Shader shader;
        [Tooltip("Força do grão com o killer colado (0..1; 1 = o ruído substitui metade do contraste).")]
        [Range(0f, 1f)] [SerializeField] private float maxStrength = 0.55f;
        [Tooltip("Força mínima assim que o batimento começa (killer no limite de ~12 m).")]
        [Range(0f, 1f)] [SerializeField] private float minStrength = 0.12f;
        [Tooltip("Soco extra a cada batida do coração (somado e decaindo em ~0,25 s).")]
        [Range(0f, 1f)] [SerializeField] private float beatKick = 0.18f;
        [Tooltip("Tamanho do grão em pixels de tela (maior = mais grosso, mais 'Puppet Combo').")]
        [Range(1f, 4f)] [SerializeField] private float grainPixels = 2f;
        [Tooltip("Troca do padrão de ruído por segundo (cadência de película).")]
        [SerializeField] private float refreshRate = 24f;

        private const int NoiseSize = 256;
        private RawImage image;
        private float level, kick, nextRefresh;

        /// <summary>Atos em que o granulado acompanha o batimento.</summary>
        public static bool IsGrainAct(GameAct act) => act == GameAct.Act4 || act == GameAct.ActEscape || act == GameAct.ActHighway || act == GameAct.ActFinal;

        /// <summary>Editor/testes: força o medo (0..1) ignorando ato e distância; negativo desliga.</summary>
        public static float DebugForce = -1f;

        /// <summary>Força atual aplicada (0..1), para testes e gravações.</summary>
        public float Strength => image != null ? image.color.a : 0f;

        private void Awake()
        {
            if (shader == null) shader = Shader.Find("TheDelivery/UI/FearGrain");
            if (shader == null) { Debug.LogWarning("[FearGrain] Shader TheDelivery/UI/FearGrain não encontrado; sem granulado.", this); enabled = false; return; }

            var canvasGo = new GameObject("FearGrainCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = -50;

            var imgGo = new GameObject("Grain");
            imgGo.transform.SetParent(canvasGo.transform, false);
            image = imgGo.AddComponent<RawImage>();
            image.raycastTarget = false;
            image.material = new Material(shader) { name = "FearGrain (runtime)" };
            image.texture = MakeNoise();
            image.color = new Color(1f, 1f, 1f, 0f);
            var rt = image.rectTransform;
            rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
            image.enabled = false;

            ProximityHeartbeat.Beat += OnBeat;
        }

        private void OnDestroy() => ProximityHeartbeat.Beat -= OnBeat;

        private void OnBeat(float proximity)
        {
            if (Active()) kick = Mathf.Max(kick, beatKick * (0.5f + 0.5f * proximity));
        }

        private static bool Active()
        {
            var gm = GameManager.Instance;
            return gm != null && IsGrainAct(gm.CurrentAct);
        }

        private void Update()
        {
            if (image == null) return;
            float target = 0f;
            if (DebugForce >= 0f)
                target = Mathf.Lerp(minStrength, maxStrength, DebugForce);
            else if (Active() && ProximityHeartbeat.Fear > 0f)
                target = Mathf.Lerp(minStrength, maxStrength, ProximityHeartbeat.Fear);

            // sobe rápido (o medo chega de uma vez), desce devagar (o corpo demora a se acalmar)
            float rate = target > level ? 2.5f : 0.6f;
            level = Mathf.MoveTowards(level, target, rate * Time.unscaledDeltaTime);
            kick = Mathf.MoveTowards(kick, 0f, Time.unscaledDeltaTime / 0.25f * Mathf.Max(beatKick, 0.01f));

            float a = Mathf.Clamp01(level + kick);
            image.enabled = a > 0.002f;
            if (!image.enabled) return;
            image.color = new Color(1f, 1f, 1f, a);

            if (Time.unscaledTime >= nextRefresh && Time.timeScale > 0f)
            {
                nextRefresh = Time.unscaledTime + 1f / Mathf.Max(1f, refreshRate);
                float w = Screen.width / (NoiseSize * grainPixels), h = Screen.height / (NoiseSize * grainPixels);
                image.uvRect = new Rect(Random.value, Random.value, w, h);
            }
        }

        private static Texture2D MakeNoise()
        {
            var tex = new Texture2D(NoiseSize, NoiseSize, TextureFormat.R8, false, true)
            {
                name = "FearGrainNoise", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Repeat
            };
            var px = new byte[NoiseSize * NoiseSize];
            var rng = new System.Random(1977);
            for (int i = 0; i < px.Length; i++)
            {
                // soma de dois uniformes ≈ triangular: grão com mais meios-tons, menos pontos chapados
                int v = (rng.Next(256) + rng.Next(256)) / 2;
                px[i] = (byte)v;
            }
            tex.SetPixelData(px, 0);
            tex.Apply(false, true);
            return tex;
        }
    }
}
