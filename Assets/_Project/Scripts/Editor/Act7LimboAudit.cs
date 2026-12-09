using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// AUDITORIA DE LIMBO DO ATO 7 — onde o jogador enxerga o "fim do mundo".
    /// Amostra o chão caminhável (NavMesh), e de cada ponto, na altura dos olhos, dispara raios contra a geometria
    /// VISÍVEL (procuradores de MeshRenderer numa cena de física à parte: parede invisível não esconde o vazio).
    ///   - LIMBO: raio horizontal/para baixo que não bate em nada visível em 300 m (vê o vazio / o chão acabando);
    ///   - HORIZONTE: raio levemente para cima sem nada (céu colado no chão, sem silhueta de cidade);
    ///   - BORDA ABERTA: aresta do NavMesh sem nada visível a 3 m para fora (rua que "termina no nada").
    /// Saída: Temp/Act7Audit/report.txt + mapas por trecho (map_N.png, vermelho = limbo, laranja = horizonte, amarelo = borda).
    /// Marcador: Temp/Act7Audit.pending
    /// </summary>
    [InitializeOnLoad]
    public static class Act7LimboAudit
    {
        private const string Marker = "Temp/Act7Audit.pending";
        private const string OutDir = "Temp/Act7Audit";
        private static double next;

        static Act7LimboAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            string arg = File.ReadAllText(Marker).Trim();
            File.Delete(Marker);
            try { Run(arg); }
            catch (System.Exception e) { File.WriteAllText(OutDir + "/report.txt", "ERRO: " + e); Debug.LogException(e); }
        }

        [MenuItem("The Delivery/Ato 7/Auditoria de limbo")]
        public static void RunMenu() => Run("");

        private struct Leak { public Vector3 p; public Vector3 dir; public int kind; }

        public static void Run(string arg)
        {
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir)) File.Delete(f);
            if (SceneManager.GetActiveScene().path != Act7SceneSetup.ScenePath)
                EditorSceneManager.OpenScene(Act7SceneSetup.ScenePath, OpenSceneMode.Single);
            var sb = new StringBuilder();
            var foot = new List<Bounds>();

            // ---- 1. procuradores da geometria visível numa cena de física à parte
            var proxyScene = EditorSceneManager.NewPreviewScene();
            var phys = proxyScene.GetPhysicsScene();
            int proxies = 0;
            Bounds world = new Bounds(Vector3.zero, Vector3.zero); bool wb = false;
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                var mf = mr.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                var mat = mr.sharedMaterial;
                if (mat != null && mat.renderQueue >= 3000) continue;   // transparentes (vidro, chama, fumaça) não escondem o vazio
                var go = new GameObject("p");
                SceneManager.MoveGameObjectToScene(go, proxyScene);
                go.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
                go.transform.localScale = mr.transform.lossyScale;
                var mc = go.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                proxies++;
                foot.Add(mr.bounds);
                if (!wb) { world = mr.bounds; wb = true; } else world.Encapsulate(mr.bounds);
            }
            foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
            {
                var go = new GameObject("t"); SceneManager.MoveGameObjectToScene(go, proxyScene);
                go.transform.position = t.transform.position;
                go.AddComponent<TerrainCollider>().terrainData = t.terrainData; proxies++;
            }
            Physics.SyncTransforms();
            foreach (var probe in new[] { new Vector3(33.5f, 3f, 77.5f), new Vector3(60f, 3f, 20f), new Vector3(50f, 3f, 181f) })
            {
                if (Physics.Raycast(probe, Vector3.down, out var h, 10f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var r = h.collider.GetComponent<Renderer>();
                    var f = h.collider.GetComponent<MeshFilter>();
                    sb.AppendLine($"DIAG chão em {probe}: '{GetPath(h.collider.transform)}' renderer={(r != null ? r.GetType().Name + " en=" + r.enabled + " q=" + (r.sharedMaterial != null ? r.sharedMaterial.renderQueue + " " + r.sharedMaterial.shader.name : "null") : "nenhum")} mesh={(f != null && f.sharedMesh != null ? f.sharedMesh.name + " v" + f.sharedMesh.vertexCount : "nenhuma")} layer={h.collider.gameObject.layer}");
                }
                else sb.AppendLine($"DIAG chão em {probe}: nada");
                sb.AppendLine($"     procurador: {(phys.Raycast(probe, Vector3.down, out var h2, 10f) ? "bate em y=" + h2.point.y.ToString("F2") : "NÃO bate")}");
            }
            sb.AppendLine($"Procuradores visíveis: {proxies} | limites do visual: {world.min:F0} .. {world.max:F0}");

            // ---- 2. chão caminhável
            var tri = NavMesh.CalculateTriangulation();
            var samples = new List<Vector3>();
            var seen = new HashSet<Vector2Int>();
            const float cell = 3.5f;
            void AddSample(Vector3 v)
            {
                var k = new Vector2Int(Mathf.FloorToInt(v.x / cell), Mathf.FloorToInt(v.z / cell));
                if (seen.Add(k)) samples.Add(v);
            }
            for (int i = 0; i < tri.indices.Length; i += 3)
            {
                Vector3 a = tri.vertices[tri.indices[i]], b = tri.vertices[tri.indices[i + 1]], c = tri.vertices[tri.indices[i + 2]];
                AddSample((a + b + c) / 3f);
                // triângulos grandes: amostra o interior também
                float area = Vector3.Cross(b - a, c - a).magnitude * 0.5f;
                int n = Mathf.Min(40, Mathf.CeilToInt(area / (cell * cell)));
                var rnd = new System.Random(i);
                for (int s = 0; s < n; s++)
                {
                    float r1 = (float)rnd.NextDouble(), r2 = (float)rnd.NextDouble();
                    if (r1 + r2 > 1f) { r1 = 1f - r1; r2 = 1f - r2; }
                    AddSample(a + (b - a) * r1 + (c - a) * r2);
                }
            }
            // só o que a Clear alcança: caminho completo no NavMesh a partir do ponto em que ela acorda
            var wake = new Vector3(2.05f, 0.02f, 7.65f);
            var navPath = new NavMeshPath();
            int before = samples.Count;
            // origens: despertar + spawn de cada zona (os portões dos puzzles separam as zonas no NavMesh)
            var seeds = new List<Vector3> { wake, new Vector3(10.5f, 0f, 45.5f), new Vector3(28.5f, 0f, 150.8f), new Vector3(50f, 0f, 265.2f), new Vector3(50f, 0f, 354f), new Vector3(50f, 0f, 401.5f), new Vector3(50f, 0.5f, 418f) };
            var seedHits = new List<Vector3>();
            foreach (var sd in seeds) if (NavMesh.SamplePosition(sd, out var sh0, 4f, NavMesh.AllAreas)) seedHits.Add(sh0.position);
            NavMesh.SamplePosition(wake, out var wakeHit, 4f, NavMesh.AllAreas);
            samples = samples.Where(sp => NavMesh.SamplePosition(sp, out var sh, 1f, NavMesh.AllAreas) && seedHits.Any(o => NavMesh.CalculatePath(o, sh.position, NavMesh.AllAreas, navPath) && navPath.status == NavMeshPathStatus.PathComplete)).ToList();
            sb.AppendLine($"NavMesh: {tri.indices.Length / 3} triângulos, {before} pontos, {samples.Count} alcançáveis a partir do despertar");

            // ---- 3. raios a partir dos olhos
            var leaks = new List<Leak>();
            float[] pitches = { -14f, -5f, -2f, 0f, 3f };
            const int Az = 64;
            foreach (var s in samples)
            {
                Vector3 eye = s + Vector3.up * 1.6f;
                for (int a = 0; a < Az; a++)
                {
                    float yaw = a * 360f / Az;
                    foreach (float pitch in pitches)
                    {
                        Vector3 d = Quaternion.Euler(-pitch, yaw, 0f) * Vector3.forward;
                        if (phys.Raycast(eye, d, out _, 300f)) continue;
                        leaks.Add(new Leak { p = s, dir = d, kind = pitch >= 0f ? 1 : 0 });
                        break;
                    }
                }
            }

            // ---- 4. bordas abertas do NavMesh
            var edgeCount = new Dictionary<(int, int), int>();
            var verts = tri.vertices;
            // solda vértices iguais (a triangulação repete vértices por tile)
            var weld = new Dictionary<Vector3Int, int>(); var map = new int[verts.Length];
            for (int i = 0; i < verts.Length; i++)
            {
                var k = Vector3Int.RoundToInt(verts[i] * 20f);
                if (!weld.TryGetValue(k, out int id)) { id = weld.Count; weld[k] = id; }
                map[i] = id;
            }
            var firstVert = new Dictionary<int, Vector3>();
            for (int i = 0; i < verts.Length; i++) firstVert[map[i]] = verts[i];
            var triOf = new Dictionary<(int, int), int>();
            for (int i = 0; i < tri.indices.Length; i += 3)
                for (int e = 0; e < 3; e++)
                {
                    int u = map[tri.indices[i + e]], v = map[tri.indices[i + (e + 1) % 3]];
                    var key = u < v ? (u, v) : (v, u);
                    edgeCount[key] = edgeCount.TryGetValue(key, out int c) ? c + 1 : 1;
                    triOf[key] = i;
                }
            int open = 0;
            foreach (var kv in edgeCount)
            {
                if (kv.Value != 1) continue;
                Vector3 a = firstVert[kv.Key.Item1], b = firstVert[kv.Key.Item2];
                if ((b - a).magnitude < 0.6f) continue;
                int ti = triOf[kv.Key];
                Vector3 cen = (verts[tri.indices[ti]] + verts[tri.indices[ti + 1]] + verts[tri.indices[ti + 2]]) / 3f;
                Vector3 mid = (a + b) * 0.5f;
                Vector3 outward = Vector3.Cross(b - a, Vector3.up).normalized;
                if (Vector3.Dot(outward, mid - cen) < 0f) outward = -outward;
                // algo visível fecha esta borda? (parede, muro, grade, carro, entulho) a 0,4 m, 1,2 m ou 2 m de altura
                bool closed = false;
                foreach (float h in new[] { 0.4f, 1.2f, 2.0f })
                    if (phys.Raycast(mid + Vector3.up * h - outward * 0.2f, outward, out _, 3.5f)) { closed = true; break; }
                if (closed) continue;
                if (!(NavMesh.SamplePosition(mid, out var eh, 1f, NavMesh.AllAreas) && seedHits.Any(o => NavMesh.CalculatePath(o, eh.position, NavMesh.AllAreas, navPath) && navPath.status == NavMeshPathStatus.PathComplete))) continue;
                // o chão continua lá fora (calçada/terreno) e alguma coisa logo depois fecha a vista? então é borda de NavMesh, não do mundo
                bool groundOut = phys.Raycast(mid + outward * 2.5f + Vector3.up * 1f, Vector3.down, out _, 4f);
                bool farClosed = phys.Raycast(mid + Vector3.up * 1.6f, outward, out _, 60f);
                if (groundOut && farClosed) continue;
                leaks.Add(new Leak { p = mid, dir = outward, kind = groundOut ? 2 : 3 });
                open++;
            }

            EditorSceneManager.ClosePreviewScene(proxyScene);

            // ---- 5. agrupamento e relatório
            int limbo = leaks.Count(l => l.kind == 0), horizon = leaks.Count(l => l.kind == 1);
            sb.AppendLine($"Raios no LIMBO: {limbo} | horizonte vazio: {horizon} | bordas abertas: {open}");
            sb.AppendLine("kinds: 0 = limbo (vê o vazio), 1 = horizonte sem cidade, 2 = borda aberta (chão continua mas nada fecha a vista), 3 = borda sem chão (precipício para o vazio)");
            var clusters = new List<(Vector3 c, int n, int[] kinds, Vector3 dir)>();
            foreach (var grp in leaks.GroupBy(l => new Vector2Int(Mathf.FloorToInt(l.p.x / 12f), Mathf.FloorToInt(l.p.z / 12f))))
            {
                var arr = grp.ToArray();
                Vector3 c = Vector3.zero, d = Vector3.zero;
                foreach (var l in arr) { c += l.p; d += l.dir; }
                c /= arr.Length;
                int[] k = new int[4];
                foreach (var l in arr) k[l.kind]++;
                clusters.Add((c, arr.Length, k, d.normalized));
            }
            foreach (var cl in clusters.OrderBy(x => x.c.z))
            {
                float yaw = Mathf.Atan2(cl.dir.x, cl.dir.z) * Mathf.Rad2Deg;
                sb.AppendLine($"  ({cl.c.x,6:F1}, {cl.c.y,5:F1}, {cl.c.z,6:F1})  limbo {cl.kinds[0],4}  horiz {cl.kinds[1],4}  borda {cl.kinds[2],3}  precip {cl.kinds[3],3}  olhando p/ {Compass(yaw)} ({yaw:F0}°)");
            }

            // pontos de vista para a vistoria em jogo: em cada grupo, o ponto com mais vazamento olhando na direção média dele
            var views = new StringBuilder();
            foreach (var grp in leaks.Where(l => l.kind != 1).GroupBy(l => new Vector2Int(Mathf.FloorToInt(l.p.x / 16f), Mathf.FloorToInt(l.p.z / 16f)))
                                     .OrderByDescending(g => g.Count()).Take(36))
            {
                var best = grp.GroupBy(l => l.p).OrderByDescending(g => g.Count()).First();
                Vector3 d = Vector3.zero; foreach (var l in best) d += l.dir;
                d.y = 0f; if (d.sqrMagnitude < 1e-4f) d = best.First().dir;
                float yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
                Vector3 p0 = best.Key;
                views.AppendLine($"{p0.x:F2};{p0.y:F2};{p0.z:F2};{yaw:F1};{grp.Count()}");
            }
            File.WriteAllText(OutDir + "/views.txt", views.ToString().Replace(',', '.'));

            // ---- 6. mapas de cima
            Bounds nb = new Bounds(samples[0], Vector3.zero);
            foreach (var s in samples) nb.Encapsulate(s);
            nb.Expand(new Vector3(40f, 0f, 40f));
            DrawPlans(nb, leaks, samples, foot, sb);

            File.WriteAllText(OutDir + "/report.txt", sb.ToString());
            Debug.Log("[Act7LimboAudit] concluído\n" + sb);
        }

        private static string GetPath(Transform t) { string s = t.name; while (t.parent != null) { t = t.parent; s = t.name + "/" + s; } return s; }

        private static string Compass(float yaw)
        {
            string[] n = { "N(+Z)", "NE", "L(+X)", "SE", "S(−Z)", "SO", "O(−X)", "NO" };
            int i = Mathf.RoundToInt(((yaw % 360f) + 360f) % 360f / 45f) % 8;
            return n[i];
        }

        /// <summary>Planta desenhada (sem câmera): chão alcançável em azul, plantas dos objetos pela altura, vazamentos.</summary>
        private static void DrawPlans(Bounds nb, List<Leak> leaks, List<Vector3> reach, List<Bounds> foot, StringBuilder sb)
        {
            float tile = Mathf.Max(nb.size.x, 110f);
            int tiles = Mathf.CeilToInt(nb.size.z / tile);
            const int Px = 1400;
            for (int t = 0; t < tiles; t++)
            {
                float x0 = nb.center.x - tile / 2f, z0 = nb.min.z + t * tile;
                var tex = new Texture2D(Px, Px, TextureFormat.RGB24, false);
                var px = new Color32[Px * Px];
                for (int i = 0; i < px.Length; i++) px[i] = new Color32(8, 4, 14, 255);
                float k = Px / tile;
                void Rect(float ax, float az, float bx, float bz, Color32 c, float a)
                {
                    int i0 = Mathf.Max(0, (int)((ax - x0) * k)), i1 = Mathf.Min(Px - 1, (int)((bx - x0) * k));
                    int j0 = Mathf.Max(0, (int)((az - z0) * k)), j1 = Mathf.Min(Px - 1, (int)((bz - z0) * k));
                    for (int j = j0; j <= j1; j++) for (int i = i0; i <= i1; i++)
                        px[j * Px + i] = Color32.Lerp(px[j * Px + i], c, a);
                }
                // chão alcançável
                foreach (var r in reach) Rect(r.x - 1.75f, r.z - 1.75f, r.x + 1.75f, r.z + 1.75f, new Color32(30, 70, 150, 255), 0.6f);
                // plantas: piso (baixo) / adereço / parede-prédio (alto)
                foreach (var b in foot.OrderBy(b => b.max.y))
                {
                    if (b.size.x > 150f || b.size.z > 150f) continue;
                    float h = b.max.y;
                    Color32 c = h < 0.45f ? new Color32(70, 70, 70, 255) : h < 2.6f ? new Color32(150, 110, 60, 255) : h < 6f ? new Color32(190, 190, 190, 255) : new Color32(250, 250, 250, 255);
                    Rect(b.min.x, b.min.z, b.max.x, b.max.z, c, h < 0.45f ? 0.25f : 0.85f);
                }
                foreach (var l in leaks)
                {
                    if (l.kind == 1) continue;
                    Color32 c = l.kind == 0 ? new Color32(255, 0, 0, 255) : l.kind == 2 ? new Color32(255, 230, 0, 255) : new Color32(255, 0, 255, 255);
                    Rect(l.p.x - 0.5f, l.p.z - 0.5f, l.p.x + 0.5f, l.p.z + 0.5f, c, 1f);
                }
                for (float gx = Mathf.Ceil(x0 / 10f) * 10f; gx < x0 + tile; gx += 10f) Rect(gx - 0.08f, z0, gx + 0.08f, z0 + tile, new Color32(255, 255, 255, 255), Mathf.Abs(gx % 50f) < 0.01f ? 0.5f : 0.12f);
                for (float gz = Mathf.Ceil(z0 / 10f) * 10f; gz < z0 + tile; gz += 10f) Rect(x0, gz - 0.08f, x0 + tile, gz + 0.08f, new Color32(255, 255, 255, 255), Mathf.Abs(gz % 50f) < 0.01f ? 0.5f : 0.12f);
                tex.SetPixels32(px); tex.Apply();
                File.WriteAllBytes($"{OutDir}/plan_{t}.png", tex.EncodeToPNG());
                sb.AppendLine($"plan_{t}.png: x {x0:F0}..{x0 + tile:F0}, z {z0:F0}..{z0 + tile:F0} (norte = +Z para cima; linhas fortes em múltiplos de 50 m)");
                Object.DestroyImmediate(tex);
            }
        }

        private static void RenderMaps(Bounds nb, List<Leak> leaks, NavMeshTriangulation tri, StringBuilder sb)
        {
            // trechos quadrados ao longo do eixo mais comprido
            float W = nb.size.x, L = nb.size.z;
            float tile = Mathf.Max(W, 110f);
            int tiles = Mathf.CeilToInt(L / tile);
            const int Px = 1400;
            var camGo = new GameObject("AuditMapCam") { hideFlags = HideFlags.HideAndDontSave };
            var cam = camGo.AddComponent<Camera>();
            cam.orthographic = true; cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = new Color(0.02f, 0.0f, 0.05f);
            cam.nearClipPlane = 0.3f; cam.farClipPlane = 500f;
            var sun = new GameObject("AuditSun") { hideFlags = HideFlags.HideAndDontSave }.AddComponent<Light>();
            sun.type = LightType.Directional; sun.intensity = 2.2f; sun.transform.rotation = Quaternion.Euler(70f, 30f, 0f); sun.shadows = LightShadows.None;
            var ambMode = RenderSettings.ambientMode; var ambCol = RenderSettings.ambientLight; var fog = RenderSettings.fog;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = new Color(0.55f, 0.55f, 0.55f); RenderSettings.fog = false;
            var rt = new RenderTexture(Px, Px, 24, RenderTextureFormat.ARGB32);
            cam.targetTexture = rt;
            try
            {
                for (int t = 0; t < tiles; t++)
                {
                    float z0 = nb.min.z + t * tile;
                    Vector3 c = new Vector3(nb.center.x, 0f, z0 + tile * 0.5f);
                    cam.orthographicSize = tile * 0.5f;
                    cam.transform.SetPositionAndRotation(c + Vector3.up * 200f, Quaternion.Euler(90f, 0f, 0f));
                    cam.Render();
                    RenderTexture.active = rt;
                    var tex = new Texture2D(Px, Px, TextureFormat.RGB24, false);
                    tex.ReadPixels(new Rect(0, 0, Px, Px), 0, 0); tex.Apply();
                    RenderTexture.active = null;
                    Vector2 ToPx(Vector3 w) => new Vector2((w.x - (c.x - tile * 0.5f)) / tile * Px, (w.z - z0) / tile * Px);
                    // contorno do NavMesh (azul claro)
                    for (int i = 0; i < tri.indices.Length; i += 3)
                        for (int e = 0; e < 3; e++)
                            Line(tex, ToPx(tri.vertices[tri.indices[i + e]]), ToPx(tri.vertices[tri.indices[i + (e + 1) % 3]]), new Color(0.3f, 0.7f, 1f), 0.25f);
                    Color[] kc = { Color.red, new Color(1f, 0.55f, 0f), Color.yellow, Color.magenta };
                    foreach (var l in leaks)
                    {
                        Vector2 p = ToPx(l.p);
                        if (p.x < 0 || p.y < 0 || p.x >= Px || p.y >= Px) continue;
                        Line(tex, p, ToPx(l.p + l.dir * (l.kind >= 2 ? 4f : 9f)), kc[l.kind], 0.9f);
                        Dot(tex, p, 3, kc[l.kind]);
                    }
                    // grade de 10 m com rótulos implícitos: linhas a cada 50 m mais fortes
                    for (float gx = Mathf.Ceil((c.x - tile / 2) / 10f) * 10f; gx < c.x + tile / 2; gx += 10f)
                        Line(tex, ToPx(new Vector3(gx, 0, z0)), ToPx(new Vector3(gx, 0, z0 + tile)), Color.white, Mathf.Approximately(gx % 50f, 0f) ? 0.35f : 0.1f);
                    for (float gz = Mathf.Ceil(z0 / 10f) * 10f; gz < z0 + tile; gz += 10f)
                        Line(tex, ToPx(new Vector3(c.x - tile / 2, 0, gz)), ToPx(new Vector3(c.x + tile / 2, 0, gz)), Color.white, Mathf.Approximately(gz % 50f, 0f) ? 0.35f : 0.1f);
                    tex.Apply();
                    File.WriteAllBytes($"{OutDir}/map_{t}.png", tex.EncodeToPNG());
                    sb.AppendLine($"map_{t}.png: x {c.x - tile / 2:F0}..{c.x + tile / 2:F0}, z {z0:F0}..{z0 + tile:F0} (norte = +Z para cima; grade 10 m, forte a cada 50 m)");
                    Object.DestroyImmediate(tex);
                }
            }
            finally
            {
                cam.targetTexture = null; rt.Release();
                Object.DestroyImmediate(camGo); Object.DestroyImmediate(sun.gameObject);
                RenderSettings.ambientMode = ambMode; RenderSettings.ambientLight = ambCol; RenderSettings.fog = fog;
            }
        }

        private static void Dot(Texture2D t, Vector2 p, int r, Color c)
        {
            for (int y = -r; y <= r; y++) for (int x = -r; x <= r; x++)
                    if (x * x + y * y <= r * r) Px(t, (int)p.x + x, (int)p.y + y, c, 1f);
        }

        private static void Line(Texture2D t, Vector2 a, Vector2 b, Color c, float alpha)
        {
            int n = Mathf.CeilToInt((b - a).magnitude) + 1;
            for (int i = 0; i <= n; i++) { Vector2 p = Vector2.Lerp(a, b, i / (float)n); Px(t, (int)p.x, (int)p.y, c, alpha); }
        }

        private static void Px(Texture2D t, int x, int y, Color c, float a)
        {
            if (x < 0 || y < 0 || x >= t.width || y >= t.height) return;
            t.SetPixel(x, y, Color.Lerp(t.GetPixel(x, y), c, a));
        }
    }
}
