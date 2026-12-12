using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Interaction;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// PREENCHIMENTO URBANO DO ATO 7 — a periferia deixa de ser um corredor solto num campo escuro.
    /// Grade de 1 m sobre todo o ato: cada célula vira ROTA (piso feito para andar: rua, calçada, beco, viela, pátio,
    /// delegacia), OCUPADA (já tem construção/adereço) ou LIVRE (chão-base genérico ou vazio). Numa faixa de até
    /// <see cref="BandDepth"/> m em volta das rotas, a parte livre vira lotes com casas (<see cref="Act7FavelaBuilder"/>)
    /// de frente para a rota mais próxima — 1ª fila de 1–3 andares, atrás predinhos de 2–5 que desenham o horizonte.
    /// Frestas que sobram viram muros. Tudo que é jogável fica protegido (interações, gatilhos, spawns, rota do Lenin).
    /// As malhas são juntadas por trecho de 32 m e por material (poucos draw calls), salvas num único asset.
    /// </summary>
    public static class Act7CityInfill
    {
        private const float Cell = 1f;
        private const float BandDepth = 24f;
        private const float RouteMargin = 1.6f;
        private const string MeshAsset = "Assets/_Project/Meshes/Act7/Act7Infill.asset";
        private const string MatDir = "Assets/_Project/Materials/Act7";
        private static readonly Rect Region = new Rect(-80f, -200f, 250f, 660f);   // x -80..170, z -200..460

        private enum C : byte { Free, Void, Route, Occupied, Keep }

        public static void Build(Transform envGroup, StringBuilder log)
        {
            var sw = System.Diagnostics.Stopwatch.StartNew();
            Physics.SyncTransforms();
            var pal = Act7PbrFactory.LoadOrBuildPalette();
            var mats = new Act7FavelaBuilder.Materials
            {
                brick = pal.brick, concrete = pal.rawConcrete, tin = pal.corrugatedTin, rooftile = pal.roofTile,
                paints = BuildPaints(pal),
            };
            Act7FavelaBuilder.ResetCache();

            int W = Mathf.CeilToInt(Region.width / Cell), D = Mathf.CeilToInt(Region.height / Cell);
            var g = new C[W, D];
            Vector3 CellPos(int i, int j) => new Vector3(Region.xMin + (i + 0.5f) * Cell, 0f, Region.yMin + (j + 0.5f) * Cell);
            bool In(int i, int j) => i >= 0 && j >= 0 && i < W && j < D;
            Vector2Int ToCell(Vector3 p) => new Vector2Int(Mathf.FloorToInt((p.x - Region.xMin) / Cell), Mathf.FloorToInt((p.z - Region.yMin) / Cell));

            // ---- 1. classificação por raio de cima para baixo
            var hits = new RaycastHit[8];
            int route = 0, occ = 0;
            for (int i = 0; i < W; i++)
                for (int j = 0; j < D; j++)
                {
                    Vector3 p = CellPos(i, j) + Vector3.up * 60f;
                    int n = Physics.RaycastNonAlloc(p, Vector3.down, hits, 70f, ~0, QueryTriggerInteraction.Ignore);
                    if (n == 0) { g[i, j] = C.Void; continue; }
                    RaycastHit top = hits[0];
                    for (int k = 1; k < n; k++) if (hits[k].distance < top.distance) top = hits[k];
                    if (top.collider.name == "ChaoBaseUrbano") { g[i, j] = C.Free; continue; }
                    float h = top.point.y;
                    if (h < 0.75f && top.collider.bounds.size.y < 1.3f) { g[i, j] = C.Route; route++; }
                    else { g[i, j] = C.Occupied; occ++; }
                }
            // adereços sem colisor também ocupam (planta pela caixa do renderer)
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            {
                var b = mr.bounds;
                if (b.max.y < 1.0f || b.size.x > 45f || b.size.z > 45f || b.min.y > 6f) continue;
                if (mr.transform.IsChildOf(envGroup) && mr.name.StartsWith("Infill")) continue;
                var a = ToCell(b.min); var c = ToCell(b.max);
                for (int i = a.x; i <= c.x; i++) for (int j = a.y; j <= c.y; j++)
                        if (In(i, j) && (g[i, j] == C.Free || g[i, j] == C.Void)) g[i, j] = C.Occupied;
            }

            // ---- 2. o que é jogável fica livre (com folga)
            int keep = 0;
            void KeepDisc(Vector3 p, float r)
            {
                var a = ToCell(p - new Vector3(r, 0, r)); var c = ToCell(p + new Vector3(r, 0, r));
                for (int i = a.x; i <= c.x; i++) for (int j = a.y; j <= c.y; j++)
                        if (In(i, j) && g[i, j] != C.Route && g[i, j] != C.Occupied && (CellPos(i, j) - new Vector3(p.x, 0, p.z)).sqrMagnitude <= r * r) { g[i, j] = C.Keep; keep++; }
            }
            void KeepSeg(Vector3 a, Vector3 b, float r)
            {
                int n = Mathf.CeilToInt(Vector3.Distance(a, b) / 0.8f);
                for (int s = 0; s <= n; s++) KeepDisc(Vector3.Lerp(a, b, s / (float)Mathf.Max(1, n)), r);
            }
            foreach (var mb in Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None))
                if (mb is IInteractable) KeepDisc(mb.transform.position, 2.5f);
            foreach (var col in Object.FindObjectsByType<Collider>(FindObjectsSortMode.None))
                if (col.isTrigger && col.bounds.size.x < 60f && col.bounds.size.z < 60f)
                {
                    var b = col.bounds;
                    var a = ToCell(b.min - Vector3.one); var c = ToCell(b.max + Vector3.one);
                    for (int i = a.x; i <= c.x; i++) for (int j = a.y; j <= c.y; j++)
                            if (In(i, j) && (g[i, j] == C.Free || g[i, j] == C.Void)) { g[i, j] = C.Keep; keep++; }
                }
            foreach (var groupName in new[] { "Act7_ZoneSpawns", "Act7_LeninRoutes", "Markers" })
            {
                var grp = GameObject.Find(groupName);
                if (grp == null) continue;
                var pts = grp.GetComponentsInChildren<Transform>(true).Where(t => t != grp.transform).ToList();
                foreach (var t in pts) KeepDisc(t.position, 2.5f);
                // rota de patrulha: segmentos entre waypoints consecutivos do mesmo prefixo
                foreach (var pre in new[] { "Z2_WP", "Z3_WP" })
                {
                    var wps = pts.Where(t => t.name.StartsWith(pre)).OrderBy(t => t.name).ToList();
                    for (int k = 0; k + 1 < wps.Count; k++) KeepSeg(wps[k].position, wps[k + 1].position, 1.6f);
                    if (wps.Count > 2) KeepSeg(wps[wps.Count - 1].position, wps[0].position, 1.6f);
                }
            }

            // ---- 3. distância até a rota (transformada de distância em 2 passadas, guardando a célula de rota mais próxima)
            var dist = new float[W, D];
            var near = new Vector2Int[W, D];
            const float INF = 1e9f;
            for (int i = 0; i < W; i++) for (int j = 0; j < D; j++)
                {
                    bool src = g[i, j] == C.Route || g[i, j] == C.Keep;
                    dist[i, j] = src ? 0f : INF; near[i, j] = src ? new Vector2Int(i, j) : new Vector2Int(-1, -1);
                }
            void Relax(int i, int j, int di, int dj)
            {
                int a = i + di, b = j + dj;
                if (!In(a, b) || near[a, b].x < 0) return;
                var nn = near[a, b];
                float dd = Mathf.Sqrt((nn.x - i) * (nn.x - i) + (nn.y - j) * (nn.y - j));
                if (dd < dist[i, j]) { dist[i, j] = dd; near[i, j] = nn; }
            }
            for (int j = 0; j < D; j++) for (int i = 0; i < W; i++) { Relax(i, j, -1, 0); Relax(i, j, 0, -1); Relax(i, j, -1, -1); Relax(i, j, 1, -1); }
            for (int j = D - 1; j >= 0; j--) for (int i = W - 1; i >= 0; i--) { Relax(i, j, 1, 0); Relax(i, j, 0, 1); Relax(i, j, 1, 1); Relax(i, j, -1, 1); }

            bool Cand(int i, int j) => In(i, j) && (g[i, j] == C.Free || g[i, j] == C.Void) && dist[i, j] * Cell >= RouteMargin && dist[i, j] * Cell <= BandDepth;

            // ---- 4. lotes
            var owner = new int[W, D];
            var cands = new List<Vector2Int>();
            for (int i = 0; i < W; i++) for (int j = 0; j < D; j++) if (Cand(i, j)) cands.Add(new Vector2Int(i, j));
            var rng = new System.Random(2026);
            cands = cands.OrderBy(c => dist[c.x, c.y]).ThenBy(_ => rng.Next()).ToList();
            var lots = new List<(Vector2Int min, Vector2Int max, Vector2Int face, bool front)>();
            foreach (var c in cands)
            {
                if (owner[c.x, c.y] != 0) continue;
                var nr = near[c.x, c.y];
                Vector2Int f = Mathf.Abs(nr.x - c.x) >= Mathf.Abs(nr.y - c.y) ? new Vector2Int(System.Math.Sign(nr.x - c.x), 0) : new Vector2Int(0, System.Math.Sign(nr.y - c.y));
                if (f == Vector2Int.zero) f = new Vector2Int(0, 1);
                Vector2Int l = new Vector2Int(-f.y, f.x);
                bool front = dist[c.x, c.y] * Cell < 4.5f;
                int wT = rng.Next(5, 10), dT = front ? rng.Next(6, 11) : rng.Next(8, 13);
                (Vector2Int, Vector2Int, int) best = (default, default, 0);
                for (int wv = wT; wv >= 3 && best.Item3 == 0; wv--)
                    for (int off = 0; off < wv && best.Item3 == 0; off++)
                        for (int dv = dT; dv >= 3; dv--)
                        {
                            bool ok = true;
                            for (int a = 0; a < wv && ok; a++) for (int b = 0; b < dv && ok; b++)
                                {
                                    var q = c + l * (a - off) - f * b;
                                    if (!Cand(q.x, q.y) || owner[q.x, q.y] != 0) ok = false;
                                }
                            if (!ok) continue;
                            var p0 = c + l * (-off); var p1 = c + l * (wv - 1 - off) - f * (dv - 1);
                            best = (Vector2Int.Min(p0, p1), Vector2Int.Max(p0, p1), wv * dv);
                            break;
                        }
                if (best.Item3 == 0) continue;
                lots.Add((best.Item1, best.Item2, f, front));
                for (int i = best.Item1.x; i <= best.Item2.x; i++) for (int j = best.Item1.y; j <= best.Item2.y; j++) owner[i, j] = lots.Count;
            }

            // ---- 5. casas → peças por trecho de 32 m
            var root = Act7SceneSetup.Group(envGroup, "Infill_PeriferiaUrbana");
            var colRoot = Act7SceneSetup.Group(root, "Infill_Colisores");
            var chunks = new Dictionary<Vector2Int, List<Act7FavelaBuilder.Piece>>();
            void Add(Vector3 worldCenter, Act7FavelaBuilder.Piece pc)
            {
                var key = new Vector2Int(Mathf.FloorToInt(worldCenter.x / 32f), Mathf.FloorToInt(worldCenter.z / 32f));
                if (!chunks.TryGetValue(key, out var list)) chunks[key] = list = new List<Act7FavelaBuilder.Piece>();
                list.Add(pc);
            }
            int houses = 0, rejected = 0, wallsRejected = 0;
            // 2026-12-09: nenhuma casa/muro do preenchimento pode atravessar o que já existe (prédio, sobrado, muro, poste…)
            using var px = new Act7FloatAudit.Proxy();
            var obuf = new Collider[64];
            bool Blocked(Vector3 c, Vector3 half, Quaternion rot)
            {
                int n = px.phys.OverlapBox(c, half, obuf, rot, ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    if (!px.colToIdx.TryGetValue(obuf[k], out int j) || px.items[j] == null) continue;
                    var ob = px.items[j].bounds;
                    if (ob.max.y < 0.45f) continue;                                           // chão, calçada, meio-fio
                    if (ob.size.y < 0.3f && Mathf.Max(ob.size.x, ob.size.z) > 1.5f) continue; // laje/piso
                    return true;
                }
                return false;
            }
            foreach (var lot in lots)
            {
                Vector3 a = CellPos(lot.min.x, lot.min.y) - new Vector3(Cell, 0, Cell) * 0.5f;
                Vector3 b = CellPos(lot.max.x, lot.max.y) + new Vector3(Cell, 0, Cell) * 0.5f;
                Vector3 center = (a + b) * 0.5f;
                Vector3 fwd = new Vector3(lot.face.x, 0f, lot.face.y);
                float wSize = Mathf.Abs(lot.face.x) > 0 ? b.z - a.z : b.x - a.x;
                float dSize = Mathf.Abs(lot.face.x) > 0 ? b.x - a.x : b.z - a.z;
                int floors = lot.front ? 1 + Pick(rng, 0.3, 0.5) : 2 + Pick(rng, 0.25, 0.35, 0.25);
                var house = Act7FavelaBuilder.Build(wSize - 0.04f, dSize - 0.04f, floors, rng, mats, lot.front);
                var M = Matrix4x4.TRS(center, Quaternion.LookRotation(fwd), Vector3.one);
                {
                    var hq = Quaternion.LookRotation(fwd);
                    Vector3 hc = center + hq * house.colliderCenter;
                    Vector3 hh = house.colliderSize * 0.5f - new Vector3(0.15f, 0f, 0.15f);
                    hh.y = Mathf.Max(0.1f, hh.y - 0.35f); hc.y += 0.25f;             // não conta o chão embaixo
                    if (Blocked(hc, hh, hq)) { rejected++; continue; }
                }
                foreach (var pc in house.pieces) Add(center, new Act7FavelaBuilder.Piece { mesh = pc.mesh, mat = pc.mat, m = M * pc.m });
                var cgo = new GameObject("Infill_Casa_" + houses);
                cgo.transform.SetParent(colRoot, false);
                cgo.transform.SetPositionAndRotation(center, Quaternion.LookRotation(fwd));
                var bc = cgo.AddComponent<BoxCollider>(); bc.size = house.colliderSize; bc.center = house.colliderCenter;
                GameObjectUtility.SetStaticEditorFlags(cgo, StaticEditorFlags.NavigationStatic);
                houses++;
            }

            // ---- 6. frestas perto da rota viram muros de tijolo (runs por linha)
            int walls = 0;
            for (int j = 0; j < D; j++)
            {
                int i = 0;
                while (i < W)
                {
                    if (!(Cand(i, j) && owner[i, j] == 0 && dist[i, j] * Cell < 10f)) { i++; continue; }
                    int s = i; while (i < W && Cand(i, j) && owner[i, j] == 0 && dist[i, j] * Cell < 10f) i++;
                    Vector3 p0 = CellPos(s, j), p1 = CellPos(i - 1, j);
                    float len = (i - s) * Cell;
                    Vector3 c = (p0 + p1) * 0.5f + Vector3.up * 1.6f;
                    var size = new Vector3(len, 3.2f, Cell);
                    if (Blocked(c + Vector3.up * 0.2f, size * 0.5f - new Vector3(0.1f, 0.5f, 0.1f), Quaternion.identity)) { wallsRejected++; continue; }
                    Add(c, new Act7FavelaBuilder.Piece { mesh = Act7FavelaBuilder.UnitBox(size, 0.55f), mat = pal.brick, m = Matrix4x4.Translate(c) });
                    var wgo = new GameObject("Infill_Muro");
                    wgo.transform.SetParent(colRoot, false); wgo.transform.position = c;
                    wgo.AddComponent<BoxCollider>().size = size;
                    walls++;
                }
            }

            // ---- 7. chão onde não havia nenhum (depois do fim do chão-base) dentro da faixa
            int voidFix = 0;
            for (int j = 0; j < D; j++)
            {
                int i = 0;
                while (i < W)
                {
                    if (!(g[i, j] == C.Void && dist[i, j] * Cell <= BandDepth + 2f)) { i++; continue; }
                    int s = i; while (i < W && g[i, j] == C.Void && dist[i, j] * Cell <= BandDepth + 2f) i++;
                    Vector3 c = (CellPos(s, j) + CellPos(i - 1, j)) * 0.5f + Vector3.down * 0.15f;
                    var size = new Vector3((i - s) * Cell, 0.3f, Cell);
                    Add(c, new Act7FavelaBuilder.Piece { mesh = Act7FavelaBuilder.UnitBox(size, 0.45f), mat = pal.scrapDirt, m = Matrix4x4.Translate(c) });
                    var fgo = new GameObject("Infill_Chao");
                    fgo.transform.SetParent(colRoot, false); fgo.transform.position = c;
                    fgo.AddComponent<BoxCollider>().size = size;
                    voidFix++;
                }
            }

            // ---- 8. junta por trecho e por material; salva as malhas num asset só
            Directory.CreateDirectory(Path.GetDirectoryName(MeshAsset));
            AssetDatabase.DeleteAsset(MeshAsset);
            Mesh container = null;
            int drawObjs = 0;
            foreach (var kv in chunks)
            {
                foreach (var byMat in kv.Value.GroupBy(p => p.mat))
                {
                    if (byMat.Key == null) continue;
                    var list = byMat.ToList();
                    for (int start = 0, part = 0; start < list.Count; part++)
                    {
                        var ci = new List<CombineInstance>();
                        int verts = 0;
                        while (start < list.Count && verts + list[start].mesh.vertexCount < 400000)
                        {
                            ci.Add(new CombineInstance { mesh = list[start].mesh, transform = list[start].m });
                            verts += list[start].mesh.vertexCount; start++;
                        }
                        var mesh = new Mesh { name = $"Infill_{kv.Key.x}_{kv.Key.y}_{byMat.Key.name}_{part}", indexFormat = IndexFormat.UInt32 };
                        mesh.CombineMeshes(ci.ToArray(), true, true);
                        mesh.RecalculateBounds();
                        if (container == null) { container = mesh; AssetDatabase.CreateAsset(mesh, MeshAsset); }
                        else AssetDatabase.AddObjectToAsset(mesh, container);
                        var go = new GameObject(mesh.name);
                        go.transform.SetParent(root, false);
                        go.AddComponent<MeshFilter>().sharedMesh = mesh;
                        var mr = go.AddComponent<MeshRenderer>();
                        mr.sharedMaterial = byMat.Key; mr.shadowCastingMode = ShadowCastingMode.On;
                        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
                        drawObjs++;
                    }
                }
            }
            AssetDatabase.SaveAssets();
            Physics.SyncTransforms();
            log.AppendLine($"Preenchimento urbano: grade {W}x{D} | rota {route} | ocupado {occ} | protegido {keep} | lotes {lots.Count} → casas {houses} (recusadas por atravessar construção: {rejected}) | muros {walls} (recusados: {wallsRejected}) | chão novo {voidFix} | {drawObjs} malhas juntadas | {sw.Elapsed.TotalSeconds:F1}s");
        }

        /// <summary>
        /// BLOQUEIO SUL (pós-batida): o poste derrubado na colisão caído atravessado na avenida, transformador no chão e
        /// fios energizados soltando faísca no asfalto molhado. Nasce DESLIGADO (o carro da introdução passa por ali);
        /// o diretor liga a partir do despertar. O colisor acompanha o poste e fecha da calçada oeste à leste.
        /// </summary>
        public static GameObject BuildSouthBlockade(Transform envGroup, StringBuilder log)
        {
            var pal = Act7PbrFactory.LoadOrBuildPalette();
            var grp = Act7SceneSetup.Group(envGroup, "BloqueioSul_PosteCaido");
            const float z = -17f;
            float cx = TheDelivery.Act7.Act7CrashCutscene.SampleStreetCenterX(z);
            // quebrado no toco (1,2 m, calçada leste), deitado em diagonal até o meio-fio oeste: atravessa a avenida inteira
            Vector3 basePt = new Vector3(cx + 8.9f, 1.15f, z - 0.9f);
            Vector3 tipPt = new Vector3(cx - 7.2f, 0.18f, z + 2.2f);
            Vector3 dir = (tipPt - basePt).normalized;
            float poleLen = (tipPt - basePt).magnitude;
            var pole = Act7BakedKit.Place(grp, "WoodPowerPole", basePt, 0f, 1f, collider: false, batchStatic: false, customName: "PosteCaido");
            if (pole != null)
            {
                var b = pole.GetComponent<MeshFilter>().sharedMesh.bounds;
                float sc = poleLen / Mathf.Max(0.1f, b.size.y);
                pole.transform.localScale = new Vector3(1f, sc, 1f);
                pole.transform.rotation = Quaternion.FromToRotation(Vector3.up, dir) * Quaternion.Euler(0f, 23f, 0f);
                // a base da malha (centro da face de baixo) vai exatamente no toco
                pole.transform.position = basePt;
                Vector3 foot = pole.transform.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                pole.transform.position += basePt - foot;
                Vector3 head = pole.transform.TransformPoint(new Vector3(b.center.x, b.max.y, b.center.z));
                log.AppendLine($"  poste caído: malha min {b.min} max {b.max} escala {sc:F2} | pé {pole.transform.TransformPoint(new Vector3(b.center.x, b.min.y, b.center.z))} ponta {head}");
            }
            Act7BakedKit.Place(grp, "SignHighVoltage", new Vector3(cx + 6.2f, 0.05f, z - 1.6f), 200f, 1f, collider: false);
            Vector3 top = basePt + dir * poleLen * 0.92f;
            Act7BakedKit.Place(grp, "RubblePile", tipPt + new Vector3(0.3f, -0.18f, 0.4f), 110f, 0.6f, collider: false);
            Act7BakedKit.Place(grp, "RubblePile", new Vector3(basePt.x + 0.6f, 0f, basePt.z - 0.3f), 40f, 0.8f, collider: false);
            var tr = Act7BakedKit.Place(grp, "PoleTransformer", top + new Vector3(0.4f, -0.1f, 1.1f), 0f, 1f, collider: false, batchStatic: false);
            if (tr != null) { tr.transform.rotation = Quaternion.Euler(78f, 35f, 12f); tr.transform.position = new Vector3(tr.transform.position.x, 0.35f, tr.transform.position.z); }
            // toco do poste que ficou de pé, rachado
            Act7PbrFactory.TiledBox(grp, "TocoPoste", new Vector3(cx + 8.9f, 0.6f, z - 0.9f), new Vector3(0.28f, 1.2f, 0.28f), pal.woodPlanks, 1f, 12f, collider: false);

            // fios: do topo caído até o asfalto, com barriga; dois soltam faísca
            var clipBuzz = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/Act7/Act7_LiveWire_BuzzSparks.mp3");
            var sparkMat = AssetDatabase.LoadAssetAtPath<Material>("Packages/com.unity.render-pipelines.universal/Runtime/Materials/ParticlesUnlit.mat");
            Vector3[] ends =
            {
                new Vector3(cx - 2.5f, 0.03f, z + 2.4f), new Vector3(cx + 1.2f, 0.03f, z + 3.6f), new Vector3(cx - 6.0f, 0.03f, z + 1.2f),
                new Vector3(cx + 4.5f, 0.03f, z + 1.6f),
            };
            for (int k = 0; k < ends.Length; k++)
            {
                var w = new GameObject("FioSolto_" + k);
                w.transform.SetParent(grp, false);
                var lr = w.AddComponent<LineRenderer>();
                lr.useWorldSpace = true; lr.widthMultiplier = 0.022f; lr.numCapVertices = 2;
                lr.sharedMaterial = pal.wireCable; lr.shadowCastingMode = ShadowCastingMode.On;
                Vector3 a = top + new Vector3(0f, 0.25f, (k - 1.5f) * 0.25f);
                const int N = 14;
                lr.positionCount = N;
                for (int i = 0; i < N; i++)
                {
                    float t = i / (N - 1f);
                    Vector3 p = Vector3.Lerp(a, ends[k], t);
                    p.y = Mathf.Lerp(a.y, ends[k].y, t * t) + Mathf.Sin(t * Mathf.PI) * 0.15f;
                    p.y = Mathf.Max(0.03f, p.y);
                    lr.SetPosition(i, p);
                }
                if (k > 1) continue;
                var sp = new GameObject("Faisca_" + k);
                sp.transform.SetParent(grp, false); sp.transform.position = ends[k];
                var ps = sp.AddComponent<ParticleSystem>();
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = ps.main; main.loop = false; main.playOnAwake = false;
                main.startLifetime = new ParticleSystem.MinMaxCurve(0.18f, 0.5f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(1.8f, 5.0f);
                main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
                main.startColor = new Color(0.72f, 0.90f, 1f, 1f);
                main.gravityModifier = 1.4f; main.maxParticles = 200;
                var em = ps.emission; em.rateOverTime = 0f;
                var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Hemisphere; sh.radius = 0.2f;
                var pr = sp.GetComponent<ParticleSystemRenderer>(); pr.sharedMaterial = sparkMat; pr.shadowCastingMode = ShadowCastingMode.Off;
                var lg = new GameObject("Clarao"); lg.transform.SetParent(sp.transform, false); lg.transform.localPosition = Vector3.up * 0.45f;
                var l = lg.AddComponent<Light>(); l.type = LightType.Point; l.color = new Color(0.5f, 0.78f, 1f); l.range = 9f; l.intensity = 0.2f; l.shadows = LightShadows.None;
                var au = sp.AddComponent<AudioSource>(); au.clip = clipBuzz; au.loop = true; au.playOnAwake = true; au.spatialBlend = 1f; au.minDistance = 2f; au.maxDistance = 26f;
                sp.AddComponent<TheDelivery.Act7.Act7SparkFlicker>().Init(ps, l, au, 7f);
            }

            // barreira física: da fachada oeste à leste, ao longo do poste (fio vivo no chão molhado — ninguém passa)
            var wall = new GameObject("BarreiraPosteCaido");
            wall.transform.SetParent(grp, false);
            wall.transform.position = new Vector3(cx, 1.5f, z + 0.4f);
            wall.AddComponent<BoxCollider>().size = new Vector3(30f, 3f, 2.2f);
            grp.gameObject.SetActive(false);
            log.AppendLine($"Bloqueio sul pós-batida: poste caído em z={z} (liga no despertar)");
            return grp.gameObject;
        }

        private static int Pick(System.Random rng, params double[] w)
        {
            double r = rng.NextDouble(), acc = 0;
            for (int i = 0; i < w.Length; i++) { acc += w[i]; if (r < acc) return i; }
            return w.Length;
        }

        private static Material[] BuildPaints(Act7PbrFactory.MaterialPalette pal)
        {
            Directory.CreateDirectory(MatDir);
            var tints = new (string n, Color c, Material src)[]
            {
                ("Verde", new Color(0.58f, 0.72f, 0.56f), pal.whitewash),
                ("Azul", new Color(0.52f, 0.64f, 0.78f), pal.whitewash),
                ("Rosa", new Color(0.82f, 0.58f, 0.58f), pal.whitewash),
                ("Amarelo", new Color(0.86f, 0.76f, 0.46f), pal.whitewash),
                ("Salmao", new Color(0.84f, 0.60f, 0.46f), pal.ochrePlaster),
                ("Ocre", Color.white, pal.ochrePlaster),
                ("Caiado", Color.white, pal.whitewash),
                ("Taipa", Color.white, pal.taipaPlaster),
            };
            var list = new List<Material>();
            foreach (var t in tints)
            {
                if (t.src == null) continue;
                string path = $"{MatDir}/Pbr_FavelaPaint_{t.n}.mat";
                var m = AssetDatabase.LoadAssetAtPath<Material>(path);
                if (m == null) { m = new Material(t.src); AssetDatabase.CreateAsset(m, path); }
                else m.CopyPropertiesFromMaterial(t.src);
                Color baseC = t.src.HasProperty("_BaseColor") ? t.src.GetColor("_BaseColor") : Color.white;
                m.SetColor("_BaseColor", baseC * t.c);
                EditorUtility.SetDirty(m);
                list.Add(m);
            }
            return list.ToArray();
        }

        /// <summary>Confere, depois do NavMesh, que as ligações jogáveis entre as zonas continuam existindo.</summary>
        public static void VerifyRoutes(StringBuilder log)
        {
            var pairs = new (string n, Vector3 a, Vector3 b)[]
            {
                ("despertar → beco de entrada", new Vector3(2.05f, 0f, 7.65f), new Vector3(10.5f, 0f, 45.5f)),
                ("beco → oficina do disjuntor", new Vector3(10.5f, 0f, 45.5f), new Vector3(25.75f, 0f, 65.5f)),
                ("viela → travessa", new Vector3(33.5f, 0f, 77.5f), new Vector3(28.5f, 0f, 139f)),
                ("travessa → cortiço", new Vector3(28.5f, 0f, 139f), new Vector3(28.5f, 0f, 150.8f)),
                ("cortiço: patrulha WP1→WP3", new Vector3(77.6f, 0f, 169.3f), new Vector3(34.75f, 0f, 175f)),
                ("cortiço: entrada → janela da moradora", new Vector3(28.5f, 0f, 150.8f), new Vector3(21.6f, 0f, 163.5f)),
                ("cortiço: entrada → pé-de-cabra", new Vector3(28.5f, 0f, 150.8f), new Vector3(76.6f, 0f, 173.0f)),
                ("cortiço: entrada → porta do bar", new Vector3(28.5f, 0f, 150.8f), new Vector3(50f, 0f, 208.5f)),
                ("cortiço: travessa oeste → largo", new Vector3(21.6f, 0f, 190f), new Vector3(34.75f, 0f, 190f)),
                ("ferro-velho: WP4→WP2", new Vector3(50f, 0f, 274f), new Vector3(74f, 0f, 320f)),
                ("avenida → delegacia", new Vector3(50f, 0f, 354f), new Vector3(50f, 0f, 401.5f)),
            };
            var path = new NavMeshPath();
            int bad = 0;
            foreach (var p in pairs)
            {
                bool okA = NavMesh.SamplePosition(p.a, out var ha, 3f, NavMesh.AllAreas);
                bool okB = NavMesh.SamplePosition(p.b, out var hb, 3f, NavMesh.AllAreas);
                string st = okA && okB && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, path) ? path.status.ToString() : "SEM NAVMESH";
                if (st != "PathComplete") bad++;
                log.AppendLine($"  rota [{p.n}]: {st}");
            }
            log.AppendLine($"Verificação de rotas após preenchimento: {(bad == 0 ? "OK" : bad + " PROBLEMA(S)")}");
        }
    }
}
