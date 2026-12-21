---
tags: [mecanica, jogador]
scripts: [ItemData.cs, PlayerInventory.cs, WorldItemPickup.cs, CounterDropPoint.cs, ItemShowcase.cs, ScriptedItemPrompt.cs, JourneyItems.cs, InventoryMenu.cs, ItemStudio.cs]
---
# Inventário e itens

Um inventário simples: guarda os `ItemData` (ScriptableObject) que a Clear carrega.

## Como um item entra
**Regra (17/12/2026): todo item novo exige interação (F).** Nada entra no inventário sozinho.
- **Catando no mundo**: `WorldItemPickup`, mirando e apertando **F**. O item vai para o inventário e some do mundo.
- **Pelo roteiro, com F**: `ScriptedItemPrompt` mostra o prompt de interação para itens que não estão largados no chão:
  - a sacola que o entregador **estende** ([[Ato 3 - O Apartamento]]: "Pegar a sacola");
  - o gancho que ela **combina no inventário** com a barra e o arame ([[Ato 5 - A Fuga]]; desde 17/12 é I → C, ver "Combinar itens");
  - o isqueiro que ela tira **do bolso** depois que o celular morre ([[Ato 7 - Ato Final]]: "Pegar o isqueiro no bolso").

## Vitrine de item novo (17/12/2026)
Ao pegar qualquer item, o **modelo dele aparece no centro da tela girando**, com a legenda **NOVO ITEM** e o nome. O jogo congela enquanto isso (timeScale 0, sem pausa nem interação) e a vitrine fecha sozinha em 3,2 s, ou antes com F / clique.
- `ItemShowcase.Show(objeto, nome)`: copia só a aparência do objeto (malhas e materiais) para um estúdio isolado (layer 31, longe do mapa, luz própria, sem névoa), filmado numa RenderTexture. O breu do navio e a noite do Ato 7 não apagam o item.
- Os pedidos entram numa fila: a barra e o arame, e logo depois o gancho.
- **Fundo desfocado** (17/12/2026): ao abrir, a vitrine fotografa o quadro do jogo (só a cena, sem a UI) em baixa resolução, desfoca (3 passadas de caixa ≈ gaussiano), escurece 20% e tira um pouco da cor. O item fica nítido na frente. As luzes do estúdio acompanham o tamanho do item, para um isqueiro de 6 cm sair tão iluminado quanto um galão.
- **Visual de caderno** (17/12/2026, a pedido: "a mesma temática do inventário"): no centro, uma capa escura "Novo item" com a folha de papel. Na folha: o item girando numa foto presa com fita, o nome datilografado com traço vermelho e o **carimbo da situação** (EQUIPÁVEL vermelho / NA BOLSA azul), que bate na folha logo depois de ela abrir. Som da folha virando ao abrir. Rodapé "[F] Continuar" / "[I] Inventário": o I fecha a vitrine e abre o inventário. Peças em comum com o inventário em `NotebookUI.cs`.
- Vídeo: Drive `VitrineItemNovo_Blur.mp4` (1HuSfP16R0n-e3KSqFqNkc0Uij3c2_eJq); primeira versão com os 12 itens, antes do desfoque: `VitrineItemNovo.mp4` (17s9tWPzCfhoVlrfiKrWVxNESlhnyAr1j).
- Vídeo do visual de caderno: Drive `VitrineCaderno.mp4` (1r395dBmb_Vq_KVhhOY3WYLPzXwKj7jQD); prep `itemshowcase5` (cela do Ato 5 + isqueiro de exemplo + I → inventário).
- Itens sem modelo ganharam um: barra de ferro, arame e gancho (`Blender/build_act5_items.py`, prefabs em `Resources/ItemShowcase/<id>`).

| Ato | Item | Interação |
|---|---|---|
| 1 | Celular | Pegar o celular (mesa do café); depois Usar no inventário liga para a Marina |
| 3 | Sacola de comida | Pegar a sacola (da mão do entregador) |
| 3 | Hambúrguer | Pegar a comida (bancada) |
| 5 | Barra de ferro | Puxar a chapa solta |
| 5 | Arame | Revirar o balde |
| 5 | Gancho improvisado | Combinar a barra com o arame no inventário (I → C) |
| 5 | Chave da cela | Alcançar a chave pelas grades |
| 6 | Celular | Pegar o celular (carregando no condomínio) |
| 6 | Galão de gasolina | Pegar o galão |
| 7 | Isqueiro | Pegar o isqueiro no bolso |
| 7 | Pé-de-cabra | Pegar pé-de-cabra |
| 7 | Fusível industrial | Pegar fusível industrial |
| 7 | Revólver .38 | Pegar a arma do agente morto |

