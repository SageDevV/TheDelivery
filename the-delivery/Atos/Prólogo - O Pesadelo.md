---
tags: [ato]
ordem: 0
ato: Prólogo
titulo: O Pesadelo
cena: Nightmare
enum: ActNightmare = 6
diretor: NightmareDirector
status: jogável
anterior: "[[Menus (início e pausa)]]"
proximo: "[[Ato 1 - A Cafeteria]]"
mecanica_principal: A corrida (fugir da criatura)
registrado: 2026-11-23
---
# Prólogo — O Pesadelo

> Cold open. O elevador em que a Clear desce despenca e se arrebenta no fundo; ela se levanta diante de um corredor que não conhece, ouve um rosnado **atrás** de si, e a partir daí a única saída é correr, até o corredor acabar e a fuga acabar junto com ele.

## Mecânica principal: a corrida
O ato inteiro é construído em volta de **fugir correndo** ([[Movimento em primeira pessoa]] + [[Fôlego (estamina)]]).
- No começo a corrida **não existe**, e ela só anda. O rosnado a libera como uma coisa nova, junto com o motivo.
- O fôlego é o relógio.
- Ser alcançada leva ao ataque; chegar ao fim do corredor leva ao agarrão. **Nos dois casos o sonho termina igual**: a corrida não salva, só decide como ela é pega. É a inevitabilidade, logo na primeira cena.

## Lore
A Clear adormeceu estudando na cafeteria e sonha. Está num elevador que desce, trava e despenca. O visor passa do térreo e segue contando números negativos, até a batida. Ela acorda no chão da cabine, com a porta aberta para um corredor que não conhece, e caminha devagar até ouvir um rosnado atrás de si: *"Meu Deus, o que é isso?"*. Ela corre, mas o corredor acaba: *"Acabou o corredor."*

A criatura surge à frente dela. Ergue a Clear pelo pescoço, enforca, gargalha e a arremessa no abismo. O mundo fica vermelho, a lua colide e ela cai: *"Não... Socorro!"*. O baque a acorda.

É o primeiro aviso do jogo: ser pega por algo muito maior que ela, sem ter para onde ir.

## Beats
| # | Beat | O que acontece |
|---|---|---|
| 0 | `Elevator` | Abre o ato: ela está livre dentro da cabine, que desce do 12 (11 s); tranco entre dois andares; queda de 3,6 s; batida e tela preta; acorda no chão com a porta aberta, levanta e o controle volta |
| 1 | `Corridor` | Caminhada lenta pelo corredor (só andar) até o ponto do rosnado |
| 2 | `TheGrowl` | O rosnado atrás dela, e a corrida é liberada |
| 3 | `TheChase` | A fuga corredor afora, com a criatura vindo atrás |
| 4 | `TheAttack` | **Se for alcançada:** a câmera se solta da Clear e enquadra a criatura golpeando, com a tela latejando em vermelho. É o outro fim do sonho e leva ao mesmo corte |
| 5 | `TheGrab` | No fim do corredor ela para. A criatura aparece à frente, pega pelo pescoço, ergue, enforca, gargalha e arremessa |
| 6 | `TheCut` | O impacto, e o corte para a Cafeteria |

