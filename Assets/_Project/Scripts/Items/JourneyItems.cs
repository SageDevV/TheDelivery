using System;
using System.Collections;
using System.Collections.Generic;
using TheDelivery.Core;
using TheDelivery.Persistence;
using TheDelivery.UI;
using UnityEngine;

namespace TheDelivery.Items
{
    /// <summary>Situação de um item da jornada no inventário.</summary>
    public enum JourneyState
    {
        NotFound = 0,    // ainda não pego (não aparece no inventário)
        Carried = 1,     // na bolsa: guardado, ainda não usado
        Equippable = 2,  // pode ser equipado (vai na mão: lanterna do celular, isqueiro, revólver)
        Consumed = 3,    // já foi consumido / usado no que precisava
        Broken = 4,      // quebrou (o celular na batida do Ato 7)
    }

    /// <summary>Um item do catálogo da jornada (os 12 itens que a Clear pega ao longo do jogo).</summary>
    public sealed class JourneyItem
    {
        public string Id;
        public string Name;
        public GameAct Act;
        public string Description;
        public JourneyState OnPick = JourneyState.Carried;
        public string EquipHint;
        public string ConsumedNote;
        public string BrokenNote;
        /// <summary>(2026-12-21) Explicação enquanto o "Usar" do inventário está ligado (ex.: "Usar: ligar para a Marina").</summary>
        public string UseHint;
        /// <summary>Explicação depois de usado, quando o item continua com ela (o celular volta ao bolso).</summary>
        public string UsedNote;
        /// <summary>Modelo em Resources/ItemShowcase (vazio = o próprio <see cref="Id"/>).</summary>
        public string Model;
    }

    /// <summary>
    /// Receita de COMBINAÇÃO no inventário (2026-12-17): dois itens que ela ainda tem viram um terceiro
    /// (a barra + o arame = o gancho). A ordem dos dois não importa.
    /// </summary>
    public sealed class JourneyRecipe
    {
        public string A, B, Result;
        /// <summary>Pensamento da Clear quando ela tem os dois e ainda não juntou (a dica do puzzle).</summary>
        public string Hint;
        /// <summary>Pensamento logo depois de juntar (substitui a dica, se ela ainda estiver na tela).</summary>
        public string Done;
    }

    /// <summary>
    /// INVENTÁRIO DA JORNADA (2026-12-17): registro de todos os itens que a Clear pegou do Ato 3 ao Ato 7 e a
    /// situação de cada um (na bolsa, equipável, consumido, quebrado). É o que a tela de inventário
    /// (<see cref="InventoryMenu"/>, tecla I) mostra.
    ///
    /// O estado vai no save (números do <see cref="SaveManager"/>, chave "journey.&lt;id&gt;"), então atravessa as
    /// cenas e os checkpoints e zera num jogo novo. Cada sistema de item continua o mesmo (o inventário do
    /// Ato 5, o <see cref="PlayerInventory"/>, os diretores); este registro só ouve:
    /// <list type="bullet">
    /// <item><see cref="Pick"/> — chamado em toda coleta (registra + abre a vitrine de item novo);</item>
    /// <item><see cref="Consume"/> — chamado quando o item é gasto (PlayerInventory.Remove, Act5Inventory.Remove,
    /// porta do bar forçada, gasolina no tanque);</item>
    /// <item><see cref="Break"/> — o celular que morre na batida do Ato 7.</item>
    /// </list>
    /// O modelo 3D de cada item no inventário vem de <c>Resources/ItemShowcase/&lt;id&gt;</c>.
    ///
    /// COMBINAR (2026-12-17): no inventário (C) ela junta dois itens que ainda tem; se houver receita
    /// (<see cref="recipes"/>), os dois viram CONSUMIDO, o resultado entra e abre a vitrine dele. Quem guarda o
    /// item no próprio sistema (o inventário do Ato 5) ouve <see cref="Combined"/>.
    /// </summary>
    public static class JourneyItems
    {
        private const string Key = "journey.";
        public static event Action<string> Changed;
        /// <summary>Dois itens viraram um (depois de consumir os dois e antes da vitrine do resultado).</summary>
        public static event Action<JourneyRecipe> Combined;

        private static readonly JourneyRecipe[] recipes =
        {
            new JourneyRecipe { A = "rod", B = "wire", Result = "hook",
                Hint = "Se eu dobrar o arame na ponta da barra... vira um gancho.",
                Done = "Pronto... um gancho. Agora eu alcanço a chave." },
        };

