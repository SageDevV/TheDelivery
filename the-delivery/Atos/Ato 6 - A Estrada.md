---
tags: [ato]
ordem: 7
ato: Ato 6
titulo: A Estrada
cena: Highway
enum: ActHighway = 8
diretor: Act6Director
status: jogável de ponta a ponta (roteiro novo, 2026-12-01) — estrada, condomínio, torre, vila abandonada, fuga de carro
anterior: "[[Ato 5 - A Fuga]]"
proximo: "— (Ato 7, a delegacia)"
mecanica_principal: Dirigir até a gasolina acabar e atravessar a região a pé atrás de gasolina para fugir de carro
registrado: 2026-12-01
---
# Ato 6 — A Estrada

> A Clear foge do navio no carro que o Lenin deixou no cais, numa estrada costeira à noite. A gasolina acaba perto da entrada de um condomínio. A pé, ela vai a um **condomínio** (um morador conta que deixou um galão de gasolina perto da torre de rádio; ela carrega o celular), sobe à **estação da torre** (liga para a polícia — e quem fica na linha é o Lenin), desce para a **vila abandonada** (o galão está lá, e ele também) e volta ao carro para **abastecer e fugir**.

## Mecânica principal
- **Direção (WASD)** com as duas mãos no volante (a mesma pose do fim do [[Ato 5 - A Fuga]]), faróis acesos. Ver [[Direção e combustível]].
- **Gasolina.** O carro estava na reserva desde o começo: o motor engasga e morre sozinho perto da entrada de terra do condomínio (sem barreira na pista).
- **A pé:** conversa com o morador, celular carregado (vira lanterna, com bateria fraca que engasga), sinal perto da torre, caçada na vila, e o retorno ao carro carregando o galão.
- A **luz vermelha da torre** piscando no alto do morro é o farol do level design.

## Lore
- **O carro não foi sorte.** O Lenin deixou o carro para ela com o tanque quase vazio. Ela fugiu **para dentro do território dele**.
- **Ele está um passo à frente:** a casa vazia do condomínio tem um mapa desenhado por ele ("ela vem por aqui"); ele está na linha quando ela liga para a polícia; tirou o galão da estação e deixou o bilhete mandando para a vila; a camionete dele está parada na entrada da vila.
- Começa a responder à **"escolha"** que o estranho prometia no [[Interlúdio - A Caminhada]]: o Lenin está brincando com ela.

## O percurso (roteiro novo, 2026-12-01)
| # | Local | O que acontece |
|---|---|---|
| 0 | **Estrada costeira** (dirigindo) | Placas (cidade, Residencial Mirante, Morro do Facho), rádio do carro chiando, luz da reserva; o motor morre perto da **entrada de terra do condomínio**: "Estava na reserva desde o começo... ele sabia." |
| 1 | **Condomínio** (Residencial Mirante) | Pela entrada de terra até o portão (aberto, com luz). Quando ela chega, o **morador** da casa 7 sai na varanda (conversa cara a cara): telefone não pega, ninguém passa de noite, **ele deixou um galão de gasolina perto da estação da torre**, e lá em cima o celular às vezes pega. Ela **carrega o celular na tomada da guarita** (9%: lanterna). Casa 3 vazia: o mapa à mão. |
| 2 | **Estação da torre** (Morro do Facho) | Portão arrombado, ninguém há dias (caneca fria). Perto da torre pega sinal: ela liga **190** — a atendente some na estática e quem fica na linha é **o Lenin** ("Vem buscar. Eu te espero na vila"). No gerador, onde o galão deveria estar, um **bilhete**: "O galão está na vila velha". |
| 3 | **Vila abandonada** (São Bento) | Uma **camionete** parada na entrada, motor ainda estalando (gente aqui). Telhados caídos, entulho, mato dentro das casas, nenhuma luz. O **galão** está no galpão de redes; pegar faz barulho. **O Lenin caça** (5 esconderijos). |
| 4 | **De volta ao carro** | Pela trilha e pela entrada de terra até a estrada: **abastece** (o galão), **entra**, dá partida e foge; os faróis passam pelo Lenin parado na beira da estrada. Cartela "Próximo: Ato 7 — A Delegacia". |

