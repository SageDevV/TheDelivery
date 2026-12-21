---
tags: [ambiente, arte, personagens]
scripts: [NpcArtAudit.cs, NpcRealismSetup.cs, NpcTalkFilm.cs, Blender/npc_realism.py]
---
# Realismo dos NPCs (pele, rosto e roupa)

(2026-12-20) O usuário pediu mais realismo em todos os NPCs: texturas mais definidas com PBR completo, pele com microdetalhe, rosto legível no close dos diálogos, roupas com materiais distintos, tudo sem perder FPS.

## Diagnóstico (`NpcArtAudit`, só leitura)
Marcador `Temp/NpcArtAudit.pending` (vazio = todas as cenas) → `Temp/NpcArtAudit.txt`. Lista cada malha de personagem fora do Player: cenas, instâncias, triângulos, blendshapes, LOD, materiais e mapas (tamanho importado × fonte, compressão, mip, streaming).

São 31 malhas de NPC em 8 cenas, em três gerações:
1. **Meshy antigo (agosto), 9 modelos:** atendente, senhor, estudante, Marina, André e Shadow (Cafeteria), Jef (Recepção), entregador e vizinho (Apartamento).
   - 140 mil a 554 mil triângulos cada (Marina 554 mil, estudante 397 mil, Jef 347 mil, entregador 270 mil), sem LOD.
   - Fonte em 4096, importada a 2048. Brilho fixo de 0,5 no corpo todo (aspecto de plástico).
   - **Os mapas da Meshy (normal, metal, rugosidade) estavam na pasta e nunca foram ligados.** Só Jef e Shadow não têm mapa extra nenhum.
   - Emissão: só o **Shadow** brilhava de verdade (cor branca com a própria textura como emissão). Marina e André tinham cor branca, mas o mapa de emissão é quase preto, então o brilho era desprezível. Entregador, vizinho e Jef tinham a emissão ligada com cor preta.
2. **Meshy novo da rua, 13 modelos** (pedestres, duplas, briga, estranho): ~12 mil triângulos, base + normal 2048, brilho fixo 0,2, sem mapa de rugosidade.
3. **Atos 5–7** (Lenin, Lenin carbonizado, 2 policiais) e o morador do Ato 6: 12 a 23 mil triângulos, base + normal + metal/brilho (o morador sem este). São os melhores.
- Nenhum tinha mapa de oclusão (AO) nem detalhe de pele/tecido.
- Nenhum tem expressões faciais: o rosto é pintado na textura, sem geometria de pálpebra ou boca. Os únicos blendshapes são o punho do morador e as mãos da criatura.
- A criatura do pesadelo: as 3 cópias (andar, agarrão, golpe) usam o mesmo material `Stalker.mat`, só com a cor 2048 e **sem normal map** (não existe no disco). Correção: antes eu tinha dito que só a de andar tinha normal, era erro de leitura da tabela.
- Qualidade: streaming de mip ligado (orçamento 1280 MB), anisotrópico forçado.

## Fase 0 — feita (2026-12-20)
`NpcRealismSetup` (idempotente, marcador `Temp/NpcRealismSetup.pending` → `Temp/NpcRealismSetup.txt`):
- Nos 9 antigos: liga normal e metal/brilho da Meshy (rugosidade convertida em `<Nome>_MetallicSmoothness.png`, 2048), desliga a emissão, cor em 4096 só para quem tem close (atendente, senhor, estudante, Marina, Jef, vizinho; entregador fica em 2048), compressão alta, mip e streaming.
- Streaming ligado nas texturas da rua, do morador, do estranho/Lenin e da criatura.

## Fase 1 — feita nos 9 antigos (2026-12-20)
`Blender/npc_realism.py` (sem crédito, Blender em segundo plano; config por NPC em `Blender/npc_realism/<Nome>.json`):
- `tiles`: gera `Textures/NpcDetail/SkinPores_Normal.png` (poros, repete) e `SkinMottle_Albedo.png` (variação de tom com capilares).
- `inspect <Nome>`: fotos de frente, 3/4 e corpo inteiro para medir olhos e boca (grade sobre a foto; s = (px/1000 − 0,5)·2,6 e u = (0,5 − py/1000)·2,6, em raios de cabeça).
- `make <Nome>`: assa posição/normal/peso dos ossos na UV e o AO, e monta as máscaras (pele por cor e calor, olhos, lábios, zona T, órbitas, cabelo). Saídas:
  - `_MSReal`: brilho por região (pele 0,34–0,42 + zona T oleosa, lábios 0,42–0,58, olhos 0,92 molhados, cabelo 0,34). Sem rugosidade da Meshy: tecido 0,28 e sapato 0,45.
  - `_Occlusion`: AO mais leve na pele e no cabelo, normalizado por região (a superfície aberta fica em 1).
  - `_DetailMask`: onde entram os poros. A repetição sai em `_detail.txt`, calculada pela densidade de textura do rosto para os poros terem o mesmo tamanho real em todos.
  - `_BaseColorReal`: sujeira leve nas dobras e **emendas preenchidas** (o fundo preto do atlas vazava nas costuras: pontinhos escuros nas mechas e no rosto).
  - `_NormalClean`: normal da Meshy sem o lixo das bordas da UV, mais relevo de tecido, costura e cabelo tirado da trama pintada. Jef e Shadow, que não tinham normal, ganharam um gerado da textura.
