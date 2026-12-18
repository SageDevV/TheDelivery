using System;
using System.Collections.Generic;
using UnityEngine;

namespace TheDelivery.Act5
{
    /// <summary>
    /// Inventário do Ato 5 (2026-11-26): só o que a Clear carrega para os puzzles (barra, arame, gancho, chave).
    /// Estático e simples; zerado ao começar o ato (<see cref="Clear"/>). Sem lista no HUD (2026-12-17, a pedido):
    /// o que ela carrega aparece no inventário da jornada (tecla I).
    /// </summary>
    public static class Act5Inventory
    {
        private static readonly List<(string id, string label)> items = new List<(string, string)>();
        public static event Action Changed;
        public static IReadOnlyList<(string id, string label)> Items => items;
        public static bool HasHookMaterials => Has("rod") && Has("wire");

        public static bool Has(string id)
        {
            foreach (var item in items)
                if (item.id == id) return true;
            return false;
        }
        public static void Add(string id, string label)
        {
            if (string.IsNullOrEmpty(id) || Has(id)) return;
            items.Add((id, string.IsNullOrEmpty(label) ? id : label));
            Changed?.Invoke();
        }
        public static void Remove(string id)
        {
            if (items.RemoveAll(i => i.id == id) > 0) { TheDelivery.Items.JourneyItems.Consume(id); Changed?.Invoke(); }
        }
        public static void Clear() { items.Clear(); Changed?.Invoke(); }

        // 2026-12-17: o gancho é COMBINADO no inventário da jornada (barra + arame): a lista do ato acompanha
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void Listen()
        {
            TheDelivery.Items.JourneyItems.Combined -= OnCombined;
            TheDelivery.Items.JourneyItems.Combined += OnCombined;
        }

        private static void OnCombined(TheDelivery.Items.JourneyRecipe r)
        {
            if (!Has(r.A) && !Has(r.B)) return;
            items.RemoveAll(i => i.id == r.A || i.id == r.B);
            var res = TheDelivery.Items.JourneyItems.Find(r.Result);
            if (!Has(r.Result)) items.Add((r.Result, res != null ? res.Name : r.Result));
            Changed?.Invoke();
        }
    }
}
