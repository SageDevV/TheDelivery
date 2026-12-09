using System;
using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// Gatilho leve de zona/evento para a travessia do Ato 7 (entrada na Viela, Cortiço,
    /// Ferro-Velho e chegada na Delegacia). Dispara uma única vez (ou pode ser resetado).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public sealed class Act7ZoneTrigger : MonoBehaviour
    {
        [SerializeField] private string triggerId = "zone";
        [SerializeField] private bool oneShot = true;

        public string TriggerId => triggerId;
        public bool HasFired { get; private set; }
        public event Action<Act7ZoneTrigger> PlayerEntered;

        private void Reset()
        {
            var col = GetComponent<Collider>();
            if (col != null) col.isTrigger = true;
        }

        public void ResetTrigger() => HasFired = false;

        private void OnTriggerEnter(Collider other)
        {
            if (other == null || !other.CompareTag("Player"))
                return;
            if (oneShot && HasFired)
                return;

            HasFired = true;
            PlayerEntered?.Invoke(this);
        }
    }
}