## Tela de inventário da jornada (17/12/2026)
Tecla **I** (ou Select no controle) abre o **inventário**: todos os itens que a Clear pegou na jornada, na ordem da jornada (sem legenda de ato desde 17/12), cada um com a situação:

| Selo | Quando |
|---|---|
| **EQUIPÁVEL** | vai na mão: celular (lanterna), isqueiro, revólver; a explicação diz como usar |
| **NA BOLSA** | guardado, ainda não usado (pé-de-cabra e fusível até serem usados) |
| **CONSUMIDO** | já foi usado/gasto; nome riscado e a explicação diz o que o consumiu |
| **QUEBRADO** | o celular, que morre na batida do Ato 7 |

- **Visual = o caderno de anotações (Tab)** (refeito em 17/12 a pedido): capa escura, título "Itens da jornada" e índice datilografado (Special Elite), com 8 linhas inteiras visíveis por vez. A linha escolhida fica em tinta vermelha; item usado sai riscado; a situação aparece em letra miúda à direita.
- Na folha de papel à direita: o nome, um traço, a explicação e a descrição. O item gira numa **foto presa com fita** (desbotada se já foi usado), e a situação é um **carimbo de borracha** (fonte e moldura do MenuTheme): EQUIPÁVEL vermelho, NA BOLSA azul de repartição, CONSUMIDO cinza gasto, QUEBRADO preto.
- Rodapé igual ao do caderno ("Setas para selecionar" / "[I] Fechar"); som da folha virando ao trocar de item. O som do mundo pausa como no caderno.
- O jogo congela por baixo, com o quadro desfocado. ↑/↓ (W/S, direcional, roda ou mouse) escolhem; I, Esc, Tab ou B fecham. Só abre com a Clear no controle (fora de cutscene, pausa, vitrine, game over e troca de cena).
- `JourneyItems` é o catálogo dos 12 itens e o estado de cada um, salvo nos números do save (`journey.<id>`): atravessa cenas e checkpoints e zera em jogo novo. Pegar = `JourneyItems.Pick` (também abre a vitrine). Consumir = automático em `PlayerInventory.Remove`, `Act5Inventory.Remove`, na porta do bar forçada (pé-de-cabra) e no celular quebrado do Ato 7.
- Modelos de todos os itens em `Resources/ItemShowcase/<id>` (`ItemJourneyPrefabs`, marcador `Temp/ItemJourneyPrefabs.pending`), porque o inventário mostra itens de cenas que já não estão carregadas.
- Só aparecem os itens realmente pegos: começar pela seleção de atos no Ato 7 mostra só os itens do Ato 7.
- Vídeo: Drive `Inventario.mp4` (16zPMWbBmHOw7_dbF5N3yO8IXTaTr95VK); prep `inventory`.
- Vídeo do visual de caderno: Drive `InventarioCaderno.mp4` (1VV7_ILENdF4nztGtoDj9ZHGqGbNLQqoy); prep `inventorylook` (caderno de referência + inventário com as 4 situações).

