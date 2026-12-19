---
tags: [ato]
ordem: 6
ato: Ato 5
titulo: A Fuga
cena: Escape
enum: ActEscape = 7
diretor: Act5Director
status: jogável (modelos e sons; ajustes finos pendentes)
anterior: "[[Ato 4 - A Caçada]]"
proximo: "[[Ato 6 - A Estrada]]"
mecanica_principal: Ligar os 5 geradores no breu, com a lanterna do celular, enquanto o Lenin caça
registrado: 2026-11-23
atualizado: 2026-11-26
---
# Ato 5 — A Fuga

> Depois do sequestro, a Clear acorda **trancada numa cela dentro de um navio de carga naufragado**. Para sair, precisa resolver o puzzle da chave, achar e ligar **5 geradores** espalhados pelo navio e escapar pelo portão de carga. A partir do 3º gerador, **o Lenin**, o estranho do [[Interlúdio - A Caminhada]], começa a caçá-la.

## Mecânica principal: os 5 geradores no breu
- O navio é **escuro**. As únicas luzes são a [[Lanterna do celular]] da Clear e os **LEDs** dos geradores e do painel do portão.
- Os geradores podem ser ligados **em qualquer ordem**. Cada um tem uma partida que engasga e pega, e o LED passa de vermelho para amarelo e depois verde ([[Geradores e portão]]).
- Ligar um gerador faz **muito barulho** (rajada de [[Ruído e audição]]). Antes do 3º, o Lenin só dá **sinais**. A partir dele, o barulho o atrai.
- Com os 5 ligados, as 5 luzes do painel ficam verdes e o portão de carga sobe.

## Beats (`Act5Beat`)
| Beat | O que acontece |
|---|---|
| `Wake` | Tela preta, ela acorda: "...Onde... eu estou?" / "Isso balança... é um navio?" / "Estou trancada. A chave... está ali fora." |
| `CellPuzzle` | O puzzle da cela (abaixo). Termina quando a fechadura abre: "Abriu..." |
| `Explore` | "Preciso achar um jeito de sair desse navio." / "Tem um portão de carga... está sem energia. Geradores." Os geradores 1 e 2. O Lenin só dá **sinais**: porta de aço batendo, passos e cantarolar ao longe. |
| `Hunt` | No **3º gerador** o Lenin acorda fora da vista dela, a pelo menos 10 m, e vem investigar o barulho: susto + "Ele está aqui." A partir daí é [[IA do antagonista]] completa. |
| `Powered` | Com os 5 geradores ligados, o portão sobe: "O portão! Agora!" |
| `Exit` | No cais, o Lenin ri e não vai atrás dela ("Por que ele não vem atrás de mim?") — e **olha para um carro**. Ela entra, faz a **ligação direta** e sai de farol baixo. Fade. Segue no [[Ato 6 - A Estrada]] (o carro foi deixado para ela, na reserva). |

Contagem dos geradores (pensamentos): "Um... faltam quatro." / "Dois. Esse barulho todo..." / "N... faltam M."

## O puzzle da cela
Inventário próprio do ato ([[Inventário e itens]]): desde 17/12/2026 não há mais lista no canto da tela (a pedido); o que ela carrega aparece no inventário da jornada (I), onde o gancho é combinado (barra + arame).
1. **Colchão**: "Nada... só mofo e manchas. Quanto tempo eu fiquei aqui?"
2. **Chapa solta** na parede, que esconde a **Barra de ferro**: "Tinha uma barra de ferro atrás da chapa... curta demais para a chave."
3. **Balde**, com o **Arame**: "Um pedaço de arame... dá para dobrar."
4. Com a barra e o arame, ela monta o **Gancho improvisado**: "Se eu dobrar o arame na ponta da barra... vira um gancho."
5. **Alcançar a chave pelas grades**, pendurada num prego num poste do lado de fora. Sem o gancho: "Não alcanço. Preciso de alguma coisa comprida..." Com ele: "Peguei... peguei a chave!" (**Chave da cela**).
6. **Destrancar a cela**. Sem a chave: "Trancada. A chave está ali fora... longe demais."

## Lore
O Lenin, o estranho que chamou "Mulher... venha aqui" no Interlúdio, é quem a sequestrou e a prendeu no navio. Ele não corre atrás dela no fim: fica parado no portão, olhando. A pergunta dela, "...Por que ele não vem?", é o gancho do Ato 6.

> [!todo] A escrever
> O motivo do sequestro, por que um navio naufragado, a ligação do Lenin com o killer do Ato 4 e com o "ele" que "não gosta que eu demore" (Interlúdio) ainda não estão no jogo.

## O espaço (navio, ~66 × 42 m)
| Área | O que tem |
|---|---|
| **Cela** + bloco das celas | Início; grades e porta de grade; a chave no poste |
| **Corredor da tripulação** e **passagem** | Canos no teto |
| **Casa de máquinas** (pé-direito de 6 m) | Geradores 1 e 2; dois motores diesel; armário (esconderijo) |
| **Porão de carga** (8 m) | Gerador 3; contêineres fechados e **abertos** ([[Esconderijos]]) |
| **Área inundada** (água pela cintura, piso a −0,9 m) | Gerador 4 sobre um plinto; anda devagar, sem correr e fazendo **muito barulho** |
| **Alojamentos** | Gerador 5; beliches; armários (esconderijos); o **portão de carga** com o painel de 5 luzes |
| **Convés** (fora) | A saída e o final |

**Goteiras:** 25 pontos no teto pingam uma gota de vez em quando, com respingo no chão e **ondulação de verdade na água** (shader próprio). São esparsas, não parecem chuva, e só aparecem na luz.

