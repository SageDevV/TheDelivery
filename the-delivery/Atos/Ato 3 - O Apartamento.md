---
tags: [ato]
ordem: 4
ato: Ato 3
titulo: O Apartamento
cena: Apartment
enum: Act3 = 3
diretor: Act3Director
status: jogável
anterior: "[[Ato 2 - A Recepção]]"
proximo: "[[Ato 4 - A Caçada]]"
mecanica_principal: Interagir com a casa (responder aos fenômenos)
registrado: 2026-11-23
---
# Ato 3 — O Apartamento

> A escalada. A Clear cruza com um entregador sinistro no corredor, entra no apartamento, pede um lanche e recebe a entrega. Depois, fenômenos cada vez mais estranhos a isolam até ela comer e dormir.

## Mecânica principal: interagir com a casa
**Responder aos fenômenos** ([[Interação]]): abrir a porta para a campainha, atender o telefone, bater na porta do vizinho.
- A escalada **só avança quando ela responde**.
- Cada objeto cotidiano (porta, telefone, geladeira, TV) vira uma pergunta sem resposta, e o apartamento deixa de ser seguro.

## Lore
No corredor do andar, um **entregador** que ela nunca viu cruza com ela: *"Boa noite. Vai com calma. A noite é longa."*

Em casa, com fome e a geladeira vazia, ela pede comida pelo celular. Quem entrega é o mesmo homem: *"Pedido pra Clear... Eu sei onde você mora agora... pro caso de você pedir de novo."*

Depois começa a escalada:
- a campainha toca e não há ninguém;
- batem na porta;
- o telefone toca e ninguém fala;
- a luz pisca;
- ela bate no **vizinho** pedindo ajuda e é enxotada: *"Estranho é você. Some daqui."*

Uma voz chama *"Clear... Clear..."* lá de fora. Da sacada, ela vê o entregador parado ao longe, encarando: *"Por que ele está aqui ainda!?"*

Ela tenta se distrair comendo no sofá, mas a TV fala de um **assassino à solta** numa cidade que sempre foi pacífica. Ela vai dormir: *"Amanhã isso tudo vai parecer bobagem."*

## Beats
| # | Beat | O que acontece |
|---|---|---|
| 1 | `CorridorMeeting` | O corredor do prédio e o entregador sinistro que cruza com a Clear |
| 2 | `EnterApartment` | Chega na porta e entra no apartamento |
| 3 | `HungerAndOrder` | Fome. A geladeira está vazia (o pensamento dispara ao chegar perto), então ela pede um lanche pelo celular (**F**, com o overlay do celular) e o tempo passa |
| 4 | `Delivery` | A entrega: campainha, o entregador, algo errado. A comida entra no inventário |
| 5 | `Phenomena` | A escalada, uma sequência fixa de fenômenos (abaixo) |
| 6 | `EatAndSleep` | Come, deita, fade, e passa o controle ao Ato 4 |

## A escalada (beat 5)
Depois da entrega há um **intervalo de exploração livre** (cerca de 3 min). Entre um fenômeno e outro, o intervalo é sorteado, para a escalada ficar imprevisível.
1. **Campainha repetida.** Só toca com a porta fechada e insiste em loop até a Clear abrir. Não há ninguém.
2. **Batidas na porta.** Só com a porta fechada; o fenômeno espera ela fechar.
3. **Ligação muda.** O telefone toca em loop e ela precisa atender (**F**). O movimento trava (o olhar segue livre) durante o silêncio no fone.
4. **A luz pisca e volta.** No Ato 4, ela morre de vez.
5. **O vizinho grosso.** A Clear bate na porta do vizinho, ele abre, responde mal e fecha a porta. O isolamento está selado.

## Mecânicas em jogo
- [[Interação]]: portas, geladeira, celular, telefone, interruptores, abajur e TV. Vários objetos só respondem depois de **armados** pelo diretor.
- [[Inventário e itens]]: a entrega põe a comida na mão da Clear.
- [[Pensamentos (voz interna)]] e [[Diálogos (legendas)]] (entregador e vizinho).
- A cena tem o [[Captura e Game Over|Game Over]] montado (é compartilhada com o Ato 4).

## Mesma cena do Ato 4
O Ato 3 e o Ato 4 vivem na cena **Apartment**. Cada diretor só roda se o `GameManager.CurrentAct` for o seu. Quando a Clear dorme, o Act3Director marca o ato como `Act4` e chama `Act4Director.BeginAct4()`, **sem trocar de cena**. Ver [[Máquina de beats]].

## Como termina
A Clear dorme e o [[Ato 4 - A Caçada]] começa na mesma cena.

