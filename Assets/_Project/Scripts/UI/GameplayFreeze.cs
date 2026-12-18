using TheDelivery.Interaction;
using TheDelivery.Player;
using UnityEngine;

namespace TheDelivery.UI
{
    /// <summary>
    /// Congela o jogo para uma tela por cima (vitrine de item, inventário) e devolve exatamente o que tirou
    /// (2026-12-17): timeScale 0, pausa bloqueada, Clear sem andar/olhar, interação desligada e, se pedido, cursor
    /// livre. Se um roteiro mexer em algo no meio, o roteiro vence (só devolve o que ainda está como a tela deixou).
    /// </summary>
    public sealed class GameplayFreeze
    {
        public bool Active { get; private set; }
        private float prevTimeScale = 1f;
        private bool prevCanPause = true;
        private PlayerController player;
        private bool playerWasMoving;
        private PlayerInteraction interaction;
        private bool interactionWasOn;
        private bool cursorChanged;
        private CursorLockMode prevLock;
        private bool prevVisible;

        public void Freeze(bool freeCursor = false)
        {
            if (Active) return;
            Active = true;
            prevTimeScale = Time.timeScale > 0f ? Time.timeScale : 1f;
            Time.timeScale = 0f;
            prevCanPause = PauseMenu.CanPause;
            PauseMenu.CanPause = false;
            player = Object.FindAnyObjectByType<PlayerController>();
            if (player != null) { playerWasMoving = player.CanMove; player.CanMove = false; }
            interaction = player != null ? player.GetComponentInChildren<PlayerInteraction>() : Object.FindAnyObjectByType<PlayerInteraction>();
            if (interaction != null) { interactionWasOn = interaction.InteractionEnabled; interaction.InteractionEnabled = false; }
            cursorChanged = freeCursor;
            if (freeCursor)
            {
                prevLock = Cursor.lockState; prevVisible = Cursor.visible;
                Cursor.lockState = CursorLockMode.None; Cursor.visible = true;
            }
        }

        public void Unfreeze()
        {
            if (!Active) return;
            Active = false;
            if (Time.timeScale == 0f) Time.timeScale = prevTimeScale;
            PauseMenu.CanPause = prevCanPause;
            if (player != null && playerWasMoving && !player.CanMove) player.CanMove = true;
            if (interaction != null && interactionWasOn && !interaction.InteractionEnabled) interaction.InteractionEnabled = true;
            if (cursorChanged) { Cursor.lockState = prevLock; Cursor.visible = prevVisible; }
            player = null; interaction = null;
        }
    }
}
