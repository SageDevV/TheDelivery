using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// CONVERSA LIVRE (2026-12-20): o banco de falas curtas de um NPC, usado pelo
    /// <see cref="TheDelivery.Interaction.NPCInteractable"/> quando a Clear aperta F perto dele fora dos eventos do roteiro.
    /// Cada troca é uma mini conversa (2 a 4 falas, "Você" = a Clear). A primeira troca é o cumprimento; depois as outras
    /// saem sorteadas sem repetir as últimas, e o NPC só aceita outra conversa depois do <see cref="Cooldown"/>.
    /// </summary>
    [CreateAssetMenu(menuName = "The Delivery/NPC Talk Bank", fileName = "NpcTalk_")]
    public sealed class NpcTalkBank : ScriptableObject
    {
        [System.Serializable]
        public struct Exchange
        {
            [Tooltip("As falas desta troca, em ordem. Use \"Você\" como nome nas falas da Clear.")]
            public DialogueData.Line[] lines;
        }

        [Tooltip("A primeira troca (cumprimento) sai na primeira conversa; as outras são sorteadas.")]
        [SerializeField] private Exchange[] exchanges;
        [Tooltip("Segundos depois de uma conversa até o NPC aceitar outra.")]
        [SerializeField] private float cooldown = 4f;
        [Tooltip("Quantas trocas recentes ficam fora do sorteio (contra repetição imediata).")]
        [SerializeField] private int noRepeat = 2;

        public Exchange[] Exchanges => exchanges;
        public float Cooldown => cooldown;
        public int NoRepeat => noRepeat;

        /// <summary>Usado pelo setup de Editor para gravar as falas.</summary>
        public void Set(Exchange[] value, float cooldownSeconds = 4f, int avoidRecent = 2)
        {
            exchanges = value;
            cooldown = cooldownSeconds;
            noRepeat = avoidRecent;
        }
    }
}
