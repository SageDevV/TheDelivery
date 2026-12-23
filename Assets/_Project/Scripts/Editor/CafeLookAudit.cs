using System.IO; using System.Linq; using System.Text; using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>Levantamento da iluminação, do pós e dos objetos da Cafeteria (só leitura). Marcador Temp/CafeLookAudit.pending → .txt</summary>
    [InitializeOnLoad]
    public static class CafeLookAudit
    {
        static CafeLookAudit() => EditorApplication.update += () =>
        {
            const string m = "Temp/CafeLookAudit.pending";
            if (!File.Exists(m) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling) return;
            File.Delete(m); var sb = new StringBuilder();
            try { Run(sb); } catch (System.Exception e) { sb.AppendLine("ERRO " + e); }
            File.WriteAllText("Temp/CafeLookAudit.txt", sb.ToString());
        };
        static string P(Transform t) => t.parent ? P(t.parent) + "/" + t.name : t.name;
        static void Run(StringBuilder sb)
        {
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != "Assets/Scenes/Cafeteria.unity") { if (sc.isDirty) { sb.AppendLine("cena aberta com mudanças: " + sc.path); return; } sc = EditorSceneManager.OpenScene("Assets/Scenes/Cafeteria.unity"); }
            sb.AppendLine($"ambiente {RenderSettings.ambientMode} int {RenderSettings.ambientIntensity} céu {RenderSettings.ambientSkyColor} eq {RenderSettings.ambientEquatorColor} chão {RenderSettings.ambientGroundColor} refl {RenderSettings.reflectionIntensity} neblina {RenderSettings.fog} {RenderSettings.fogColor} {RenderSettings.fogDensity} skybox {RenderSettings.skybox}");
            var all = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList();
            foreach (var l in all.Select(t => t.GetComponent<Light>()).Where(l => l)) sb.AppendLine($"LUZ {P(l.transform)} {l.type} int {l.intensity} cor {l.color} alc {l.range} ang {l.spotAngle} sombra {l.shadows} modo {l.lightmapBakeType} ativo {l.isActiveAndEnabled} pos {l.transform.position} mask {l.renderingLayerMask}");
            foreach (var r in all.Select(t => t.GetComponent<ReflectionProbe>()).Where(r => r)) sb.AppendLine($"SONDA {P(r.transform)} {r.mode} res {r.resolution} int {r.intensity} caixa {r.boxProjection} {r.center} {r.size} hdr {r.hdr}");
            foreach (var c in all.Select(t => t.GetComponent<Camera>()).Where(c => c)) { var d = c.GetUniversalAdditionalCameraData(); sb.AppendLine($"CAM {P(c.transform)} post {d.renderPostProcessing} aa {d.antialiasing} {d.antialiasingQuality} fov {c.fieldOfView}"); }
            foreach (var v in all.Select(t => t.GetComponent<Volume>()).Where(v => v)) { sb.AppendLine($"VOLUME {P(v.transform)} global {v.isGlobal} peso {v.weight} prio {v.priority} {AssetDatabase.GetAssetPath(v.sharedProfile)}"); if (v.sharedProfile) foreach (var k in v.sharedProfile.components) sb.AppendLine("   " + k.GetType().Name + " ativo " + k.active + ": " + string.Join("; ", k.GetType().GetFields().Where(f => typeof(VolumeParameter).IsAssignableFrom(f.FieldType)).Select(f => (f, p: (VolumeParameter)f.GetValue(k))).Where(x => x.p.overrideState).Select(x => x.f.Name + "=" + x.p))); }
            foreach (var t in all.Where(t => t.name == "Door" || t.name.StartsWith("SimpleDoor_MainDoor") || t.name == "Curtain_P" || t.name == "Window" || t.name == "CurtainRod" || t.name == "Curtain01")) { var mm = t.GetComponent<MeshFilter>(); sb.AppendLine($"T {P(t)} pos {t.position:F3} rot {t.eulerAngles:F1} esc {t.lossyScale:F3} estático {t.gameObject.isStatic} comps {string.Join("+", t.GetComponents<Component>().Select(c => c.GetType().Name))}" + (mm ? $" malha {mm.sharedMesh.bounds}" : "")); }
            foreach (var g in all.Select(t => t.GetComponent<MeshFilter>()).Where(f => f && f.sharedMesh && f.GetComponent<Renderer>()).GroupBy(f => f.sharedMesh).Where(g => g.Key.vertexCount > 10000).OrderByDescending(g => g.Key.triangles.Length)) sb.AppendLine($"M {g.Key.name} {g.Key.triangles.Length / 3} x{g.Count()} {AssetDatabase.GetAssetPath(g.Key)} lods {g.Key.lodCount}");
            foreach (var t in all.Where(t => t.name == "Floor" || t.name == "Ceiling" || t.name.StartsWith("Wall_"))) { var mm = t.GetComponent<MeshFilter>(); if (!mm) continue; var u = mm.sharedMesh.uv; sb.AppendLine($"A {t.name} {AssetDatabase.GetAssetPath(mm.sharedMesh)}|{mm.sharedMesh.name} uv {u.Min(x => x.x):F2}..{u.Max(x => x.x):F2} {u.Min(x => x.y):F2}..{u.Max(x => x.y):F2} uv2 {mm.sharedMesh.uv2.Length} comps {string.Join("+", t.GetComponents<Component>().Select(c => c.GetType().Name))} esc {t.lossyScale:F2} flags {GameObjectUtility.GetStaticEditorFlags(t.gameObject)} tile {t.GetComponent<Renderer>().sharedMaterial.mainTextureScale}"); }
            foreach (var r in all.Select(t => t.GetComponent<Renderer>()).Where(r => r && r.gameObject.activeInHierarchy && !(r is ParticleSystemRenderer))) { var mf = r.GetComponent<MeshFilter>(); var b = r.bounds; if (b.center.x < 211 || b.center.x > 221 || b.center.z < 89 || b.center.z > 103) continue; sb.AppendLine($"R {P(r.transform)} | tri {(mf && mf.sharedMesh ? mf.sharedMesh.triangles.Length / 3 : 0)} | {b.center:F2} {b.size:F2} | sombra {r.shadowCastingMode}/{r.receiveShadows} | {string.Join(",", r.sharedMaterials.Select(x => x ? x.name + "[" + x.shader.name.Split('/').Last() + "]" : "null"))}"); }
        }
    }
}
