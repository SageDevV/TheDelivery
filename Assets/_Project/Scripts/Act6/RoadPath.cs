using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>A linha central da estrada do Ato 6 (pontos a cada ~2 m, gerados pelo HighwaySetup). Serve para saber
    /// quanto da estrada já foi percorrido e para o piloto automático das demos.</summary>
    public sealed class RoadPath : MonoBehaviour
    {
        public Vector3[] points;
        public float length;

        /// <summary>Índice do ponto mais perto e a distância percorrida (m) até ele.</summary>
        public int Closest(Vector3 p, out float along)
        {
            int best = 0; float bd = float.MaxValue;
            for (int i = 0; i < points.Length; i += 2)
            {
                float d = (points[i] - p).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            along = length * best / Mathf.Max(1, points.Length - 1);
            return best;
        }

        public Vector3 PointAhead(Vector3 p, float metersAhead)
        {
            int i = Closest(p, out _);
            float step = length / Mathf.Max(1, points.Length - 1);
            int j = Mathf.Min(points.Length - 1, i + Mathf.CeilToInt(metersAhead / Mathf.Max(0.1f, step)));
            return points[j];
        }
    }
}