## Beats (`Act6Beat`)
| Beat | O que acontece |
|---|---|
| `Drive` | Dirigindo; chuva; rádio chiando; o celular sem bateria; placas em pensamento; luz da reserva |
| `OutOfGas` | Motor morre perto da entrada do condomínio; ela desce |
| `Condo` | Entrada de terra → portão aberto → **morador** na varanda (5 falas) → **carregar o celular** (tomada da guarita, ~9 s) → mapa (casa 3, opcional) |
| `Station` | Sinal perto da torre → **ligação 190** interceptada pelo Lenin → **bilhete** no gerador |
| `Village` | Camionete na entrada → **galão** no galpão de redes → o Lenin caça (acorda ao chegar ou em 30 s; o galão o atrai) |
| `Escape` | Tampa do tanque (abastecer) → porta (entrar) → partida → fuga; o Lenin na beira da estrada → cartela |

## Falas (só em texto, desde 2026-12-01)
- **Morador**: "Quem tá aí? ... Moça? Meu Deus... o que aconteceu com você?" · "Telefone aqui não pega, não. E de noite ninguém passa mais por essa estrada." · "Gasolina... eu deixei um galão lá em cima, perto da estação da torre. Era pro gerador do Amaro. A trilha sai pelos fundos do condomínio." · "E lá perto da torre o celular às vezes pega. Carrega o seu na tomada da guarita antes de subir." · "Eu não vou sair daqui, não, moça. Desculpa. Tranca o portão quando for."
- **Atendente do 190**: "Polícia Militar, cento e noventa. Qual é a sua emergência?" · "Senhora? Senhora, a ligação está falhando... a senhora pode repetir o endereço?"
- **Lenin no celular**: "Shhh... ela não consegue mais te ouvir, Clear." · "Ninguém vai subir esse morro hoje." · "A gasolina? O galão não está mais aí." · "Vem buscar. Eu te espero na vila."

## Mecânicas em jogo
- [[Direção e combustível]], [[Movimento em primeira pessoa]], [[Fôlego (estamina)]], [[Interação]]
- Celular como lanterna (bateria fraca) — o mesmo do [[Ato 5 - A Fuga]]
- [[IA do antagonista]] (o Lenin), [[Esconderijos]], [[Ruído e audição]], [[Microfone no esconderijo]]
- [[Pensamentos (voz interna)]], [[Diálogos (legendas)]], [[Captura e Game Over]]

## Personagens
- **Clear**, **o Lenin** (na linha do 190; caça na vila; na beira da estrada no fim)
- **O morador** da casa 7 (modelo Meshy, cara a cara na varanda); **a moradora** (vulto na janela acesa)
- **Seu Amaro**, o vigia da torre (citado; sumido)

## Ambiente e som
- Noite fechada o ato inteiro (por volta das 4h da manhã no fim, ainda escuro).
- Vegetação densa de Mata Atlântica/restinga nas margens; texturas fotográficas; chuva na estrada; motor estalando da camionete; ligação com filtro de telefone.

## Como termina
Ela abastece o carro com o galão da vila, dá partida e foge pela estrada; os faróis pegam o Lenin parado na beira da pista, só olhando. Fade e cartela: o Ato 7 começa na delegacia.

## Implementação
- Cena `Highway` montada por `Editor/HighwaySetup.cs` (marcador `Temp/HighwaySetup.pending`), que chama `Editor/HighwayLocations.cs` (lugares, trilhas condomínio→torre→vila→condomínio, fuga), `Editor/HighwayVegetation.cs` (carro + vegetação) e `Editor/HighwayPhotoTextures.cs` (texturas).
- Peças Blender: `Models/Highway/{Condo,Village,Station,Tower,Extra}.fbx` (Extra: galão, tomada, carregador, bilhete, entulho, mobiliário do condomínio) · Meshy: `Models/Morador` (Idle + conversa), `Models/Moradora`, `Models/Highway/Canoa`, `Models/Highway/SaoBento` · carros da Road: camionete e carros estacionados.
- Sons: `SoundEffects/Highway/Hwy*.wav`.
- Demo `hwyplay` (o ato inteiro por roteiro), `hwyveg`, `hwytexcheck`, `hwytour`.

