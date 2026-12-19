using System.Collections.Generic;
using System.Reflection;
using BKPureNature;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.FX
{
    /// <summary>
    /// A NÉVOA DO PRÓLOGO NOS ATOS 5, 6 E 7, mais leve (pedido de 18/12/2026, branch neblina-volumetrica). Fica na raiz
    /// "ActVolumetricFog" de cada cena, montada pelo ActVolumetricFogSetup, junto com o Volume (URP Volumetric Fog), a
    /// rastejante (Pure) e o rastro (FogWakeField). Faz três coisas em jogo:
    /// <list type="bullet">
    /// <item><b>Luzes:</b> a névoa iluminada só acende luzes com <see cref="VolumetricAdditionalLight"/>. Aqui elas são
    /// postas sozinhas, a cada meio segundo, em toda luz pontual/spot do mundo, inclusive as criadas em jogo (lanterna do
    /// celular, isqueiro, faróis, clarão do tiro). Ficam de fora as luzes de preenchimento (<see cref="excludeNames"/>).
    /// O espalhamento é compensado pela intensidade (um farol de 820 não estoura; uma arandela de 5 ainda aparece).</item>
    /// <item><b>Altura:</b> a faixa da névoa iluminada acompanha o chão da câmera (morros do Ato 6, torre), em vez de uma
    /// altura fixa do mundo.</item>
    /// <item><b>Densidade:</b> acompanha a névoa de distância da cena. Quando o diretor engrossa a névoa (tempestade na
    /// vila do Ato 6) ou afina (mirante), as duas camadas engrossam ou afinam junto.</item>
    /// </list>
    /// </summary>
    [DefaultExecutionOrder(450)]
    public sealed class ActFogRuntime : MonoBehaviour
    {
        [SerializeField] private Volume volume;
        [SerializeField] private PureVolumetricFog creep;

        [Header("Densidade acompanha a névoa de distância")]
        [Tooltip("Densidade da névoa de distância (RenderSettings) quando o setup rodou.")]
        [SerializeField] private float authoredSceneFog = 0.01f;
        [SerializeField] private Vector2 densityScaleRange = new Vector2(0.3f, 2f);

        [Header("Faixa de altura da névoa iluminada (relativa ao chão da câmera)")]
        [SerializeField] private bool followCameraHeight = true;
        [SerializeField] private float eyeHeight = 1.6f;
        [SerializeField] private float belowFloor = 2f;
        [SerializeField] private float aboveFloor = 12f;

        [Header("Luzes")]
        [SerializeField] private float pointScattering = 1f;
        [SerializeField] private float spotScattering = 1f;
        [SerializeField] private float anisotropy = 0.3f;
        [SerializeField] private float lightRadius = 0.3f;
        [Tooltip("Intensidade de referência: acima dela o espalhamento cai (raiz), abaixo sobe um pouco.")]
        [SerializeField] private float referenceIntensity = 10f;
        [SerializeField] private float maxLightRange = 90f;
        [Tooltip("Luzes que a Clear leva na mão (lanterna do celular, isqueiro): presas na câmera, acenderiam um clarão colado na lente.")]
        [SerializeField] private float heldScattering = 0.12f;
        [SerializeField] private float heldAnisotropy = 0.2f;
        [Tooltip("Até quantos metros da luz na mão a névoa ainda não acende (o plugin trava em 1 m; aqui vai direto no campo).")]
        [SerializeField] private float heldRadius = 2.5f;
        [SerializeField] private string[] excludeNames = new string[0];

        private VolumetricFogVolumeComponent _fog;
        private float _baseDensity, _baseCreep, _floor = float.NaN;
        private static readonly FieldInfo CreepDensity = typeof(PureVolumetricFog).GetField("density", BindingFlags.NonPublic | BindingFlags.Instance);
        private float _nextScan;
        private readonly Dictionary<Light, (VolumetricAdditionalLight val, float peak, bool held)> _managed = new Dictionary<Light, (VolumetricAdditionalLight, float, bool)>();
        private static readonly FieldInfo RadiusField = typeof(VolumetricAdditionalLight).GetField("radius", BindingFlags.NonPublic | BindingFlags.Instance);

        private void Start()
        {
            if (volume != null && volume.profile != null && volume.profile.TryGet(out _fog)) _baseDensity = _fog.density.value;   // .profile = cópia só desta sessão
            if (creep != null && CreepDensity != null) _baseCreep = (float)CreepDensity.GetValue(creep);
        }

        private void LateUpdate()
        {
            float ratio = authoredSceneFog > 1e-5f && RenderSettings.fog ? RenderSettings.fogDensity / authoredSceneFog : 1f;
            ratio = Mathf.Clamp(ratio, densityScaleRange.x, densityScaleRange.y);
            if (_fog != null) _fog.density.value = _baseDensity * ratio;
            if (creep != null && CreepDensity != null) CreepDensity.SetValue(creep, _baseCreep * ratio);

            var cam = Camera.main;
            if (followCameraHeight && _fog != null && cam != null)
            {
                float want = cam.transform.position.y - eyeHeight;
                _floor = float.IsNaN(_floor) || Mathf.Abs(want - _floor) > 25f ? want : Mathf.Lerp(_floor, want, 1f - Mathf.Exp(-Time.deltaTime * 1.5f));
                _fog.baseHeight.value = _floor - belowFloor;
                _fog.maximumHeight.value = _floor + aboveFloor;
            }

            if (Time.time >= _nextScan) { _nextScan = Time.time + 0.5f; Scan(); }
        }

        private void Scan()
        {
            var cam = Camera.main;
            foreach (var l in FindObjectsByType<Light>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (l.type != LightType.Point && l.type != LightType.Spot) continue;
                bool held = cam != null && l.transform.IsChildOf(cam.transform);
                if (!_managed.TryGetValue(l, out var m))
                {
                    if (l.range > maxLightRange || Excluded(l.name)) continue;
                    var val = l.GetComponent<VolumetricAdditionalLight>();
                    if (val == null) val = l.gameObject.AddComponent<VolumetricAdditionalLight>();
                    m = (val, -1f, !held);
                }
                if (m.val == null) { _managed.Remove(l); continue; }
                float peak = Mathf.Max(m.peak, l.intensity);
                if (peak != m.peak || held != m.held)
                {
                    if (held)
                    {
                        // na mão: sem compensação por intensidade, quase nada colado na lente, o facho aparece adiante
                        m.val.Scattering = heldScattering;
                        m.val.Anisotropy = heldAnisotropy;
                        if (RadiusField != null) RadiusField.SetValue(m.val, heldRadius); else m.val.Radius = 1f;
                    }
                    else
                    {
                        float k = peak > 1e-3f ? Mathf.Clamp(Mathf.Sqrt(referenceIntensity / peak), 0.12f, 1.2f) : 1.2f;
                        m.val.Scattering = (l.type == LightType.Spot ? spotScattering : pointScattering) * k;
                        m.val.Anisotropy = anisotropy;
                        m.val.Radius = lightRadius;
                    }
                }
                _managed[l] = (m.val, peak, held);
            }
        }

        private bool Excluded(string n)
        {
            foreach (var x in excludeNames)
                if (!string.IsNullOrEmpty(x) && n.IndexOf(x, System.StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }
    }
}