        private static readonly JourneyItem[] catalog =
        {
            // (2026-12-21, pedido) Ato 1: ela pega o celular da mesa (vitrine) e liga para a Marina pelo inventário (Usar)
            new JourneyItem { Id = "phone_cafe", Name = "Celular", Act = GameAct.Act1,
                Description = "O celular dela, em cima da mesa do café. Bateria cheia, sinal de sobra.",
                UseHint = "Usar: ligar para a Marina e chamar ela para o café.",
                UsedNote = "Ligou para a Marina e chamou ela para o café. Voltou para o bolso." },
            // (2026-12-22, pedido) Ato 1: depois do cumprimento ela pega as anotações e estuda meia hora com a Marina
            new JourneyItem { Id = "notes_cafe", Name = "Anotações", Act = GameAct.Act1,
                Description = "O caderno de algoritmos: a árvore binária, a recursão e, em vermelho, \"PROVA SEXTA!!\".",
                UsedNote = "Estudou meia hora com a Marina no café. Voltou para a mochila." },
            new JourneyItem { Id = "food_bag", Name = "Sacola de comida", Act = GameAct.Act3,
                Description = "O lanche do aplicativo, num saco de papel pardo. O entregador fez questão de entregar na mão.",
                ConsumedNote = "Foi desembrulhada na bancada da cozinha." },
            new JourneyItem { Id = "burger", Name = "Hambúrguer", Act = GameAct.Act3,
                Description = "O hambúrguer do pedido, ainda no papel. Frio demais para quem esperou tanto.",
                ConsumedNote = "Ela comeu no sofá, antes de dormir." },
            new JourneyItem { Id = "rod", Name = "Barra de ferro", Act = GameAct.ActEscape,
                Description = "Vergalhão enferrujado que estava atrás da chapa solta da cela. Sozinho, curto demais para a chave.",
                ConsumedNote = "Virou o cabo do gancho improvisado." },
            new JourneyItem { Id = "wire", Name = "Arame", Act = GameAct.ActEscape,
                Description = "Um rolo de arame recozido, esquecido no fundo do balde. Dá para dobrar.",
                ConsumedNote = "Foi dobrado na ponta da barra: virou o gancho." },
            new JourneyItem { Id = "hook", Name = "Gancho improvisado", Act = GameAct.ActEscape,
                Description = "A barra de ferro com o arame dobrado na ponta. Alcança o que está do outro lado das grades.",
                ConsumedNote = "Puxou a chave pelas grades e ficou na cela." },
            new JourneyItem { Id = "key", Name = "Chave da cela", Act = GameAct.ActEscape,
                Description = "Chave antiga de latão, pendurada num prego fora do alcance da cela.",
                ConsumedNote = "Abriu a porta da cela." },
            new JourneyItem { Id = "phone", Name = "Celular", Act = GameAct.ActHighway, OnPick = JourneyState.Equippable,
                Description = "O celular dela, carregado na tomada do condomínio. Sem sinal, mas a lanterna funciona.",
                EquipHint = "Vai na mão como lanterna: F (mirando no vazio) acende e apaga. A bateria fraca engasga.",
                ConsumedNote = "Ficou sem bateria.",
                BrokenNote = "A tela trincou na batida do Ato 7 e ele morreu de vez. Ela o largou no asfalto." },
            new JourneyItem { Id = "jerrycan", Name = "Galão de gasolina", Act = GameAct.ActHighway,
                Description = "Galão cheio, deixado no galpão de redes da vila abandonada. Pesado: ela corre mais devagar com ele.",
                ConsumedNote = "A gasolina foi para o tanque do carro." },
            new JourneyItem { Id = "lighter", Name = "Isqueiro", Act = GameAct.ActFinal, OnPick = JourneyState.Equippable,
                Description = "Isqueiro de metal com tampa, do bolso do moletom. A única luz depois que o celular morreu.",
                EquipHint = "Vai na mão como luz: F (mirando no vazio) acende e apaga a chama." },
            new JourneyItem { Id = "crowbar", Name = "Pé-de-cabra", Act = GameAct.ActFinal,
                Description = "Ferro forjado de alavanca, achado no fundo do beco. Serve para forçar o que emperrou.",
                ConsumedNote = "Forçou a porta de aço emperrada do bar." },
            new JourneyItem { Id = "fuse", Name = "Fusível industrial", Act = GameAct.ActFinal,
                Description = "Cartucho de fusível de alta corrente. A caixa de força do ferro-velho está sem um.",
                ConsumedNote = "Foi encaixado na caixa de força: o teclado do portão acendeu." },
            new JourneyItem { Id = "revolver", Name = "Revólver .38", Act = GameAct.ActFinal, OnPick = JourneyState.Equippable,
                Description = "O .38 do agente morto na delegacia. Seis tiros no tambor.",
                EquipHint = "Vai na mão: botão direito mira, esquerdo atira, R recarrega." },
        };

