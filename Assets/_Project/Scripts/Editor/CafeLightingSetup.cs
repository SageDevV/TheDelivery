using System.Collections.Generic; using System.IO; using System.Linq; using System.Text;
using UnityEditor; using UnityEditor.SceneManagement; using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.Universal;
namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Luz da Cafeteria (2026-12-23): as lâmpadas passam a projetar sombra (spot para baixo, a cúpula é opaca em cima), a luz REBATIDA é
    /// assada (piso, paredes, teto, janela em lightmap; móveis e personagens por sondas) e a câmera ganha suavização de bordas.
    /// Também troca piso/paredes/teto do ProBuilder por malhas próprias com UV em METROS (o tijolo estava esticado 24%).
    /// Rodar por último, e de novo se mudar móvel ou lâmpada. Marcador Temp/CafeLightingSetup.pending (conteúdo "sem-assar" pula o bake).
    /// </summary>
    [InitializeOnLoad]
    public static class CafeLightingSetup
    {
        const string Marker = "Temp/CafeLightingSetup.pending", ScenePath = "Assets/Scenes/Cafeteria.unity", Dir = "Assets/Scenes/Cafeteria/", Arch = "Assets/_Project/Models/Cafe/CafeRoom/";
        const float XS = 219.623f, XN = 212.298f, ZW = 101.459f, ZE = 90.456f, FY = 0.114f, CY = 2.885f;
        static StringBuilder log; static double t0;
        static CafeLightingSetup() => EditorApplication.update += () =>
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            bool bake = !File.ReadAllText(Marker).Contains("sem-assar"); File.Delete(Marker); Go(bake);
        };
        [MenuItem("Tools/The Delivery/Cafeteria - Luz (sombras e luz rebatida)")] static void Menu() => Go(true);
        static void Go(bool bake)
        {
            log = new StringBuilder(); t0 = EditorApplication.timeSinceStartup;
            try { Run(); if (bake) { Lightmapping.bakeCompleted -= Done; Lightmapping.bakeCompleted += Done; if (Lightmapping.BakeAsync()) return; log.AppendLine("ERRO: o bake não começou"); } } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            End();
        }
        static void Done() { Lightmapping.bakeCompleted -= Done; log.AppendLine($"assado em {EditorApplication.timeSinceStartup - t0:F0} s; mapas: " + string.Join(", ", LightmapSettings.lightmaps.Select(l => $"{l.lightmapColor.width}x{l.lightmapColor.height}")) + $"; sondas {(LightmapSettings.lightProbes ? LightmapSettings.lightProbes.count : 0)}"); var sc = EditorSceneManager.GetActiveScene(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc); End(); }
        static void End() { log.AppendLine("FIM"); Debug.Log(log); File.WriteAllText("Temp/CafeLightingSetup.txt", log.ToString()); }

        static void Run()
        {
            var sc = EditorSceneManager.GetActiveScene(); if (sc.path != ScenePath) { if (sc.isDirty) throw new System.Exception("cena aberta com mudanças: " + sc.path); sc = EditorSceneManager.OpenScene(ScenePath); }
            Directory.CreateDirectory(Arch); Directory.CreateDirectory(Dir); AssetDatabase.Refresh();
            var all = sc.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true)).ToList(); var cafe = all.First(t => t.name == "Cafeteria" && t.parent && t.parent.name == "Act1");

            foreach (var t in cafe.Cast<Transform>().Where(t => t.name == "Floor" || t.name == "Ceiling" || t.name.StartsWith("Wall_")).ToList()) Room(t);

            // quem rebate luz: a sala em lightmap; os móveis só bloqueiam/rebatem e recebem pelas sondas
            string[] fur = { "CafeteriaTable", "CafeteriaChair", "Sofa", "CafeteriaCounter", "CafeteriaShelf_Vertical", "CafeteriaShelf_VerticalSmall", "FoodDisplay", "ArcadeCabinet_01", "Curtain01", "CafeRug", "CafeDoorLeaf", "Slab" }; int lm = 0, fu = 0;
            foreach (var t in all.Where(t => t))
            {
                if (!t.TryGetComponent<MeshRenderer>(out var r)) continue; var f = GameObjectUtility.GetStaticEditorFlags(t.gameObject);
                bool room = t.parent == cafe && (t.name == "Floor" || t.name == "Ceiling" || t.name.StartsWith("Wall_")), trim = t.name is "CafeWindow" or "CafeCrown";
                if (room || trim) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, f | StaticEditorFlags.ContributeGI); r.receiveGI = ReceiveGI.Lightmaps; r.scaleInLightmap = trim ? 0.5f : 1f; lm++; }
                else if (fur.Contains(t.name) && t.gameObject.activeInHierarchy) { GameObjectUtility.SetStaticEditorFlags(t.gameObject, f | StaticEditorFlags.ContributeGI); r.receiveGI = ReceiveGI.LightProbes; fu++; }
                else if ((f & StaticEditorFlags.ContributeGI) != 0) GameObjectUtility.SetStaticEditorFlags(t.gameObject, f & ~StaticEditorFlags.ContributeGI);
            }
            log.AppendLine($"em lightmap: {lm}; móveis que bloqueiam: {fu}");

            foreach (var o in sc.GetRootGameObjects().Where(o => o.name == "CafeLighting").ToList()) Object.DestroyImmediate(o);
            var root = new GameObject("CafeLighting").transform;
            foreach (var (n, k) in new[] { ("Light_Inner_01", 4.6f), ("Light_Inner_03", 4.6f), ("Light_Inner_02", 5.6f) })
            {
                var l = cafe.Cast<Transform>().First(t => t.name == n).GetComponent<Light>();
                l.type = LightType.Spot; l.transform.rotation = Quaternion.Euler(90f, 0f, 0f); l.spotAngle = 164f; l.innerSpotAngle = 125f; l.intensity = k; l.range = 9f; Soft(l, 0.85f); l.bounceIntensity = 2.2f; l.shadowNearPlane = 0.1f;
                // claridade da própria lâmpada no teto e no alto das paredes: só assada, não custa nada no jogo
                var g = new GameObject(n + "_Glow").AddComponent<Light>(); g.transform.SetParent(root, false); g.transform.position = l.transform.position + Vector3.down * 0.02f; g.type = LightType.Point; g.color = l.color; g.intensity = 1.5f; g.range = 7f; g.shadows = LightShadows.Soft; g.shapeRadius = 0.05f; g.lightmapBakeType = LightmapBakeType.Baked; g.bounceIntensity = 1.2f; EditorUtility.SetDirty(l);
            }
            // claridade geral assada (faz o papel da luz ambiente chapada que as paredes tinham antes): sem sombra, sem custo no jogo
            foreach (var p in new[] { new Vector3(214.6f, 1.75f, 92.4f), new Vector3(214.4f, 1.75f, 96.0f), new Vector3(214.8f, 1.75f, 99.6f), new Vector3(218.1f, 1.75f, 94.6f), new Vector3(218.1f, 1.75f, 99.2f) }) { var g = new GameObject("Fill").AddComponent<Light>(); g.transform.SetParent(root, false); g.transform.position = p; g.type = LightType.Point; g.color = new Color(1f, 0.66f, 0.50f); g.intensity = 0.62f; g.range = 8f; g.shadows = LightShadows.None; g.lightmapBakeType = LightmapBakeType.Baked; g.bounceIntensity = 1f; }
            // a cortina lê a luz de dentro da sala, não a rua vermelha
            foreach (var t in all.Where(t => t && t.name == "Curtain01")) { var an = new GameObject("CurtainAnchor").transform; an.SetParent(root, false); an.position = new Vector3(213.7f, 1.5f, t.position.z); t.GetComponent<MeshRenderer>().probeAnchor = an; }
            foreach (var t in all.Where(t => t && t.name == "TV_Glow" && t.parent.name == "Laptop")) { var l = t.GetComponent<Light>(); l.intensity = 0.009f; EditorUtility.SetDirty(l); }
            var w = cafe.Cast<Transform>().First(t => t.name == "Light_Window").GetComponent<Light>(); Soft(w, 0.9f); w.shadowNearPlane = 0.25f; w.intensity = 3.4f; log.AppendLine($"luz da janela: dir {w.transform.forward:F2} pos {w.transform.position:F2} ang {w.spotAngle}");
            var sun = all.First(t => t && t.name == "Light_AmbientRed").GetComponent<Light>(); sun.lightmapBakeType = LightmapBakeType.Mixed; sun.bounceIntensity = 1.3f; EditorUtility.SetDirty(sun); log.AppendLine($"sol: dir {sun.transform.forward:F2}");
            foreach (var l in all.Where(t => t && (t.name == "CafeteriaLamp"))) l.GetComponent<MeshRenderer>().shadowCastingMode = ShadowCastingMode.Off;     // a luz sai de baixo da cúpula

            var pr = new List<Vector3>();
            foreach (var y in new[] { 0.30f, 0.75f, 1.30f, 1.90f, 2.60f }) for (int i = 0; i < 6; i++) for (int j = 0; j < 9; j++)
                { var p = new Vector3(Mathf.Lerp(XN + 0.18f, XS - 0.18f, i / 5f), y, Mathf.Lerp(ZE + 0.18f, ZW - 0.18f, j / 8f)); if (!Physics.CheckSphere(p, 0.05f, ~0, QueryTriggerInteraction.Ignore)) pr.Add(p); }
            int inside = pr.Count; foreach (var y in new[] { 0.4f, 1.6f, 4f }) foreach (var x in new[] { 200f, 206f, 211.6f, 220.4f, 226f, 234f }) foreach (var z in new[] { 80f, 88f, 94.4f, 100f, 110f }) pr.Add(new Vector3(x, y, z));
            var lg = new GameObject("Probes").AddComponent<LightProbeGroup>(); lg.transform.SetParent(root, false); lg.probePositions = pr.ToArray(); log.AppendLine($"sondas: {inside} dentro, {pr.Count - inside} fora");

            var ls = AssetDatabase.LoadAssetAtPath<LightingSettings>(Dir + "CafeteriaLighting.lighting"); if (ls == null) { ls = new LightingSettings(); AssetDatabase.CreateAsset(ls, Dir + "CafeteriaLighting.lighting"); }
            ls.bakedGI = true; ls.realtimeGI = false; ls.mixedBakeMode = MixedLightingMode.IndirectOnly; ls.lightmapper = LightingSettings.Lightmapper.ProgressiveCPU; ls.directionalityMode = LightmapsMode.CombinedDirectional;
            ls.lightmapResolution = 45f; ls.lightmapPadding = 4; ls.lightmapMaxSize = 2048; ls.directSampleCount = 32; ls.indirectSampleCount = 256; ls.environmentSampleCount = 128; ls.maxBounces = 4; ls.ao = true; ls.aoMaxDistance = 0.5f; ls.aoExponentIndirect = 1.2f; ls.aoExponentDirect = 0f; ls.albedoBoost = 1f; ls.indirectScale = 1f;
            ls.filteringMode = LightingSettings.FilterMode.Auto; EditorUtility.SetDirty(ls); Lightmapping.lightingSettings = ls;

            foreach (var c in all.Where(t => t && t.TryGetComponent<Camera>(out _)).Select(t => t.GetComponent<Camera>())) { var d = c.GetUniversalAdditionalCameraData(); d.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing; d.antialiasingQuality = AntialiasingQuality.High; EditorUtility.SetDirty(d); PrefabUtility.RecordPrefabInstancePropertyModifications(d); log.AppendLine("suavização: " + c.name); }
            AssetDatabase.SaveAssets(); EditorSceneManager.MarkSceneDirty(sc); EditorSceneManager.SaveScene(sc);
        }

        static void Soft(Light l, float s) {
            l.shadows = LightShadows.Soft; l.shadowStrength = s; l.lightmapBakeType = LightmapBakeType.Mixed; l.shapeRadius = 0.06f; EditorUtility.SetDirty(l);
            var so = new SerializedObject(l.GetUniversalAdditionalLightData());
            foreach (var (n, v) in new[] { ("m_AdditionalLightsShadowResolutionTier", 2), ("m_SoftShadowQuality", 3) }) { var p = so.FindProperty(n); if (p != null) p.intValue = v; else log.AppendLine("sem propriedade " + n); }
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        /// <summary>Caixa do ProBuilder → malha própria: mesma forma, UV em metros no mundo (contínua entre os pedaços da parede) e UV2 para o lightmap.</summary>
        static void Room(Transform t)
        {
            string path = Arch + t.name + ".asset"; var mf = t.GetComponent<MeshFilter>(); var src = mf.sharedMesh; var sc = t.lossyScale;
            if (AssetDatabase.GetAssetPath(src) != path)
            {
                var m = Object.Instantiate(src); m.name = t.name; var v = m.vertices; var n = m.normals; var uv = new Vector2[v.Length];
                for (int i = 0; i < v.Length; i++)
                {
                    var p = t.TransformPoint(v[i]); var q = t.TransformDirection(n[i]); float ax = Mathf.Abs(q.x), ay = Mathf.Abs(q.y), az = Mathf.Abs(q.z); p -= new Vector3(XN, FY, ZE);
                    uv[i] = ay > ax && ay > az ? (t.name == "Ceiling" ? new Vector2(p.x, p.z) : new Vector2(p.z, p.x)) : ax > az ? new Vector2(p.z * Mathf.Sign(q.x), p.y) : new Vector2(-p.x * Mathf.Sign(q.z), p.y);
                }
                m.uv = uv; m.RecalculateTangents();
                m.vertices = v.Select(p => Vector3.Scale(p, sc)).ToArray(); Unwrapping.GenerateSecondaryUVSet(m); m.vertices = m.vertices.Select(p => new Vector3(p.x / sc.x, p.y / sc.y, p.z / sc.z)).ToArray(); m.RecalculateBounds();
                AssetDatabase.DeleteAsset(path); AssetDatabase.CreateAsset(m, path); var b0 = t.GetComponent<Renderer>().bounds;
                foreach (var c in t.GetComponents<MonoBehaviour>().Where(c => c && c.GetType().Name == "ProBuilderShape").ToList()) Object.DestroyImmediate(c);
                foreach (var c in t.GetComponents<MonoBehaviour>().Where(c => c && c.GetType().Name == "ProBuilderMesh").ToList()) { var pi = c.GetType().GetProperty("preserveMeshAssetOnDestroy"); pi?.SetValue(c, true); Object.DestroyImmediate(c); }
                mf = t.GetComponent<MeshFilter>(); if (!mf) mf = t.gameObject.AddComponent<MeshFilter>(); mf.hideFlags = HideFlags.None; mf.sharedMesh = m; if (t.TryGetComponent<MeshCollider>(out var mc)) mc.sharedMesh = m;
                var b1 = t.GetComponent<Renderer>().bounds; log.AppendLine($"{t.name}: limites {b0.size:F2} -> {b1.size:F2} desvio {(b0.center - b1.center).magnitude:F3} uv2 {m.uv2.Length} material {t.GetComponent<Renderer>().sharedMaterial.name}");
            }
        }
    }
}
