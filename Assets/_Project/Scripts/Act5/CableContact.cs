using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.Act5
{
    public sealed class CableContact : MonoBehaviour
    {
        [SerializeField] private Material copper;
        [SerializeField] private Material spark;
        private readonly LineRenderer[] tips = new LineRenderer[2];
        private readonly LineRenderer[] streaks = new LineRenderer[9];
        private readonly Vector3[] velocity = new Vector3[9];
        private Light flash;
        private bool touching;
        private float elapsed;
        private Vector3 origin;
        private const float Lifetime = .16f;

        private LineRenderer Strand(string label, Material material, float width)
        {
            var strand = new GameObject(label);
            strand.transform.SetParent(transform, false);
            var line = strand.AddComponent<LineRenderer>();
            line.sharedMaterial = material;
            line.positionCount = 2;
            line.useWorldSpace = false;
            line.widthMultiplier = width;
            line.numCapVertices = 3;
            line.shadowCastingMode = ShadowCastingMode.Off;
            line.enabled = false;
            return line;
        }

        private void Awake()
        {
            for (int i = 0; i < tips.Length; i++)
            {
                tips[i] = Strand("Ponta de cobre", copper, .0028f);
                tips[i].generateLightingData = true;
            }
            for (int i = 0; i < streaks.Length; i++)
            {
                streaks[i] = Strand("Centelha", spark, .0022f);
                streaks[i].endWidth = 0f;
            }
            var emitter = new GameObject("Clarão nos cabos");
            emitter.transform.SetParent(transform, false);
            flash = emitter.AddComponent<Light>();
            flash.color = new Color(.67f, .84f, 1f);
            flash.range = .45f;
            flash.enabled = false;
            elapsed = Lifetime;
        }

        public bool SetTips(Vector3 left, Vector3 right, float leftLift, float rightLift, bool attempting)
        {
            var loose = new Vector3(0f,-.039f,-.014f);
            Vector3 a = left + Vector3.Lerp(loose, new Vector3(.018f, .037f, .016f), leftLift);
            Vector3 b = right + Vector3.Lerp(loose, new Vector3(-.018f, .049f, .016f), rightLift);
            tips[0].SetPosition(0, left);  tips[0].SetPosition(1, a);
            tips[1].SetPosition(0, right); tips[1].SetPosition(1, b);
            tips[0].enabled = tips[1].enabled = true;
            bool contact = attempting && (a - b).sqrMagnitude < .006f * .006f;
            bool struck = contact && !touching;
            if (struck)
            {
                origin = (a + b) * .5f;
                elapsed = 0;
                flash.transform.localPosition = origin;
                for (int i = 0; i < streaks.Length; i++)
                {
                    float angle = i * 2.39996f;
                    velocity[i] = new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), -.32f)
                        * (.33f + .09f * (i % 4));
                }
            }
            touching = contact;
            return struck;
        }

        private void LateUpdate()
        {
            if (elapsed >= Lifetime) return;
            float u = elapsed / Lifetime;
            flash.enabled = true;
            flash.intensity = .48f * Mathf.Exp(-u * 5);
            for (int i = 0; i < streaks.Length; i++)
            {
                float flight = elapsed + .032f;
                Vector3 head = origin + velocity[i] * flight + Vector3.down * (.8f * flight * flight);
                var line = streaks[i];
                line.enabled = true;
                line.SetPosition(0, head);
                line.SetPosition(1, head - velocity[i] * .036f * (1f-u));
                line.widthMultiplier = .0036f * (1f-u);
            }
            elapsed += Time.deltaTime;
            if (elapsed < Lifetime) return;
            foreach (var line in streaks) line.enabled = false;
            flash.enabled = false;
        }
    }
}