        /// <summary>Nome do asset de <see cref="ItemData"/> → id do catálogo.</summary>
        private static readonly Dictionary<string, string> byAsset = new Dictionary<string, string>
        {
            { "Item_FoodBag", "food_bag" }, { "Item_UnwrappedFood", "burger" }, { "Item_Jerrycan", "jerrycan" },
            { "Item_PeDeCabra", "crowbar" }, { "Item_FusivelIndustrial", "fuse" },
        };

        public static IReadOnlyList<JourneyItem> All => catalog;
        public static JourneyItem Find(string id) => string.IsNullOrEmpty(id) ? null : Array.Find(catalog, i => i.Id == id);
        public static string IdFor(ItemData item) => item != null && byAsset.TryGetValue(item.name, out var id) ? id : null;

        public static JourneyState StateOf(string id) => (JourneyState)Mathf.RoundToInt(SaveManager.GetNumber(Key + id, 0f));
        public static bool Found(string id) => StateOf(id) != JourneyState.NotFound;

        private static void Set(string id, JourneyState s)
        {
            if (Find(id) == null || StateOf(id) == s) return;
            SaveManager.SetNumber(Key + id, (float)s);
            Debug.Log($"[JourneyItems] {id} → {s}");
            Changed?.Invoke(id);
        }

        /// <summary>A Clear pegou o item: registra no inventário da jornada e abre a vitrine de item novo.</summary>
        public static void Pick(string id, GameObject visual, string fallbackName = null, Action onShown = null)
        {
            var item = Find(id);
            if (item != null && StateOf(id) != JourneyState.Equippable) Set(id, item.OnPick);
            if (item == null) { ItemShowcase.Show(visual, fallbackName, onShown); return; }
            var st = StateOf(id);
            // 2026-12-17: sem a linha do ato ("Ato 5 / A Fuga") na vitrine — só o item e o carimbo
            ItemShowcase.Show(visual, item.Name, onShown, null, Label(st), NotebookUI.StampInk(st));
        }

        /// <summary>Registra sem vitrine: a Clear já começa com o item (retomada, Seleção de Atos, salto de beat).</summary>
        public static void Grant(string id)
        {
            var item = Find(id);
            if (item != null && !Found(id)) Set(id, item.OnPick);
        }

        /// <summary>Versão para coroutine: espera a vitrine fechar.</summary>
        public static IEnumerator PickAndWait(string id, GameObject visual, string fallbackName = null)
        {
            bool done = false;
            Pick(id, visual, fallbackName, () => done = true);
            while (!done) yield return null;
        }

        public static void Pick(ItemData data, GameObject visual, Action onShown = null) =>
            Pick(IdFor(data), visual, data != null ? data.DisplayName : null, onShown);

        /// <summary>O item foi gasto/usado no que precisava. Só vale para item já pego e ainda não consumido.</summary>
        public static void Consume(string id)
        {
            var s = StateOf(id);
            if (s == JourneyState.Carried || s == JourneyState.Equippable) Set(id, JourneyState.Consumed);
        }

        public static void Consume(ItemData data) => Consume(IdFor(data));

        /// <summary>O item quebrou (o celular na batida do Ato 7).</summary>
        public static void Break(string id)
        {
            if (Found(id)) Set(id, JourneyState.Broken);
        }

        // ------------------------------------------------------------------ usar (2026-12-21)
        // O "Usar" do inventário não equipa nada: roda a ação que o roteiro ligou para o item (o celular do Ato 1 liga
        // para a Marina). Sem ação ligada, o inventário nem mostra o botão.
        private static readonly Dictionary<string, Action> uses = new Dictionary<string, Action>();

        /// <summary>Liga (ou desliga, com null) o "Usar" do item no inventário.</summary>
        public static void SetUse(string id, Action use)
        {
            if (string.IsNullOrEmpty(id)) return;
            if (use == null) uses.Remove(id); else uses[id] = use;
            Changed?.Invoke(id);
        }

