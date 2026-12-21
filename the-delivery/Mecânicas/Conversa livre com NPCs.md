---
tags: [mecanica, narrativa, interacao]
scripts: [NPCInteractable.cs, NpcTalkBank.cs, PlayerInteraction.cs, StreetConversation.cs, NpcTalkSetup.cs, NpcTalkFilm.cs, NpcAudit.cs, ClearIdleRetarget.cs]
---
# Conversa livre com NPCs

(2026-12-20) A Clear pode puxar conversa com alguns NPCs fora do roteiro. Ela mira no NPC e aparece o prompt **[F] Conversar**, o mesmo da [[Interação]] (F interage; Q/E são espiar).

## Como funciona (`NPCInteractable`)
- **Quando o prompt aparece:** só com o mundo calmo:
  - nenhum diálogo na tela;
  - a Clear pode andar e não está escondida;
  - sem pausa, vitrine ou inventário abertos;
  - sem Game Over;
  - nenhum antagonista fora de `Patrol`.
  - Também respeita um tempo de espera entre conversas e só uma conversa por vez.
- **Prioridade do roteiro:**
  - se o mesmo personagem tem uma interação do roteiro disponível, ela vence (`PlayerInteraction.Pick`);
  - um gatilho do roteiro já gasto na frente do NPC não esconde mais o prompt;
  - NPCs hostis e cenas de morte ficam de fora.
- **A conversa usa o mesmo canal dos [[Diálogos (legendas)|diálogos presenciais]]:** close no rosto, texto digitado com clique e a Clear falando como "Você".
  - A Clear fica travada durante a conversa.
  - No fim, ela volta e a rotina do NPC continua.
  - Se aparecer ameaça ou o NPC sumir, a conversa é cortada.
- **O NPC fica no idle, como a Clear** (pedido do usuário). Ele para a atividade e entra no estado `TalkIdle`, que é o **Breathing Idle da Clear assado no esqueleto dele** (`ClearIdleRetarget.BakeFor`, sem Meshy). Ele vira de frente para ela e, no fim, volta ao que fazia.
- **Os [[Pensamentos (voz interna)|lembretes do ato]] esperam a conversa acabar** (`ThoughtSystem.Hold`).
- **Falas:** um banco por NPC (`NpcTalkBank`, `Data/NpcTalk/NpcTalk_*.asset`).
  - A 1ª conversa é sempre a de apresentação.
  - Depois vem uma das outras, sem repetir as últimas.
  - As falas são rascunho para revisão do usuário.

## Quem tem conversa livre
| Ato | NPC | Observação |
|---|---|---|
| [[Ato 1 - A Cafeteria]] | atendente, senhor do café, estudante do fliperama | idle assado; controllers `NpcTalk_*` (atividade + TalkIdle) |
| [[Interlúdio - A Caminhada]] | estivador, lojista, estudante, moça (duplas da rua) | a dupla para; o outro fica escutando; idle assado numa cópia do controller |
| [[Ato 6 - A Estrada]] | morador | só **depois** da conversa do roteiro; ele encosta a vassoura, conversa e volta a varrer |

**De fora:**
- só roteiro: Marina, Jef, o estranho da rua, o entregador, o vizinho, o policial do Ato 7 (que não tem janela livre);
- hostis: Lenin, criatura, killer;
- quem só anda: pedestres, passageiros do ônibus, André e Shadow. Estes podem ganhar o mesmo idle assado depois, sem custo.

## Correções que vieram junto
- **Fliperama da Cafeteria:** a luz da tela (Point, 6,7 no jogo) ficava 17 cm fora da tela, dentro da cabeça do estudante, e o rosto dele estourava de branco. A luz foi para 30 cm dentro da máquina e passou a 2,2.
- **Idle da rua:** o "Idle" original das duplas vira a cabeça até 71° a cada 4 s, e no close parecia que ele olhava para trás. Agora usa o TalkIdle.

