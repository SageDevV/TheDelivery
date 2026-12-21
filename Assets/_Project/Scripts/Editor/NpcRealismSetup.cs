using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// 2026-12-20: passe de realismo dos NPCs (ver Obsidian "Ambiente/Realismo dos NPCs"). Idempotente.
    /// Fase 0 — NPCs Meshy antigos: liga os mapas da Meshy que estavam na pasta sem uso (normal; metal + rugosidade
    /// empacotados em _MetallicSmoothness), desliga emissão (Shadow brilhava com a própria cor), textura a 4096 em BC7
    /// para quem tem close de diálogo, streaming de mip em todas as texturas de NPC.
    /// Fase 1 — se existirem na pasta do NPC (gerados no Blender por Blender/npc_realism.py): _BaseColorReal (cor com
    /// sujeira nas dobras), _MSReal (metal + brilho por região: pele, oleosidade, olhos, lábios, cabelo, tecido),
    /// _Occlusion (AO assado) e _DetailMask (pele) + detalhe de poros compartilhado em Textures/NpcDetail.
    /// Marcador Temp/NpcRealismSetup.pending → Temp/NpcRealismSetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class NpcRealismSetup
    {
        private const string Marker = "Temp/NpcRealismSetup.pending";
        private const string Out = "Temp/NpcRealismSetup.txt";
        private const string Tex = "Assets/_Project/Textures/";
        private const string Mats = "Assets/_Project/Materials/";
        private const string DetailDir = Tex + "NpcDetail/";

        // Meshy antigos: (nome do material/pasta, tem close de diálogo)
        private static readonly (string name, bool close)[] OldMeshy =
        {
            ("OldLadyAttendant", true), ("OldManDrinkingCoffee", true), ("StudentPlaying", true), ("Marina", true),
            ("Janitor", true), ("Antagonist", true), ("Neighbor", true), ("Andre", false), ("Shadow", false),
        };

        // Demais NPCs: só streaming de mip (o resto já tem base + normal).
        private static readonly string[] OtherMats =
        {
            Mats + "Leaning.mat", Mats + "Stalker.mat",
            "Assets/_Project/Models/Morador/Morador_Mat.mat", "Assets/_Project/Models/FightThug/FightThug_Mat.mat",
            "Assets/_Project/Models/FightVictim/FightVictim_Mat.mat",
            "Assets/_Project/Models/Act7/LeninCharred/LeninCharred.mat", "Assets/_Project/Models/Act7/PrecinctCop/PrecinctCop.mat",
            "Assets/_Project/Models/Act7/PrecinctCop2/PrecinctCop2.mat",
        };

        static NpcRealismSetup() { EditorApplication.update += Poll; }

        private static StringBuilder log;

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            log = new StringBuilder();
            try
            {
                foreach (var (name, close) in OldMeshy) Old(name, close);
                var others = OtherMats.Concat(Enumerable.Range(1, 11).Select(i => $"Assets/_Project/Models/NPC{i}/NPC{i}_Mat.mat"));
                foreach (var mp in others)
                {
                    var m = AssetDatabase.LoadAssetAtPath<Material>(mp);
                    if (m == null) { log.AppendLine($"(sem material) {mp}"); continue; }
                    int n = 0;
                    foreach (var p in m.GetTexturePropertyNames())
                    {
                        var t = m.GetTexture(p);
                        if (t == null) continue;
                        var ti = AssetImporter.GetAtPath(AssetDatabase.GetAssetPath(t)) as TextureImporter;
                        if (ti == null || ti.streamingMipmaps) continue;
                        ti.streamingMipmaps = true; ti.SaveAndReimport(); n++;
                    }
                    log.AppendLine($"{m.name}: streaming ligado em {n} textura(s)");
                }
                AssetDatabase.SaveAssets();
            }
            catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText(Out, log.ToString());
        }

        private static string Find(string dir, string suffix)
        {
            foreach (var ext in new[] { ".png", ".jpg", ".tga" })
            {
                string p = dir + suffix + ext;
                if (File.Exists(p)) return p;
            }
            return null;
        }

        private static void Old(string name, bool close)
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(Mats + name + ".mat");
            if (m == null) { log.AppendLine($"(sem material) {name}"); return; }
            string dir = Tex + name + "/" + name;
            var notes = new List<string>();
            int big = close ? 4096 : 2048;

            // Cor: a versão da fase 1 (com sujeira nas dobras) vence a original.
            string basePath = Find(dir, "_BaseColorReal") ?? Find(dir, "_BaseColor");
            if (basePath != null)
            {
                Import(basePath, big, false, false);
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(basePath);
                if (m.GetTexture("_BaseMap") != t) { m.SetTexture("_BaseMap", t); m.SetTexture("_MainTex", t); }
                notes.Add($"cor {Path.GetFileName(basePath)} {t.width}px");
            }

            string nrm = Find(dir, "_NormalClean") ?? Find(dir, "_Normal");   // _NormalClean: bordas da UV sem o lixo da Meshy
            if (nrm != null)
            {
                Import(nrm, 2048, true, true);   // 4096 no normal quase não aparece no close e custava ~16 MB por NPC
                m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrm));
                // _BumpScale fica como estava (o entregador tinha 0,68 de propósito)
                m.EnableKeyword("_NORMALMAP");
                notes.Add("normal ligado");
            }

            // Metal + brilho: fase 1 (_MSReal) > empacotado da Meshy (metal R + 1-rugosidade A) > o que já estava.
            string ms = Find(dir, "_MSReal");
            if (ms == null)
            {
                string metal = Find(dir, "_Metallic"), rough = Find(dir, "_Roughness");
                if (rough != null) ms = Pack(metal, rough, dir + "_MetallicSmoothness.png");
            }
            if (ms != null)
            {
                Import(ms, 2048, false, true, alphaFromInput: true);
                m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ms));
                m.SetFloat("_Smoothness", 1f);
                m.SetFloat("_SmoothnessTextureChannel", 0f);
                m.EnableKeyword("_METALLICSPECGLOSSMAP");
                m.DisableKeyword("_SMOOTHNESS_TEXTURE_ALBEDO_CHANNEL_A");
                notes.Add($"metal/brilho {Path.GetFileName(ms)}");
            }

            string occ = Find(dir, "_Occlusion");
            if (occ != null)
            {
                Import(occ, 2048, false, true);
                m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(occ));
                m.SetFloat("_OcclusionStrength", 1f);
                m.EnableKeyword("_OCCLUSIONMAP");
                notes.Add("AO ligado");
            }

            string mask = Find(dir, "_DetailMask");
            string pores = Find(DetailDir, "SkinPores_Normal"), mottle = Find(DetailDir, "SkinMottle_Albedo");
            if (mask != null && pores != null)
            {
                Import(mask, 1024, false, true, alphaFromInput: true);
                Import(pores, 1024, true, true, wrapRepeat: true);
                if (mottle != null) Import(mottle, 1024, false, true, wrapRepeat: true);   // LINEAR: a URP faz 2× o valor amostrado (0,5 = neutro); em sRGB o 0,5 vira 0,21 e a pele escurecia ~55%
                float tiling = 24f, nScale = 0.6f, aScale = 1f;
                string cfg = dir + "_detail.txt";   // "tiling normal albedo"
                if (File.Exists(cfg))
                {
                    var a = File.ReadAllText(cfg).Trim().Split(' ');
                    var f = System.Globalization.CultureInfo.InvariantCulture;
                    tiling = float.Parse(a[0], f); nScale = float.Parse(a[1], f); aScale = a.Length > 2 ? float.Parse(a[2], f) : 1f;
                }
                m.SetTexture("_DetailMask", AssetDatabase.LoadAssetAtPath<Texture2D>(mask));
                m.SetTexture("_DetailNormalMap", AssetDatabase.LoadAssetAtPath<Texture2D>(pores));
                m.SetTexture("_DetailAlbedoMap", mottle != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(mottle) : null);
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(tiling, tiling));
                m.SetFloat("_DetailNormalMapScale", nScale);
                m.SetFloat("_DetailAlbedoMapScale", aScale);
                m.EnableKeyword("_DETAIL_MULX2");
                notes.Add($"detalhe de pele (tiling {tiling}, normal× {nScale}, tom× {aScale})");
            }

            // Emissão: nenhum NPC deve brilhar sozinho (o mapa da Meshy é quase preto; o Shadow usava a própria cor).
            if (m.IsKeywordEnabled("_EMISSION") || m.GetTexture("_EmissionMap") != null)
            {
                m.SetColor("_EmissionColor", Color.black);
                m.SetTexture("_EmissionMap", null);
                m.DisableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.EmissiveIsBlack;
                notes.Add("emissão desligada");
            }
            EditorUtility.SetDirty(m);
            log.AppendLine($"{name}{(close ? " (close)" : "")}: {string.Join(" | ", notes)}");
        }

        /// <summary>Metal (R) + 1 − rugosidade (A), reduzido para no máximo 2048. Refaz só se a saída for mais velha.</summary>
        private static string Pack(string metal, string rough, string outPath)
        {
            if (File.Exists(outPath) && File.GetLastWriteTimeUtc(outPath) > File.GetLastWriteTimeUtc(rough)
                && (metal == null || File.GetLastWriteTimeUtc(outPath) > File.GetLastWriteTimeUtc(metal)))
                return outPath;
            var r = Load(rough);
            var mt = metal != null ? Load(metal) : null;
            int size = Mathf.Min(2048, r.width);
            var rp = Resize(r, size); var mp = mt != null ? Resize(mt, size) : null;
            var o = new Color32[size * size];
            for (int i = 0; i < o.Length; i++)
            {
                byte mv = mp != null ? mp[i].r : (byte)0;
                o[i] = new Color32(mv, mv, mv, (byte)(255 - rp[i].r));
            }
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
            tex.SetPixels32(o); tex.Apply();
            File.WriteAllBytes(outPath, tex.EncodeToPNG());
            Object.DestroyImmediate(tex); Object.DestroyImmediate(r); if (mt != null) Object.DestroyImmediate(mt);
            AssetDatabase.ImportAsset(outPath, ImportAssetOptions.ForceUpdate);
            log.AppendLine($"   empacotado {Path.GetFileName(outPath)} {size}px (metal {(metal != null ? Path.GetFileName(metal) : "0")} + rugosidade {Path.GetFileName(rough)})");
            return outPath;
        }

        private static Texture2D Load(string path)
        {
            var t = new Texture2D(2, 2, TextureFormat.RGBA32, false);
            t.LoadImage(File.ReadAllBytes(path), false);
            return t;
        }

        private static Color32[] Resize(Texture2D t, int size)
        {
            var src = t.GetPixels32();
            if (t.width == size) return src;
            int k = t.width / size;
            var o = new Color32[size * size];
            for (int y = 0; y < size; y++)
                for (int x = 0; x < size; x++)
                {
                    int r = 0, g = 0, b = 0, a = 0;
                    for (int j = 0; j < k; j++)
                        for (int i = 0; i < k; i++)
                        {
                            var c = src[(y * k + j) * t.width + x * k + i];
                            r += c.r; g += c.g; b += c.b; a += c.a;
                        }
                    int n = k * k;
                    o[y * size + x] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), (byte)(a / n));
                }
            return o;
        }

        private static void Import(string path, int max, bool normal, bool linear, bool alphaFromInput = false, bool wrapRepeat = false)
        {
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) { AssetDatabase.ImportAsset(path); ti = AssetImporter.GetAtPath(path) as TextureImporter; }
            if (ti == null) return;
            ti.GetSourceTextureWidthAndHeight(out int w, out int h);
            int cap = Mathf.Min(max, Mathf.Max(32, Mathf.NextPowerOfTwo(Mathf.Max(w, h))));
            bool dirty = false;
            var type = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            if (ti.textureType != type) { ti.textureType = type; dirty = true; }
            if (!normal && ti.sRGBTexture == linear) { ti.sRGBTexture = !linear; dirty = true; }
            if (ti.maxTextureSize != cap) { ti.maxTextureSize = cap; dirty = true; }
            if (ti.textureCompression != TextureImporterCompression.CompressedHQ) { ti.textureCompression = TextureImporterCompression.CompressedHQ; dirty = true; }
            if (!ti.mipmapEnabled) { ti.mipmapEnabled = true; dirty = true; }
            if (!ti.streamingMipmaps) { ti.streamingMipmaps = true; dirty = true; }
            if (alphaFromInput && ti.alphaSource != TextureImporterAlphaSource.FromInput) { ti.alphaSource = TextureImporterAlphaSource.FromInput; dirty = true; }
            if (alphaFromInput && ti.alphaIsTransparency) { ti.alphaIsTransparency = false; dirty = true; }
            if (wrapRepeat && ti.wrapMode != TextureWrapMode.Repeat) { ti.wrapMode = TextureWrapMode.Repeat; dirty = true; }
            var pc = ti.GetPlatformTextureSettings("Standalone");
            if (pc.overridden) { pc.overridden = false; ti.SetPlatformTextureSettings(pc); dirty = true; }
            if (dirty) ti.SaveAndReimport();
        }
    }
}
