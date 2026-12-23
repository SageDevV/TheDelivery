using System.Globalization;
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
    /// Fotos do ESTUDO da Cafeteria no Editor (2026-12-22, só leitura: não salva a cena). Temp/CafeStudyShots.pending,
    /// uma linha por foto: "px py pz|rx ry rz|fov ou o&lt;tamanho&gt;|saida.png|luz extra 0..1|virada 0..1".
    /// Mostra o caderno de leitura e o da Marina (e esconde o da mesa) só durante as fotos; lista em
    /// Temp/CafeStudyShots.txt o que está sobre a mesa da Clear (caixas).
    /// </summary>
    [InitializeOnLoad]
    public static class CafeStudyShots
    {
        private const string Marker = "Temp/CafeStudyShots.pending";
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";

        static CafeStudyShots() => EditorApplication.update += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists(Marker)) return;
            var lines = File.ReadAllLines(Marker); File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(lines, log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/CafeStudyShots.txt", log.ToString());
        };

        private static float F(string s) => float.Parse(s.Trim(), CultureInfo.InvariantCulture);
        private static Vector3 V(string s)
        {
            var p = s.Trim().Split(' ').Where(x => x.Length > 0).Select(F).ToArray();
            return new Vector3(p[0], p[1], p[2]);
        }
        private static string B(Bounds b) => $"min ({b.min.x:0.000}, {b.min.y:0.000}, {b.min.z:0.000}) max ({b.max.x:0.000}, {b.max.y:0.000}, {b.max.z:0.000})";

        private static void Run(string[] lines, StringBuilder log)
        {
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
            Transform Find(string n) => all.FirstOrDefault(t => t.name == n);
            var read = Find("StudyNotesReading"); var mn = Find("MarinaNotesStudy"); var sheet = Find("FlipSheet");
            var tableNotes = all.FirstOrDefault(t => t.name == "StudyNotes" && t.parent != null && t.parent.name == "Tables");
            var session = read != null ? read.GetComponentInParent<TheDelivery.Narrative.CafeStudySession>(true) : null;
            float flipAngle = 180f;
            if (session != null) flipAngle = new SerializedObject(session).FindProperty("flipAngle").floatValue;
            bool readWas = read != null && read.gameObject.activeSelf, mnWas = mn != null && mn.gameObject.activeSelf;
            var tnr = tableNotes != null ? tableNotes.GetComponent<Renderer>() : null; bool tnWas = tnr != null && tnr.enabled;
            Quaternion sheetRest = sheet != null ? sheet.localRotation : Quaternion.identity;
            // a arrumação por trás da vitrine (notebook guardado, xícara da Marina afastada), só durante as fotos
            var stow = new System.Collections.Generic.List<(GameObject g, bool was)>();
            var moved = new System.Collections.Generic.List<(Transform t, Vector3 p, Quaternion r)>();
            if (session != null)
            {
                var so = new SerializedObject(session);
                var st = so.FindProperty("stowDuringStudy");
                for (int i = 0; st != null && i < st.arraySize; i++) if (st.GetArrayElementAtIndex(i).objectReferenceValue is GameObject g) { stow.Add((g, g.activeSelf)); g.SetActive(false); }
                var mv = so.FindProperty("moveDuringStudy"); var mt = so.FindProperty("moveTargets");
                for (int i = 0; mv != null && i < mv.arraySize && i < mt.arraySize; i++)
                    if (mv.GetArrayElementAtIndex(i).objectReferenceValue is Transform t && mt.GetArrayElementAtIndex(i).objectReferenceValue is Transform to)
                    { moved.Add((t, t.position, t.rotation)); t.SetPositionAndRotation(to.position, to.rotation); }
            }
            try
            {
                if (read != null) read.gameObject.SetActive(true);
                if (mn != null) mn.gameObject.SetActive(true);
                if (tnr != null) tnr.enabled = false;

                var top = new Bounds(new Vector3(214.25f, 1.0f, 93.64f), new Vector3(1.3f, 0.28f, 1.1f));
                foreach (var r in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true)).Where(r => r.enabled && r.gameObject.activeInHierarchy && r.bounds.Intersects(top)).OrderBy(r => r.bounds.center.x))
                    log.AppendLine($"{r.name,-28} {B(r.bounds)}  {(r.gameObject.isStatic ? "static" : "")}  [{AnimationUtility.CalculateTransformPath(r.transform, null)}]");

                foreach (var l in lines.Where(x => x.Contains("|")))
                {
                    var a = l.Split('|');
                    float flip = a.Length > 5 ? F(a[5]) : 0f;
                    if (sheet != null) sheet.localRotation = sheetRest * Quaternion.AngleAxis(flipAngle * flip, Vector3.forward);
                    Shot(a);
                    log.AppendLine("foto " + a[3].Trim());
                }
            }
            finally
            {
                if (sheet != null) sheet.localRotation = sheetRest;
                foreach (var (g, was) in stow) g.SetActive(was);
                foreach (var (t, p, r) in moved) t.SetPositionAndRotation(p, r);
                if (read != null) read.gameObject.SetActive(readWas);
                if (mn != null) mn.gameObject.SetActive(mnWas);
                if (tnr != null) tnr.enabled = tnWas;
                if (opened) EditorSceneManager.CloseScene(scene, true);
            }
        }

        private static void Shot(string[] a)
        {
            var go = new GameObject("CafeStudyShotTmp");
            var cam = go.AddComponent<Camera>();
            cam.transform.position = V(a[0]);
            cam.transform.rotation = Quaternion.Euler(V(a[1]));
            string f = a[2].Trim();
            if (f.StartsWith("o")) { cam.orthographic = true; cam.orthographicSize = F(f.Substring(1)); }
            else cam.fieldOfView = F(f);
            cam.nearClipPlane = 0.02f; cam.farClipPlane = 300f;
            float boost = a.Length > 4 ? F(a[4]) : 0f;
            var oldMode = RenderSettings.ambientMode; var oldAmb = RenderSettings.ambientLight; var oldFog = RenderSettings.fog;
            if (boost > 0f)
            {
                RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
                RenderSettings.ambientLight = Color.Lerp(oldAmb, new Color(0.85f, 0.85f, 0.88f), boost);
                RenderSettings.fog = false;
            }
            int w = 1600, h = cam.orthographic ? 1600 : 900;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(a[3].Trim(), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
            RenderSettings.ambientMode = oldMode; RenderSettings.ambientLight = oldAmb; RenderSettings.fog = oldFog;
        }
    }
}
