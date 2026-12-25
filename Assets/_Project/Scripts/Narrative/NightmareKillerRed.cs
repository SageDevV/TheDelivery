using TheDelivery.FX;
using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// O VERMELHO DO KILLER (Prólogo, 18/12/2026, branch neblina-volumetrica; pedido: "quando o killer aparecer, a névoa
    /// e as luzes devem assumir um tom de vermelho, porém o vermelho acontece gradualmente").
    ///
    /// Fica parado até o killer (<see cref="killer"/>, o creatureObject do diretor) aparecer — o diretor o liga no
    /// rosnado (<c>SpawnCreature</c>). Daí, depois de <see cref="delay"/> s, leva tudo ao vermelho em
    /// <see cref="duration"/> s, numa curva suave (começa devagar, quase não se nota, e termina devagar):
    /// <list type="bullet">
    /// <item>as calhas do corredor (<see cref="lights"/>): a luz, os halos na névoa iluminada (URP Volumetric Fog, que
    /// tinge pela cor da luz) e o tubo aceso (<see cref="FixtureGlow"/> segue a cor da luz);</item>
    /// <item>a lua (<see cref="moonLights"/>);</item>
    /// <item>a névoa rastejante (<see cref="CreepingFogLightFollow.Redness"/>: cor e ambiente da bruma);</item>
    /// <item>a névoa de distância e o ambiente da cena (RenderSettings), partindo do valor DO MOMENTO (o
    /// <see cref="NightmareCorridorAmbient"/> já escureceu o ambiente na caminhada).</item>
    /// </list>
    /// Só escreve enquanto sobe. No ataque e no agarrão (cutscenes aprovadas, que salvam e restauram fog/ambiente) ele
    /// para onde estiver e não mexe mais. Se o pesadelo voltar ao corredor (teclas de debug), as cores voltam ao original.
    /// Montado pelo NightmareVolumetricFogSetup.
    /// </summary>
    public sealed class NightmareKillerRed : MonoBehaviour
    {
        [SerializeField] private NightmareDirector director;
        [Tooltip("O killer: quando ele aparece (fica ativo), o vermelho começa.")]
        [SerializeField] private GameObject killer;
        [Tooltip("As calhas do corredor.")]
        [SerializeField] private Light[] lights = new Light[0];
        [Tooltip("A lua (luz direcional).")]
        [SerializeField] private Light[] moonLights = new Light[0];
        [SerializeField] private CreepingFogLightFollow creep;

        [Tooltip("Segundos entre o killer aparecer e o vermelho começar.")]
        [SerializeField, Min(0f)] private float delay = 0.4f;
        [Tooltip("Segundos até o vermelho estar completo.")]
        [SerializeField, Min(0.1f)] private float duration = 16f;

        [SerializeField] private Color lightRed = new Color(1f, 0.12f, 0.08f);
        [SerializeField] private Color moonRed = new Color(0.55f, 0.06f, 0.05f);
        [SerializeField] private Color distanceFogRed = new Color(0.16f, 0f, 0.012f);
        [SerializeField] private Color ambientRed = new Color(0.16f, 0.006f, 0.02f);

        /// <summary>0..1 — quanto do vermelho já tomou a cena.</summary>
        public float Redness { get; private set; }

        private bool started, frozen;
        private float t0;
        private Color[] originalLights, originalMoon, fromLights, fromMoon;
        private Color fromFog, fromAmbient;

        private void Awake()
        {
            originalLights = Colors(lights);
            originalMoon = Colors(moonLights);
        }

        private static Color[] Colors(Light[] ls)
        {
            var c = new Color[ls.Length];
            for (int i = 0; i < ls.Length; i++) c[i] = ls[i] != null ? ls[i].color : Color.white;
            return c;
        }

        private void Update()
        {
            var beat = director != null ? director.CurrentBeat : NightmareBeat.None;

            if (started && beat == NightmareBeat.Corridor) { ResetColors(); return; }   // debug: o pesadelo recomeçou
            if (beat == NightmareBeat.TheWake || beat == NightmareBeat.TheRitual) { if (started) ResetColors(); return; }   // a porta bateu e a criatura ficou para trás: a cor original volta no escuro
            if (frozen) return;
            if (!started)
            {
                if (killer == null || !killer.activeInHierarchy) return;
                Begin();
            }
            if (beat == NightmareBeat.TheAttack || beat == NightmareBeat.TheGrab || beat == NightmareBeat.TheCut)
            {
                frozen = true;   // as cutscenes mandam a partir daqui
                return;
            }

            float k = Mathf.Clamp01((Time.time - t0 - delay) / duration);
            Apply(k * k * (3f - 2f * k));
            if (k >= 1f) frozen = true;
        }

        /// <summary>Começa o vermelho agora (o killer apareceu).</summary>
        public void Begin()
        {
            started = true; frozen = false; t0 = Time.time;
            fromLights = Colors(lights);
            fromMoon = Colors(moonLights);
            fromFog = RenderSettings.fogColor;
            fromAmbient = RenderSettings.ambientLight;
        }

        private void Apply(float e)
        {
            Redness = e;
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].color = Color.Lerp(fromLights[i], lightRed, e);
            for (int i = 0; i < moonLights.Length; i++) if (moonLights[i] != null) moonLights[i].color = Color.Lerp(fromMoon[i], moonRed, e);
            if (creep != null) creep.Redness = e;
            RenderSettings.fogColor = Color.Lerp(fromFog, distanceFogRed, e);
            RenderSettings.ambientLight = Color.Lerp(fromAmbient, ambientRed, e);
        }

        private void ResetColors()
        {
            for (int i = 0; i < lights.Length; i++) if (lights[i] != null) lights[i].color = originalLights[i];
            for (int i = 0; i < moonLights.Length; i++) if (moonLights[i] != null) moonLights[i].color = originalMoon[i];
            if (creep != null) creep.Redness = 0f;
            if (fromLights != null) { RenderSettings.fogColor = fromFog; RenderSettings.ambientLight = fromAmbient; }
            Redness = 0f; started = false; frozen = false;
        }
    }
}
