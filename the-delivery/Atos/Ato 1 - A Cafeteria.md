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
| 2b | `WaitForMarina` | **Espera livre** (22/12): depois de desligar, a Clear anda à vontade pela cafeteria até a Marina chegar (75 s); não precisa ficar parada na mesa. Ver [[#Ajuste: espera livre pela Marina (2026-12-22)]] |
| 3 | `MarinaArrives` | A Marina caminha até a mesa (NavMesh) e senta. Se a Clear não estiver sentada, o pensamento "A Marina chegou. Vou sentar com ela." a chama de volta |
| 4 | `Conversation` | As duas sentadas. Com o estudo (desde 22/12), só o **cumprimento**: "Oi! Desculpa o atraso...", "Tava só revisando... acabei cochilando", e a Marina chama: "Então bora estudar um pouco. Pega suas anotações aí" |
| 4b | `Study` | **O estudo** (22/12): [F] "Pegar as anotações" (vitrine de item novo + inventário), ela lê com a Marina escrevendo do outro lado, vira a folha, olha a amiga, e a tela escurece em **"30 minutos depois"**: o relógio vai a 18h18 e a luz de fora baixa. Depois vem o resto da conversa (a prova, a recursão, o fim de semana). Ver [[#O estudo das duas (2026-12-22)]] |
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
| Mesa da Clear | O livro **"Algoritmos e Estruturas de Dados"**, o caderno aberto (em cima do livro) com a **árvore binária** e a **recursão** ("PROVA SEXTA!!", "revisar c/ Marina sáb."), as canetas e o celular (a mochila saiu da cena em 23/12/2026). É o assunto da conversa com a Marina. |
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

### O estudo das duas (2026-12-22)
Pedido: "quando a clear chega, inicialmente ambas devem estudar um pouco. então a clear deve pegar as anotações e ler por meia hora junto com a marina". Escolhas do usuário: o estudo vem **depois do cumprimento**, a leitura começa **automaticamente ao pegar**, a meia hora passa com **fade + cartela + relógio**, e os sons vêm do **ElevenLabs**.

**Fluxo (beat `Study`, entre `Conversation` e `MarinaLeaves`):**
1. Cumprimento presencial (`Dialogue_Act1-Greeting`, 3 falas). Termina com a Marina: "Então bora estudar um pouco. Pega suas anotações aí que eu pego as minhas."
2. A câmera olha o caderno e aparece [F] "Pegar as anotações".
   - Pegar abre a vitrine de item novo e põe o item no inventário (`notes_cafe`, "Anotações": "O caderno de algoritmos: a árvore binária, a recursão e, em vermelho, PROVA SEXTA!!").
   - Por trás da vitrine:
     - o notebook (`Laptop`) vai para a mochila (fica escondido);
     - a xícara da Marina sai da frente dela;
     - o caderno da Clear abre na frente dela.
3. **Leitura:**
   - os braços da Clear entram com as mãos apoiadas no caderno e o tronco inclina sobre a mesa;
   - do outro lado, a Marina escreve no caderno dela com a caneta na mão, linha por linha, com o som de caneta;
   - a Clear vira a folha (a mão direita acompanha a ponta), lê, levanta os olhos para a amiga e volta a ler.
   - Durante a leitura, o [F] "Levantar" da cadeira fica desligado.
4. **"30 minutos depois":**
   - fade e cartela;
   - o relógio de parede vai de 17h48 para 18h18;
   - `Light_Window` e `Light_AmbientRed` baixam para 72%;
   - na volta da tela, o caderno da Clear continua aberto na página virada, sem as mãos; ela o guarda quando levanta para ir embora (`ClearPacksUp`).
5. O resto da conversa (`Dialogue_Act1-1`). Agora abre com "Ufa... meia hora e minha cabeça já tá fritando." e segue com a prova, a recursão e o fim de semana. Depois, a saída da Marina, como antes.
   - Na saída, a Marina guarda caderno e caneta (`MarinaPacksUp`).
   - Se o jogador pular beats, `ApplyAfterStudy` deixa a mesa no estado de depois do estudo.

**Corpo e mãos (decisões):**
- A IK humanoide da Unity deixava as palmas para cima e a caneta 24 cm fora do papel. Ela foi trocada por **IK própria por osso** (`ArmIK`):
  - dois ossos analíticos;
  - torção dividida entre mão e antebraço;
  - inclinação sentada que gira o quadril e devolve as coxas.
  - Na Marina ficou só o LookAt humanoide da cabeça.
- **A Clear não tem ossos de dedo** (Clear.fbx é Generic).
  - A leitura usa uma cópia com avatar humanoide montado no Editor (`ClearSeatedAvatar`, `ClearSeatedStudy.controller`).
  - A cabeça fica invisível, já que a câmera está nos olhos dela.
  - Só os braços são desenhados (`ClearReaderArms_0.asset`, os triângulos 97% presos a braço, antebraço e mão: 3.270 de 15.356). Com o tronco inteiro, o moletom esticava como asas.
  - O material dos braços desenha os dois lados (`ClearReaderArms_Clear_Mat.mat`, Render Face Both). A câmera fica rente aos braços, e sem o avesso a manga vista por dentro virava buracos com fios.
  - As mãos ficam **apoiadas** no caderno, palma para baixo.
  - Os braços partem da pose de bind do modelo, e não da animação sentada, porque o retarget torcia o antebraço.
  - Na cópia dos braços, os vértices do punho que ficam atrás do pulso passam da mão para o antebraço (390 vértices), e a torção vai quase toda para a mão (`forearmShare` 0,15). Assim o punho não estica em pontas. Com o material de dois lados, não sobram fios.
  - Virada da folha: a mão pega a ponta, levanta e solta a folha no meio do caminho. Seguir a ponta até a outra página contorcia o braço e virava uma fita.
- **A Marina** (Mixamo, com dedos):
  - a cadeira dela fica longe da mesa, então ela chega o quadril 11 cm para a frente e inclina 28° (55% no quadril);
  - os dedos fecham na caneta (curl 22/48/56/60);
  - a ponta da caneta encosta no papel com **erro de 0,0 mm**, medido no prep `cafestudypose`.
- Meia hora = tempo de jogo (o fade). Ela não fica 30 minutos reais lendo.

**Sons (ElevenLabs, 40 créditos):**
- `SoundEffects/CafeStudy_PageFlip.wav`: take page1, 1,85–3,0 s, −24,9 LUFS.
- `CafeStudy_PenLoop.wav`: take pen2, loop de 3 s, −25,6 LUFS.
- O ambiente do café fica em −11,8 LUFS, então os dois sons ficam embaixo dele.
- Foram escolhidos por métrica. As outras tomadas estão no vídeo de audição e podem ser trocadas.

**Arquivos:**
- `Blender/build_cafe.py`: o grupo study gera `Models/Cafe/Study.fbx` (relógio de parede com ponteiros, folha que vira, caderno e caneta da Marina, material `Study_Mat`).
- `Scripts/Narrative/`:
  - `CafeStudySession.cs`: o fluxo do beat;
  - `CafeSeatedReaderIK.cs`: os braços da Clear;
  - `CafeWritingIK.cs`: a escrita da Marina;
  - `ArmIK.cs`;
  - `CafeClock.cs`.
- `Act1Director.cs`: o beat `Study = 8`, mais `greetingDialogue` e `studySession`.
- `JourneyItems.cs` (`notes_cafe`) e `ItemJourneyPrefabs.cs` (prefab da vitrine).
- `Editor/CafeStudySetup.cs`: monta a raiz `CafeStudy` na Cafeteria e salva a cena. É idempotente, com marcador `Temp/CafeStudySetup.pending`.
- `Editor/CafeStudyShots.cs`: fotos estáticas do layout (marcador `Temp/CafeStudyShots.pending`).
- `Editor/CafeStudyPoseShots.cs`: prep `cafestudypose`. Põe as duas na pose, tira 6 fotos e mede.
- `Editor/CafeStudyDemo.cs`: prep `cafestudyvideo`. Grava o fluxo inteiro, com log em `Temp/DemoFrames/study.txt`.
- Vídeo: Drive `Ato1_EstudoNaCafeteria.mp4` (1umQ1n6wplTJlQC-9pxxJ9v7uEXP9OnP-), Área de Trabalho `Ato1_EstudoNaCafeteria_HQ.mp4`. Não commitado.

#### Ajuste: câmera no braço e estudo mais longo (2026-12-22)
Retorno do usuário: "a câmera não está bem posicionada na clear durante a cutscene de estudar. É possível ver dentro do modelo do braço da clear... o estudo deve durar mais tempo de gameplay". Escolhas: **cutscene mais longa** (continua automática, cerca de 1 minuto) e **poucas falas**, só legenda, sem close.

**A câmera dentro do braço:**
- Causa medida: o plano de corte da câmera do jogador é 0,3 m. A manga chegava a 0,149 m dos olhos, então 159 vértices ficavam atrás do corte e a câmera via o braço por dentro.
- Correção:
  - durante a leitura o corte cai para 0,02 m (`readingNearClip` no `CafeSeatedReaderIK`) e volta ao valor antigo no fim;
  - o pescoço recua: `neckFromCamera` (0, −0,13, −0,17) e inclinação 8°.
- Medido no prep `cafestudypose`: **0 vértices atrás do corte**, manga mais perto a 0,156 m e cotovelos fora da tela.

**A cutscene longa (cerca de 1 min, `CafeStudySession.Run`):**
1. Lê a 1ª página, vira a **folha 1** e lê.
2. A Marina fala sozinha: "Pilha é LIFO, fila é FIFO... tá, isso eu já sei." A Clear levanta os olhos para ela.
3. **O gole de café**:
   - a Marina solta a caneta no caderno, pega a xícara pela alça, endireita o tronco e bebe com a borda no lábio;
   - depois devolve a xícara ao pires e pega a caneta de novo;
   - a Clear olha a amiga beber. Fala: "Preciso de mais café pra aguentar essa matéria."
4. Vira a **folha 2**, lê e **olha a rua pela janela** (um ponto lá fora, ao lado da Marina, `WindowFocus`).
5. **A Marina se espreguiça**: braços acima da cabeça, tronco para trás, olhar para cima. Fala: "Ai, minhas costas... Mais um pouquinho e a gente para."
6. Vira a **folha 3** (a última página: recursão e PROVA SEXTA!!), lê, e vem o "30 minutos depois".

**Peças novas:**
- **Duas folhas soltas** a mais no caderno (`build_cafe.py`, atlas do estudo agora em 2048):
  - `FlipSheet2`: ordenação na frente; fila/pilha e um grafo no verso;
  - `FlipSheet3`: tabela hash na frente; árvore balanceada e "perguntar p/ Marina: rotação dupla??" no verso.
  - As folhas trocam de pilha ao virar: a 1ª a virar fica por baixo na esquerda.
  - Os círculos do grafo são traço chato (o anel em 3D atravessava a folha).
- **A xícara da Marina**:
  - a malha da Meshy (uma peça só) é cortada a 25% da altura em **corpo** e **pires**, com tampa nos dois cortes (`MarinaCupBody.asset` e `MarinaCupSaucer.asset`, filhos `CupBody`/`CupSaucer`);
  - o vapor vai junto com o corpo;
  - durante o estudo ela fica à direita da Marina, com a alça para a direita: o lugar antigo estava fora do alcance do braço dela, e o primeiro lugar novo caía fora da borda da mesa;
  - o setup confere a borda da mesa e o caderno dela (pires a 3,5 cm da borda).
- **A boca da Marina** é medida pelo perfil do rosto no setup e guardada como deslocamento do osso da cabeça (`mouthOffset`). A borda da xícara encosta no lábio (0 mm, medido).
- `CafeWritingIK`: as pausas `PlaySip()` e `PlayStretch()`. Também `EndPause()`, que deixa xícara e caneta no lugar se o jogador pular o estudo, e `DebugFreeze` para as fotos.

**Conferido:**
- `cafestudypose` agora tira fotos congeladas do gole (pegada, subida e no lábio), do espreguiçar, das 4 aberturas do caderno e da janela.
- No `cafestudyvideo` (log em `study.txt`), a leitura vai de 24,7 s a 88,3 s:

| Momento | Tempo |
|---|---|
| Folha 1 | 32,7 s |
| Fala 1 | 38,1 s |
| Gole | 47,2–53,6 s |
| Fala 2 | 53,6 s |
| Folha 2 | 57,8 s |
| Espreguiçar | 73,5–78,5 s |
| Fala 3 | 74,4 s |
| Folha 3 | 81,1 s |

- O corte da câmera fica em 0,02 m na leitura e volta a 0,3 m no fim.
- Vídeo: Drive `Ato1_EstudoNaCafeteria_v2.mp4` (1UsVKRLOOZheHrmr3ZR8aJsgDBZxzGNnF), Área de Trabalho `Ato1_EstudoNaCafeteria_v2_HQ.mp4`. Não commitado.

#### Ajuste: braços naturais na leitura (2026-12-22)
Retorno do usuário: "Os braços da clear durante a cutscene ainda não estão naturais".

**Causa (medida):**
- Ombro→pulso dava 0,445 m, exatamente braço + antebraço (0,202 + 0,243): os dois braços iam **totalmente esticados**. Mesmo assim as mãos ficavam 8 a 16 cm antes do ponto de apoio.
- A cadeira da Clear fica longe da mesa: a borda estava 36 cm à frente do ombro, e o caderno a 53 cm.

**Correção (`CafeSeatedReaderIK`):**
- Ao ler, ela **chega o corpo 10 cm para a frente** na cadeira (`scoot`) e se inclina 14° sobre o caderno. A câmera vai junto, como quem se debruça.
- O cotovelo dobra **a partir do ombro**, aberto e um pouco abaixo (`elbowHint` 0,40 / −0,18 / 0,05). Os antebraços deitam na mesa e entram na diagonal pelos cantos de baixo da tela.
- **Limite de alcance** de 80% do braço (`maxReach`): se o apoio fica longe, a mão vem para trás. Braço esticado não é pose de quem lê.
- As mãos ficam na **parte de baixo das páginas**, como quem segura o caderno aberto, sem cobrir o texto. A esquerda segura a borda de fora; a direita fica perto do canto que vira.
- Vida:
  - respiração lenta (±0,35°);
  - a mão direita anda devagar pela página (1,2 cm) e a esquerda se acomoda;
  - ao olhar para a Marina ou para a rua, o tronco endireita um pouco (`Upright`).
- O corpo agora senta pela **frente da cadeira** (`seatPoint`), não pela direção do olhar no instante em que a leitura começa. Na gravação o olhar ainda estava no caderno de cima do livro, à direita, e o corpo inteiro girava ~25°.
- O olhar da sessão recalcula o alvo a cada quadro, porque os olhos andam quando ela se debruça.

**Medido no `cafestudypose`** (agora começando com o olhar de lado, como no jogo):
- cotovelos a 81° (esquerdo) e 106° (direito);
- alcance usado de 66% e 80%;
- 0 vértices atrás do corte da câmera;
- a manga dentro do tampo caiu de 43 para 19 vértices, na borda da mesa e fora da vista.

- Vídeo: Drive `Ato1_EstudoNaCafeteria_v3.mp4` (1uFlRAiGVOv4bxX5UNgDatVqGe6WOQMa4), Área de Trabalho `Ato1_EstudoNaCafeteria_v3_HQ.mp4`. Não commitado.

#### Ajuste: a caneta da Marina não volta sozinha para a mão (2026-12-22)
Retorno do usuário: "há um momento da cutscene que o lápis ou caneta é reposicionado na mão da Marina sem que ela tenha pegado o lápis".

**O que acontecia (visto nos quadros):**
- No fim do gole (~55 s), a mão parava no ar sobre a xícara e a caneta saía do caderno e **voava uns 10 cm** até ela.
- No fim do espreguiçar (~80 s) acontecia o mesmo, numa distância menor.
- No começo da escrita, a caneta **surgia do nada** na mão, que estava à vista.

**Regra nova (`CafeWritingIK`): a caneta só anda presa à mão.**
- **Antes do estudo**, a caneta já fica deitada no caderno dela: aparece junto com o caderno, atrás da vitrine. Ao começar a escrever (ação `Pick`), a mão vai até a caneta, fecha os dedos e só então começa a escrever.
- **Ao soltar** (gole e espreguiçar), a mão para na pose de escrever com a ponta no papel e abre os dedos. A caneta tomba girando na ponta (0,24 s, acelerando, como uma caneta solta) e fica ali.
  - A mão não pode tombar junto: escrevendo, o lado do dedinho já fica rente ao papel. Inclinar a mão para deitar a caneta obrigava a levantá-la de 3 a 5 cm, e a caneta cairia de lá. Os ângulos de 14°, 20°, 26° e 32° foram medidos e descartados.
- **Ao pegar de volta**, a mão volta exatamente ao mesmo ponto, sobre a ponta da caneta. Os dedos fecham e a caneta sobe girando na ponta até a pegada (0,2 s); só depois a mão volta a escrever.
  - Folga medida no instante de pegar: 3 mm na ponta e 1,6 cm na pegada. Antes eram cerca de 10 cm, com a caneta no ar.
- As pausas ficaram um pouco mais longas, por causa do tempo de soltar e pegar: o gole passou de 6,4 s para 7,1 s; o espreguiçar continua em 5 s.
- **Depois do estudo**, a caneta fica deitada no caderno dela em vez de sumir. Quando ela se levanta, leva o caderno e a caneta, como antes.

- Vídeo: Drive `Ato1_EstudoNaCafeteria_v4.mp4` (1nZR_LAN0b8QfW-6Fjmup1F9UXGoJaQH1), Área de Trabalho `Ato1_EstudoNaCafeteria_v4_HQ.mp4`. Não commitado.

#### Ajuste: os braços da Clear só aparecem na virada de página (2026-12-22)
Decisão do usuário: "os braços da Clear não fazem sentido estarem em cima da mesa. Os braços só devem aparecer quando ela trocar de página". Isto **substitui** a pose da seção anterior, com as mãos apoiadas no caderno.

- **Lendo:** as duas mãos descansam no colo, em cima das coxas e atrás da borda da mesa, fora da vista. Os braços **nem são desenhados**: o renderizador fica desligado.
  - Ela continua chegando o corpo para a frente e se debruçando sobre o caderno.
- **Na virada:** só a mão direita sai do colo (`RightReach` 0→1, 0,75 s) e só então os braços passam a ser desenhados.
  - A mão sobe na frente do corpo, passa por cima da borda da mesa e desce no canto da folha (curva de Bézier com a marca `ReaderTableEdge`, criada pelo setup na borda da mesa).
  - Ela vira a folha como antes e volta para o colo (0,65 s), e os braços somem de novo.
- **Medido no `cafestudypose`:**
  - Com as mãos no colo, nada aparece no quadro.
  - A mão só entra na tela a partir de ~60% do caminho, já acima da mesa: as costas da mão para cima e os dedos para a frente.
  - Ela passa pela borda a 7 cm do tampo, sem nenhum vértice da manga dentro da mesa em todo o caminho.
- **Conferido na gravação:** os braços aparecem só nas três viradas (~34 s, ~61 s e ~85 s), e em nenhum outro momento, nem ao olhar a Marina ou a rua.
- Vídeo: Drive `Ato1_EstudoNaCafeteria_v5.mp4` (1j3HQwbkY_o4P2NH7HRkhC9sbhizLLPml), Área de Trabalho `Ato1_EstudoNaCafeteria_v5_HQ.mp4`. Não commitado.

### Ajuste: espera livre pela Marina (2026-12-22)
Pedido do usuário: "após a Clear ligar para a Marina, ela pode andar livremente pela cafeteria, ela não necessariamente precisa ficar parada esperando a Marina chegar".

- **O que prendia (deduzido pelo código, não reproduzido em jogo):** desde 21/12 a ligação pode ser feita sentada à mesa, pelo inventário.
  - Depois de desligar, o beat `WaitForMarina` ligava `CanMove` mesmo com ela sentada.
  - A câmera ficava presa no assento, e as teclas andavam com o corpo escondido. Para quem jogava, ela parecia travada na mesa.
  - Nada dizia que o Espaço a levantava, e o pensamento mandava "Vou esperar ela na mesa".
- **Agora:**
  - Sentada, a cadeira continua dona do controle, e o aviso **"Aperte espaço para levantar"** aparece depois do pensamento. Ele vale nos beats livres, antes e depois da ligação.
  - O aviso some com inventário, vitrine, diálogo, pensamento ou a ligação, porque ocupa o mesmo lugar da legenda.
  - O pensamento depois de desligar virou **"Ela tá vindo. Até ela chegar, dá pra dar uma volta por aqui."**
  - Em pé, ela anda pela cafeteria inteira durante os 75 s da espera.
- **Quando a Marina entra** e a Clear não está sentada:
  - Toca o sino da porta e vem o pensamento novo **"A Marina chegou. Vou sentar com ela."** (`Thought_Act1-SitWithMarina`, no `sitDownThought`, que estava vazio).
  - Se ela continuar andando, o pensamento se repete a cada 30 s.
  - O cumprimento só começa quando ela senta, como antes.
- **Setup:** `CafeWaitSetup` (marcador `Temp/CafeWaitSetup.pending`) troca os textos e liga o pensamento na cena. O `CafeCallSetup` passou a usar o mesmo texto novo, para não voltar ao antigo.
- **Teste:** prep `marinawait` ("240 Assets/Scenes/Boot.unity marinawait"). Ela liga sentada, aparece o aviso, levanta, anda pela cafeteria, a Marina entra, ela volta, senta e o cumprimento começa. No teste a espera é encurtada para 20 s.
  - Conferido na gravação: andou até a porta, o balcão e os sofás (a 6,2 m da cadeira) antes de a Marina entrar.
- Vídeo: Drive `Ato1_EsperaLivre_v1.mp4` (1w-_oU2pWREwnUHnUZWpiMXa9Y9Ylf4kC), Área de Trabalho `Ato1_EsperaLivre_v1_HQ.mp4`. Não commitado.

### Texturas realistas (23/12/2026)
Pedido: "Melhore a textura de todos os assets do ato 1, principalmente os assets que compõem a cena". Sem créditos (Blender + Unity).
- **Causa:** balcão, mesas, cadeiras, prateleiras, sofá, tapete, luminárias, laptop, louça, piso e teto só tinham a COR ligada; relevo, brilho e metal estavam na pasta sem uso. As peças pequenas tinham cor chapada.
- **Peças:** `Blender/cafe_realism.py` assa cor, relevo, brilho e AO novos na mesma UV (veio, couro, trama, quinas gastas, marcas de copo). Saída `*_BaseColorReal/_NormalReal/_MSReal/_Occlusion`; originais mantidas.
- **Piso:** tábuas de 12 cm (textura de 2,4 m). **Parede:** tijolo em escala real (tiling 0,5) e rugosidade valendo. **Teto:** deixou de ser 37% metal.
- **Cadeira:** era importada facetada; normais recalculadas a 60°.
- **Sonda de reflexo** `CafeReflectionProbe`: captura única ao abrir a cena (antes refletia o céu vermelho de fora).
- Instalação: `Editor/CafeRealismSetup.cs` (marcador `Temp/CafeRealismSetup.pending`). Auditoria: `Editor/CafeTextureAudit.cs`.
- Não mexido: NPCs (já feitos em 20/12), cortina, porta, vidro e a rua vista pela janela.
- Vídeo: Drive `Texturas_Criatura_e_Ato1_v1.mp4` (1ghpcF5snVUjjYlowZBiftrI6lXLIi-6O), Área de Trabalho `_HQ`. Não commitado.

### Materiais reais e mochila retirada (23/12/2026)
Pedido: "Retire o asset mochila da clear, nao atende ao padrao de qualidade" e "traga realismo para as texturas dos assets: mesa, cortina, chão, parede, utensilios em cima da mesa". Sem créditos.
- **Mochila:** apagada da cena e do construtor (`CafeteriaFinishSetup`). O texto do inventário ainda diz "Voltou para a mochila."
- **Mesa, chão, parede, cortina:** fotos escaneadas da Poly Haven (CC0) por `Blender/cafe_photoreal.py`: tampo de tábuas de carvalho com verniz gasto, piso de madeira, tijolo, linho.
- **Utensílios:** remodelados em `Blender/build_tableprops.py` (xícara oca, talheres, porta-guardanapo, açucareiro de vidro, vaso, Wi-Fi, lata, jornal, livro, canetas). Celular, laptop, caderno e as xícaras da mesa da Clear seguem os de antes.
- **Risco vermelho no alto das paredes:** era luz da rua vazando pelo teto; laje invisível `CafeLightBlocker` só faz sombra.
- Instalação: `Editor/CafePhotorealSetup.cs` (marcador `Temp/CafePhotorealSetup.pending`), sempre DEPOIS do `CafeteriaFinishSetup`.
- Texturas da cena: 205, cerca de 1 GB somadas em resolução cheia (há streaming de 1280 MB). Quadros por segundo não medidos.
- Vídeo: Drive `Ato1_MateriaisReais_v1.mp4` (1a-1wSpelkFDR28LKMaER3L2pgKqo6RRy), Área de Trabalho `_HQ`. Não commitado.

## Realismo geral, 3ª rodada (feito em 23/12/2026)
Pedido: "continue no aumento da definição do realismo do ato 1 cafeteria de forma geral". 0 créditos (modelos e fotos CC0 da Poly Haven + Blender).

- **Luz:** as 3 lâmpadas e a luz da janela agora projetam sombra; a luz rebatida é assada (piso, paredes, teto, janela) e chega a móveis e personagens por 340 sondas. Bordas suavizadas (SMAA) na câmera.
- **Sala:** teto de lambri, sanca, janela com caixilho e peitoril, porta de madeira e vidro, 3 pendentes de metal, tapete de corda trançada. Tijolo e piso com medida real (estavam esticados 24%).
- **Decoração:** samambaias penduradas, planta do canto, prateleira com livros e suculentas, cabideiro com cachecol e guarda-chuva.
- **Balcão:** máquina de expresso, moedor com grãos, caixa e maquininha, xícaras, leiteira, pote de caixinha, guardanapos, pão de queijo e bolo.
- **Desempenho:** ~186 → ~162 fps no Editor com sombras e suavização (janela pequena, 875x199; em tela cheia não foi medido).

Ordem dos instaladores: CafeteriaFinishSetup → CafePhotorealSetup → `CafeDecorSetup` → `CafeLightingSetup` (assa em ~3 min; rodar de novo se mudar móvel ou lâmpada). Peças: `Blender/build_cafe_decor.py`. Vídeo: `Ato1_RealismoGeral_v1`.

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
