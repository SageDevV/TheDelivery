using System.IO;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Diagnóstico de custo (2026-12-20): liga/desliga só o detalhe de pele (_DETAIL_MULX2) nos 9 NPCs Meshy antigos,
    /// para medir o quadro com e sem. Temp/NpcDetailToggle.pending com "off" ou "on" → Temp/NpcDetailToggle.txt.
    /// "on" só religa onde o material tem máscara de detalhe (o NpcRealismSetup continua sendo a fonte da verdade).
    /// </summary>
    [InitializeOnLoad]
    public static class NpcDetailToggle
    {
        private const string Marker = "Temp/NpcDetailToggle.pending";
        private static readonly string[] Names =
            { "OldLadyAttendant", "OldManDrinkingCoffee", "StudentPlaying", "Marina", "Andre", "Shadow", "Janitor", "Antagonist", "Neighbor" };

        static NpcDetailToggle() => EditorApplication.update += Poll;

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode) return;
            bool on = File.ReadAllText(Marker).Trim() != "off";
            File.Delete(Marker);
            int n = 0;
            foreach (var name in Names)
            {
                var m = AssetDatabase.LoadAssetAtPath<Material>($"Assets/_Project/Materials/{name}.mat");
                if (m == null) continue;
                if (on && m.GetTexture("_DetailMask") != null) m.EnableKeyword("_DETAIL_MULX2"); else m.DisableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(m); n++;
            }
            AssetDatabase.SaveAssets();
            File.WriteAllText("Temp/NpcDetailToggle.txt", $"detalhe {(on ? "LIGADO" : "DESLIGADO")} em {n} materiais\n");
        }
    }
}
