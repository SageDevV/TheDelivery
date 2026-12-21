using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// CONVERSA LIVRE COM NPC (2026-12-20): grava os bancos de falas (Assets/_Project/Data/NpcTalk) e põe o
    /// <see cref="NPCInteractable"/> nos NPCs que podem conversar fora do roteiro. Idempotente (rodar de novo só
    /// reescreve as falas e a configuração). Marcador Temp/NpcTalkSetup.pending → Temp/NpcTalkSetup.txt.
    /// Fora de propósito: hostis (criatura, killer, Lenin), cenas de morte (briga do beco, policiais do Ato 7), e quem só
    /// tem o diálogo do roteiro (Marina, Jef, estranho, entregador, vizinho). Pedestres e passageiros do ônibus só têm o
    /// clipe de andar (sem pose parada), então ficam para quando houver um idle para eles.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcTalkSetup
    {
        private const string Marker = "Temp/NpcTalkSetup.pending";
        private const string Folder = "Assets/_Project/Data/NpcTalk";
        static NpcTalkSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NpcTalkSetup.txt", log.ToString());
        }

        // ------------------------------------------------------------------ quem conversa
        private struct Npc
        {
            public string scene, path, bank;
            public bool medium, tilt, turn, bakeIdle, female;
            public float angle, radius;
        }

        private static readonly Npc[] Npcs =
        {
            // Ato 1 — Cafeteria (os três em pé; na conversa param a atividade e ficam no Breathing Idle da Clear, assado no esqueleto de cada um)
            new Npc { scene = "Cafeteria", path = "_Environment/Exterior/Act1/Cafeteria/_Actors/OldLadyAttendant", bank = "Atendente", female = true, tilt = true, turn = true, bakeIdle = true, radius = 0.4f },
            new Npc { scene = "Cafeteria", path = "_Environment/Exterior/Act1/Cafeteria/_Actors/OldManDrinkingCoffee", bank = "SenhorDoCafe", tilt = true, turn = true, bakeIdle = true, radius = 0.45f },
            new Npc { scene = "Cafeteria", path = "_Environment/Exterior/Act1/Cafeteria/_Actors/StudentPlaying", bank = "EstudanteCafe", tilt = true, turn = true, bakeIdle = true, radius = 0.45f },
            // Interlúdio — duplas da calçada (em pé, gesticulam: plano médio)
            new Npc { scene = "Road", path = "RoadConversations/Conversa_D/NPC8_Estivador", bank = "Estivador", medium = true, tilt = true, turn = true, bakeIdle = true, radius = 0.4f },
            new Npc { scene = "Road", path = "RoadConversations/Conversa_D/NPC9_Lojista", bank = "Lojista", female = true, medium = true, tilt = true, turn = true, bakeIdle = true, radius = 0.4f },
            new Npc { scene = "Road", path = "RoadConversations/Conversa_C/NPC10_Estudante", bank = "EstudanteRua", medium = true, tilt = true, turn = true, bakeIdle = true, radius = 0.4f },
            new Npc { scene = "Road", path = "RoadConversations/Conversa_C/NPC11_Moca", bank = "Moca", female = true, medium = true, tilt = true, turn = true, bakeIdle = true, radius = 0.4f },
            // Ato 6 — morador da casa 7, depois da conversa do roteiro (altura dos olhos: sem inclinar, corte no alto da cabeça mantido)
            new Npc { scene = "Highway", path = "Highway_Greybox/Condominio_Mirante/Casas/Casa_7/Morador", bank = "Morador", tilt = false, turn = false, radius = 0.6f },
        };

        // ------------------------------------------------------------------ as falas
        private static DialogueData.Line L(string who, string text) => new DialogueData.Line { speaker = who, text = text };
        private static NpcTalkBank.Exchange X(params DialogueData.Line[] lines) => new NpcTalkBank.Exchange { lines = lines };
        private const string Voce = "Você";

        private static Dictionary<string, NpcTalkBank.Exchange[]> Banks()
        {
            const string at = "Atendente", sr = "Senhor", es = "Estudante", ev = "Estivador", lj = "Lojista", mc = "Moça", mo = "Morador";
            return new Dictionary<string, NpcTalkBank.Exchange[]>
            {
                ["Atendente"] = new[]
                {
                    X(L(at, "Acordou, querida? Você apagou em cima dos livros."), L(Voce, "Desculpa... dormi muito?"), L(at, "Uma horinha. Não tive coragem de te chamar.")),
                    X(L(at, "Quer mais um café? Esse aí já esfriou faz tempo."), L(Voce, "Tô bem, obrigada."), L(at, "Depois das seis eu fecho. Ninguém fica na rua até tarde mais.")),
                    X(L(Voce, "Tá vazio hoje."), L(at, "Desde que aquela moça sumiu, o pessoal vai pra casa cedo."), L(at, "Saiu no jornal de hoje.")),
                    X(L(at, "Esses aplicativos de entrega acabaram com o meu movimento."), L(at, "Agora todo mundo pede tudo pelo celular. Nem sai mais de casa."), L(Voce, "É... é prático."), L(at, "Prático. Até o dia em que bate na porta quem você não chamou.")),
                },
                ["SenhorDoCafe"] = new[]
                {
                    X(L(sr, "Boa tarde, mocinha."), L(Voce, "Boa tarde."), L(sr, "Estudando até cair no sono, hein? Eu também era assim.")),
                    X(L(sr, "Quarenta anos tomando café nessa mesma mesa."), L(sr, "O bairro mudou. As pessoas não se olham mais na rua.")),
                    X(L(Voce, "Tudo bem com o senhor?"), L(sr, "Tudo. Só não gosto de voltar pra casa depois que escurece."), L(sr, "Você também não devia.")),
                    X(L(sr, "Minha neta pede comida pelo celular todo santo dia."), L(sr, "Eu sempre falo: não abre a porta pra quem você não conhece.")),
                },
                ["EstudanteCafe"] = new[]
                {
                    X(L(es, "Ei... cê não é da turma de algoritmos?"), L(Voce, "Sou. Vai fazer a prova também?"), L(es, "Vou. Vou reprovar, mas vou.")),
                    X(L(es, "Shh, peraí... última fase."), L(es, "...morri. De novo.")),
                    X(L(Voce, "O que você tá jogando?"), L(es, "Um de terror. Você corre, se esconde..."), L(es, "E no fim ele sempre te acha.")),
                    X(L(es, "Cê viu no grupo? Tão dizendo que adiaram a prova."), L(Voce, "Sério?"), L(es, "Não. Mas seria bom, né?")),
                },
                ["Estivador"] = new[]
                {
                    X(L(ev, "Vai pra casa, moça? Vai logo, que já tá escurecendo."), L(Voce, "Por quê? Aconteceu alguma coisa?"), L(ev, "Nada. Ainda.")),
                    X(L(ev, "No porto mandaram todo mundo embora mais cedo hoje."), L(ev, "Ninguém explicou nada. Só mandaram.")),
                    X(L(Voce, "Tá tudo tão vazio..."), L(ev, "De noite fica pior. Até o ônibus para de passar.")),
                },
                ["Lojista"] = new[]
                {
                    X(L(lj, "Já vou fechar, querida. Hoje não abro depois das sete."), L(Voce, "Tão cedo?"), L(lj, "Do jeito que as coisas andam? Cedo é o que dá.")),
                    X(L(lj, "Colaram cartaz de desaparecida no meu poste de novo."), L(lj, "Mais uma moça. E polícia que é bom, nada.")),
                    X(L(lj, "Cuidado com quem puxa conversa no caminho."), L(lj, "Tem gente que só quer saber onde você mora.")),
                },
                ["EstudanteRua"] = new[]
                {
                    X(L(es, "Ô, licença... cê sabe se o ônibus ainda tá passando?"), L(Voce, "Acho que sim. Passou um faz pouco tempo."), L(es, "Ainda bem. A pé eu não volto, não.")),
                    X(L(es, "Minha mãe já ligou três vezes pra saber onde eu tô."), L(es, "Desde aquela notícia ela não dorme direito.")),
                    X(L(Voce, "Vocês moram aqui perto?"), L(es, "Ela mora. Hoje eu durmo lá, que é mais perto que a minha casa.")),
                },
                ["Moca"] = new[]
                {
                    X(L(mc, "Desculpa, eu tava no telefone... tudo bem?"), L(Voce, "Tudo. Só passando."), L(mc, "Vai com cuidado. Essa rua apaga cedo.")),
                    X(L(mc, "Meu namorado faz entrega pra um desses aplicativos."), L(mc, "Ele diz que tem pedido que fica rodando a noite inteira. Endereço que ninguém aceita.")),
                    X(L(mc, "Você tá voltando sozinha?"), L(Voce, "Tô. Moro aqui perto."), L(mc, "Manda mensagem pra alguém quando chegar. Sério.")),
                },
                ["Morador"] = new[]
                {
                    X(L(mo, "Ainda aqui, moça? A trilha da torre sai pelos fundos."), L(Voce, "Já vou. Só queria agradecer."), L(mo, "Agradece chegando inteira lá em cima.")),
                    X(L(mo, "Isso aqui já foi cheio de gente. Depois que abriram a estrada nova, foi todo mundo embora."), L(mo, "Ficou eu e uma senhora lá no fundo. Ela não abre pra ninguém.")),
                    X(L(Voce, "O senhor viu alguém passar na estrada hoje?"), L(mo, "Só uma camionete. Devagar, de farol apagado."), L(mo, "Não gostei. Fecha o portão quando sair.")),
                    X(L(mo, "A vila velha lá embaixo tá abandonada faz anos."), L(mo, "Se puder, não passa por lá. Nem de dia.")),
                },
            };
        }

        // ------------------------------------------------------------------ execução
        private static void Run(StringBuilder log)
        {
            if (!AssetDatabase.IsValidFolder(Folder))
            {
                if (!AssetDatabase.IsValidFolder("Assets/_Project/Data")) AssetDatabase.CreateFolder("Assets/_Project", "Data");
                AssetDatabase.CreateFolder("Assets/_Project/Data", "NpcTalk");
            }
            var banks = new Dictionary<string, NpcTalkBank>();
            foreach (var kv in Banks())
            {
                string path = $"{Folder}/NpcTalk_{kv.Key}.asset";
                var bank = AssetDatabase.LoadAssetAtPath<NpcTalkBank>(path);
                if (bank == null) { bank = ScriptableObject.CreateInstance<NpcTalkBank>(); AssetDatabase.CreateAsset(bank, path); }
                bank.Set(kv.Value, 4f, 2);
                EditorUtility.SetDirty(bank);
                banks[kv.Key] = bank;
                int lines = 0; foreach (var x in kv.Value) lines += x.lines.Length;
                log.AppendLine($"banco {kv.Key}: {kv.Value.Length} trocas, {lines} falas");
            }
            AssetDatabase.SaveAssets();

            var byScene = new Dictionary<string, List<Npc>>();
            foreach (var n in Npcs) { if (!byScene.TryGetValue(n.scene, out var l)) byScene[n.scene] = l = new List<Npc>(); l.Add(n); }
            foreach (var kv in byScene)
            {
                string path = $"Assets/Scenes/{kv.Key}.unity";
                var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(path);
                bool wasLoaded = existing.isLoaded;
                var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
                if (wasLoaded && scene.isDirty) { log.AppendLine($"PULEI {kv.Key}: aberta no Editor com mudanças não salvas"); continue; }
                try
                {
                    foreach (var n in kv.Value)
                    {
                        var t = Find(scene, n.path);
                        if (t == null) { log.AppendLine($"NÃO ACHEI {kv.Key}:{n.path}"); continue; }
                        var npc = t.GetComponent<NPCInteractable>();
                        bool added = npc == null;
                        if (added) npc = t.gameObject.AddComponent<NPCInteractable>();
                        string idle = n.bakeIdle ? WireIdle(t, log) : "";
                        npc.Configure(banks[n.bank], n.medium, n.tilt, n.angle, n.turn, n.radius, idle, n.female ? NpcVoice.Female : NpcVoice.Male);
                        EditorUtility.SetDirty(npc);
                        log.AppendLine($"{(added ? "+" : "=")} {kv.Key}: {t.name} ← NpcTalk_{n.bank} (plano {(n.medium ? "médio" : "close")}, voz {(n.female ? "feminina" : "masculina")}, {(n.turn ? "vira para ela" : "corpo parado")})");
                    }
                    if (kv.Key == "Cafeteria") FixArcadeGlow(scene, log);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    log.AppendLine($"cena {kv.Key} salva");
                }
                finally
                {
                    if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
                }
            }
        }

        /// <summary>O brilho do fliperama (Point 6,7 no jogo, via TVScreen) ficava 17 cm FORA da tela, dentro da cabeça do estudante
        /// que joga: o rosto dele estourava de branco (no jogo e no close da conversa) — medido 16,5 (I/d²) contra ~0,4 das luzes da sala.
        /// Vai para 30 cm dentro da máquina e a intensidade de jogo cai para 2,2 (rosto dele ≈ 5, como a atendente sob a luz do balcão).</summary>
        private const float ArcadeGlowIntensity = 2.2f;

        private static void FixArcadeGlow(UnityEngine.SceneManagement.Scene scene, StringBuilder log)
        {
            var cab = Find(scene, "_Environment/Exterior/Act1/Cafeteria/ArcadeCabinet_01");
            var glow = cab != null ? cab.Find("TV_Glow") : null;
            var r = cab != null ? cab.GetComponentInChildren<Renderer>() : null;
            if (glow == null || r == null) { log.AppendLine("fliperama: TV_Glow não achado"); return; }
            Vector3 f = cab.forward;
            float half = Vector3.Dot(r.bounds.extents, new Vector3(Mathf.Abs(f.x), Mathf.Abs(f.y), Mathf.Abs(f.z)));
            Vector3 front = r.bounds.center + f * half;
            float outside = Vector3.Dot(glow.position - front, f);
            if (outside <= -0.28f) log.AppendLine($"fliperama: brilho já dentro da máquina ({-outside * 100f:0} cm)");
            else
            {
                glow.position -= f * (outside + 0.30f);
                EditorUtility.SetDirty(glow);
                log.AppendLine($"fliperama: brilho de {outside * 100f:0} cm da tela → 30 cm dentro da máquina");
            }
            var tv = cab.GetComponents<MonoBehaviour>().FirstOrDefault(m => m != null && m.GetType().Name == "TVScreen");
            if (tv == null) { log.AppendLine("fliperama: TVScreen não achado"); return; }
            var so = new SerializedObject(tv);
            var p = so.FindProperty("tvLightIntensity");
            if (p == null) { log.AppendLine("fliperama: tvLightIntensity não achado"); return; }
            if (p.floatValue <= ArcadeGlowIntensity + 0.001f) { log.AppendLine($"fliperama: intensidade já {p.floatValue:0.##}"); return; }
            log.AppendLine($"fliperama: intensidade no jogo {p.floatValue:0.##} → {ArcadeGlowIntensity:0.##}");
            p.floatValue = ArcadeGlowIntensity;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private const string IdleState = "TalkIdle";

        /// <summary>(2026-12-20, pedido: "o NPC deve estar em idle assim como o protagonista") Assa o Breathing Idle da Clear no
        /// esqueleto do NPC (<see cref="ClearIdleRetarget.BakeFor"/>) e troca o controller dele por uma cópia com o estado "TalkIdle" a mais (a
        /// atividade de sempre continua o padrão). O controller e o FBX originais não mudam. Devolve o nome do estado ("" se falhou).</summary>
        private static string WireIdle(Transform t, StringBuilder log)
        {
            var anim = t.GetComponent<Animator>();
            if (anim == null || anim.runtimeAnimatorController == null) { log.AppendLine($"  {t.name}: sem Animator/controller"); return ""; }
            string fbx = anim.avatar != null ? AssetDatabase.GetAssetPath(anim.avatar) : PrefabUtility.GetPrefabAssetPathOfNearestInstanceRoot(t.gameObject);
            if (string.IsNullOrEmpty(fbx) || !fbx.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase)) { log.AppendLine($"  {t.name}: FBX não achado ({fbx})"); return ""; }
            const string animDir = "Assets/_Project/Animation/NpcTalk";
            if (!AssetDatabase.IsValidFolder(animDir)) AssetDatabase.CreateFolder("Assets/_Project/Animation", "NpcTalk");
            string clipPath = $"{animDir}/{t.name}_BreathingIdle.anim";
            var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (clip == null)
            {
                var bakeLog = new StringBuilder();
                clip = ClearIdleRetarget.BakeFor(fbx, clipPath, t.name + "_BreathingIdle", bakeLog);
                File.WriteAllText($"Temp/NpcIdleBake_{t.name}.txt", bakeLog.ToString());
                if (clip == null) { log.AppendLine($"  {t.name}: ERRO ao assar o idle (Temp/NpcIdleBake_{t.name}.txt)"); return ""; }
                log.AppendLine($"  {t.name}: idle assado de {fbx} → {clipPath} ({clip.length:0.0}s)");
            }
            // O controller: o NpcTalk_<nome> nosso (só garante o TalkIdle) ou uma CÓPIA do original com o TalkIdle a mais —
            // o original (às vezes dividido entre NPCs, ex.: as duplas da rua) não muda. Os outros estados continuam iguais.
            var cur = anim.runtimeAnimatorController as UnityEditor.Animations.AnimatorController;
            if (cur == null || cur.layers.Length == 0) { log.AppendLine($"  {t.name}: controller não editável"); return ""; }
            string ctrlPath = $"Assets/_Project/Animation/Controllers/NpcTalk_{t.name}.controller";
            UnityEditor.Animations.AnimatorController ctrl;
            if (AssetDatabase.GetAssetPath(cur) == ctrlPath) ctrl = cur;
            else
            {
                AssetDatabase.DeleteAsset(ctrlPath);
                if (!AssetDatabase.CopyAsset(AssetDatabase.GetAssetPath(cur), ctrlPath)) { log.AppendLine($"  {t.name}: falha ao copiar o controller"); return ""; }
                ctrl = AssetDatabase.LoadAssetAtPath<UnityEditor.Animations.AnimatorController>(ctrlPath);
            }
            var root = ctrl.layers[0].stateMachine;
            var idle = root.states.Select(s => s.state).FirstOrDefault(s => s.name == IdleState);
            if (idle == null) idle = root.AddState(IdleState);
            idle.motion = clip;
            EditorUtility.SetDirty(ctrl);
            AssetDatabase.SaveAssets();
            anim.runtimeAnimatorController = ctrl;
            EditorUtility.SetDirty(anim);
            log.AppendLine($"  {t.name}: controller {ctrlPath} ({string.Join(" + ", root.states.Select(s => s.state.name))})");
            return IdleState;
        }

        private static Transform Find(UnityEngine.SceneManagement.Scene scene, string path)
        {
            string[] parts = path.Split('/');
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name != parts[0]) continue;
                Transform t = root.transform;
                for (int i = 1; i < parts.Length && t != null; i++) t = t.Find(parts[i]);
                if (t != null) return t;
            }
            return null;
        }
    }
}
