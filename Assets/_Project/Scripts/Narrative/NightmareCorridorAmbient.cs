using UnityEngine;

namespace TheDelivery.Narrative
{
    /// <summary>
    /// A LUZ AMBIENTE DO CORREDOR (2026-11-25, acabamento do pesadelo). A cena usa ambiente chapado num azul muito
    /// saturado, feito para o corredor liso de antes. Com as calhas do acabamento, esse azul engolia as cores
    /// (lambri, madeira, reboco) e o apagar das luzes atrás dela (<c>corridorLights</c>) quase não escurecia nada.
    ///
    /// Durante a CAMINHADA e a FUGA (beats None, Corridor, TheGrowl, TheChase) o ambiente cai para
    /// <see cref="corridorFactor"/> do autorado — as calhas passam a mandar e o escuro entre elas é escuro. No
    /// ataque e no agarrão (cutscenes aprovadas) o ambiente AUTORADO volta, uma vez, e o componente sai de cena: o
    /// mundo vermelho e a lua continuam salvando/restaurando a partir do valor original, como antes.
    /// </summary>
    public sealed class NightmareCorridorAmbient : MonoBehaviour
    {
        [SerializeField] private NightmareDirector director;
        [Tooltip("Fração do ambiente autorado usada no corredor (caminhada e fuga).")]
        [Range(0f, 1f)] [SerializeField] private float corridorFactor = 0.35f;
        [Tooltip("Usa esta cor no corredor em vez da fração do ambiente autorado (penumbra neutra; o azul puro tingia o reboco).")]
        [SerializeField] private bool useCorridorColor;
        [SerializeField] private Color corridorColor = new Color(0.045f, 0.06f, 0.085f);

        [Tooltip("Enquanto ela anda e foge, a lua não ilumina o corredor (é um prédio fechado: a luz atravessava as paredes e tingia as quinas de azul). As peças vão para a camada de luz 2, a das luminárias; nas cutscenes voltam à 1.")]
        [SerializeField] private bool shutMoonOut;
        [Tooltip("Outras raízes que são corredor (o labirinto).")]
        [SerializeField] private Transform[] otherRoots = new Transform[0];
        private Renderer[] pieces;
        private Color authored;
        private bool dimmed;
        private bool released;

        /// <summary>O agarrão guarda e devolve a luz ambiente: ela tem de estar com o valor original ANTES disso.</summary>
        public void ReleaseForRedWorld()
        {
            released = true;
            Restore();
        }

        private void Start()
        {
            if (director == null) director = FindFirstObjectByType<NightmareDirector>();
            authored = RenderSettings.ambientLight;
        }

        private void Update()
        {
            if (director == null) return;
            var b = director.CurrentBeat;
            bool corridor = b == NightmareBeat.None || b == NightmareBeat.Elevator || b == NightmareBeat.Corridor || b == NightmareBeat.TheGrowl || b == NightmareBeat.TheChase || b == NightmareBeat.TheWake || b == NightmareBeat.TheRitual
                // a parada na beira ainda é o corredor: a luz original (roxa) só volta quando o mundo fica vermelho
                || (b == NightmareBeat.TheGrab && !director.RedWorldActive && !released);
            if (corridor && !dimmed)
            {
                RenderSettings.ambientLight = useCorridorColor ? corridorColor : authored * corridorFactor;
                if (shutMoonOut) { pieces ??= Pieces(); SetLayer(2u); }
                dimmed = true;
            }
            else if (!corridor)
            {
                Restore();
                enabled = false;
            }
        }

        private void Restore()
        {
            if (!dimmed) return;
            RenderSettings.ambientLight = authored;
            if (shutMoonOut) SetLayer(1u);
            dimmed = false;
        }

        private Renderer[] Pieces()
        {
            var all = new System.Collections.Generic.List<Renderer>(GetComponentsInChildren<Renderer>(true));
            foreach (var o in otherRoots) if (o != null) all.AddRange(o.GetComponentsInChildren<Renderer>(true));
            return all.ToArray();
        }

        private void SetLayer(uint mask)
        {
            if (pieces == null) return;
            foreach (var r in pieces) if (r != null) r.renderingLayerMask = mask;
        }

        private void OnDisable() => Restore();
    }
}
