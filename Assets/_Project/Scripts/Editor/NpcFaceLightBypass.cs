using System.IO;
using TheDelivery.FX;
using UnityEditor;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Gravação do "antes" do limite de luz no rosto (2026-12-20): com Temp/NpcFaceLightOff.flag presente ao entrar
    /// no Play, <see cref="NpcFaceLightCap.Bypass"/> fica ligado (rosto com a luz cheia e luz de diálogo sem ajuste).
    /// </summary>
    [InitializeOnLoad]
    public static class NpcFaceLightBypass
    {
        private const string Flag = "Temp/NpcFaceLightOff.flag";
        // "antes" do desvio de objetos na frente do rosto nos diálogos (DialogueFaceCamera)
        private const string OcclusionFlag = "Temp/DialogueOcclusionOff.flag";
        // "antes" da volta ao ponto de origem depois da conversa livre (NPCInteractable / Act6Morador)
        private const string ReturnHomeFlag = "Temp/NpcReturnHomeOff.flag";

        static NpcFaceLightBypass()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode)
                {
                    NpcFaceLightCap.Bypass = File.Exists(Flag);
                    TheDelivery.Narrative.DialogueFaceCamera.OcclusionBypass = File.Exists(OcclusionFlag);
                    TheDelivery.Interaction.NPCInteractable.ReturnHomeBypass = File.Exists(ReturnHomeFlag);
                    TheDelivery.Act6.Act6Morador.SettleBypass = File.Exists(ReturnHomeFlag);
                }
                else if (s == PlayModeStateChange.ExitingPlayMode)
                {
                    NpcFaceLightCap.Bypass = false;
                    TheDelivery.Narrative.DialogueFaceCamera.OcclusionBypass = false;
                    TheDelivery.Interaction.NPCInteractable.ReturnHomeBypass = false;
                    TheDelivery.Act6.Act6Morador.SettleBypass = false;
                }
            };
            if (EditorApplication.isPlaying) NpcFaceLightCap.Bypass = File.Exists(Flag);
        }
    }
}
