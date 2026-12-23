using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// O relógio de parede do café que ANDA (2026-12-22, estudo do Ato 1). Começa em 17h48 — o fim de tarde, e o
    /// oposto do relógio sem ponteiros do pesadelo — e corre em tempo real; o ponteiro dos segundos dá um tique por
    /// segundo. <see cref="SetTime"/> pula o horário (a meia hora de estudo leva para 18h18).
    /// Os ponteiros são filhos do relógio, com a origem no centro e apontando para as 12h (Blender/build_cafe.py,
    /// grupo "study"); giram em torno de <see cref="axis"/> no espaço local deles.
    /// </summary>
    public sealed class CafeClock : MonoBehaviour
    {
        [SerializeField] private Transform hourHand;
        [SerializeField] private Transform minuteHand;
        [SerializeField] private Transform secondHand;
        [Tooltip("Eixo local dos ponteiros em torno do qual eles giram (o eixo que sai do mostrador).")]
        [SerializeField] private Vector3 axis = Vector3.forward;
        [Tooltip("1 ou -1: o sinal que faz os ponteiros andarem no sentido horário vistos de frente.")]
        [SerializeField] private float direction = 1f;
        [SerializeField] private int startHour = 17;
        [SerializeField] private int startMinute = 48;
        [SerializeField] private float startSecond = 12f;

        private double secondsOfDay;
        private Quaternion hour0 = Quaternion.identity, minute0 = Quaternion.identity, second0 = Quaternion.identity;
        private bool captured;

        public int Hour => (int)(secondsOfDay / 3600.0) % 24;
        public int Minute => (int)(secondsOfDay / 60.0) % 60;

        private void Awake()
        {
            Capture();
            secondsOfDay = startHour * 3600.0 + startMinute * 60.0 + startSecond;
            Apply();
        }

        private void Capture()
        {
            if (captured) return;
            captured = true;
            if (hourHand != null) hour0 = hourHand.localRotation;
            if (minuteHand != null) minute0 = minuteHand.localRotation;
            if (secondHand != null) second0 = secondHand.localRotation;
        }

        private void Update()
        {
            secondsOfDay += Time.deltaTime;
            Apply();
        }

        /// <summary>Acerta o relógio (h:m:s).</summary>
        public void SetTime(int hour, int minute, float second = 0f)
        {
            Capture();
            secondsOfDay = hour * 3600.0 + minute * 60.0 + second;
            Apply();
        }

        /// <summary>Soma <paramref name="minutes"/> ao horário (a meia hora de estudo).</summary>
        public void AddMinutes(float minutes) { secondsOfDay += minutes * 60.0; Apply(); }

        private void Apply()
        {
            double t = secondsOfDay % 43200.0;
            float hourAngle = (float)(t / 43200.0 * 360.0);
            float minuteAngle = (float)((t % 3600.0) / 3600.0 * 360.0);
            // tique: salta a cada segundo, com um assentamento de 60 ms
            double s = t % 60.0;
            float whole = Mathf.Floor((float)s), frac = (float)s - whole;
            float secondAngle = (whole + Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(frac / 0.06f))) * 6f;
            Vector3 a = axis.sqrMagnitude > 0f ? axis.normalized : Vector3.forward;
            if (hourHand != null) hourHand.localRotation = hour0 * Quaternion.AngleAxis(direction * hourAngle, a);
            if (minuteHand != null) minuteHand.localRotation = minute0 * Quaternion.AngleAxis(direction * minuteAngle, a);
            if (secondHand != null) secondHand.localRotation = second0 * Quaternion.AngleAxis(direction * secondAngle, a);
        }
    }
}
