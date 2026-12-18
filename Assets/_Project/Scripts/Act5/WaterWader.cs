using UnityEngine;
using UnityEngine.AI;

namespace TheDelivery.Act5
{
    /// <summary>
    /// A água pela cintura freia o NavMeshAgent como freia a Clear (<see cref="WaterZone.SpeedFactor"/>). Antes, só ela
    /// ficava lenta, e na área inundada o Lenin a alcançava sem chance (2026-12-16). Vale para qualquer velocidade que
    /// alguém defina no agente (FSM, patrulha, diretor): o LateUpdate percebe a troca e reaplica o fator.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    public sealed class WaterWader : MonoBehaviour
    {
        private NavMeshAgent agent;
        private float baseSpeed = -1f, applied = -1f, factor = 1f;

        /// <summary>True enquanto ele está dentro da água.</summary>
        public bool InWater => factor < 0.999f;

        private void Awake() => agent = GetComponent<NavMeshAgent>();

        private void LateUpdate()
        {
            if (agent == null) return;
            // alguém trocou a velocidade desde o último quadro: essa é a nova base
            if (!Mathf.Approximately(agent.speed, applied)) baseSpeed = agent.speed;
            var zone = WaterZone.At(transform.position);
            float target = zone != null ? zone.SpeedFactor : 1f;
            factor = Mathf.MoveTowards(factor, target, Time.deltaTime * 2f);   // entra e sai da água sem tranco
            applied = baseSpeed * factor;
            agent.speed = applied;
        }

        private void OnDisable()
        {
            if (agent != null && baseSpeed >= 0f) agent.speed = baseSpeed;
            applied = -1f; factor = 1f;
        }
    }
}
