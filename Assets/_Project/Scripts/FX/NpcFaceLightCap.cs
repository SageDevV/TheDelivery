using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.FX
{
    /// <summary>
    /// Limite de luz no rosto (2026-12-20, "rostos ofuscados"). Tem NPC parado colado numa lâmpada: a atendente
    /// fica 67 cm abaixo da luz do balcão, o estudante a 70 cm do brilho do fliperama, o vizinho a 34 cm da luz do
    /// corredor. O rosto estourava (medido com NpcFaceLightAudit) e o ambiente em volta está certo.
    ///
    /// Em vez de mexer na luz, que escureceria o cenário inteiro, o NPC deixa de receber a luz que passa do limite e
    /// recebe uma CÓPIA dela, no mesmo lugar e da mesma cor, mais fraca (camadas de luz da URP, bit 7 = "Rosto NPC").
    /// A cópia acompanha a original a cada quadro (pisca, apaga, muda de cor junto) e a intensidade é recalculada pela
    /// distância de agora: se ele se afasta da lâmpada, a cópia volta a 100% e o NPC sai do limite.
    /// Enquanto ele está no limite, toda luz da cena ganha o bit 7 (só em jogo), para nenhuma outra deixar de iluminá-lo.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class NpcFaceLightCap : MonoBehaviour
    {
        public const int Bit = 7;
        public const uint FaceLayer = 1u << Bit;

        [Tooltip("Máximo que UMA luz pontual/spot pode dar no rosto: intensidade × luminância da cor ÷ distância² (com a queda do alcance e o cone).")]
        [SerializeField] private float cap = 1.2f;

        private static readonly List<NpcFaceLightCap> all = new List<NpcFaceLightCap>();
        private static readonly Dictionary<Light, Light> twins = new Dictionary<Light, Light>();
        private static readonly HashSet<Light> twinSet = new HashSet<Light>();
        private static readonly List<Light> lights = new List<Light>();
        private static float nextScan;
        private static int lastFrame = -1;

        private Transform head;
        private Renderer[] rends;
        private uint[] baseMasks;
        private bool capped, want;

        /// <summary>Desliga o limite (gravação do "antes": Temp/NpcFaceLightOff.flag, via NpcFaceLightBypass no Editor).</summary>
        public static bool Bypass;

        public float Cap { get => cap; set => cap = value; }
        public Vector3 FacePoint => head != null ? head.position + Vector3.up * 0.07f + Fwd * 0.03f : transform.position + Vector3.up * 1.6f;
        private Vector3 Fwd { get { var f = Vector3.ProjectOnPlane(transform.forward, Vector3.up); return f.sqrMagnitude > 1e-4f ? f.normalized : Vector3.forward; } }

        private void OnEnable()
        {
            var anim = GetComponentInChildren<Animator>(true);
            head = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null)
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    var n = t.name.ToLowerInvariant();
                    if (n.EndsWith("head") && !n.Contains("top")) { head = t; break; }
                }
            rends = GetComponentsInChildren<SkinnedMeshRenderer>(true);
            baseMasks = new uint[rends.Length];
            for (int i = 0; i < rends.Length; i++) baseMasks[i] = rends[i].renderingLayerMask;
            all.Add(this);
            nextScan = 0f;
        }

        private void OnDisable()
        {
            all.Remove(this);
            SetCapped(false);
            if (all.Count == 0) ReleaseAll();
        }

        private void LateUpdate() => Sync();

        /// <summary>Recalcula agora (o diagnóstico chama depois de ligar/desligar luzes no mesmo quadro).</summary>
        public static void Sync(bool force = false)
        {
            if (!force && Time.frameCount == lastFrame) return;
            lastFrame = Time.frameCount;
            if (Bypass)
            {
                if (twins.Count > 0) { foreach (var n in all) n.SetCapped(false); ReleaseAll(); }
                return;
            }
            if (Time.unscaledTime >= nextScan || force) Scan();

            foreach (var n in all) n.want = false;
            bool anyCapped = false;
            for (int li = 0; li < lights.Count; li++)
            {
                var src = lights[li];
                if (src == null) continue;
                float worst = 1f;
                if (src.isActiveAndEnabled && src.intensity > 0f)
                    foreach (var n in all)
                    {
                        if (n.head == null || !n.isActiveAndEnabled) continue;
                        float e = Exposure(src, n.FacePoint);
                        if (e > n.cap) { n.want = true; worst = Mathf.Max(worst, e / n.cap); }
                    }
                twins.TryGetValue(src, out var twin);
                if (worst > 1f)
                {
                    anyCapped = true;
                    if (twin == null) twin = MakeTwin(src);
                    Follow(src, twin, src.intensity / worst);
                    SetLayers(src, Layers(src) & ~FaceLayer, true);
                }
                else if (twin != null)
                {
                    SetLayers(src, Layers(src) | FaceLayer, false);
                    twin.enabled = false;
                }
            }
            foreach (var n in all) n.SetCapped(n.want && anyCapped);
        }

        /// <summary>Quanto a luz dá no rosto, na mesma régua do limite.</summary>
        public static float Exposure(Light l, Vector3 p)
        {
            if (l.type != LightType.Point && l.type != LightType.Spot) return 0f;
            Vector3 to = p - l.transform.position;
            float d2 = Mathf.Max(0.01f, to.sqrMagnitude), d = Mathf.Sqrt(d2);
            if (d >= l.range) return 0f;
            float win = 1f - Mathf.Pow(d / l.range, 4f); win *= win;
            float cone = 1f;
            if (l.type == LightType.Spot)
            {
                float cos = Vector3.Dot(l.transform.forward, to / d);
                float outer = Mathf.Cos(l.spotAngle * 0.5f * Mathf.Deg2Rad), inner = Mathf.Cos(l.innerSpotAngle * 0.5f * Mathf.Deg2Rad);
                cone = Mathf.Clamp01((cos - outer) / Mathf.Max(1e-3f, inner - outer));
            }
            Color c = l.color.linear;
            float lum = 0.2126f * c.r + 0.7152f * c.g + 0.0722f * c.b;
            return l.intensity * lum * win * cone / d2;
        }

        /// <summary>Luz pontual/spot que chega ao rosto em <paramref name="p"/>, já com o limite de quem tem (a luz de rosto do diálogo usa).</summary>
        public static float FaceExposure(Vector3 p, Transform npc)
        {
            if (Bypass) return 0f;
            var capComp = npc != null ? npc.GetComponentInParent<NpcFaceLightCap>() : null;
            if (capComp == null && npc != null) capComp = npc.GetComponentInChildren<NpcFaceLightCap>();
            float sum = 0f;
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (!l.isActiveAndEnabled || twinSet.Contains(l) || l.name == "DialogueFaceLight") continue;
                float e = Exposure(l, p);
                sum += capComp != null ? Mathf.Min(e, capComp.cap) : e;
            }
            return sum;
        }

        private void SetCapped(bool on)
        {
            if (on == capped || rends == null) return;
            capped = on;
            for (int i = 0; i < rends.Length; i++)
                if (rends[i] != null) rends[i].renderingLayerMask = on ? FaceLayer : baseMasks[i];
        }

        private static void Scan()
        {
            nextScan = Time.unscaledTime + 1f;
            lights.Clear();
            foreach (var l in Object.FindObjectsByType<Light>())
            {
                if (twinSet.Contains(l)) continue;
                if (l.bakingOutput.isBaked && l.bakingOutput.lightmapBakeType == LightmapBakeType.Baked) continue; // assada: não ilumina o personagem direto
                // toda luz que ilumina o padrão também ilumina quem está no limite (menos as que estão limitadas agora)
                if (!twins.ContainsKey(l) || !twins[l].enabled)
                {
                    uint m = Layers(l);
                    if ((m & 1u) != 0 && (m & FaceLayer) == 0) SetLayers(l, m | FaceLayer, false);
                }
                if (l.type == LightType.Point || l.type == LightType.Spot) lights.Add(l);
            }
        }

        private static Light MakeTwin(Light src)
        {
            var go = new GameObject(src.name + "_RostoNPC");
            go.transform.SetParent(src.transform, false);
            var t = go.AddComponent<Light>();
            t.shadows = LightShadows.None;
            t.GetUniversalAdditionalLightData().renderingLayers = FaceLayer;
            twins[src] = t;
            twinSet.Add(t);
            return t;
        }

        private static void Follow(Light src, Light t, float intensity)
        {
            t.enabled = true;
            t.type = src.type;
            t.color = src.color;
            t.colorTemperature = src.colorTemperature;
            t.useColorTemperature = src.useColorTemperature;
            t.range = src.range;
            t.spotAngle = src.spotAngle;
            t.innerSpotAngle = src.innerSpotAngle;
            t.cookie = src.cookie;
            t.intensity = intensity;
        }

        private static uint Layers(Light l) => l.GetUniversalAdditionalLightData().renderingLayers;

        // limitada: o rosto sai da luz, mas a sombra dele continua (camadas de sombra próprias com o bit 7)
        private static void SetLayers(Light l, uint mask, bool limited)
        {
            var d = l.GetUniversalAdditionalLightData();
            if (d.renderingLayers != mask) d.renderingLayers = mask;
            if (limited)
            {
                if (!d.customShadowLayers) { d.shadowRenderingLayers = mask | FaceLayer; d.customShadowLayers = true; }
            }
            else if (d.customShadowLayers && d.shadowRenderingLayers == (mask | FaceLayer)) d.customShadowLayers = false;
        }

        private static void ReleaseAll()
        {
            foreach (var kv in twins)
            {
                if (kv.Key != null) SetLayers(kv.Key, Layers(kv.Key) | FaceLayer, false);
                if (kv.Value != null) Destroy(kv.Value.gameObject);
            }
            twins.Clear();
            twinSet.Clear();
        }
    }
}
