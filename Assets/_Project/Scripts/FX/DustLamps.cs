using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>Diz ao DustPuff.shader quais lâmpadas acendem a poeira: as luzes de verdade da cena, com a cor e a força do momento.</summary>
    public sealed class DustLamps : MonoBehaviour
    {
        [SerializeField] private Light[] lamps = new Light[0];
        [Tooltip("Quanto da luz vira brilho na poeira.")] [SerializeField] private float scale = 1f;
        private ParticleSystemRenderer[] dust; private MaterialPropertyBlock mpb; private readonly Vector4[] p = new Vector4[8], c = new Vector4[8];
        private static readonly int P = Shader.PropertyToID("_LampP"), C = Shader.PropertyToID("_LampC"), N = Shader.PropertyToID("_LampN");
        private void Awake() { dust = GetComponentsInChildren<ParticleSystemRenderer>(true); mpb = new MaterialPropertyBlock(); }
        private void OnEnable() => OverFog.Add();
        private void OnDisable() => OverFog.Remove();
        private void LateUpdate()
        {
            int n = 0; foreach (var l in lamps) { if (n == 8) break; if (l == null || !l.isActiveAndEnabled || l.intensity < 0.001f) continue; Vector3 w = l.transform.position; p[n] = new Vector4(w.x, w.y, w.z, 1f / (l.range * l.range)); Color k = l.color.linear * (l.intensity * scale * (l.type == LightType.Spot ? 0.45f : 1f)); c[n] = new Vector4(k.r, k.g, k.b, 0f); n++; }
            mpb.SetVectorArray(P, p); mpb.SetVectorArray(C, c); mpb.SetFloat(N, n); foreach (var d in dust) d.SetPropertyBlock(mpb);
        }
    }
}
