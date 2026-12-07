using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Act6;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Construtor de alta definição do saco de estopa estilo Dr. Salvador (RE4 Remake)
    /// EXCLUSIVO para o Lenin do Beat Vila (Ato 6 — Highway.unity).
    ///  - Mede a malha real da cabeça do Lenin (SkinnedMeshRenderer.BakeMesh) no espaço do osso Head
    ///    para drapejar o tecido com proporção anatômica real (sem "cabeção de balão" nem abajur na gola);
    ///  - Corta 2 furos REAIS na malha de estopa com borda dobrada 3D de espessura de tecido, fios desfiados
    ///    e forro interno escuro recuado 1,8 cm (paralaxe real nas órbitas sem vazar o rosto);
    ///  - Gera mapas PBR 1024×1024 de trama real de juta/aniagem cruzada (Albedo, Normal tangente, Mask de umidade
    ///    da chuva e AO de pregas/costuras) + corda trançada de 3 pernas helicoidais com nó e pontas desfiadas.
    /// Marcador rápido: Temp/RebuildSack.pending reconstrói só o saco na Highway.unity (~3 s).
    /// </summary>
    [InitializeOnLoad]
    public static class DrSalvadorSackBuilder
    {
        private const string ScenePath = "Assets/Scenes/Highway.unity";
        private const string MeshDir = "Assets/_Project/Models/Highway/Meshes";
        private const string MatDir = "Assets/_Project/Materials/Highway";
        private static double nextPoll;

        static DrSalvadorSackBuilder() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 0.8;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists("Temp/RebuildSack.pending"))
                return;
            string arg = File.ReadAllText("Temp/RebuildSack.pending").Trim();
            File.Delete("Temp/RebuildSack.pending");
            bool forceTex = arg.Contains("tex");
            var log = new StringBuilder();
            var scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = false;
            if (!(scene.IsValid() && scene.isLoaded))
            {
                scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
                opened = true;
            }
            try
            {
                var lenin = scene.GetRootGameObjects()
                    .SelectMany(g => g.GetComponentsInChildren<Transform>(true))
                    .FirstOrDefault(t => t.name == "Lenin" && t.parent != null && t.parent.name == "Vila_SaoBento");
                if (lenin == null)
                {
                    log.AppendLine("ERRO: Vila_SaoBento/Lenin não encontrado em Highway.unity");
                }
                else
                {
                    Attach(lenin.gameObject, log, forceTex);
                    EditorSceneManager.MarkSceneDirty(scene);
                    EditorSceneManager.SaveScene(scene);
                    log.AppendLine("Highway.unity salva com saco Dr. Salvador atualizado.");
                }
            }
            catch (Exception ex)
            {
                log.AppendLine("EXCECAO: " + ex);
            }
            finally
            {
                if (opened) EditorSceneManager.CloseScene(scene, true);
                File.WriteAllText("Temp/RebuildSack.txt", log.ToString());
            }
        };

        // ------------------------------------------------------------------ entrada pública
        public static void Attach(GameObject leninGo, StringBuilder log, bool forceRegenTextures = false)
        {
            if (leninGo == null) return;
            Directory.CreateDirectory(MeshDir);
            Directory.CreateDirectory(MatDir);

            // Remove instância anterior para reconstrução limpa
            var oldRoot = leninGo.transform.Find("LeninBurlapSack");
            if (oldRoot != null) UnityEngine.Object.DestroyImmediate(oldRoot.gameObject);
            var oldComp = leninGo.GetComponent<Act6LeninHeadSack>();
            if (oldComp != null) UnityEngine.Object.DestroyImmediate(oldComp);

            var anim = leninGo.GetComponentInChildren<Animator>(true);
            // Garante pose neutra canônica (bind/T-pose) antes de medir o crânio e calcular boneToSackRot!
            if (anim != null) { anim.Rebind(); anim.Update(0f); }
            Transform headBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            Transform neckBone = anim != null && anim.isHuman ? anim.GetBoneTransform(HumanBodyBones.Neck) : null;
            Quaternion boneToSackRot = headBone != null
                ? Quaternion.Inverse(headBone.rotation) * leninGo.transform.rotation
                : Quaternion.identity;
            Quaternion sackWorldRot0 = headBone != null ? headBone.rotation * boneToSackRot : leninGo.transform.rotation;
            Vector3 headOrigin0 = headBone != null ? headBone.position : leninGo.transform.TransformPoint(new Vector3(0f, 1.54f, 0f));
            Vector3 neckLocal0 = neckBone != null ? Quaternion.Inverse(sackWorldRot0) * (neckBone.position - headOrigin0) : new Vector3(0f, -0.055f, 0f);

            // 1. Mede o crânio real do Lenin no espaço canônico do osso Head (+X dir, +Y cima, +Z frente)
            const int U = 72, V = 56;
            float[,] skullR = MeasureLeninSkullEnvelope(leninGo, headOrigin0, sackWorldRot0, neckLocal0, U, V, out var stats, log);

            // 2. Constrói materiais PBR 1024×1024 de juta trançada + corda de sisal + forro interno negro
            var burlapMat = BuildPhotorealBurlapMaterial(forceRegenTextures);
            var ropeMat = BuildPhotorealRopeMaterial(forceRegenTextures);
            var innerVoidMat = BuildInnerShadowMaterial();

            // 3. Constrói malhas de alta definição: capuz com furos cortados + borda 3D + fios desfiados + forro + corda 3 pernas
            BuildDrSalvadorMeshes(skullR, stats, U, V, out Mesh hoodMesh, out Mesh linerMesh, out Mesh frayedMesh, out Mesh ropeMesh);

            var sackRoot = new GameObject("LeninBurlapSack").transform;
            sackRoot.SetParent(leninGo.transform, false);
            sackRoot.gameObject.layer = leninGo.layer;

            void AddPart(string name, Mesh mesh, Material mat, UnityEngine.Rendering.ShadowCastingMode shadows)
            {
                var o = new GameObject(name);
                o.transform.SetParent(sackRoot, false);
                o.layer = leninGo.layer;
                o.AddComponent<MeshFilter>().sharedMesh = mesh;
                var mr = o.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat;
                mr.shadowCastingMode = shadows;
            }

            AddPart("SacoEstopa", hoodMesh, burlapMat, UnityEngine.Rendering.ShadowCastingMode.On);
            AddPart("ForroInterno", linerMesh, innerVoidMat, UnityEngine.Rendering.ShadowCastingMode.Off);
            AddPart("FiosDesfiados", frayedMesh, burlapMat, UnityEngine.Rendering.ShadowCastingMode.Off);
            AddPart("CordaTrancada", ropeMesh, ropeMat, UnityEngine.Rendering.ShadowCastingMode.On);

            Vector3 headOff = Vector3.zero;
            sackRoot.SetPositionAndRotation(headOrigin0 + sackWorldRot0 * headOff, sackWorldRot0);

            var comp = leninGo.AddComponent<Act6LeninHeadSack>();
            var so = new SerializedObject(comp);
            so.FindProperty("animator").objectReferenceValue = anim;
            so.FindProperty("sackRoot").objectReferenceValue = sackRoot;
            so.FindProperty("boneToSackRot").quaternionValue = boneToSackRot;
            so.FindProperty("headLocalOffset").vector3Value = headOff;
            so.ApplyModifiedPropertiesWithoutUndo();
            log?.AppendLine($"DrSalvadorSack: acoplado em {(headBone != null ? headBone.name : "fallback")} | centro=({stats.centerX:0.000},{stats.centerZ:0.000}) crânio Y=[{stats.minY:0.000}..{stats.maxY:0.000}] W={stats.halfW * 2f:0.000} D={stats.halfD * 2f:0.000} neckY={stats.neckY:0.000} | tris hood={hoodMesh.triangles.Length / 3}, rope={ropeMesh.triangles.Length / 3}");
        }

        private struct SkullStats
        {
            public float minY, maxY, eyeY, halfW, halfD, neckY;
            public float centerX, centerZ, neckX, neckZ;
        }

        /// <summary>Amostra os vértices reais do SkinnedMeshRenderer da cabeça do Lenin em T-pose para moldar o saco
        /// concêntrico ao centro real do crânio (nunca deslocado para trás nem deixando vazar nuca/queixo).</summary>
        private static float[,] MeasureLeninSkullEnvelope(GameObject leninGo, Vector3 headOrigin, Quaternion sackRot, Vector3 neckLocal, int U, int V, out SkullStats stats, StringBuilder log)
        {
            Quaternion invRot = Quaternion.Inverse(sackRot);
            var pts = new List<Vector3>();
            foreach (var smr in leninGo.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                if (smr.sharedMesh == null) continue;
                var baked = new Mesh();
                smr.BakeMesh(baked, true);
                var vs = baked.vertices;
                for (int i = 0; i < vs.Length; i++)
                {
                    Vector3 wp = smr.transform.TransformPoint(vs[i]);
                    Vector3 lp = invRot * (wp - headOrigin);
                    // Filtra estritamente a região da cabeça/mandíbula (exclui a gola alta aberta do casaco nas costas/laterais!)
                    if (lp.y < -0.055f || lp.y > 0.34f) continue;
                    if (Mathf.Abs(lp.x) > 0.155f || lp.z < -0.17f || lp.z > 0.22f) continue;
                    if (lp.y < -0.020f && lp.z < 0.035f) continue;
                    if (lp.y < 0.025f && (Mathf.Abs(lp.x) > 0.095f || lp.z < -0.085f)) continue;
                    pts.Add(lp);
                }
                UnityEngine.Object.DestroyImmediate(baked);
            }

            stats = new SkullStats { minY = -0.085f, maxY = 0.215f, eyeY = 0.095f, halfW = 0.092f, halfD = 0.112f, neckY = -0.036f, centerX = 0f, centerZ = 0.015f, neckX = neckLocal.x, neckZ = neckLocal.z };
            if (pts.Count > 40)
            {
                float minX = float.MaxValue, maxX = float.MinValue;
                float minZ = float.MaxValue, maxZ = float.MinValue;
                float maxY = float.MinValue;
                foreach (var p in pts)
                {
                    if (p.y > maxY) maxY = p.y;
                    if (p.y > 0.01f && p.y < 0.22f)
                    {
                        if (p.x < minX) minX = p.x;
                        if (p.x > maxX) maxX = p.x;
                        if (p.z < minZ) minZ = p.z;
                        if (p.z > maxZ) maxZ = p.z;
                    }
                }
                stats.centerX = (minX + maxX) * 0.5f;
                stats.centerZ = (minZ + maxZ) * 0.5f;
                stats.halfW = Mathf.Clamp((maxX - minX) * 0.5f, 0.082f, 0.125f);
                stats.halfD = Mathf.Clamp((maxZ - minZ) * 0.5f, 0.095f, 0.145f);
                stats.maxY = Mathf.Clamp(maxY, 0.19f, 0.28f);
                stats.eyeY = stats.maxY * 0.47f;
                stats.neckY = Mathf.Clamp(neckLocal.y + 0.012f, -0.052f, -0.028f);
                stats.minY = stats.neckY - 0.064f;
                stats.neckX = neckLocal.x;
                stats.neckZ = Mathf.Lerp(neckLocal.z, stats.centerZ, 0.42f);
            }
            log?.AppendLine($"DrSalvadorSack: {pts.Count} vértices (T-pose) | center=({stats.centerX:0.000},{stats.centerZ:0.000}) halfW={stats.halfW:0.000} halfD={stats.halfD:0.000} maxY={stats.maxY:0.000} neckY={stats.neckY:0.000}");

            // Envelope polar medido em torno do CENTRO REAL DO CRÂNIO (centerX, centerZ)!
            float[,] grid = new float[V + 1, U + 1];
            float yMin = stats.minY, yMax = stats.maxY;
            for (int iv = 0; iv <= V; iv++)
                for (int iu = 0; iu <= U; iu++)
                    grid[iv, iu] = 0.062f;

            foreach (var p in pts)
            {
                if (p.y < yMin || p.y > yMax) continue;
                float dx = p.x - stats.centerX, dz = p.z - stats.centerZ;
                float tHead = Mathf.InverseLerp(yMin, yMax, p.y);
                int iv = Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(0.16f, 0.84f, tHead) * V), 0, V);
                float ang = Mathf.Atan2(dx, dz); // 0 na frente (+Z)
                float u = Mathf.Repeat(ang / (Mathf.PI * 2f) + 0.5f, 1f);
                int iu = Mathf.Clamp(Mathf.RoundToInt(u * U), 0, U);
                float r = Mathf.Sqrt(dx * dx + dz * dz);
                for (int dv = -1; dv <= 1; dv++)
                    for (int du = -1; du <= 1; du++)
                    {
                        int jv = Mathf.Clamp(iv + dv, 0, V);
                        int ju = (iu + du + U) % U;
                        if (r > grid[jv, ju]) grid[jv, ju] = r;
                    }
            }
            for (int iv = 0; iv <= V; iv++) grid[iv, U] = grid[iv, 0];

            // Suavização tipo pano úmido esticado (4 passadas — mantém forma real do crânio sem estufar!)
            float[,] tmp = new float[V + 1, U + 1];
            for (int pass = 0; pass < 4; pass++)
            {
                for (int iv = 0; iv <= V; iv++)
                    for (int iu = 0; iu < U; iu++)
                    {
                        float sum = 0f, wSum = 0f;
                        for (int dv = -2; dv <= 2; dv++)
                        {
                            int jv = Mathf.Clamp(iv + dv, 0, V);
                            for (int du = -2; du <= 2; du++)
                            {
                                int ju = (iu + du + U) % U;
                                float w = (dv == 0 && du == 0) ? 4f : (Mathf.Abs(dv) + Mathf.Abs(du) == 1 ? 2f : 1f);
                                sum += grid[jv, ju] * w; wSum += w;
                            }
                        }
                        tmp[iv, iu] = Mathf.Max(grid[iv, iu] * 0.92f, sum / wSum);
                    }
                for (int iv = 0; iv <= V; iv++)
                {
                    for (int iu = 0; iu < U; iu++) grid[iv, iu] = tmp[iv, iu];
                    grid[iv, U] = grid[iv, 0];
                }
            }
            return grid;
        }

        /// <summary>Smoothstep estilo GLSL: mapeia x em [edge0..edge1] para [0..1] com curva cúbica (Unity Mathf.SmoothStep usa (from,to,t)!).</summary>
        private static float SmoothStep01(float edge0, float edge1, float x)
        {
            float t = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
            return t * t * (3f - 2f * t);
        }

        // ------------------------------------------------------------------ geometria de alta definição
        private static void BuildDrSalvadorMeshes(float[,] skullR, SkullStats st, int U, int V, out Mesh hoodMesh, out Mesh linerMesh, out Mesh frayedMesh, out Mesh ropeMesh)
        {
            // Parâmetros dos 2 furos de olhos (assimétricos e rasgados à faca, estilo Dr. Salvador RE4R)
            const float eyeLU = 0.448f, eyeLV = 0.548f, eyeLRu = 0.035f, eyeLRv = 0.028f;
            const float eyeRU = 0.553f, eyeRV = 0.538f, eyeRRu = 0.031f, eyeRRv = 0.025f;

            float EyeDist(float u, float v, bool left)
            {
                float cu = left ? eyeLU : eyeRU;
                float cv = left ? eyeLV : eyeRV;
                float ru = left ? eyeLRu : eyeRRu;
                float rv = left ? eyeLRv : eyeRRv;
                float du = u - cu, dv = v - cv;
                // Leve inclinação orgânica (cortado à faca às pressas!)
                float tilt = left ? 0.14f : -0.17f;
                float rdu = du * Mathf.Cos(tilt) - dv * Mathf.Sin(tilt);
                float rdv = du * Mathf.Sin(tilt) + dv * Mathf.Cos(tilt);
                float ang = Mathf.Atan2(rdv, rdu);
                float seed = left ? 3.7f : 11.4f;
                float jag = 0.84f + 0.30f * Mathf.PerlinNoise(Mathf.Cos(ang) * 2.1f + seed, Mathf.Sin(ang) * 2.1f + seed * 1.3f);
                return Mathf.Sqrt((rdu / (ru * jag)) * (rdu / (ru * jag)) + (rdv / (rv * jag)) * (rdv / (rv * jag)));
            }

            bool IsInsideEyeHole(float u, float v) => EyeDist(u, v, true) < 1f || EyeDist(u, v, false) < 1f;

            // Posição 3D de qualquer (u, v) na malha drapejada do saco
            Vector3 EvalHoodPoint(float u, float v, float extraRadialOffset = 0f)
            {
                float ang = (u - 0.5f) * Mathf.PI * 2f; // 0 = frente (+Z)
                float sx = Mathf.Sin(ang);
                float cz = Mathf.Cos(ang);

                // Amostra bilinear do envelope anatômico real da cabeça
                float fu = Mathf.Clamp01(u) * U;
                float fv = Mathf.Clamp01(v) * V;
                int iu0 = Mathf.Clamp(Mathf.FloorToInt(fu), 0, U - 1), iu1 = iu0 + 1;
                int iv0 = Mathf.Clamp(Mathf.FloorToInt(fv), 0, V - 1), iv1 = iv0 + 1;
                float tu = fu - iu0, tv = fv - iv0;
                float rSkull = Mathf.Lerp(
                    Mathf.Lerp(skullR[iv0, iu0], skullR[iv0, iu1], tu),
                    Mathf.Lerp(skullR[iv1, iu0], skullR[iv1, iu1], tu), tv);

                float y;
                float rBase;
                // Centro horizontal interpola suavemente do pescoço real (v <= 0.16) para o centro real do crânio (v >= 0.34)!
                float headBlend = SmoothStep01(0.14f, 0.34f, v);
                float offX = Mathf.Lerp(st.neckX, st.centerX, headBlend);
                float offZ = Mathf.Lerp(st.neckZ, st.centerZ, headBlend);

                if (v < 0.20f)
                {
                    // Barra que entra LIMPA por dentro do cachecol (frente) e por dentro da gola alta do casaco (costas)!
                    float t = v / 0.20f; // 0 na ponta da barra -> 1 apertado na corda do pescoço
                    y = Mathf.Lerp(st.minY, st.neckY, t);
                    float neckTight = 0.086f + SmoothStep01(0.15f, 0.85f, cz) * 0.006f;
                    // Atrás afunila para dentro da gola do casaco (-1,5 cm); na frente segue rente ao pescoço por dentro do cachecol
                    float backTuck = -(1f - t) * 0.016f * SmoothStep01(0.15f, -0.75f, cz);
                    float frontDrop = (1f - t) * 0.004f * SmoothStep01(-0.1f, 0.85f, cz);
                    rBase = neckTight + backTuck + frontDrop;
                }
                else if (v < 0.86f)
                {
                    // Drapeado orgânico realista abraçando a cúpula arredondada do crânio (curva convexa contínua, sem "boca de vaso"!)
                    float t = (v - 0.20f) / 0.66f;
                    y = Mathf.Lerp(st.neckY, st.maxY + 0.012f, t);

                    float neckTaper = SmoothStep01(0.0f, 0.28f, t);
                    // Curva convexa contínua de saco de pano apoiado no crânio (estreita suave de 1.0 -> 0.78 sem cintura côncava!)
                    float domeT = SmoothStep01(0.58f, 1.0f, t);
                    float crownCurve = Mathf.Lerp(1.0f, 0.78f, domeT * domeT);
                    float wTarget = Mathf.Lerp(0.086f, st.halfW + 0.018f, neckTaper) * crownCurve;
                    float dTarget = Mathf.Lerp(0.092f, st.halfD + 0.018f, neckTaper) * crownCurve;
                    float ellip = Mathf.Sqrt((sx * wTarget) * (sx * wTarget) + (cz * dTarget) * (cz * dTarget));

                    // Relevo anatômico sutil do nariz, queixo e arcada das sobrancelhas por baixo da estopa
                    float noseBump = Mathf.Exp(-Mathf.Pow(ang / 0.26f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.46f) / 0.072f, 2f)) * 0.009f;
                    float browBump = Mathf.Exp(-Mathf.Pow(ang / 0.70f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.59f) / 0.055f, 2f)) * 0.0045f;
                    float chinEase = SmoothStep01(0.15f, 0.85f, cz) * Mathf.Exp(-Mathf.Pow((v - 0.27f) / 0.072f, 2f)) * 0.016f;

                    // Folga segura acima do crânio real (filtrada abaixo da mandíbula para jamais inflar com a gola do casaco!)
                    float skullWeight = SmoothStep01(0.24f, 0.40f, v);
                    float safeSkull = (rSkull + 0.015f + SmoothStep01(0.15f, -0.85f, cz) * 0.008f) * Mathf.Lerp(0.82f, 1.0f, skullWeight);
                    rBase = Mathf.Max(ellip, safeSkull) + noseBump + browBump + chinEase;

                    // Aperto limpo e contínuo exatamente na linha da corda no pescoço (sem beliscar o queixo!)
                    float cinch = Mathf.Exp(-Mathf.Pow((v - 0.20f) / 0.042f, 2f));
                    float neckTarget = 0.086f + SmoothStep01(0.15f, 0.85f, cz) * 0.006f;
                    rBase = Mathf.Lerp(rBase, neckTarget, cinch * 0.80f);
                }
                else
                {
                    // Fechamento superior contínuo e baixo (~1,6 cm acima da coroa): cúpula fechada tombando suave para trás-direita (Dr. Salvador RE4R!)
                    float t = (v - 0.86f) / 0.14f;
                    float crownW = (st.halfW + 0.018f) * 0.78f;
                    float crownD = (st.halfD + 0.018f) * 0.78f;
                    float arc = Mathf.Sin(t * Mathf.PI * 0.5f);
                    y = (st.maxY + 0.012f) + arc * 0.019f - t * t * 0.005f;
                    // Curva convexa contínua fechando o topo do saco sem degrau nem lábio de vaso!
                    float rx = Mathf.Lerp(crownW, crownW * 0.54f, Mathf.Pow(t, 1.35f));
                    float rz = Mathf.Lerp(crownD, 0.004f, Mathf.Pow(t, 0.88f));
                    rBase = Mathf.Sqrt((sx * rx) * (sx * rx) + (cz * rz) * (cz * rz));
                    offX += t * t * 0.010f;
                    offZ -= t * t * 0.018f;
                    // Cantos laterais do saco caídos suavemente pela gravidade (pano mole de estopa!)
                    y += t * t * (sx * 0.004f - Mathf.Abs(sx) * 0.010f);
                }

                // Pregas verticais orgânicas saindo da corda do pescoço (100% periódicas em ang — zero fenda nas costas!)
                float neckWeight = Mathf.Exp(-Mathf.Pow((v - 0.23f) / 0.18f, 2f));
                float pleats = (Mathf.Sin(ang * 8f + 0.4f) * 0.48f + Mathf.Sin(ang * 13f - 1.1f) * 0.32f + Mathf.Cos(ang * 5f + 2.3f) * 0.20f)
                             * 0.0068f * neckWeight;

                // Dobras diagonais periódicas de estopa grossa sobre o crânio
                float diagFold = Mathf.Sin(ang * 3f + v * 9.5f) * 0.0040f
                               + Mathf.Sin(ang * 5f - v * 11.0f + 1.2f) * 0.0024f;
                diagFold *= Mathf.Sin(v * Mathf.PI) * (1f - SmoothStep01(0.84f, 1.0f, v));

                // Ondulação orgânica 100% periódica em (cz, sx) — zero descontinuidade em u=0/u=1!
                float micro = (Mathf.PerlinNoise(cz * 2.2f + 4.1f, sx * 2.2f + v * 6.0f + 3.2f) - 0.5f) * 0.0095f
                            + (Mathf.PerlinNoise(cz * 5.2f + 9.3f, sx * 5.2f + v * 13f + 1.7f) - 0.5f) * 0.0030f;
                micro *= (1f - SmoothStep01(0.86f, 1.0f, v));

                // Leve recuo anatômico suave ao redor das bordas dos furos dos olhos
                float eL = EyeDist(u, v, true), eR = EyeDist(u, v, false);
                float eNear = Mathf.Min(eL, eR);
                float eyeDip = eNear < 1.55f ? SmoothStep01(1.55f, 0.95f, eNear) * 0.0055f : 0f;

                // Barra inferior rasgada e periódica
                float hemJag = (1f - SmoothStep01(0f, 0.14f, v)) * (Mathf.PerlinNoise(cz * 3.5f + 2f, sx * 3.5f + 5.1f) - 0.5f) * 0.012f;

                float rFinal = Mathf.Max(0.003f, rBase + pleats + diagFold + micro - eyeDip + extraRadialOffset);
                if (v >= 0.86f)
                {
                    float t = (v - 0.86f) / 0.14f;
                    float zScale = Mathf.Lerp(1f, 0.12f, Mathf.Pow(t, 0.85f));
                    return new Vector3(sx * rFinal + offX, y + hemJag, cz * rFinal * zScale + offZ);
                }
                return new Vector3(sx * rFinal + offX, y + hemJag, cz * rFinal + offZ);
            }

            // ---- 1. Malha externa do saco COM FUROS REAIS CORTADOS + borda dobrada 3D para dentro!
            var hVerts = new List<Vector3>();
            var hUvs = new List<Vector2>();
            var hTris = new List<int>();
            int stride = U + 1;
            var gridPts = new Vector3[V + 1, U + 1];

            for (int iv = 0; iv <= V; iv++)
            {
                float v = iv / (float)V;
                for (int iu = 0; iu <= U; iu++)
                {
                    float u = iu / (float)U;
                    Vector3 p = iu == U ? gridPts[iv, 0] : EvalHoodPoint(u, v, 0f);
                    gridPts[iv, iu] = p;
                    hVerts.Add(p);
                    hUvs.Add(new Vector2(u, v));
                }
            }

            // Marca quais quads ficam abertos (furos dos olhos!) e ajusta suavemente os vértices da borda para o contorno orgânico (elimina degrau retangular!)
            bool[,] quadCut = new bool[V, U];
            for (int iv = 0; iv < V; iv++)
                for (int iu = 0; iu < U; iu++)
                {
                    float uc = (iu + 0.5f) / U, vc = (iv + 0.5f) / V;
                    quadCut[iv, iu] = IsInsideEyeHole(uc, vc);
                }

            for (int iv = 1; iv < V; iv++)
                for (int iu = 1; iu < U; iu++)
                {
                    int cutCount = (quadCut[iv - 1, iu - 1] ? 1 : 0) + (quadCut[iv - 1, iu] ? 1 : 0)
                                 + (quadCut[iv, iu - 1] ? 1 : 0) + (quadCut[iv, iu] ? 1 : 0);
                    if (cutCount > 0 && cutCount < 4)
                    {
                        float u = iu / (float)U, v = iv / (float)V;
                        bool isLeft = EyeDist(u, v, true) < EyeDist(u, v, false);
                        float cu = isLeft ? eyeLU : eyeRU, cv = isLeft ? eyeLV : eyeRV;
                        float d = EyeDist(u, v, isLeft);
                        if (d > 0.1f)
                        {
                            float nu = Mathf.Clamp01(cu + (u - cu) / d);
                            float nv = Mathf.Clamp01(cv + (v - cv) / d);
                            Vector3 snapped = EvalHoodPoint(nu, nv, 0f);
                            gridPts[iv, iu] = snapped;
                            hVerts[iv * stride + iu] = snapped;
                            hUvs[iv * stride + iu] = new Vector2(nu, nv);
                        }
                    }
                }

            for (int iv = 0; iv < V; iv++)
                for (int iu = 0; iu < U; iu++)
                {
                    if (quadCut[iv, iu]) continue;
                    int a = iv * stride + iu, b = a + 1, c = a + stride, d = c + 1;
                    hTris.AddRange(new[] { a, b, c, b, d, c });
                }

            // Extruda borda dobrada 3D (espessura de tecido de 8 mm dobrando para dentro em toda aresta dos 2 furos!)
            var fVerts = new List<Vector3>();
            var fUvs = new List<Vector2>();
            var fTris = new List<int>();
            var rnd = new System.Random(1337);

            void AddCutEdgeRim(int iv0, int iu0, int iv1, int iu1)
            {
                Vector3 p0 = gridPts[iv0, iu0], p1 = gridPts[iv1, iu1];
                // Empurra a borda interna 9 mm para dentro (em direção ao centro real do crânio)
                Vector3 c0 = new Vector3(st.centerX, p0.y, st.centerZ), c1 = new Vector3(st.centerX, p1.y, st.centerZ);
                Vector3 in0 = p0 + (c0 - p0).normalized * 0.009f;
                Vector3 in1 = p1 + (c1 - p1).normalized * 0.009f;
                int b = hVerts.Count;
                float u0 = iu0 / (float)U, v0 = iv0 / (float)V;
                float u1 = iu1 / (float)U, v1 = iv1 / (float)V;
                hVerts.Add(p0); hVerts.Add(p1); hVerts.Add(in0); hVerts.Add(in1);
                hUvs.Add(new Vector2(u0, v0)); hUvs.Add(new Vector2(u1, v1));
                hUvs.Add(new Vector2(u0, v0)); hUvs.Add(new Vector2(u1, v1));
                hTris.AddRange(new[] { b, b + 1, b + 2, b + 1, b + 3, b + 2 });
                hTris.AddRange(new[] { b, b + 2, b + 1, b + 1, b + 2, b + 3 });

                // Fios soltos desfiados pendendo/cruzando a borda rasgada do furo (~45% das arestas)
                if (rnd.NextDouble() < 0.48)
                {
                    Vector3 mid = Vector3.Lerp(p0, p1, 0.35f + (float)rnd.NextDouble() * 0.3f);
                    Vector3 edgeDir = (p1 - p0).normalized;
                    Vector3 inward = Vector3.Cross(edgeDir, Vector3.forward).normalized;
                    // Aponta levemente para dentro da abertura real do olho
                    bool isLeft = mid.x < st.centerX;
                    Vector3 eyeCenter = EvalHoodPoint(isLeft ? eyeLU : eyeRU, isLeft ? eyeLV : eyeRV, -0.003f);
                    Vector3 toHole = (eyeCenter - mid).normalized;
                    float flen = 0.006f + (float)rnd.NextDouble() * 0.009f;
                    float fw = 0.0012f;
                    Vector3 tip = mid + toHole * flen + new Vector3(0f, -0.002f, -0.002f);
                    Vector3 side = Vector3.Cross(toHole, Vector3.forward).normalized * fw;
                    int fb = fVerts.Count;
                    fVerts.Add(mid - side); fVerts.Add(mid + side); fVerts.Add(tip);
                    fUvs.Add(new Vector2(u0, v0)); fUvs.Add(new Vector2(u0 + 0.01f, v0)); fUvs.Add(new Vector2(u0, v0 + 0.01f));
                    fTris.AddRange(new[] { fb, fb + 1, fb + 2, fb, fb + 2, fb + 1 });
                }
            }

            for (int iv = 1; iv < V - 1; iv++)
                for (int iu = 1; iu < U - 1; iu++)
                {
                    if (!quadCut[iv, iu]) continue;
                    if (!quadCut[iv - 1, iu]) AddCutEdgeRim(iv, iu, iv, iu + 1);
                    if (!quadCut[iv + 1, iu]) AddCutEdgeRim(iv + 1, iu + 1, iv + 1, iu);
                    if (!quadCut[iv, iu - 1]) AddCutEdgeRim(iv + 1, iu, iv, iu);
                    if (!quadCut[iv, iu + 1]) AddCutEdgeRim(iv, iu + 1, iv + 1, iu + 1);
                }

            hoodMesh = SaveMesh("LeninBurlapSack", hVerts, hUvs, hTris);
            frayedMesh = SaveMesh("LeninSackFrayed", fVerts, fUvs, fTris);

            // ---- 2. Forro interno negro recuado 1,6 cm atrás dos furos (dá profundidade real de cavidade + bloqueia 100% do rosto!)
            var lVerts = new List<Vector3>(); var lUvs = new List<Vector2>(); var lTris = new List<int>();
            const int LU = 28, LV = 20;
            int lStride = LU + 1;
            for (int iv = 0; iv <= LV; iv++)
            {
                float v = Mathf.Lerp(0.24f, 0.78f, iv / (float)LV);
                for (int iu = 0; iu <= LU; iu++)
                {
                    float u = iu / (float)LU;
                    lVerts.Add(EvalHoodPoint(u, v, -0.012f));
                    lUvs.Add(new Vector2(u, v));
                }
            }
            for (int iv = 0; iv < LV; iv++)
                for (int iu = 0; iu < LU; iu++)
                {
                    int a = iv * lStride + iu, b = a + 1, c = a + lStride, d = c + 1;
                    lTris.AddRange(new[] { a, b, c, b, d, c });
                }
            linerMesh = SaveMesh("LeninSackLiner", lVerts, lUvs, lTris);

            // ---- 3. Corda grossa trançada de 3 pernas helicoidais apertada no pescoço + nó + 2 pontas desfiadas!
            ropeMesh = BuildBraidedRopeMesh(EvalHoodPoint, st);
        }

        private static Mesh BuildBraidedRopeMesh(Func<float, float, float, Vector3> evalHood, SkullStats st)
        {
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var tris = new List<int>();

            // Tubo helicoidal de 3 pernas (seção trilobada que gira ao longo da corda = corda trançada real!)
            void AddBraidedTube(List<Vector3> spine, float baseRadius, int segs, bool closed, float twists)
            {
                int baseV = verts.Count;
                int count = spine.Count;
                for (int i = 0; i < count; i++)
                {
                    Vector3 prev = spine[closed ? (i - 1 + count) % count : Mathf.Max(0, i - 1)];
                    Vector3 next = spine[closed ? (i + 1) % count : Mathf.Min(count - 1, i + 1)];
                    Vector3 tan = (next - prev).normalized;
                    if (tan.sqrMagnitude < 0.0001f) tan = Vector3.up;
                    Vector3 nrm = Vector3.Cross(tan, Mathf.Abs(tan.y) < 0.9f ? Vector3.up : Vector3.right).normalized;
                    Vector3 bin = Vector3.Cross(tan, nrm).normalized;
                    float tLen = i / (float)Mathf.Max(1, count - 1);
                    // Afina ligeiramente na pontinha solta e abre em pincel desfiado no último segmento
                    float tipScale = (!closed && tLen > 0.88f) ? Mathf.Lerp(1f, 1.25f, (tLen - 0.88f) / 0.12f) : 1f;
                    for (int s = 0; s <= segs; s++)
                    {
                        float a = s / (float)segs * Mathf.PI * 2f;
                        // 3 pernas helicoidais torcendo ao longo do eixo!
                        float braid = 0.84f + 0.24f * Mathf.Abs(Mathf.Cos((a * 1.5f) + tLen * twists * Mathf.PI * 2f));
                        float r = baseRadius * braid * tipScale;
                        Vector3 p = spine[i] + (nrm * Mathf.Cos(a) + bin * Mathf.Sin(a)) * r;
                        verts.Add(p);
                        uvs.Add(new Vector2(tLen * twists * 1.6f, s / (float)segs));
                    }
                }
                int stride = segs + 1;
                int rings = closed ? count : count - 1;
                for (int i = 0; i < rings; i++)
                {
                    int i0 = i, i1 = (i + 1) % count;
                    for (int s = 0; s < segs; s++)
                    {
                        int a = baseV + i0 * stride + s, b = a + 1;
                        int c = baseV + i1 * stride + s, d = c + 1;
                        tris.AddRange(new[] { a, b, c, b, d, c });
                    }
                }
            }

            // 3 voltas apertadas abraçando exatamente o contorno real do pescoço do saco (sem frestas!)
            float[] coilVs = { 0.172f, 0.194f, 0.216f };
            for (int c = 0; c < 3; c++)
            {
                var ring = new List<Vector3>();
                for (int k = 0; k < 44; k++)
                {
                    float u = k / 44f;
                    float vJitter = coilVs[c] + Mathf.Sin(u * Mathf.PI * 4f + c * 1.9f) * 0.005f;
                    // Encosta direto na superfície externa da juta (+5 mm radial = pressionando o tecido!)
                    Vector3 p = evalHood(u, vJitter, 0.0055f);
                    ring.Add(p);
                }
                AddBraidedTube(ring, 0.0072f, 10, true, 14f);
            }

            // Nó rústico apertado na lateral frontal-esquerda do pescoço (limpo sobre a dobra do cachecol)
            Vector3 knotAnchor = evalHood(0.435f, 0.195f, 0.013f);
            var knotLoop = new List<Vector3>();
            for (int k = 0; k < 18; k++)
            {
                float a = k / 18f * Mathf.PI * 2f;
                knotLoop.Add(knotAnchor + new Vector3(Mathf.Cos(a) * 0.013f, Mathf.Sin(a) * 0.014f, Mathf.Sin(a * 2f) * 0.009f));
            }
            AddBraidedTube(knotLoop, 0.0082f, 8, true, 5f);

            // 2 pontas de corda curtas e pesadas caindo POR FORA do cachecol na frente do peito
            AddBraidedTube(new List<Vector3>
            {
                knotAnchor,
                knotAnchor + new Vector3(-0.012f, -0.028f, 0.026f),
                knotAnchor + new Vector3(-0.022f, -0.070f, 0.042f),
                knotAnchor + new Vector3(-0.016f, -0.112f, 0.046f),
            }, 0.0066f, 8, false, 6f);

            AddBraidedTube(new List<Vector3>
            {
                knotAnchor,
                knotAnchor + new Vector3(0.016f, -0.032f, 0.028f),
                knotAnchor + new Vector3(0.028f, -0.080f, 0.045f),
                knotAnchor + new Vector3(0.034f, -0.132f, 0.048f),
            }, 0.0062f, 8, false, 7f);

            return SaveMesh("LeninSackRope", verts, uvs, tris);
        }

        private static Mesh SaveMesh(string name, List<Vector3> verts, List<Vector2> uvs, List<int> tris)
        {
            string path = $"{MeshDir}/{name}.asset";
            AssetDatabase.DeleteAsset(path);
            var m = new Mesh { name = name };
            if (verts.Count > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.SetVertices(verts);
            m.SetUVs(0, uvs);
            m.SetTriangles(tris, 0);
            m.RecalculateNormals();
            m.RecalculateTangents();
            m.RecalculateBounds();
            AssetDatabase.CreateAsset(m, path);
            return m;
        }

        // ------------------------------------------------------------------ texturas PBR 1024×1024 reais de juta trançada
        private static Material BuildPhotorealBurlapMaterial(bool force)
        {
            string basePath = $"{MatDir}/HwyDrSalvador_Base.png";
            string nrmPath = $"{MatDir}/HwyDrSalvador_Normal.png";
            string maskPath = $"{MatDir}/HwyDrSalvador_Mask.png";
            string aoPath = $"{MatDir}/HwyDrSalvador_AO.png";
            string matPath = $"{MatDir}/HwyDrSalvadorSack.mat";

            if (force || !File.Exists(basePath) || !File.Exists(nrmPath) || !File.Exists(maskPath) || !File.Exists(aoPath))
            {
                const int S = 1024;
                // Equilíbrio de trama para leitura cruzada 1:1 sob luz superior (evita listras horizontais no mipmap!)
                const float threadsU = 152f;
                const float threadsV = 108f;
                float[] height = new float[S * S];
                var basePx = new Color32[S * S];
                var maskPx = new Color32[S * S];
                var aoPx = new Color32[S * S];

                // Fatores de irregularidade por fio (slubs de juta real — periódicos no contorno U!)
                int nTU = Mathf.CeilToInt(threadsU);
                int nTV = Mathf.CeilToInt(threadsV);
                var warpThick = new float[nTU]; var weftThick = new float[nTV];
                var warpTint = new float[nTU]; var weftTint = new float[nTV];
                var r = new System.Random(404);
                for (int i = 0; i < nTU; i++) { warpThick[i] = 0.80f + (float)r.NextDouble() * 0.36f; warpTint[i] = 0.87f + (float)r.NextDouble() * 0.26f; }
                for (int i = 0; i < nTV; i++) { weftThick[i] = 0.80f + (float)r.NextDouble() * 0.36f; weftTint[i] = 0.87f + (float)r.NextDouble() * 0.26f; }

                // Pré-calcula máscara de trama quadrada 1:1 + sujeira orgânica, suor, chuva e sangue oxidado
                for (int y = 0; y < S; y++)
                {
                    float v = y / (float)(S - 1);
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)(S - 1);
                        float ang = (u - 0.5f) * Mathf.PI * 2f;
                        float cx = Mathf.Cos(ang), sx = Mathf.Sin(ang);

                        // Distorção orgânica periódica da malha da juta (zero emenda visível atrás!)
                        float bendU = (Mathf.PerlinNoise(cx * 1.9f + 4.1f, sx * 1.9f + v * 5.0f + 2.7f) - 0.5f) * 0.016f;
                        float bendV = (Mathf.PerlinNoise(cx * 1.9f + 9.3f, sx * 1.9f + v * 5.0f + 6.9f) - 0.5f) * 0.022f;
                        float wu = (u + bendU) * threadsU;
                        float wv = (v + bendV) * threadsV;

                        int ix = ((Mathf.FloorToInt(wu) % nTU) + nTU) % nTU;
                        int iy = ((Mathf.FloorToInt(wv) % nTV) + nTV) % nTV;
                        float fu = wu - Mathf.Floor(wu);
                        float fv = wv - Mathf.Floor(wv);

                        float dWarp = Mathf.Abs(fu - 0.5f) * 2f;
                        float dWeft = Mathf.Abs(fv - 0.5f) * 2f;
                        float wWidth = 0.82f * warpThick[ix];
                        float hWidth = 0.82f * weftThick[iy];

                        float fWarp = dWarp < wWidth ? Mathf.Sqrt(Mathf.Max(0f, 1f - (dWarp / wWidth) * (dWarp / wWidth))) : 0f;
                        float fWeft = dWeft < hWidth ? Mathf.Sqrt(Mathf.Max(0f, 1f - (dWeft / hWidth) * (dWeft / hWidth))) : 0f;
                        float fiberU = 0.86f + 0.28f * Mathf.PerlinNoise(cx * 42f + 10f, sx * 42f + v * 40f + 3f);
                        float fiberV = 0.86f + 0.28f * Mathf.PerlinNoise(cx * 16f + 22f, sx * 16f + v * 140f + 8f);

                        // Plain weave 1:1 autêntico (fios verticais reforçados para equilibrar a luz superior!)
                        bool warpOnTop = ((ix + iy) & 1) == 0;
                        float crossArchW = Mathf.Sin(fv * Mathf.PI);
                        float crossArchH = Mathf.Sin(fu * Mathf.PI);
                        float hWarp = fWarp * (warpOnTop ? (0.70f + 0.42f * crossArchW) : (0.38f + 0.26f * crossArchW)) * fiberU;
                        float hWeft = fWeft * (!warpOnTop ? (0.56f + 0.34f * crossArchH) : (0.30f + 0.20f * crossArchH)) * fiberV;

                        float hThread = Mathf.Max(hWarp, hWeft);
                        float threadTone = hWarp >= hWeft ? warpTint[ix] : weftTint[iy];
                        float poreAO = SmoothStep01(0.04f, 0.46f, hThread);

                        // Ruídos periódicos de desgaste, manchas de terra/chuva e sujeira
                        float nMacro = Mathf.PerlinNoise(cx * 1.8f + 5.3f, sx * 1.8f + v * 4.5f + 7.1f);
                        float nMed = Mathf.PerlinNoise(cx * 4.8f + 11.7f, sx * 4.8f + v * 11f + 1.9f);
                        float nFine = Mathf.PerlinNoise(cx * 14f + 3.1f, sx * 14f + v * 28f + 9.4f);

                        // Costuras laterais sutis e realistas (u=0.25 e u=0.75) + costura do topo (v>0.95)
                        float sideDist = Mathf.Min(Mathf.Abs(u - 0.25f), Mathf.Abs(u - 0.75f));
                        float seamGroove = Mathf.Exp(-Mathf.Pow(sideDist / 0.0038f, 2f));
                        float stitchPulse = Mathf.Pow(0.5f + 0.5f * Mathf.Sin(v * Mathf.PI * 56f), 6f);
                        float whipStitch = Mathf.Exp(-Mathf.Pow(sideDist / 0.009f, 2f)) * stitchPulse;
                        float topSeam = SmoothStep01(0.955f, 0.99f, v);

                        // Pregas escuras apertadas pela corda no pescoço (AO suave)
                        float neckBand = Mathf.Exp(-Mathf.Pow((v - 0.20f) / 0.075f, 2f));
                        float pleatWave = Mathf.Sin(ang * 8f + 0.4f) * 0.50f + Mathf.Sin(ang * 13f - 1.1f) * 0.32f + Mathf.Cos(ang * 5f + 2.3f) * 0.18f;
                        float pleatAO = 1f - neckBand * (0.24f + 0.24f * Mathf.Clamp01(-pleatWave));

                        // Sombra de contato direta da corda de 3 voltas
                        float ropeShadow = Mathf.Exp(-Mathf.Pow((v - 0.194f) / 0.030f, 2f)) * 0.48f;

                        // Borda escurecida/suja ao redor dos 2 furos de olhos cortados (u=0.448/0.553, v=0.548/0.538)
                        float dEL = Mathf.Sqrt(Mathf.Pow((u - 0.448f) / 0.046f, 2f) + Mathf.Pow((v - 0.548f) / 0.038f, 2f));
                        float dER = Mathf.Sqrt(Mathf.Pow((u - 0.553f) / 0.042f, 2f) + Mathf.Pow((v - 0.538f) / 0.035f, 2f));
                        float eyeEdge = Mathf.Clamp01(1f - SmoothStep01(0.75f, 1.48f, Mathf.Min(dEL, dER)));

                        // Manchas orgânicas de chuva (coroa e barra molhadas), sujeira/suor na boca e respingos de sangue seco/óleo
                        float rainWet = Mathf.Clamp01(SmoothStep01(0.66f, 0.96f, v) * (0.40f + 0.60f * nMacro) + (1f - SmoothStep01(0.0f, 0.18f, v)) * 0.50f);
                        float dirtBlotch = SmoothStep01(0.46f, 0.80f, nMacro * 0.60f + nMed * 0.40f);
                        float mouthGrime = Mathf.Exp(-Mathf.Pow((u - 0.50f) / 0.105f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.35f) / 0.085f, 2f)) * (0.48f + 0.65f * nMed);
                        float bloodPatch = Mathf.Clamp01(
                            (Mathf.Exp(-Mathf.Pow((u - 0.455f) / 0.080f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.32f) / 0.088f, 2f)) +
                             Mathf.Exp(-Mathf.Pow((u - 0.585f) / 0.062f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.41f) / 0.065f, 2f)) +
                             Mathf.Exp(-Mathf.Pow((u - 0.37f) / 0.055f, 2f)) * Mathf.Exp(-Mathf.Pow((v - 0.52f) / 0.075f, 2f)) * 0.70f +
                             (1f - SmoothStep01(0.0f, 0.16f, v)) * 0.52f)
                            * SmoothStep01(0.36f, 0.74f, nMed * 0.65f + nFine * 0.35f));

                        // Cor base autêntica de aniagem envelhecida/empoeirada (cáqui-bege terroso de terror, NUNCA palha clara!)
                        Color jute = new Color(0.55f, 0.45f, 0.31f, 1f) * (0.88f + 0.20f * threadTone) * (0.82f + 0.30f * nMacro);
                        jute *= Mathf.Lerp(0.74f, 1.0f, poreAO);
                        // Poeira/barro seco espalhado pelo saco usado
                        jute = Color.Lerp(jute, new Color(0.29f, 0.23f, 0.17f, 1f), dirtBlotch * 0.48f);
                        // Escurecimento de tecido úmido da chuva
                        jute = Color.Lerp(jute, jute * new Color(0.68f, 0.65f, 0.60f, 1f), rainWet * 0.62f);
                        // Fuligem/suor ao redor dos furos dos olhos e boca
                        jute = Color.Lerp(jute, new Color(0.16f, 0.12f, 0.09f, 1f), Mathf.Clamp01(eyeEdge * 0.68f + mouthGrime * 0.52f));
                        // Sangue antigo oxidado + graxa de motosserra (manchas orgânicas bem sutis de terror!)
                        jute = Color.Lerp(jute, new Color(0.20f, 0.055f, 0.038f, 1f), bloodPatch * 0.80f);
                        // Costura sutil de saco de grãos
                        jute *= 1f - Mathf.Clamp01(seamGroove * 0.24f + topSeam * 0.18f);
                        jute = Color.Lerp(jute, new Color(0.28f, 0.22f, 0.15f, 1f), whipStitch * 0.58f);

                        // AO combinado enviado ao _OcclusionMap
                        float ao = Mathf.Clamp01(Mathf.Lerp(0.78f, 1f, poreAO) * pleatAO * (1f - ropeShadow * 0.78f) * (1f - seamGroove * 0.20f));

                        // Tecido fosco de verdade (0.03 seco -> 0.16 nas manchas úmidas/sangue)
                        float smooth = Mathf.Clamp01(0.03f + rainWet * 0.12f + bloodPatch * 0.11f + mouthGrime * 0.04f) * poreAO;

                        int idx = y * S + x;
                        height[idx] = hThread * 0.70f + (nFine - 0.5f) * 0.14f + whipStitch * 0.26f - seamGroove * 0.28f;
                        basePx[idx] = new Color32((byte)(Mathf.Clamp01(jute.r) * 255), (byte)(Mathf.Clamp01(jute.g) * 255), (byte)(Mathf.Clamp01(jute.b) * 255), 255);
                        maskPx[idx] = new Color32(0, 0, 0, (byte)(smooth * 255));
                        byte aoB = (byte)(ao * 255);
                        aoPx[idx] = new Color32(aoB, aoB, aoB, 255);
                    }
                }

                // Mapa normal tangente suave e fibroso (sem aspecto de papelão metálico!)
                var nrmPx = HeightToNormal(height, S, S, 2.4f);
                WriteTex(basePath, S, S, basePx, isNormal: false, sRGB: true);
                WriteTex(nrmPath, S, S, nrmPx, isNormal: true, sRGB: false);
                WriteTex(maskPath, S, S, maskPx, isNormal: false, sRGB: false);
                WriteTex(aoPath, S, S, aoPx, isNormal: false, sRGB: false);
            }

            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath));
            m.SetTextureScale("_BumpMap", Vector2.one);
            m.SetFloat("_BumpScale", 0.65f);
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_MetallicGlossMap", AssetDatabase.LoadAssetAtPath<Texture2D>(maskPath));
            m.EnableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", 0f);
            m.SetFloat("_Smoothness", 1f);
            m.SetTexture("_OcclusionMap", AssetDatabase.LoadAssetAtPath<Texture2D>(aoPath));
            m.SetFloat("_OcclusionStrength", 0.45f);
            m.SetFloat("_Cull", 0f);
            m.doubleSidedGI = true;
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        private static Material BuildPhotorealRopeMaterial(bool force)
        {
            string basePath = $"{MatDir}/HwyDrSalvadorRope_Base.png";
            string nrmPath = $"{MatDir}/HwyDrSalvadorRope_Normal.png";
            string matPath = $"{MatDir}/HwyDrSalvadorRope.mat";

            if (force || !File.Exists(basePath) || !File.Exists(nrmPath))
            {
                const int S = 512;
                float[] height = new float[S * S];
                var px = new Color32[S * S];
                for (int y = 0; y < S; y++)
                    for (int x = 0; x < S; x++)
                    {
                        float u = x / (float)S, v = y / (float)S;
                        // Fibras diagonais torcidas de corda de sisal rústica
                        float twist = u * 6f + v * 3f;
                        float strand = 0.5f + 0.5f * Mathf.Sin(twist * Mathf.PI * 2f);
                        float strandRidge = Mathf.Pow(strand, 0.55f);
                        float fineFiber = Mathf.PerlinNoise((u * 14f + v * 7f) * 3f, (u * 40f - v * 20f) * 1.5f);
                        float grime = Mathf.PerlinNoise(u * 8f + 2f, v * 8f + 5f);
                        float h = strandRidge * 0.75f + fineFiber * 0.25f;
                        Color c = new Color(0.35f, 0.28f, 0.19f, 1f) * (0.62f + 0.48f * h) * (0.80f + 0.28f * grime);
                        int idx = y * S + x;
                        height[idx] = h;
                        px[idx] = new Color32((byte)(Mathf.Clamp01(c.r) * 255), (byte)(Mathf.Clamp01(c.g) * 255), (byte)(Mathf.Clamp01(c.b) * 255), 255);
                    }
                var nrmPx = HeightToNormal(height, S, S, 3.2f);
                WriteTex(basePath, S, S, px, isNormal: false, sRGB: true);
                WriteTex(nrmPath, S, S, nrmPx, isNormal: true, sRGB: false);
            }

            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Lit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(basePath));
            m.SetColor("_BaseColor", Color.white);
            m.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(nrmPath));
            m.SetFloat("_BumpScale", 0.95f);
            m.EnableKeyword("_NORMALMAP");
            m.SetFloat("_Smoothness", 0.08f);
            m.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        private static Material BuildInnerShadowMaterial()
        {
            string matPath = $"{MatDir}/HwyDrSalvadorInnerVoid.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (m == null) { m = new Material(Shader.Find("Universal Render Pipeline/Unlit")); AssetDatabase.CreateAsset(m, matPath); }
            m.SetColor("_BaseColor", new Color(0.010f, 0.008f, 0.008f, 1f));
            m.SetFloat("_Cull", 0f);
            EditorUtility.SetDirty(m); AssetDatabase.SaveAssetIfDirty(m);
            return m;
        }

        private static Color32[] HeightToNormal(float[] h, int W, int H, float strength)
        {
            var outPx = new Color32[W * H];
            float Sample(int x, int y) => h[((y + H) % H) * W + ((x + W) % W)];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float tl = Sample(x - 1, y - 1), t = Sample(x, y - 1), tr = Sample(x + 1, y - 1);
                    float l = Sample(x - 1, y), r = Sample(x + 1, y);
                    float bl = Sample(x - 1, y + 1), b = Sample(x, y + 1), br = Sample(x + 1, y + 1);
                    float dx = (tr + 2f * r + br - tl - 2f * l - bl) * strength;
                    float dy = (bl + 2f * b + br - tl - 2f * t - tr) * strength;
                    Vector3 n = new Vector3(-dx, -dy, 1f).normalized;
                    outPx[y * W + x] = new Color32(
                        (byte)((n.x * 0.5f + 0.5f) * 255f),
                        (byte)((n.y * 0.5f + 0.5f) * 255f),
                        (byte)((n.z * 0.5f + 0.5f) * 255f),
                        255);
                }
            return outPx;
        }

        private static void WriteTex(string path, int W, int H, Color32[] px, bool isNormal, bool sRGB)
        {
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
            t.SetPixels32(px);
            t.Apply();
            File.WriteAllBytes(path, t.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(t);
            AssetDatabase.ImportAsset(path);
            if (AssetImporter.GetAtPath(path) is TextureImporter ti)
            {
                ti.textureType = isNormal ? TextureImporterType.NormalMap : TextureImporterType.Default;
                ti.sRGBTexture = sRGB;
                ti.maxTextureSize = Mathf.Max(W, H);
                ti.anisoLevel = 8;
                ti.wrapMode = TextureWrapMode.Repeat;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                ti.SaveAndReimport();
            }
        }
    }
}
