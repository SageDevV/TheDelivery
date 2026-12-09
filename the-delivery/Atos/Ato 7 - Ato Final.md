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
