using System;
using System.Collections.Generic;
using TheDelivery.Core;
using TheDelivery.Persistence;
using UnityEngine;

namespace TheDelivery.Narrative
{
    public sealed class LoreCatalog : ScriptableObject
    {
        [Serializable]
        public sealed class Entry
        {
            public string id;
            public GameAct act;
            public string title;
            [TextArea(3, 8)] public string body;

            private string Flag => "lore." + id;
            public bool IsCollected => SaveManager.HasFlag(Flag);
            public void Collect() => SaveManager.SetFlag(Flag);
        }

        [SerializeField] private Entry[] entries;
        public IReadOnlyList<Entry> Entries => entries;

        private static LoreCatalog instance;
        public static LoreCatalog Instance => instance != null ? instance :
            instance = Resources.Load<LoreCatalog>("LoreCatalog");

        public Entry Find(string id) => Array.Find(entries, entry => entry.id == id);
    }
}
