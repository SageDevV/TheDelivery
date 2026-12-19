using System.Reflection;
using BKPureNature;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// NÉVOA RASTEJANTE QUE OBEDECE ÀS LÂMPADAS (Prólogo, teste de 18/12/2026, branch neblina-volumetrica).
    /// O Pure Volumetric Fog só ilumina a névoa com sol + uma cor ambiente fixa — ele ignora as calhas. Este componente
    /// mede, a cada quadro, quanta luz das calhas ACESAS chega ao chão perto da câmera (intensidade × queda pela
    /// distância, como a luz pontual do URP) e reescreve a cor ambiente do plugin (campo privado, relido por ele a cada
    /// quadro): perto de uma calha a bruma fica clara; longe dela, ou quando o diretor apaga a calha atrás da Clear,
    /// ela afunda no escuro. Suavizado para não piscar. Montado pelo NightmareVolumetricFogSetup.
    /// Atos 5-7 (ActVolumetricFogSetup): com <see cref="autoCollect"/> as luzes são recolhidas em volta da câmera (inclusive
    /// as criadas em jogo: lanterna, isqueiro, faróis), o cone dos spots conta e a bruma puxa a cor delas.
    /// </summary>
    [RequireComponent(typeof(PureVolumetricFog))]
    public sealed class CreepingFogLightFollow : MonoBehaviour
    {
        [Tooltip("Luzes que iluminam a bruma (as calhas do corredor).")]
        [SerializeField] private Light[] lights = new Light[0];
        [Tooltip("Cor ambiente da bruma no escuro total.")]
        [SerializeField] private Color darkAmbient = new Color(0.05f, 0.055f, 0.07f);
        [Tooltip("Cor ambiente da bruma bem embaixo de uma calha acesa.")]
        [SerializeField] private Color litAmbient = new Color(0.62f, 0.66f, 0.74f);
        [Tooltip("Luz recebida (soma de intensidade × queda) que já conta como 'bem iluminado'.")]
        [SerializeField, Min(0.01f)] private float fullLight = 0.35f;
        [Tooltip("Altura (acima do piso da câmera) onde a luz é medida: o meio da bruma.")]
        [SerializeField] private float sampleHeight = -1.2f;
        [Tooltip("Quão à frente da câmera a luz é medida (a bruma que se vê está adiante).")]
        [SerializeField] private float lookAhead = 4f;
        [SerializeField, Min(0.01f)] private float smoothing = 0.35f;
        [Header("Atos 5-7: luzes recolhidas em volta da câmera")]
        [Tooltip("Recolhe sozinho, a cada meio segundo, as luzes pontuais/spot acesas perto da câmera (postes, lanterna do " +
                 "celular, isqueiro, faróis) no lugar da lista fixa.")]
        [SerializeField] private bool autoCollect;
        [SerializeField, Min(1f)] private float collectRadius = 32f;
        [Tooltip("Luzes com estes pedaços no nome ficam de fora (luzes de preenchimento que não existem no mundo).")]
        [SerializeField] private string[] excludeNames = new string[0];
        [Tooltip("A bruma iluminada puxa a cor das luzes (sódio laranja, néon...) em vez do branco-azulado fixo.")]
        [SerializeField, Range(0f, 1f)] private float lightColorAmount;
        [Tooltip("Peso das luzes na mão da Clear (lanterna, isqueiro): o Pure acende a bruma toda por igual, não só no facho.")]
        [SerializeField, Range(0f, 1f)] private float heldWeight = 0.3f;
        [Header("Vermelho do killer (NightmareKillerRed)")]
        [Tooltip("Cor ambiente da bruma no escuro, já toda vermelha.")]
        [SerializeField] private Color darkAmbientRed = new Color(0.07f, 0.012f, 0.012f);
        [Tooltip("Cor ambiente da bruma sob a calha, já toda vermelha.")]
        [SerializeField] private Color litAmbientRed = new Color(0.72f, 0.16f, 0.13f);
        [Tooltip("Cor da bruma (fogColor do plugin), já toda vermelha.")]
        [SerializeField] private Color fogColorRed = new Color(0.78f, 0.22f, 0.20f);

        /// <summary>0 = cores de sempre; 1 = toda vermelha. Escrito pelo NightmareKillerRed quando o killer aparece.</summary>
        public float Redness { get; set; }

        private static readonly FieldInfo AmbientField =
            typeof(PureVolumetricFog).GetField("ambientColor", BindingFlags.NonPublic | BindingFlags.Instance);
        private PureVolumetricFog _fog;
        private float _level = -1f;
        private static readonly FieldInfo FogColorField =
            typeof(PureVolumetricFog).GetField("fogColor", BindingFlags.NonPublic | BindingFlags.Instance);
        private Color _baseFog;
        private bool _hasBaseFog;
        private float _lastRed = -1f;

        private void Awake()
        {
            _fog = GetComponent<PureVolumetricFog>();
            if (_fog != null && FogColorField != null) { _baseFog = (Color)FogColorField.GetValue(_fog); _hasBaseFog = true; }
        }

        private void LateUpdate()
        {
            var cam = Camera.main;
            if (cam == null || _fog == null || AmbientField == null) return;
            _camT = cam.transform;
            if (autoCollect && Time.time >= _nextCollect) { _nextCollect = Time.time + 0.5f; Collect(cam.transform.position); }
            _tint = Vector3.zero; _tintW = 0f;
            Vector3 fwd = cam.transform.forward; fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 1e-4f ? fwd.normalized : Vector3.zero;

            // a bruma que se vê vai de perto até ~10 m adiante: média da luz em 3 pontos ao longo do olhar
            float received = 0f;
            for (int s = 0; s < 3; s++)
            {
                Vector3 p = cam.transform.position + fwd * (lookAhead * (0.4f + 1.3f * s));
                p.y += sampleHeight;
                received += LightAt(p) / 3f;
            }
            float target = Mathf.Clamp01(received / fullLight);
            _level = _level < 0f ? target : Mathf.Lerp(_level, target, 1f - Mathf.Exp(-Time.deltaTime / smoothing));
            float lit = Mathf.SmoothStep(0f, 1f, _level), red = Mathf.Clamp01(Redness);
            Color litCol = litAmbient;
            if (lightColorAmount > 0f && _tintW > 1e-4f)
            {
                Vector3 t = _tint / _tintW; float m = Mathf.Max(t.x, Mathf.Max(t.y, t.z), 1e-3f); t /= m;   // só o matiz
                Color tc = new Color(litAmbient.r * t.x, litAmbient.g * t.y, litAmbient.b * t.z);
                _litCol = Color.Lerp(_litCol, Color.Lerp(litAmbient, tc, lightColorAmount), 1f - Mathf.Exp(-Time.deltaTime / smoothing));
                litCol = _litCol;
            }
            AmbientField.SetValue(_fog, Color.Lerp(Color.Lerp(darkAmbient, litCol, lit), Color.Lerp(darkAmbientRed, litAmbientRed, lit), red));
            if (_hasBaseFog && Mathf.Abs(red - _lastRed) > 0.002f)
            {
                FogColorField.SetValue(_fog, Color.Lerp(_baseFog, fogColorRed, red));
                _lastRed = red;
            }
        }

        private float LightAt(Vector3 p)
        {
            float received = 0f;
            foreach (var l in lights)
            {
                if (l == null || !l.isActiveAndEnabled || l.intensity <= 0f) continue;
                float d2 = (l.transform.position - p).sqrMagnitude;
                float r2 = l.range * l.range;
                if (d2 >= r2) continue;
                // queda do URP: 1/d² com janela suave até o alcance
                float win = 1f - (d2 / r2) * (d2 / r2);
                float e = l.intensity * win * win / Mathf.Max(d2, 1f);
                if (l.type == LightType.Spot)
                {
                    // só dentro do cone (lanterna, farol, poste com refletor)
                    float cosA = Vector3.Dot(l.transform.forward, (p - l.transform.position) / Mathf.Sqrt(Mathf.Max(d2, 1e-6f)));
                    float cosOut = Mathf.Cos(0.5f * l.spotAngle * Mathf.Deg2Rad), cosIn = Mathf.Cos(0.5f * Mathf.Max(l.innerSpotAngle, 1f) * Mathf.Deg2Rad);
                    e *= Mathf.Clamp01((cosA - cosOut) / Mathf.Max(cosIn - cosOut, 1e-3f));
                }
                if (_camT != null && l.transform.IsChildOf(_camT)) e *= heldWeight;
                received += e;
                if (e > 0f) { var c = l.color.linear; _tint += new Vector3(c.r, c.g, c.b) * e; _tintW += e; }
            }
            return received;
        }

        private float _nextCollect;
        private Transform _camT;
        private Vector3 _tint; private float _tintW;
        private Color _litCol = Color.white;
        private readonly System.Collections.Generic.List<Light> _found = new System.Collections.Generic.List<Light>();

        private void Collect(Vector3 at)
        {
            _found.Clear();
            float r2 = collectRadius * collectRadius;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                if ((l.transform.position - at).sqrMagnitude > r2 + l.range * l.range) continue;
                if (Excluded(l.name)) continue;
                _found.Add(l);
            }
            lights = _found.ToArray();
        }

        private bool Excluded(string n)
        {
            foreach (var x in excludeNames)
                if (!string.IsNullOrEmpty(x) && n.IndexOf(x, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