### Ajustes de design (2026-12-01)
- **Direção igual ao fim do Ato 5:** mãos no volante, volante girando, corpo respirando; luz do painel. Ao descer, as mãos soltam o aro.
- **Faróis acesos** com a lente brilhando; continuam acesos com o motor morto.
- **Vegetação densa** nas laterais, adensada nos primeiros 60 m de cada lado da estrada.
- **Texturas realistas** (fotos Meshy contínuas, com relevo) e chão em 3 camadas.
- **Condomínio mais rico:** caixas d'água, ar-condicionado, caixas de correio, carros nas garagens, lixeiras, bancos, vasos, plantas nos quintais, mais postes.
- **Vila abandonada:** telhados caídos, entulho, pneus, cadeiras tombadas, mato e capim dentro das casas, nenhuma luz.

### Rodada de ajustes (2026-12-01, tarde)
- **Sem a ponte caída:** a estrada continua (cruza o rio numa ponte inteira). O carro para porque **a gasolina acaba perto do condomínio** — sem barreira na pista. Na fuga ela segue **em frente**, rumo à cidade.
- **Sem falas em áudio:** morador, atendente do 190 e Lenin aparecem **só em texto**; os efeitos sonoros continuam.
- **HUD:** o marcador de gasolina saiu.
- **Condomínio:** muros alinhados fechando o perímetro; **sem o puzzle do fusível** — o portão já está aberto, há luz, e o morador sai na varanda quando ela chega.
- **Desempenho:** estrada de ~28 para ~50 fps no Editor (faróis sem sombra, luzes fixas sem sombra, mata longe mais rala, distância de árvores menor, LOD mais cedo, troncos longe sem colisão).

### Rodada de ajustes (2026-12-02) — estrada e Residencial Mirante
- **Placas:** o texto estava do lado de trás do painel (de costas para quem dirige) e os postes cortavam as letras. Agora o texto fica na face da estrada, com painel refletivo e borda, e distâncias medidas até a entrada do condomínio: "CIDADE 40 km", "Residencial Mirante 1,8 km / CIDADE 40 km", "Morro do Facho / Estação Repetidora", "Residencial Mirante 400 m" e, na entrada, "← Residencial Mirante".
- **Entrada de terra** da estrada até o portão do condomínio (antes era mata fechada).
- **Sem marcadores:** as estacas com quadradinho branco das trilhas e a placa "TORRE / VILA" saíram.
- **Texto na tela:** fala e pensamento nunca aparecem juntos; o pensamento espera a legenda sair e a fala da Clear termina antes da próxima legenda.
- **Condomínio mais rico:** casas com varanda (colunas, laje, arandela, capacho), janelas de alumínio com grade, portas almofadadas, oitão e cumeeira; lotes com mureta, grade, portãozinho, portão de garagem, padrão de energia e caixa de correio; muros de divisa; calçadas com meio-fio e bocas de lobo; postes de concreto com luminária; caixa d'água coletiva; cancela e câmeras no portão; quadro de avisos ("Homem visto rondando o muro à noite"); varais, abrigos de gás, parabólicas, bicicleta à venda (casa 4), brinquedos (casa 5), cadeiras e mesa de plástico.
- **Guarita organizada:** rádio no canto, livro de ocorrências no meio, ponta direita livre para o celular carregar, com a tomada logo acima.
- **Nada flutuando:** o morador agora pisa na varanda; vasos, caixas de correio e interfone desceram para o chão; as caixas d'água que atravessavam os telhados saíram. Auditoria automática: 0 objetos flutuando ou enterrados.

### Segunda rodada (2026-12-02) — placas naturais, condomínio mais rico, neblina
- **Placas:** viraram peças do Blender (`CondoSigns.fbx`): chapa de alumínio, película verde/marrom com filete e letras em branco-gelo (fonte DIN), sujeira, escorridos e desbotado assados juntos, trilhos e grampos em U atrás, postes de tubo galvanizado. Nada emite luz: de noite só os faróis acendem a placa.
- **Condomínio (`CondoExtra.fbx`):** aquecedor solar e antenas nos telhados; rede elétrica (cruzetas com isoladores, transformador, fios entre os postes e o ramal de cada casa até o poste do padrão); lombada, tampas de bueiro, hidrante, placa "R. das Acácias", espelho convexo na saída, abrigo de lixo do lado de fora; parquinho (caixa de areia, balanço, escorregador) e quiosque com churrasqueira na faixa da frente, coleta seletiva, poste próprio; caminho de pedras e balizadores em cada lote; casinha de cachorro (casa 2); obra parada na casa 3 (carrinho de mão, escada, sacos de cimento).
- **Neblina:** fog cinza-azulado de luar e mais denso + névoa rasteira de partículas iluminadas (`Act6Mist`), que segue a câmera e acende nos faróis, postes e lanterna.

