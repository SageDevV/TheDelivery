using UnityEngine;

namespace TheDelivery.FX
{
    /// <summary>
    /// Som que ATRAVESSA uma troca de cena (2026-11-30): toca num objeto que sobrevive ao load (DontDestroyOnLoad) e se
    /// destrói ao fim do clip. Usado no sequestro (fim do Ato 4 → Ato 5): o corpo sendo arrastado começa no preto do
    /// apartamento e termina já na cena do navio, sem corte. Entre o descarregar de uma cena e o carregar da outra não há
    /// AudioListener — este objeto liga o SEU só enquanto nenhum outro estiver ativo, para o som não sumir nesse vão.
    /// </summary>
    public sealed class TransitionAudio : MonoBehaviour
    {
        private AudioSource source;
        private AudioListener listener;
        private float fadeOutFrom = -1f, fadeOutLength = 1f, baseVolume = 1f;

        /// <summary>Toca <paramref name="clip"/> (2D, abafado por um passa-baixa em <paramref name="lowPassHz"/>; 0 = sem filtro)
        /// depois de <paramref name="delay"/> s. Independe da cena atual.</summary>
        public static TransitionAudio Play(AudioClip clip, float volume = 1f, float delay = 0f, float lowPassHz = 0f, float fadeOut = 1f)
        {
            if (clip == null) return null;
            var go = new GameObject("TransitionAudio_" + clip.name);
            DontDestroyOnLoad(go);
            var t = go.AddComponent<TransitionAudio>();
            t.source = go.AddComponent<AudioSource>();
            t.source.clip = clip; t.source.playOnAwake = false; t.source.spatialBlend = 0f; t.source.loop = false;
            t.source.ignoreListenerPause = false; t.source.priority = 16;
            t.baseVolume = t.source.volume = Mathf.Clamp01(volume);
            if (lowPassHz > 0f) go.AddComponent<AudioLowPassFilter>().cutoffFrequency = lowPassHz;
            t.listener = go.AddComponent<AudioListener>();
            t.listener.enabled = false;
            t.fadeOutLength = Mathf.Max(0.01f, fadeOut);
            t.fadeOutFrom = Mathf.Max(0f, clip.length - t.fadeOutLength);
            t.source.PlayDelayed(Mathf.Max(0f, delay));
            Destroy(go, delay + clip.length + 0.5f);
            return t;
        }

        private void Update()
        {
            // o próprio ouvido só no vão entre cenas (dois AudioListeners ativos geram aviso e som em dobro)
            bool other = false;
            foreach (var l in FindObjectsByType<AudioListener>(FindObjectsSortMode.None))
                if (l != listener && l.isActiveAndEnabled) { other = true; break; }
            if (listener.enabled == other) listener.enabled = !other;

            if (source.isPlaying && source.time >= fadeOutFrom)
                source.volume = baseVolume * Mathf.Clamp01(1f - (source.time - fadeOutFrom) / fadeOutLength);
        }
    }
}
