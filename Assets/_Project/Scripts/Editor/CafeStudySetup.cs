using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// ESTUDO NA CAFETERIA (2026-12-22, pedido do usuário): monta na cena tudo o que o <see cref="CafeStudySession"/>
    /// usa — o relógio que anda (mostrador e ponteiros do grupo "study" do build_cafe.py), a interação "Pegar as
    /// anotações", o caderno aberto na frente da Clear com a folha que vira, o caderno e a caneta da Marina, o corpo
    /// sentado da Clear (avatar humanoide montado aqui a partir do Clear.fbx, pose sentada da Marina + IK), o IK
    /// Pass no controller da Marina, os sons, os diálogos (cumprimento + o resto da conversa) e as ligações no
    /// <see cref="Act1Director"/>. Idempotente: refaz a raiz "CafeStudy" a cada execução.
    /// Marcador Temp/CafeStudySetup.pending → Temp/CafeStudySetup.txt.
    /// </summary>
    [InitializeOnLoad]
    public static class CafeStudySetup
    {
        private const string Marker = "Temp/CafeStudySetup.pending";
        private const string ScenePath = "Assets/Scenes/Cafeteria.unity";
        private const string Root = "CafeStudy";
        private const string CafeDir = "Assets/_Project/Models/Cafe";
        private const string StudyFbx = CafeDir + "/Study.fbx";
        private const string TablesFbx = CafeDir + "/Tables.fbx";
        private const string ClearFbx = "Assets/_Project/Models/Clear/Clear.fbx";
        private const string ClearPrefab = "Assets/_Project/Prefabs/Clear.prefab";
        private const string SittingFbx = "Assets/_Project/Models/Marina_Sitting.fbx";
        private const string MarinaController = "Assets/_Project/Animation/Controllers/Marina.controller";
        private const string ReaderController = "Assets/_Project/Animation/Controllers/ClearSeatedStudy.controller";
        private const string ReaderAvatar = "Assets/_Project/Animation/ClearSeatedAvatar.asset";
        private const string DialogueDir = "Assets/_Project/ScriptableObjects/Dialogues";
        private const string Sfx = "Assets/_Project/SoundEffects/";

        static CafeStudySetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/CafeStudySetup.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Ato 1 - Estudo na cafeteria (anotações, relógio, Marina escrevendo)")]
        private static void Menu() { File.WriteAllText(Marker, ""); }

        private static string V(Vector3 v) => $"({v.x:0.000}, {v.y:0.000}, {v.z:0.000})";

        private static void Run(StringBuilder log)
        {
            // ------------------------------------------------------------- assets
            if (AssetImporter.GetAtPath(StudyFbx) is ModelImporter mi)
            {
                bool dirty = false;
                if (mi.materialImportMode != ModelImporterMaterialImportMode.None) { mi.materialImportMode = ModelImporterMaterialImportMode.None; dirty = true; }
                if (mi.animationType != ModelImporterAnimationType.None) { mi.animationType = ModelImporterAnimationType.None; dirty = true; }
                if (!Mathf.Approximately(mi.globalScale, 1f)) { mi.globalScale = 1f; dirty = true; }
                if (dirty) mi.SaveAndReimport();
            }
            else { log.AppendLine("FALTA " + StudyFbx); return; }
            var studyMat = RoadCarModelsSetup.BuildMaterial("Study", CafeDir);
            var study = AssetDatabase.LoadAllAssetsAtPath(StudyFbx).OfType<Mesh>().ToDictionary(m => m.name, m => m);
            var tables = AssetDatabase.LoadAllAssetsAtPath(TablesFbx).OfType<Mesh>().ToDictionary(m => m.name, m => m);
            var tablesMat = AssetDatabase.LoadAssetAtPath<Material>(CafeDir + "/Tables_Mat.mat");
            log.AppendLine("malhas do estudo: " + string.Join(", ", study.Keys) + $" | material {(studyMat != null ? studyMat.name : "-")}");
            foreach (var s in new[] { "CafeStudy_PageFlip", "CafeStudy_PenLoop" })
                if (AssetImporter.GetAtPath(Sfx + s + ".wav") is AudioImporter ai)
                {
                    var ss = ai.defaultSampleSettings;
                    if (!ss.preloadAudioData || ss.loadType != AudioClipLoadType.DecompressOnLoad) { ss.preloadAudioData = true; ss.loadType = AudioClipLoadType.DecompressOnLoad; ai.defaultSampleSettings = ss; ai.SaveAndReimport(); }
                }
            var pageClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "CafeStudy_PageFlip.wav");
            var penClip = AssetDatabase.LoadAssetAtPath<AudioClip>(Sfx + "CafeStudy_PenLoop.wav");
            log.AppendLine($"sons: página {(pageClip != null ? pageClip.length.ToString("0.00") + "s" : "FALTA")}, caneta {(penClip != null ? penClip.length.ToString("0.00") + "s" : "FALTA")}");

            var sitting = AssetDatabase.LoadAllAssetsAtPath(SittingFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (sitting == null) { log.AppendLine("FALTA o clipe sentado em " + SittingFbx); return; }
            // a Marina: IK Pass na camada (a IK de escrever roda no OnAnimatorIK)
            var mc = AssetDatabase.LoadAssetAtPath<AnimatorController>(MarinaController);
            if (mc != null) { var ls = mc.layers; if (!ls[0].iKPass) { ls[0].iKPass = true; mc.layers = ls; EditorUtility.SetDirty(mc); } log.AppendLine("Marina.controller: IK Pass ligado"); }
            // o corpo sentado da Clear: controller com a pose sentada e IK Pass
            var rc = AssetDatabase.LoadAssetAtPath<AnimatorController>(ReaderController) ?? AnimatorController.CreateAnimatorControllerAtPath(ReaderController);
            {
                var ls = rc.layers;
                var sm = ls[0].stateMachine;
                foreach (var st in sm.states.ToArray()) sm.RemoveState(st.state);
                var s0 = sm.AddState("Sitting"); s0.motion = sitting; sm.defaultState = s0;
                ls = rc.layers; ls[0].iKPass = true; rc.layers = ls;
                EditorUtility.SetDirty(rc);
            }
            var avatar = BuildClearAvatar(log);
            AssetDatabase.SaveAssets();

            // ------------------------------------------------------------- cena
            Scene scene = SceneManager.GetSceneByPath(ScenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (!opened && scene.isDirty) { log.AppendLine("PULEI: Cafeteria aberta com mudanças não salvas"); return; }
            if (opened) scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            try
            {
                var all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                foreach (var g in scene.GetRootGameObjects()) if (g.name == Root) Object.DestroyImmediate(g);
                all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                var dir = all.Select(t => t.GetComponent<Act1Director>()).FirstOrDefault(d => d != null);
                if (dir == null) { log.AppendLine("sem Act1Director"); return; }
                var dso = new SerializedObject(dir);
                var chair = dso.FindProperty("clearChair").objectReferenceValue as SittableChair;
                var marina = (dso.FindProperty("marina").objectReferenceValue as Component)?.transform;
                var marinaSit = dso.FindProperty("marinaSitPoint").objectReferenceValue as Transform;
                var phone = dso.FindProperty("marinaCallPhone").objectReferenceValue as Component;
                var seatCam = chair != null ? new SerializedObject(chair).FindProperty("seatCameraPoint").objectReferenceValue as Transform : null;
                var tableNotes = all.FirstOrDefault(t => t.name == "StudyNotes" && t.parent != null && t.parent.name == "Tables");
                if (chair == null || marina == null || marinaSit == null || seatCam == null || tableNotes == null) { log.AppendLine("faltou cadeira/Marina/assento/câmera/caderno"); return; }

                var root = new GameObject(Root).transform;
                SceneManager.MoveGameObjectToScene(root.gameObject, scene);
                const float tableY = 0.9015f;
                Vector3 clearFwd = Vector3.ProjectOnPlane(seatCam.forward, Vector3.up).normalized;   // -X: para a janela
                Vector3 clearRight = Vector3.Cross(Vector3.up, clearFwd).normalized;
                log.AppendLine($"Clear olha {V(clearFwd)}, direita {V(clearRight)}");

                // --- relógio que anda: troca a malha do WallClock pelo mostrador sem ponteiros + 3 ponteiros soltos
                var wallClock = all.FirstOrDefault(t => t.name == "WallClock");
                if (wallClock != null && study.TryGetValue("WallClockFace", out var face))
                {
                    wallClock.GetComponent<MeshFilter>().sharedMesh = face;
                    wallClock.GetComponent<MeshRenderer>().sharedMaterial = studyMat;
                    foreach (var old in wallClock.Cast<Transform>().Where(c => c.name.StartsWith("Clock")).ToList()) Object.DestroyImmediate(old.gameObject);
                    Transform Hand(string n)
                    {
                        var h = new GameObject(n).transform; h.SetParent(wallClock, false);
                        h.localPosition = new Vector3(0f, 0.17f, 0f); h.localRotation = Quaternion.identity;
                        h.gameObject.AddComponent<MeshFilter>().sharedMesh = study[n];
                        var r = h.gameObject.AddComponent<MeshRenderer>(); r.sharedMaterial = studyMat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                        return h;
                    }
                    var hh = Hand("ClockHourHand"); var mh = Hand("ClockMinuteHand"); var sh = Hand("ClockSecondHand");
                    var cc = wallClock.GetComponent<CafeClock>() ?? wallClock.gameObject.AddComponent<CafeClock>();
                    var so = new SerializedObject(cc);
                    so.FindProperty("hourHand").objectReferenceValue = hh;
                    so.FindProperty("minuteHand").objectReferenceValue = mh;
                    so.FindProperty("secondHand").objectReferenceValue = sh;
                    so.FindProperty("axis").vector3Value = Vector3.forward;
                    so.FindProperty("direction").floatValue = 1f;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine("relógio: mostrador sem ponteiros + 3 ponteiros (17h48, anda em tempo real)");
                }
                else log.AppendLine("relógio NÃO encontrado");

                // --- a interação sobre o caderno da mesa
                var pick = new GameObject("NotesPickup").transform; pick.SetParent(root, false);
                var nb = tableNotes.GetComponent<Renderer>().bounds;
                pick.position = nb.center;
                if (phone != null) pick.gameObject.layer = phone.gameObject.layer;
                var box = pick.gameObject.AddComponent<BoxCollider>(); box.size = new Vector3(nb.size.x + 0.04f, 0.07f, nb.size.z + 0.04f);
                var dp = pick.gameObject.AddComponent<DeadPhone>();
                { var so = new SerializedObject(dp); so.FindProperty("interactionPrompt").stringValue = "Pegar as anotações"; so.ApplyModifiedPropertiesWithoutUndo(); }

                // --- o caderno aberto na frente da Clear (a cópia; a folha solta vira em cima)
                var read = new GameObject("StudyNotesReading").transform; read.SetParent(root, false);
                Vector3 readPos = seatCam.position + clearFwd * 0.43f; readPos.y = tableY;
                read.SetPositionAndRotation(readPos, Quaternion.LookRotation(-clearFwd, Vector3.up));   // quem lê olha para -Z local (o alto da página)
                read.localScale = Vector3.one * 0.7f;
                read.gameObject.AddComponent<MeshFilter>().sharedMesh = tables["StudyNotes"];
                read.gameObject.AddComponent<MeshRenderer>().sharedMaterial = tablesMat;
                // as folhas soltas, empilhadas na página da direita (a 1ª em cima); ao virar trocam de pilha
                float sheetSide = Mathf.Sign(study["FlipSheet"].bounds.center.x);
                string[] sheetNames = { "FlipSheet", "FlipSheet2", "FlipSheet3" };
                var sheets = new List<Transform>(); var corners = new List<Transform>();
                for (int si = 0; si < sheetNames.Length; si++)
                {
                    if (!study.TryGetValue(sheetNames[si], out var sm)) { log.AppendLine("FALTA a malha " + sheetNames[si]); continue; }
                    var sh = new GameObject(sheetNames[si]).transform; sh.SetParent(read, false);
                    sh.localPosition = new Vector3(0f, 0.0112f + (sheetNames.Length - 1 - si) * 0.0013f, 0f);
                    sh.gameObject.AddComponent<MeshFilter>().sharedMesh = sm;
                    var shr = sh.gameObject.AddComponent<MeshRenderer>(); shr.sharedMaterial = studyMat;
                    var co = new GameObject("FlipCorner").transform; co.SetParent(sh, false);
                    co.localPosition = new Vector3(sheetSide * 0.185f, 0.001f, 0.118f);
                    co.localRotation = Quaternion.LookRotation(Vector3.back, Vector3.up);
                    sheets.Add(sh); corners.Add(co);
                }
                log.AppendLine($"folhas: {string.Join(", ", sheets.Select(s => $"{s.name} y {s.localPosition.y:0.0000}"))}");
                var focus = new GameObject("ReadFocus").transform; focus.SetParent(read, false); focus.localPosition = new Vector3(0f, 0.01f, 0.03f);
                log.AppendLine($"caderno da Clear em {V(read.position)} (giro {read.eulerAngles.y:0}) — folha do lado x {sheetSide:+0;-0}");
                LogOverlaps(log, scene, read.GetComponent<Renderer>().bounds, "caderno da Clear", root);

                // os apoios das mãos dela (pelo referencial do caderno, que está de frente para ela)
                Vector3 c0 = read.position;
                var lp = new GameObject("ReaderLeftPalm").transform; lp.SetParent(root, false);
                // apoios perto do corpo (ela chega a cadeira e debruça): a esquerda segura a borda de fora da página, a direita na parte de baixo da página da direita
                lp.position = c0 - clearRight * 0.125f - clearFwd * 0.06f + Vector3.up * 0.001f;
                lp.rotation = Quaternion.LookRotation((clearFwd * 0.85f + clearRight * 0.5f).normalized, Vector3.up);
                var rp = new GameObject("ReaderRightPalm").transform; rp.SetParent(root, false);
                rp.position = c0 + clearRight * 0.10f - clearFwd * 0.07f + Vector3.up * 0.008f;
                rp.rotation = Quaternion.LookRotation((clearFwd * 0.8f - clearRight * 0.55f).normalized, Vector3.up);
                // a borda da mesa à frente dela: as mãos descansam no colo atrás dela; para virar a página a direita passa por cima
                var edge = new GameObject("ReaderTableEdge").transform; edge.SetParent(root, false);
                {
                    var deskR = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
                        .FirstOrDefault(r => Mathf.Abs(r.bounds.max.y - tableY) < 0.03f && r.bounds.size.x > 0.4f && r.bounds.size.z > 0.4f
                                             && r.bounds.min.x < c0.x && r.bounds.max.x > c0.x && r.bounds.min.z < c0.z && r.bounds.max.z > c0.z);
                    Vector3 e = c0;
                    if (deskR != null)
                    {
                        var b = deskR.bounds;
                        for (int k = 0; k < 300; k++) { Vector3 nx = e - clearFwd * 0.005f; if (nx.x < b.min.x || nx.x > b.max.x || nx.z < b.min.z || nx.z > b.max.z) break; e = nx; }
                    }
                    e.y = tableY; edge.position = e;
                    log.AppendLine($"borda da mesa à frente da Clear: {V(e)} (mesa {(deskR != null ? deskR.name : "NÃO ACHADA")})");
                }

                // --- o caderno e a caneta da Marina
                Vector3 mFwd = marinaSit.forward; Vector3 mRight = Vector3.Cross(Vector3.up, mFwd).normalized;
                var mn = new GameObject("MarinaNotesStudy").transform; mn.SetParent(root, false);
                Vector3 mPos = marinaSit.position + mFwd * 0.50f + mRight * 0.09f; mPos.y = tableY;   // à direita dela: o livro fica à esquerda
                mn.SetPositionAndRotation(mPos, Quaternion.LookRotation(-mFwd, Vector3.up));
                mn.localScale = Vector3.one * 0.72f;
                mn.gameObject.AddComponent<MeshFilter>().sharedMesh = study["MarinaNotes"];
                mn.gameObject.AddComponent<MeshRenderer>().sharedMaterial = studyMat;
                LogOverlaps(log, scene, mn.GetComponent<Renderer>().bounds, "caderno da Marina", root);
                var anim = marina.GetComponentInChildren<Animator>(true);
                var hand = anim != null ? FindDeep(anim.transform, "mixamorig:RightHand") : null;
                Transform pen = null;
                if (hand != null)
                {
                    foreach (var old in hand.Cast<Transform>().Where(c => c.name == "MarinaPen").ToList()) Object.DestroyImmediate(old.gameObject);
                    pen = new GameObject("MarinaPen").transform; pen.SetParent(hand, false);
                    pen.localScale = Vector3.one / Mathf.Max(1e-5f, hand.lossyScale.x);
                    pen.gameObject.AddComponent<MeshFilter>().sharedMesh = study["MarinaPen"];
                    pen.gameObject.AddComponent<MeshRenderer>().sharedMaterial = studyMat;
                    pen.gameObject.SetActive(false);
                }
                var writing = anim.GetComponent<CafeWritingIK>() ?? anim.gameObject.AddComponent<CafeWritingIK>();
                { var so = new SerializedObject(writing); so.FindProperty("notes").objectReferenceValue = mn; so.FindProperty("pen").objectReferenceValue = pen; so.FindProperty("pageHeight").floatValue = 0.0102f * 0.72f; so.FindProperty("writingArea").vector4Value = new Vector4(0.015f, 0.12f, 0.01f, -0.07f); so.FindProperty("scoot").floatValue = 0.11f; so.FindProperty("elbowHint").vector3Value = new Vector3(0.34f, -0.05f, -0.12f); so.FindProperty("bodyLean").floatValue = 0.15f; so.ApplyModifiedPropertiesWithoutUndo(); }
                var mFocus = new GameObject("MarinaFocus").transform; mFocus.SetParent(root, false);
                mFocus.position = marinaSit.position + mFwd * 0.30f + Vector3.up * 0.80f;
                log.AppendLine($"caderno da Marina em {V(mn.position)}; caneta na mão {(hand != null ? "sim" : "NÃO")} (escala da mão {(hand != null ? hand.lossyScale.x : 0):0.###})");

                // --- o corpo sentado da Clear
                var clearModel = AssetDatabase.LoadAssetAtPath<GameObject>(ClearFbx);
                var reader = (GameObject)PrefabUtility.InstantiatePrefab(clearModel, scene);
                PrefabUtility.UnpackPrefabInstance(reader, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
                reader.name = "ClearSeatedReader";
                reader.transform.SetParent(root, false);
                reader.transform.SetPositionAndRotation(chair.transform.position, Quaternion.LookRotation(clearFwd, Vector3.up));
                var prefabSmr = AssetDatabase.LoadAssetAtPath<GameObject>(ClearPrefab)?.GetComponentInChildren<SkinnedMeshRenderer>(true);
                foreach (var smr in reader.GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (prefabSmr != null) smr.sharedMaterials = prefabSmr.sharedMaterials;
                    smr.updateWhenOffscreen = true;
                }
                KeepOnlyArms(reader, log, 0.97f);
                var ra = reader.GetComponent<Animator>() ?? reader.AddComponent<Animator>();
                ra.avatar = avatar; ra.runtimeAnimatorController = rc; ra.applyRootMotion = false; ra.cullingMode = AnimatorCullingMode.AlwaysAnimate;
                var rik = reader.AddComponent<CafeSeatedReaderIK>();
                { var so = new SerializedObject(rik); so.FindProperty("seatPoint").objectReferenceValue = seatCam; so.FindProperty("tableEdge").objectReferenceValue = edge; so.FindProperty("leftPalm").objectReferenceValue = lp; so.FindProperty("rightPalm").objectReferenceValue = rp; so.FindProperty("neckFromCamera").vector3Value = new Vector3(0f, -0.13f, -0.17f); so.FindProperty("leanDeg").floatValue = 14f; so.FindProperty("scoot").floatValue = 0.10f; so.FindProperty("elbowHint").vector3Value = new Vector3(0.40f, -0.18f, 0.05f); so.FindProperty("forearmShare").floatValue = 0.15f;
                  foreach (var (bone, pre) in new[] { ("LeftHand", "left"), ("RightHand", "right") })
                  {
                      if (HandAxes(reader, FindDeep(reader.transform, bone), out var fl, out var pl, out string info))
                      { so.FindProperty(pre + "FingersLocal").vector3Value = fl; so.FindProperty(pre + "PalmLocal").vector3Value = pl; }
                      log.AppendLine($"   mão {bone}: {info}");
                  }
                  so.ApplyModifiedPropertiesWithoutUndo(); }
                reader.SetActive(false);
                log.AppendLine($"corpo sentado da Clear: avatar {(avatar != null ? avatar.name : "-")} humano {(avatar != null && avatar.isHuman)} válido {(avatar != null && avatar.isValid)}");

                // --- a rua pela janela: um ponto lá fora, à frente dela e para o lado (não a cabeça da Marina)
                var windowFocus = new GameObject("WindowFocus").transform; windowFocus.SetParent(root, false);
                {
                    var wins = all.Where(t => t != null && t.name == "Window" && t.GetComponentInChildren<Renderer>() != null)
                        .Select(t => t.GetComponentInChildren<Renderer>().bounds).ToList();
                    foreach (var wb in wins) log.AppendLine($"   janela {V(wb.center)} tamanho {V(wb.size)} | à frente {Vector3.Dot(wb.center - seatCam.position, clearFwd):0.00} ao lado {Vector3.Dot(wb.center - seatCam.position, clearRight):0.00}");
                    var ahead = wins.Where(b => Vector3.Dot(b.center - seatCam.position, clearFwd) > 0.8f).OrderBy(b => Vector3.Distance(b.center, seatCam.position)).ToList();
                    Vector3 wp;
                    if (ahead.Count > 0)
                    {
                        var wb = ahead[0];
                        float side = Vector3.Dot(wb.center - seatCam.position, clearRight);
                        float ext = Mathf.Abs(Vector3.Dot(wb.extents, new Vector3(Mathf.Abs(clearRight.x), Mathf.Abs(clearRight.y), Mathf.Abs(clearRight.z))));
                        // a Marina está bem à frente: o olhar vai para o lado da janela, a 2/3 da borda (rua livre, não a cabeça dela)
                        float s = Mathf.Abs(side) > 0.2f ? Mathf.Sign(side) : 1f;
                        wp = seatCam.position + clearFwd * Vector3.Dot(wb.center - seatCam.position, clearFwd)
                           + clearRight * (side + s * Mathf.Max(ext * 0.66f, 0.7f));
                        wp.y = seatCam.position.y + 0.12f;
                        wp += clearFwd * 3f;   // lá fora, do outro lado do vidro
                    }
                    else wp = seatCam.position + Quaternion.AngleAxis(32f, Vector3.up) * clearFwd * 5f + Vector3.up * 0.15f;
                    windowFocus.position = wp;
                    log.AppendLine($"olhar pela janela: {V(wp)} ({(ahead.Count > 0 ? "janela à frente" : "sem janela à frente, 32° para o lado")})");
                }

                // --- a sessão
                all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();   // sem o que foi apagado acima
                var session = root.gameObject.AddComponent<CafeStudySession>();
                {
                    var so = new SerializedObject(session);
                    so.FindProperty("notesPickup").objectReferenceValue = dp;
                    var tn = so.FindProperty("tableNotes"); tn.arraySize = 1; tn.GetArrayElementAtIndex(0).objectReferenceValue = tableNotes.GetComponent<Renderer>();
                    so.FindProperty("readingNotes").objectReferenceValue = read;
                    var fs = so.FindProperty("flipSheets"); fs.arraySize = sheets.Count;
                    for (int i = 0; i < sheets.Count; i++) fs.GetArrayElementAtIndex(i).objectReferenceValue = sheets[i];
                    var fc = so.FindProperty("flipCorners"); fc.arraySize = corners.Count;
                    for (int i = 0; i < corners.Count; i++) fc.GetArrayElementAtIndex(i).objectReferenceValue = corners[i];
                    so.FindProperty("flipAxis").vector3Value = Vector3.forward;
                    so.FindProperty("flipAngle").floatValue = sheetSide < 0f ? -180f : 180f;
                    so.FindProperty("windowFocus").objectReferenceValue = windowFocus;
                    so.FindProperty("readFocus").objectReferenceValue = focus;
                    so.FindProperty("clearReader").objectReferenceValue = rik;
                    so.FindProperty("marinaWriting").objectReferenceValue = writing;
                    so.FindProperty("marinaNotes").objectReferenceValue = mn.gameObject;
                    so.FindProperty("marinaFocus").objectReferenceValue = mFocus;
                    so.FindProperty("clock").objectReferenceValue = wallClock != null ? wallClock.GetComponent<CafeClock>() : null;
                    var lights = all.Select(t => t.GetComponent<Light>()).Where(l => l != null && (l.name == "Light_Window" || l.name == "Light_AmbientRed")).ToArray();
                    var dl = so.FindProperty("dimLights"); dl.arraySize = lights.Length;
                    for (int i = 0; i < lights.Length; i++) dl.GetArrayElementAtIndex(i).objectReferenceValue = lights[i];
                    // a arrumação por trás da vitrine: o notebook vai para a mochila; a xícara da Marina vai para onde estava o celular
                    var laptop = all.FirstOrDefault(t => t.name == "Laptop" && t.GetComponentInChildren<Renderer>() != null && Vector3.Distance(t.GetComponentInChildren<Renderer>().bounds.center, read.position) < 0.5f);
                    var stow = so.FindProperty("stowDuringStudy"); stow.arraySize = laptop != null ? 1 : 0;
                    if (laptop != null) stow.GetArrayElementAtIndex(0).objectReferenceValue = laptop.gameObject;
                    // a xícara da Marina: separada do pires (ela bebe), perto da mão direita dela, com a alça para a direita
                    foreach (var c0c in all.Where(t => t != null && t.name == "CoffeeCup")) UnsplitCup(c0c);
                    all = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Transform>(true)).ToList();
                    var cup = all.Where(t => t != null && t.name == "CoffeeCup" && t.GetComponentInChildren<MeshRenderer>() != null)
                        .OrderBy(t => Vector3.Distance(t.GetComponentInChildren<MeshRenderer>().bounds.center, mn.position)).FirstOrDefault();
                    var mv = so.FindProperty("moveDuringStudy"); var mt = so.FindProperty("moveTargets");
                    Transform cupBody = null; Vector3 handleL = default, rimL = default; float rimR = 0.04f;
                    if (cup != null && Vector3.Distance(cup.GetComponentInChildren<MeshRenderer>().bounds.center, mn.position) < 0.3f)
                    {
                        cupBody = SplitCup(cup, log, out handleL, out rimL, out rimR);
                        var cupTo = new GameObject("MarinaCupDuringStudy").transform; cupTo.SetParent(root, false);
                        Transform frame = cupBody != null ? cupBody : cup;
                        Vector3 centerW = frame.TransformPoint(rimL), handleW = frame.TransformPoint(handleL);
                        Vector3 hdir = Vector3.ProjectOnPlane(handleW - centerW, Vector3.up);
                        Quaternion yaw = hdir.sqrMagnitude > 1e-8f ? Quaternion.FromToRotation(hdir.normalized, mRight) : Quaternion.identity;
                        Vector3 P = marinaSit.position + mFwd * 0.47f + mRight * 0.31f;
                        // dentro da mesa (com folga de 1,5 cm além do pires) e fora do caderno dela
                        var saucerR = cupBody != null ? cupBody.parent.Find("CupSaucer")?.GetComponent<Renderer>() : null;
                        float rs = saucerR != null ? Mathf.Max(saucerR.bounds.extents.x, saucerR.bounds.extents.z) : 0.065f;
                        var studyTable = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true))
                            .FirstOrDefault(r => Mathf.Abs(r.bounds.max.y - tableY) < 0.03f && r.bounds.size.x > 0.4f && r.bounds.size.z > 0.4f && r.bounds.min.x < readPos.x && r.bounds.max.x > readPos.x && r.bounds.min.z < readPos.z && r.bounds.max.z > readPos.z);
                        if (studyTable != null)
                        {
                            var tb = studyTable.bounds; float pad = rs + 0.015f;
                            P.x = Mathf.Clamp(P.x, tb.min.x + pad, tb.max.x - pad); P.z = Mathf.Clamp(P.z, tb.min.z + pad, tb.max.z - pad);
                        }
                        var nbm = mn.GetComponent<Renderer>().bounds; nbm.Expand(new Vector3(2f * rs + 0.02f, 0f, 2f * rs + 0.02f));
                        for (int gi = 0; gi < 40 && nbm.min.x < P.x && nbm.max.x > P.x && nbm.min.z < P.z && nbm.max.z > P.z; gi++) P += mRight * 0.005f;
                        log.AppendLine($"   pires r {rs * 100f:0.0} cm; caderno da Marina {V(mn.GetComponent<Renderer>().bounds.min)}..{V(mn.GetComponent<Renderer>().bounds.max)}");
                        Vector3 off = cup.position - centerW; off.y = 0f;
                        Vector3 to = P + yaw * off; to.y = cup.position.y;
                        cupTo.SetPositionAndRotation(to, yaw * cup.rotation);
                        mv.arraySize = 1; mv.GetArrayElementAtIndex(0).objectReferenceValue = cup;
                        mt.arraySize = 1; mt.GetArrayElementAtIndex(0).objectReferenceValue = cupTo;
                        log.AppendLine($"xícara da Marina: vai para {V(to)} (centro {V(new Vector3(P.x, centerW.y, P.z))}), alça para a direita dela; borda r {rimR:0.000} m");
                        var tableR = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<MeshRenderer>(true)).Where(r => Mathf.Abs(r.bounds.max.y - tableY) < 0.03f && r.bounds.size.x > 0.4f && r.bounds.size.z > 0.4f && r.bounds.min.x < readPos.x && r.bounds.max.x > readPos.x && r.bounds.min.z < readPos.z && r.bounds.max.z > readPos.z).ToList();
                        foreach (var tr in tableR) log.AppendLine($"   mesa do estudo: {tr.name} {V(tr.bounds.min)}..{V(tr.bounds.max)}");
                        tableR = tableR.Where(r => r.bounds.min.x < P.x && r.bounds.max.x > P.x && r.bounds.min.z < P.z && r.bounds.max.z > P.z).ToList();
                        foreach (var tr in tableR) log.AppendLine($"   mesa sob a xícara: {tr.name} margem x {Mathf.Min(P.x - tr.bounds.min.x, tr.bounds.max.x - P.x):0.00} z {Mathf.Min(P.z - tr.bounds.min.z, tr.bounds.max.z - P.z):0.00} (topo y {tr.bounds.max.y:0.000})");
                        if (tableR.Count == 0) log.AppendLine("   ATENÇÃO: nenhuma mesa sob a xícara");
                        Vector3 sh = marinaSit.position + mRight * 0.18f + Vector3.up * 0.45f;
                        log.AppendLine($"   da xícara ao ombro direito aproximado: {Vector3.Distance(new Vector3(P.x, cup.position.y, P.z), sh):0.00} m");
                    }
                    else { mv.arraySize = 0; mt.arraySize = 0; }
                    {
                        var wso = new SerializedObject(writing);
                        wso.FindProperty("cupBody").objectReferenceValue = cupBody;
                        wso.FindProperty("cupHandleLocal").vector3Value = handleL;
                        wso.FindProperty("cupRimCenterLocal").vector3Value = rimL;
                        wso.FindProperty("cupRimRadius").floatValue = rimR;
                        if (MeasureMouth(writing.GetComponent<Animator>(), log, out var mouth)) wso.FindProperty("mouthOffset").vector3Value = mouth;
                        wso.ApplyModifiedPropertiesWithoutUndo();
                    }
                    log.AppendLine($"arrumação: guarda {(laptop != null ? AnimationUtility.CalculateTransformPath(laptop, null) : "nada")}; xícara da Marina {(cup != null && mv.arraySize > 0 ? "muda de lugar" : "fica")}");
                    so.FindProperty("pageFlipSound").objectReferenceValue = pageClip;
                    so.FindProperty("penLoopSound").objectReferenceValue = penClip;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"luzes que escurecem com a meia hora: {string.Join(", ", lights.Select(l => l.name))}");
                }

                // --- diálogos: o cumprimento (novo) e o resto da conversa (depois do estudo)
                var talk = AssetDatabase.LoadAssetAtPath<DialogueData>(DialogueDir + "/Dialogue_Act1-1.asset");
                string marinaName = "Marina", clearName = null;
                {
                    var tso = new SerializedObject(talk); var lines = tso.FindProperty("lines");
                    for (int i = 0; i < lines.arraySize; i++)
                    {
                        string sp = lines.GetArrayElementAtIndex(i).FindPropertyRelative("speaker").stringValue;
                        if (sp != marinaName) { clearName = sp; break; }
                    }
                }
                clearName ??= "Você (Clear)";
                var greetPath = DialogueDir + "/Dialogue_Act1-Greeting.asset";
                var greet = AssetDatabase.LoadAssetAtPath<DialogueData>(greetPath);
                if (greet == null) { greet = ScriptableObject.CreateInstance<DialogueData>(); AssetDatabase.CreateAsset(greet, greetPath); }
                SetLines(greet, new[]
                {
                    (marinaName, "Oi! Desculpa o atraso, o ônibus demorou uma eternidade."),
                    (clearName, "Tranquilo. Tava só revisando pra prova de algoritmos. Acabei cochilando."),
                    (marinaName, "Então bora estudar um pouco. Pega suas anotações aí que eu pego as minhas."),
                });
                SetLines(talk, new[]
                {
                    (marinaName, "Ufa... meia hora e minha cabeça já tá fritando."),
                    (marinaName, "Aquela prova vai ser um massacre. Você entendeu recursão?"),
                    (clearName, "Mais ou menos. As árvores binárias ainda me confundem."),
                    (marinaName, "Relaxa, a gente revisa junto no fim de semana."),
                    (clearName, "Fechado. Obrigada por vir até aqui."),
                    (marinaName, "Imagina! Preciso ir agora, mas a gente se fala. Se cuida, tá"),
                });
                dso.FindProperty("greetingDialogue").objectReferenceValue = greet;
                dso.FindProperty("studySession").objectReferenceValue = session;
                dso.ApplyModifiedPropertiesWithoutUndo();
                AssetDatabase.SaveAssets();
                log.AppendLine($"diálogos: cumprimento (3 falas) + conversa depois do estudo (6 falas); Clear = \"{clearName}\"");

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena Cafeteria salva");
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
        }

        private static void SetLines(DialogueData d, (string speaker, string text)[] lines)
        {
            var so = new SerializedObject(d);
            var p = so.FindProperty("lines");
            p.arraySize = lines.Length;
            for (int i = 0; i < lines.Length; i++)
            {
                var e = p.GetArrayElementAtIndex(i);
                e.FindPropertyRelative("speaker").stringValue = lines[i].speaker;
                e.FindPropertyRelative("text").stringValue = lines[i].text;
            }
            so.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(d);
        }

        /// <summary>
        /// Eixos da mão no referencial do osso, medidos na malha (o modelo da Clear não tem ossos de dedo): os
        /// vértices presos à mão formam uma lâmina — o centro dela a partir do pulso dá os dedos, o eixo mais fino
        /// dá a normal da palma, e o lado é o para onde as pontas dos dedos se curvam (a palma).
        /// </summary>
        private static bool HandAxes(GameObject model, Transform hand, out Vector3 fingersLocal, out Vector3 palmLocal, out string info)
        {
            fingersLocal = Vector3.up; palmLocal = Vector3.forward; info = "sem osso";
            if (hand == null) return false;
            var pts = new List<Vector3>();
            foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                int bi = System.Array.IndexOf(smr.bones, hand);
                var mesh = smr.sharedMesh;
                if (bi < 0 || mesh == null) continue;
                var verts = mesh.vertices; var bw = mesh.boneWeights; var bp = mesh.bindposes;
                if (bw.Length != verts.Length) continue;
                for (int i = 0; i < verts.Length; i++)
                {
                    var w = bw[i];
                    float on = (w.boneIndex0 == bi ? w.weight0 : 0f) + (w.boneIndex1 == bi ? w.weight1 : 0f) + (w.boneIndex2 == bi ? w.weight2 : 0f) + (w.boneIndex3 == bi ? w.weight3 : 0f);
                    if (on >= 0.6f) pts.Add(bp[bi].MultiplyPoint3x4(verts[i]));
                }
            }
            if (pts.Count < 30) { info = $"só {pts.Count} vértices"; return false; }
            // o referencial do bindpose tem a escala do osso; só as direções importam
            Vector3 c = Vector3.zero; foreach (var p in pts) c += p; c /= pts.Count;
            Vector3 f = c.normalized;
            Vector3 u = Vector3.Cross(f, Mathf.Abs(f.y) < 0.9f ? Vector3.up : Vector3.right).normalized, v = Vector3.Cross(f, u);
            double a = 0, b = 0, cc = 0;
            foreach (var p in pts) { Vector3 d = p - c; double x = Vector3.Dot(d, u), y = Vector3.Dot(d, v); a += x * x; b += x * y; cc += y * y; }
            double phi = 0.5 * System.Math.Atan2(2 * b, a - cc) + System.Math.PI / 2;
            Vector3 n = (u * (float)System.Math.Cos(phi) + v * (float)System.Math.Sin(phi)).normalized;
            // pontas dos dedos: os 15% mais longe ao longo dos dedos
            var along = pts.Select(p => Vector3.Dot(p, f)).OrderBy(x => x).ToList();
            float cut = along[(int)(along.Count * 0.85f)];
            var tips = pts.Where(p => Vector3.Dot(p, f) >= cut).ToList();
            Vector3 tc = Vector3.zero; foreach (var p in tips) tc += p; tc /= Mathf.Max(1, tips.Count);
            float s = Vector3.Dot(tc - c, n);
            double l1 = 0.5 * (a + cc) + System.Math.Sqrt(0.25 * (a - cc) * (a - cc) + b * b), l2 = 0.5 * (a + cc) - System.Math.Sqrt(0.25 * (a - cc) * (a - cc) + b * b);
            fingersLocal = f; palmLocal = s >= 0f ? n : -n;
            info = $"{pts.Count} vértices, dedos {V(f)}, palma {V(palmLocal)} (pontas a {s * 1000f:0.0} mm do meio para a palma; lâmina {System.Math.Sqrt(l2 / System.Math.Max(l1, 1e-9)):0.00})";
            return true;
        }

        /// <summary>
        /// Só os BRAÇOS da Clear para a leitura em primeira pessoa: uma cópia da malha com os triângulos presos
        /// (≥ <paramref name="minArm"/>) aos ossos de braço, antebraço e mão. O tronco e o capuz saem — com os
        /// braços para a frente, a malha do tronco presa em parte aos braços esticava como asas entre o braço e o corpo.
        /// </summary>
        private static void KeepOnlyArms(GameObject reader, StringBuilder log, float minArm = 0.6f)
        {
            string[] armBones = { "LeftArm", "LeftForeArm", "LeftHand", "RightArm", "RightForeArm", "RightHand" };
            int n = 0;
            foreach (var smr in reader.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var src = smr.sharedMesh;
                if (src == null) continue;
                var arm = new HashSet<int>();
                for (int b = 0; b < smr.bones.Length; b++) if (smr.bones[b] != null && System.Array.IndexOf(armBones, smr.bones[b].name) >= 0) arm.Add(b);
                if (arm.Count == 0) { smr.enabled = false; continue; }
                var bw = src.boneWeights;
                float OnArm(int v)
                {
                    var w = bw[v];
                    return (arm.Contains(w.boneIndex0) ? w.weight0 : 0f) + (arm.Contains(w.boneIndex1) ? w.weight1 : 0f)
                         + (arm.Contains(w.boneIndex2) ? w.weight2 : 0f) + (arm.Contains(w.boneIndex3) ? w.weight3 : 0f);
                }
                var mesh = Object.Instantiate(src);
                mesh.name = src.name + "_ReaderArms";
                int kept = 0, total = 0;
                for (int s = 0; s < src.subMeshCount; s++)
                {
                    var tris = src.GetTriangles(s);
                    var keep = new List<int>(tris.Length);
                    for (int i = 0; i + 2 < tris.Length; i += 3)
                    {
                        total++;
                        if (OnArm(tris[i]) >= minArm && OnArm(tris[i + 1]) >= minArm && OnArm(tris[i + 2]) >= minArm)
                        { keep.Add(tris[i]); keep.Add(tris[i + 1]); keep.Add(tris[i + 2]); kept++; }
                    }
                    mesh.SetTriangles(keep, s);
                }
                // o punho do moletom: o que fica atrás do pulso passa da mão para o antebraço
                // (preso em parte à mão, esticava em pontas finas quando a mão gira para apoiar no caderno)
                int moved = 0;
                var bp = src.bindposes;
                var verts = src.vertices;
                foreach (var side in new[] { "Left", "Right" })
                {
                    int hi = -1, fi = -1;
                    for (int b = 0; b < smr.bones.Length; b++)
                    {
                        if (smr.bones[b] == null) continue;
                        if (smr.bones[b].name == side + "Hand") hi = b;
                        if (smr.bones[b].name == side + "ForeArm") fi = b;
                    }
                    if (hi < 0 || fi < 0 || hi >= bp.Length || fi >= bp.Length) continue;
                    Vector3 hp = bp[hi].inverse.MultiplyPoint3x4(Vector3.zero), fp = bp[fi].inverse.MultiplyPoint3x4(Vector3.zero);
                    Vector3 ax = (hp - fp).normalized;
                    float len = Vector3.Distance(hp, fp);
                    for (int v = 0; v < bw.Length; v++)
                    {
                        var w = bw[v];
                        float t = Vector3.Dot(verts[v] - hp, ax) / Mathf.Max(len, 1e-4f);   // < 0 = atrás do pulso
                        float keep = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.04f, 0.06f, t));
                        if (keep >= 0.999f) continue;
                        bool changed = false;
                        float give = 0f;
                        if (w.boneIndex0 == hi) { give += w.weight0 * (1f - keep); w.weight0 *= keep; changed = true; }
                        if (w.boneIndex1 == hi) { give += w.weight1 * (1f - keep); w.weight1 *= keep; changed = true; }
                        if (w.boneIndex2 == hi) { give += w.weight2 * (1f - keep); w.weight2 *= keep; changed = true; }
                        if (w.boneIndex3 == hi) { give += w.weight3 * (1f - keep); w.weight3 *= keep; changed = true; }
                        if (!changed || give <= 0f) continue;
                        if (w.boneIndex0 == fi) w.weight0 += give;
                        else if (w.boneIndex1 == fi) w.weight1 += give;
                        else if (w.boneIndex2 == fi) w.weight2 += give;
                        else if (w.boneIndex3 == fi) w.weight3 += give;
                        else
                        {
                            // o antebraço entra no lugar da menor influência
                            float m = Mathf.Min(Mathf.Min(w.weight0, w.weight1), Mathf.Min(w.weight2, w.weight3));
                            if (w.weight3 == m) { w.boneIndex3 = fi; w.weight3 += give; }
                            else if (w.weight2 == m) { w.boneIndex2 = fi; w.weight2 += give; }
                            else if (w.weight1 == m) { w.boneIndex1 = fi; w.weight1 += give; }
                            else { w.boneIndex0 = fi; w.weight0 += give; }
                        }
                        float s = w.weight0 + w.weight1 + w.weight2 + w.weight3;
                        if (s > 1e-5f) { w.weight0 /= s; w.weight1 /= s; w.weight2 /= s; w.weight3 /= s; }
                        bw[v] = w; moved++;
                    }
                }
                if (moved > 0) mesh.boneWeights = bw;
                log.AppendLine($"   punho: {moved} vértices passaram da mão para o antebraço");
                string path = $"Assets/_Project/Models/Clear/ClearReaderArms_{n++}.asset";
                if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
                AssetDatabase.CreateAsset(mesh, path);
                smr.sharedMesh = mesh;
                // a câmera fica rente aos braços: sem o avesso, a manga vista por dentro vira buracos com fios
                var mats = smr.sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    if (mats[m] == null) continue;
                    string mp = $"Assets/_Project/Models/Clear/ClearReaderArms_{mats[m].name.Replace(" ", "_")}.mat";
                    var copy = new Material(mats[m]) { name = mats[m].name + "_TwoSided" };
                    if (copy.HasProperty("_Cull")) copy.SetFloat("_Cull", 0f);
                    copy.doubleSidedGI = true;
                    if (AssetDatabase.LoadAssetAtPath<Material>(mp) != null) AssetDatabase.DeleteAsset(mp);
                    AssetDatabase.CreateAsset(copy, mp);
                    mats[m] = copy;
                }
                smr.sharedMaterials = mats;
                if (kept == 0) smr.enabled = false;
                log.AppendLine($"   braços em 1ª pessoa: {smr.name} {kept}/{total} triângulos ({path})");
            }
        }

        // --- a xícara da Marina: corpo e pires separados (a malha da Meshy é uma peça só) ------------

        private const string CupBodyMesh = CafeDir + "/MarinaCupBody.asset";
        private const string CupSaucerMesh = CafeDir + "/MarinaCupSaucer.asset";

        /// <summary>Desfaz uma separação anterior: o vapor volta para a xícara, a malha inteira volta a aparecer.</summary>
        private static void UnsplitCup(Transform cup)
        {
            var mf = cup.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name != "CupBody" && f.name != "CupSaucer");
            if (mf == null) return;
            foreach (var part in mf.transform.Cast<Transform>().Where(c => c.name == "CupBody" || c.name == "CupSaucer").ToList())
            {
                foreach (var steam in part.GetComponentsInChildren<ParticleSystem>(true).Select(p => p.transform).Where(p => p.parent == part).ToList())
                    steam.SetParent(cup, true);
                Object.DestroyImmediate(part.gameObject);
            }
            var mr = mf.GetComponent<MeshRenderer>();
            if (mr != null) mr.enabled = true;
        }

        /// <summary>
        /// Corta a malha da xícara em altura: abaixo de 25% da altura é o pires, acima é a xícara (com a alça).
        /// Os dois buracos do corte ganham tampa (fundo da xícara para baixo, fundo do pires para cima).
        /// Devolve o filho "CupBody" e, no espaço dele, o centro da alça, o centro da boca e o raio da boca (m, mundo).
        /// </summary>
        private static Transform SplitCup(Transform cup, StringBuilder log, out Vector3 handleLocal, out Vector3 rimCenterLocal, out float rimRadius)
        {
            handleLocal = rimCenterLocal = Vector3.zero; rimRadius = 0.04f;
            var mf = cup.GetComponentsInChildren<MeshFilter>(true).FirstOrDefault(f => f.name != "CupBody" && f.name != "CupSaucer");
            var mr = mf != null ? mf.GetComponent<MeshRenderer>() : null;
            if (mf == null || mr == null || mf.sharedMesh == null) { log.AppendLine("xícara: sem malha"); return null; }
            var src = mf.sharedMesh;
            var verts = src.vertices; var norms = src.normals; var uvs = src.uv; var tans = src.tangents;
            Vector3 up = mf.transform.InverseTransformDirection(Vector3.up).normalized;
            float H(Vector3 v) => Vector3.Dot(v, up);
            float hMin = verts.Min(H), hMax = verts.Max(H), height = hMax - hMin;
            float cut = hMin + 0.25f * height;
            float eps = src.bounds.size.magnitude * 1e-5f;

            // solda por posição (a Meshy duplica vértice na costura de UV)
            var weld = new int[verts.Length]; var keyOf = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < verts.Length; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(verts[i].x / eps), Mathf.RoundToInt(verts[i].y / eps), Mathf.RoundToInt(verts[i].z / eps));
                if (!keyOf.TryGetValue(k, out int w)) { w = i; keyOf[k] = i; }
                weld[i] = w;
            }

            var bodyTris = new List<int>[src.subMeshCount]; var saucerTris = new List<int>[src.subMeshCount];
            for (int s = 0; s < src.subMeshCount; s++)
            {
                bodyTris[s] = new List<int>(); saucerTris[s] = new List<int>();
                var t = src.GetTriangles(s);
                for (int i = 0; i < t.Length; i += 3)
                {
                    float c = (H(verts[t[i]]) + H(verts[t[i + 1]]) + H(verts[t[i + 2]])) / 3f;
                    var dst = c < cut ? saucerTris[s] : bodyTris[s];
                    dst.Add(t[i]); dst.Add(t[i + 1]); dst.Add(t[i + 2]);
                }
            }

            // o eixo da xícara: o centro do pires (um disco simétrico), na horizontal
            var saucerV = saucerTris.SelectMany(l => l).Distinct().Select(i => verts[i]).ToList();
            Vector3 axis = Vector3.zero; foreach (var v in saucerV) axis += v; axis /= Mathf.Max(1, saucerV.Count);
            axis -= up * H(axis);
            Vector3 Radial(Vector3 v) { var d = v - axis; return d - up * Vector3.Dot(d, up); }

            Mesh Build(List<int>[] tris, bool bottomFacesDown, string name, out int loopN)
            {
                loopN = 0;
                // borda: aresta (soldada) que só aparece num sentido
                var dir = new HashSet<long>();
                long Key(int a, int b) => ((long)a << 32) | (uint)b;
                foreach (var l in tris) for (int i = 0; i < l.Count; i += 3)
                    for (int e = 0; e < 3; e++) dir.Add(Key(weld[l[i + e]], weld[l[i + (e + 1) % 3]]));
                var next = new Dictionary<int, int>(); var rawOf = new Dictionary<int, int>();
                foreach (var l in tris) for (int i = 0; i < l.Count; i += 3)
                    for (int e = 0; e < 3; e++)
                    {
                        int a = weld[l[i + e]], b = weld[l[i + (e + 1) % 3]];
                        if (!dir.Contains(Key(b, a))) { next[a] = b; rawOf[a] = l[i + e]; }
                    }
                var loops = new List<List<int>>(); var seen = new HashSet<int>();
                foreach (var start in next.Keys)
                {
                    if (seen.Contains(start)) continue;
                    var loop = new List<int>(); int cur = start;
                    while (!seen.Contains(cur) && next.ContainsKey(cur) && loop.Count < 100000) { seen.Add(cur); loop.Add(cur); cur = next[cur]; }
                    if (cur == start && loop.Count >= 3) loops.Add(loop);
                }
                var best = loops.Where(lp => Mathf.Abs(lp.Average(i => H(verts[i])) - cut) < 0.12f * height).OrderByDescending(lp => lp.Count).FirstOrDefault();
                var nv = new List<Vector3>(); var nn = new List<Vector3>(); var nu = new List<Vector2>(); var nt = new List<Vector4>();
                var remap = new Dictionary<int, int>();
                int Use(int i)
                {
                    if (remap.TryGetValue(i, out int r)) return r;
                    r = nv.Count; remap[i] = r;
                    nv.Add(verts[i]); nn.Add(norms.Length > 0 ? norms[i] : up);
                    nu.Add(uvs.Length > 0 ? uvs[i] : Vector2.zero); nt.Add(tans.Length > 0 ? tans[i] : new Vector4(1, 0, 0, 1));
                    return r;
                }
                var outTris = tris.Select(l => l.Select(Use).ToList()).ToArray();
                if (best != null)
                {
                    loopN = best.Count;
                    Vector3 n = bottomFacesDown ? -up : up;
                    Vector3 ctr = Vector3.zero; foreach (var i in best) ctr += verts[i]; ctr /= best.Count;
                    int big = 0; for (int s = 1; s < outTris.Length; s++) if (outTris[s].Count > outTris[big].Count) big = s;
                    int c0 = nv.Count;
                    nv.Add(ctr); nn.Add(n); nu.Add(uvs.Length > 0 ? uvs[rawOf[best[0]]] : Vector2.zero); nt.Add(new Vector4(1, 0, 0, 1));
                    int first = nv.Count;
                    foreach (var i in best) { nv.Add(verts[i]); nn.Add(n); nu.Add(uvs.Length > 0 ? uvs[rawOf[i]] : Vector2.zero); nt.Add(new Vector4(1, 0, 0, 1)); }
                    for (int k = 0; k < best.Count; k++)
                    {
                        int a = first + k, b = first + (k + 1) % best.Count;
                        Vector3 fn = Vector3.Cross(nv[a] - nv[c0], nv[b] - nv[c0]);
                        if (Vector3.Dot(fn, n) >= 0f) { outTris[big].Add(c0); outTris[big].Add(a); outTris[big].Add(b); }
                        else { outTris[big].Add(c0); outTris[big].Add(b); outTris[big].Add(a); }
                    }
                }
                var m = new Mesh { name = name, indexFormat = nv.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
                m.SetVertices(nv); m.SetNormals(nn); m.SetUVs(0, nu); m.SetTangents(nt);
                m.subMeshCount = outTris.Length;
                for (int s = 0; s < outTris.Length; s++) m.SetTriangles(outTris[s], s);
                m.RecalculateBounds();
                return m;
            }

            var bodyMesh = Build(bodyTris, true, "MarinaCupBody", out int bodyLoop);
            var saucerMesh = Build(saucerTris, false, "MarinaCupSaucer", out int saucerLoop);
            Mesh Save(Mesh m, string path)
            {
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
                if (old != null) { EditorUtility.CopySerialized(m, old); Object.DestroyImmediate(m); return old; }
                AssetDatabase.CreateAsset(m, path); return m;
            }
            bodyMesh = Save(bodyMesh, CupBodyMesh); saucerMesh = Save(saucerMesh, CupSaucerMesh);

            Transform Part(string n, Mesh m)
            {
                var go = new GameObject(n); go.layer = mf.gameObject.layer;
                go.transform.SetParent(mf.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = m;
                var r = go.AddComponent<MeshRenderer>(); r.sharedMaterials = mr.sharedMaterials;
                r.shadowCastingMode = mr.shadowCastingMode; r.receiveShadows = mr.receiveShadows;
                return go.transform;
            }
            var body = Part("CupBody", bodyMesh); Part("CupSaucer", saucerMesh);
            mr.enabled = false;
            // o vapor sai do café: vai junto com a xícara
            foreach (var steam in cup.GetComponentsInChildren<ParticleSystem>(true).Select(p => p.transform).Where(p => p.parent == cup || p.parent == mf.transform).ToList())
                steam.SetParent(body, true);

            // medidas no espaço do corpo (= da malha)
            var bodyV = bodyTris.SelectMany(l => l).Distinct().Select(i => verts[i]).ToList();
            var top = bodyV.Where(v => H(v) > hMax - 0.03f * height).ToList();
            float rimR = top.Count > 0 ? top.Select(v => Radial(v).magnitude).OrderBy(x => x).ElementAt(top.Count / 2) : 0.4f * height;
            var handle = bodyV.Where(v => H(v) > hMin + 0.35f * height && H(v) < hMin + 0.93f * height && Radial(v).magnitude > rimR * 1.12f).ToList();
            Vector3 hc = Vector3.zero; foreach (var v in handle) hc += v; if (handle.Count > 0) hc /= handle.Count;
            handleLocal = hc;
            rimCenterLocal = axis + up * hMax;
            rimRadius = rimR * mf.transform.lossyScale.x;
            log.AppendLine($"xícara separada: corpo {bodyMesh.vertexCount} v (tampa {bodyLoop} v), pires {saucerMesh.vertexCount} v (tampa {saucerLoop} v); " +
                           $"altura {height * mf.transform.lossyScale.x * 100f:0.0} cm, corte a 25%; alça {handle.Count} v a {Radial(hc).magnitude / Mathf.Max(1e-6f, rimR):0.00}× o raio da boca; vapor no corpo {body.GetComponentsInChildren<ParticleSystem>(true).Length}");
            return body;
        }

        /// <summary>A boca da Marina em relação ao osso da cabeça (giro da cabeça, metros): perfil do rosto na linha do meio.</summary>
        private static bool MeasureMouth(Animator anim, StringBuilder log, out Vector3 mouthOffset)
        {
            mouthOffset = default;
            var head = anim != null ? anim.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head == null) { log.AppendLine("boca: sem osso da cabeça"); return false; }
            Vector3 fwd = Vector3.ProjectOnPlane(anim.transform.forward, Vector3.up).normalized, right = Vector3.Cross(Vector3.up, fwd);
            var front = new Dictionary<int, float>();   // faixa de 5 mm de altura → o ponto mais à frente
            foreach (var smr in anim.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var baked = new Mesh(); smr.BakeMesh(baked, true);
                var m = Matrix4x4.TRS(smr.transform.position, smr.transform.rotation, Vector3.one);
                foreach (var lv in baked.vertices)
                {
                    Vector3 d = m.MultiplyPoint3x4(lv) - head.position;
                    float h = d.y, lat = Vector3.Dot(d, right), f = Vector3.Dot(d, fwd);
                    if (h < -0.03f || h > 0.16f || Mathf.Abs(lat) > 0.012f) continue;
                    int bin = Mathf.FloorToInt(h / 0.005f);
                    if (!front.TryGetValue(bin, out float cur) || f > cur) front[bin] = f;
                }
                Object.DestroyImmediate(baked);
            }
            if (front.Count < 8) { log.AppendLine($"boca: perfil curto ({front.Count} faixas)"); return false; }
            // o nariz é o ponto mais à frente fora da franja (abaixo de 11 cm do osso)
            var nose = front.Where(kv => kv.Key * 0.005f < 0.11f).OrderByDescending(kv => kv.Value).First();
            float mouthH = nose.Key * 0.005f - 0.035f;
            int mb = Mathf.FloorToInt(mouthH / 0.005f);
            float mf = front.TryGetValue(mb, out float v0) ? v0 : nose.Value - 0.012f;
            Vector3 mouthW = head.position + Vector3.up * (mouthH + 0.0025f) + fwd * (mf + 0.004f);
            mouthOffset = Quaternion.Inverse(head.rotation) * (mouthW - head.position);
            log.AppendLine($"boca da Marina: nariz a {nose.Key * 0.5f:0.0} cm acima do osso e {nose.Value * 100f:0.0} cm à frente; boca a {mouthH * 100f:0.0} cm / {mf * 100f:0.0} cm → offset {V(mouthOffset)}");
            log.AppendLine("   perfil (cm alt: cm frente): " + string.Join(" ", front.OrderBy(kv => kv.Key).Select(kv => $"{kv.Key * 0.5f:0.#}:{kv.Value * 100f:0.0}")));
            return true;
        }

        private static Transform FindDeep(Transform t, string name)
        {
            if (t.name == name) return t;
            foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
            return null;
        }

        /// <summary>O que já está na mesa e encosta na caixa (fora a própria mesa e o caderno de cima do livro).</summary>
        private static void LogOverlaps(StringBuilder log, Scene scene, Bounds b, string what, Transform ignore)
        {
            var hits = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Renderer>(true))
                .Where(r => r.enabled && !r.transform.IsChildOf(ignore) && !r.name.Contains("CafeteriaTable") && r.bounds.Intersects(b))
                .Select(r => r.name).Distinct().ToList();
            log.AppendLine($"   {what} encosta em: {(hits.Count == 0 ? "nada" : string.Join(", ", hits))}");
        }

        /// <summary>
        /// Avatar HUMANOIDE para o corpo sentado da Clear, montado a partir do Clear.fbx (genérico, 24 ossos, sem dedos):
        /// mapeamento dos ossos e a pose de referência com os braços abertos em T (a pose do arquivo é outra).
        /// </summary>
        private static Avatar BuildClearAvatar(StringBuilder log)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(ClearFbx);
            var go = Object.Instantiate(model);
            go.name = "ClearSeatedReader";   // o mesmo nome da raiz do corpo na cena
            try
            {
                var map = new Dictionary<string, string>
                {
                    { "Hips", "Hips" }, { "Spine", "Spine02" }, { "Chest", "Spine01" }, { "UpperChest", "Spine" }, { "Neck", "neck" }, { "Head", "Head" },
                    { "LeftShoulder", "LeftShoulder" }, { "LeftUpperArm", "LeftArm" }, { "LeftLowerArm", "LeftForeArm" }, { "LeftHand", "LeftHand" },
                    { "RightShoulder", "RightShoulder" }, { "RightUpperArm", "RightArm" }, { "RightLowerArm", "RightForeArm" }, { "RightHand", "RightHand" },
                    { "LeftUpperLeg", "LeftUpLeg" }, { "LeftLowerLeg", "LeftLeg" }, { "LeftFoot", "LeftFoot" }, { "LeftToes", "LeftToeBase" },
                    { "RightUpperLeg", "RightUpLeg" }, { "RightLowerLeg", "RightLeg" }, { "RightFoot", "RightFoot" }, { "RightToes", "RightToeBase" },
                };
                Transform B(string n) => FindDeep(go.transform, n);
                // pose T: braço e antebraço apontando para o lado (horizontal), na frente do corpo dela
                var ls = B("LeftShoulder"); var rs = B("RightShoulder");
                Vector3 side = (B("RightArm").position - B("LeftArm").position); side.y = 0f; side.Normalize();   // esquerda → direita dela
                foreach (var (arm, fore, hand, dirSign) in new[] { ("LeftArm", "LeftForeArm", "LeftHand", -1f), ("RightArm", "RightForeArm", "RightHand", 1f) })
                {
                    var a = B(arm); var f = B(fore); var h = B(hand);
                    Vector3 want = side * dirSign;
                    a.rotation = Quaternion.FromToRotation(f.position - a.position, want) * a.rotation;
                    f.rotation = Quaternion.FromToRotation(h.position - f.position, want) * f.rotation;
                }
                float armDrop = Vector3.Angle(B("LeftForeArm").position - B("LeftArm").position, -side);
                var human = map.Select(kv => new HumanBone { humanName = kv.Key, boneName = kv.Value, limit = new HumanLimit { useDefaultValues = true } }).ToArray();
                var skeleton = go.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone { name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale }).ToList();
                skeleton[0] = new SkeletonBone { name = go.name, position = Vector3.zero, rotation = Quaternion.identity, scale = Vector3.one };
                var desc = new HumanDescription
                {
                    human = human, skeleton = skeleton.ToArray(),
                    upperArmTwist = 0.5f, lowerArmTwist = 0.5f, upperLegTwist = 0.5f, lowerLegTwist = 0.5f,
                    armStretch = 0.05f, legStretch = 0.05f, feetSpacing = 0f, hasTranslationDoF = false,
                };
                var av = AvatarBuilder.BuildHumanAvatar(go, desc);
                av.name = "ClearSeatedAvatar";
                var existing = AssetDatabase.LoadAssetAtPath<Avatar>(ReaderAvatar);
                if (existing != null) { EditorUtility.CopySerialized(av, existing); av = existing; }
                else AssetDatabase.CreateAsset(av, ReaderAvatar);
                log.AppendLine($"avatar da Clear sentada: humano {av.isHuman} válido {av.isValid} (braço depois do acerto a {armDrop:0}° da horizontal)");
                return av;
            }
            finally { Object.DestroyImmediate(go); }
        }
    }
}
