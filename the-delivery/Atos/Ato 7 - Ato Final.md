---
tags: [ato, the-delivery]
cena: Finale
enum: ActFinal = 9
diretor: Act7Director
anterior: "[[Ato 6 - A Estrada]]"
status: jogável (colisão, despertar e travessia expandida ~390 m da periferia PBR até a Delegacia)
atualizado: 2026-12-08
---
# Ato 7 — O Impacto (Ato Final)

Continuidade direta da fuga de carro da [[Personagens#Clear|Clear]] no encerramento do [[Ato 6 - A Estrada]]. Ela entra na periferia da cidade à noite rumo à delegacia, é emboscada na esquina pela camionete do Lenin, desperta desnorteada no asfalto molhado diante do veículo em chamas e precisa atravessar ~390 m de uma região pobre da cidade — com ruas de transição escuras entre zonas e puzzles ambientais sob perseguição ativa do Lenin — até alcançar a entrada iluminada da **Delegacia (4º DP)**.

## Beats (`Act7Director` · `Act7Beat`)
1. **`NightDriveCutscene = 1`** — Cutscene controlada de direção noturna (~19 s). Clear ao volante do *Tocus* com as duas mãos no volante (`DrivingArm` + `SplitSteeringWheel`), olhar livre limitado (`±40°` yaw / `±18°` pitch), chuva noturna, postes espaçados e placas (`DELEGACIA 600 m`).
2. **`SideImpact = 2`** — Emboscada na esquina cega à esquerda. Os faróis altos da camionete do Lenin (`CarPickup`) varrem o asfalto `1,4 s` antes do choque; a trilha corta e a colisão T-bone acerta a porta do motorista (`hit-stop`, estilhaços 3D + faíscas metálicas, rodopio do *Tocus* e capotamento de `180°` da camionete) terminando em corte seco para o preto.
3. **`PostCrashWake = 3`** — Despertar desnorteado no asfalto molhado (`y = 0,25 m`, `roll = 62°`) ao lado da porta esquerda arrebentada. Pálpebras orgânicas em 3 ciclos, pós-processamento URP de concussão (`Act7ConcussionFX`), abafamento limpo (`Q = 1,0`) e zumbido no ouvido. Ao erguer o tronco/cabeça, enquadra a camionete do Lenin capotada e em chamas (`Act7VehicleFireFX`).
4. **`AftermathHook = 4`** — Controle restaurado com recuperação gradual da marcha (`0,55× → 1,0×`), checkpoint `act7-aftermath`, `PhoneFlashlight` disponível e gancho imediato: a porta empenada da camionete range revelando o banco do motorista vazio e um rastro de sangue seguindo pela avenida até desviar para o **Beco da Entrada** (`28 m`) à direita (a avenida principal está interditada por uma obra parada e um ônibus enguiçado).
5. **`SlumAlleyPower = 5` (Zona 1 — Viela Alagada · `57 m` + Travessa Escura · `42 m`)** — Clear segue o rastro de sangue pela viela pobre alagada (`WaterZone`), bloqueada por um cabo de alta tensão caído na poça (`Act7LiveWireHazard`, choque com risco real de Game Over se insistir). Entra na oficina de esquina (`Oficina do Zé · Elétrica`) com gerador industrial 3D e desliga o circuito `CIRC. 2` no quadro de 3 disjuntores (`Act7BreakerPanel`), cortando a energia do cabo — mas apagando também o único poste da viela. Após atravessar os `18 m` de água no escuro com a lanterna do celular, percorre os `42 m` sinuosos da **Travessa Escura** no breu até o Cortiço.
6. **`SlumCourtyardStalk = 6` (Zona 2 — Cortiço `60×66 m`, Bar Fechado e Beco Industrial · `37 m`)** — Checkpoint `act7-slum-courtyard`. O **Lenin** (modelo novo esquelético e carbonizado pelo acidente do carro — sem o saco; respiração ofegante 3D) entra em **patrulha ativa com risco de Game Over** (`AntagonistAI` + `KillerCapture` + `HideSpotPullOut` + `MicrophoneNoiseSensor` armado) em um pátio amplo (`60×66 m`) cercado por casas BCG reais e **4 esconderijos** (`HideSpot`). Uma moradora atrás da janela gradeada (`Act7ResidentWindow`) alerta que o homem entrou no pátio e indica o **Pé-de-Cabra** (`Item_PeDeCabra`) no beco leste (~`55 m` de distância). Clear coleta o pé-de-cabra, força a porta de aço emperrada do `BAR & SINUCA` (`Act7JammedShutter`) em **3 etapas ruidosas** (atraindo o Lenin para a frente do bar), atravessa o bar pela porta dos fundos e segue pelos `37 m` do **Beco Industrial** até o pórtico do Depósito.
7. **`ScrapyardGateEscape = 7` (Zona 3 — Depósito / Ferro-Velho `66×76 m` e Portão `0413`)** — Checkpoint `act7-scrapyard`. Amplo terreno `DEPÓSITO DE ENTREGAS — LOTE 04` (`66×76 m`) com containers (`Cargo.fbx`), ônibus sucateado (`CityBus`), gerador industrial, veículos, **3 esconderijos**, patrulha contínua do Lenin e vista direta da fachada iluminada da Delegacia ao final de uma avenida de `74 m` além das grades (`Act7ElectricGate`). Clear recupera o **Fusível Industrial** (`Item_FusivelIndustrial`) ao lado do ônibus sucateado (oeste), lê o comprovante ensanguentado na guarita a `~42 m` de distância a leste (`LoreNote` `act7.pedido0413`, revelando o código **`0413`** e a placa `KTR-0958`), restaura a energia na caixa de força (`Act7PowerBox`) e digita **`0413`** no teclado numérico (`Act7GateKeypad`, sem pausar o tempo!). O motor elétrico do portão ronca alto por **7,5 s** com giroflex âmbar, atraindo o Lenin para o clímax de fuga pelos `74 m` da **Avenida do 4º DP**.
8. **`PrecinctArrival = 8` (Chegada à Delegacia — `4º DP`)** — Avenida chuvosa de `74 m` ladeada por prédios BCG e ponto de ônibus levando à fachada institucional PBR `DELEGACIA — 4º DP · POLÍCIA CIVIL` com duas viaturas pulsando giroflex azul/vermelho (`SirenLightEffect`). Ao cruzar a praça iluminada, o Lenin interrompe a caçada e fica parado na sombra distante do portão; salva o checkpoint `act7-precinct-arrival` e dispara o evento `Act7Director.PrecinctArrived` (gancho limpo reservado para o desfecho final).

## Scripts, Cycles PBR 2K e cena
- Cena: `Assets/Scenes/Finale.unity` (montada de forma idempotente por `Act7SceneSetup.cs` + `Act7SlumsBuilder.cs` + `Act7BakedKit.cs` + `Act7PbrFactory.cs`, com `NavMeshSurface` unificado de `124×456 m` da interseção até a Delegacia).
- Modelagem & Bake Blender Cycles 2K (`Blender/build_act7_assets.py` via `realistic_kit.py`):
  - `Act7CloseProps.fbx`: quadro de disjuntores oco com porta aberta (`PERIGO ALTA TENSÃO` / `ATENÇÃO DESLIGAR EM CHUVA`), barramentos de cobre, 3 disjuntores + alavancas articuladas, pé-de-cabra forjado com pescoço de ganso, caixa de força IP65 oca para fusível cartucho 60A, teclado numérico blindado com capuz de chuva, motor elétrico do portão e janela gradeada da moradora com cortina articulada.
  - `Act7LargeProps.fbx`: portão de correr industrial `LOTE 04`, porta de aço corrugada de 24 lâminas + caixa do rolo e letreiros (`BAR & SINUCA`, `OFICINA DO ZÉ`, `DEPÓSITO DE ENTREGAS — LOTE 04`).
  - `Act7Architecture.fbx`: 3 sobrados/casas reais de periferia brasileira (`PeriferiaSobrado_A/B`, `PeriferiaCasa_C`, eliminando 100% das casas BCG low-poly na área jogável) e a fachada institucional da `DELEGACIA — 4º DP · POLÍCIA CIVIL` com brises verticais, colunata, corrimãos em inox e saguão iluminado visível.
- Catálogo brasileiro assado do projeto (`204` malhas Cycles PBR integradas via `Act7BakedKit.cs` de `Act7`, `Highway` e `Street`) + duas viaturas policiais reais `Interceptor.prefab` convertidas para `URP/Lit` com `SirenLightEffect`.
- Runtime: `Act7Director.cs`, `Act7CrashCutscene.cs`, `Act7ConcussionFX.cs`, `Act7VehicleFireFX.cs`, `Act7LiveWireHazard.cs`, `Act7BreakerPanel.cs`, `Act7BreakerSwitch.cs`, `Act7ResidentWindow.cs`, `Act7JammedShutter.cs`, `Act7PowerBox.cs`, `Act7GateKeypad.cs`, `Act7ElectricGate.cs`, `Act7SlumStalkerController.cs`, `Act7ZoneTrigger.cs`.
- Teclas de debug (Editor / Development Build): `1` Direção · `2` Impacto · `3` Despertar · `4` Pós-Colisão · `5` Viela Alagada · `6` Cortiço/Bar · `7` Ferro-Velho `0413` · `8` Chegada à Delegacia (bloqueadas automaticamente enquanto o teclado `Act7GateKeypad` está aberto).
- Seleção de Atos: submenu completo do Ato 7 em `ActSelectUI.cs`.

## Áudios externos (ElevenLabs v3)
- Pasta do projeto: `Assets/_Project/SoundEffects/Act7/` (todos os efeitos de impacto, incêndio e os 7 novos efeitos da periferia gerados em `eleven_text_to_sound_v3`: `Act7_LiveWire_BuzzSparks`, `Act7_Breaker_ClunkOff`, `Act7_Shutter_MetalPry`, `Act7_Keypad_KeyBeep`, `Act7_Keypad_BeepAndUnlock`, `Act7_ElectricGate_MotorSlide`, `Act7_Lenin_InjuredBreathLoop`).
- Vinculação automática pelo `Act7SceneSetup.cs` / `Act7SlumsBuilder.cs` (com `forceToMono` nos clipes 3D).

## Passe de realismo das texturas (2026-12-08)
- `Act7TextureRealism.cs` (passo 13 da montagem; `Temp/Act7Texture.pending` audit/fix): fachadas BCG refeitas no mesmo atlas (reboco ocre, tijolo, cimento cru, pintura clara encardida, escorrido de chuva e umidade), sujeira macro em pisos/muros/calçadas, cubos com UV em metros, contêineres/armários religados ao atlas assado, letreiros TMP com tinta gasta.
- Viaturas brasileiras: atlas sem "POLICE"/xerife/911, placa Mercosul, "190", adesivo **POLÍCIA CIVIL · 4ª Delegacia** nas duas portas.
- Delegacia em atlas próprio (`Act7Precinct.fbx`, grupo `precinct` do `build_act7_assets.py`).
- Vídeo: prep `act7texturetour`.

## Lenin queimado (2026-12-08)
- O Lenin saiu do acidente do carro com a pele queimada: o lado esquerdo do rosto está em carne viva, o olho foi atingido, há crostas carbonizadas e o pescoço e as mãos também estão queimados.
- **v2 (mais grotesco):** a cabeça inteira está carbonizada, uma crosta preta rachada com carne viva nas fendas, feridas úmidas e o cabelo queimado. Pescoço, mãos e antebraços também estão atingidos; a roupa colada ao corpo só fica chamuscada.
- **v3 (corpo):** a frente do casaco e da camisa queimou e o dorso aparece carbonizado e rachado, com feridas. O resto do casaco tem furos de queimadura com borda de tecido torrado e está mais chamuscado.
- O saco de estopa queimou no acidente, então o rosto fica exposto. A moradora agora diz "todo carbonizado, a cara preta e rachada em carne viva".
- Texturas: `Blender/build_lenin_burned.py` → `Textures/LeninBurned/`, material `Lenin_Burned.mat` aplicado só no Ato 7.
- Vídeo: prep `act7leninburned`.
- **Modelo novo (2026-12-08):** o Lenin do Ato 7 foi refeito do zero na Meshy, a partir de uma imagem aprovada que virou modelo 3D e depois foi rigado. Ele está esquelético e carbonizado: costelas e esterno à mostra com fendas em carne viva, crânio quase exposto sem lábios, restos do casaco queimado colados aos ombros e braços. Fica em `Models/Act7/LeninCharred`, importado como Humanoid e animado pelo AntagonistFSM. Os Atos 5 e 6 seguem com o Lenin antigo.
- **Cutscene "Lenin emerge das chamas" (2026-12-08):** ao cortar o `CIRC. 2` (o primeiro puzzle), a tela escurece e corta para a camionete em chamas no cruzamento. A cabine estava vazia porque ele tinha sido arremessado e estava caído no fogo do outro lado. O Lenin carbonizado se ergue de dentro das chamas, soltando brasas e fumaça, e vem mancando até a câmera, que fecha no rosto com o susto-base. A imagem volta para a Clear: "Esse barulho lá atrás... não. Não pode ser ele. Ele tá vivo... e tá vindo." Script `Act7LeninEmergeCutscene`, disparado pelo `Act7Director` no evento `AlleyPowerCut`; prep `act7leninemerge`.
  - Levantar (2026-12-08): ele aparece caído de bruços na frente da camionete, se arrasta e se ergue com uma animação de levantar feita sob medida na Meshy. Depois segue andando, sem endireitar o tronco.
  - Trilha (2026-12-08): uma trilha sinistra (ElevenLabs) entra quando ele começa a se levantar e cresce até o close no rosto, onde entra o susto.
  - A trilha do Lenin passa a tocar em loop do momento em que ele se ergue até o fim do ato (Cortiço, ferro-velho e delegacia).
  - Acabamento (2026-12-08): a fala do quadro de luz não aparece mais por cima da cutscene (a dica da lanterna volta depois); som de ossos estalando e pele queimada rachando quando ele se levanta (ElevenLabs); caminhada mancando nova (Meshy), sem o braço esticado.
- **Fogo da camionete refeito (2026-12-08):** chamas com textura nova de línguas turbulentas (antes eram cones chapados), poças de combustível queimando no asfalto e brasas no chão.
- **Iluminação fria (2026-12-08):** luar mais azul, sombras puxadas para o azul e postes/refletores de passagem em luz fria de mercúrio; o laranja do fogo, dos latões e o vermelho do Lenin ganham contraste.
- **Interior da delegacia (2026-12-08, fase A do desfecho):** o térreo do 4º DP agora é oco e mais fundo. Entrada de vidro → antessala com porta de aço → saguão com balcão e um policial sentado (modelo novo da Meshy) → Registro de Ocorrências, sala do Delegado, corredor, carceragem (2 celas), arquivo, vestiário e arsenal (revólver .38 no armário de armas). Paredes com barra verde a óleo, fluorescentes, chuva só do lado de fora.
  - 6 esconderijos: armário do Registro, sob a mesa do Delegado, entre as estantes do arquivo, armário do vestiário, armário do arsenal, atrás do balcão.
  - Beat 9 "PrecinctLobby" (breve segurança): a trilha do Lenin morre, o coração desacelera, o celular desce. Apagão pronto (fluorescentes engasgam, emergência vermelha).
  - Próximas fases: B = conversa com o policial, socos amassando a porta de aço, apagão e decapitação; C = caçada, revólver e combate de 5 acertos.

## Emboscada no balcão (Beat 10) — 2026-12-08
- "Falar com o policial" no balcão → cutscene em primeira pessoa, só legendas: o policial manda fechar a porta de aço; Clear conta do homem que a segue; quando fala do assassino, socos amassam a porta (grito abafado); o policial debocha ("é o Zé do 102 de novo"); silêncio; apagão com luz de emergência vermelha; o Lenin carbonizado surge atrás dele e arranca a cabeça (jorro, poças, corpo cai).
- Beat 11 (caçada) começa: lanterna do celular, trilha do Lenin, "Corre. CORRE!", ele sai investigando; pista do arsenal.
- Scripts: Act7PrecinctAmbush, Act7PrecinctCopTalk. Sons ElevenLabs Act7_Precinct_*. Animações Meshy do Lenin: grito, golpe, tiro, cambaleio, morte.
- Pendente (fase C): revólver, 5 acertos, fuga/retorno da criatura, fim do ato.

## Confronto com o revólver e fim do ato (Beats 12–13) — 2026-12-08
- No arsenal, "Pegar o revólver": um .38 de seis balas (+18 de reserva). Botão esquerdo atira (cadência de revólver), botão direito firma a mira (menos tremor, leve zoom), R recarrega. A mira treme de verdade, mais ao andar ou correr; cada tiro dá um coice. O celular passa para a mão esquerda.
- Cada acerto no Lenin: sangue, reação (impacto ou cambaleio), ele foge correndo para longe da Clear, some no escuro e volta ~14 s depois por outra entrada. Enquanto foge, as balas não contam. O tiro faz barulho e o atrai.
- O 5º acerto o derruba de vez. Pensamentos finais, sirenes lá fora, fade para o preto e o ato é concluído (volta ao menu).
- Scripts: PlayerGun, Act7WeaponPickup, CreatureHealth/CreatureHitbox.

## O celular quebrado e o isqueiro (2026-12-08)
- No impacto do início do ato o celular da Clear quebra. Ao acordar, ela tenta ligá-lo: a tela trincada pisca e apaga ("Não... morreu. A tela tá toda rachada."). Ela o larga no asfalto e diz "Sem celular... sem luz. Só o isqueiro no bolso."
- Daí em diante a luz é um isqueiro descartável:
  - chama pequena, quente e trêmula, que se inclina quando ela anda;
  - círculo de luz curto;
  - acende e apaga com Interagir olhando para o nada;
  - com a chama acesa, o Lenin a enxerga melhor.
- No confronto final ela segura o isqueiro na mão esquerda e o revólver na direita.
- Os pensamentos sobre a "lanterna do celular" agora falam do isqueiro.

## Pente fino do level design (2026-12-08)
- **Sem limbo:** os corredores do ato ficavam soltos sobre um chão enorme e vazio. Agora um preenchimento urbano (~600 casas de favela, muros e lajes) fecha todo o espaço fora das rotas; auditoria automática: 0 raios no limbo, todas as rotas completas.
- **Sul fechado depois da batida:** o poste derrubado no acidente cai atravessado na avenida, com fios soltando faísca no asfalto molhado. Só aparece depois do despertar (o carro da introdução passa por ali).
- **Isqueiro novo:** silhueta de isqueiro descartável clássico (corpo vermelho oval, capuz cromado, roda de pedra), segurado em três quartos; a chama ilumina o mundo sem estourar o corpo.
- Vídeo: Ato7_PenteFino.mp4 (Drive / Desktop HQ).

## Ajustes por partes (2026-12-09)
- Isqueiro refeito como isqueiro **metálico de tampa** (aço escovado, chaminé perfurada, roda de pedra), tampa aberta quando aceso.
- Porta da Oficina do Zé (quadro de disjuntores) encaixada no vão: batente do tamanho do vão, folha dentro do batente.
- Cutscene do Lenin carbonizado: o levantar emenda na caminhada sem o "pulo" para cima.
- Vídeos: Ato7_LeninLevantar.mp4 e Ato7_PortaIsqueiro.mp4 (Drive / Desktop HQ).

## Chuva, fogo e objetos soltos (2026-12-09)
- **Pontinhos no céu**: eram as fagulhas do incêndio (subiam ~14 m e não apagavam) + 18 esferas "luzes da cidade" soltas no ar + janelas do horizonte fora das torres giradas. Fagulhas agora vivem 0,55–1,25 s e esfriam/somem; esferas removidas; janelas coladas na fachada real (ou removidas).
- **Fogo flutuando perto do carro**: a poça de combustível era filha da camionete capotada (ficava a ~1,3 m do chão). `Act7VehicleFireFX` assenta a âncora no asfalto a cada quadro.
- **Chuva**: a rotação do emissor girava a escala (cortina de 0,5 m). Agora tampa 56×56 m, 13 000 gotas/s, todas chegam ao chão; não chove dentro da oficina, bar e guarita.
- **Objetos sem apoio**: `Act7FloatAudit` (auditoria + `Fix` no fim do setup) — 0 peças soltas. Braço na luminária da viela, transformador encostado no fuste do poste, varal no chão.
- Vídeo: Ato7_ChuvaFogoFlutuantes (Drive + Desktop HQ).
- **Árvores dentro de casas/prédios (início do ato)**: as árvores da avenida eram plantadas a 9,2 m do eixo, onde depois entram os prédios BCG e o preenchimento urbano. `Act7FloatAudit.RemoveVegetationInsideStructures` (fim do setup) testa tronco e copa contra as construções: replanta no lugar livre mais próximo (calçada/quintal, fora da pista) ou remove. Resultado: 7 replantadas, 6 removidas. Vídeo: Ato7_ArvoresForaDasCasas.

## Revisão de sobreposições no ato todo (2026-12-09)
- **Auditoria** `Act7OverlapAudit` (marcador `Temp/Act7OverlapAudit.pending`, saída `Temp/Act7OverlapAudit.txt`): par sobreposto = a superfície de uma peça corta o MIOLO (60%) da outra; encostar não conta.
- **Prédios BCG da avenida**: eram postos por passo de 16 m sem olhar o vizinho → um dentro do outro e dentro dos muros de esquina. `ResolveBcgOverlaps`: 4 afastados de muro, 7 deslizados ao longo da rua, 11 removidos (os das esquinas têm prioridade; o preenchimento fecha o vão).
- **Adereços/casas do kit** (`ResolveOverlaps`, antes do preenchimento e no final): empurrados para fora pelo menor caminho (casco convexo × malha) — casas da periferia fora dos muros, poste, placa, bicicleta, lixeira, ar-condicionado, eletrocalha, mato. Portas, batentes, portões, prédios e peças com script nunca se mexem.
- **Preenchimento urbano**: cada casa/muro novo é testado contra o que já existe antes de nascer.
- **Árvores**: tronco e copa testados; replanta perto ou reduz a escala (×0,8/0,65/0,5) antes de remover — 7 ajustadas, 3 removidas.
- Manuais: barreiras de concreto saíram de dentro do tapume, caçamba da esquina entre grade e muro.
- Pares restantes são juntas propositais (pilar no canto do muro, folha no batente, portão nos pilares, grades da cela).
- Vídeo: Ato7_SemSobreposicao.

## Rodada de level design, água, trilha e encaixes (2026-12-10)
- **Fio do poste**: virou cabo de verdade (tubo de borracha preta de 2,4 cm, malha `Meshes/Act7/Act7LiveWireCable`) que despenca do poste, pousa na água e corre ~2 m meio afundado até a ponta rompida (capa rasgada + 7 fios de cobre em leque). O arco azul ficou só na ponta (cobre → água), pisca, e cada descarga abre um anel na água. Sem energia o arco some e o cabo fica.
- **Água da viela = água do Ato 5**: material `Act7_FloodWaterRipples` (shader TheDelivery/ShipWater), `WaterRipples` (anéis dos passos e espirros), passos de vadear `ShipWadeStep_01..05`, gotículas `Ship_Drip`; a chuva abre anéis pequenos (`Act7RainRipples`).
- **Trilha de suspense pós-cutscene**: `SoundEffects/Act7/Act7_SuspenseExplore_Loop.wav` (ElevenLabs eleven_music_v2_5, 36 s → loop de 33 s com emenda cruzada; 540 créditos). Entra só quando a cutscene do Lenin se erguendo acaba e a Clear volta a andar (`Act7Director.StartSuspenseMusic`); a trilha da cutscene sai em fade nesse instante. Zonas 2/3/4 usam o suspense; a caçada na delegacia continua com a trilha do Lenin.
- **Pátio do Cortiço → becos** (`Act7CorticoAlleys`): 10 quadras de barracos (112 casas de 1–2 andares, recuos/cores variando a cada 3–5,5 m, 348 peças de fachada FV_*: portas, janelas gradeadas, AC, medidor, cano, fios, botijão, caixa d'água, parabólica, vergalhão), vielas de 3–4 m, travessas, quarteirão central como quintal e largo na frente do bar. Esconderijos, latões, postes, poças e a patrulha do Lenin foram para dentro das vielas; ponto de ônibus e carro saíram. Rotas conferidas (moradora, pé-de-cabra, bar, patrulha).
- **Bar** (`Act7BarDressing`): sinuca com luminária baixa e bolas, tacos, prateleira de garrafas, balcão novo (o `Counter.fbx` importava vazio), copos/garrafas/rádio no balcão, 4 banquetas, 2 mesas com cadeiras + uma caída, ventilador de teto girando, fluorescente piscando, cartazes, quadro de avisos, engradados, botijão, vassoura, lixo. Corredor do meio livre até a porta dos fundos.
- **Portas do bar**: fundos com vão exato da folha (1,0 × 2,1), batente em escala 1 centrado na parede (antes escala 1,15 com fresta dos lados e batente atravessando a verga); porta de aço com caixa do rolo e trilhos na face da fachada (antes enfiados na parede/verga), marquise e letreiro subiram 14 cm.
- **Moitas flutuando depois da água**: o nivelamento usava a caixa de todos os LODs e o LOD1 desce abaixo do pivô → `ComputeBounds` usa só o LOD0 e um passe final `GroundVegetation` assenta toda vegetação pelo LOD0.
- Vídeo: Ato7_BecosBarAguaTrilha.

### Ajustes (2026-12-10, tarde)
- **Som de água depois da poça**: no Ato 7 a Clear anda com o loop genérico de passos (sem clipes avulsos); a `WaterZone` (do Ato 5) só devolvia clipes avulsos ao sair, então os passos de vadear ficavam para sempre. Agora `PlayerController.CaptureFootsteps/RestoreFootsteps` guarda e devolve modo + clipes + volumes. Vale também para o Ato 5.
- **Becos do Cortiço v2 (nada sem apoio)**: esquinas viraram casas próprias (antes dois barracos se atravessavam na quina); peça de fachada só entra se couber inteira na parede (largura do lote, abaixo do teto/cinta, sem encostar noutra peça); parabólica (do kit, de parede) saiu do meio da laje e foi para a fachada; caixa d'água, vergalhão e mureta só em laje; zinco reto sobre a parede com pneu segurando; cano de descida do chão ao teto; sobrados com térreo pintado, cinta de concreto e andar no tijolo; degrau, vasos e botijão nas portas.
- **Fios**: os 3 fios de 40 m (poste a poste por cima dos telhados, um terminando no ar no quintal) saíram; os fios de "gato" agora vão só entre suportes chumbados na parede (atravessando o beco ou correndo pela fachada) e do topo dos postes até o suporte mais perto, testados com Linecast para não atravessar casa.
- As duas luzes dos becos leste/oeste (pontos soltos a 4 m de altura) ganharam arandela na parede (`Act7CorticoAlleys.WallLamp`).
- Vídeo: Ato7_AguaPassos_BecosApoiados (prep act7wadeexit).
- **Isqueiro ilumina mais a região** (pedido jogando): além da luz da chama (agora 7 de intensidade, alcance 8–9 m), uma luz larga e quente sem sombra ("LuzRegiao", 22, alcance 14 m) fica 1,4 m à frente e um pouco acima da mão — o chão molhado e escuro dos becos (albedo ~0,1) só lia com essa força. Encostada numa parede ela recua (raycast) para não acender o outro lado. Apaga junto com a chama. Vídeo: Ato7_IsqueiroMaisLuz.
- **Trilha de suspense sem piano** (o usuário gostou da composição, menos dos toques de piano): sem créditos para gerar de novo (30 de 10.000 até ~27/12), a própria faixa do ElevenLabs foi editada — nada sintetizado. O piano entra no começo dos compassos de 5, 13, 21 e 29 s (e na cauda da emenda em 0 s); o grave abaixo de ~220 Hz (pulso/drone) fica original e, nesses compassos, tudo acima de ~245 Hz vem do compasso anterior (4 s antes, sem piano), com transições de 60 ms e emenda do loop suavizada. Medido: os compassos com piano ficaram no nível dos limpos em 150–300, 300–380 e 400–520 Hz. Original com piano guardado na Área de Trabalho (Act7_SuspenseExplore_Loop_ORIGINAL_comPiano.wav). Vídeo: Ato7_TrilhaSemPiano (prep act7suspensemusic).
- **Música de perseguição no Ato 7** (2026-12-10): reutiliza o mesmo `ChaseMusic` dos Atos 4/5 (KillerChaseLoop + KillerChaseSting, ElevenLabs), que entra quando o Lenin passa a Chase/Attack. O `ChaseMusic` ganhou eventos (ChaseStarted / ChaseLost / ChaseEnded), `Active`/`Level01` e `Suppressed`. O Act7Director bloqueia a perseguição nas cutscenes (direção, batida, despertar, Lenin se erguendo, emboscada, desfecho), então a música de cena nunca é cortada. Enquanto há perseguição, ele atenua a trilha de exploração (suspense e trilha do Lenin na caçada da delegacia) até 0 em 0,6 s; quando o Lenin a perde (despistou ou ela se escondeu), devolve a trilha em 4 s, por cima dos fades dos beats (BedDuck). No Ato 7, o chase entra em 0,35 s, segura 2,5 s depois de perdê-la, some em 3 s (0,9 s escondida). Prep act7chasemusic; vídeo Ato7_MusicaPerseguicao.

## Depósito nível 2, presença do Lenin e rádio do bar (2026-12-11)
- **Ferro-velho com level design de verdade** (`Act7DepotDressing.BuildLevel2`, kit novo em `Blender/build_act7_depot.py`, packs a 2K: Act7DepotHeap / Rows1 / Rows2 / Yard / Extras). A pista central deixou de ser uma reta aberta da entrada até o portão:
  - **Monte de sucata** (12 × 11 × 4,4 m, ~210 peças assentadas pela normal: vigas, chapas pintadas, pneus, tambores, portas de carro, geladeira, máquina de lavar, canos, vergalhão, bicicletas) no meio da pista + **guindaste de eletroímã** sobre esteiras ao lado (lança sobre o monte, ímã com sucata grudada, giroflex, farol de trabalho na lança). Corta a linha de visão entrada→portão, vira o marco do pátio e cria um **laço**: passagem estreita a oeste (monte × carros do desmonte) e por baixo da lança a leste.
  - **Labirinto de prensados** (leste-sul): 4 fileiras únicas (A 12 m, B 12 m + fardo encostado, C 8 m + fardo encostado, D 16 m) de 2,3 m — bloqueiam a visão — com corredores de 4–5 m desencontrados e uma travessa no meio. Caixa d'água foi para o canto SE.
  - **Beco dos contêineres**: contêiner 40' "TRIUNFO" paralelo aos de 20' forma um corredor de 7,5 m até o portão.
  - **Abrigo no contêiner aberto** "MAR-SUL" (nordeste, portas abertas para a pista): colchão, cobertor, caixote com tocos de vela ACESOS (luz tremida), sacos, PETs, lona azul pendurada — **4º esconderijo da Zona 3**, atrás da lona (`HideSpot_Z3_ConteinerAbrigo`).
  - **Cercas improvisadas** (zinco com tábua "CUIDADO CÃO", paletes amarrados com lona rasgada, alambrado com sombrite rasgado): bolsão sudoeste com um painel faltando (laço com a oficina), corredor das baias separado da pista, gaiola das baterias.
  - **Peças únicas de composição**: carroça de catador ("DEUS É FIEL"), palete de motores, palete de baterias com placa, pilha de rodas, radiadores cintados, bobinas de cabo + bag de cobre.
  - Patrulha do Lenin mantida (WP3 cai num corredor do labirinto, WP2 no beco dos contêineres).
- **Presença sombria do Lenin** (`Act7KillerDread`, no Act7_LeninStalker): o escuro anda com ele — luzes num raio de 11 m gaguejam e quase apagam quando ele passa (voltam depois; giroflex/piscas com script ficam de fora), a chama do isqueiro encolhe e engasga (`Act7Lighter` lê `Act7KillerDread.Level`), a imagem fecha (vinheta quase preta, exposição −0,9, saturação −55, grão; volume próprio abaixo da concussão), o corpo fumega (fumaça preta no tronco, névoa escura rasteira nos pés, brasas nas rachaduras) e uma brasa vermelha "respira" no peito. Nível sobe com proximidade, perseguição e quando ela o encara; desce devagar. Desligado no recuo da Delegacia e quando ele está invisível em cutscene. Prep `act7dreadshow`.
- **Rádio do bar**: o que aparecia com a base para fora era da versão antiga (ficava na ponta do balcão, z 222,15–222,51 com o balcão terminando em 222,2). O bar novo (`Act7BarDressing`, pack Act7BarFurniture agora assado em 2K — o 4K não cabia na memória) põe o rádio inteiro sobre o tampo do armário de pia.
- **Ajustes após o primeiro vídeo (2026-12-11, noite)**:
  - Rádio do bar afastado da parede (x +0,16, yaw 82°): a antena entrava 0,14 m na prateleira de garrafas (começa a 1,20 m). Agora fica entre x 43,56–43,71, dentro do tampo inox (até 43,76). O tour `act7barshow` acende o isqueiro e entra atrás do balcão para mostrar o rádio.
  - Contêiner-abrigo com forro interno encardido (material `ContInterior` nas paredes e no teto por dentro): a chapa branca estourava com o isqueiro a 1 m.
  - **Isqueiro se adapta ao espaço** (`Act7Lighter.MeasureOpenness`): 10 raios em volta da cabeça medem a distância até as paredes. Em lugar apertado, a luz de região cai até 20% e a da chama até 55%. Na rua nada muda.
  - Brasa no peito do Lenin mais forte (alcance 3,2 m, 0,55–2,15 respirando) e brasas maiores: no breu, ele chega como um vulto avermelhado antes de aparecer inteiro.
  - `act7dreadshow` refeito: ele vem pela passagem oeste do monte, contorna o poste do refletor e as caçambas e para diante dela.
  - Gatilho `Temp/RestartEditor.pending` (`RestartEditorMarker`) salva e reabre o projeto, para liberar a memória do Unity antes dos bakes do Blender.
- **Som da presença do Lenin** (2026-12-11): drone grave de 8 s em loop gerado no ElevenLabs (SFX v3 com loop, 27 créditos; `SoundEffects/Act7/Act7_Lenin_PresenceDrone.wav`). Fica meio 2D, com o volume seguindo `Level`^1,25 até 0,85, e desce até 8% no tom quando ele está em cima dela. Junto vai um crepitar de brasa 3D no peito dele (alcance 11 m), tirado do fogo dos barris com só as estalidas (passa-alta de 1,4 kHz; `Act7_Lenin_EmberCrackle.wav`). Os dois somem quando ele está suprimido (delegacia, cutscene). A conta do ElevenLabs ficou com ~3 créditos até 26/12.

## Entrada da Delegacia, portas e cutscene do policial refeitas (2026-12-11, noite)
- **Z-fighting na soleira**: o 3º degrau da escadaria e a base de granito do prédio tinham o topo na mesma altura (0,48 m) numa faixa de 20 cm bem na frente da porta. O degrau agora termina onde a base começa (`build_act7_assets.py`, pack `precinct` reassado).
- **Porta dupla de vidro de verdade** (`Act7PrecinctInteriorBuilder.BuildGlassDoor` + `Act7SwingDoor`): o vão central da fachada era só caixilho — a Clear atravessava. Agora são duas folhas de vidro temperado transparente com caixilho de alumínio e puxadores de inox, que abrem para dentro da antessala com "Abrir a porta de vidro". Vidros fixos nas laterais (com collider: antes dava para passar pelo vão lateral) e na bandeira.
- **Porta de aço começa fechada**: depois da porta de vidro, a de aço bloqueia a passagem até a Clear abrir ("Abrir a porta de aço"). Fechar só fica disponível quando o policial pede.
- **Policial novo (Meshy, 44 créditos)**: imagem nano-banana-pro → modelo meshy-t2.5 smart-topology 22k com textura PBR → rig → 5 animações **sentadas** da biblioteca: sentado parado (33), respondendo (307), abanando o dedo (355, no "tá vendo muito filme"), mãos na cabeça recostado (356, no deboche) e cochilar (268, acelerado 2,2× = o corpo desaba na cadeira depois da decapitação). As antigas Talk/Mock/Dead eram de pé e o tiravam do assento. Arquivos antigos guardados no scratchpad.
- **"Fecha essa porta aí, moça"**: a cutscene devolve o andar e a Clear vai fechar a porta de aço ela mesma (o policial insiste a cada 13 s se ela demorar). Fechada, a câmera a leva de volta ao balcão e a conversa continua.
- **Aparição silenciosa**: no apagão ela está de costas, olhando a porta — é aí que o Lenin é posto atrás do policial, fora do quadro. Quando ela se vira, ele já está lá no escuro e a luz de emergência o revela. Sem JumpscareHit, sem tranco de câmera, sem filtro de ruído: só o drone grave da presença dele (`revealDrone`, 2D, entra em 3,5 s e sai em 4 s ao devolver o controle).
- **Sem filtro de ruído na conversa**: `Act7KillerDread.HardOff` (via `Act7SlumStalkerController.SetCutsceneSilence`) zera na hora vinheta, grão, drone e crepitar da proximidade durante toda a cutscene.
- **Risada tirada**: o grito abafado (`MuffledScream`) que tocava do outro lado da porta depois do primeiro soco saiu.
- Prep `act7precinctdoors` (praça → porta de vidro → porta de aço → policial → fechar a porta → emboscada).
- **Correções após teste (2026-12-11, madrugada)**:
  - **Chão em frente à Delegacia**: o asfalto da avenida ia até z 413,3 e se sobrepunha à praça (as duas lajes com o tampo em y 0) em 254 m² — o glitch era esse, não a soleira. O asfalto agora vai de z 338,3 (fim da terra do ferro-velho, outra faixa de 0,6 m sobreposta) até 397,8 (início da praça). Praça estreitada para x 34–66 (não entra mais sob os muros), faixa amarela 4 mm abaixo das poças, tampa de bueiro 6 mm acima do asfalto. Ferramenta nova `CoplanarProbe` (Temp/CoplanarProbe.pending "x0 x1 z0 z1 [y0 y1]") lista pares de faces horizontais coplanares que se sobrepõem — a avenida e a praça ficaram limpas.
  - **Porta de aço começava aberta**: a folha do Blender vem espelhada em X (x local −1..0), então com a dobradiça em 0° ela ficava encostada na parede, ao lado do vão — "fechada" no código, aberta na tela, com um collider invisível no vão. Agora fecha em 180° (`Act7SwingDoor.closedYaw`) e abre 100° para dentro do saguão; collider e amassados dos socos (`DentSecurityDoor` mede por |x| e empurra para o saguão) acompanham. Vídeo: Ato7_Delegacia_PortaAco_ChaoPraca.
  - **Sem "raio de terror" na conversa**: o batimento por proximidade (`ProximityHeartbeat`) e o granulado de ruído que o segue (`FearGrain`) contam qualquer killer ATIVO num raio de 12 m — e a cutscene ativa o Lenin escondido atrás da parede, a ~5 m. Nova trava `ProximityHeartbeat.ScriptedSilence`: ligada do início da conversa até a Clear recuperar o controle depois da decapitação (começo da caçada final); `OnDisable` da emboscada e o `BeatPrecinctHunt` destravam por garantia. O coração "calmo" do saguão (0,12) também cala na conversa. Medido em jogo: batimento, granulado e pavor 0,00 durante toda a cutscene; na caçada o batimento volta (0,85). Vídeo: Ato7_Delegacia_SemTerrorNaConversa.
  - **Cutscene do balcão com mais realismo e tensão (2026-12-12), sem vozes nos diálogos** (legendas só). Tudo com takes ElevenLabs JÁ PAGOS (conta com 3 créditos até ~27/12), cortados/filtrados/nivelados — nada sintetizado.
    - Novo `Act7PrecinctSoundscape` (vale também na exploração do saguão): room tone da delegacia (`Act7_Precinct_RoomTone`, do FluorHumLoop que nunca tinha entrado na cena) que segue o nível das fluorescentes (oscila na piscada, morre no apagão); rádio da mesa do policial com rajadas de squelch + chiado (`Act7_Precinct_RadioBurst_01..04`, só o trecho limpo de 0–3,3 s do HwyRadioStaticLoop — depois disso o take tem fragmentos de voz); chuva e cidade abafadas por passa-baixa lá dentro (3,2 kHz na antessala, 2,3 kHz com a porta de aço aberta, 620 Hz fechada).
    - Linha do tempo: rádio chia na chegada; sirene passa longe durante o pedido de ajuda; antes do 1º soco a maçaneta trancada é testada do outro lado + 1,5 s de silêncio; cada soco faz a folha dar tranco no trinco (`Act7SwingDoor.Jolt`), solta poeira do batente e faz as fluorescentes engasgarem (`Act7PrecinctInterior.Flicker`) com zumbido; o batente geme no 3º; a cadeira range quando o policial se recosta. No silêncio: arrasto de metal na folha → porta de vidro lá fora → passos indo embora pela calçada (o olhar acompanha) → "...Parou?" → cachorro dos fundos late e cala (ela vira a cabeça) → nova fala do policial "Viu? Cansou. Bêbado é assim mesmo..." → trovão abafado, luz engasga e ela olha a lâmpada → porta bate nos fundos à esquerda, ela vira de supetão para o Registro (apagão aí: o ponto atrás do policial fica 90° fora do quadro) → relé da luz de emergência → aparição. Respiração contida da Clear (HidingPanting, sem fala) sobe no silêncio e PRENDE na aparição; sangue pingando do balcão depois do golpe; câmera "na mão" (balanço + respiração que crescem com a tensão).
    - Medido: cutscene 75,6 s (era 51,9), sem clipping; terror/granulado seguem 0 até a caçada. Clipping que JÁ existia: entrada pela praça (~17 s do prep) e início da caçada (trilha + coração + fôlego). Vídeo: Ato7_Delegacia_TensaoSonora.
  - **Grito e golpe na revelação (2026-12-12):** a animação de grito do Lenin (agacha, inclina o tronco, grita) tocava muda — agora sai `Act7_Precinct_LeninRevealScream` da cabeça dele, 0,12 s depois do início da animação (rugido rouco do take da morte dele, 0,1–2,3 s antes dos gorgolejos, + o grito furioso "abafado" clareado com +8 dB acima de 2,2 kHz). O golpe no policial não tinha som no impacto porque o take da decapitação começava quase mudo (−75…−35 dB no 1º segundo, pico só 1,2 s depois): agora `Act7_Precinct_CopStrike` = pancada seca (AlleyFightThud mais grave) + estalo e rasgo da decapitação alinhados no impacto (−9 dB RMS nos primeiros 150 ms). Medido na gravação: grito 101,9–103,8 s sobre o agachar/inclinar; pancada no quadro da mão na cabeça. Vídeo: Ato7_Delegacia_GritoEGolpe.
  - **Segundo policial na cutscene do balcão (2026-12-12):** depois da decapitação, o agente da sala do Delegado sai pela **porta da direita** (vão da parede leste, x=56) com lanterna de peito. Passos, clique da lanterna e o rádio dele chegam antes; legenda "Moura?! Que gritaria foi essa?". Ele trava ao ver o corpo sem cabeça e a criatura (susto "Stand Dodge", "Meu Deus. MEU DEUS!"), **tenta sacar** o revólver (saque espelhado para a mão direita, do lado do coldre, com o engatilhar), "PARADO! PARADO, PORRA!", e **recua para a porta atirando**: 5 tiros, cada um com clarão, tranco do Lenin, jorro escuro e zumbido no ouvido. As balas não param o Lenin: ele contorna o balcão correndo (clipe da caçada) e o abate na porta. O 6º tiro sai para o alto, no reflexo; o agente cai de costas para dentro da sala, com o facho varrendo o teto. Silêncio, e o Lenin se vira para a Clear; **só então o controle volta** (caçada). A Clear recua na diagonal até (47,6; 415,7) para os dois caberem no quadro.
    - Modelo novo na Meshy (REST): agente jovem, camisa grafite, colete preto sem marcas e coldre. Ações 156/236/233/183, 41 créditos (saldo 535). Fica em `Models/Act7/PrecinctCop2` e no controlador `PrecinctCop2.controller` (Walk = Walking.fbx, Dodge, Draw espelhado, AimBack no lugar, Fall). Fica inativo e sem colisor até a cena (`AgenteDelegado`).
    - Nova luz de emergência `Emergencia_Delegado` sobre a porta do Delegado. Sem ela o agente só aparecia no clarão dos tiros.
    - Sons reaproveitados (nada sintetizado, nenhum crédito ElevenLabs): RevolverShot, RevolverHandling, CreatureHit (passa-baixa 9 kHz contra o chiado de 15 kHz), Tinnitus_EarRing (a partir de 2,4 s), Act4BodyFall, LightSwitchClick_02, RadioBurst 02/03, KillerBootStep, CopStrike no golpe. Os tiros ficaram em 0,62 para não saturar (pico −1 dB).
    - Código: `Act7PrecinctAmbush.SecondCop` (+ `Act7HeldGun`: arma na mão e lanterna no tronco) e `Act7PrecinctInteriorBuilder.BuildCop2`. A cutscene durou 88,7 s depois da porta. Vídeo: Act7_Delegacia_SegundoPolicial.

### Tensão e realismo na cutscene do balcão (2026-12-12)
- Removido o som de gota de sangue (BloodDrips) depois da decapitação.
- Coração da Clear (ClearHeartbeat) sobe da decapitação até o fim; respiração molhada do Lenin (InjuredBreathLoop) 3D na cabeça dele.
- Pausa de silêncio depois da decapitação + rádio do policial morto: "...Moura? Base chamando Moura. Na escuta?".
- Tiros: ouvido estourado (passa-baixa no AudioListener que volta em ~5 s; coração, zumbido e respiração passam por fora), a Clear se encolhe a cada estampido (câmera abaixa/pisca + roupa), fumaça de pólvora no facho, mãos do agente tremendo (cano e lanterna).
- Final: o Lenin se vira e dá dois passos na direção da Clear antes do controle voltar; ela se levanta.
- Volumes: golpe 0,6, tiro reflexo 0,42, ofegar 0,34–0,36 (saturação do golpe resolvida). 0 créditos (só takes já pagos).

## Arma da Clear — revólver .38 em 1ª pessoa (2026-12-12)
- **Modelo:** `Blender/build_revolver.py` → `Models/Act7/Act7Revolver38.fbx` (.38 cano 4", aço oxidado com desgaste, cabo de nogueira, gravações "CAL .38 SPL"). Peças móveis: tambor (gira 60° por tiro), cão, gatilho, braço do tambor (abre para a esquerda), estojo modelo. 0 créditos.
- **Mãos:** a direita (ClearRightHand.fbx + Clear_Mat) segura o cabo; a pegada foi medida na malha da mão fechada (tubo do punho em X, pulso em +X+Y) e virada para o quadro da arma (`PlayerGun.GripRotation`). A esquerda segura o isqueiro.
- **Tiro:** clarão com luz e sombra, línguas de chama, fumaça, recuo, surdez breve (passa-baixa), estalo seco sem bala; impacto por superfície (faísca no metal, poeira/lascas no resto) e marca de bala (até 40).
- **Recarga (R):** abre o tambor, estojos vazios caem com tilintar, balas entram uma a uma, fecha com clique.
- **HUD:** tambor desenhado com 6 câmaras que gira a cada tiro, reserva "× N", aviso "[R] RECARREGAR" / "SEM MUNIÇÃO", vermelho com pouca bala; esmaece parado.
- Prep: `act7gunvideo` (combate), `act7gunpose` (teste de pose), `act7gunhand` (calibração). Não commitado.
- **Som do estojo (2026-12-12):** ElevenLabs SFX v3, 1 tomada de 0,8 s (2,67 créditos) cortada em `Act7_CasingTink_01/02.wav` + `Act7_CasingDrop_Bounce.wav` (tomada original `Act7_CasingDrop_Take.mp3`); substitui o pingo metálico do navio.
- **Clear inexperiente (2026-12-12):** mira sempre tremendo e passeando (firmar só reduz), gatilho de dupla ação pesado (0,22–0,4 s de aperto, o cano mergulha para baixo/esquerda antes do tiro), recuo forte e lento para voltar, cadência 0,95 s; recarga desajeitada (às vezes não acha o ferrolho; 22% de chance de deixar uma bala cair e perdê-la) — falas "Não, não... caiu!".
- **Mudar de lugar a cada acerto:** o Lenin guarda de onde veio o tiro (`CreatureHealth.Mark`, raio 7 m). No meio da janela de retorno ele ronda (rosnado perto dela) e a Clear avisa "sai daqui". Se ela ainda estiver lá quando ele voltar: investida pelo retorno mais perto, correndo (4,6), sem sentir as balas por 7 s. Se saiu: volta caçando como antes. Teste de lógica: prep `act7gunlogic` → Temp/GunLogic.txt.

### Atalho "Arsenal — O Revólver" (2026-12-12)
- Novo beat `PrecinctArmory = 14` (Seleção de Atos → Ato 7 → "Arsenal — O Revólver (confronto final)"): a Clear começa no arsenal, diante do armário, luz cortada, policiais fora de cena (`Act7PrecinctAmbush.SkipToAftermath`), Lenin caçando do ponto de retorno mais distante; pegar a arma → PrecinctShowdown.
- Correção: o revólver ficava DENTRO do armário (bloco fechado, frente em z≈427,04) — agora fica numa prateleira de aço presa à frente do armário.
- Build `Builds/Windows_TodosOsAtos` (4,18 GB, 11,3 min) + zip no Desktop `TheDelivery_Build_Ato7Arsenal.zip` (1,78 GB).

### Ajustes do confronto (2026-12-12, tarde)
- A arma agora é a do **agente morto**: quando ele cai na porta da sala do Delegado, o revólver escapa da mão e fica no chão ao lado do corpo (`Act7PrecinctAmbush.DropCop2Gun`). Prateleira suspensa do arsenal removida; o .38 fica escondido até a queda.
- Atalho da Seleção de Atos renomeado: "O Revólver do Agente (confronto final)" — começa ao lado do corpo, arma no chão.
- **Removidas** as mecânicas de forçar a Clear a sair do lugar (marca do tiro, rondar, investida invulnerável). Depois de cada acerto o Lenin foge e **reaparece parado** num cômodo a ≥ 9 m dela (pontos de patrulha), rosnando a cada 6–10 s; não vai até ela — ela tem que ir atrás. Só pega se ela encostar (< 1,3 m).
- Tiro **sem atraso** (removido o aperto de dupla ação); continuam tremor, recuo e recarga desajeitada.
- Vídeo: Act7_RevolverDoAgente_LeninNaoVem (Drive 1SLlPOqsOD-wPIe0myIK3vHpMIhXYFRvJ).

### Assets refeitos na Meshy (2026-12-12)
- Pedido: refazer na Meshy todos os assets complexos menos casas e personagens (fachada da delegacia fica como está). Saldo dava ~35 → prioridade aos mais visíveis.
- 35 gerados (text-to-3d smart topology meshy-t2.5 + textura PBR; 525 créditos; sobram 10). **32 em uso**; rejeitados e de volta ao modelo antigo: pilha de rodas, gaiola de botijões, engradado amarelo (formas erradas).
- Pipeline: downloads brutos em `MeshyRaw/Act7` (gitignored) → `clean.py` (Blender: junta, limpa, 2K, MetallicSmoothness) → `Assets/_Project/Models/Act7/Meshy/<Nome>/` → `Act7MeshyFit` (marcador Temp/Act7MeshyFit.pending: gira/estica até a caixa da peça original, gera _Fit.asset + _Mat.mat) → `Act7BakedKit.LoadMeshyOverrides` troca a malha do kit pelo mesmo nome. yaw.txt/rot.txt corrigem o giro.
- Peças móveis: o revólver troca só o corpo ("Frame", via `Act7WeaponPickup.ApplyFrame`); tambor, cão e gatilho continuam os originais. Portão de correr, porta de enrolar e quadro de luz trocam a peça inteira (movem como unidade; os disjuntores são objetos à parte).
- Não refeitos (falta de créditos): janela da moradora, pórtico, garrafas C, bolas, monte de sucata, contêineres C/40'/aberto, cerca de tela, balança, prensados C, fileiras de carcaças, baias, porta-palete B.
- Fotos: `Act7AssetShots` (marcador com lista de nomes → Temp/Act7AssetsNew). Vídeo: Act7_AssetsMeshy_BarFerroVelho (Drive 1gjXvNiB1OKCecEIiZJDq44aS6of7Zjcy).

### PENDÊNCIA — assets que faltam refazer na Meshy (registrada 2026-12-12; resolvida em 2026-12-17, ver abaixo)
Bloqueio: créditos da Meshy (saldo 10; precisa ~345 = 23 × 15). Fotos atuais em `Act7AssetShots` (números abaixo).
- **Cortiço/bar (5):** 11 Janela da moradora (só a moldura; o vidro aceso é efeito do jogo) · 13 Pórtico do ferro-velho · 22 Engradado amarelo (rejeitado na 1ª) · 25 Fileira de garrafas C · 26 Bolas de sinuca
- **Ferro-velho (18):** 27 Monte de sucata (13 m) · 31 Contêiner 20' C · 34 Contêiner 40' · 35 Contêiner aberto/abrigo (tem que continuar oco — a Clear entra) · 38 Cerca de tela · 40 Balança rodoviária · 44 Prensados C · 45–48 Fileiras de carcaças A–D · 49–52 Baias (alumínio, cobre, ferro, mista) · 53 Pilha de rodas (rejeitada) · 58 Porta-palete B · 60 Gaiola de botijões (rejeitada)
- **Recomendação:** fileiras (11–16 m), monte de sucata e pilha de rodas → gerar peças soltas (carro abandonado, roda) e montar com cópias variadas, em vez de pedir a peça gigante inteira (sai deformada e esticada).
- **Como retomar:** jobs no `batch.py` → `clean.py` → `Models/Act7/Meshy/<NomeDaMalha>/` → `Temp/Act7MeshyFit.pending` → rebuild do Ato 7. Pedir aprovação do custo antes.

### 2º lote Meshy (2026-12-17): 19 dos 23 feitos
- Créditos: 21 gerações × 15 = **315** (saldo 1.010 → 695). Incluem 3 refeitas (balança v1 virou esteira, engradado v2 torto, gaiola v2 meio fechada), a janela e o contêiner-abrigo rejeitados.
- **Trocados pela Meshy (15):** engradado amarelo (recolor do vermelho aprovado, 0 cr) · fileira de garrafas C (fileira dobrada em profundidade) · bolas de sinuca (8 escolhidas de 26) · monte de sucata (montado com núcleo + topo + anel de 7 montes) · contêiner 20' C · contêiner 40' · balança rodoviária (v2: laje com faixas zebradas) · prensados C · baias ferro/alumínio/cobre (tingida de cobre)/mista · pilha de rodas (montada: pilhas de 10/6/4/2 + rodas soltas e em pé) · porta-palete B · gaiola de botijões (v3: duas unidades lado a lado, grade na frente).
- **Fileiras de carcaças A–D (4, 0 cr):** `Act7DepotDressing.BuildStackRow` monta cada fileira com cópias das pilhas de prensados A/B/C da Meshy (semente pelo nome; sem repetir variante vizinha; 0–2 andares; giro 0/180 ± 2,5°). Mesmo colisor de antes; rota do NavMesh conferida.
- **Ficaram com o modelo antigo (4):** janela da moradora (gerada e rejeitada: sem peitoril/verga, buracos, artefato diagonal) · contêiner aberto/abrigo (gerado e rejeitado: a versão Meshy é oca e perde o colchão, as velas e a **lona azul** onde a Clear se esconde) · pórtico (tem o texto "DEPÓSITO DE ENTREGAS — LOTE 04"; a Meshy embaralha letras) · cerca de tela (a Meshy não faz tela vazada).
- Mais fracos (aceitáveis): monte de sucata (parece montes agrupados), baias de alumínio (fardos parecem tijolos) e mista (blocos brancos).
- Rejeitados guardados em `MeshyRaw/Act7_lote2/_rejeitados`. `Act7MeshyFit` agora importa pasta nova à força, aceita `_Emission.png` e pula FBX não importado.
- Vídeo: prep `act7meshy2` (`Act7MeshyShow2`; no pátio, luz extra presa à câmera só na gravação). Drive Act7_MeshyLote2 (1Oged78rGu4ai0o19mHj2_FHZsMGHcgNZ); HQ no Desktop.
- Não commitado.

### Quadro de disjuntores aberto de novo + alavanca animada (2026-12-17)
- Problema: a troca pela Meshy (lote 1) pôs uma caixa **fechada** por cima do quadro; não dava para ver as 3 chaves nem as etiquetas.
- Quadro de disjuntores e caixa de força do portão (onde vai o fusível) **voltaram ao modelo original aberto**, com porta escancarada, etiquetas 1: OFICINA / 2: POSTE / 3: PLACA e a placa "QUADRO GERAL … 2: POSTE (CHUVA)". As versões Meshy fechadas estão em `MeshyRaw/Act7_lote2/_rejeitados`.
- `Act7BreakerPanel`: a alavanca agora **desce** ao desligar e **sobe** ao religar, com curso animado de 0,28 s e tranco no batente (antes só pulava de posição). O LED troca verde/vermelho e a luz do circuito apaga ou acende.
- O CIRC. 2 (poste) continua travado para baixo depois do corte (de propósito, para não re-energizar o cabo da poça).
- Vídeo: prep `act7breakerlever` (`Act7BreakerLeverShow`). Drive Act7_QuadroDisjuntores_Alavanca (1A5OY8KmhV7tw_GNEHUqk5dxuFLvHvV2j); HQ no Desktop.
- Não commitado.

### Quadro de disjuntores refeito na Meshy, aberto (2026-12-17, noite)
- Pedido: versão aberta na Meshy com as alavancas interativas. Custo **54 créditos**: imagem de referência do gabinete aberto (nano-banana-pro, 9) → 3D por imagem (meshy-t2.5, 15) + disjuntor (15) + alavanca (15).
- Montagem por peças (`Act7SlumsBuilder.BuildBreakerPanel`):
  - **Gabinete aberto** `Act7_BreakerCabinet`: porta escancarada à esquerda, chapa galvanizada e trilho DIN. O `box.txt` encaixa só o **corpo** (0,96 × 0,78 × 0,20 m) e deixa a porta para fora.
  - **3 disjuntores** `Act7_BreakerModule`: bloco de baquelite com rasgo, frente em z 0,155.
  - **Alavancas** `Act7_BreakerLever`: substituem as do kit automaticamente. A peça da Meshy veio com punho numa ponta e cubo + eixo na outra; o giro ficou no centro do cubo e o eixo fica escondido dentro do disjuntor. Continuam interativas e animadas: descem ao desligar e sobem ao religar.
  - **Texto do original:** `Act7BreakerLabels` recorta da malha antiga só a placa QUADRO GERAL, as etiquetas 1/2/3, os conduítes e os aros dos LEDs (`Models/Act7/Act7_BreakerLabels.asset`). Etiquetas e LEDs ficam em suportes de baquelite (cópias do disjuntor).
- `Act7MeshyFit` aceita `box.txt` (caixa-alvo para peça nova sem original no kit). `Act7BakedKit.PlaceMeshyPart` coloca peça Meshy avulsa.
- Caixa do fusível do portão continua com o modelo original aberto (opcional, não pedida).
- Vídeo: prep `act7breakerlever`. Drive Act7_QuadroMeshyAberto_Alavancas (11FeCADF2wCBrV6HFQ2uaj0A1z6AARryz); HQ no Desktop.
- Não commitado.

### Móveis da delegacia refeitos na Meshy (2026-12-18)
- Pedido: trocar os assets do interior da delegacia. Até aqui só a estante do arquivo (lote 1) e o corpo do revólver eram da Meshy. Feitos agora os **10 móveis comuns** (10 × 15 = **150 créditos**, saldo 761 → 611): balcão do saguão, mesa de escritório, cadeira giratória, longarina de espera, arquivo de aço, monitor CRT + teclado, objetos de mesa (pastas, telefone, caneca), calha fluorescente, beliche de concreto das celas e armários do vestiário.
- **Ficaram com o modelo original (8 peças de jogo):** armário de aço e mesa do Delegado (esconderijos), porta de aço e batente (amassados dos socos), grades e porta da cela, armário de armas e o revólver do armário. Só entram se a versão Meshy mantiver o que o jogo precisa (mesma regra do quadro de disjuntores).
- Frente de todas as peças no +Z local, igual às originais (fotos de frente e costas: `Act7AssetShots` com `+costas` no marcador). `yaw.txt` = 0 em todas.
- Ajustes:
  - **Balcão:** a Meshy pôs uma divisória alta e uma estante em cima; cortadas no Blender (`cut_above.py`, corte em z −0,105). O balcão é esconderijo ("Agachar atrás do balcão"): o lado do policial tem vão e a vista agachada ficou livre (conferido no vídeo).
  - **Cadeira e monitor:** `uniform.txt` (novo no `Act7MeshyFit`: mantém a proporção da Meshy, escala pela altura e centra na pegada original), para não alargar nem achatar.
  - **Objetos de mesa:** `box.txt` menor (0,70 × 0,10 × 0,43 m) para caber na mesa ao lado do monitor sem flutuar para fora.
  - **Armários:** um vértice solto 4 cm acima do topo (ponta) abaixado (`snap_top.py`).
  - **Texturas:** papéis e monitor sem a saturação dourada/laranja (`tone.py`); beliche vinha marcado como metal (0,43) e num cinza escuro que ficava preto na cela — metálico zerado (`nometal.py`) e cor clareada para concreto (média 0,43 → 0,62).
- **Correção de layout:** no Registro de Ocorrências os 4 monitores estavam de costas para quem senta (giro 180°); agora 0° (`Act7PrecinctInteriorBuilder`).
- Rebuild: "55 peças trocadas pela versão Meshy". Brutos em `MeshyRaw/Act7_delegacia` (gitignored; `_full.glb` = original antes do corte).
- Vídeo: prep `act7delegaciaprops` (`Act7PrecinctPropsShow`): Registro → Delegado → cela 1 → vestiário → arsenal → calhas → saguão → agachar atrás do balcão. Drive Act7_DelegaciaMoveisMeshy (1vPS_JP5YFAwv6nMr7JjZcT78xr8fqy3q); HQ no Desktop.
- Não commitado.

### Bebedouro de garrafão no saguão da delegacia (2026-12-18)
- O usuário notou na gravação uma "bombona de água" que não era da Meshy: era o `WaterFilter` (filtro de barro no banquinho, `build_condo_detail.py`, kit do condomínio do Ato 6), único objeto de água da delegacia, no saguão ao sul da porta do Delegado.
- Feito na Meshy um **bebedouro de coluna com garrafão de 20 L** (`PI_WaterCooler`, text-to-3d meshy-t2.5 + refine PBR, **15 créditos**, saldo 611 → 596). Entra **só no saguão**: o filtro de barro continua nos barracos, no boteco e na guarita do ferro-velho do Ato 7 e nas casas/guaritas do Ato 6.
- Peça sem original no kit: `box.txt` = 0,34 × 1,45 × 0,42 m (escala 1,43/1,52/1,13), `yaw.txt` 0. No `Act7PrecinctInteriorBuilder` entra por `PlaceMeshyPart` ("Bebedouro") em (55,70; F; 415,6), giro −90° (frente para o saguão), com BoxCollider; fora da passagem da porta (z 416,4..417,6). Se a pasta Meshy faltar, volta o `WaterFilter`.
- Ajustes: a Meshy pôs uma terceira torneira no próprio garrafão; removida no Blender (`del_islands.py`, 14 partes soltas). Cor levemente dessaturada/escurecida (`tone.py` 0,85/0,88) para o azul não saltar no saguão escuro.
- Vídeo: prep `act7bebedouro` (`Act7PrecinctPropsShow.ShowCooler`): de longe → de frente a ~2 m → de lado → passa pela porta do Delegado → volta. Correção no script do vídeo: com `CanMove = false` o PlayerController não reaplica a câmera, então `Look`/`Walk`/`Teleport` agora inclinam o `CameraHolder` direto (antes a inclinação pedida era ignorada). Drive Act7_DelegaciaBebedouro (1zNrBv99VgNkEKVB-Bkqa0XUD3cvVCzN-); HQ no Desktop.
- Brutos em `MeshyRaw/Act7_delegacia/PI_WaterCooler` (`_full.glb` = original com a torneira extra). Não commitado.

### Auditoria das malhas do Ato 7 (2026-12-18)
- Ferramenta nova, só de leitura: `Act7MeshAudit` (marcador `Temp/Act7MeshAudit.pending` → `Temp/Act7MeshAudit.txt`). Lista cada malha da Finale com origem (Meshy / FBX / gerada / primitiva), instâncias, triângulos e área.
- Resultado: 59 malhas Meshy (161 instâncias); 298 malhas de FBX ainda originais (1.040 instâncias); ~1.110 malhas geradas (paredes/caixas do cortiço e prédios BCG) e primitivas = arquitetura.
- O mapeamento de 12/12 só cobriu as peças "complexas" dos packs do próprio Ato 7. Ficaram de fora: (1) móveis simples e miúdos do bar (balcão do bar, banquetas, cadeiras, mesas, armário do fundo, barris, ventilador, luminárias, copos, garrafas…; a **fileira de garrafas B** nunca entrou, A e C são Meshy); (2) 6 peças do ferro-velho (bancada, guincho, luminárias, refletores, pilha de motores, pilha de radiadores); (3) ~85 peças emprestadas dos kits do Ato 6 (Highway) e da rua (Street), que no Ato 7 passam pelo `Act7BakedKit` (a troca por nome vale só no Ato 7); (4) ~16 peças colocadas direto por código (carga do navio, lixo, barris de fogo, fliperama, geladeira, postes do pack, pontos de ônibus); (5) 7 veículos compartilhados com outros atos.
- Seguem fora por regra: casas/arquitetura, personagens, peças com texto (placas, rótulos, letreiros, pórtico, quadro de avisos), peças de jogo (8 da delegacia, caixa do fusível, teclado do portão, pé de cabra, fusíveis, janela, contêiner-abrigo, cerca de tela, peças móveis do revólver), vegetação.
- Commitado em db1fe386 (main).

### Bar do cortiço refeito na Meshy (2026-12-18, noite)
- Pedido: "comece pelo bar" (1º grupo da auditoria). 11 gerações text-to-3d meshy-t2.5 + refine PBR = **165 créditos** (saldo 596 → 431). A fileira B travou no limite de 10 tarefas simultâneas da Meshy; refeito só o refine.
- **Trocadas pela Meshy (10 nomes do kit):** banqueta, cadeira de ferro (dobrável, assento vermelho), mesa de ferro, barril de chope, luminária da sinuca, pendente aceso e pendente queimado (mesma peça), ventilador de parede, caixa registradora, fileira de garrafas B.
- **Ficaram com o modelo antigo:** balcão (a Meshy fez em L, com parede de azulejo solta atrás) e armário de pia (saiu com 1,3 m em vez de 3,6 m; esticar deformaria as portas). Alternativa possível: imagem de referência + image-to-3d (~24 créditos cada).
- Ajustes no Blender (`proc_bar.py`): luminária sem as correntes da Meshy, fios das cúpulas encurtados, escala proporcional (haste 1,34 m; correntes do jogo agora em ±0,6 m desde 2,05 m em `Act7BarDressing`); pendente com a cúpula na largura original e só o fio esticado até 1,39 m, lâmpada com emissão (máscara pelas faces da lâmpada) — o queimado usa a mesma malha sem emissão; garrafas B: a Meshy pôs o rótulo "PBR" (marca real) — texto apagado na textura (`labelfix.py`: papel preenchido com a cor média do próprio rótulo) e fileira duplicada espelhada (18 garrafas, proporção certa).
- `uniform.txt` na cadeira, na caixa registradora e nas garrafas B (o encaixe por eixo achatava); `box.txt` na luminária.
- Rebuild: "65 peças trocadas pela versão Meshy".
- **Correção junto:** a reconstrução do Ato 7 (`Act7SceneSetup`) apaga todas as raízes da cena e levava junto a névoa volumétrica nova; agora ela pede a remontagem da névoa no fim (`Temp/ActVolumetricFog.pending` "7"). Conferido: terreno invisível igual (2369 pontos de interior).
- Vídeo: prep `act7barmeshy` (`Act7BarMeshyShow`; "depois" em tela cheia com o "antes" no canto; luz extra presa à câmera só na gravação). Drive Act7_BarMeshy (11_nOuEi6rW14sUylmKHPNly3_gvmYL2f); HQ no Desktop (Act7_BarMeshy_HQ.mp4).
- Brutos em `MeshyRaw/Act7_bar` e processados em `MeshyRaw/Act7_bar_proc` (gitignored). Não commitado.
- Restam do bar (miúdos, ~15 créditos cada): engradado verde vazio, copos, garrafas 600, garrafa quebrada, tampinhas, balde de gelo, porta-copos, chopeira, display de cigarro, relógio, tapete, taco, ventilador de teto, aparador; placas com texto ficam.
- **Bebedouro no bar (2026-12-18, noite):** o usuário viu o filtro de barro no fundo do bar; trocado pelo bebedouro de garrafão da delegacia (`PI_WaterCooler`, 0 crédito, `Act7SlumsBuilder`), encostado na parede do fundo entre a geladeira e a porta do banheiro, de frente para o salão, com colisor. O filtro de barro segue no barraco e na guarita do Ato 7 e no Ato 6. Parada "BEBEDOURO" no prep `act7barmeshy`. Vídeo: Drive Act7_BarBebedouro (1g2zOrjoPOzSJ8x-4XshDOC-1Ys3jmm4Y); HQ no Desktop. Não commitado.
- **Levantamento do bar (2026-12-18, noite):** ferramenta só de leitura `Act7BarMeshProbe` (marcador `Temp/Act7BarMeshProbe.pending` → `.txt`; abre a Finale ao lado sem mexer na cena ativa). Dentro do bar: 23 malhas Meshy (42 instâncias) e 46 tipos de peça que não são Meshy, sem contar a estrutura: 26 do kit do boteco (5 com texto), 18 emprestados dos kits do Ato 6 e da rua (3 com texto) e 2 importados de pacote (geladeira vintage, fliperama). Não commitado.

### Bar do cortiço — lote 2 na Meshy (2026-12-19)
- **O que mudou:** 10 tipos de peça do bar viraram Meshy (183 créditos, saldo 431 → 248):
  - por imagem de referência + imagem→3D (nano-banana-pro + meshy-t2.5): balcão de azulejo branco com faixa verde e tampo de granito, e armário de pia de madeira com pia de inox;
  - por texto: geladeira vintage, fliperama, ventilador de teto, mesa e cadeira de plástico, engradado verde vazio, chopeira e balde de gelo.
- **Cadeira caída:** reaproveita a cadeira de plástico deitada de costas (`rot.txt` + `box.txt`), sem custo. A antiga ficava 43 cm enterrada no piso.
- **Balcão e armário alongados sem esticar a textura:** o modo `extend` do proc_bar corta uma fatia entre módulos e a repete.
  - Balcão: fatia central de 0,41 repetida 2×, de 0,95 para 1,78 (5,48 m no jogo).
  - Armário: 2 módulos de porta repetidos, de 4 para 6 portas (3,62 m).
- **Ventilador:** um modelo só, dividido pelo raio (modo `fan`): o motor fica parado e as pás continuam com o `Act7SlowSpin`. As duas caixas (`box.txt`) usam a mesma escala uniforme de 1,39, e o topo do motor encosta no teto.
- **Geladeira e fliperama:** não são peças do kit (vinham de prefabs). Agora entram por `PlaceBarMeshy` no `Act7SlumsBuilder` (BB_Fridge / BB_Arcade, com a caixa do prefab antigo e BoxCollider); sem a pasta Meshy, voltam os prefabs.
- **Sem texto inventado:**
  - fliperama: letreiro "REAME ARTELS" apagado na cor, nas normais e na rugosidade (`rectfix.py`);
  - geladeira: o logotipo era geometria (letras em relevo, 54 ilhas soltas), removido com o modo `dropbits`.
- **Recusado:** o display de cigarro da Meshy copiava a embalagem de uma marca real (o "V" vermelho) com texto inventado. Fica o original do kit.
- **Medidas:** `Act7BarMeshProbe` agora também lista a caixa local, a posição e o giro de peças escolhidas.
- Bar agora: 35 tipos de peça Meshy (57 objetos) contra 35 tipos de outra origem (quase todos miúdos e peças com texto).
- **Vídeo:** prep `act7barmeshy2` (`Act7BarMeshy2Show`). Drive: Act7_BarMeshyLote2.mp4. HQ: Desktop/Act7_BarMeshyLote2_HQ.mp4.
- Não commitado.
- **Levantamento da delegacia (2026-12-19):** o `Act7BarMeshProbe` agora aceita outra região no marcador ("cx cy cz sx sy sz"; vazio = bar). Interior (x 36,3..63,7, z 412,6..428,4): 12 tipos Meshy (76 objetos). Fora da Meshy: as 8 peças de jogo (grades e portas das celas, porta de aço e batente, armário de armas, 3 armários-esconderijo, mesa do delegado), 6 luzes de emergência feitas de cubo, 32 tubos fluorescentes (cilindros, ficam) e o quadro de avisos (texto). Frente: porta de vidro de entrada montada com 26 cubos e 4 cilindros, 4 frades (bollards) e 2 câmeras do kit do Ato 6, 2 viaturas importadas (adesivos com texto ficam). A fachada conta como casa e fica. Nada gerado; aguardando escolha.
### Delegacia — peças de jogo na Meshy (2026-12-19)
O usuário pediu "tudo que levantou, principalmente celas"; o armário de armas virou só cenário (a arma agora vem do agente morto). 12 gerações text-to-3d (180 cr, saldo 248 → 68), tratadas no Blender (`proc2.py` no scratchpad meshy10) e encaixadas pelo `Act7MeshyFit`:
- **Grades das celas (PI_CellBars):** um módulo de grade da Meshy repetido 4× (3 à esquerda do vão, 1 à direita) + verga sobre o vão — montagem com as mesmas medidas da original (4,30 × 2,70 m, vão em x local −1,30..−0,40).
- **Portas das celas (PI_CellDoor):** grade com cadeado; cortadas as varetas soltas acima e abaixo. **Defeito antigo corrigido:** o código punha as portas como se o vão estivesse do outro lado (a malha vem espelhada do Blender) — a porta 1 ficava sobre a grade e a porta 2 "trancada" em cima da divisória, deixando a cela 2 com o vão aberto. Agora a dobradiça fica no lado −0,40 do vão (`CellGapHinge`): porta 1 aberta para dentro da cela, porta 2 fechando o vão de verdade (escala 0,79 × 0,90/0,91).
- **Porta de aço (PI_SecurityDoor):** tirados batentes/verga que vieram juntos, frente espelhada para trás (igual dos dois lados, puxador e visor no lado livre), placa no meio tapando a junta central, malha subdividida (≈40 mil tri) para os socos amassarem — testado, amassa e abre.
- **Batente (PI_SecurityFrame), armário de armas fechado (PI_GunCabinet, box.txt só do corpo), 3 armários-esconderijo (PI_SteelWardrobe), mesa do delegado (PI_DelegadoDesk, giro 180°)** — a mesa veio sem painel de modéstia: as costas do gaveteiro foram copiadas e esticadas sobre o vão (por fora e por dentro).
- **Luzes de emergência (PI_EmergencyLight, 6):** a 1ª versão veio aberta (caixa vazada, rejeitada, 15 cr); a 2ª é fechada com lente vermelha. Máscara de emissão da lente; acende no apagão pelo mesmo `emergencyLamps` (cubo antigo fica de reserva).
- **Porta de vidro da entrada (PI_GlassDoorLeaf):** caixilho da Meshy com o painel do meio apagado no Blender (vão 0,20..2,14 m) e o vidro de sempre dentro; as peças de cubo ficam de reserva.
- **Frades (Bollard) e câmeras (CCTVCam)** da fachada — trocam em todo o Ato 7 (também ferro-velho e guarita).
- Ficam como estão: quadro de avisos (texto), tubos fluorescentes, viaturas (pacote importado, adesivos com texto).
- Notado: o esconderijo "sob a mesa" punha a câmera na altura dos olhos (acima da mesa) — já era assim; corrigido logo depois (seção abaixo).
- Armário de armas veio verde-limão: base escurecida para verde-oliva (prep `act7arsenalcor`). Vídeo Act7_DelegaciaPecasDeJogo (chat, Drive, Desktop HQ).
- Prep de vídeo `act7delegaciajogo` (`Act7PrecinctGamePiecesShow`). `Act7BarMeshProbe` agora lista as colunas de vértices das grades a meia altura. Não commitado.

### Esconderijo sob a mesa do delegado: câmera debaixo do tampo (2026-12-19)
O usuário aprovou ("Sim, abaixe"). Antes o corpo inteiro era levado para o vão e a câmera ficava na altura do olho, acima do tampo.
- **Vão medido** (`Act7DeskProbe`, só leitura, `Temp/Act7DeskProbe.pending`): largura x −0,38..0,38 entre os gaveteiros, livre até ~0,6 m, painel de modéstia em z local +0,38, boca do vão em z −0,43, tampo a 0,775 m.
- **Esconderijo agora é "só câmera"** (o mesmo modo do "embaixo da cama" do Ato 3/4). A câmera fica a 0,45 m do chão, encostada no painel e virada para fora do vão; o olhar fica limitado a 50° para os lados e 24° para cima e para baixo.
- **Ponto de passagem "SaidaDoVao"** (rente ao chão, logo fora da mesa): a câmera entra por ele (na altura do olho até em cima do ponto, desce, entra deslizando), sai pelo mesmo caminho, e o Lenin a arrasta por ele antes de erguê-la (`HideSpotPullOut`). Assim ela nunca corta o tampo, nem quando entra pelo lado da visita (passa por cima da mesa).
- `PlayerHiding`: o caminho com ponto de passagem só vale para esconderijos "só câmera" que têm o ponto (só esta mesa). Enquanto a câmera está num vão baixo, o plano de corte baixa para 0,05 m e volta ao sair; isso também vale para os esconderijos baixos do Apartamento.
- A cadeira do delegado, que ficava encostada na boca do vão, foi afastada e girada para o lado (60,75; 418,65; 215°).
- Vídeo: prep `act7mesaesconderijo` (lado da cadeira, olhar em volta, sai; lado da visita; Lenin na boca do vão e arrancada). Drive Act7_EsconderijoMesaDelegado (13uSi266SKQdixU7yX9yx4VL0Q0Fe9vC2); HQ no Desktop. Não commitado.

### Viaturas da frente da delegacia refeitas na Meshy (2026-12-19)
O usuário aprovou ("Sim, faça isso"). As duas viaturas da 4ª DP (`Viatura_4DP_Oeste` e `Viatura_4DP_Leste`) usavam o Interceptor importado e eram a última lacuna do mapeamento da delegacia.
- **Modelo:** `Act7_PoliceCar`, gerado por texto na Meshy (meshy-t2.5 + PBR, 15 cr, saldo 53). É um sedã preto e branco genérico, sem marca, com giroflex no teto, quebra-mato e vidros escuros opacos (ninguém dentro). Tem 11.629 triângulos e mede 4,61 × 1,90 × 1,62 m.
- **Textura limpa** (script `fixtex_used.py` em `MeshyRaw/Act7_precinct2/Act7_PoliceCar/`; os originais ficam lá como `*_orig.png`):
  - o "POLICE" das duas portas foi apagado na cor, no relevo (normal) e na rugosidade, mantendo a emenda da porta;
  - o emblema da grade (parecia de marca real, em 3 pedaços da textura) foi escurecido;
  - foram escurecidos também os selos "Q5" dos para-lamas e os dois selos redondos das portas traseiras.
- **Fixo no jogo:** o adesivo POLÍCIA CIVIL / 4ª DELEGACIA DE POLÍCIA (`PoliceDoorDecals` em Act7TextureRealism agora acha `ViaturaMeshy`) e as luzes do giroflex (`SirenLightEffect`).
- **Encaixe e luzes:**
  - dicas de encaixe `yaw.txt` −90, `uniform.txt` e `box.txt` (−0,95 0 −2,4 … 0,95 1,62 2,4);
  - máscara de emissão das lentes vermelhas e azuis e das lanternas, com `emissioncolor.txt` 2,4 (dica nova no Act7MeshyFit). Com ela, os cubos de brilho do Interceptor não são criados;
  - na viatura nova a lente azul é a da direita, então as luzes trocaram de lado: azul em +x, vermelha em −x.
- **Medidas tiradas da malha:** collider em caixa, altura do giroflex e posição do farol.
- Sonda `Act7CarProbe` (só leitura) confere: 0 Interceptor, 4 adesivos.
- Vídeo: prep `act7viaturas`. A Clear chega pela rua, olha as duas viaturas, passa pela porta da oeste, pela frente e pela porta e traseira da leste. Drive Act7_ViaturasMeshy (1EM5SNJx52zuSq4tLksxMG1TljXNbuBpC); HQ no Desktop. Não commitado.

### Estrutura da delegacia sem o atlas único (2026-12-19)
O usuário achou a textura da estrutura "muito estranha, parece de baixa resolução".
- **Diagnóstico** (sonda nova `Act7TexelProbe`, só leitura: `Temp/Act7TexelProbe.pending` com uma caixa "cx cy cz sx sy sz"; vazio = delegacia). Ela mede quantos pixels de textura cabem em cada metro (px/m) por material.
  - A casca do prédio (`Act7Precinct_Mat`: 28 × 16 × 12,6 m num único atlas de 2048) tinha **13 px/m**, cerca de 8 cm por pixel. O resto da cena fica entre 450 e 950 px/m.
  - As paredes, o piso e o forro do interior já tinham boa resolução. O que destoava era o forro: uma foto de caiação descascada e mofada que virava "crateras" escuras no teto do saguão.
- **Fachada:** `Blender/build_act7_assets.py` ganhou o modo `precinct_tiled`. A geometria é a mesma, mas sem atlas: UV em metros (projeção de caixa por face, com v = altura nas paredes) e uma malha por material (`Act7_PrecinctFacade__<chave>`), em `Models/Act7/Act7PrecinctTiled.fbx`.
  - `Act7PrecinctTiled.cs` monta o prédio no lugar do antigo (Act7SlumsBuilder; volta ao atlas se o FBX faltar). Os materiais ficam em `Materials/Act7/Precinct`:
    - concreto: parede pintada 4K (`Textures/BuildingWall`) a cada 3 m, **683 px/m**;
    - faixa azul: a mesma parede pintada em azul-marinho, **788 px/m**;
    - granito: `CorridorGranite`, em placas de 60 cm, **853 px/m**;
    - alumínio, inox, galvanizado, vidros, luminárias, letreiro e LED: materiais próprios, sem textura.
  - Concreto, azul e granito recebem a sujeira em grande escala do Act7TextureRealism (MacroPeriod).
- **Forro do saguão:** agora é laje pintada lisa (a tinta da Recepção, a cada 2 m).
- Testei a sujeira em grande escala no interior e **tirei**: com a luz das fluorescentes ela escurecia e manchava paredes, forro e piso. O construtor agora limpa o mapa de detalhe desses 4 materiais.
- Vídeo: prep `act7delegaciatextura` (fachada, coluna/granito, janela com peitoril, brises e faixa azul, saguão). Drive Act7_DelegaciaTexturas (1tgrlfZhTUBeDhtFUcWHWk5lz6M3LxMHm); HQ no Desktop. Não commitado.

### Ferro-velho: lote 3 na Meshy + bebedouro na guarita (2026-12-19)
Levantamento (Act7BarMeshProbe na Zona 3, só leitura): já eram Meshy 29 tipos / 52 peças. Faltavam 6 do kit do ferro-velho e as peças emprestadas do Ato 6/rua. Com o saldo de 53 créditos, o usuário aprovou as 3 maiores (45 cr; saldo agora 8) e a troca de graça do filtro de barro da guarita.
- **Bancada da oficina** (`DP_Workbench`): bancada com morsa, esmeril, caixas e painel de ferramentas na parede.
  - Cortei 10 vértices de pontas que desciam abaixo dos pés.
  - Escala única: tampo a ~0,92 m, total 2,09 × 0,98 m (`box.txt` + `uniform.txt`). Encosta no muro pela traseira (OnWall).
- **Talha de motor** (`DP_EngineHoist`): a Meshy pôs o motor flutuando sob o gancho, sobre uma bandeja também flutuando.
  - Corrigido no Blender (`fix_glb.py`): o motor subiu até o gancho, a bandeja desceu ao chão (bandeja de óleo) e as faces que se esticaram foram apagadas.
  - Veio cinza-escura, não vermelha, e é fina de perfil (0,45 m). Giro 90°, escala única.
- **Pilha de motores** (`DP_EnginePile`): dois motores no palete. Escala única, 1,04 m de altura.
- **Guarita do vigia:** o bebedouro de garrafão da delegacia (`PI_WaterCooler`) no lugar do filtro de barro, encostado na parede leste (x 76,58; z 299,4; giro −90°; colisor).
- Bruto em `MeshyRaw/Act7_depot3` (glb original guardado como `*_orig.glb`). Rebuild: 87 peças trocadas pela Meshy; a sonda mostra 33 tipos Meshy no ferro-velho.
- **Regra nova do usuário:** item de puzzle sempre na Meshy (aberto e por peças quando precisa de interior). Substitui a regra de manter original.
- **Ainda originais no ferro-velho:**
  - radiadores, luminária do galpão, refletor de parede;
  - com texto: placas, pórtico, rótulos das baias;
  - contêiner-abrigo, cerca de tela;
  - puzzle (pela regra nova, vão para a Meshy): caixa de força, motor e teclado do portão, fusível, comprovante 0413;
  - ~26 tipos emprestados do Ato 6/rua.
- Vídeo: prep `act7ferrovelho3` (bancada, talha, motores, guarita). Drive Act7_FerroVelhoMeshy3 (19MmPa6MLtziCrNFDYLp0oAMnZTAZtQGz); HQ no Desktop. Não commitado.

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
- Ato 7:
  - névoa iluminada com densidade 0,22 mais a lua; rastejante com 0,27 de densidade e 1 m de altura;
  - a névoa de partículas antiga `NeblinaUrbana` (Act6Mist) foi desativada;
  - dentro da delegacia não há rastejante, e a névoa iluminada fica a 30% (override de densidade no `Act7PrecinctInteriorVolume`).
- Vídeo: prep `act7fog` (Finale direto), `Ato7_NevoaNova` (Drive 1C1QDc1IGAxBD-RFJkRxIdjkZhOikEBjj).
- **Mais leve (2ª rodada, 18/12: "diminua a intensidade um pouco"):** as duas camadas ficaram a ~70% da 1ª versão. Névoa iluminada 0,16 e rastejante 0,19. Vídeo `Ato7_NevoaMaisLeve` (Drive 14kzdtrRWKSgiVV1H-RsaoETOW4kvN54m).

## Pendências — troca para a Meshy (aguardando créditos)
Marcado em 19/12/2026. O saldo da Meshy é 8 créditos e renova em 17/01/2027. A geração simples custa 15; uma peça aberta ou por partes custa de 24 a 40 (imagem de referência + image-to-3d). Casas, sobrados, barracos e muros ficam como estão.
Medido com a sonda `Act7BarMeshProbe` (só leitura): ferro-velho na caixa "51 6 300 66 14 76"; favela na caixa "50 6 180.5 64 14 66".

### Ferro-velho (Zona 3)
**Puzzle do portão.** Pela regra nova, item de puzzle vai para a Meshy, aberto e por partes quando precisa mostrar o interior.
- [x] (Tripo, 19/12) Caixa de força do portão (`Act7_GatePowerBox`): aberta, com porta e encaixe do fusível por partes (~24–40 cr).
- [x] (Tripo, 19/12) Motor do portão (`Act7_GateMotor`, 15 cr).
- [x] (Tripo, 19/12) Teclado blindado (`Act7_GateKeypad`, 15 cr).
- [x] (Tripo, 19/12) Fusível de cartucho (`FuseCartridge`), o encaixado na caixa e o do pickup (15 cr).
- [x] (Tripo, 19/12) Comprovante do pedido 0413 (`LogBook` / LoreNote, 15 cr). O texto continua sendo o do jogo, por cima.

**Kit do ferro-velho (15 cr cada):**
- [x] (Tripo, 19/12) pilha de radiadores (`DP_RadiatorStack`);
- [ ] (sem crédito) luminária do galpão (`DP_ShedLamp` ×3);
- [ ] (sem crédito) refletor de parede (`DP_WallFlood` ×2).

**Ficaram antigas de propósito; decidir se trocam:**
- [x] (Tripo, 19/12) contêiner-abrigo (`DP_ContainerOpen`): aberto, com colchão e cobertor dentro; esconderijo mantido;
- [ ] (sem crédito) cerca de tela (`DP_FenceMesh` ×4, vazada).

**Com texto** (o texto fica como textura gasta; a peça pode ir para a Meshy sem o letreiro):
- [ ] (sem crédito) pórtico `DP_SignMain`;
- [ ] (sem crédito) rótulos das baias (Ferro, Alumínio, Cobre, Mista);
- [ ] (sem crédito) placas EPI, Pesagem, Empilhadeira, Restrito, Alta Tensão.

**Emprestadas do Ato 6, da rua e do navio** (~26 tipos):
- [x] (Tripo, 19/12) caixa d'água, cancela, entulho — [ ] postes de refletor e cabine (sem crédito);
- [x] (Tripo, 19/12) grade ×20, tanque de diesel, gerador, carretel de cabo, pilha de pneus, tábuas, pallet — [ ] carga sob lona, sacos, barril (prefabs do píer, sem crédito);
- [x] (Tripo, 19/12) guarita: bancada, cadeira, rádio, quadro de chaves, mural, janela, arandela — [ ] placa 10 km/h (sem crédito);
- [x] (Tripo, 19/12) cabos no chão, manchas de óleo — [ ] caixa de ferramentas (sem crédito);

**Compartilhadas com a Road:**
- [ ] (sem crédito) ônibus, sedã, hatch, barril de fogo, saco de lixo.

**Decisão:** trocar só no Ato 7.

### Favela em frente ao bar (pátio do cortiço, Zona 2, x 20–80 · z 148–214)
Hoje só a mesa e as cadeiras de plástico são da Meshy.

**Puzzle e jogo (regra nova):**
- [ ] pé de cabra (`Act7_Crowbar`, pickup, 15 cr);
- [ ] porta de aço emperrada + caixa do rolo (`Act7_JammedShutter` / `Act7_ShutterHood`, por partes, ~24–40 cr);
- [ ] janela da moradora + cortina (`Act7_ResidentWindow` / `Act7_ResidentCurtain`): a Meshy fechada foi rejeitada no lote 2; refazer aberta, por partes;
- [ ] casinha-esconderijo (`Outhouse`, HideSpot_Z2_Banheiro): precisa do interior (~24 cr).

**Kit da favela `Act7FavelaParts`** (13 tipos, ~195 cr, ~330 peças na cena):
- [ ] portas: aço ×34, madeira ×31;
- [ ] janelas: grade ×74 (+1 acesa), veneziana ×28, basculante ×19;
- [ ] caixa de luz ×39, caixa d'água ×18, calha/cano ×24, vergalhões ×34, antena ×13, ar-condicionado ×10, feixe de fios ×6, botijão ×3.
- **Decidir antes:** portas e janelas são da fachada dos barracos. Contam como "casa" (ficam) ou como peça (trocam)?

**Emprestadas do Ato 6, da rua e do navio** (~28 tipos):
- [ ] caixa d'água, poste ×3, varal ×2, abrigo de lixo, casinha de cachorro, carrinho de mão, sacos ×3, orelhão, bicicleta, pallets ×7, carga sob lona, tambores, pilha de pneus, gaiola de gás, tanque de lavar, banco de madeira, barril, tampa de bueiro, grelha, vasos ×6, pneus velhos ×8;
- [ ] suportes de fiação ×54 e arandelas ×13 nas fachadas;
- [ ] com texto: cartazes ×2 e pichação (texto como textura).

**Compartilhadas com a Road:**
- [ ] perua (CarWagon), barris de fogo A/B, sacos de lixo, caixa de papelão.

**Fachadas que ficam (são casa):** sobrado A, casa C, lojas Mercadinho e Chaveiro, letreiro neon do bar (texto).

### Teste do Tripo: pilha de radiadores (2026-12-19)
- Conectei o Tripo Studio pelo MCP oficial e gerei a pilha de radiadores (`DP_RadiatorStack`): Smart Mesh Nexus v2, PBR 2K, 19.714 triângulos.
- Pipeline: export GLB → `tripo_prep.py` (separa as texturas embutidas no formato da Meshy) → `clean.py` → MeshyFit (uniform + box 1,24 × 1,25 × 1,19 m) → rebuild (88 peças trocadas).
- Ajustes: o metal saiu espalhado (0,27 de média até na madeira) e foi limpo (fica só onde é claramente metálico). O albedo saiu claro e lavado e foi escurecido (0,32 → 0,135).
- Problemas que ficaram: a peça ficou mais alta e estreita que a original (torre de 1,25 m, a original tinha 0,7 m), e a textura lembra madeira. Ainda fica clara demais perto do isqueiro.
- A gravação trava depois de ~9 s (no teleporte para a lateral). O vídeo ficou só com a vista da frente.
- Prep `act7tripo1`. Vídeo: `Act7_TripoRadiadores` (chat, Drive e Desktop HQ).
- Custo real: confirmar no saldo do site do Studio.
- **Retextura (opção 1):** refiz a textura no Tripo, sem delight e pedindo metal escuro e engordurado (task 01a29018). No render ficou bem melhor, com cara de radiador de metal sujo. Esse export não traz mapa de metal/rugosidade, então ficou dielétrico com rugosidade 0,8.
- **No jogo a peça continua clara e quase sem textura**, com qualquer textura, até com as da Meshy. Conferi pela sonda `MeshNormalProbe` (só leitura): malha, UV, material e textura batem com os da pilha de motores. O ponto recebe luz forte do pátio (`RefletorPatioEntrada`, ponto quente de intensidade 28 e alcance 36; `FloodSpot_Centro`, de intensidade 52). Ainda falta provar a causa.
- Vídeo: `Act7_TripoRadiadores2` (chat, Drive e Desktop HQ).

### Puzzle do portão no Tripo (2026-12-19)
- Pedido do usuário: "faça o que falta de puzzle". As 5 peças foram feitas no Tripo, Smart Mesh Nexus v2 com PBR 2K e sem delight: caixa de força com a porta aberta e o porta-fusível de cobre por dentro, motor do portão com giroflex e pinhão, teclado blindado, fusível de cartucho e o caderno do comprovante 0413.
- A frente dos modelos do Tripo vem em +X do Blender. `tripo3/orient.py` gira -90° para ficar como na Meshy, e tira a alça lateral que veio no fusível.
- Ajuste: `yaw.txt` 0 nas quatro primeiras, o fusível com `uniform`. Rebuild: 93 peças trocadas. Prep `act7tripopuzzle`. Vídeo `Act7_TripoPuzzlePortao` (chat, Drive e Desktop HQ).
- O comprovante continua com o texto do jogo (LoreNote). A placa "FORÇA / FUSÍVEL 60A" voltou em 19/12 como tinta gasta no fundo da caixa (`Textures/Act7/PowerBoxLabel.png`, prep `act7powerlabel`).
- Achado sobre o brilho: o palete original do fusível também sai estourado perto do isqueiro e da `LuzFusivel`. O clarão da pilha de radiadores vem da luz da cena, não do Tripo.
- A gravação para sozinha depois de ~13–18 s. A vista de perto da caixa ficou de fora.

### Ferro-velho: peças comuns no Tripo (2026-12-19)

- 20 peças comuns trocadas no Tripo (prep `act7tripodepot`): caixa d'água, entulho, cancela, grade ×20, janela e arandela da guarita (a arandela vale para as 24 do ato), contêiner-abrigo, tanque de diesel, cabos no chão, tábuas, gerador, manchas de óleo, pneus, bancada, pallet, carretel, cadeira, mural, rádio e quadro de chaves.
- Valem só no Ato 7 (troca pelo nome no kit do ato).
- Luz: o isqueiro baixa sozinho perto de uma superfície (até 8% colado). O refletor do portão caiu de 44 para 24. Peças perto da luz não estouram mais de branco.
- O Tripo ficou sem saldo depois de 21 gerações. Faltam: luminária do galpão, refletor de parede, cerca de tela, postes de refletor, cabine, caixa de ferramentas, placa 10 km/h, as placas com texto (pórtico, baias, avisos) e os prefabs (ônibus, carros, barril de fogo, saco de lixo, carga do píer).

### Desempenho: memória da placa de vídeo (2026-12-19)

- No build, o Ato 7 enchia a placa (RTX 3050 Laptop, 4 GB). O jogo usava 2.946 MB e mais 805 MB transbordavam para a memória comum.
- Correção (`Act7RenderBudget`):
  - ligado o carregamento de texturas sob demanda (orçamento de 1280 MB);
  - mapas de metal, brilho e emissão limitados a 1024 e normais a 2048, sem mexer nas cores;
  - malhas geradas por script com a medida de UV recalculada.
- Depois: 1.897 MB e sem transbordo; o build caiu de 5,7 para 4,6 GB.
- Se o kit do ato for regenerado, rodar o `Act7RenderBudget` de novo.
- Peças da Meshy e do Tripo simplificadas no Blender (2026-12-19):
  - 69 peças com metade dos triângulos (ou 70%); 33 voltaram ao original porque deformavam (contêineres, engradados, celas, portas, bancadas);
  - originais guardados em `MeshyRaw/Act7_hipoly`;
  - peças: 2,39 → 1,53 milhão de triângulos; cena inteira: 8,55 → 7,69 milhões (−10%);
  - memória e fps quase iguais: o peso do ato está nas texturas, não na malha.
- Corrigidos dois scripts que desfaziam os limites de textura (`Act7MeshyFit` e `RoadCarModelsSetup`); o limite agora fica marcado na textura.

### Noite mais escura e ferro-velho sem luzes suspensas (2026-12-20)

- Ferro-velho: saíram as luzes amarelas suspensas.
  - o refletor que flutuava sem poste na entrada do pátio (a bola amarela no céu);
  - as 3 luminárias penduradas do galpão da oficina.
- Ato inteiro mais escuro:
  - lua com metade da força (0,42 → 0,22);
  - ambiente, névoa e reflexos cerca de 40% mais escuros;
  - postes, refletores e janelas a 60%;
  - névoa iluminada e rasteira mais apagadas.
- Mantidos: o isqueiro, as luzes que os scripts acendem (fogo, faíscas, sinalizadores, cutscene da batida) e o interior da delegacia, que é o refúgio iluminado da cena.
- Script `Act7NightDarken`: pode rodar de novo depois de remontar o ato sem escurecer duas vezes.
- No teste A/B no build, o escurecimento não mudou o desempenho.
