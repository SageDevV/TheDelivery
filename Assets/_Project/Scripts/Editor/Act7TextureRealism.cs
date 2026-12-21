using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Ato 7 — passe de realismo das texturas da cena Finale.
    /// Marcador Temp/Act7Texture.pending: "audit" (só relata) ou "fix" (aplica e salva) → Temp/Act7Texture.txt.
    /// Também é chamado no fim de Act7SceneSetup.BuildScene.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7TextureRealism
    {
        private const string Marker = "Temp/Act7Texture.pending";
        private const string ScenePath = "Assets/Scenes/Finale.unity";
        private static double nextPoll;

        static Act7TextureRealism() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Marker)) return;
            string mode = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            var log = new StringBuilder();
            try
            {
                for (int i = 0; i < SceneManager.sceneCount; i++)
                {
                    var open = SceneManager.GetSceneAt(i);
                    if (open.isDirty && open.path != ScenePath) { log.AppendLine("ABORTADO: cena aberta com alterações não salvas: " + open.path); File.WriteAllText("Temp/Act7Texture.txt", log.ToString()); return; }
                }
                var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
                if (mode == "fix")
                {
                    Apply(scene, log);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    AssetDatabase.SaveAssets();
                }
                Audit(scene, log);
            }
            catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            File.WriteAllText("Temp/Act7Texture.txt", log.ToString());
        }

        // ------------------------------------------------------------------ auditoria

        public static void Audit(Scene scene, StringBuilder log)
        {
            var area = new Dictionary<Material, float>();
            var count = new Dictionary<Material, int>();
            var sample = new Dictionary<Material, string>();
            foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)))
            {
                if (r is ParticleSystemRenderer || r is LineRenderer || r is TrailRenderer) continue;
                if (r.GetComponent<TextMeshPro>() != null) continue;
                var e = r.bounds.size; var s = new[] { e.x, e.y, e.z }.OrderByDescending(v => v).ToArray();
                float a = s[0] * s[1];
                foreach (var m in r.sharedMaterials)
                {
                    if (m == null) continue;
                    area[m] = (area.TryGetValue(m, out var v) ? v : 0f) + a / Mathf.Max(1, r.sharedMaterials.Length);
                    count[m] = (count.TryGetValue(m, out var c) ? c : 0) + 1;
                    if (!sample.ContainsKey(m)) sample[m] = Path(r.transform);
                }
            }
            log.AppendLine("== MATERIAIS por área (m²) ==");
            foreach (var kv in area.OrderByDescending(k => k.Value).Take(70))
            {
                var m = kv.Key;
                var tex = m.HasProperty("_BaseMap") ? m.GetTexture("_BaseMap") : null;
                var col = m.HasProperty("_BaseColor") ? m.GetColor("_BaseColor") : Color.white;
                var nrm = m.HasProperty("_BumpMap") ? m.GetTexture("_BumpMap") : null;
                log.AppendLine($"{kv.Value,8:F0}  n={count[m],4}  {m.name} | {m.shader.name} | base={(tex ? tex.name : "-")} nrm={(nrm ? nrm.name : "-")} cor={ColorUtility.ToHtmlStringRGB(col)} | ex {sample[m]}");
            }
            log.AppendLine("== TEXTOS TMP ==");
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TextMeshPro>(true)))
                log.AppendLine($"{Path(t.transform)} : {t.text.Replace("\n", " / ")}");
        }

        private static string Path(Transform t)
        {
            var parts = new List<string>();
            for (int i = 0; t != null && i < 4; i++, t = t.parent) parts.Add(t.name);
            parts.Reverse();
            return string.Join("/", parts);
        }

        // ------------------------------------------------------------------ correções

        private const string R = "Assets/_Project/Materials/Act7/Realism";
        private const string Photo = "Assets/_Project/Materials/Highway/Photo";

        /// <summary>Superfícies que ganham a sujeira macro (detalhe x2) — nome do material → período da mancha (m).</summary>
        private static readonly Dictionary<string, float> MacroPeriod = new Dictionary<string, float>
        {
            { "Pbr_AlleyPavers", 9f }, { "Pbr_WetAsphalt", 12f }, { "Pbr_Sidewalk", 8f }, { "Pbr_ScrapDirt", 14f },
            { "Pbr_BarFloorTile", 6f }, { "Pbr_SlumBrick", 7f }, { "Pbr_SlumOchrePlaster", 7f }, { "Pbr_SlumTaipa", 7f },
            { "Pbr_SlumWhitewash", 7f }, { "Pbr_RawConcrete", 8f }, { "Pbr_PrecinctFacade", 9f }, { "Pbr_PrecinctConcrete", 8f },
            { "Pbr_RoofTile", 6f }, { "Pbr_CorrugatedTin", 6f },
            { "ConcreteOld", 8f }, { "AsphaltWet", 12f }, { "VilaPlasterOchre", 7f }, { "VilaBrick", 7f }, { "HouseGrey", 7f },
            { "Act7Curb", 6f }, { "Act7WallCoping", 6f }, { "Act7AwningSlate", 5f }, { "Act7UrbanGround", 18f },
            // 2026-12-19: estrutura da delegacia sem atlas (Act7PrecinctTiled) — mesma sujeira macro do resto da cena
            { "Act7Precinct_Concrete", 9f }, { "Act7Precinct_Blue", 8f }, { "Act7Precinct_Granite", 6f },
        };

        /// <summary>Período alvo (m) da textura base: corrige pisos com a foto esticada (ex.: terra do ferro-velho).</summary>
        private static readonly Dictionary<string, float> BasePeriod = new Dictionary<string, float>
        {
            { "Pbr_ScrapDirt", 3.2f }, { "Pbr_AlleyPavers", 2.2f }, { "Pbr_WetAsphalt", 4f }, { "Pbr_Sidewalk", 2.4f },
            { "ConcreteOld", 2.4f }, { "AsphaltWet", 4f }, { "Act7UrbanGround", 4f },
            { "Act7Curb", 2.4f }, { "HouseGrey", 2.4f }, { "Act7WallCoping", 2.4f }, { "Act7AwningSlate", 2.4f },
        };

        public static void Apply(Scene scene, StringBuilder log)
        {
            ImportSettings();
            PoliceDoorDecals(scene, log);        // antes da lista: recria os quads dos adesivos
            LeninBurned(scene, log);
            var renderers = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .Where(r => r is MeshRenderer).ToList();
            var swap = new Dictionary<Material, Material>();

            // ---- 1. fachadas BCG: atlas novo (reboco de periferia, escorrido de chuva, umidade) com as mesmas UVs
            foreach (string v in new[] { "A", "B", "C", "D" })
            {
                var src = AssetDatabase.LoadAssetAtPath<Material>($"Assets/BCG/BuildingGen/Generated/BCG_Building_Facade_{v}.mat");
                if (src == null) continue;
                var dst = Clone(src, $"{R}/Act7Facade_{v}.mat");
                dst.SetTexture("_BaseMap", Tex($"{R}/Act7Facade_{v}_base.png"));
                SetNormal(dst, Tex($"{R}/Act7Facade_{v}_normal.png"), 1f);
                dst.SetColor("_BaseColor", Color.white);
                dst.SetFloat("_Smoothness", 0.34f);       // reboco molhado de chuva, sem virar espelho
                swap[src] = dst;
            }

            // ---- 2. materiais de cor chapada ganham foto (cópia própria do Ato 7 quando o original é do Ato 6)
            Material Textured(string name, string tex, string nrm, Color tint, float smooth, float bump)
            {
                var src = renderers.SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.name == name);
                if (src == null) return null;
                var dst = AssetDatabase.GetAssetPath(src).StartsWith("Assets/_Project/Materials/Act7") ? src : Clone(src, $"{R}/Act7R_{name}.mat");
                dst.SetTexture("_BaseMap", Tex(tex));
                SetNormal(dst, Tex(nrm), bump);
                dst.SetColor("_BaseColor", tint);
                dst.SetFloat("_Smoothness", smooth);
                dst.SetFloat("_Metallic", 0f);
                if (dst != src) swap[src] = dst;
                EditorUtility.SetDirty(dst);
                return dst;
            }
            Textured("Act7Curb", $"{Photo}/concrete_base.png", $"{Photo}/concrete_normal.png", new Color(0.60f, 0.60f, 0.57f), 0.36f, 1.1f);
            Textured("HouseGrey", $"{Photo}/plaster_base.png", $"{Photo}/plaster_normal.png", new Color(0.52f, 0.51f, 0.48f), 0.26f, 1.2f);
            Textured("Act7WallCoping", $"{Photo}/concrete_base.png", $"{Photo}/concrete_normal.png", new Color(0.42f, 0.42f, 0.41f), 0.34f, 1.0f);
            Textured("Act7AwningSlate", $"{Photo}/concrete_base.png", $"{Photo}/concrete_normal.png", new Color(0.30f, 0.31f, 0.32f), 0.40f, 0.9f);
            Textured("Act7UrbanGround", $"{Photo}/asphalt_base.png", $"{Photo}/asphalt_normal.png", new Color(0.30f, 0.30f, 0.31f), 0.55f, 1.0f);

            // ---- 3. superfícies compartilhadas com o Ato 6: cópia do Ato 7 para não mexer na Highway
            foreach (string name in new[] { "ConcreteOld", "AsphaltWet", "VilaPlasterOchre", "VilaBrick" })
            {
                var src = renderers.SelectMany(r => r.sharedMaterials).FirstOrDefault(m => m != null && m.name == name);
                if (src != null && !swap.ContainsKey(src)) swap[src] = Clone(src, $"{R}/Act7R_{name}.mat");
            }

            // ---- 4. correções pontuais de cor/textura
            var pal = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Act7/Pbr/Pbr_SlumBrick.mat");
            if (pal != null) pal.SetColor("_BaseColor", new Color(0.58f, 0.49f, 0.45f));     // tijolo menos "vermelho de CG"
            var facade = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Act7/Pbr/Pbr_PrecinctFacade.mat");
            if (facade != null)
            {   // a foto BuildingFacade virava granito manchado: delegacia é reboco pintado (cinza-claro institucional)
                facade.SetTexture("_BaseMap", Tex($"{Photo}/plaster_base.png"));
                SetNormal(facade, Tex($"{Photo}/plaster_normal.png"), 0.8f);
                facade.SetColor("_BaseColor", new Color(0.70f, 0.70f, 0.68f));
                facade.SetFloat("_Metallic", 0f); facade.SetFloat("_Smoothness", 0.30f);
            }
            var precinct = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Models/Act7/Act7Precinct_Mat.mat");
            if (precinct != null)
            {   // o relevo assado é ruído finíssimo: em força 1 vira "granito" chuviscado de longe; concreto pintado é quase liso
                precinct.SetFloat("_BumpScale", 0.18f);
                precinct.SetTexture("_DetailAlbedoMap", Tex($"{R}/Act7MacroGrime.png"));
                precinct.SetTextureScale("_DetailAlbedoMap", new Vector2(2.5f, 2.5f));
                precinct.SetFloat("_DetailAlbedoMapScale", 0.8f);
                precinct.EnableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(precinct);
            }
            var police = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Act7/Pbr/Act7_PoliceInterceptor.mat");
            if (police != null)
            {
                police.SetTexture("_BaseMap", Tex($"{R}/Act7PoliceCivil.png"));
                police.SetFloat("_Smoothness", 0.62f);
                EditorUtility.SetDirty(police);
            }

            // ---- 5. troca nos renderizadores
            int swapped = 0;
            foreach (var r in renderers)
            {
                var mats = r.sharedMaterials; bool ch = false;
                for (int i = 0; i < mats.Length; i++)
                    if (mats[i] != null && swap.TryGetValue(mats[i], out var nm)) { mats[i] = nm; ch = true; }
                if (ch) { r.sharedMaterials = mats; swapped++; }
            }
            log.AppendLine($"Realismo: {swap.Count} materiais trocados em {swapped} renderizadores");

            // ---- 6. cubos primitivos com foto: UV em metros (a foto não estica numa parede de 12 m)
            int remeshed = 0;
            var surfaceNames = new HashSet<string>(MacroPeriod.Keys.Select(k => k).Concat(MacroPeriod.Keys.Select(k => "Act7R_" + k)));
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null || mf.sharedMesh.name != "Cube" || r.transform.childCount > 0) continue;
                if (!r.sharedMaterials.Any(m => m != null && surfaceNames.Contains(m.name))) continue;
                Vector3 s = r.transform.localScale;
                if (s.x <= 0 || s.y <= 0 || s.z <= 0) continue;
                mf.sharedMesh = Act7PbrFactory.GetOrCreateTiledBoxMesh(s, 0.42f);
                r.transform.localScale = Vector3.one;
                foreach (var bc in r.GetComponents<BoxCollider>()) { bc.size = Vector3.Scale(bc.size, s); bc.center = Vector3.Scale(bc.center, s); }
                remeshed++;
            }
            log.AppendLine($"Realismo: {remeshed} cubos refeitos com UV métrica");

            // ---- 7. sujeira macro (detalhe x2) + período da foto base, medidos pela densidade real de UV de cada material
            var macro = Tex($"{R}/Act7MacroGrime.png");
            var macroN = Tex($"{R}/Act7MacroGrime_normal.png");
            var byMat = new Dictionary<Material, List<float>>();
            foreach (var r in renderers)
            {
                var mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                float d = UvPerMeter(mf.sharedMesh, r.transform);
                if (d <= 0) continue;
                foreach (var m in r.sharedMaterials)
                    if (m != null) { if (!byMat.TryGetValue(m, out var l)) byMat[m] = l = new List<float>(); l.Add(d); }
            }
            foreach (var kv in byMat)
            {
                string key = kv.Key.name.StartsWith("Act7R_") ? kv.Key.name.Substring(6) : kv.Key.name;
                if (!MacroPeriod.TryGetValue(key, out float period)) continue;
                var m = kv.Key;
                var l = kv.Value.OrderBy(x => x).ToList();
                float med = l[l.Count / 2];
                Vector2 baseTile = m.GetTextureScale("_BaseMap");
                if (BasePeriod.TryGetValue(key, out float bp))
                {
                    float now = 1f / (med * Mathf.Max(0.0001f, baseTile.x));       // período atual da foto (m)
                    if (now > bp * 1.8f || now < bp / 1.8f)
                    {
                        float t = 1f / (med * bp);
                        m.SetTextureScale("_BaseMap", new Vector2(t, t));
                        log.AppendLine($"  {m.name}: foto {now:F1} m → {bp:F1} m (tiling {t:F2})");
                    }
                }
                float dt = 1f / (med * period);
                m.SetTexture("_DetailAlbedoMap", macro);
                m.SetTextureScale("_DetailAlbedoMap", new Vector2(dt, dt));
                m.SetTextureOffset("_DetailAlbedoMap", new Vector2(Random.value, Random.value));
                m.SetFloat("_DetailAlbedoMapScale", 1f);
                m.SetTexture("_DetailNormalMap", macroN);
                m.SetFloat("_DetailNormalMapScale", 0.35f);
                m.EnableKeyword("_DETAIL_MULX2");
                EditorUtility.SetDirty(m);
                log.AppendLine($"  macro {m.name}: uv/m {l[0]:F3}..{med:F3}..{l[l.Count - 1]:F3}  detalhe {dt:F3}");
            }

            // ---- 8. letreiros TMP: tinta gasta (lascas no alfa + encardido), cor menos pura
            var erosion = Tex($"{R}/Act7PaintErosion.png");
            var wornByFont = new Dictionary<Material, Material>();
            foreach (var t in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TextMeshPro>(true)))
            {
                var baseMat = t.font != null ? t.font.material : t.fontSharedMaterial;
                if (baseMat == null) continue;
                if (!wornByFont.TryGetValue(baseMat, out var worn))
                {
                    worn = Clone(baseMat, $"{R}/Act7TMP_Worn_{Sanitize(baseMat.name)}.mat");
                    worn.SetTexture("_FaceTex", erosion);
                    worn.SetTextureScale("_FaceTex", new Vector2(1.6f, 1.6f));
                    worn.SetFloat("_FaceDilate", 0.05f);
                    wornByFont[baseMat] = worn;
                }
                t.fontSharedMaterial = worn;
                t.horizontalMapping = TextureMappingOptions.Paragraph;
                t.verticalMapping = TextureMappingOptions.Paragraph;
                Color c = t.color;
                t.color = new Color(c.r * 0.86f, c.g * 0.85f, c.b * 0.80f, c.a);
                EditorUtility.SetDirty(t);
            }
            log.AppendLine($"Realismo: {wornByFont.Count} material(is) TMP gasto(s)");

            // ---- 9. modelos assados que entraram com o material padrão "Lit": liga ao <Modelo>_Mat ao lado do FBX
            int relinked = 0;
            foreach (var r in renderers.Where(r => r.sharedMaterials.Any(m => m != null && m.name == "Lit")))
            {
                var mf = r.GetComponent<MeshFilter>();
                string fbx = mf != null && mf.sharedMesh != null ? AssetDatabase.GetAssetPath(mf.sharedMesh) : "";
                Material baked = null;
                if (fbx.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    baked = AssetDatabase.LoadAssetAtPath<Material>(fbx.Substring(0, fbx.Length - 4) + "_Mat.mat");
                if (baked == null && fbx.EndsWith(".fbx", System.StringComparison.OrdinalIgnoreCase))
                    baked = AssetDatabase.LoadAssetAtPath<Material>(fbx.Substring(0, fbx.Length - 4) + ".mat");
                if (baked == null) { log.AppendLine("  PADRAO(Lit) sem atlas: " + Path(r.transform) + " ← " + fbx); continue; }
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) if (mats[i] != null && mats[i].name == "Lit") mats[i] = baked;
                r.sharedMaterials = mats; relinked++;
            }
            log.AppendLine($"Realismo: {relinked} modelos religados ao atlas assado");

            AssetDatabase.SaveAssets();
        }

        /// <summary>
        /// "POLÍCIA CIVIL" nas portas como adesivo próprio: no atlas os dois lados do carro dividem a UV e um deles
        /// sairia espelhado. A posição vem de um raio contra a lataria (MeshCollider temporário), então o adesivo
        /// fica rente à porta em qualquer viatura.
        /// </summary>
        private static void PoliceDoorDecals(Scene scene, StringBuilder log)
        {
            var tex = Tex($"{R}/Act7PoliceDoorText.png");
            if (tex == null) { log.AppendLine("Viaturas: sem Act7PoliceDoorText.png"); return; }
            string mp = $"{R}/Act7PoliceDoorText.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(mp);
            if (mat == null) { mat = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(mat, mp); }
            mat.SetTexture("_BaseMap", tex); mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_AlphaClip", 1f); mat.SetFloat("_Cutoff", 0.45f); mat.EnableKeyword("_ALPHATEST_ON");
            mat.SetFloat("_Smoothness", 0.55f); mat.SetFloat("_Metallic", 0f);
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            EditorUtility.SetDirty(mat);

            int placed = 0;
            // 2026-12-19: também a viatura da Meshy ("ViaturaMeshy", portas brancas) — o corpo é a maior malha que não é adesivo
            foreach (var car in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).Where(t => t.name == "ViaturaInterceptor" || t.name == "ViaturaMeshy").ToList())
            {
                foreach (Transform old in car.Cast<Transform>().Where(c => c.name.StartsWith("AdesivoPoliciaCivil")).ToList())
                    Object.DestroyImmediate(old.gameObject);
                var body = car.GetComponentsInChildren<MeshRenderer>(true)
                    .Where(r => !r.name.StartsWith("AdesivoPoliciaCivil") &&
                                (car.name == "ViaturaMeshy" || r.sharedMaterials.Any(m => m != null && m.name == "Act7_PoliceInterceptor")))
                    .OrderByDescending(r => r.bounds.size.sqrMagnitude).FirstOrDefault();
                if (body == null) continue;
                var mf = body.GetComponent<MeshFilter>();
                var mc = body.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                Physics.SyncTransforms();

                // eixos do carro no mundo: comprimento = maior eixo horizontal do corpo
                Bounds lb = mf.sharedMesh.bounds;
                Vector3 ls = Vector3.Scale(lb.size, body.transform.lossyScale);
                Vector3 lenAxis = Mathf.Abs(ls.x) >= Mathf.Abs(ls.z) ? body.transform.right : body.transform.forward;
                Vector3 sideAxis = Vector3.Cross(Vector3.up, lenAxis).normalized;
                Bounds wb = body.bounds;
                float len = Mathf.Max(Mathf.Abs(ls.x), Mathf.Abs(ls.z)), height = wb.size.y;
                foreach (int side in new[] { 1, -1 })
                {
                    Vector3 target = wb.center + Vector3.up * (wb.min.y + height * 0.44f - wb.center.y);
                    Vector3 origin = target + sideAxis * side * 3f;
                    if (!mc.Raycast(new Ray(origin, -sideAxis * side), out RaycastHit hit, 6f)) continue;
                    var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                    Object.DestroyImmediate(q.GetComponent<Collider>());
                    q.name = "AdesivoPoliciaCivil_" + (side > 0 ? "D" : "E");
                    q.transform.SetParent(car, true);
                    Vector3 n = Vector3.ProjectOnPlane(hit.normal, Vector3.up).normalized;
                    q.transform.position = hit.point + n * 0.022f;
                    q.transform.rotation = Quaternion.LookRotation(-n, Vector3.up);
                    float w = len * 0.31f;
                    q.transform.localScale = Vector3.one;
                    q.transform.localScale = new Vector3(w / q.transform.lossyScale.x, w * 160f / 1024f / q.transform.lossyScale.y, 1f / q.transform.lossyScale.z);
                    var qr = q.GetComponent<MeshRenderer>();
                    qr.sharedMaterial = mat;
                    qr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    placed++;
                }
                Object.DestroyImmediate(mc);
            }
            log.AppendLine($"Viaturas: {placed} adesivos POLÍCIA CIVIL nas portas");
        }

        // ------------------------------------------------------------------ utilidades

        private static float UvPerMeter(Mesh mesh, Transform t)
        {
            Vector2[] uv;
            try { uv = mesh.uv; } catch { return -1; }
            if (uv == null || uv.Length == 0) return -1;
            Vector2 mn = uv[0], mx = uv[0];
            foreach (var p in uv) { mn = Vector2.Min(mn, p); mx = Vector2.Max(mx, p); }
            float uvExt = Mathf.Max(mx.x - mn.x, mx.y - mn.y);
            Vector3 ws = Vector3.Scale(mesh.bounds.size, t.lossyScale);
            float worldExt = Mathf.Max(Mathf.Abs(ws.x), Mathf.Abs(ws.y), Mathf.Abs(ws.z));
            if (uvExt <= 0 || worldExt <= 0.01f) return -1;
            return uvExt / worldExt;
        }

        // ---- Lenin queimado (2026-12-08): no Ato 7 ele sofreu um acidente — queimaduras no rosto, pescoço e mãos.
        // Texturas assadas por Blender/build_lenin_burned.py na MESMA UV do Lenin.fbx; o FBX é compartilhado com os
        // Atos 5/6, então só os renderers sob Act7_LeninStalker trocam de material.
        private const string BurnDir = "Assets/_Project/Textures/LeninBurned";
        private const string BurnMat = "Assets/_Project/Materials/Act7/Lenin_Burned.mat";

        private static void LeninBurned(Scene scene, StringBuilder log)
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { BurnDir }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool changed = false;
                bool normal = p.EndsWith("_Normal.png"), data = p.EndsWith("_MetallicSmoothness.png") || p.EndsWith("_Roughness.png");
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (data && ti.sRGBTexture) { ti.sRGBTexture = false; changed = true; }
                if (ti.maxTextureSize != 4096) { ti.maxTextureSize = 4096; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
            var src = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Leaning.mat");
            if (src == null) { log.AppendLine("Lenin queimado: Leaning.mat não encontrado"); return; }
            var mat = Clone(src, BurnMat);
            mat.SetTexture("_BaseMap", Tex($"{BurnDir}/Lenin_Burned_BaseColor.png"));
            if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", Tex($"{BurnDir}/Lenin_Burned_BaseColor.png"));
            SetNormal(mat, Tex($"{BurnDir}/Lenin_Burned_Normal.png"), 1.0f);
            mat.SetTexture("_MetallicGlossMap", Tex($"{BurnDir}/Lenin_Burned_MetallicSmoothness.png"));
            mat.EnableKeyword("_METALLICSPECGLOSSMAP");
            mat.SetFloat("_Smoothness", 0.85f);
            EditorUtility.SetDirty(mat);

            int n = 0;
            foreach (var root in scene.GetRootGameObjects())
                foreach (var t in root.GetComponentsInChildren<Transform>(true))
                {
                    if (t.name != "Act7_LeninStalker") continue;
                    foreach (var r in t.GetComponentsInChildren<Renderer>(true))
                    {
                        var mats = r.sharedMaterials;
                        bool hit = false;
                        for (int i = 0; i < mats.Length; i++)
                            if (mats[i] == src) { mats[i] = mat; hit = true; }
                        if (hit) { r.sharedMaterials = mats; EditorUtility.SetDirty(r); n++; }
                    }
                }
            log.AppendLine($"Lenin queimado: {n} renderer(s) com {System.IO.Path.GetFileName(BurnMat)}");
        }

        private static Material Clone(Material src, string path)
        {
            var dst = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (dst == null) { dst = new Material(src); AssetDatabase.CreateAsset(dst, path); }
            else { dst.shader = src.shader; dst.CopyPropertiesFromMaterial(src); }
            dst.name = System.IO.Path.GetFileNameWithoutExtension(path);
            EditorUtility.SetDirty(dst);
            return dst;
        }

        private static Texture2D Tex(string path) => AssetDatabase.LoadAssetAtPath<Texture2D>(path);

        private static void SetNormal(Material m, Texture2D n, float scale)
        {
            if (n == null) return;
            m.SetTexture("_BumpMap", n); m.SetFloat("_BumpScale", scale); m.EnableKeyword("_NORMALMAP");
        }

        private static string Sanitize(string s) => new string(s.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_').ToArray());

        private static void ImportSettings()
        {
            AssetDatabase.Refresh();
            foreach (string guid in AssetDatabase.FindAssets("t:Texture2D", new[] { R }))
            {
                string p = AssetDatabase.GUIDToAssetPath(guid);
                if (!(AssetImporter.GetAtPath(p) is TextureImporter ti)) continue;
                bool normal = p.EndsWith("_normal.png");
                bool changed = false;
                if (normal && ti.textureType != TextureImporterType.NormalMap) { ti.textureType = TextureImporterType.NormalMap; changed = true; }
                if (ti.anisoLevel != 8) { ti.anisoLevel = 8; changed = true; }
                if (ti.maxTextureSize != 2048) { ti.maxTextureSize = 2048; changed = true; }
                if ((p.EndsWith("PaintErosion.png") || p.Contains("DoorText")) && !ti.alphaIsTransparency) { ti.alphaIsTransparency = true; changed = true; }
                if (ti.wrapMode != TextureWrapMode.Repeat && !p.Contains("Facade") && !p.Contains("Police")) { ti.wrapMode = TextureWrapMode.Repeat; changed = true; }
                if (changed) ti.SaveAndReimport();
            }
        }
    }
}