## Mecânicas em jogo
- [[Movimento em primeira pessoa]]: **a corrida só existe depois do rosnado**. Ela não é um botão que estava ali o tempo todo; chega junto com o motivo para usá-la.
- [[Fôlego (estamina)]]: dreno **0,55×** nesta cena: a barra cheia dá ~9 s de corrida, contra 5 s nos outros atos (1,8×). Era 0,75× (~6,7 s); aumentado a pedido do usuário em 2026-12-22 ("bem mais"). Medido na fuga pelo caminho real (prep `nightmarestamina`): 9,13 s e 32,7 m de corrida contínua até esgotar, com a criatura ficando 10 m mais para trás. Vídeo: Drive `Nightmare_Folego_v1.mp4` (1DXT2WpovCjRhn5L1fTevCVhhHCSutbS6), Área de Trabalho `Nightmare_Folego_v1_HQ.mp4`. Não commitado.
- [[Tratamento visual (VHS e visão turva)]]: visão turva constante, que é o estado normal do sonho.
- [[Pensamentos (voz interna)]]
- A criatura **não é uma IA**. Ela anda em linha reta até a Clear, na velocidade do Inspector, sem NavMesh: o sonho é coreografia. Ver [[Personagens#A Criatura (Stalker)]].

## O agarrão (cutscene)
Sequência atual (v9, 12,5 s de clipe):
1. Olhar, inclinação lenta e investida rápida
2. Pega pelo pescoço e ergue, com um passo de apoio
3. Enforca com as duas mãos; estalo do aperto no instante do aperto
4. Sacudida violenta, crescendo
5. **Gargalhada** sincronizada ao áudio, segurando a Clear no ar, com o braço livre ao lado do corpo
6. A risada perde força e termina, com o eco se desfazendo, enquanto a cabeça dele desce devagar até encarar a Clear (v15; antes cortava seco)
7. Arma o arremesso por fora do ombro, dá um passo e chicoteia
8. Solta a Clear para longe (9,3 m/s, cerca de 21° para cima), com o rugido no pico da soltura
9. Passo de recuperação

Depois vêm o mundo vermelho, a lua colidindo (montagem de planos), a queda e o baque, que é o corte.

**Decupagem (v16):** a animação é a mesma, mas a câmera corta para o plano de cada ação.

| Fase | Plano |
|---|---|
| Bote e subida | Geral de perfil |
| Enforcamento | Plano a dois: a cara dele, o braço e o rosto dela |
| Sacudida | Aberto, de frente-lado |
| Gargalhada | Contra-plongée em 3/4 na cara dele |
| Encarada | Por cima do ombro dele, no rosto dela |
| Arremesso e voo | Geral de perfil, seguindo a Clear |

Corte seco na batida da ação e avanço lento dentro de cada plano. A luz e o foco seguem o assunto do plano.

**A Clear luta (v10):** ela não fica mais pendurada como um manequim (`ClearStruggle` + `NightmareDirector.GrabStruggle.cs`).
- As mãos agarram por cima do antebraço da criatura; no enforcamento, uma das mãos vai na outra mão dele.
- As pernas chutam e se debatem.
- O corpo é chicoteado na sacudida, e ela enfraquece durante a gargalhada sem largar o pulso dele.
- No ar, depois da soltura, ela abre os braços e pedala.
- No arremesso, o braço livre da criatura aponta para o alvo e se recolhe no chicote, como num arremesso de verdade.

**As mãos dele (v12):** a criatura não tem ossos nos dedos, então as mãos fecham por blend shapes animadas no próprio clipe:
- abre as garras no bote e fecha no pescoço dela no contato;
- aperta com as duas mãos no enforcamento;
- a mão livre crispa com a gargalhada e se fecha em punho ao recolher;
- a mão que segura a Clear abre na soltura.

**Sangue (v13–v14):** no enforcamento, as garras ferem o pescoço dela e o sangue vem em três camadas:
- **Respingos:** quando o aperto fecha, em leque na sacudida e no embalo da soltura, onde ficam suspensos na câmera lenta.
- **Filete:** escorre da nuca logo depois do aperto, e depois vira um gotejar que espaça conforme ela enfraquece.
- **Mancha:** cresce na nuca e no alto das costas do moletom e vai junto no voo.

A quantidade foi aumentada a pedido ("deve sair mais sangue").

**O giro (v11):** no giro do arremesso o corpo dela é lançado para fora pela força centrífuga (mais de 3 g), esticado como a ponta de um chicote, e passa por cima da cabeça dele. A câmera lenta da soltura começa 0,1 s depois, com ela já no ar.

> [!warning] Regras do agarrão
> - O olhar da criatura fica **travado na Clear** do início ao fim.
> - Durante a gargalhada, o braço livre fica **ao lado do corpo**.
> - O zoom no rosto (FOV, criatura congelada, olhos fechando) foi **rejeitado**.

## Visual (feito em 25/11/2026)
O corredor é o **corredor do prédio da Clear, sonhado**: começa normal demais, se repete e se desmancha até a beira. Antes eram 5 faces lisas com uma textura só, e nenhuma luz própria.

| Zona | Trecho | O que tem |
|---|---|---|
| 1. Normal demais | spawn → rosnado (0–50 m) | Atrás dela, o **elevador fechado com o "3"** (ela não lembra de ter entrado). Portas 301, 302 e 303 com capacho, quadros, relógio e extintor; tudo aceso. |
| 2. A repetição | a fuga (50–300 m) | Só portas **302**, algumas com a placa **"3O2"**. O **cartaz da Helena** se multiplica até forrar a parede (6, 15, 28 cópias). Post-its de estudo ("PROVA SEXTA!", "não dormir", **"ACORDA"**), fotos de família com o rosto riscado, **relógio sem ponteiros**. |
| 3. O sonho desmancha | até a beira (300–520 m) | Revestimento sujo; portas cada vez **mais altas e tortas**; garras, rachaduras; folhas do caderno dela no chão ("não dormir na cafeteria"); caderno aberto com "acorda acorda ACORDA"; pedaços de parede; a **laje quebrada** com ferragem na beira; pedaços flutuando no abismo. |

**Para todo o corredor:**
- **Acabamento:** granilite, lambri azul-petróleo até 1,2 m com meia-cana, reboco, rodapé e teto.
- **Calhas fluorescentes** penduradas em correntes, a cada 10 m. Metade tem luz real (23); 7 piscam com os `FlickerBuzz` e 7 estão queimadas.
- **As luzes apagam 14 m atrás dela na fuga.** O escuro vem junto com a criatura, e voltar deixa de ser opção. A regra fica no `NightmareDirector.extinguishBehindDistance`.
- **Luz ambiente:** o azul da cena cai para 35% na caminhada e na fuga (`NightmareCorridorAmbient`). Assim as calhas mandam, e o escuro entre elas é escuro. No ataque e no agarrão o ambiente original volta.
- **O que não mudou:** a criatura, o agarrão, o mundo vermelho, a lua e os sons. O acabamento some na queda junto com o corredor (`fallHideObjects`).

> [!note] O cartaz no sonho
> A Clear vê o cartaz da Helena no pesadelo **antes** de vê-lo de verdade na portaria (Ato 2): é um presságio.

Arquivos:
- `Blender/build_nightmare.py`, grupos `hall` e `decay`, que geram `Models/Nightmare/{Hall,Decay}.fbx`.
- `Editor/NightmareFinishSetup.cs`: raiz `NightmareFinish`, marcador `Temp/NightmareFinishSetup.pending`.
- `FX/FixtureGlow.cs`: o tubo da calha segue a luz.
- `Narrative/NightmareCorridorAmbient.cs`.
- Preps de vídeo `nightmaretourvideo` e `nightmarechasevideo`, em `Editor/NightmareTourDemo.cs`.

## Neblina volumétrica — TESTE (18/12/2026, branch `neblina-volumetrica`)
Teste **só no Prólogo**, a pedido do usuário. Ainda não aprovado; nada commitado.
- **1ª tentativa: Pure Volumetric Fog** (BK, Asset Store, grátis; em `Assets/BK`). É neblina rasteira que segue um Terrain e só usa a luz direcional. O usuário achou **longe do Silent Hill: Townfall** sozinho; voltou depois só como camada rastejante (abaixo).
- **Atual: URP Volumetric Fog** (Cristian Qiu, MIT, v0.5.91), **embutido** em `Packages/com.cqf.urpvolumetricfog`. Foi embutido porque o Unity não acha o `git` e não baixa pacote por URL.
  - Renderer feature `VolumetricFog` no `PC_Renderer`. Fica inerte em todos os atos; só liga onde um Volume a habilita.
  - Volume global `NightmareVolumetricFog` (prioridade 20), com perfil `Settings/NightmareFog/NightmareVolumetricFog.asset`:
    - distância de 42 m, densidade 0,55, atenuação de 11 m, 112 passos;
    - cheia no piso (180,88) e some a 190,2 (teto 186,18 + 4 m);
    - sem luz da direcional e sem APV, então onde não há lâmpada ela só escurece.
  - `VolumetricAdditionalLight` nas 23 calhas (espalhamento 1,6, anisotropia 0,35, raio 0,35). Cada lâmpada acende um halo na névoa, e quando o diretor apaga a calha atrás da Clear o halo some junto.
  - A raiz entra no `fallHideObjects`. A névoa de distância (Exp² 0,041) continua; a de partículas (DreamFog) foi desligada (abaixo).
- **Camada rastejante (pedido "combine com aquele plugin"):** o Pure voltou, só como névoa rente ao chão, por baixo da névoa iluminada (o Pure desenha junto dos transparentes e a iluminada vem depois, antes do pós).
  - Filhos `RasteiraPure` + `RasteiraTerrainInvisivel` (Terrain plano, sem colisor e sem desenho; `Settings/NightmareFog/NightmareCreepTerrain.asset`).
  - Altura de 1 m, densidade 0,5, vento de 0,9 m/s rumo à beira.
  - O ruído abre buracos (cobertura 0,3, contraste 2, escala 4,5 m e 1,8 m).
  - Descoberta: o shader do Pure trava o passo do raio em ≥ 2 m e borra o ruído por ele. Foi preciso alcance curto (28 m), 64 a 128 passos, filtro de ruído 0,25 e mip bias -1; sem isso o véu fica liso e parado. A sonda `Editor/NightmareFogProbe.cs` (marcador `Temp/NightmareFogProbe.pending`) renderiza os modos de depuração Fog, NoisePattern e SolidVolume.
  - `FX/CreepingFogLightFollow.cs`: o Pure ignora as calhas, então este componente mede a luz das calhas acesas adiante da câmera e reescreve a cor ambiente do plugin a cada quadro. A bruma clareia perto de uma lâmpada e afunda no escuro longe dela ou quando a calha apaga. É uniforme na camada inteira.
  - **DreamFog desligado (pedido do usuário, 18/12/2026):** os cartões da neblina de partículas antiga cortavam duro no chão e nas paredes (retângulos) e ficaram redundantes. O setup só DESATIVA o objeto `DreamFog`; o `DreamParticle` segue lendo as peças do corredor guardadas nele, e o agarrão já ignora névoa inativa. No vídeo, o SEM liga só a renderização dele, para o antes/depois ser fiel.
- **Mais densa e mais cinzenta (pedido de 18/12/2026, "principalmente a rastejante"):**
  - **Rastejante:**
    - densidade 0,3, que é o TETO do plugin (o `OnValidate` corta acima disso; o 0,5 de antes já virava 0,3);
    - altura de 1,3 m;
    - buracos mais raros e nunca vazios (cobertura 0,42, piso do ruído 0,4);
    - cor cinza neutra 0,68;
    - o `CreepingFogLightFollow` vai de cinza-chumbo 0,17 no escuro (não some mais) a 0,60 sob a calha.
  - **Iluminada:** densidade 0,8 e atenuação de 9 m.
  - **Névoa de distância da cena (RenderSettings):** era azul-escura (0,0015; 0; 0,2) Exp² 0,041 e agora é cinza (0,20; 0,205; 0,215) Exp² 0,055. O mundo vermelho do agarrão guarda e restaura esses valores. No vídeo, o SEM volta à original.
- **A névoa reage ao movimento (pedido de 18/12/2026, "ao passar pela névoa, ela deve reagir conforme o movimento do personagem"):**
  - **Componentes:**
    - `FX/FogWakeSource` marca quem anda: a Clear (raio 0,75 m) e a criatura (raio 1 m, força 1,15).
    - `FX/FogWakeField`, na `RasteiraPure`, segue cada fonte:
      - um ponto vivo nos pés, mais forte andando e mais ainda correndo;
      - um ponto de rastro a cada 0,28 m andados, que vive 5,5 s. Nesse tempo o buraco alarga e enfraquece, o ruído é puxado no sentido do passo e gira em redemoinho, com o sentido alternando de ponto em ponto.
    - Os pontos vão ao shader como globais (`_FogWakePos/_FogWakeVel/_FogWakeBounds/_FogWakeCount`, até 32). Fora do pesadelo `_FogWakeCount` = 0 e nada muda.
  - **Shader:** `Assets/_Project/Shaders/FogWake.hlsl`.
    - **Rastejante (Pure):** abre o buraco (−95%), amontoa névoa num anel em volta (+100% e +12% de altura) e lê o ruído deslocado (arrasto + giro).
    - **Iluminada (URP Volumetric Fog):** só abre (−85%) na altura das pernas, até ~1,6 m acima dos pés. Sem isso o rastro ficava escondido pela névoa de cima.
  - **Patches em plugins de terceiros (marcados "TheDelivery"; somem se o plugin for atualizado):**
    - `Assets/BK/Pure_VolumetricFog/Runtime/Resources/PureVolumetricFog/PureVolumetricFogCommon.hlsl` (include + 3 trechos em `GroundFogDensityAtPosition`);
    - `Packages/com.cqf.urpvolumetricfog/Shaders/VolumetricFog.hlsl` (include + 1 linha no raymarch);
    - `Assets/BK/Pure_VolumetricFog/Runtime/PureVolumetricFog.cs`: teto de densidade 0,3 → 1,5. A rastejante agora está em 0,6, de fato mais densa.
  - **Vídeo:** prep `fogwake` (`NightmareFogWakeShow`): câmera de fora SEM/COM reação, câmera lateral, primeira pessoa nos pés, e ela vira para ver o rastro se fechando. Nas câmeras de fora, o corpo sem cabeça some e o modelo de sombra aparece. Vídeo `Prologo_NeblinaReageAoMovimento` (Drive 1ni-3f-5p8jTvpKHdHxZTNEmRipflzrPe).
- **Rastro refeito como MAPA (pedido de 18/12/2026, "não está muito evidente o rastro"):**
  - **Por que trocou:** a 1ª versão (até 32 pontos soltos enviados ao shader) abria um buraco pequeno e mole, que perdia força logo. Também ficava cara: cada passo do raio percorria todos os pontos.
  - **Agora:** o `FogWakeField` mantém uma textura vista de cima (28 m, 320², ARGBHalf) que segue a câmera, atualizada a cada quadro por `Hidden/TheDelivery/FogWakeMap` (ping-pong com `Graphics.Blit`). Cada fonte é pintada como um segmento entre a posição anterior e a atual, então não fica falha nem correndo.
  - **Canais do mapa:** R = abrir; A = anel onde a névoa empurrada se amontoa; GB = arrasto do ruído.
  - **Comportamento:**
    - o mapa fecha de forma linear em 10 s;
    - o shader o deixa todo aberto até ~45%, ou seja, nítido por ~4,5 s e depois fechando devagar;
    - espalha um pouco a cada quadro e é carregado por um campo de giro (curl de ruído), então a névoa volta em redemoinhos;
    - a borda é irregular, e ficam fiapos dentro do corredor onde a névoa era mais grossa.
  - **Leitura nos shaders:** os dois plugins leem o mapa com uma amostra por passo (`FogWake.hlsl`).
  - **Raios:** Clear 0,85 m, criatura 1,15 m.
  - **Vídeo:** prep `fogwake` com câmera alta atrás (SEM/COM), câmera atrás, lateral, pés, e ela vira para olhar. `Prologo_RastroNaNevoa` (Drive 1bvOSLsNdkSHRnwazSMroF6s4Ce0FK1M3).
- **Cor anterior de volta (pedido de 18/12/2026, "deixe a névoa na cor anterior"):** o cinza do "mais cinzenta" foi desfeito e as cores azuladas originais voltaram:
  - rastejante (0,70; 0,73; 0,80), ambiente (0,25; 0,26; 0,31);
  - acompanhamento de luz de 0,05 no escuro a 0,62 sob a calha;
  - névoa de distância (0,0015; 0; 0,2).
  - Ficam a densidade maior (rastejante 0,6, iluminada 0,8, distância Exp² 0,055) e o rastro. Vídeo `Prologo_NevoaCorAnterior` (Drive 1zS3KrrD-_bD-WMm28h8GYQMGr2xrzeDJ).
- **Vermelho do killer (pedido de 18/12/2026, "quando o killer aparecer, a névoa e as luzes devem assumir um tom de vermelho, porém o vermelho acontece gradualmente"):**
  - **Gatilho:** `Narrative/NightmareKillerRed`, na raiz `NightmareVolumetricFog`, espera o killer (o `creatureObject` do diretor) ficar ativo, o que acontece no rosnado (`SpawnCreature`).
  - **Rampa:** 0,4 s depois, leva tudo ao vermelho em 16 s, em curva suave (começa e termina devagar). Muda:
    - as 23 calhas (luz 1; 0,12; 0,08), e com elas os halos da névoa iluminada, que tinge pela cor da luz;
    - os tubos das calhas: o `FixtureGlow` agora segue também a COR da luz;
    - a lua (0,55; 0,06; 0,05);
    - a rastejante (`CreepingFogLightFollow.Redness`: cor 0,78; 0,22; 0,20 e ambiente vermelho);
    - a névoa de distância (0,16; 0; 0,012) e o ambiente da cena (0,16; 0,006; 0,02), partindo do valor do momento.
  - **Limites:** só escreve enquanto sobe. No ataque, agarrão ou corte ele para onde estiver, porque as cutscenes aprovadas (mundo vermelho, lua) salvam e restauram fog/ambiente. Se o pesadelo voltar ao corredor (teclas de debug), as cores voltam ao original.
  - **Vídeo:** prep `killerred` (`NightmareKillerRedShow`), com o pesadelo rodando de verdade e gamepad virtual: começa 7 m antes do rosnado, o killer aparece e ela foge por 21 s. Log com o vermelho por segundo. `Prologo_VermelhoDoKiller` (Drive 1VJTDGC2O9IJwoYwSvh_J9_5MR4LWDIuy).
- **Killer aparece mais adiante (pedido de 18/12/2026, "o killer deve spawnar um pouco mais à frente, e não tão cedo"):**
  - `NightmareGrowlMoveSetup` (marcador `Temp/NightmareGrowlMove.pending`) leva o rosnado (`GrowlPoint`) de 44,7 m para 75 m do início da caminhada (z 760,1), já na zona 2.
  - O ponto onde o killer nasce (`CreatureSpawnPoint`) vai junto e mantém os 13,6 m atrás dela (z 773,7). O ponto do rosnado está livre de colisores; a fuga até a beira fica com 444 m.
  - No ritmo de caminhada, o killer agora vem aos ~49 s (antes, ~28 s).
  - Vídeo: prep `killerspawn` (o `killerred` desde o início, sem teletransporte), `Prologo_KillerMaisAdiante` (Drive 16E05XSA59N_tz9IMCLkcBMxbsMYEoqGq).
- Arquivos:
  - setup: `Editor/NightmareVolumetricFogSetup.cs`, menu "Nightmare - Neblina volumétrica (teste)", marcador `Temp/NightmareVolumetricFog.pending`;
  - vídeo: prep `nightmarefog` em `Editor/NightmareFogShow.cs`, com SEM/COM em 6 pontos;
  - `Editor/PackageResolveMarker.cs`: marcador `Temp/PackageResolve.pending`, que força o Package Manager a reler o manifest.

## Mixagem (decisão de 16/12/2026)
A risada ensurdecedora (76–82 s) e o rosnado (34 s) estouram de propósito: o usuário decidiu manter **sem limitador**.

## Susto da virada (22/12/2026)
**Pedido:** quando ela olha para trás e vê a criatura, tocar um som de susto **diferente** do `JumpscareHit` dos outros sustos, gerado no ElevenLabs.

**Escolha:** o usuário escolheu o candidato **A2** entre quatro (SFX v3, 4 s, 13 créditos cada, 53 no total): violinos dissonantes sobre um grave profundo. O arquivo é `SoundEffects/NightmareLookBackSting.wav`, nivelado com limitador leve.

**Como funciona:**
- Toca no **quadro em que a criatura entra na tela** durante a virada, e não no rosnado. A criatura entra aos 0,375 s depois do rosnado, e o golpe cai aos 0,42 s, quando ela já está 10° para dentro da borda.
- `NightmareDirector.Growl.cs` calcula esse instante antes de virar, invertendo a curva da virada. Um som com subida antes do golpe começa mais cedo, ou já do meio dela.
- Vai pelo `JumpscareAudio`, mas abaixa o resto só para **0,5** (os outros sustos abaixam para 0,18). O trecho forte do rosnado cai logo depois do golpe, e com 0,18 ele sumia.
- Campos no Inspector: `lookBackStingSound`, `lookBackStingHitTime`, `lookBackStingVolume`, `lookBackStingDuckTo`, `lookBackStingEdgeMargin`.

**Ferramentas:**
- Setup `Editor/NightmareLookBackStingSetup.cs`, marcador `Temp/NightmareLookBackSting.pending`.
- Gravação: prep `nightmarelookback` (`Editor/NightmareLookBackDemo.cs`), marcador `90 Assets/Scenes/Nightmare.unity nightmarelookback`. O arquivo `Temp/LookBackStingCandidate.txt` troca o som só na gravação.
- Vídeos: `Prologo_SustoDaVirada_Candidatos` (a escolha) e `Prologo_SustoDaVirada` (o final), no Drive e no Desktop.

## Pele da criatura (23/12/2026)
Pedido: "Melhore a textura da criatura do ato nightmare. Traga realismo para o modelo." Mesma malha, rig e animações; só texturas, sem créditos.
- Antes: só a cor, com brilho 0,78 igual no corpo todo ("látex"). Agora: couro enrugado, fibras de músculo, veias, cicatrizes, dentes manchados, partes foscas e molhadas, AO.
- `Blender/stalker_realism.py` → `Models/Stalker/Textures/Stalker_*Real.png`; ligado em `Stalker.mat` pelo `Editor/CafeRealismSetup.cs`. O `StalkerMaterialSetup` antigo religa a textura velha: se rodar, rodar o CafeRealismSetup depois.
- Prep `stalkerskin` (antes/depois com luz de estúdio só da filmagem). Vídeo: Drive `Texturas_Criatura_e_Ato1_v1.mp4` (1ghpcF5snVUjjYlowZBiftrI6lXLIi-6O). Não commitado.

## Realismo do corredor, rodada 1 (feito em 23/12/2026)
Meta do usuário: Ato 1 e Pesadelo com realismo de jogo AAA, em rodadas até ele dizer que chegou. 0 créditos (fotos e modelos CC0 da Poly Haven + Blender).

- **Foco do sonho:** o desfoque ia de 0 a 1,6 m (tudo além de um braço ficava borrado). Agora 5 a 26 m: perto é nítido, o fundo segue turvo. Vinheta 0,55 → 0,42; aberração 0,35 → 0,12. Aprovado pelo usuário em 23/12.
- **Paredes, teto e piso:** reboco pintado e verde-petróleo de fotos escaneadas; limpos até 50 m, descascados dali em diante; granilite no piso.
- **Relevo:** 48 vigas com pilares, canos, descidas com registro, grelhas, cabos soltos, entulho, poças, escorridos; banco, armário e duas cadeiras antes do rosnado (com colisor).
- **Luz:** luminária de dois tubos à vista, com sombra; metade das calhas fica apagada (antes brilhavam sem iluminar). A lua não atravessa mais as paredes. Penumbra neutra no lugar do azul puro.
- **Névoa:** rasteira baixada de 1,3 para 0,5 m a pedido do usuário (23/12: "mais rasteira"); densidade e cor mantidas; o clarão em volta da lâmpada caiu (1,6 → 0,6) e os passos 112 → 72.
- **Desempenho (1080p, Editor):** ~65 → ~57 fps.
- **A fazer:** as portas. (A beira do abismo foi refeita em 2026-12-23, ver a seção dela.)

Ordem: NightmareFinishSetup → NightmareVolumetricFogSetup → `NightmareRealismSetup`. Fontes: `Blender/nightmare_photoreal.py`, `Blender/build_nightmare_arch.py`. Vídeo: `Prologo_Realismo_v1`.

## Como termina
No impacto. O pesadelo não trata o despertar: quem recebe é o [[Ato 1 - A Cafeteria]], com o beat `Awakening`. O corte cai no escuro **entre** as duas cenas.

## Arquivos-chave
- `Assets/Scenes/Nightmare.unity`
- `Scripts/Narrative/NightmareDirector.cs` e as partials `.Growl`, `.Chase`, `.Attack`, `.Grab`, `.GrabExtend`, `.GrabLaugh`, `.GrabCinema`, `.GrabRedWorld`, `.GrabMoon` e `.GrabTake`
- Acabamento: `Editor/NightmareFinishSetup.cs` + `Blender/build_nightmare.py` (ver Visual)
- Clipe: `Models/Stalker/Stalker_GrabExtend.fbx`; rebuild: `Editor/NightmareGrabExtendRebuild.cs`
- Sons: `NightmareHeldLaugh.wav`, `NightmareChokeSqueeze.wav`, `NightmareThrowRoar.wav`, `ClearChoking.wav`; trilha `NightmareDarkAmbient.ogg`

## O elevador (abertura, 2026-12-23)
Pedido do usuário: o ato começa com a Clear no elevador, que desce, despenca e bate; ela levanta, vê a porta aberta e daí começa a caminhada pelo corredor.
- **Código:** `NightmareDirector.Elevator.cs` (o beat) e `NightmareElevator.cs` (a cabine: visor, poço passando nas janelas, luz, faíscas, destroços). O número do beat no enum é 7 para não deslocar os saves; na história ele é o primeiro.
- **Montagem:** `Blender/build_nightmare_elevator.py` + menu *Tools/The Delivery/Nightmare - Elevador (abertura)*. Rodar **depois** do `NightmareRealismSetup`, que religa a parede do fundo.
- **Depois da batida:** uma folha da porta fica torta, o difusor pende do teto, o visor para no 3 e a luz da cabine apaga quando ela está a 9 m.
- **Sons:** na versão 1 eram reaproveitados do projeto; na 2 são dedicados (ver abaixo).
- **Desempenho:** 79 fps na descida e 73 na queda, em 1080p.
- **Gravação:** prep `nightmareelevatorvideo` (marcador de 110 s). Os outros preps da cena pulam direto para o corredor.
- **Vídeo da versão 1:** `Prologo_Elevador_v1`.

### Versão 2 (2026-12-23)
Pedido do usuário: texturas e composição mais realistas, efeitos visuais de queda, névoa rasteira entrando na cabine, sons novos do ElevenLabs.

- **Cabine:** aço escovado, laminado creme gasto em cima e mogno embaixo com faixa e corrimão de aço, piso de borracha pastilhado, parafusos aparentes, interfone, botões de alarme e porta, aviso emoldurado "Elevador em manutenção, use a escada", alçapão no teto. Um mapa de desgaste próprio (sujeira nos cantos, escorridos, marcas de sapato, metal polido) é aplicado pelo shader `TheDelivery/LitGrime`.
- **Queda:** luz dos andares varrendo a cabine pelas janelas da porta, luz de emergência âmbar, faíscas com clarão, poeira subindo, cacos sem peso, portas e alçapão chacoalhando, visor enlouquecendo, lente distorcida. Depois da batida: cabo rompido pendurado, alçapão aberto, faíscas soltas, visão atordoada que se recompõe. Vermelho continua reservado à criatura.
- **Névoa:** a rasteira do corredor passa a soleira quando a porta abre, avança baixa pelo piso em cerca de 10 s e a envolve enquanto ela se levanta.
- **Sons:** 13 efeitos dedicados (`SoundEffects/Elevator/`). O zumbido no ouvido é o de antes; as vozes da Clear mudaram na versão 4.
- **Vídeo:** `Prologo_Elevador_v2`.

### Versão 3: a batida (2026-12-23)
Pedido do usuário: a batida não convencia, e os sons novos não se percebiam.

- **Batida:** agora dura 1,45 s à vista antes de apagar. Esmaga, arremessa a Clear para cima, quica e a derruba de lado. As folhas da porta abrem uma fresta, o alçapão e o cabo despencam, faíscas, cacos e poeira.
- **Som da batida:** remontado com as tomadas do ElevenLabs já pagas (0 créditos): golpe, corpo grave, rebote em 0,60 s e eco do poço. Tudo o que tocava na queda é cortado no instante do golpe.
- **Sons antigos:** saíram o vento e o baque reaproveitados; o grito baixou. Os sons novos subiram.
- **Vídeo:** `Prologo_Elevador_v3`.

### Versão 4: vozes da Clear (2026-12-23)
O usuário aprovou o elevador e pediu grito e respiração que não se repitam em outros momentos.

- **Vozes só deste momento** (`SoundEffects/Elevator/Elevator_Clear*.wav`): susto no tranco, grito da queda (perde o ar, grita de novo e a batida corta), gemido com tosse e respiração no chão, esforço em dois arrancos ao se levantar.
- **Custo:** 100 créditos do ElevenLabs (2 versões de cada).
- **Ainda repetido em outros atos, por decisão do usuário nesta rodada:** `ClearScream_Grab` segue ligado no Apartamento, no Navio e na Estrada, além do agarrão.
- **Vídeo:** `Prologo_Elevador_v4`.

## A beira do abismo (refeita em 2026-12-23)
Antes, os 3 segundos de *"Acabou o corredor"* eram praticamente tela preta: a laje era uma fila de dentes e não havia nada além dela.

- **O corredor arrebentado:** a tinta quebra antes, o tijolo sai em fiadas partidas, o concreto mostra o agregado e a ferragem torta (`Blender/build_nightmare_abyss.py`; concreto do Poly Haven, CC0).
- **O abismo:** 9 pedaços do próprio corredor à deriva, 6 com a lâmpada ainda acesa (algumas falhando), sumindo no fundo. Luar frio na beira, contra o vermelho da fuga; névoa caindo pela borda.
- **Ela olha para baixo** (46°) e volta, dentro dos mesmos 3 s; termina na pose de antes, e o agarrão não mudou.
- A luz ambiente roxa original só volta quando o mundo fica vermelho.
- **Névoa rasteira:** as falhas saíam retangulares (ruído em células, numa textura de 64). Agora ruído suave de 256, girado em relação às paredes. Só no pesadelo: os Atos 5 a 7 usam 64 e seguem como estavam.
- **Ordem dos instaladores:** Finish → VolumetricFog → Realism → **NightmareAbyssSetup** → Elevator. O Finish recria a laje antiga (`BrokenEdge`); o Abyss a retira.
- **Desempenho em 1080p:** 60 a 72 fps na beira; 50 no instante em que ela olha para baixo.
- **Vídeo:** `Prologo_Abismo`.
- **Poças do corredor:** deixaram de mostrar o contorno quadrado sob luz forte (brilho preservado desligado em `NmPuddle0` a `2`). Ajuste feito depois do vídeo.

## O labirinto (2026-12-23)

O corredor reto virou um percurso com decisões (354 m: 154 de caminhada, 200 de fuga).

- **A luz mostra o caminho.** Em cada uma das 4 bifurcações, uma lâmpada acende do lado certo. Na fuga o mundo fica vermelho e só ela continua branca. Na última bifurcação ela hesita.
- **Portas entre as seções (5).** Na caminhada batem e trancam atrás dela; a terceira vira parede quando ela não está olhando. Na fuga a criatura as arrebenta, a última emperra, e abrir devolve fôlego.
- **O corredor que mente.** O mesmo trecho três vezes: uma porta entreaberta se fecha devagar; na repetição ela bate, e um telefone toca atrás de outra; na terceira tudo está de cabeça para baixo, com as luminárias brotando do chão.
- **O que despenca:** 4 armários tombam e 4 lâmpadas caem. A criatura perde tempo arremessando os móveis.
- **Becos:** porta com batidas, parede de cartazes da Helena, porta alta demais, cadeira virada para a parede. No beco a criatura avança mais devagar por alguns segundos.
- Beira do abismo, agarrão e queda não mudaram.
- Pendente: sons próprios no ElevenLabs (hoje provisórios, reaproveitados do projeto).

## Alta definição (2026-12-24)

Todos os objetos do corredor ganharam polígonos, definição e textura.

- **Paredes, piso e teto:** relevo real na malha (tessellation, `LitTess`), fotos 4K; some a partir de 6 m, já na névoa.
- **Refeitos no Blender:** portas 301/302/303, batentes, quadros com retratos, cartazes da Helena, bilhetes, folha "ACORDA", relógio, extintor, marcas de garra, rachaduras, pilares, vigas, canos, luminárias, entulho e móveis (`build_nightmare_hd.py`, `build_nightmare_arch.py`, `nightmare_hd_textures.py`, `nightmare_hd_cards.py`).
- **Criatura e Clear:** malha 4 vezes mais densa, só nesta cena, com poros no relevo.
- **Longe usa versão leve** de portas e batentes.
- **Instalador:** `NightmareHDSetup`, sempre depois do labirinto.
- **Desempenho em 1080p:** corredor 47 fps (a cena antiga, medida do mesmo jeito no mesmo dia, 51 a 52); beira 49 a 71; elevador 68. Texturas 871 MB.
- **Ficou de fora:** cidade ao fundo do abismo e modelo do elevador; o rosto da Clear segue com a textura antiga.
- **Vídeo:** `Prologo_AltaDefinicao`.

## Sombras e respiração (2026-12-24)

- **Sombras andando.** Dois tipos: vultos pretos, de borda esfumaçada, e sombras na parede sem ninguém que as projete. Aparecem nas 4 bifurcações, nos becos, nos corredores e na reta final. No corredor invertido, a sombra anda de cabeça para baixo.
- **Regra de leitura:** as sombras vão sempre para o lado errado; a luz branca continua dizendo a verdade.
- **Luz:** a lâmpada comum enfraquece enquanto um vulto passa; na fuga, uma contraluz vermelha recorta os das bifurcações.
- **Respiração da criatura.** Lenta de longe, ofegante de perto, abafada quando há parede no meio; o peito acompanha. A trilha da fuga baixou (0,9 para 0,6) para ela aparecer.
- **Instalador:** `NightmareShadesSetup`, depois do labirinto.
- **Desempenho:** corredor 46 fps (antes 47).
- **Pendente no ElevenLabs (já aprovado):** versão própria da respiração de perto (hoje é uma remixagem da de longe) e os 9 sons do labirinto; a fila gratuita estava cheia.
- **Vídeo:** `Prologo_SombrasRespiracao`.

## Dois sustos no trajeto (refeitos em 2026-12-24)

A primeira versão (mulher atrás da porta e criatura no teto) foi recusada: pouco profissional perto do cenário, e quem assusta devem ser **só as entidades das sombras**, nunca a criatura.

- **A entidade.** Forma de gente, alta e magra, braços e dedos um pouco compridos. **Toda preta e sem rosto**: a cabeça é lisa, sem olhos, nariz, boca ou orelhas, e nenhuma luz pega nela. O que se vê é a silhueta. (Refeita em 2026-12-24 a pedido; a versão com órbitas e mandíbula e uma versão disforme foram descartadas.)
- **Contraluz.** Como ela é preta, a luz não apaga mais durante o bote: pisca por 0,1 s e volta estourada atrás dela, e o corpo se recorta contra a névoa clara. O corpo é desenhado depois da névoa (`ShadeOverFog`), senão ficaria cinza a poucos metros.
- **Sem aviso (2026-12-24, 3ª rodada).** As aparições antecipadas foram cortadas: mostrar a entidade antes prepara o jogador, e aí ele não se assusta. Ela aparece **uma única vez** em cada susto, já no bote. Entre a luz piscar e o grito passam 0,23 s.
- **Mais terror (2026-12-24, 5ª rodada).** Ela não atravessa mais a Clear: ela **pega**. Continua sem nenhum aviso antes do bote; o terror vem depois do golpe.
- **1. Diante da porta (caminhada, a uns 34% do trajeto).** A luz pisca e ela já está saltando. As mãos batem, a Clear cai de costas e o grito corta seco no baque. No silêncio ela está em cima, de quatro, e torce a cabeça em três estalos, com a luz falhando em cada um. A mão desce sobre o rosto, a luz morre e volta no **segundo bote**. Escuro, corredor vazio, o fôlego; a Clear olha para os lados e se levanta. São uns 7 s sem controle, e nada mais ameaça o jogador nesse tempo.
- **2. De dentro da parede (reta final da fuga, a uns 80%).** Ela sai da parede, agarra a cabeça da Clear e a esfrega na parede oposta por quase 1 s. O jogador mantém o controle e a criatura que persegue espera 1,6 s.
- **Acabamento.** Fumaça preta saindo da borda do corpo, mãos com a pele entre os dedos corrigida (esticava em pontas quando a mão abria).
- **Sons novos** (`Nightmare_ShadeDown`, `Nightmare_ShadeDrag`): remixagem de sons que o jogo já tinha, sem crédito.
- **Vídeo atual:** `Prologo_SustoMaisTerror`.
- Uma vez cada, só se a câmera estiver voltada para lá.
- **Som:** sem silêncio longo antes; o golpe é o som próprio dela (ver abaixo).
- **Modelo:** `Blender/build_shade_entity.py`. **Instalador:** `NightmareScaresSetup`, por último, depois das sombras.
- **Animação refeita (2026-12-24, 2ª rodada).** O corpo ganhou dedos articulados e um bote feito do zero para cada susto.
- **Som próprio da entidade (ElevenLabs, 2026-12-24).** Só ela tem: um grito que despenca do agudo para o grave (`Nightmare_ShadeScream`), nascendo junto com o bote, e estalos de osso secos (`Nightmare_ShadeBones`), um só, colado no grito. O golpe-base do jogo não toca mais nesses dois sustos. A barra de fôlego some enquanto ela está na tela.

## O final novo: as que choram, o pentagrama e a última porta (2026-12-24)

Pedido do usuário, construído no mesmo dia. **Aguardando avaliação.** Beat novo `TheWake = 8`, entre a fuga e a pegada. Tudo é contínuo: não há corte nem teletransporte.

1. **A fuga acaba numa porta (D6)**, 262 m depois do elevador. Ela abre e passa; a porta bate, a criatura esmurra o outro lado quatro vezes e desiste. Escuro total por alguns segundos.
2. **O corredor das que choram** (49 × 5,4 m). Pedido do usuário depois da primeira versão, que tinha 28 entidades: *superlotação*, com sensação de perigo ao passar. Agora são **285**, ombro a ombro, com uma única fresta sinuosa.
   - Seis poses, todas de cabeça baixa: mãos no rosto, braços caídos, abraçada em si, mãos juntas, segurando a cabeça, mão estendida.
   - O corpo cede quando ela encosta e o passo cai até a metade. Em cinco pontos um par fecha a fresta e ela tem que empurrar.
   - As mais próximas param de se mexer e de chorar enquanto ela passa.
   - Fora da vista, as que ficaram para trás se viram para ela e fecham a fresta. **Nenhuma ataca.**
   - A luz acende à frente e apaga atrás.
3. **A sala** (26 × 25 × 8,6 m): um único ponto de luz sobre o pentagrama de sangue, 22 TVs em volta com chuvisco (depois 663). Quando ela pisa no centro, as TVs apagam e a luz da última porta acende no fundo.
4. **A última porta (D7)** abre na beira do abismo. Ela anda sozinha até a marca, e o desfecho é o de sempre (agarrão, arremesso, queda), sem mudança. *(Trocado no mesmo dia: ver "Ajustes do final" abaixo.)*

**Som.** A trilha do ato cai quase a zero quando a porta bate e volta na última porta. Os 9 sons de portas, móveis e lâmpadas do labirinto agora são do ElevenLabs (71 créditos). **Faltam, aguardando OK (~400 créditos):** 3 choros, 8 pedidos de ajuda sussurrados, chuvisco das TVs e zumbido da sala. Enquanto isso o corredor usa um sussurro antigo do projeto e as TVs estão mudas.

**Testes.** Fuga inteira, caminhada e final sem exceções. Desempenho: 90 fps de média no corredor (1% pior: 62) e 141 na sala.

**Arquivos.** `Blender/build_shade_mourner.py` (roda dentro do `build_shade_entity.py` com `MOURN=1`), `Blender/build_wake_props.py`, `NightmareMazeSetup.Wake.cs`, `NightmareWakeSetup.cs` (agora o ÚLTIMO instalador), `NightmareWake.cs`, `NightmareDirector.Wake.cs`, `TvStatic.shader`. Testes: `mournshow`, `mournstills`, `mournend`, `mournfps`. Vídeo: `Prologo_FinalNovo`.

## Ajustes do final: desabamento, choro, TVs e telecinese (2026-12-24)

Pedido do usuário em 4 itens, construído no mesmo dia. **Aguardando avaliação.** O agarrão, o arremesso e a queda na beira **não fazem mais parte do caminho do jogador**: o código continua e só abre pela tecla 5 (debug).

1. **A entrada desaba.** A criatura esmurra a porta (luz vermelha vaza por baixo), a Clear se vira e recua sem controle, o teto abre e a laje cai em três levas. A poeira sobe com os destroços, avança pelo corredor e passa por ela. Quando baixa, a porta está soterrada. O controle volta em 7,5 s.
2. **Algumas choram.** 18 das 285 choram em laço, sacudindo o corpo; outras pedem ajuda quando ela passa. *(Som trocado na segunda rodada, abaixo.)*
3. **As TVs.** De 22 para **663**, em 227 pilhas de até 9, em anéis que crescem até virar paredão. 26 queimadas. Chuvisco visível de qualquer distância; oito pontos de chiado.
4. **O fim novo (beat `TheRitual = 9`, 27 s, sem controle).**
   - A última porta abre e a criatura está ali. Ergue o braço e aponta o **indicador**: a Clear sai do chão, com cacos e TVs levitando em volta.
   - Com um golpe do dedo ela é arremessada de costas até o meio do pentagrama. As TVs morrem todas juntas.
   - Silêncio. As 38 velas acendem sozinhas, dando a volta no círculo. As TVs voltam cada vez mais fortes.
   - Ela se debate e grita; a visão dela vira chuvisco até tomar tudo e desliga como uma TV de tubo. Corta para a cafeteria.

**Correção técnica.** A névoa era desenhada por cima da poeira e recortava os objetos em branco. Poeira, chamas e fios agora são desenhados depois dela (`OverFog.cs`).

**Testes.** Percurso inteiro até a cafeteria sem exceções. Desempenho: 83 fps no corredor (1% pior: 53) e 130 na sala (97).

**Arquivos.** Blender: `build_ritual_actors.py`, `build_ritual_props.py`, `build_ritual_dust.py`. Jogo: `NightmareRitual.cs`, `NightmareCollapse.cs`, `NightmareTvWall.cs`, `OverFog.cs`, `DustLamps.cs`, `NightmareDirector.Ritual.cs`, `NightmareWakeSetup.Ritual.cs`. Testes: `ritualend`, `collapseshow`. Vídeo: `Prologo_RitualTelecinese`.

### Segunda rodada: pedaços que surgiam, vozes e música (2026-12-24)

Três ajustes pedidos pelo usuário. **Aguardando avaliação.**

1. **Pedaços surgindo na frente dela (corrigido).** O monte que soterra a porta era ligado pronto dentro da nuvem, 130 cacos nasciam no ar e as lajes já apareciam abaixo do forro. Agora nada é ligado à vista: tudo espera acima do forro e cai pelo rombo, e cada peça do monte despenca até o lugar dela. O teste `collapseshow` tem um verificador que acusa pedaço que surge, some ou salta: 0 casos em 64 pedaços e 97 cacos. Em tempo real: 69 fps, pior quadro 41 ms.
2. **Vozes das entidades.** Regra do usuário: **nenhuma voz reaproveitada do projeto e nenhuma frase em português na cena**. A remontagem das falas do beco foi apagada e o sussurro antigo saiu. Até os sons novos chegarem, elas estão **mudas**. O código já espera: 20 que choram (`Nightmare_Weep_01..04`), as que cochicham (`Nightmare_Whisper_01..03`) e gemidos sem palavra quando ela passa rente (`Nightmare_Moan_01..03`). O choro não silencia mais perto dela.
3. **A criatura na última porta.** Sem som de susto: entra só música pesada, que cresce com a porta, prende antes do golpe do dedo, afunda na queda e volta com as velas. Provisória: `NightmareDarkAmbient` mais lenta. A definitiva será `Nightmare_RitualScore`.

Vídeo: `Prologo_AjustesFinal`.

### Vozes novas e trilha do ritual (2026-12-24)

Aprovado pelo usuário e gerado no ElevenLabs. **Aguardando avaliação.** Vídeo: `Prologo_VozesETrilha`.

- **Instalados (7 de 11, 623 créditos):** `Nightmare_Weep_01` (mulher) e `_02` (homem), `Nightmare_Whisper_01` e `_02`, `Nightmare_Moan_01` e `_02`, `Nightmare_RitualScore` (30 s). Nenhum tem palavra.
- **Faltam 4 (já aprovados, uns 126 créditos):** `Nightmare_Weep_03`, `_04`, `Nightmare_Whisper_03`, `Nightmare_Moan_03`. O plano gratuito recusou por excesso de gerações, sem cobrar. Basta gerar, salvar em SoundEffects e rodar o NightmareWakeSetup.
- **No corredor:** 20 choram e 10 cochicham, cada uma num tom diferente. Ficou cerca de 10 dB mais intenso que antes.
- **A trilha** entra com a porta, estoura no golpe do dedo, some quando ela cai e recomeça a subida com as velas até o último grito.

### Avaliação das vozes e do ritual (2026-12-24)

- **Gemido feminino rejeitado** (`Nightmare_Moan_01`, lamento agudo colado no ouvido): saiu do jogo. Os próximos gemidos devem ser graves e contidos.
- **Impacto da queda rejeitado (caricato):** eram três sons antigos somados, com um estrondo de cinema. Por enquanto toca só a queda de corpo. O novo (`Nightmare_BodyImpact`) deve ser um corpo de verdade batendo na pedra.
- **Velas:** tocavam o clique do isqueiro do Ato 7. Saiu. Os novos (`Nightmare_CandleIgnite_01..03`, `Nightmare_CandleLoop`) devem ser chama pegando no pavio. Até lá, as velas acendem mudas.
- **Trocados no mesmo dia (ElevenLabs, 78 créditos). Aguardando avaliação.** Vídeo: `Prologo_ImpactoEVelas`.
  - `Nightmare_BodyImpact`: corpo na pedra, tronco e depois o braço. O grito e a música somem 0,1 s antes, então a pancada fica sozinha; depois, silêncio até as velas.
  - `Nightmare_PsiBlow`: o golpe da telecinese agora é um deslocamento de ar. O tom grave gerado era artificial e longo; foi encurtado e coberto com sopro de chama.
  - `Nightmare_CandleIgnite_01..03` e `Nightmare_CandleLoop`: chama pegando no pavio e chamas baixas ao fundo.
  - **Faltam 5, já aprovados (uns 140 créditos):** 2 gemidos graves (`Nightmare_Moan_01` e `_03`), `Nightmare_Weep_03`, `_04` e `Nightmare_Whisper_03`. O plano gratuito recusou de novo por excesso de gerações.

### A sala da ordem: o Receptor e a aparelhagem (2026-12-24)

O usuário escolheu o símbolo **O Receptor** e pediu a sala cheia de conceitos tecnológicos (cabos). **Aguardando avaliação.** Vídeo: `Prologo_SalaDaOrdem`.

**O universo:** existe a **estática**. A ordem pratica **tecnomancia analógica**: TV de tubo, antena, válvula, fita, rádio. Nada digital, nada de ocultismo genérico.

**O Receptor** é o pentagrama invertido visto como aparelho: as duas pontas de cima são antenas em V, o círculo é um dial, a linha do meio é o sinal que vira chuvisco, o centro é uma tela se apagando e a base é o símbolo de terra. Vetor em `Docs/OrderSigil/O_Receptor.svg`.

Onde aparece:
- Pintado em sangue no piso do ritual (no lugar do pentagrama antigo).
- Nas TVs: na calma, um lampejo raro numa tela qualquer; no ritual, por onde o pulso passa.
- Dentro do chuvisco da visão dela, três vezes nos últimos segundos.
- Queimado no fósforo da tela depois que tudo se apaga, antes da cafeteria.
- Estampado em vermelho nas colunas e nos transmissores; desenhado no osciloscópio durante a fúria.

A aparelhagem:
- **Cabos:** mais de 1.400 trechos, 4,4 km. Saem das TVs da frente, viram troncos e se prendem em terminais de porcelana nas pontas do símbolo. No alto, descem em tenda até as pilhas.
- **Quatro transmissores** nas pontas do símbolo: válvulas, osciloscópio, ponteiros, painel de ligação e gravador de rolo com fita derramada no pé.
- **Antena de quadro** de cinco lados em fio de cobre, pendurada sobre o símbolo.
- Antenas em V e espinhas de peixe nas TVs, cornetas nas colunas, malha de terra na base.
- **O sinal:** a estática corre pelos cabos em direção ao símbolo. Quando a criatura puxa, a fita volta de ré; na fúria, dispara. As válvulas esfriam devagar depois que as telas morrem.

Técnico: `NightmareWakeSetup.Tech.cs`, `NightmareWires`, `NightmareRitualTech`, `RitualCable.shader`, `RitualDial.shader`, `Blender/build_order_sigil.py`, `Blender/build_ritual_tech.py`. O instalador recusa cabo que tape as câmeras de cima ou o caminho dela. Sala a 129 fps, igual a antes. Sem som novo: os aparelhos ainda são mudos.

### A sala do ritual em alta definição (2026-12-24)

Pedido: aumentar o realismo das texturas da sala, tudo em alta definição e nada lowpoly. **Aguardando avaliação.** Vídeo: `Prologo_RealismoDaSala`.

- **Televisores refeitos:** seis modelos (madeira anos 70, cinza, monitor de estúdio, creme portátil, preto portátil e um sem carcaça, com o tubo e a bobina à mostra), cada um com três níveis de detalhe e textura 4K. São 643 na sala, com vidro e chuvisco fino.
- **Piso:** concreto escaneado com manchas, poças e rachaduras. O sangue tem espessura e reflete as velas.
- **Transmissores, antenas e cornetas:** metal gasto em três atlas 4K, válvulas e fiação legíveis de perto.
- **Colunas, entulho e velas:** malhas densas com quebra de concreto de verdade e armação exposta.
- **Chão habitado:** 534 restos da montagem (cacos de tela, válvulas, parafusos, ferro de solda, bacia e pincel do sangue, esquemas com O Receptor).
- **Corrigido no caminho:** partes das TVs vistas por trás ficavam transparentes na Unity (faces viradas para dentro). O kit do Blender agora confere isso sozinho (`K.orient`).
- **Desempenho:** corredor 68 fps e sala 108 fps em média (antes: 74–85 e 125–129).

Técnico: `NightmareWakeSetup.Room.cs`, `NightmareScatter`, `NightmareTvWall`, `RitualStone/RitualProp/RitualWax.shader`, `Blender/build_ritual_tvs.py`, `build_ritual_litter.py`, `build_ritual_stone.py`, `build_ritual_candles.py`, `pack_scans.py`.

**Descartado (2026-12-24), retomado em 25/12:** a ideia de um artefato energizado pelo ritual. Ver "O Casulo", no fim desta nota.

## Demonstração (24/12/2026)

Build só com o Prólogo, para mostrar o pesadelo sozinho: `Builds/Windows_Demo/The Delivery Demo.exe` e `Builds/The_Delivery_Demo.zip`.

- **Menu:** o corredor do pesadelo ao fundo, com a lâmpada falhando. Só "Novo Jogo" e "Sair".
- **Ser alcançada pela criatura:** no jogo completo a Clear acorda na Cafeteria. Na demo aparece "VOCÊ MORREU" e a fuga recomeça perto do rosnado, para ninguém perder o ritual.
- **Fim:** depois do símbolo da ordem, o cartão "Fim da demonstração" e a volta ao menu.
- **Save:** separado do jogo completo.
- **Pendência:** fluidez em 1080p na RTX 3050: corredor ~42 quadros por segundo, entidades ~52, ritual ~30.

## TVs sem apoio na sala do ritual (24/12/2026)

Nas duas fileiras de trás, 105 pilhas de TVs começavam a quase 2 m do chão, sem nada embaixo, e dava para ver andando pela sala. Agora toda pilha vem desde o chão (1.165 TVs no total) e a fileira de fora também tem colisão. O ritual não mudou. A montagem da cena passou a avisar se alguma TV ficar no ar.

## Fechado por ora (25/12/2026)

O usuário encerrou o trabalho no Prólogo: não mexer mais nele até ele pedir. O foco volta ao jogo completo; a demo fica guardada como está.

O que ficou em aberto, para quando o ato for retomado:

- **Vozes das entidades:** faltam 5 gravações já aprovadas (dois gemidos, dois choros e um cochicho). A cena funciona sem elas.
- **Sons das máquinas da sala do ritual:** 5 sons propostos, sem aprovação.
- **Fluidez do ritual:** ~30 quadros por segundo em 1080p na RTX 3050.
- **Visual:** rosto da Clear, cabine do elevador e cena da captura (fundo vermelho liso) estão abaixo do resto.

## O Casulo (25/12/2026)

**Decisão do usuário:** o que os cabos da sala do ritual alimentam é **O Casulo**, o receptáculo do Deus da ordem. A criatura que persegue a Clear no pesadelo é **uma das manifestações desse Deus**. Energizado, o Casulo pulsa um vermelho claro. (Substitui a decisão de 24/12 de não ter artefato.)

**Não há corpo dentro do Casulo.** O que chega até ele é a **consciência das vítimas**, transportada pelos cabos. A primeira versão tinha uma pessoa, um braço para fora e a sombra da criatura lá dentro; o usuário mandou tirar tudo: só o casulo, em vermelho.

**O que é:** uma crisálida de 3,1 m feita de cerca de 1 km de fita magnética, suspensa no meio da antena, em cima do Receptor. Nele entram 24 cabos por plugues de porcelana e latão; 5 cabos de aço o seguram e 12 fitas saem dos rolos dos transmissores.

**O caminho da consciência:** a luz que corre nos cabos vai da vítima, no símbolo, para as TVs, das TVs para a antena e da antena para dentro do Casulo.

**Comportamento:**
- **Sala, antes do ritual:** respira, balança as pontas de fita e pulsa enquanto as TVs estão ligadas. A luz do pulso desce por dentro dele e tinge os cabos, o teto e o chão.
- **Quando a Clear pisa no símbolo:** as TVs morrem e o Casulo bate sozinho duas vezes no escuro, antes de a lâmpada da última porta acender.
- **No ritual:** as batidas aceleram junto com o pulso das TVs.

**Planos novos no ritual:** a Clear vista do alto, ao lado do Casulo; a energia subindo e ele acendendo; ele pulsando em cima dela; ele de frente, no auge; e, pelos olhos da Clear, ela deitada embaixo dele.

**Desempenho do ritual em 1080p:** média de 50 fps; os planos mais pesados ficam perto de 31 a 33.

**Vídeo:** `Prologo_Casulo_v2_HQ.mp4` (Área de Trabalho). O `Prologo_Casulo_HQ.mp4` é a versão antiga, com corpo, recusada.

**Sons próprios (ElevenLabs, 25/12, aprovados pelo usuário):**
- **Pulso:** um golpe elétrico grave junto com cada clarão, e uma segunda batida mais baixa logo depois. Quando as TVs morrem, só ele fica no silêncio.
- **Fita esticando:** de tempos em tempos na sala, e nos planos do ritual com a câmera perto do Casulo.
- **Energia:** sobe pelos cabos quando as TVs religam e chega ao topo com a segunda batida.
- **Consciências:** um sopro sem palavras que vira estática; sai das TVs, sobe até a antena e entra no Casulo.

Arquivos `SoundEffects/Nightmare_Cocoon*.wav`. Vídeo: `Prologo_CasuloSom_HQ.mp4`. O pulso, a fita e as consciências têm duas versões cada, que se alternam.


Técnico: `Blender/build_ritual_cocoon.py`, `RitualCocoon.shader`, `NightmareCocoon.cs`, `NightmareWakeSetup.Cocoon.cs`; o ritual marca as batidas em `NightmareRitual.cs`. Preparos: `cocoonstills`, `ritualend`, `ritualfps`.

## O arremesso, refeito (25/12/2026)

Pedido: mais profissionalismo na animação da criatura jogando a Clear no ritual, mais cinema, movimento mais natural e câmera melhor.

**A cena, plano a plano (cerca de 10 s):**
1. **Pelos olhos dela:** a criatura se segura no batente com uma garra, ergue a outra mão e fecha os dedos até sobrar o indicador. A lente fecha nela aos poucos.
2. **Os pés:** os tênis da Clear saem do chão em primeiro plano, com a criatura ao fundo.
3. **Por cima do ombro dele:** ela pequena, presa no ar, com o Casulo atrás.
4. **O dedo:** mão e boca de perto; ele a chama com o indicador.
5. **O golpe:** ele recua, arma o corpo inteiro e chicoteia. O quadril vira primeiro, depois o tronco, o ombro e a mão. A câmera faz um arco para os dois não se cobrirem.
6. **O voo:** a câmera corre ao lado dela, com um instante de câmera lenta.
7. **A queda:** ela bate enrolada, as pernas passam por cima, desliza até perto da lente e para. Ele fica ao fundo, só silhueta, e some quando a luz falha.
8. **Do alto:** uma força invisível puxa os braços e as pernas dela para as pontas do símbolo, e a câmera sobe até o Casulo.

**Corpo da Clear:** o golpe a dobra no meio e o que é leve chega atrasado (cabeça, braços e pernas têm peso próprio). O voo segue a gravidade e o deslize perde velocidade por atrito.

**Criatura:** ganhou mandíbula e cabelo que se mexem, e respira pesado depois do golpe.

**Som:** o arrasto do corpo no chão usa um som já pago. Música, golpe e grito foram baixados para não estourar juntos.

**Desempenho em 1080p:** média de 50 fps, igual a antes; os planos novos ficam entre 33 e 84.

**Vídeo:** `Prologo_Arremesso_HQ.mp4` (Área de Trabalho), com o trecho antigo no fim para comparar.

Técnico: `Blender/ritual_throw.py` (coreografia, chamado por `build_ritual_actors.py`), tempos e câmeras em `NightmareRitual.cs`. Preparo: `ritualthrow`.

### Segunda rodada: mais hostil, mãos e dedos (25/12/2026)

Avaliação do usuário: "Ainda não está perfeito. A criatura precisa ser mais hostil no arremesso. E os movimentos precisamos ser mais naturais, principalmente nos mãos e nos dedos".

**Criatura mais hostil:**
- Entra na sala pisando forte, com o braço esticado e as garras em gancho apontadas para a Clear.
- Aperta o ar em cinco golpes de garra; a cada um a Clear se contorce e engasga.
- No close, fecha a mão dedo por dedo até sobrar o indicador, com a boca aberta. Os fios de energia saem da ponta da garra e sobem, sem cobrir o rosto.
- Arma o golpe com as duas garras e joga o corpo inteiro na diagonal.
- Não descansa depois: avança mais três passos com ela no chão e ruge, iluminada de vermelho por baixo, até sumir.

**Mãos e dedos (os dois personagens):**
- As juntas dos dedos da Clear foram para os nós de verdade; antes a dobra ficava na base errada e a mão virava uma prancha.
- Cada pedaço de pele passou a seguir o dedo certo.
- Cada dedo tem o próprio tempo, atrasa quando a mão acelera, passa um pouco do ponto e volta. O pulso também tem atraso e limite.
- A Clear agarra o pescoço, perde a pegada e segura de novo; no voo os dedos abrem; no chão a mão assenta aberta e o último dedo treme.
- Buracos da malha original nas mãos foram fechados (7 faces na criatura, 2 na Clear).

**Som:** rugido e aperto de garganta reaproveitam dois sons já pagos da própria criatura (`NightmareThrowRoar`, `NightmareChokeSqueeze`). Nenhum crédito gasto.

**Vídeo:** `Prologo_Arremesso_v2_HQ.mp4` (Área de Trabalho). Avaliado em 25/12: ver a terceira rodada.

### Terceira rodada: rugido inteiro, criatura de pé e ossos (25/12/2026)

Avaliação do usuário:
1. "Existe um corte rápido sobre a criatura quando a clear cai no símbolo, fazendo com que o áudio do rosnado seja interrompido abruptamente, junto com a aparição da criatura. Mantenha o áudio completo e mantenha a criatura em pé."
2. "Existe alguns sons de estralo da criatura, utilize o som de ossos no lugar do som atual. Pois o som atual parece ser o mesmo som de ligar o isqueiro do ato 7."

**O que mudou:**
- **Rugidos:** os dois tocam até o fim. Antes o primeiro era cortado pela batida do corpo, e o segundo 0,75 s depois de começar, quando a criatura era apagada.
- **Criatura:** não some mais. O plano da queda dura 2,5 s a mais: ela dá quatro passos, ruge, fecha a boca e fica de pé, torta, olhando a Clear. Continua na sala até o fim do ritual e aparece ao fundo quando a câmera sobe para o Casulo e quando a Clear vira a cabeça. A respiração dela volta depois do rugido.
- **Luz:** o halo azul sobe com o avanço dela e fica atrás do peito e da cabeça; o vermelho pega só a cara e o peito.
- **Estalos:** cada aperto da garra, o preparo do golpe, a mão na porta e a Clear sendo esticada usam ossos (`Nightmare_CreatureBones_01` a `04` e `Run`), recortados de `Nightmare_ShadeBones`, som já pago. Nenhum crédito gasto.
- **Consertado de passagem:** a onda do golpe voltou a correr pelas TVs (tinha se perdido na segunda rodada).

Todo o ritual depois da queda anda 2,5 s mais tarde; a duração de cada parte não mudou.

**Vídeo:** `Prologo_Arremesso_v3_HQ.mp4` (Área de Trabalho). **Aguardando avaliação.**

### A mão na porta (25/12/2026)

Pedido do usuário: "Quando ele coloca a mão na porta pra se apoiar, ele poderia pegar na porta e ao fazer, emitir um impacto forte. Mas os dedos devem se entrelaçar na moldura da porta, junto com o estrondo e impacto visual."

**O que mudou no primeiro plano do ritual:**
- **Pegada:** a criatura puxa a garra do peito, abre os dedos e agarra a moldura 1,34 s depois de a porta abrir. Os quatro dedos dão a volta na madeira e o polegar fecha por baixo. A mão fica presa no lugar enquanto o corpo cai para a frente, e ela aperta mais duas vezes.
- **Estrago:** no quadro da pancada a madeira racha no sentido do veio, as garras afundam, o reboco solta em placas e mostra o tijolo. As rachaduras correm pela parede em três quadros e aumentam quando ela aponta o dedo. O estrago continua lá nos planos seguintes.
- **Impacto:** lascas, cacos de reboco, nuvem de poeira, tranco da câmera, a folha da porta treme e a luz das TVs estoura, apaga e volta engasgando.
- **Câmera:** a Clear recua com o estrondo, olha para a mão e volta para a cara dele.
- **Som:** estrondo novo (`Nightmare_DoorGrab`), mistura de três sons já pagos do projeto, mais ossos e rangido da madeira. Nenhum crédito gasto.

**Arquivos:** `Blender/build_door_grab.py`, `Models/Nightmare/Wake/DoorGrab.fbx`, `NightmareRitual.Door.cs`, `NightmareWakeSetup.Door.cs`.

**Vídeo:** `Prologo_MaoNaPorta_HQ.mp4` (Área de Trabalho). **Aguardando avaliação.**

### O olho no crânio e a força da telecinese (25/12/2026)

Pedido do usuário: "1. Quando a criatura aparecer, na testa da criatura deve abrir um olho no meio do crânio e ele deve olhar pra clear. 2. Utilize mais efeitos especiais quando ele usa a telecinese."

**O olho:**
- **Abertura:** depois de agarrar a porta, a testa lisa incha, uma fenda se descola aos trancos e o olho arregala. O globo aparece virado para dentro, desce, procura para um lado e para o outro e trava na Clear; a cabeça da criatura vira atrás dele. O relógio da cena quase para por 1,6 s para dar tempo de ver.
- **Aparência:** esclera com veias, íris laranja em profundidade, a estática da ordem no fundo da pupila e a luz do corredor refletida na córnea. A pálpebra é a própria pele da criatura.
- **Depois:** fica aberto até o fim do ritual, acompanha a Clear, a pupila fecha a cada aperto da garra e a íris acende quando ele usa a força.

**A telecinese:**
- Limalha de ferro se alinha em volta da Clear como num campo magnético e é varrida no golpe.
- Descargas de estática saltam das TVs, com clarão e estalo.
- 210 pedaços de entulho sobem e giram em torno dela; a cada aperto tudo é puxado para dentro.
- No golpe, 18 TVs estouram em sequência, um anel de poeira corre pelo chão e a imagem rasga.

**Som:** nenhum crédito gasto; o olho e as descargas usam sons já pagos do projeto, provisórios.

**Desempenho:** 46 fps de média no ritual (era 45).

**Arquivos:** `Blender/stalker_eye.py`, `StalkerEye.cs`, `NightmareRitual.Psi.cs`, `NightmareWakeSetup.Psi.cs`, `RitualEye.shader`, `PsiFiling.shader`, `PsiArc.shader`, `PsiKeep.hlsl`.

**Vídeo:** `Prologo_OlhoETelecinese_HQ.mp4` (Área de Trabalho). **Aguardando avaliação.**

**Avaliação do usuário (25/12/2026):** "Ficou bom, a única coisa que poderíamos mudar é esse som dela se sufocando quando ela é suspensa no ar. Não é um som contínuo... e deveria ser."

**O que mudou:** o jogo tocava o mesmo suspiro curto três vezes, com silêncio no meio. Agora é uma tomada única de 5,3 s (`Nightmare_ClearStrangle.wav`), do instante em que ela sai do chão até o golpe, quando vira o grito. Os engasgos caem nos apertos da garra e o ar raspa na garganta o tempo todo. Montada com sons já pagos da voz dela; nenhum crédito gasto.

**Vídeo:** `Prologo_SufocoContinuo_HQ.mp4` (Área de Trabalho). **Aguardando avaliação.**

**Sons próprios do olho e da estática (25/12/2026):** seis sons novos do ElevenLabs, aprovados pelo usuário (26 créditos), no lugar dos provisórios: `Nightmare_EyeOpen` (a pele se descolando), `Nightmare_EyeLock` (o olho trava nela com o baque magnético de uma TV de tubo desmagnetizando) e `Nightmare_StaticZap_01` a `_04` (descargas das TVs). **Vídeo:** `Prologo_SonsDoOlho_HQ.mp4` (Área de Trabalho). **Aguardando avaliação.**

**Avaliação do usuário (25/12/2026):** "O som de sufocamento deve ser um áudio único de sofrimento. Não vários em paralelos ou um som único repetido várias vezes."

**O que mudou:** a versão emendada saiu. `Nightmare_ClearStrangle.wav` agora é uma tomada só do ElevenLabs (40 créditos, duas tentativas; a primeira tinha silêncios e foi descartada): um gemido de agonia contínuo, que perde o ar no fim e vira o grito no golpe. O suspiro dela quando o olho trava foi retirado, e a respiração da criatura recua enquanto ela sufoca. **Vídeo:** `Prologo_SofrimentoUnico_HQ.mp4` (Área de Trabalho). **Aprovado em 25/12/2026.**