        /// <summary>Ela tem o item e o roteiro ligou um "Usar" para ele agora.</summary>
        public static bool CanUse(string id) => !string.IsNullOrEmpty(id) && uses.ContainsKey(id) && InHand(id);

        /// <summary>Roda o "Usar" (o inventário já fechou). Devolve false se não havia o que fazer.</summary>
        public static bool Use(string id)
        {
            if (!CanUse(id)) return false;
            var a = uses[id];
            Debug.Log($"[JourneyItems] usou {id}");
            a?.Invoke();
            return true;
        }

        /// <summary>Marca que o item já foi usado (continua com ela: a folha troca a dica pelo <see cref="JourneyItem.UsedNote"/>).</summary>
        public static void MarkUsed(string id)
        {
            if (Find(id) == null || Used(id)) return;
            SaveManager.SetNumber(Key + id + ".used", 1f);
            Changed?.Invoke(id);
        }

        public static bool Used(string id) => SaveManager.GetNumber(Key + id + ".used", 0f) > 0.5f;

        /// <summary>Nome do modelo em Resources/ItemShowcase.</summary>
        public static string ModelFor(JourneyItem item) => item == null ? null : string.IsNullOrEmpty(item.Model) ? item.Id : item.Model;

        // ------------------------------------------------------------------ combinar
        public static IReadOnlyList<JourneyRecipe> Recipes => recipes;

        /// <summary>Ela ainda tem o item (na bolsa ou equipável): dá para usar e combinar.</summary>
        public static bool InHand(string id)
        {
            var s = StateOf(id);
            return s == JourneyState.Carried || s == JourneyState.Equippable;
        }

        public static JourneyRecipe RecipeFor(string a, string b) =>
            Array.Find(recipes, r => (r.A == a && r.B == b) || (r.A == b && r.B == a));

        public static JourneyRecipe RecipeMaking(string result) => Array.Find(recipes, r => r.Result == result);

        /// <summary>
        /// Junta <paramref name="a"/> com <paramref name="b"/>. Sem receita (ou sem um dos dois na mão) não faz nada
        /// e devolve null. Com receita: os dois viram CONSUMIDO, avisa <see cref="Combined"/>, o resultado entra no
        /// inventário e abre a vitrine dele (a linha vermelha no alto da folha mostra "Barra de ferro + Arame").
        /// </summary>
        public static JourneyRecipe Combine(string a, string b, Action onShown = null)
        {
            if (a == b || !InHand(a) || !InHand(b)) return null;
            var r = RecipeFor(a, b);
            if (r == null) return null;
            Consume(a);
            Consume(b);
            Debug.Log($"[JourneyItems] combinou {a} + {b} → {r.Result}");
            Combined?.Invoke(r);
            if (!string.IsNullOrEmpty(r.Done)) TheDelivery.Narrative.ThoughtSystem.Instance?.ShowImmediate(r.Done);
            var res = Find(r.Result);
            if (res == null) { onShown?.Invoke(); return r; }
            Set(r.Result, res.OnPick);
            var st = StateOf(r.Result);
            string from = Find(r.A).Name + "  +  " + Find(r.B).Name;
            ItemShowcase.Show(Resources.Load<GameObject>("ItemShowcase/" + r.Result), res.Name, onShown, from, Label(st), NotebookUI.StampInk(st));
            return r;
        }

        /// <summary>Rótulo curto da situação (o selo da lista).</summary>
        public static string Label(JourneyState s) => s switch
        {
            JourneyState.Equippable => "EQUIPÁVEL",
            JourneyState.Carried => "NA BOLSA",
            JourneyState.Consumed => "CONSUMIDO",
            JourneyState.Broken => "QUEBRADO",
            _ => "",
        };

        /// <summary>Explicação da situação no painel de detalhe.</summary>
        public static string Explain(JourneyItem item, JourneyState s) => s switch
        {
            JourneyState.Equippable => "Pode ser equipado. " + item.EquipHint,
            JourneyState.Carried => CanUse(item.Id) && !string.IsNullOrEmpty(item.UseHint) ? "Guardado com ela. " + item.UseHint
                                  : Used(item.Id) && !string.IsNullOrEmpty(item.UsedNote) ? "Guardado com ela. " + item.UsedNote
                                  : "Guardado com ela. Ainda não foi usado.",
            JourneyState.Consumed => "Já foi consumido. " + item.ConsumedNote,
            JourneyState.Broken => "Não serve mais. " + item.BrokenNote,
            _ => "",
        };
    }
}
