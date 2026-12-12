using System.Globalization;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Fotos livres da cena aberta, no Editor (2026-12-10). Temp/CamShot.pending, uma linha por foto:
    /// "px py pz|rx ry rz|fov (ou o&lt;tamanho&gt; p/ ortográfica)|saida.png|luz extra 0..1".
    /// A luz extra sobe o ambiente só durante a foto (planta de layout); 0 = como no jogo.
    /// </summary>
    [InitializeOnLoad]
    public static class Act7CamShot
    {
        static Act7CamShot() => EditorApplication.update += () =>
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || !File.Exists("Temp/CamShot.pending")) return;
            var lines = File.ReadAllLines("Temp/CamShot.pending"); File.Delete("Temp/CamShot.pending");
            foreach (var l in lines.Where(x => x.Contains("|"))) Shot(l.Split('|'));
            File.WriteAllText("Temp/CamShot.done", "ok");
        };

        private static Vector3 V(string s)
        {
            var p = s.Trim().Split(' ').Where(x => x.Length > 0).Select(x => float.Parse(x, CultureInfo.InvariantCulture)).ToArray();
            return new Vector3(p[0], p[1], p[2]);
        }

        private static void Shot(string[] a)
        {
            var go = new GameObject("CamShotTmp");
            var cam = go.AddComponent<Camera>();
            cam.transform.position = V(a[0]);
            cam.transform.rotation = Quaternion.Euler(V(a[1]));
            string f = a[2].Trim();
            if (f.StartsWith("o")) { cam.orthographic = true; cam.orthographicSize = float.Parse(f.Substring(1), CultureInfo.InvariantCulture); }
            else cam.fieldOfView = float.Parse(f, CultureInfo.InvariantCulture);
            cam.nearClipPlane = 0.05f; cam.farClipPlane = 600f;
            float boost = a.Length > 4 ? float.Parse(a[4].Trim(), CultureInfo.InvariantCulture) : 0f;
            var oldMode = RenderSettings.ambientMode; var oldAmb = RenderSettings.ambientLight; var oldInt = RenderSettings.ambientIntensity;
            var oldFog = RenderSettings.fog;
            if (boost > 0f)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.Lerp(oldAmb, new Color(0.85f, 0.85f, 0.88f), boost);
                RenderSettings.fog = false;
            }
            bool wide = a[3].Contains("_wide") || cam.orthographic;
            int w = 1600, h = wide && cam.orthographic ? 1600 : 900;
            var rt = new RenderTexture(w, h, 24);
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(w, h, TextureFormat.RGB24, false); tex.ReadPixels(new Rect(0, 0, w, h), 0, 0); tex.Apply();
            File.WriteAllBytes(a[3].Trim(), tex.EncodeToPNG());
            RenderTexture.active = null; cam.targetTexture = null; Object.DestroyImmediate(rt); Object.DestroyImmediate(go); Object.DestroyImmediate(tex);
            RenderSettings.ambientMode = oldMode; RenderSettings.ambientLight = oldAmb; RenderSettings.ambientIntensity = oldInt; RenderSettings.fog = oldFog;
        }
    }
}