### Terceira rodada (2026-12-02) — morador varrendo, casas fechadas, sons das casas, trilhas legíveis
- **Morador (casa 7):** varre o pátio da garagem em loop, andando devagar de um lado ao outro, com a vassoura de piaçava nas mãos (avatar humanoide + IK: `Act6Morador`; se existir `Models/Morador/Sweep.fbx` da Meshy, o clipe substitui o IK). Na conversa encosta a vassoura no muro, vira de frente para a Clear e gesticula de vez em quando (`Talk_with_Hands_Open`); depois volta a varrer.
- **Casa 7:** sem a moradora na janela; a janela acesa é uma cortina fechada com a luz da sala atrás (material `HwyCurtainLit`).
- **Casa 3:** obra parada e trancada (porta e portãozinho fechados), sem mesa/mapa/lampião. O caderno da guarita diz "Casa 3: obra parada, chave com o síndico." Todas as casas com vidro.
- **Som das casas (ElevenLabs, sem NPCs):** conversa abafada (1), cozinha + cachorro no quintal (2), rádio (4), TV + passos (5), TV baixa (7). Fontes 3D com passa-baixa ("atrás da parede"), começo aleatório (`RandomStartLoop`).
- **Mais objetos (`CondoLife.fbx`):** canteiros de tijolo com plantas, lixeiras de rodas, vasos de barro, ferramentas de jardim, regador, rede na varanda (4 e 5), gaiola (2 e 5), tanque de lavar roupa, banco de quintal, arandelas acesas.
- **Trilhas:** mais largas (2,2–2,4 m) e claras, clareira maior na vegetação, acostamento de terra mais largo no terreno, pedras e troncos na beira, mourões com lampião fraco a cada ~50 m; nenhuma trilha atravessa mais o condomínio.
- **Rodada 4:** o varrer passou a ser um clipe da Meshy (texto→movimento aplicado no rig do morador, `Models/Morador/Sweep.fbx`); a vassoura é encaixada nas duas palmas a cada quadro.
- **Rodada 5:** mãos fechadas no cabo (blend shape "Punho"); antes da conversa ele leva a vassoura andando até a mureta e volta ao portãozinho; conversa em pose neutra com close no rosto (zoom) e o olhar dele na Clear; a tomada da guarita só libera depois da conversa. Teste curto: prep `hwyr5`.
- **Trilhas do ato:** na estrada, faixa melódica e melancólica (piano + guitarra com tremolo); quando a gasolina acaba, ela some e entra a faixa ambiente drone, sombria/industrial, que segue pelo resto do ato. Ambas ElevenLabs Music, em loop por baixo dos efeitos; abaixam nos diálogos e ligações.

