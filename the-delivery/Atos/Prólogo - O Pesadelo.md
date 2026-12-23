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
- **A fazer:** a beira do abismo (laje e ferragem simples, muito escura) e as portas.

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