## Ferramentas
- **`Temp/NpcTalkSetup.pending`:** monta os bancos e os componentes, assa os idles, corrige o fliperama e salva as cenas. É idempotente.
  - Atenção: se o `RoadConversationSetup` rodar de novo, o controller original volta. Rode o NpcTalkSetup depois.
- **`Temp/NpcAudit.pending`:** auditoria só de leitura dos NPCs. Também aceita `pos Cena nomes...` e `illum Cena x y z` (luz estimada num ponto).
- **Preps de teste:** `npctalkcafe`, `npctalkroad`, `npctalkmorador` (`NpcTalkFilm`, com diagnóstico do olhar).
- **Vídeo:** NPC_ConversaLivre (Drive 1jrcKl6Rz0WcNh6um8cnicSOrnwB-xZqW; Desktop NPC_ConversaLivre_HQ.mp4).
- **Pendência:** o clique da digitação ainda é provisório; a máquina de escrever será gerada quando o ElevenLabs renovar.
- **Não commitado.**

## "Hm?" ao ser chamado (2026-12-20)
- Ao ser chamado, o NPC solta um "Hm?" com voz masculina ou feminina antes de virar para a Clear (`PlayHm`, campo `voice`). Femininas: atendente, lojista, moça. Masculinas: senhor do café, estudantes, estivador, morador.
- Os takes ficam em `Resources/NpcTalkHm` (`Hm_Male_01..03` e `Hm_Female_01..03`), sem repetir o anterior. Foram gerados no ElevenLabs (eleven_v4, "[curious] Hm?") com as vozes mmak (masculina) e Tatiana (feminina), por 78 créditos, numa conta nova. Cada um foi cortado em 0,35 a 0,41 s e nivelado.
- Vídeo: NPC_Hm (Drive 1jkBqlB-RdjH6S1cBq37O0DYFGrYW7mch).

## Volta ao lugar depois da conversa (2026-12-21)
Pedido: "após a interação, eles devem retornar para o ponto de origem, tanto posição quanto rotação".
- **O defeito:** a volta do giro começava com o NPC ainda marcado como "conversando" e se cancelava no primeiro quadro. Ele ficava virado para onde a Clear estava: o senhor do café e o estudante ficavam 50° fora do lugar, e a conversa seguinte já começava torta. O morador do Ato 6 voltava andando para o ponto de varrer, mas varria 132° fora do giro e a 4,8 cm do ponto.
- **Agora** (`NPCInteractable`):
  - A origem (posição e giro, relativos ao pai) é guardada no início da primeira conversa.
  - No fim de cada conversa, o NPC volta suave para a origem, posição e giro juntos. Meia volta leva cerca de 1 s.
  - Durante a conversa, a raiz animada fica desligada (o idle não arrasta o corpo).
  - Se outra conversa começar no meio da volta, a volta é cancelada e a origem continua a mesma, sem erro acumulado.
  - Se algum roteiro mover o NPC de verdade (mais de 2,5 m), a origem é refeita. O diretor também pode chamar `SetHomeHere()`.
- **Morador:** `Act6Morador` guarda o giro de origem. Depois de pegar a vassoura e andar até o ponto de varrer, ele acerta os últimos centímetros e o giro (`SettleHome`). Vale para a conversa do roteiro e para a livre.
- **Medido** (`NpcTalkFilm`, linha "volta:" e "origem:" no log), 2,5 s depois do fim:

| NPC | Antes | Depois |
|---|---|---|
| Senhor do café | 50° fora (e assim na 2ª conversa) | 0 cm, 0° |
| Estudante | 50° fora | 0 cm, 0° |
| Atendente | já estava de frente (0°) | 0 cm, 0° |
| Estivador, Moça (rua) | — | 0 cm, 0° (giraram 25° na conversa) |
| Morador (Ato 6) | 4,8 cm e 132° fora | 0 cm, 0° |

- O "antes" é gravado com `Temp/NpcReturnHomeOff.flag` (desliga a volta).
- Vídeo: NPC_VoltaAoLugar (Drive 14FN22qAJ1ToXGXCVby-x15HOOnzyhn17; Desktop `NPC_VoltaAoLugar_HQ.mp4`). Não commitado.
