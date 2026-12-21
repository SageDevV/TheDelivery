using UnityEngine;

namespace TheDelivery.Act7
{
    /// <summary>
    /// 2026-12-20: guarda a intensidade ORIGINAL de uma luz do cenário do Ato 7 antes do escurecimento noturno
    /// (Editor/Act7NightDarken). Só dados — não faz nada em jogo. Permite reaplicar o escurecimento com outro fator sem
    /// acumular (intensidade = original × fator).
    /// </summary>
    [DisallowMultipleComponent, AddComponentMenu("")]
    public sealed class Act7NightGradeMark : MonoBehaviour
    {
        public float originalIntensity;
        public float appliedScale = 1f;
    }
}