## Mecânicas em jogo
- [[Lanterna do celular]] (nova) e [[Geradores e portão]] (nova)
- [[Inventário e itens]]: o puzzle da cela
- [[IA do antagonista]]: o Lenin. Patrulha → suspeita → busca → perseguição → ataque, só a partir do 3º gerador.
- [[Ruído e audição]]: os geradores, a água multiplicando o barulho dos passos
- [[Esconderijos]]: contêineres abertos e armários
- [[Movimento em primeira pessoa]] e [[Fôlego (estamina)]]: na água ela não corre
- [[Pensamentos (voz interna)]] e [[Captura e Game Over]]
- [[Música e ambiente sonoro]]: os sons do navio

## Som (ElevenLabs, 18 efeitos)
- **Ambiente:** loop do porão (rangidos, água no casco, zumbido) e gemidos do casco em intervalos aleatórios.
- **Goteiras:** gotas no metal e na água.
- **Passos:** na água, os da Clear no aço e os do Lenin no aço.
- **Geradores e portão:** partida e motor ligado; portão de carga subindo; bipe do painel.
- **Puzzle da cela:** balde, chapa, gancho e fechadura com a porta rangendo.
- **Sinais do Lenin:** porta de aço batendo, passos e cantarolar com eco ao longe.

## Pendências
- [ ] Ato 6 (o gancho do "Continua...").
- [ ] Lore: o motivo do sequestro e quem é o Lenin de verdade.
- [ ] Mais variações de som: gotas (2 de 4) e gemido do casco (1 de 2).
- [x] Afinar a dificuldade da caçada (feito em 16/12/2026):
  - **Breu:** sem lanterna, ele só a vê a 4,5 m (antes 8 m).
  - **Facho:** com o celular apontado para ele (até 40° do facho), a luz a denuncia a 22 m; virada para outro lado, só o brilho, a 11 m (antes 22 m em 220°).
  - **Água:** ele desacelera 0,55× na área inundada, como ela (`WaterWader`); antes só ela ficava lenta.
  - **Corrida:** 3,5 → 3,8 m/s; ela corre 4,5 com ~5 s de fôlego.
  - Valores no Inspector do `Act5Director` ("Afinação da caçada"). Demo `act5hunttune`; vídeo Act5_CacadaAfinada (Drive 1CqBqNu561VECXBxpBFe7JvSpY3UsJrZf).
- [ ] A cena Boot ficou com luz alterada no editor durante o setup: **não salvar a Boot** se o editor perguntar.

## Arquivos-chave
- `Assets/Scenes/Escape.unity`
- `Narrative/Act5Director.cs`, `Act5/` (PuzzleInteractable, Act5Inventory, GeneratorStation, ShipGate, WaterZone, PhoneFlashlight, DripEmitter, WaterRipples, AmbientOneShots, CeilingDrips)
- `Shaders/ShipWater.shader`
- Editor, nesta ordem: `ShipGreyboxSetup` → `LeninBodySetup` → `ShipFinishSetup` (chama `ShipDripsSetup` e `ShipAudioSetup`)
- `Blender/build_ship.py` → `Models/Ship/Machines|Cell|Cargo.fbx`; `Models/Lenin.fbx` (cópia humanoide do Leaning)
- Demos: `act5video`, `leninshow`, `phoneshow`, `dripshow`

## Névoa nova, mais leve que a do Prólogo (2026-12-18)

- Pedido de 18/12/2026: "utilize a mesma lógica de neblina porém com menos intensidade no ato 7, 6, 5". Fica na branch `neblina-volumetrica`, sem commit.
- Montagem: `ActVolumetricFogSetup` (marcador `Temp/ActVolumetricFog.pending`, conteúdo "5 6 7"). Cria a raiz `ActVolumetricFog` com:
  - a névoa iluminada (URP Volumetric Fog, Volume global de prioridade 4, perfil `Settings/ActFog/ActNVolumetricFog`);
  - a rastejante (Pure) sobre um terreno invisível feito por raios para baixo, que segue só o chão andável e passa por baixo de carro e caixote;
  - o rastro (Clear e Lenin);
  - `FX/ActFogRuntime`, que faz três coisas em jogo: põe sozinho toda luz pontual ou spot na névoa, inclusive as criadas em jogo; faz a faixa de altura seguir o chão da câmera; e faz a densidade acompanhar a névoa de distância da cena (limitada a 1,5×).
- Luzes na mão (lanterna do celular, isqueiro) acendem pouco e só a partir de 2,5 m. No primeiro teste viravam um clarão colado na lente.
- A bruma rastejante (`CreepingFogLightFollow` automático) clareia perto das luzes em volta, puxa a cor delas e dá peso 0,3 às luzes na mão.
- A névoa de distância (RenderSettings) do ato ficou como estava.
- Ato 5:
  - névoa iluminada com densidade 0,25 (o Prólogo usa 0,8), sem lua; rastejante com 0,3 de densidade e 0,9 m de altura;
  - a névoa de partículas antiga `Maresia` (DreamFog do cais) foi desativada;
  - no cais, as luzes de sódio ficam com halo laranja.
- Vídeo: prep `act5fog` (`ActFogShow`, pela Boot), `Ato5_NevoaNova` (Drive 1YIZSTZbSB4QZdxwgMReHTgJ3Bos1mlaS).
- **Mais leve (2ª rodada, 18/12: "diminua a intensidade um pouco"):** as duas camadas ficaram a ~70% da 1ª versão. Névoa iluminada 0,18 e rastejante 0,21. Vídeo `Ato5_NevoaMaisLeve` (Drive 1oHMvPDgiww3uvpyZzZhlTt_bph0ayHdF).
