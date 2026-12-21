---
tags: [mecanica, narrativa]
scripts: [DialogueData.cs, DialogueSystem.cs]
---
# Diálogos (legendas)

As falas **dos outros personagens** aparecem como legenda de cinema no rodapé, no formato "Nome: fala", uma de cada vez, com tempo proporcional ao tamanho do texto.

- `DialogueData`: o roteiro da conversa.
- `DialogueSystem`: um singleton de cena que coexiste com os [[Pensamentos (voz interna)]].
- Há vozes geradas (ElevenLabs) em momentos-chave, como o chamado do Leaning.

## Conversas do jogo
| Personagem | Ato |
|---|---|
| [[Personagens#Marina|Marina]] | [[Ato 1 - A Cafeteria]] |
| [[Personagens#Leaning|Leaning]] | [[Interlúdio - A Caminhada]] |
| [[Personagens#Zelador|Zelador]] | [[Ato 2 - A Recepção]] |
| [[Personagens#Entregador|Entregador]] e [[Personagens#Vizinho|vizinho]] | [[Ato 3 - O Apartamento]] |

## Nada na frente do NPC no close (2026-12-20/21)
Pedido: "em alguns takes de diálogo, objetos acabam obstruindo a visão ao NPC".

**Como era:** o close testava um único raio contra colisores. Objeto sem colisor (máquina, prateleira, luminária), coisa na beira do quadro e pessoas (o par da conversa) passavam despercebidos.

**Como ficou** (`DialogueFaceCamera`):
- **No corte** (escondido no preto do piscar), o plano candidato é renderizado em 160×90 três vezes: o NPC sozinho, pintado de magenta; a cena com ele; e só o que fica a mais de 30 cm à frente dele. Daí saem três números: rosto visível, corpo visível e fração do quadro com alguma coisa na frente. Um plano limpo tem rosto ≥98%, corpo ≥93% e frente ≤6%.
- **Se não estiver limpo**, primeiro **gira** em volta do rosto (±15/30/45°, também 20 cm mais alto) mantendo a lente longa. Só então **aproxima** 25 cm por vez: perto demais, a lente abre e deforma o rosto. O plano de reação (Clear falando) faz o mesmo.
- **Durante o plano**, a cada 0,75 s, mede de novo. Se piorar em duas medidas seguidas (alguém passou, o NPC se levantou), faz um novo corte com piscar, no máximo um a cada 3 s.
- **Nada do Player aparece no close:** a câmera do close é a do jogador deslocada, e o que está preso nela ou no Player vinha junto. Agora tudo isso vira só sombra.
- **A câmera não entra em parede:** se algo sólido fica entre o rosto e a câmera no meio do plano (o NPC se mexeu e ela foi junto), ela se aproxima na hora até ficar na frente do obstáculo, e volta devagar quando o caminho libera. Isso aconteceu com o vizinho do Ato 3, na porta dele.
- O log `[DialogueFaceCamera]` do Editor mostra cada decisão. A flag `Temp/DialogueOcclusionOff.flag` desliga tudo (para gravar o "antes").

**Casos encontrados:**
| Take | Antes | Depois |
|---|---|---|
| Estudante (Cafeteria), reação | fliperama cobrindo (rosto 66% no corte e 0% no meio da fala) | gira +15° no corte, limpo |
| Moça (rua), close e reação | ombro do parceiro, 30–35% do quadro | gira −15°, limpo |
| Entregador (Ato 3), reação | batente, 33% do quadro | +22° a 1,10 m, limpo |
| Vizinho (Ato 3), reação | batente da porta, 38% do quadro | lado limpo (+22°); a câmera não entra mais na parede quando ele se mexe |
| Marina (Ato 1), ao se levantar | notebook e cadeira na frente (rosto até 78%) | nada cobre |

**Gravações de evidência:** o gravador (`DemoFrameRecorder`) agora desenha a interface POR CIMA do quadro pronto, como no jogo. Antes, ela entrava antes do pós-processamento: o desfoque borrava a legenda e a cabeça "furava" a faixa preta de cima. A legenda passou a ser ancorada no centro da faixa de baixo; antes, a 2ª linha caía fora do quadro só nas gravações.
- **Vídeo:** NPC_DialogoSemObstrucao (chat, Drive, Desktop `NPC_DialogoSemObstrucao_HQ.mp4`).
