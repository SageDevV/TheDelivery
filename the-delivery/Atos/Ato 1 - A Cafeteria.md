---
tags: [ato]
ordem: 1
ato: Ato 1
titulo: A Cafeteria
cena: Cafeteria
enum: Act1 = 1
diretor: Act1Director
status: jogável
anterior: "[[Prólogo - O Pesadelo]]"
proximo: "[[Interlúdio - A Caminhada]]"
mecanica_principal: A conversa (sentar e conversar)
registrado: 2026-11-23
---
# Ato 1 — A Cafeteria

> A Clear acorda numa cafeteria, ainda dentro do pesadelo. Encontra a amiga [[Personagens#Marina|Marina]], conversa, a amiga vai embora e a Clear sai para a rua.

## Mecânica principal: a conversa
[[Diálogos (legendas)]], destravados ao **sentar à mesa** ([[Interação]], `SittableChair`).
É o único ato de vida normal, e a mecânica é banal de propósito: sentar, ouvir, responder. Ela dá ao jogador o cotidiano que vai ser tirado dele depois.

## Lore
A Clear acorda na cafeteria no fim de tarde, ainda abalada: *"Que sonho foi esse... Foi só um sonho."* Ela dormiu estudando para a **prova de algoritmos**.

A amiga **Marina** chega atrasada (o ônibus demorou). Conversam sobre recursão e árvores binárias e combinam revisar juntas no fim de semana. A Marina se despede com um *"Se cuida, tá"*.

Com a cabeça explodindo, a Clear decide ir para casa descansar. É a última conversa normal dela, e a Marina é quem vai ligar no dia seguinte sem ninguém atender (ver o epílogo em [[Ato 4 - A Caçada]]).

## Beats
| # | Beat | O que acontece |
|---|---|---|
| 1 | `Awakening` | Desperta no café (a câmera endireita). O primeiro pensamento é o que sobra do pesadelo |
| 2 | `FreeRoam` | Anda livre; pega o celular da mesa (vitrine de item novo) e, no inventário (I), escolhe o Celular e **Usar** para ligar para a Marina (desde 21/12; ver [[Inventário e itens#Usar itens (2026-12-21)]]) |
| 3 | `MarinaArrives` | A Marina caminha até a mesa (NavMesh) e senta |
| 4 | `Conversation` | Conversa com as duas sentadas |
| 5 | `MarinaLeaves` | A Marina vai embora e some |
| 6 | `ClearLeaves` | A Clear levanta e sai, e começa a transição para a rua |

## Mecânicas em jogo
- [[Interação]]: sentar na cadeira (**F**, `SittableChair`). O diretor lê `IsSeated` para conduzir a conversa.
- [[Diálogos (legendas)]]: a conversa com a Marina.
- [[Pensamentos (voz interna)]]
- [[Música e ambiente sonoro]]: `CafeteriaAmbient` e o vapor do café (`CoffeeSteam`).

## Visual (feito em 25/11/2026)
O café ganhou nome e vida: **Grão do Porto** ("café · desde 1998"). É o mesmo "Porto" do *Diário do Porto* e do *Edifício Porto Sereno*.

| Onde | O que tem |
|---|---|
| Balcão (em U) | Máquina de expresso e moedor, virados para a atendente; caixa (tablet e maquininha), lata de "caixinha" e guardanapos; bolo de cenoura com cobertura (falta uma fatia) e cesta de pão de queijo; xícaras e leiteira. Acima das prateleiras, o letreiro de madeira. Na parede da porta, o **cardápio de giz** ("bolo de cenoura hoje!"). |
| Mesa da Clear | O livro **"Algoritmos e Estruturas de Dados"**, o caderno aberto (em cima do livro) com a **árvore binária** e a **recursão** ("PROVA SEXTA!!", "revisar c/ Marina sáb."), as canetas, o celular e a **mochila** dela no chão. É o assunto da conversa com a Marina. |
| Outras mesas | Centro de mesa (guardanapo, açucareiro, florzinha, plaquinha do Wi-Fi "cafezinho"), xícaras usadas e prato com farelo, guaraná perto do fliperama e o **Diário do Porto** com a manchete *"Moradora do Porto Sereno segue desaparecida"*. |
| Paredes | **Relógio com ponteiros marcando 17h48** (o fim de tarde, e o oposto do relógio sem ponteiros do pesadelo); **mural de recados** com o folheto **"The Delivery — 1º pedido grátis"** (o app que ela usa no Ato 3); prateleira com plantas e sacos de café; neon "café"; ar-condicionado; plantas penduradas; costela-de-adão; cabideiro com guarda-chuva; capacho "BEM-VINDO"; rodapé de madeira. (O letreiro no vidro saiu a pedido.) |

> [!note] Ecos plantados
> - O jornal repete o cartaz da Helena (pesadelo → Cafeteria → portaria do Ato 2), agora por outro meio.
> - O folheto do The Delivery antecipa o app do Ato 3.
> - O relógio que anda contrasta com o do sonho, que não tem ponteiros.

Arquivos:
- `Blender/build_cafe.py`, grupos counter/tables/walls, que geram `Models/Cafe/*`.
- `Editor/CafeteriaFinishSetup.cs`: raiz `CafeteriaFinish`, marcador `Temp/CafeteriaFinishSetup.pending`.
- `Editor/CafeteriaProbe.cs`: diagnóstico. Mapeou o balcão em U e a cadeira da Clear.
- Prep de vídeo `cafeteriatourvideo`. O `cafefullvideo` agora grava em 1080p.

### Xícara do senhor no gole (2026-12-21)
Pedido: "a xícara tá posicionada bem, porém quando o senhor vai tomar o café, a xícara entra na face dele".
- **Causa:** na animação Mixamo do senhor (esqueleto genérico, 8,87 s), a mão leva a borda da xícara à boca por volta de 31% do ciclo e continua subindo. A xícara, presa ao `mixamorig:LeftHand` pelo `BoneAttachment`, escorregava pelo rosto e entrava até **6,8 cm** entre o nariz e os olhos, de 33% a 53% do ciclo.
- **Correção:** `CupFaceGuard` no senhor. Ele roda depois do Animator e antes do `BoneAttachment`.
  - No primeiro toque na faixa da boca, aquele ponto da borda fica **preso ao lábio** durante o gole. A xícara inclina como a animação manda, mas em volta da boca.
  - Quando a animação afasta a xícara, ela se solta em 0,3 s.
  - O que ainda encostar na pele sai para fora.
  - Tudo é feito girando o braço no ombro. A pega na mão não muda e o braço desloca no máximo 5,3 cm, só no gole.
- **Rosto:** mapa de profundidade montado no Editor a partir da malha (9.142 vértices da cabeça; nariz a 13 cm à frente do osso da cabeça; boca a uns 2 cm de altura). Montado por `Editor/CupFaceGuardSetup.cs` (marcador `Temp/CupFaceGuard.pending` ou menu *Ato 1 - Xícara não entra no rosto do senhor*), que salva na cena.
- **Medido:** antes, até 6,8 cm dentro do rosto; depois, 0,0 cm, com a borda a 0–4 mm do lábio do início ao fim do gole.
- **Teste:** prep `oldmancup` (com a correção) e `oldmancup-off` (sem), em `Editor/OldManCupFilm.cs`: perfil e três-quartos de um ciclo inteiro, com log em `Temp/OldManCupFilm.txt`.
- Vídeo: Drive `Ato1_XicaraNaBoca.mp4` (16Ql0KtK5kZsm2Qzt0bAy9uBdCrTAkXVL), Área de Trabalho `Ato1_XicaraNaBoca_HQ.mp4`. Não commitado.

## Como termina
A Clear sai da cafeteria e o `GameManager` carrega a Road: [[Interlúdio - A Caminhada]].

## Arquivos-chave
- `Assets/Scenes/Cafeteria.unity`
- `Scripts/Narrative/Act1Director.cs`, `Scripts/Characters/Marina.cs`, `Scripts/Interaction/SittableChair.cs`

### Diálogo presencial: close no rosto + texto digitado (2026-12-12)
- `DialogueSystem.ShowFaceToFace(dialogue, npc)`: a câmera vai em close no rosto do NPC (`DialogueFaceCamera`, na Main Camera; mistura sobre a pose do jogador, a cadeira e o PlayerController continuam rodando por baixo), a fala é digitada letra por letra (32 letras/s) com um clique a cada 2 letras (pitch ±8%), e no fim a câmera volta suave. O diálogo só termina com a câmera de volta.
- Pensamentos (ThoughtSystem) e diálogos comuns (`Show`/`ShowLines`, ligações) ficam como antes: sem clique, sem câmera.
- Aplicado por enquanto só na conversa da cafeteria (Act1Director.BeatConversation, Marina). Replicar nos outros diálogos presenciais depois da aprovação.
- **PENDÊNCIA:** o clique atual é PROVISÓRIO (cópias do PhoneTap em `Resources/DialogueType`). O som de máquina de escrever escolhido não foi gerado porque o ElevenLabs está com 0 créditos (custo estimado de ~17). Quando houver créditos, gerar, recortar em 6–8 cliques e substituir os arquivos da pasta.
- Teste: prep `act1facetalk` (Act1FaceTalkFilm). Vídeo: Act1_DialogoPresencial_CloseMarina (Drive 12vy7JZSwPqN-fiC2a_0zYOKLQqZgbQwg).
- **Replicado em todos os atos (2026-12-12, aprovado pelo usuário):** texto digitado com clique em TODOS os diálogos (DialogueSystem e a legenda do Ato 6). Close no rosto só nos presenciais: zelador (Ato 2), estranho da rua (Interlúdio), entregador na porta e vizinho (Ato 3), policial do balcão no Ato 7 (`FocusOn(cop, 1.3f, false)`: close médio que aguenta os gestos e não desce abaixo da altura inicial do rosto). Sem close: ligações, rádio, gritos de longe, moradora atrás da cortina, "boa noite" no corredor. O morador do Ato 6 já tinha close próprio. Cabeça baixa (estranho) = câmera desce na normal do rosto. Preps de teste: `act2facetalk`, `roadfacetalk` (FaceTalkAllFilm), `act3momentsvideo`, `act7precinctdoors`. Vídeo: Dialogos_Presenciais_TodosOsAtos (Drive 1SzFPFduHaqWuU5ewVLuodXuMk5NdBo7I).
- **Enquadramento de cinema (2026-12-13):** lente longa (a câmera recua até perto da Clear e fecha o FOV, ~20–25°), regra dos terços (olhos no terço superior, espaço de olhar), NPC vira cabeça e pescoço para a câmera (`DialogueGaze`, até 50°), profundidade de campo Bokeh no rosto, barras de cinema (11%) com a legenda descendo para a barra de baixo, luz de rosto fraca e plano de reação (abre ~30% quando a Clear fala). Policial do Ato 7: `FocusOn(cop, mediumShot: true, allowTilt: false)`, com a câmera 30 cm acima do rosto por cima do balcão. Vídeo: Dialogos_EnquadramentoCinema (Drive 16HJAOWfIjBqxA_WQADaH1_GZaFbcfB1Q).
- **Rodada 3 do enquadramento (2026-12-13):** entrada e saída do close com piscar (preto ~0,1 s); corte seco para o plano de reação (mais aberto, ~22° de lado) quando a Clear fala, e de volta ao close; aproximação lenta durante a fala dele (mais rápida em fala com "..."); ângulo por personagem (`shotAngle`: zelador −5°, vizinho −6°, Lenin −8° e sem olhar para a câmera). Diálogos que faltavam: Lenin no cais do Ato 5 ("Pode usar meu carro.", agora com legenda e close; prep `act5pierfacetalk`) e morador do Ato 6 (o zoom antigo foi trocado pelo close; legenda do Ato 6 desce para a barra). Vídeo: Dialogos_CorteAproximacaoAngulo (Drive 1m8rJRItx7vIzJca1hUo9zCJVgShTAWBI).
- **Entregador na altura dos olhos (2026-12-13):** a regra de "cabeça baixa" (câmera desce para ver o rosto, feita para o estranho) também pegava o entregador e o filmava de baixo; agora o diálogo dele usa `allowTilt: false` (novo parâmetro de `ShowFaceToFace`). O morador do Ato 6 ainda usa a regra. Vídeo: Act3_Entregador_AlturaDosOlhos (Drive 1YDfUacQpViXfldzd65XBoRx6pdDuJd8A).
- **Morador na altura dos olhos (2026-12-14):** mesma correção do entregador (`Focus(morRoot, false, false)` no Act6Director). Vídeo: Act6_Morador_AlturaDosOlhos (Drive 1fUdQY-WZhh5rMPxw-3weQ4QT1Y56d1RY).

### Conversa livre com NPCs (2026-12-20)
- [F] Conversar com a atendente, o senhor do café e o estudante do fliperama, fora do roteiro (ver [[Conversa livre com NPCs]]). Na conversa eles param a atividade e ficam no Breathing Idle da Clear (assado no esqueleto de cada um), de frente para ela.
- O brilho do fliperama saiu de dentro da cabeça do estudante (30 cm para dentro da máquina, intensidade 6,7 → 2,2); o rosto dele não estoura mais.
- Prep `npctalkcafe`. Vídeo: NPC_ConversaLivre (Drive 1jrcKl6Rz0WcNh6um8cnicSOrnwB-xZqW).
