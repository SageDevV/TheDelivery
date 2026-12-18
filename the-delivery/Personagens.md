---
tags: [personagens]
---
# Personagens

## Clear
A protagonista, jogada em primeira pessoa: moletom, jeans e cabelo preto curto (modelo Meshy, `Prefabs/Clear.prefab`). Fala com o jogador só pela voz interna em texto ([[Pensamentos (voz interna)]]). O corpo e a sombra aparecem em jogo ([[Corpo em primeira pessoa]]).

**Animações** (rig Generic da Meshy): parada, andar (`Walking_Woman`), correr (`Run_02`) e agachada (`Cautious_Crouch_Walk_Forward`), todas no `Clear.fbx`. Para o agarrão do pesadelo há também `Held` (`Clear_Held.fbx`). Por código: a luta no agarrão (`ClearStruggle`), as mãos no volante (`DrivingArm`) e as mãos com o .38 no Ato 7.

**Idle = o do [[#Vizinho|vizinho]]** (17/12/2026, a pedido). A parada dela agora é o mesmo "Breathing Idle" (Mixamo) do vizinho do Ato 3, adaptado ao esqueleto dela: `Animation/ClearBreathingIdle.anim`. Vale tanto para o modelo em 3ª pessoa (`Clear.controller`) quanto para o corpo e a sombra em 1ª pessoa (`ClearFirstPerson.controller`).
- **Como foi adaptado**: músculos do Humanoid, e braços e pernas copiando a direção dos ossos do vizinho quadro a quadro. O giro da palma foi medido na malha. Ferramenta: *Tools/The Delivery/Clear - Idle igual ao do vizinho*; para voltar ao idle antigo, *Clear - Voltar idle original*.
- **Limites**: o rig da Meshy não tem ossos de dedo, então a mão dela fica reta e não curva como a dele. O moletom deixa os braços um pouco mais afastados.
- Vídeo: Drive `ClearIdleVizinho.mp4` (1JFrXimljQLvKA5LMrM-uL2iXnyTYvqBQ). Prep `clearidle`.

## Marina
A amiga da Clear no [[Ato 1 - A Cafeteria]]. Chega pelo NavMesh, senta, conversa e vai embora.

## Lenin (o estranho, "Leaning")
O estranho encostado na calçada no [[Interlúdio - A Caminhada]] (modelo `Leaning`, de sobretudo). Primeiro assovia e depois chama: "Mulher... venha aqui" (voz ElevenLabs). No [[Ato 5 - A Fuga]] ele é **o sequestrador**: prende a Clear numa cela de um navio naufragado e, do 3º gerador em diante, a caça com a [[IA do antagonista]] completa (corpo `Models/Lenin.fbx`, cópia humanoide do Leaning, com as animações do killer). No fim, não a segue: fica parado no portão, olhando.

## Seu Jorge
O porteiro do prédio, que "nunca sai do balcão". No [[Ato 2 - A Recepção]] ele sumiu ("precisava resolver uma coisa"). Não aparece em cena.

## Zelador
**Jef**, o falso susto e o red herring do [[Ato 2 - A Recepção]]. Aparece ao abrir a sala de produtos, diz que está cobrindo o Seu Jorge, "fica de olho em tudo" e se despede chamando a Clear pelo nome, que ela nunca disse.

## Entregador
Cruza com a Clear no corredor ("A noite é longa") e depois faz a entrega: "Eu sei onde você mora agora". No fim do [[Ato 3 - O Apartamento]], a voz dele chama "Clear... Clear..." da rua, e ela o vê da sacada, parado, encarando. No roteiro, ele é o antagonista.

## Vizinho
Responde mal quando a Clear bate na porta dele e sela o isolamento no Ato 3. O modelo é o do próprio `Animation/BreathingIdle.fbx` (Mixamo, Humanoid), com `Neighbor.controller` (Breathing Idle → Closing). O morador do Ato 6 e a Clear usam o mesmo idle.

## A Criatura (Stalker)
O monstro do [[Prólogo - O Pesadelo]], refeito do zero na Meshy, com rig próprio. **Não usa IA**: é coreografia (caminha, persegue em linha reta, ataca e faz o agarrão autoral).

## O Killer
O homem que invade o apartamento (trancado) no [[Ato 4 - A Caçada]], com a [[IA do antagonista]] completa. Tudo aponta para o [[#Entregador|entregador]]. Termina com a emboscada que leva ao sequestro.

## O Sequestrador
É o [[#Lenin (o estranho, "Leaning")|Lenin]] (desde 2026-11-26; antes era uma cópia do killer do Ato 4).