### Rodada 2026-12-03
- **Morador:** ao parar de frente para a Clear assume o mesmo idle do vizinho do Ato 4 (Breathing Idle), braços soltos, respirando.
- **Noite mais fechada:** lua e luz ambiente ~60% mais fracas, névoa bem mais densa (a ~80 m some tudo) e pós-processamento noturno (exposição menor, menos cor, vinheta). Lampiões, postes, varandas, faróis e lanterna continuam lendo.
- **Trilhas:** melódica na estrada; drone a partir da pane.
- **Estação repetidora (2026-12-03):** mais rica (armários de telecom, esteira de cabos até a torre, tanque de diesel, ar-condicionado, placas de perigo/área restrita/RF, refletor, guarita, carretel, tambores, palete, calçada e bases de concreto). **O sinal só pega lá em cima:** a Clear sobe a escada marinheiro da torre (W sobe, S desce, degrau a degrau) até a plataforma de grade dos 20 m, sai pelo alçapão, liga para o 190 (o Lenin intercepta) e precisa descer para achar o bilhete no gerador.
- **Estação, rodada 2 (2026-12-03):** casas com estrutura de concreto armado (pilares, cinta, platibanda), porta de aço e caixilhos com grade; grupo gerador detalhado; sapatas da torre com chumbadores e aterramento; armários e placas refeitos; arame farpado no alambrado; poste de energia com transformador; extintor, aterramento, passagem de cabos, pneus, caixotes, lixo, manchas de óleo e brita. As escritas são tinta gasta e descascada, parte da textura, pouco legíveis. **No alto da torre:** a câmera balança como no navio (mais forte com a altura, trancos nas rajadas com rangido de metal), ventania forte, e acima da névoa rasteira a cidade acesa aparece ao longe.
- **Estação, rodada 3 (2026-12-03):** pátio todo de brita (com terra aparecendo onde rareou), avental de brita no portão, marcas de pneu do portão até o gerador (o caminhão do diesel), mato crescendo no pé do alambrado e nas bases, eletrodutos com caixas de passagem na parede da casa, entulho de concreto com ferragem e tábuas largadas. Na torre: três antenas de micro-ondas com radome (o que a faz "repetidora") com os cabos descendo pela perna, e luzes vermelhas de balizamento aos 40 e 60 m além da do topo.
- **Vila São Bento refeita (2026-12-03):** ruas de terra batida (principal da entrada à praça, da beira até o galpão do galão, saída para o condomínio, beco leste); 13 casas de frente para a rua, variadas (taipa, cal, tijolo e rebocos desbotados, telha ou zinco), alpendres, venezianas, degrau na porta; quintais cercados de ripas atrás (varal, lenha, galinheiro, casinha, forno de barro) formando becos e cobertura contra o Lenin, que faz a ronda pelas ruas; praça com poço diante da igrejinha; terreiro dos pescadores com a canoa nos cavaletes e o jirau. Paredes com sujeira de terra subindo do chão, escorridos de chuva e reboco caído mostrando o tijolo; peças assentadas no terreno.
- **Tempestade e o galão (2026-12-03):** ao chegar na vila começa uma tempestade (chuva forte com vento, relâmpagos, trovões; não chove dentro das casas). O galão vai para a mão da Clear (inventário, como nos outros atos) e sai dela ao abastecer. Ao achar o galão ela tem 15 s: se não pegar, o Lenin acorda e começa a ronda pelas ruas; se pegar antes, o barulho acorda o Lenin do mesmo jeito e ele vem investigar o galpão. Peças que flutuavam no terreno (troncos e pedras das trilhas, a camionete) foram assentadas por uma auditoria automática no fim da montagem.
- **Sinal no celular (2026-12-03):** chegando na estação a Clear ergue o celular e vê UMA barra ("o sinal tá voltando"); lá em cima da torre, DUAS barras antes de ligar. Na escada o celular sai da mão (as duas mãos nos degraus) e volta no topo e no chão. Placa de alta tensão agora presa no poste da esteira de cabos; as faixas que caíam sobre a porta da casa de equipamentos e da guarita foram removidas.
- **Esteira de cabos (2026-12-03):** a ponte de cabos entre a casa de equipamentos e a torre ficou legível: feixe grosso com abraçadeiras, cobertura de grade, e os cabos fazem a curva e sobem pela torre numa escadinha de cabos até a plataforma.
- **Trilha da torre para a vila (2026-12-03):** a chegada na vila era um paredão (~75°) entre o morro e o platô da vila; agora o terreno da vila emenda com o morro em 60 m e as trilhas foram niveladas (rampa contínua, no pior trecho ~35°).
- **Gatilho da vila (2026-12-03):** chegar na vila pela trilha começa a tempestade e o prazo do galão mesmo que a Clear não tenha ligado/lido o bilhete; o portão arrombado da estação abre para fora (antes as folhas abertas para dentro prendiam quem saía pela calçada).
- **Vila mais profissional (2026-12-03):** plano da vila ampliado (ruas e quintais encostam no chão), camionete estacionada no plano, postes de madeira com fiação velha (um fio arrebentado no chão), árvores de quintal, bananeiras e mata fechando as bordas, casas levemente desalinhadas e o abandono encostado onde faz sentido.
- **Fachadas da vila (2026-12-03):** muros baixos de bloco rebocado com pilares na frente de metade das casas, caixas d'água azuis em tablados, ramais elétricos do poste até as casas, e a venda ("Bar e Mercearia São Bento", letreiro de tinta apagada) com mesa e cadeiras de plástico, caixotes e tambores. O Lenin desvia dos muros (malha de navegação refeita com tudo no lugar).

