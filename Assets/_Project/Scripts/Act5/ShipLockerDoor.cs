using TheDelivery.AI;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.Act5
{
    public sealed class ShipLockerDoor : MonoBehaviour
    {
        public HideSpot spot;
        public float closedAngle;
        private float closure;

        private void LateUpdate()
        {
            var player = PlayerHiding.Instance;
            bool occupied = player != null && player.CurrentHideSpot == spot &&
                player.IsHidden && !player.IsTransitioning && !player.IsCaptured;
            closure = Mathf.MoveTowards(closure, occupied ? 1f : 0f, Time.deltaTime * (occupied ? 2.4f : 5f));
            transform.localRotation = Quaternion.Euler(0f, closedAngle * Mathf.SmoothStep(0f, 1f, closure), 0f);
        }
    }
}
