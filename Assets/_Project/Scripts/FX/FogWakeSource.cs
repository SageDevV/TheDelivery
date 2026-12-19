using System.Collections.Generic;
using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// Quem anda pela névoa rastejante e a abre com o corpo (a Clear, a criatura). Só marca: o
    /// <see cref="FogWakeField"/> lê a posição (pivô nos pés) e a velocidade de cada fonte e a pinta no mapa do
    /// rastro, lido pelos shaders da névoa (Assets/_Project/Shaders/FogWake.hlsl). 2026-12-18, branch neblina-volumetrica.
    /// </summary>
    public class FogWakeSource : MonoBehaviour
    {
        [Tooltip("Raio (m) do buraco que as pernas abrem andando; parada abre ~80% disso.")]
        public float radius = 0.5f;
        [Tooltip("Multiplica a força do rastro (1 = gente; a criatura pode passar de 1).")]
        public float strength = 1f;
        [Tooltip("Velocidade (m/s) em que o rastro chega ao máximo (correr).")]
        public float fullSpeed = 3f;

        internal static readonly List<FogWakeSource> All = new List<FogWakeSource>();

        // estado mantido pelo FogWakeField
        internal Vector3 lastPos, velocity;
        internal bool primed;

        public Vector3 FootPosition => transform.position;

        private void OnEnable() { if (!All.Contains(this)) All.Add(this); primed = false; }
        private void OnDisable() { All.Remove(this); }
    }
}
