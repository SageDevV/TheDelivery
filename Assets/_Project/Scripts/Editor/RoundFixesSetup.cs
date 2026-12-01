using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.FX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// RODADA DE AJUSTES (2026-11-30, 7 itens). Cada passo é pontual numa cena (sem reconstruir nada):
    /// <list type="bullet">
    /// <item>Ato 1: a Marina chega 75 s depois da ligação (Act1Director.marinaArrivalDelay).</item>
    /// <item>Ato 3: o entregador demora mais depois do pedido (Act3Director.waitForDeliveryDelay).</item>
    /// <item>Rua e apartamento: o loop de cidade sem buzina (RoadCityDistantBed) + <see cref="DistantHorns"/>.</item>
    /// <item>Auditoria (só lê): tapete e parapeito do apartamento, gatilho do faxineiro na recepção.</item>
    /// </list>
    /// Marcadores Temp/RoundFixes.pending (aplica) e Temp/RoundAudit.pending (só relatório) → Temp/RoundFixes.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class RoundFixesSetup
    {
        public const float MarinaDelay = 75f, DeliveryDelay = 45f;
        private const string Sfx = "Assets/_Project/SoundEffects/";
        private static double next;
        static RoundFixesSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (File.Exists("Temp/RoundFixes.pending")) { File.Delete("Temp/RoundFixes.pending"); Run(true); }
            else if (File.Exists("Temp/RoundAudit.pending")) { File.Delete("Temp/RoundAudit.pending"); Run(false); }
        };

        private delegate void SceneWork(Scene scene, Transform[] all, StringBuilder log);

        private static void WithScene(string path, bool save, StringBuilder log, SceneWork work)
        {
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(path, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToArray();
                work(scene, all, log);
                if (save) { EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene); }
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static string P(Transform t) => t.parent == null ? t.name : P(t.parent) + "/" + t.name;

        /// <summary>Troca o loop de cidade (com buzina embutida) pelo leito sem buzina, onde quer que ele esteja
        /// referenciado (AudioSource, camada do NightfallSoundscape, AmbientSoundEmitter.loopClip), e põe o
        /// <see cref="DistantHorns"/> no mesmo objeto.</summary>
        private static void Horns(Transform[] all, bool muffled, StringBuilder log, bool apply)
        {
            var oldLoop = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "RoadCityDistant.ogg");
            var bed = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "RoadCityDistantBed.wav");
            var clips = new[] { "HornDistant_01.wav", "HornDistant_02.wav", "RoadCarHorn.mp3" }
                .Select(n => AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + n)).Where(c => c != null).ToArray();
            foreach (var mb in all.SelectMany(t => t.GetComponents<MonoBehaviour>()).Where(m => m != null))
            {
                var so = new SerializedObject(mb);
                var it = so.GetIterator(); bool touched = false;
                while (it.Next(true))
                {
                    if (it.propertyType != SerializedPropertyType.ObjectReference) continue;
                    if (it.objectReferenceValue != oldLoop && it.objectReferenceValue != bed) continue;
                    log.AppendLine($"  loop de cidade em {P(mb.transform)} ({mb.GetType().Name}.{it.propertyPath})");
                    if (apply && it.objectReferenceValue == oldLoop) { it.objectReferenceValue = bed; touched = true; }
                    if (apply) touched = true;
                }
                if (!touched) continue;
                so.ApplyModifiedPropertiesWithoutUndo();
                var h = mb.GetComponent<DistantHorns>(); if (h == null) h = mb.gameObject.AddComponent<DistantHorns>();
                var hs = new SerializedObject(h);
                var arr = hs.FindProperty("clips"); arr.arraySize = clips.Length;
                for (int i = 0; i < clips.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = clips[i];
                hs.FindProperty("muffled").boolValue = muffled;
                hs.ApplyModifiedPropertiesWithoutUndo();
                log.AppendLine($"    -> leito sem buzina + DistantHorns ({clips.Length} clipes, abafado={muffled})");
            }
        }

        public static void Run(bool apply)
        {
            var log = new StringBuilder();
            log.AppendLine(apply ? "== APLICANDO" : "== AUDITORIA");
            WithScene("Assets/Scenes/Cafeteria.unity", apply, log, (sc, all, l) =>
            {
                var d = all.Select(t => t.GetComponent("Act1Director")).FirstOrDefault(c => c != null);
                var so = new SerializedObject(d); var p = so.FindProperty("marinaArrivalDelay");
                l.AppendLine($"Ato 1: marinaArrivalDelay {p.floatValue} s" + (apply ? $" -> {MarinaDelay} s" : ""));
                if (apply) { p.floatValue = MarinaDelay; so.ApplyModifiedPropertiesWithoutUndo(); }
            });
            WithScene("Assets/Scenes/Apartment.unity", apply, log, (sc, all, l) =>
            {
                var d = all.Select(t => t.GetComponent("Act3Director")).FirstOrDefault(c => c != null);
                var so = new SerializedObject(d); var p = so.FindProperty("waitForDeliveryDelay");
                l.AppendLine($"Ato 3: waitForDeliveryDelay {p.floatValue} s" + (apply ? $" -> {DeliveryDelay} s" : ""));
                if (apply) { p.floatValue = DeliveryDelay; so.ApplyModifiedPropertiesWithoutUndo(); }
                l.AppendLine("Apartamento — buzinas:"); Horns(all, true, l, apply);
                var rug = all.FirstOrDefault(t => t.name == "Rug" && t.GetComponent<Renderer>() != null);
                if (rug != null)
                {
                    var rb = rug.GetComponent<Renderer>().bounds;
                    if (Physics.Raycast(new Vector3(rb.center.x, rb.max.y + 0.5f, rb.center.z), Vector3.down, out var fh, 2f, ~0, QueryTriggerInteraction.Ignore)
                        || true)
                    {
                        // o piso da sala: mede ao lado do tapete (o raio no meio pode bater nele mesmo)
                        float floorY = rb.min.y;
                        foreach (var off in new[] { Vector3.right, Vector3.left, Vector3.forward, Vector3.back })
                        {
                            Vector3 o = rb.center + Vector3.Scale(off, rb.extents + Vector3.one * 0.15f); o.y = rb.max.y + 0.5f;
                            if (Physics.Raycast(o, Vector3.down, out var h2, 2f, ~0, QueryTriggerInteraction.Ignore) && !h2.transform.IsChildOf(rug)) { floorY = h2.point.y; break; }
                        }
                        float lift = floorY + 0.003f - rb.min.y;
                        l.AppendLine($"Tapete: base {rb.min.y:0.000}, piso {floorY:0.000} -> sobe {lift * 100f:0.0} cm");
                        if (apply && lift > 0f) { Undo.RecordObject(rug, "rug"); rug.position += Vector3.up * lift; EditorUtility.SetDirty(rug); }
                    }
                }
                l.AppendLine("Em volta do parapeito (-4,0; 5,8; 5,26):");
                var probe = new Bounds(new Vector3(-4.0f, 5.9f, 5.26f), new Vector3(1.2f, 1.6f, 2.2f));
                foreach (var r in all.Select(t => t.GetComponent<Renderer>()).Where(r => r != null && r.bounds.Intersects(probe)))
                    l.AppendLine($"  {P(r.transform)} y=[{r.bounds.min.y:0.000}..{r.bounds.max.y:0.000}] tam={r.bounds.size:F2} pos={r.transform.position:F2} rot={r.transform.eulerAngles:F0} escala={r.transform.localScale:F2}");
                // PARAPEITO DA SACADA (2026-11-30): mureta 1,05 m + corrimão = 1,22 m — no peito da Clear de 1,56 m.
                // Agora o topo do corrimão fica a 0,95 m do piso da sacada; o vidro acima desce junto (sem fresta).
                var floorB = all.FirstOrDefault(t => P(t) == "Surfaces/Floor_Balcony");
                var rail = all.FirstOrDefault(t => P(t) == "Furnishing/Balcony/BalconyRailing");
                var wallB = all.FirstOrDefault(t => P(t) == "_Environment/LivingRoom/Wall" && t.GetComponent<Renderer>() != null &&
                                                    Mathf.Abs(t.position.x + 4.00f) < 0.05f && t.GetComponent<Renderer>().bounds.size.y < 1.3f);
                var glass = all.FirstOrDefault(t => P(t) == "_Environment/LivingRoom/Window" && Mathf.Abs(t.position.x + 4.01f) < 0.05f);
                if (floorB != null && rail != null && wallB != null)
                {
                    float fy = floorB.GetComponent<Renderer>().bounds.max.y;
                    var rb = rail.GetComponent<Renderer>().bounds; float railH = rb.size.y;
                    var wb = wallB.GetComponent<Renderer>().bounds;
                    float targetTop = fy + 0.95f, wallTop = targetTop - railH;
                    l.AppendLine($"Parapeito: piso {fy:0.000}, mureta [{wb.min.y:0.000}..{wb.max.y:0.000}], corrimão topo {rb.max.y:0.000} ({rb.max.y - fy:0.00} m) -> {0.95f:0.00} m");
                    if (apply && wb.max.y > wallTop + 0.01f)
                    {
                        Undo.RecordObjects(new Object[] { wallB, rail }, "parapeito");
                        float k = (wallTop - wb.min.y) / wb.size.y;
                        var ls = wallB.localScale; wallB.localScale = new Vector3(ls.x, ls.y * k, ls.z);
                        wallB.position += Vector3.up * ((wb.min.y + (wallTop - wb.min.y) / 2f) - wb.center.y);
                        rail.position += Vector3.up * (wallTop - rb.min.y);
                        EditorUtility.SetDirty(wallB); EditorUtility.SetDirty(rail);
                        if (glass != null && glass.GetComponent<Renderer>() != null)
                        {
                            var gb = glass.GetComponent<Renderer>().bounds;
                            float newBottom = targetTop, top = gb.max.y;
                            float kg = (top - newBottom) / gb.size.y;
                            Undo.RecordObject(glass, "vidro");
                            var gs = glass.localScale; glass.localScale = new Vector3(gs.x, gs.y * kg, gs.z);
                            glass.position += Vector3.up * ((newBottom + top) / 2f - gb.center.y);
                            EditorUtility.SetDirty(glass);
                        }
                        l.AppendLine($"  -> mureta até {wallTop:0.000}, corrimão até {targetTop:0.000}{(glass != null ? ", vidro desce junto" : "")}");
                    }
                }
                else l.AppendLine($"Parapeito: peças não achadas (piso={floorB != null} corrimão={rail != null} mureta={wallB != null})");
                l.AppendLine("Apartamento — tapete / parapeito (auditoria):");
                foreach (var t in all.Where(t => t.GetComponent<Renderer>() != null &&
                         new[] { "rug", "carpet", "tapete", "mat_", "railing", "rail", "parapeito", "balcony", "sacada", "guard" }.Any(k => t.name.ToLower().Contains(k))))
                {
                    var b = t.GetComponent<Renderer>().bounds;
                    float floor = Physics.Raycast(b.center + Vector3.up * 0.01f, Vector3.down, out var hit, 3f, ~0, QueryTriggerInteraction.Ignore) && !hit.transform.IsChildOf(t) ? hit.point.y : float.NaN;
                    l.AppendLine($"  {P(t)} y=[{b.min.y:0.000}..{b.max.y:0.000}] tam={b.size:F2} pos={t.position:F2} escala={t.localScale:F2} chão_abaixo={floor:0.000}");
                }
            });
            WithScene("Assets/Scenes/Road.unity", apply, log, (sc, all, l) => { l.AppendLine("Rua — buzinas:"); Horns(all, false, l, apply); });
            WithScene("Assets/Scenes/Reception.unity", apply, log, (sc, all, l) =>
            {
                l.AppendLine("Recepção — faxineiro (auditoria):");
                foreach (var t in all.Where(t => t.name.ToLower().Contains("janitor") || t.name.ToLower().Contains("faxin") || t.name.ToLower().Contains("trigger") || t.name.ToLower().Contains("zone")))
                {
                    var col = t.GetComponent<Collider>();
                    l.AppendLine($"  {P(t)} ativo={t.gameObject.activeInHierarchy} pos={t.position:F2} col={(col != null ? $"{col.GetType().Name} trig={col.isTrigger} bounds={col.bounds.size:F2} centro={col.bounds.center:F2}" : "-")} comps=[{string.Join(",", t.GetComponents<Component>().Select(c => c == null ? "MISSING" : c.GetType().Name))}]");
                }
                var d = all.Select(t => t.GetComponent("Act2Director")).FirstOrDefault(c => c != null);
                if (d != null && apply)
                {
                    var dso = new SerializedObject(d); var rr = dso.FindProperty("receptionistZoneRadius");
                    l.AppendLine($"  raio do balcão {rr.floatValue} -> 3"); rr.floatValue = 3f; dso.ApplyModifiedPropertiesWithoutUndo();
                }
                if (d != null)
                {
                    var it = new SerializedObject(d).GetIterator(); it.NextVisible(true);
                    while (it.NextVisible(false))
                        if (it.name.ToLower().Contains("janitor") || it.name.ToLower().Contains("zone") || it.name.ToLower().Contains("radius") || it.name.ToLower().Contains("trigger"))
                            l.AppendLine($"  Act2Director.{it.name} = {(it.propertyType == SerializedPropertyType.ObjectReference ? (it.objectReferenceValue != null ? it.objectReferenceValue.name : "null") : it.propertyType == SerializedPropertyType.Float ? it.floatValue.ToString() : it.propertyType.ToString())}");
                }
            });
            File.WriteAllText("Temp/RoundFixes.txt", log.ToString());
            Debug.Log("[RoundFixes] " + log);
        }
    }
}