- Ajustes por NPC: Shadow tem óculos escuros (a "máscara dos olhos" vira as lentes, brilho 0,95). Na Marina, as mechas sobre a bochecha e o cabelo castanho confundiam a pele (`ref_top`, `skin_lum`, `skin_chroma` mais apertados).
- `NpcRealismSetup` usa `_BaseColorReal`, `_MSReal`, `_Occlusion`, `_DetailMask` e `_NormalClean` quando existem; o `_BumpScale` fica como estava (o entregador tinha 0,68).
- **Erro corrigido:** o mapa de tom de pele precisa ser importado em LINEAR. A URP faz 2× o valor amostrado; em sRGB o cinza neutro virava 0,43 e a pele escurecia 20–30% na tela. O vídeo do piloto (`NPC_Realismo_Piloto`) ainda tem esse erro no "depois" da atendente.
- Resultado: mesmo brilho de antes (rostos −0 a −4%), com rugas, olhos e cantos mais definidos, poros de perto e roupa sem brilho de plástico. O Shadow deixou de brilhar sozinho e agora recebe a luz vermelha da rua.

### Evidência
- `NpcPortraitFilm` (prep `npcportrait`, ou `npcportrait-Andre,Shadow` para filtrar por material): close girando ±30° e corpo inteiro de cada NPC antigo da cena, na luz da cena. Quem está desligado entra como cópia sem scripts; um renderer desligado é ligado só no retrato.
- O André fica na rua (210, 0, 87) e anda; filmado tarde, ele já sumiu atrás de um prédio, por isso é gravado sozinho.
- O "antes" foi gravado com os materiais do git (originais). Vídeo `NPC_Realismo_Fase1` (chat, Drive, Desktop `NPC_Realismo_Fase1_HQ.mp4`).

### Medição na Cafeteria (Editor, `NpcTalkFilm.MemAndFps`)
| | Texturas da cena | Texturas dos NPCs | Triângulos dos NPCs |
|---|---|---|---|
| Original | 424 MB | 32 MB (6) | 1.188 mil |
| Piloto (só a atendente) | 527 MB | 254 MB (17) | 1.188 mil |
| Fase 1 nos 9 | 565 MB | 329 MB (27) | 1.188 mil |

- Normal em 4096 custava +90 MB sem diferença visível, por isso ficou em 2048.
- O tempo de quadro no Editor não serve para comparar: rodadas iguais variaram de 5,5 a 7,3 ms ao longo da sessão, com e sem o detalhe de pele (`NpcDetailToggle`, marcador `Temp/NpcDetailToggle.pending` com "off"/"on"). A medida certa é numa build.

## Luz forte no rosto — corrigido (2026-12-20)
Pedido: "existem modelos com uma forte iluminação no rosto... ofusca". Medido com `NpcFaceLightAudit` (prep `npcfacelight`): renderiza o close do diálogo (1,2 m) de cada personagem da cena, lê os pixels do rosto e desliga cada luz próxima, uma a uma, para achar a culpada. Saída em `Temp/NpcFaceLight_<cena>.txt`.

| NPC | Culpada | Rosto antes (média / p95) | Depois |
|---|---|---|---|
| Atendente | `Cafeteria/Light_Inner_02` (×5,6), 67 cm acima da cabeça | 119 / 209 | 87 / 168 |
| Estudante | brilho do fliperama (`ArcadeCabinet_01/TV_Glow`), 70 cm | 112 / 205 | 83 / 153 |
| Vizinho | `BuildingCorridor/Light_03`, 34 cm acima do rosto | 89 / 210 | 63 / 182 (o alto da cabeça continua claro: a lâmpada está em cima dele) |

Os outros (senhor, Marina, André, Shadow, Jef, entregador, policiais, pedestres da rua) ficam entre 40 e 70 de média, sem luz colada.

**Como foi resolvido, sem mexer no cenário:**
- `NpcFaceLightCap` no NPC, com limite por NPC: atendente e vizinho 1,2, estudante 0,7.
- O limite mede o que uma luz pontual ou spot dá no rosto: intensidade × luminância ÷ distância², com o alcance e o cone.
- Passou do limite: o NPC sai da luz original e recebe uma cópia dela, no mesmo lugar e da mesma cor, mais fraca. Usa as camadas de luz da URP, bit 7.
- A cópia acompanha a original a cada quadro (pisca, apaga e muda de cor junto) e é recalculada pela distância. Se ele se afasta da lâmpada, volta ao normal.
- O ambiente, o balcão e o corredor continuam com a mesma luz.
- Aplicado por `NpcFaceLightSetup` (marcador `Temp/NpcFaceLightSetup.pending`; linhas "Material limite" ajustam).
- **Luz de rosto dos diálogos** (`DialogueFaceCamera`): agora só completa o que falta. Rosto já iluminado pela cena recebe de 25 a 50% dela; rosto escuro recebe tudo.
- Gravação do "antes": arquivo `Temp/NpcFaceLightOff.flag` desliga o limite (`NpcFaceLightBypass`).
- Vídeo `NPC_LuzNoRosto` (chat, Drive, Desktop `NPC_LuzNoRosto_HQ.mp4`).

## Próximos passos (aguardando decisão)
- **Fase 2:** reduzir os modelos antigos (140–554 mil triângulos) para 40 a 60 mil, com o normal assado do original, e LOD nos figurantes. É onde está o ganho real de desempenho.
- **Fase 3:** expressões. Depende de decisão, porque o rosto não tem geometria de pálpebra nem de boca.
- Rua, morador e Atos 5–7 só receberam streaming até agora.
- Medir o quadro numa build (Cafeteria).
