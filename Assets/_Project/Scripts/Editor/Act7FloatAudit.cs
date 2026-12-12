using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// OBJETOS SEM APOIO NO ATO 7 (2026-12-09).
    /// Cada MeshRenderer opaco vira um procurador (MeshCollider) numa cena de física à parte. Dois procuradores
    /// "se apoiam" quando a caixa orientada de um (folga de 3 cm) encosta na malha do outro. A partir do chão
    /// (tudo que desce até y ≤ 0,12 m) marca-se o que está apoiado — encostar em parede ou poste também conta.
    /// O que sobra está solto no ar.
    ///   - <see cref="Run"/>: só relata (Temp/Act7FloatAudit.txt; marcador Temp/Act7FloatAudit.pending).
    ///   - <see cref="Fix"/>: chamado no fim do Act7SceneSetup — encosta cada peça solta na superfície mais
    ///     próxima (parede, poste, telhado, chão), cola janelas acesas na fachada de verdade e apaga o que não
    ///     tem onde ficar (as "luzes da cidade" que eram bolas soltas no céu).
    /// </summary>
    [InitializeOnLoad]
    public static class Act7FloatAudit
    {
        private const string Marker = "Temp/Act7FloatAudit.pending";
        private const string OutFile = "Temp/Act7FloatAudit.txt";
        private static double next;

        static Act7FloatAudit() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (EditorApplication.timeSinceStartup < next) return;
            next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            if (File.Exists(OverlapMarker))
            {
                File.Delete(OverlapMarker);
                try { RunOverlap(); } catch (System.Exception e) { File.WriteAllText(OverlapOut, "ERRO: " + e); Debug.LogException(e); }
                return;
            }
            if (!File.Exists(Marker)) return;
            File.Delete(Marker);
            try { Run(); }
            catch (System.Exception e) { File.WriteAllText(OutFile, "ERRO: " + e); Debug.LogException(e); }
        }

        internal sealed class Proxy : System.IDisposable
        {
            public Scene scene;
            public PhysicsScene phys;
            public readonly List<MeshRenderer> items = new List<MeshRenderer>();
            public readonly List<Collider> cols = new List<Collider>();
            public readonly Dictionary<Collider, int> colToIdx = new Dictionary<Collider, int>();
            public readonly List<Vector3> obbC = new List<Vector3>(), obbH = new List<Vector3>();
            public readonly List<Quaternion> obbR = new List<Quaternion>();

            public Proxy()
            {
                scene = EditorSceneManager.NewPreviewScene();
                phys = scene.GetPhysicsScene();
                foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
                {
                    if (!mr.enabled || !mr.gameObject.activeInHierarchy) continue;
                    var mf = mr.GetComponent<MeshFilter>();
                    if (mf == null || mf.sharedMesh == null) continue;
                    var mat = mr.sharedMaterial;
                    if (mat != null && mat.renderQueue >= 3000) continue;
                    if (mr.bounds.size.magnitude > 400f) continue;   // céu / domo
                    var go = new GameObject("p");
                    SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
                    go.transform.localScale = mr.transform.lossyScale;
                    var mc = go.AddComponent<MeshCollider>();
                    mc.sharedMesh = mf.sharedMesh;
                    colToIdx[mc] = items.Count;
                    items.Add(mr);
                    cols.Add(mc);
                    var lb = mf.sharedMesh.bounds;
                    Vector3 s = mr.transform.lossyScale;
                    obbC.Add(mr.transform.TransformPoint(lb.center));
                    obbH.Add(new Vector3(Mathf.Abs(lb.extents.x * s.x), Mathf.Abs(lb.extents.y * s.y), Mathf.Abs(lb.extents.z * s.z)) + Vector3.one * 0.03f);
                    obbR.Add(mr.transform.rotation);
                }
                foreach (var t in Object.FindObjectsByType<Terrain>(FindObjectsSortMode.None))
                {
                    var go = new GameObject("t"); SceneManager.MoveGameObjectToScene(go, scene);
                    go.transform.position = t.transform.position;
                    go.AddComponent<TerrainCollider>().terrainData = t.terrainData;
                }
                Physics.SyncTransforms();
            }

            public bool[] Supported()
            {
                int n = items.Count;
                var sup = new bool[n];
                var queue = new Queue<int>();
                for (int i = 0; i < n; i++)
                    if (items[i] == null) sup[i] = true;
                    else if (items[i].bounds.min.y <= 0.12f) { sup[i] = true; queue.Enqueue(i); }
                var buf = new Collider[256];
                while (queue.Count > 0)
                {
                    int i = queue.Dequeue();
                    int c = phys.OverlapBox(obbC[i], obbH[i], buf, obbR[i], ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < c; k++)
                        if (colToIdx.TryGetValue(buf[k], out int j) && !sup[j]) { sup[j] = true; queue.Enqueue(j); }
                }
                bool changed = true; int passes = 0;
                while (changed && passes < 12)
                {
                    changed = false; passes++;
                    for (int i = 0; i < n; i++)
                    {
                        if (sup[i]) continue;
                        int c = phys.OverlapBox(obbC[i], obbH[i], buf, obbR[i], ~0, QueryTriggerInteraction.Ignore);
                        for (int k = 0; k < c; k++)
                        {
                            bool isItem = colToIdx.TryGetValue(buf[k], out int j);
                            if ((isItem && j != i && sup[j]) || !isItem) { sup[i] = true; changed = true; break; }
                        }
                    }
                }
                return sup;
            }

            /// <summary>Primeiro acerto do raio que não pertence a <paramref name="self"/>.</summary>
            public bool Ray(Vector3 o, Vector3 d, float len, Transform self, out RaycastHit best)
            {
                best = default;
                var hits = new RaycastHit[32];
                int c = phys.Raycast(o, d, hits, len, ~0, QueryTriggerInteraction.Ignore);
                float bd = float.MaxValue; bool ok = false;
                for (int k = 0; k < c; k++)
                {
                    if (colToIdx.TryGetValue(hits[k].collider, out int j) && self != null && items[j] != null && items[j].transform.IsChildOf(self)) continue;
                    if (hits[k].distance < bd) { bd = hits[k].distance; best = hits[k]; ok = true; }
                }
                return ok;
            }

            public void Sync(Transform t)
            {
                foreach (var mr in t.GetComponentsInChildren<MeshRenderer>())
                {
                    int i = items.IndexOf(mr);
                    if (i < 0) continue;
                    cols[i].transform.SetPositionAndRotation(mr.transform.position, mr.transform.rotation);
                }
                Physics.SyncTransforms();
            }

            public void Dispose() => EditorSceneManager.ClosePreviewScene(scene);
        }

        [MenuItem("The Delivery/Ato 7/Auditoria de objetos sem apoio")]
        public static void Run()
        {
            if (SceneManager.GetActiveScene().path != Act7SceneSetup.ScenePath)
                EditorSceneManager.OpenScene(Act7SceneSetup.ScenePath, OpenSceneMode.Single);
            using var px = new Proxy();
            var sup = px.Supported();
            var sb = new StringBuilder();
            var loose = Enumerable.Range(0, px.items.Count).Where(i => !sup[i]).ToList();
            sb.AppendLine($"Procuradores: {px.items.Count} | sem apoio: {loose.Count}");
            foreach (var grp in loose.GroupBy(i => px.items[i].transform.parent != null ? px.items[i].transform.parent : px.items[i].transform)
                                     .OrderBy(g => g.Min(i => px.items[i].bounds.center.z)))
            {
                var b = px.items[grp.First()].bounds;
                foreach (int i in grp) b.Encapsulate(px.items[i].bounds);
                sb.AppendLine($"{GetPath(grp.Key)} | {grp.Count()} peças | centro {b.center:F2} tam {b.size:F2} | base y {b.min.y:F2}");
                foreach (int i in grp.Take(80)) sb.AppendLine($"    - {px.items[i].name} {px.items[i].bounds.center:F2} tam {px.items[i].bounds.size:F2}");
            }
            File.WriteAllText(OutFile, sb.ToString());
            Debug.Log($"[Act7FloatAudit] {loose.Count} sem apoio — {OutFile}");
        }

        /// <summary>Peça "inteira" de um renderer: sobe enquanto o pai também desenha algo (modelo com filhos).</summary>
        private static Transform PieceOf(Transform t)
        {
            // peça acrescentada por script dentro de um prefab (ex.: transformador no poste) anda sozinha
            while (t.parent != null && t.parent.GetComponent<MeshRenderer>() != null && !PrefabUtility.IsAddedGameObjectOverride(t.gameObject)) t = t.parent;
            return t;
        }

        public static void Fix(StringBuilder log)
        {
            int removed = 0, windows = 0, snapped = 0, beacons = 0;
            var left = new List<string>();

            // 1. bolas de luz soltas no céu: não há como apoiar — fora
            foreach (var mr in Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (mr != null && mr.name.StartsWith("LuzCidade_")) { Object.DestroyImmediate(mr.gameObject); removed++; }
            Physics.SyncTransforms();

            using var px = new Proxy();

            // 2. janelas acesas: coladas na fachada que estiver atrás delas (ou apagadas se não houver)
            var windowNames = new HashSet<string> { "JanelaNoturnaAcesa", "JanelaSkyline" };
            foreach (var mr in px.items.ToList())
            {
                if (mr == null || !windowNames.Contains(mr.name)) continue;
                var t = mr.transform;
                // o quad aparece pelo -Z local: a parede fica no +forward
                Vector3 f = t.forward;
                if (px.Ray(t.position - f * 1.5f, f, 14f, t, out var h) && Mathf.Abs(h.normal.y) < 0.5f)
                {
                    t.rotation = Quaternion.LookRotation(-h.normal, Vector3.up);
                    t.position = h.point + h.normal * 0.02f;
                    px.Sync(t); windows++;
                }
                else { px.cols[px.items.IndexOf(mr)].enabled = false; Object.DestroyImmediate(t.gameObject); removed++; }
            }

            // 3. balizas de aviação: sentadas no telhado
            foreach (var mr in px.items.ToList())
            {
                if (mr == null || mr.name != "BalizaAviacao") continue;
                var t = mr.transform;
                if (px.Ray(t.position + Vector3.up * 3f, Vector3.down, 30f, t, out var h))
                {
                    t.position = new Vector3(t.position.x, h.point.y + mr.bounds.extents.y * 0.85f, t.position.z);
                    px.Sync(t); beacons++;
                }
            }

            // 4. o resto: encosta na superfície mais próxima (parede/poste de lado, ou o que estiver embaixo)
            var sup = px.Supported();
            var done = new HashSet<Transform>();
            for (int i = 0; i < px.items.Count; i++)
            {
                if (sup[i] || px.items[i] == null) continue;
                var piece = PieceOf(px.items[i].transform);
                if (!done.Add(piece)) continue;
                if (!GetPath(piece).Contains("/Environment/")) continue;
                var rs = piece.GetComponentsInChildren<MeshRenderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);

                Vector3[] dirs = { Vector3.down, Vector3.left, Vector3.right, Vector3.forward, Vector3.back };
                float bestGap = float.MaxValue; Vector3 bestDir = Vector3.zero;
                foreach (var d in dirs)
                {
                    float ext = Mathf.Abs(d.x) * b.extents.x + Mathf.Abs(d.y) * b.extents.y + Mathf.Abs(d.z) * b.extents.z;
                    // raios do centro e de dois pontos deslocados (a peça pode ficar ao lado de um poste fino)
                    Vector3 side = Vector3.Cross(d, Mathf.Abs(d.y) > 0.5f ? Vector3.right : Vector3.up).normalized;
                    float sideExt = Mathf.Abs(side.x) * b.extents.x + Mathf.Abs(side.y) * b.extents.y + Mathf.Abs(side.z) * b.extents.z;
                    foreach (float s in new[] { 0f, -0.6f, 0.6f })
                    {
                        Vector3 o = b.center + side * (s * sideExt);
                        if (!px.Ray(o, d, ext + (d.y < 0f ? 12f : 1.6f), piece, out var h)) continue;
                        float gap = h.distance - ext;
                        // de lado, só serve superfície vertical; embaixo, só superfície de pisar
                        if (d.y < 0f ? h.normal.y < 0.6f : Mathf.Abs(h.normal.y) > 0.5f) continue;
                        // peça alta (luminária, placa de parede) prefere a parede ao chão lá embaixo
                        if (d.y < 0f && b.min.y > 1.0f && gap > 0.6f) continue;   // nunca derruba luminária/placa de parede no chão
                        if (gap < bestGap) { bestGap = gap; bestDir = d; }
                    }
                }
                if (bestDir == Vector3.zero || bestGap < -0.05f) { left.Add($"{GetPath(piece)} {b.center:F2}"); continue; }
                piece.position += bestDir * Mathf.Max(0f, bestGap - 0.004f);
                px.Sync(piece); snapped++;
                log.AppendLine($"  apoio: {GetPath(piece)} {b.center:F2} → {(bestDir.y < 0 ? "desceu" : "encostou")} {bestGap:F2} m");
            }

            var supAfter = px.Supported();
            int still = supAfter.Count(s => !s);
            log.AppendLine($"Objetos sem apoio: {removed} removidos, {windows} janelas coladas na fachada, {beacons} balizas no telhado, {snapped} peças encostadas | restam {still} renderers soltos");
            foreach (var l in left.Take(30)) log.AppendLine("  sem superfície por perto: " + l);
        }


        /// <summary>
        /// Vegetação dentro de estrutura (2026-12-09): árvore cujo TRONCO atravessa qualquer coisa (casa, prédio, muro,
        /// grade) ou cuja COPA entra num prédio/casa é removida; arbusto/capim com o pé dentro de construção também.
        /// </summary>
        /// <summary>
        /// 2026-12-10: assenta toda vegetação (Veg_*) no chão pelo LOD0 — o que se vê. O LOD1 das moitas desce abaixo do
        /// pivô, então quem nivelava pela caixa inteira erguia a planta e o LOD0 ficava flutuando (moitas da viela alagada).
        /// </summary>
        public static void GroundVegetation(StringBuilder log)
        {
            var roots = new List<GameObject>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (src != null && src.name.StartsWith("Veg_")) roots.Add(t.gameObject);
            }
            int fixedN = 0;
            using (var px = new Proxy())
            {
                foreach (var go in roots)
                {
                    var b = Act7SceneSetup.ComputeBounds(go);
                    if (b.size.sqrMagnitude < 1e-4f) continue;
                    Vector3 c = new Vector3(go.transform.position.x, b.max.y + 0.5f, go.transform.position.z);
                    if (!px.Ray(c, Vector3.down, b.size.y + 40f, go.transform, out var hit)) continue;
                    if (hit.normal.y < 0.6f) continue;
                    float sink = Mathf.Min(0.06f, b.size.y * 0.04f);        // raiz enterrada um tico, sem fresta
                    float dy = (hit.point.y - sink) - b.min.y;
                    if (Mathf.Abs(dy) < 0.04f) continue;
                    if (dy < -1.5f || dy > 0.6f) continue;                 // fora disso o raio pegou outra coisa (fio, beiral): não mexe
                    go.transform.position += Vector3.up * dy;
                    px.Sync(go.transform);
                    fixedN++;
                    if (Mathf.Abs(dy) > 0.15f) log.AppendLine($"  vegetação assentada no chão: {GetPath(go.transform)} Δy {dy:+0.00;-0.00}");
                }
            }
            log.AppendLine($"Vegetação assentada pelo LOD0: {fixedN} de {roots.Count}");
        }

        public static void RemoveVegetationInsideStructures(StringBuilder log)
        {
            var roots = new List<GameObject>();
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                if (!PrefabUtility.IsOutermostPrefabInstanceRoot(t.gameObject)) continue;
                var src = PrefabUtility.GetCorrespondingObjectFromSource(t.gameObject);
                if (src != null && src.name.StartsWith("Veg_")) roots.Add(t.gameObject);
            }
            if (roots.Count == 0) { log.AppendLine("Vegetação: nenhuma"); return; }
            var vegRenderers = new HashSet<MeshRenderer>(roots.SelectMany(r => r.GetComponentsInChildren<MeshRenderer>()));
            int removedTrees = 0, removedSmall = 0, replanted = 0;
            using (var px = new Proxy())
            {
                var buf = new Collider[128];
                bool Hits(Vector3 c, Vector3 h, bool bigOnly)
                {
                    int n = px.phys.OverlapBox(c, h, buf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                    for (int k = 0; k < n; k++)
                    {
                        if (!px.colToIdx.TryGetValue(buf[k], out int j)) continue;   // terreno
                        var mr = px.items[j];
                        if (mr == null || vegRenderers.Contains(mr)) continue;
                        var bs = mr.bounds.size;
                        if (bs.y < 0.25f && mr.bounds.max.y < 0.35f) continue;        // piso, calçada, meio-fio
                        if (bigOnly && Mathf.Max(bs.x, bs.z) < 1.5f) continue;       // copa pode passar por cima de poste/fio
                        if (bigOnly && bs.y < 2.0f && mr.bounds.max.y < 2.6f) continue;   // muro baixo/grade: copa passa por cima
                        return true;
                    }
                    return false;
                }
                foreach (var go in roots)
                {
                    var rs = go.GetComponentsInChildren<MeshRenderer>();
                    if (rs.Length == 0) continue;
                    Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    Vector3 p = go.transform.position;
                    bool tree = b.size.y > 2.5f;
                    Vector3 crownOff = b.center - p;
                    // copa: miolo (60%) da caixa, na escala s; tronco: coluna fina no pé
                    bool BadAt(Vector3 cp, float s) => tree
                        ? Hits(new Vector3(cp.x, cp.y + 1.4f * s, cp.z), new Vector3(0.22f, 1.0f * s, 0.22f), false)
                          || Hits(cp + crownOff * s + Vector3.up * b.extents.y * 0.2f * s, Vector3.Scale(b.extents, new Vector3(0.6f, 0.45f, 0.6f)) * s, true)
                        : Hits(new Vector3(cp.x, cp.y + 0.35f, cp.z), new Vector3(0.12f, 0.2f, 0.12f), true);
                    if (!BadAt(p, 1f)) continue;
                    // replanta no lugar livre mais próximo (calçada/quintal, fora da pista); se a copa não couber, a árvore
                    // fica menor (muda mais nova) antes de desistir
                    bool moved = false;
                    bool avenue = GetPath(go.transform).Contains("/ArquiteturaUrbana");
                    foreach (float s in tree ? new[] { 1f, 0.8f, 0.65f, 0.5f } : new[] { 1f })
                    {
                        if (moved) break;
                        for (float rad = 0f; rad <= 4.81f && !moved; rad += 0.8f)
                            for (int a = 0; a < (rad == 0f ? 1 : 16) && !moved; a++)
                            {
                                float ang = a * Mathf.PI / 8f;
                                Vector3 c = p + new Vector3(Mathf.Cos(ang), 0f, Mathf.Sin(ang)) * rad;
                                if (avenue && Mathf.Abs(c.x - TheDelivery.Act7.Act7CrashCutscene.SampleStreetCenterX(c.z)) < 6.0f) continue;
                                if (!px.Ray(c + Vector3.up * 30f, Vector3.down, 40f, go.transform, out var gh) || gh.point.y > 0.4f || gh.normal.y < 0.8f) continue;
                                Vector3 cp = new Vector3(c.x, gh.point.y, c.z);
                                if (BadAt(cp, s)) continue;
                                go.transform.position = cp;
                                go.transform.localScale *= s;
                                px.Sync(go.transform);
                                moved = true;
                                log.AppendLine($"  vegetação ajustada fora da estrutura: {GetPath(go.transform)} {p:F1} → {cp:F1} escala ×{s:F2}");
                            }
                    }
                    if (moved) { replanted++; continue; }
                    log.AppendLine($"  vegetação dentro de estrutura removida: {GetPath(go.transform)} {p:F1}");
                    foreach (var r in rs) { int j = px.items.IndexOf(r); if (j >= 0) px.cols[j].enabled = false; }
                    Object.DestroyImmediate(go);
                    if (tree) removedTrees++; else removedSmall++;
                }
            }
            log.AppendLine($"Vegetação dentro de estrutura: {replanted} replantadas, {removedTrees} árvores e {removedSmall} plantas pequenas removidas (de {roots.Count})");
        }

        // ===================================================================== SOBREPOSIÇÕES (2026-12-09)

        private const string OverlapMarker = "Temp/Act7OverlapAudit.pending";
        private const string OverlapOut = "Temp/Act7OverlapAudit.txt";

        /// <summary>Peça "placeável": raiz do prefab instanciado, ou o próprio objeto (primitiva/malha assada).</summary>
        private static Transform PieceKey(Transform t)
        {
            var root = PrefabUtility.GetOutermostPrefabInstanceRoot(t.gameObject);
            if (root != null && !PrefabUtility.IsAddedGameObjectOverride(t.gameObject)) return root.transform;
            return PieceOf(t);
        }

        private static bool IsPrefabPiece(Transform k) => PrefabUtility.IsOutermostPrefabInstanceRoot(k.gameObject);

        public struct OverlapPair { public Transform a, b; public Bounds ba, bb; public float depth; }

        /// <summary>
        /// Pares de peças que se atravessam: o MIOLO de uma (caixa orientada com 60% das medidas de cada renderer)
        /// é cortado pela superfície de outra. Encostar não conta (o miolo fica longe das faces).
        /// Peça grande (> 6 m) só é comparada com outra grande (prédio × prédio); pisos/asfalto não entram.
        /// </summary>
        private static List<OverlapPair> FindOverlaps(Proxy px)
        {
            var keyOf = new Transform[px.items.Count];
            for (int i = 0; i < px.items.Count; i++) keyOf[i] = px.items[i] != null ? PieceKey(px.items[i].transform) : null;
            var pieceBounds = new Dictionary<Transform, Bounds>();
            for (int i = 0; i < px.items.Count; i++)
            {
                if (keyOf[i] == null) continue;
                var bb = px.items[i].bounds;
                if (pieceBounds.TryGetValue(keyOf[i], out var e)) { e.Encapsulate(bb); pieceBounds[keyOf[i]] = e; } else pieceBounds[keyOf[i]] = bb;
            }
            bool Flat(Bounds b) => b.size.y < 0.3f && Mathf.Max(b.size.x, b.size.z) > 1.5f;
            bool Big(Bounds b) => Mathf.Max(b.size.x, b.size.z) > 6f;
            var pairs = new Dictionary<(Transform, Transform), OverlapPair>();
            var buf = new Collider[256];
            for (int i = 0; i < px.items.Count; i++)
            {
                var ka = keyOf[i];
                if (ka == null || !GetPath(ka).Contains("/Environment/")) continue;
                var pa = pieceBounds[ka];
                if (Flat(pa) || pa.size.magnitude > 120f) continue;
                if (ka.name.StartsWith("Infill_")) continue;   // malha juntada do preenchimento: cada casa já foi testada ao nascer
                Vector3 h = px.obbH[i] - Vector3.one * 0.03f;
                Vector3 core = h * 0.6f;
                if (core.x < 0.02f || core.y < 0.02f || core.z < 0.02f) continue;   // quad/decal: sem miolo
                int n = px.phys.OverlapBox(px.obbC[i], core, buf, px.obbR[i], ~0, QueryTriggerInteraction.Ignore);
                for (int k = 0; k < n; k++)
                {
                    if (!px.colToIdx.TryGetValue(buf[k], out int j) || keyOf[j] == null) continue;
                    var kb = keyOf[j];
                    if (kb == ka) continue;
                    if (!GetPath(kb).Contains("/Environment/")) continue;
                    var pb = pieceBounds[kb];
                    if (Flat(pb) || px.items[j].bounds.size.y < 0.3f && px.items[j].bounds.max.y < 0.4f) continue;
                    if (Big(pa) != Big(pb) && Big(pa)) continue;          // prédio só contra prédio (o que está dentro dele é o interior)
                    if (Big(pa) && Big(pb) && (pa.size.y < 2.5f || pb.size.y < 2.5f)) continue;
                    // partes de uma mesma construção procedural (caixas irmãs) se cruzam de propósito
                    if (!IsPrefabPiece(ka) && !IsPrefabPiece(kb) && ka.parent == kb.parent && !Big(pa) && !Big(pb)) continue;
                    var key = ka.GetInstanceID() < kb.GetInstanceID() ? (ka, kb) : (kb, ka);
                    if (!pairs.ContainsKey(key)) pairs[key] = new OverlapPair { a = key.Item1, b = key.Item2, ba = pieceBounds[key.Item1], bb = pieceBounds[key.Item2] };
                }
            }
            return pairs.Values.ToList();
        }

        private static string PieceName(Transform k)
        {
            var src = PrefabUtility.GetCorrespondingObjectFromSource(k.gameObject);
            return src != null && src.name != k.name ? $"{k.name}[{src.name}]" : k.name;
        }

        [MenuItem("The Delivery/Ato 7/Auditoria de sobreposições")]
        public static void RunOverlap()
        {
            if (SceneManager.GetActiveScene().path != Act7SceneSetup.ScenePath)
                EditorSceneManager.OpenScene(Act7SceneSetup.ScenePath, OpenSceneMode.Single);
            using var px = new Proxy();
            var pairs = FindOverlaps(px);
            var sb = new StringBuilder();
            sb.AppendLine($"Pares sobrepostos: {pairs.Count}");
            foreach (var p in pairs.OrderBy(p => p.ba.center.z))
                sb.AppendLine($"{GetPath(p.a.parent)} :: {PieceName(p.a)} tam {p.ba.size:F1} @ {p.ba.center:F1}  ×  {GetPath(p.b.parent)} :: {PieceName(p.b)} tam {p.bb.size:F1} @ {p.bb.center:F1}");
            File.WriteAllText(OverlapOut, sb.ToString());
        }

        /// <summary>Peça que pode ser deslocada para desfazer sobreposição: adereço do kit assado ou vegetação, sem script.</summary>
        private static bool Movable(Transform k)
        {
            if (k.GetComponentsInParent<MonoBehaviour>(true).Length > 0 || k.GetComponentsInChildren<MonoBehaviour>(true).Length > 0) return false;
            string n = k.name;
            if (n.StartsWith("Tapume") || n.StartsWith("Grade") || n.StartsWith("Cerca") || n.StartsWith("Infill")) return false;
            // portas, batentes, portões, janelas e edifícios fazem parte da construção: nunca se mexem
            foreach (var t in k.GetComponentsInParent<Transform>(true))
                if (!t.name.StartsWith("Zona") && !t.name.StartsWith("Act7_"))
                foreach (var bad in new[] { "Porta", "Door", "Batente", "Frame", "Leaf", "Portao", "Gate", "Shutter", "Janela", "Window", "Edificio", "Delegacia", "Assembly" })
                    if (t.name.Contains(bad)) return false;
            var rb = k.GetComponentsInChildren<MeshRenderer>();
            if (rb.Length > 0) { Bounds bb = rb[0].bounds; foreach (var r in rb) bb.Encapsulate(r.bounds); if (Mathf.Max(bb.size.x, bb.size.z) > 12f) return false; }
            var src = PrefabUtility.GetCorrespondingObjectFromSource(k.gameObject);
            if (src != null && src.name.StartsWith("Veg_Mata")) return false;   // árvores: passada própria (replanta)
            if (src != null && src.name.StartsWith("Veg_")) return true;
            var mf = k.GetComponent<MeshFilter>();
            return mf != null && Act7BakedKit.IsKitMesh(mf.sharedMesh);
        }

        /// <summary>
        /// Desfaz sobreposições (2026-12-09): cada peça móvel que atravessa outra é empurrada na horizontal pelo menor
        /// caminho (penetração do casco convexo contra a malha da outra) até não encostar mais. Se precisar andar mais que
        /// o limite (adereço 1,5 m; casa 3,5 m), sai da cena. Paredes, muros, prédios e peças com script não se mexem.
        /// </summary>
        public static void ResolveOverlaps(StringBuilder log, string stage)
        {
            int moved = 0, removed = 0, kept = 0;
            using (var px = new Proxy())
            {
                var pairs = FindOverlaps(px);
                var targets = new Dictionary<Transform, HashSet<Transform>>();
                void AddT(Transform m, Transform o) { if (!targets.TryGetValue(m, out var s)) targets[m] = s = new HashSet<Transform>(); s.Add(o); }
                foreach (var p in pairs)
                {
                    bool ma = Movable(p.a), mb = Movable(p.b);
                    if (ma && mb) { if (p.ba.size.sqrMagnitude <= p.bb.size.sqrMagnitude) AddT(p.a, p.b); else AddT(p.b, p.a); }
                    else if (ma) AddT(p.a, p.b);
                    else if (mb) AddT(p.b, p.a);
                    else kept++;
                }
                var buf = new Collider[128];
                foreach (var kv in targets.OrderBy(k => k.Key.GetComponentsInChildren<MeshRenderer>().Sum(r => r.bounds.size.sqrMagnitude)))
                {
                    var piece = kv.Key;
                    if (piece == null) continue;
                    var rs = piece.GetComponentsInChildren<MeshRenderer>();
                    if (rs.Length == 0) continue;
                    // casco convexo provisório de cada renderer da peça, na cena de física à parte
                    var hulls = new List<(MeshCollider c, MeshRenderer r)>();
                    foreach (var r in rs)
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        if (mf == null || mf.sharedMesh == null) continue;
                        var go = new GameObject("hull"); SceneManager.MoveGameObjectToScene(go, px.scene);
                        go.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
                        go.transform.localScale = r.transform.lossyScale;
                        var mc = go.AddComponent<MeshCollider>();
                        try { mc.convex = true; mc.sharedMesh = mf.sharedMesh; } catch { }
                        hulls.Add((mc, r));
                        int ii = px.items.IndexOf(r); if (ii >= 0) px.cols[ii].enabled = false;   // não empurra contra si mesma
                    }
                    Physics.SyncTransforms();
                    Bounds b0 = rs[0].bounds; foreach (var r in rs) b0.Encapsulate(r.bounds);
                    bool big = Mathf.Max(b0.size.x, b0.size.z) > 3.5f;
                    float limit = big ? 3.5f : 1.5f;
                    Vector3 total = Vector3.zero; bool clear = false;
                    for (int it = 0; it < 10; it++)
                    {
                        Vector3 push = Vector3.zero; float worst = 0f;
                        foreach (var (mc, r) in hulls)
                        {
                            Bounds rb = r.bounds; rb.center += total;
                            int n = px.phys.OverlapBox(rb.center, rb.extents + Vector3.one * 0.02f, buf, Quaternion.identity, ~0, QueryTriggerInteraction.Ignore);
                            for (int k = 0; k < n; k++)
                            {
                                var oc = buf[k];
                                if (!oc.enabled || hulls.Any(h => h.c == oc)) continue;
                                if (!px.colToIdx.TryGetValue(oc, out int j) || px.items[j] == null) continue;
                                var ob = px.items[j].bounds;
                                if (ob.size.y < 0.3f && ob.max.y < 0.4f) continue;       // chão/calçada
                                if (ob.size.y < 0.3f && Mathf.Max(ob.size.x, ob.size.z) > 1.5f) continue;
                                if (!Physics.ComputePenetration(mc, mc.transform.position + total, mc.transform.rotation, oc, oc.transform.position, oc.transform.rotation, out var dir, out var dist)) continue;
                                if (dist < 0.02f) continue;
                                Vector3 h = new Vector3(dir.x, 0f, dir.z);
                                if (h.sqrMagnitude < 0.04f) continue;                  // só por cima/baixo: apoio, não atravessa
                                h.Normalize();
                                float d = dist / Mathf.Max(0.2f, Vector3.Dot(h, dir));
                                if (d > worst) { worst = d; push = h * (d + 0.01f); }
                            }
                        }
                        if (worst <= 0f) { clear = true; break; }
                        total += push;
                        if (total.magnitude > limit) break;
                    }
                    foreach (var (mc, _) in hulls) Object.DestroyImmediate(mc.gameObject);
                    if (clear && total.magnitude <= limit)
                    {
                        if (total.sqrMagnitude > 0f)
                        {
                            piece.position += total; px.Sync(piece); moved++;
                            log.AppendLine($"  [{stage}] sobreposição desfeita: {GetPath(piece)} deslocada {total.magnitude:F2} m ({total.x:F2}, {total.z:F2})");
                        }
                        foreach (var r in rs) { int ii = px.items.IndexOf(r); if (ii >= 0) px.cols[ii].enabled = true; }
                    }
                    else if (big && stage == "final")
                    {
                        // depois do preenchimento uma casa removida abriria buraco (limbo): fica e é relatada
                        log.AppendLine($"  [{stage}] sobreposição sem saída (casa mantida): {GetPath(piece)} @ {b0.center:F1}");
                        foreach (var r in rs) { int ii = px.items.IndexOf(r); if (ii >= 0) px.cols[ii].enabled = true; }
                    }
                    else
                    {
                        log.AppendLine($"  [{stage}] sobreposição sem saída, removida: {GetPath(piece)} @ {b0.center:F1}");
                        Object.DestroyImmediate(piece.gameObject); removed++;
                    }
                    Physics.SyncTransforms();
                }
            }
            log.AppendLine($"Sobreposições [{stage}]: {moved} peças deslocadas, {removed} removidas, {kept} pares fixos ignorados (junta de muro, porta no batente…)");
        }
        private static string GetPath(Transform t)
        {
            var parts = new List<string>();
            for (var x = t; x != null; x = x.parent) parts.Add(x.name);
            parts.Reverse();
            return string.Join("/", parts);
        }
    }
}
