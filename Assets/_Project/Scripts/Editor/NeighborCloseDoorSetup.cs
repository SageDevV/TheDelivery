using System.IO;
using System.Linq;
using System.Text;
using TheDelivery.Characters;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.Playables;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// Ato 3 — o vizinho Rafael fecha a porta com a mão, com a animação feita do zero em cima da porta 303 (2026-12-21).
    /// Blender/build_neighbor_closedoor.py gera Animation/NeighborCloseDoor.fbx e Blender/neighbor_closedoor/CloseDoor_door.json
    /// (abertura da porta, peso da pegada e pulso esquerdo por quadro). Este setup:
    /// <list type="number">
    /// <item>importa o FBX como Humanoid com o avatar do BreathingIdle e a raiz toda "presa na pose" (o corpo anda dentro do clipe);</item>
    /// <item>põe o clipe no estado Closing do Neighbor.controller (com IK nos pés);</item>
    /// <item>põe o ponto de surgir no chão de verdade (antes ficava na altura da NavMesh, ~7 cm acima) e configura o
    /// <see cref="NeighborDoorCloser"/> com as curvas;</item>
    /// <item>confere o retarget: toca o clipe num boneco do BreathingIdle no lugar da cena e mede a distância de quadril,
    /// cabeça e pulso esquerdo até onde estavam no Blender.</item>
    /// </list>
    /// Marcador Temp/NeighborCloseDoor.pending → Temp/NeighborCloseDoor.txt. Idempotente.
    /// </summary>
    [InitializeOnLoad]
    public static class NeighborCloseDoorSetup
    {
        private const string Marker = "Temp/NeighborCloseDoor.pending";
        private const string ScenePath = "Assets/Scenes/Apartment.unity";
        private const string FbxPath = "Assets/_Project/Animation/NeighborCloseDoor.fbx";
        private const string IdlePath = "Assets/_Project/Animation/BreathingIdle.fbx";
        private const string JsonPath = "Blender/neighbor_closedoor/CloseDoor_door.json";
        private const string ClipName = "NeighborCloseDoor";
        private static readonly Vector3 Stand = new Vector3(1.15f, 0f, 0.30f);
        private static readonly Vector3 Face = new Vector3(-0.972f, 0f, 0.234f);

        [System.Serializable] private class Expect { public float t; public float[] wristL; public float[] hips; public float[] head; public float grip; }
        [System.Serializable] private class Data { public int fps; public int frames; public float click; public float release; public float gripH; public float[] door; public Expect[] expect; }

        static NeighborCloseDoorSetup() { EditorApplication.update += Poll; }

        private static void Poll()
        {
            if (!File.Exists(Marker) || EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            File.Delete(Marker);
            var log = new StringBuilder();
            try { Run(log); } catch (System.Exception e) { log.AppendLine("ERRO " + e); }
            log.AppendLine("FIM");
            File.WriteAllText("Temp/NeighborCloseDoor.txt", log.ToString());
        }

        [MenuItem("Tools/The Delivery/Ato 3 - Vizinho fecha a porta (animação nova)")]
        private static void Menu() { File.WriteAllText(Marker, ""); }

        private static string V(Vector3 v) => $"({v.x:0.000}, {v.y:0.000}, {v.z:0.000})";

        private static AnimationCurve Linear(float[] t, float[] v)
        {
            var c = new AnimationCurve(t.Select((x, i) => new Keyframe(x, v[i])).ToArray());
            for (int i = 0; i < c.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(c, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(c, i, AnimationUtility.TangentMode.Linear);
            }
            return c;
        }

        private static void Run(StringBuilder log)
        {
            if (!File.Exists(JsonPath)) { log.AppendLine("sem " + JsonPath); return; }
            var data = JsonUtility.FromJson<Data>(File.ReadAllText(JsonPath));
            log.AppendLine($"curvas: {data.frames} quadros a {data.fps} fps | solta {data.release:0.00}s | clique {data.click:0.00}s | {data.expect.Length} amostras");

            // 1) importação
            var mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
            var idleAvatar = AssetDatabase.LoadAllAssetsAtPath(IdlePath).OfType<Avatar>().FirstOrDefault();
            if (mi == null || idleAvatar == null) { log.AppendLine($"faltou FBX {mi} ou avatar do idle {idleAvatar}"); return; }
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.importAnimation = true;
            mi.animationType = ModelImporterAnimationType.Human;
            // o FBX do Blender tem o nó "Armature" acima do quadril, que o avatar copiado do BreathingIdle não aceita:
            // avatar próprio (mesmo esqueleto e mesma pose de repouso, o retarget para o vizinho fica igual)
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.autoGenerateAvatarMappingIfUnspecified = true;
            mi.sourceAvatar = null;
            mi.animationCompression = ModelImporterAnimationCompression.Off;
            var takes = mi.defaultClipAnimations;
            if (takes.Length == 0)
            {
                // importação anterior falhou (rig inválido): reimporta com o avatar novo antes de ler os takes
                mi.clipAnimations = new ModelImporterClipAnimation[0];
                mi.SaveAndReimport();
                mi = AssetImporter.GetAtPath(FbxPath) as ModelImporter;
                takes = mi.defaultClipAnimations;
                log.AppendLine($"reimportado com avatar próprio: {takes.Length} take(s)");
            }
            if (takes.Length == 0) { log.AppendLine("FBX sem take de animação"); return; }
            log.AppendLine($"takes: {string.Join(", ", takes.Select(k => $"{k.takeName} {k.firstFrame:0}-{k.lastFrame:0}"))}");
            var c = takes[0];
            c.name = ClipName;
            c.loopTime = false; c.loop = false;
            c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
            c.heightFromFeet = false;
            mi.clipAnimations = new[] { c };
            mi.SaveAndReimport();
            var miSo = new SerializedObject(mi);
            foreach (var p in new[] { "m_AnimationImportErrors", "m_AnimationImportWarnings", "m_AnimationRetargetingWarnings" })
            {
                var sp = miSo.FindProperty(p);
                if (sp != null && !string.IsNullOrEmpty(sp.stringValue)) log.AppendLine($"  {p}: {sp.stringValue.Trim()}");
            }
            var clip = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<AnimationClip>().FirstOrDefault(a => a.name == ClipName);
            if (clip == null) { log.AppendLine("clipe não saiu do FBX"); return; }
            var ownAvatar = AssetDatabase.LoadAllAssetsAtPath(FbxPath).OfType<Avatar>().FirstOrDefault();
            log.AppendLine($"clipe {clip.name}: {clip.length:0.000}s, {clip.frameRate:0} fps, humano {clip.isHumanMotion}, loop {clip.isLooping} | avatar {ownAvatar?.name} válido {ownAvatar != null && ownAvatar.isValid} humano {ownAvatar != null && ownAvatar.isHuman}");

            // 2) cena e controller
            var existing = UnityEngine.SceneManagement.SceneManager.GetSceneByPath(ScenePath);
            bool wasLoaded = existing.isLoaded;
            var scene = wasLoaded ? existing : EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Additive);
            if (wasLoaded && scene.isDirty) { log.AppendLine("PULEI: Apartment aberta com mudanças não salvas"); return; }
            try
            {
                var director = scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<Act3Director>(true)).FirstOrDefault();
                if (director == null) { log.AppendLine("sem Act3Director"); return; }
                var so = new SerializedObject(director);
                var door = so.FindProperty("neighborDoor").objectReferenceValue as Door;
                var neighbor = so.FindProperty("neighbor").objectReferenceValue as GameObject;
                var spawn = so.FindProperty("neighborSpawn").objectReferenceValue as Transform;
                var anim = so.FindProperty("neighborAnimator").objectReferenceValue as Animator;
                if (anim == null && neighbor != null) anim = neighbor.GetComponentInChildren<Animator>(true);
                if (door == null || neighbor == null || spawn == null || anim == null) { log.AppendLine("faltou referência no Act3Director"); return; }
                log.AppendLine($"porta {door.name} (yaw local {door.transform.localEulerAngles.y:0.0}°, fechada na cena) | vizinho {neighbor.name} ativo {neighbor.activeSelf} | Animator {anim.name} avatar {anim.avatar?.name} raiz-movimento {anim.applyRootMotion}");

                var ctrl = anim.runtimeAnimatorController as AnimatorController;
                if (ctrl == null) { log.AppendLine("Animator sem AnimatorController"); return; }
                var layers = ctrl.layers;
                var st = layers[0].stateMachine.states.Select(s => s.state).FirstOrDefault(s => s.name == "Closing");
                if (st == null) { log.AppendLine("estado Closing não existe"); return; }
                log.AppendLine($"Closing: {(st.motion != null ? st.motion.name : "-")} → {clip.name} | IK pés {st.iKOnFeet} → True | IK Pass {layers[0].iKPass} | saídas: {string.Join(", ", st.transitions.Select(t => $"{t.destinationState?.name} (exit {t.hasExitTime} {t.exitTime:0.00})"))}");
                foreach (var s in layers[0].stateMachine.states.Select(x => x.state))
                    foreach (var t in s.transitions.Where(t => t.destinationState == st))
                        log.AppendLine($"  entra de {s.name}: {t.duration:0.00}{(t.hasFixedDuration ? "s" : "")} exit {t.hasExitTime}");
                Undo.RecordObject(st, "Closing novo");
                st.motion = clip; st.iKOnFeet = true;
                if (!layers[0].iKPass) { layers[0].iKPass = true; ctrl.layers = layers; }
                EditorUtility.SetDirty(st); EditorUtility.SetDirty(ctrl);
                AssetDatabase.SaveAssets();

                // 3) chão de verdade sob o ponto de surgir
                Quaternion closedRot = door.transform.rotation;
                Vector3 hinge = door.transform.position;
                Vector3 stand = hinge + closedRot * Stand;
                var own = neighbor.GetComponentsInChildren<Collider>(true).Concat(door.GetComponentsInChildren<Collider>(true)).ToList();
                var hits = Physics.RaycastAll(new Vector3(stand.x, spawn.position.y + 0.6f, stand.z), Vector3.down, 1.5f, ~0, QueryTriggerInteraction.Ignore)
                    .Where(h => !own.Contains(h.collider)).OrderBy(h => h.distance).ToArray();
                float floorY = spawn.position.y;
                if (hits.Length > 0 && Mathf.Abs(hits[0].point.y - spawn.position.y) < 0.2f) floorY = hits[0].point.y;
                log.AppendLine($"chão sob ele: {(hits.Length > 0 ? $"{hits[0].collider.name} y {hits[0].point.y:0.000}" : "nada")} | surgir antes {V(spawn.position)}");
                var tops = Object.FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude)
                    .Where(r => r.gameObject.scene == scene && r.bounds.Contains(new Vector3(stand.x, r.bounds.center.y, stand.z)) && Mathf.Abs(r.bounds.max.y - floorY) < 0.12f)
                    .Select(r => $"{r.name} topo {r.bounds.max.y:0.000}").Take(6);
                log.AppendLine($"  malhas com topo perto do chão: {string.Join(" | ", tops)}");
                stand.y = floorY;
                Undo.RecordObject(spawn, "Vizinho no chão");
                spawn.position = stand;
                EditorUtility.SetDirty(spawn);
                Undo.RecordObject(neighbor.transform, "Vizinho no chão");
                neighbor.transform.position = stand;
                EditorUtility.SetDirty(neighbor.transform);
                log.AppendLine($"surgir agora {V(stand)} (ref. fechado {V(Stand)})");

                // 4) componente
                int n = data.door.Length;
                float[] tf = Enumerable.Range(0, n).Select(i => i / (float)data.fps).ToArray();
                float[] te = data.expect.Select(e => e.t).ToArray();
                var closer = anim.GetComponent<NeighborDoorCloser>();
                if (closer == null) closer = Undo.AddComponent<NeighborDoorCloser>(anim.gameObject);
                else Undo.RecordObject(closer, "NeighborDoorCloser");
                closer.Configure(door, neighbor.transform, Stand, Face, Linear(tf, data.door), data.click,
                    Linear(te, data.expect.Select(e => e.grip).ToArray()),
                    Linear(te, data.expect.Select(e => e.wristL[0]).ToArray()),
                    Linear(te, data.expect.Select(e => e.wristL[1]).ToArray()),
                    Linear(te, data.expect.Select(e => e.wristL[2]).ToArray()));
                EditorUtility.SetDirty(closer);
                log.AppendLine($"NeighborDoorCloser configurado em {anim.name}");

                // 5) confere o retarget: o clipe num boneco do idle no lugar dele
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(IdlePath);
                var go = (GameObject)Object.Instantiate(prefab);
                go.hideFlags = HideFlags.HideAndDontSave;
                go.transform.SetPositionAndRotation(stand, Quaternion.LookRotation(closedRot * Face, Vector3.up));
                var a = go.GetComponent<Animator>() ?? go.AddComponent<Animator>();
                a.avatar = idleAvatar; a.applyRootMotion = false; a.runtimeAnimatorController = null;
                // amostrador do editor (o mesmo da janela Animation): pose humanoide do clipe no boneco, quadro a quadro
                AnimationMode.StartAnimationMode();
                try
                {
                    Vector3 W(float[] p) => hinge + closedRot * new Vector3(p[0], 0f, p[2]) + Vector3.up * (floorY + p[1] - hinge.y);
                    float worstHand = 0f, worstHips = 0f, worstHead = 0f;
                    // músculos do braço esquerdo (Humanoid): perto de ±1 é o limite da articulação; salto grande entre quadros = braço girando de repente
                    var hph = new HumanPoseHandler(idleAvatar, go.transform); var hpose = new HumanPose();
                    string[] mName = HumanTrait.MuscleName;
                    int[] armM = Enumerable.Range(0, mName.Length).Where(i => mName[i].StartsWith("Left Arm") || mName[i].StartsWith("Left Forearm") || mName[i].StartsWith("Left Hand")).ToArray();
                    var mMax = new float[mName.Length]; var mJump = new float[mName.Length]; var mPrev = new float[mName.Length]; bool first = true;
                    foreach (var e in data.expect)
                    {
                        AnimationMode.BeginSampling(); AnimationMode.SampleAnimationClip(go, clip, e.t); AnimationMode.EndSampling();
                        hph.GetHumanPose(ref hpose);
                        foreach (int i in armM)
                        {
                            float m = hpose.muscles[i];
                            mMax[i] = Mathf.Max(mMax[i], Mathf.Abs(m));
                            if (!first) mJump[i] = Mathf.Max(mJump[i], Mathf.Abs(m - mPrev[i]));
                            mPrev[i] = m;
                        }
                        first = false;
                        float dh = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.LeftHand).position, W(e.wristL));
                        float dp = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.Hips).position, W(e.hips));
                        float dd = Vector3.Distance(a.GetBoneTransform(HumanBodyBones.Head).position, W(e.head));
                        if (e.grip > 0.5f) worstHand = Mathf.Max(worstHand, dh);
                        worstHips = Mathf.Max(worstHips, dp); worstHead = Mathf.Max(worstHead, dd);
                        if (Mathf.Abs(e.t * 10f - Mathf.Round(e.t * 10f)) < 0.02f && Mathf.RoundToInt(e.t * 10f) % 3 == 0)
                            log.AppendLine($"  t {e.t:0.00} | quadril {dp * 100f:0.0} cm | cabeça {dd * 100f:0.0} cm | pulso esq {dh * 100f:0.0} cm (pegada {e.grip:0.0}) | pulso Unity {V(Quaternion.Inverse(closedRot) * (a.GetBoneTransform(HumanBodyBones.LeftHand).position - hinge))}");
                    }
                    hph.Dispose();
                    log.AppendLine("MÚSCULOS braço esq (máx |valor| de 1 = limite; maior salto por quadro): " + string.Join(" | ", armM.Select(i => $"{mName[i].Replace("Left ", "")} {mMax[i]:0.00} (salto {mJump[i]:0.00})")));
                    log.AppendLine($"RETARGET pior: quadril {worstHips * 100f:0.0} cm | cabeça {worstHead * 100f:0.0} cm | pulso esq segurando {worstHand * 100f:0.0} cm");
                }
                finally
                {
                    AnimationMode.StopAnimationMode();
                    Object.DestroyImmediate(go);
                }

                EditorSceneManager.MarkSceneDirty(scene);
                EditorSceneManager.SaveScene(scene);
                log.AppendLine("cena Apartment salva");
            }
            finally
            {
                if (!wasLoaded) EditorSceneManager.CloseScene(scene, true);
            }
        }
    }
}