## Combinar itens (17/12/2026)
- **Sem a linha do ato na vitrine** (17/12, a pedido: "retire a legenda Ato 5 / Fuga"): a tela de item novo mostra só o item, o nome e o carimbo. Depois (17/12, a pedido) a legenda de ato saiu também do inventário (títulos de grupo do índice e linha da folha), e a **lista de itens no canto superior esquerdo do Ato 5 (`Act5InventoryUI`) foi removida**. Vídeo: Drive `InventarioSemAto.mp4` (118QRCiFvnDj1XW4QLwntOisntrLb_Kk_).
- No inventário, **C** (Enter, A do controle ou clique em "[C] Combinar") marca o item escolhido: ele fica com "+" e tinta vermelha clara. As setas passam só pelos outros itens que ela ainda tem, e a linha vermelha da folha mostra "Barra de ferro  +  Arame". Rodapé: "Juntar com qual item?" / "[C] Juntar" / "[Esc] Cancelar".
- **C de novo junta.** Com receita: os dois viram CONSUMIDO, o inventário fecha, abre a vitrine do item novo (linha vermelha "Barra de ferro + Arame") e **volta ao inventário** com ele escolhido.
- Sem receita: a folha treme e diz "X e Y... não combinam.". Com um só item na mão: "Não tem com o que juntar isso. Ainda.". Item usado: "Esse não dá mais para usar.".
- Receitas em `JourneyItems.recipes` (`JourneyRecipe`: A, B, Result, Hint, Done); hoje só **barra + arame = gancho**. Uma receita nova é uma linha; quem guarda o item no próprio sistema ouve `JourneyItems.Combined` (o `Act5Inventory` já ouve).
- **Ato 5:** com as duas partes na mão, ela pensa "Se eu dobrar o arame na ponta da barra... vira um gancho." e aparece no alto da tela a tira "[I] Inventário · [C] Combinar" (`InventoryMenu.Hint`, no visual da capa do caderno). Tentar alcançar a chave sem combinar repete a dica. Depois de juntar: "Pronto... um gancho. Agora eu alcanço a chave." O prompt antigo "Dobrar o arame na ponta da barra" saiu.
- Vídeo: Drive `CombinarItens.mp4` (1u_dvpfaiDIGbxDXzhN373v9_GHVFql_x); prep `combine` (marcador "150 Assets/Scenes/Boot.unity combine").

## Usar itens (2026-12-21)
Pedido: no Ato 1, depois de a Clear pegar o celular, aparece que ela pegou o item; depois ela abre o inventário, escolhe o Celular e clica em **Usar** para ligar para a Marina. **Usar aqui não equipa o celular na mão: faz a ligação.**
- `JourneyItems.SetUse(id, ação)` liga o "Usar" de um item; `null` desliga. Só o roteiro liga. Sem uso ligado, o inventário nem mostra o botão.
- No inventário: **F** (X do controle, ou clique em "[F] Usar", no rodapé entre a dica e o "[C] Combinar"). O inventário fecha de verdade e a ação roda.
- A folha mostra a dica do uso enquanto ele está ligado ("Guardado com ela. Usar: ligar para a Marina e chamar ela para o café."). Depois de usado (`MarkUsed`), mostra o `UsedNote` ("Ligou para a Marina... Voltou para o bolso."). O item continua NA BOLSA.
- **Sentada:** o inventário também abre com a Clear sentada numa cadeira livre para levantar, nunca no meio de um diálogo. O celular do Ato 1 fica na mesa dela.
- **Ato 1:** F no celular ("Pegar o celular") abre a vitrine Novo item: Celular (NA BOLSA). Depois aparece a tira "[I] Inventário · Celular · [F] Usar", repetida com o lembrete de ligar a cada 30 s. Usar inicia a ligação de sempre (tela do celular, chamando, conversa, desliga, bolso).
  - Retomada depois da ligação: o celular já está na bolsa, usado (`GrantPhoneAfterCall`).
- Modelo: `Resources/ItemShowcase/phone_cafe`, a peça Phone do `Models/Cafe/Tables.fbx` com o `Tables_Mat`. O gerador `ItemJourneyPrefabs` aceita `FBX#filho` e põe de pé a peça que estava deitada.
  - A vitrine usa esse prefab: o celular da mesa é estático, o Unity junta as malhas ao rodar e a cópia saía vazia.
- **Efeito colateral:** rodar o gerador de novo atualizou a foto do fusível para o modelo da Meshy (`FuseCartridge_Fit`). Antes ela usava uma malha errada do `Condo.fbx`.
- Teste: prep `marinacall` (`MarinaCallDemo`, teclas de verdade: F → vitrine → I → F). Vídeo: Drive `Ato1_CelularInventario.mp4` (14S8Ycc8tLiFQZSpQ692oSnmGrXoPlIq0), Área de Trabalho `Ato1_CelularInventario_HQ.mp4`. Não commitado.
- Gravador (`DemoFrameRecorder`): a câmera da UI usava a layer 31, a mesma do estúdio da vitrine (`ItemStudio.Layer`), e filmava o item gigante por cima da tela. Agora pula essa layer (só afeta as gravações).

## Bancada
`CounterDropPoint` é um ponto da bancada onde ela **deixa ou pega** um item específico. Só funciona depois de armado pelo diretor (mesmo padrão do celular). Ver [[Interação]].

## Visual
O item pode aparecer **na mão** (`handAnchor` + `HeldPrefab` do item). O inventário expõe eventos para uma futura UI.

Vai no save: ver [[Save, checkpoints e seleção de atos]].
