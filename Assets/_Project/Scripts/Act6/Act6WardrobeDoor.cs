using TheDelivery.AI;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>
    /// Portas duplas animadas dos armários-esconderijo da Vila de São Bento (Ato 6).
    /// Ficam entreabertas enquanto o armário está vazio; quando a Clear entra no HideSpot,
    /// as duas folhas fecham suavemente com um rangido de madeira (deixando frestas horizontais
    /// na altura dos olhos para espiar o Lenin) e reabrem ao sair ou se ele a puxar para fora.
    /// </summary>
    public sealed class Act6WardrobeDoor : MonoBehaviour
    {
        [SerializeField] private HideSpot spot;
        [SerializeField] private Transform leftHinge;
        [SerializeField] private Transform rightHinge;
        [Tooltip("Ângulo aberto da folha esquerda (negativo = abre para fora em +Z).")]
        [SerializeField] private float leftOpenAngle = -88f;
        [Tooltip("Ângulo aberto da folha direita (positivo = abre para fora em +Z).")]
        [SerializeField] private float rightOpenAngle = 96f;
        [SerializeField] private AudioClip creakClip;

        private float closure;
        private bool wasOccupied;

        private void Awake()
        {
            ApplyAngles(0f);
        }

        private void LateUpdate()
        {
            var player = PlayerHiding.Instance;
            bool occupied = player != null &&
                            player.CurrentHideSpot == spot &&
                            player.IsHidden &&
                            !player.IsTransitioning &&
                            !player.IsCaptured;

            if (occupied != wasOccupied)
            {
                wasOccupied = occupied;
                if (creakClip != null)
                    AudioSource.PlayClipAtPoint(creakClip, transform.position + Vector3.up * 1.1f, occupied ? 0.42f : 0.36f);
            }

            float speed = occupied ? 2.8f : 6.0f;
            closure = Mathf.MoveTowards(closure, occupied ? 1f : 0f, Time.deltaTime * speed);
            ApplyAngles(Mathf.SmoothStep(0f, 1f, closure));
        }

        private void ApplyAngles(float closed01)
        {
            if (leftHinge != null)
                leftHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(leftOpenAngle, 0f, closed01), 0f);
            if (rightHinge != null)
                rightHinge.localRotation = Quaternion.Euler(0f, Mathf.Lerp(rightOpenAngle, 0f, closed01), 0f);
        }
    }
}