- **Música de perseguição na vila** (2026-12-10): o Lenin da motosserra não tinha som de chase. Agora usa o mesmo `ChaseMusic` dos Atos 4/5/7 (KillerChaseLoop/Sting, ElevenLabs), mas BAIXO, porque a motosserra é o som prioritário:
  - volume 0,42 (≈ -6,6 dB abaixo do Ato 4);
  - prioridade de voz 96 (a serra é 32; na falta de vozes, a música cai primeiro);
  - quanto mais perto ele está, mais a música abaixa: 45% a ≤ 6 m, volume cheio a ≥ 26 m;
  - a drone do ato cai para 25% durante a perseguição e volta em 4 s;
  - fora do beat Vila, e com ela no carro, a perseguição fica bloqueada.
  Montado no HighwayLocations; prep hwychase; vídeo Ato6_PerseguicaoVila.

## Névoa nova, mais leve que a do Prólogo (2026-12-18)

- Pedido de 18/12/2026: "utilize a mesma lógica de neblina porém com menos intensidade no ato 7, 6, 5". Commitado em 294e1705 (main, com push em 18/12).
- Montagem: `ActVolumetricFogSetup` (marcador `Temp/ActVolumetricFog.pending`, conteúdo "5 6 7"). Cria a raiz `ActVolumetricFog` com:
  - a névoa iluminada (URP Volumetric Fog, Volume global de prioridade 4, perfil `Settings/ActFog/ActNVolumetricFog`);
  - a rastejante (Pure) sobre um terreno invisível feito por raios para baixo, que segue só o chão andável e passa por baixo de carro e caixote;
  - o rastro (Clear e Lenin);
  - `FX/ActFogRuntime`, que faz três coisas em jogo: põe sozinho toda luz pontual ou spot na névoa, inclusive as criadas em jogo; faz a faixa de altura seguir o chão da câmera; e faz a densidade acompanhar a névoa de distância da cena (limitada a 1,5×).
- Luzes na mão (lanterna do celular, isqueiro) acendem pouco e só a partir de 2,5 m. No primeiro teste viravam um clarão colado na lente.
- A bruma rastejante (`CreepingFogLightFollow` automático) clareia perto das luzes em volta, puxa a cor delas e dá peso 0,3 às luzes na mão.
- A névoa de distância (RenderSettings) do ato ficou como estava.
- Ato 6:
  - névoa iluminada com densidade 0,18; a lua também acende a névoa;
  - rastejante com 0,15 de densidade e lua 0,35, sobre o terreno real mais as estradas e pisos;
  - o rastro também vale para o carro;
  - a névoa de partículas antiga `Neblina` (Act6Mist) foi desativada;
  - a tempestade da vila engrossa as duas camadas junto com a névoa de distância, até 1,5×.
- Vídeo: prep `act6fog`, `Ato6_NevoaNova` (Drive 1NS4ehqP_752Ke7h0nTz5PqSb6yJEhbqP).
- **Mais leve (2ª rodada, 18/12: "diminua a intensidade um pouco"):** as duas camadas ficaram a ~70% da 1ª versão. Névoa iluminada 0,13 e rastejante 0,11. Vídeo `Ato6_NevoaMaisLeve` (Drive 1QwwqeYRaxxW41PtZIzLJ_7nqvJyqZx8h).

## Conversa livre com o morador (2026-12-20)
- Só depois da conversa do roteiro ("Falar com o morador"): ele volta a varrer e aceita [F] Conversar (ver [[Conversa livre com NPCs]]). Encosta a vassoura, vira para a Clear, conversa no close de sempre e volta a varrer. Antes do roteiro, só a interação do roteiro aparece.
- O lembrete "A tomada da guarita. O celular primeiro." espera a conversa acabar.
- Prep `npctalkmorador`. Vídeo: NPC_ConversaLivre (Drive 1jrcKl6Rz0WcNh6um8cnicSOrnwB-xZqW).