## Texturas corrigidas (16/12/2026)
- Vizinho: o mapa metálico original (apagado no commit b79090e) voltou para `Textures/Neighbor/Neighbor_Metallic.png` com o GUID de antes; o `Neighbor.mat` liga o mapa. O mapa é quase todo preto (roupa e pele não são metal), então a aparência quase não muda: o material só deixou de apontar para um arquivo que não existia.
- Luz da cama (`Bed_Light_mat`, pacote GeniusCrate): o mapa de emissão nunca veio no pacote; a referência quebrada foi limpa. Esse objeto só aparece na cena de demonstração do pacote, não no jogo.

## Vizinho fecha a porta com a mão (21/12/2026)
**O problema:** depois do diálogo, o Rafael tocava a animação "Closing" (Mixamo), mas a mão dele não chegava na porta. A folha fechava sozinha em 0,9 s e a mão direita empurrava o ar. Ele também ficava dentro do arco da folha, que o atravessava.

**1ª tentativa (rejeitada):** IK em cima do clipe Mixamo antigo (esquerda na maçaneta, direita na borda). O usuário viu o vídeo e não aprovou: "tente gerar a animação do zero utilizando a porta da cena como referência".

**A animação nova, feita do zero** (`Blender/build_neighbor_closedoor.py` → `Assets/_Project/Animation/NeighborCloseDoor.fbx`, 3,3 s a 30 fps):
- Montada no Blender com o esqueleto do BreathingIdle e as medidas reais da porta 303 (folha 0,974 m, abre 95°, dobradiça, paredes e posição dos olhos da Clear).
- **Roteiro:** a mão esquerda passa pela borda da porta aberta e se apoia na face de FORA da folha, com a palma chapada, os dedos retos inclinados ~50° para baixo, o polegar afastado e a 1,04 m do chão. Ele puxa a porta contornando o arco por fora, encarando a Clear, e solta a ~34°. A porta embala e bate no batente aos 2,42 s, na cara dela.
- **Torção do braço (corrigida em 21/12):** o usuário notou que o braço torcia de forma nada natural ao puxar. Na pegada em gancho, o antebraço girava até 180° e virava de uma vez (351° em um quadro), e o punho dobrava 143°. A pegada nova gira o antebraço aos poucos (no máximo 65°, até 8° por quadro), o punho dobra no máximo 25° e o cotovelo fica para trás. O tronco também inclina um pouco para a porta. A pegada em gancho foi abandonada.
- **Conferido no Blender, quadro a quadro:** nada atravessa a folha nem as paredes (0,0 cm, dedos e polegar incluídos), e o braço alcança a borda (erro de IK 0,0 cm). No Unity, os músculos Humanoid do braço esquerdo ficam longe do limite (máximo 0,76 de 1) e sem saltos.

**No Unity** (`NeighborDoorCloser`, no objeto do Animator):
- O clipe é Humanoid com avatar próprio e a raiz presa na pose. Ele está no estado Closing do `Neighbor.controller`, com IK nos pés.
- A abertura da porta segue a curva gravada com o clipe, quadro a quadro. O som de fechar toca no clique.
- Um IK leve leva o pulso esquerdo ao ponto exato do Blender (o retarget já bate a 0,0 cm).
- No começo ele se acomoda em 0,25 s no ponto e na direção da animação. O ponto de surgir desceu para o chão de verdade (y 5,31). Antes ficava na altura da NavMesh e ele flutuava ~7 cm.
- **Medido no jogo:** com a porta em movimento, a mão esquerda fica na folha (0 cm) em 14 de 15 amostras.

**Ferramentas:**
- Setup `NeighborCloseDoorSetup`: marcador `Temp/NeighborCloseDoor.pending`, menu "Ato 3 - Vizinho fecha a porta (animação nova)". Ele importa o FBX, troca o clipe, põe o spawn no chão, configura as curvas (de `Blender/neighbor_closedoor/CloseDoor_door.json`) e confere o retarget.
- Gravação: prep `neighborclose` (visão da Clear + câmera alta do corredor).
- Sonda de espaço: `NeighborSpaceProbe` (`Temp/NeighborSpaceProbe.pending`).
- Vídeos: Ato3_VizinhoFechaPorta2 (1ª versão nova, braço torcendo) e Ato3_VizinhoFechaPorta3 (braço corrigido), no Drive e no Desktop (_HQ).
- O script do Blender aceita `hook` para refazer a pegada antiga (só para comparar) e `cams=braco,mao2,clear,fora` para as prévias do braço.

## Arquivos-chave
- `Assets/Scenes/Apartment.unity`
- `Scripts/Narrative/Act3Director.cs`
- Interação: `DeadPhone` (o mesmo celular do Ato 4), `Landline`, `Door`, `FridgeDoor`, `LightSwitch`, `TableLamp`, `TVScreen`
