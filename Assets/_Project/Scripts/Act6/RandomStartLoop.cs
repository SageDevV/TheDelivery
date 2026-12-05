using UnityEngine;

namespace TheDelivery.Act6
{
    /// <summary>Loops de ambiente (sons das casas): começa num ponto aleatório do clipe, para dois iguais não andarem juntos.</summary>
    [RequireComponent(typeof(AudioSource))]
    public sealed class RandomStartLoop : MonoBehaviour
    {
        private void Start()
        {
            var s = GetComponent<AudioSource>();
            if (s.clip == null) return;
            s.time = Random.Range(0f, s.clip.length * 0.95f);
            if (!s.isPlaying) s.Play();
        }
    }
}
