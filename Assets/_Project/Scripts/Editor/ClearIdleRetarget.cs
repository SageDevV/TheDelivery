using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// IDLE DA CLEAR = IDLE DO VIZINHO (2026-12-17, a pedido). O vizinho do Ato 3 usa o "Breathing Idle"
    /// da Mixamo (Animation/BreathingIdle.fbx, Humanoid); a Clear tem rig Generic da Meshy (Clear.fbx),
    /// então o clipe não serve direto nela. Esta ferramenta ASSA o idle no esqueleto dela:
    /// <list type="number">
    /// <item>copia o Clear.fbx para um FBX temporário importado como Humanoid (avatar automático, o mesmo
    /// caminho que funcionou no morador do Ato 6);</item>
    /// <item>lê as curvas de músculo do Breathing Idle quadro a quadro (30 fps) e aplica cada pose no avatar
    /// dela com HumanPoseHandler (o mesmo retarget do Mecanim); a mesma pose vai no modelo do vizinho: braços e pernas
    /// da Clear copiam a DIREÇÃO dos ossos dele, e o giro do antebraço/punho alinha o plano da palma (medido na malha
    /// dos dois) — só os músculos deixavam os braços dela mais abertos e a palma virada para fora;</item>
    /// <item>grava as rotações locais dos ossos (e a posição do quadril, com os pés presos na altura de
    /// repouso) num clipe Generic: Animation/ClearBreathingIdle.anim, em loop;</item>
    /// <item>troca o Idle do Clear.controller (modelo em 3ª pessoa) e o Idle do blend "Stand" do
    /// ClearFirstPerson.controller (corpo e sombra em 1ª pessoa) por esse clipe; apaga o FBX temporário.</item>
    /// </list>
    /// O Clear.fbx original não muda (andar, correr e agachar continuam os mesmos). Para voltar ao idle antigo:
    /// Tools/The Delivery/Clear - Voltar idle original. Automação: Temp/ClearIdleRetarget.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class ClearIdleRetarget
    {
        private const string SourceFbx = "Assets/_Project/Animation/BreathingIdle.fbx";
        private const string ClearFbx = "Assets/_Project/Models/Clear/Clear.fbx";
        private const string TempFbx = "Assets/_Project/Models/Clear/_ClearHumanoidTmp.fbx";
        private const string TempSourceFbx = "Assets/_Project/Animation/_BreathingIdleReadableTmp.fbx";
        private const string OutClip = "Assets/_Project/Animation/ClearBreathingIdle.anim";
        private const string ClearController = "Assets/_Project/Animation/Controllers/Clear.controller";
        private const string FirstPersonController = "Assets/_Project/Animation/Controllers/ClearFirstPerson.controller";
        private const string MarkerPath = "Temp/ClearIdleRetarget.pending";
        private const string RevertMarkerPath = "Temp/ClearIdleRevert.pending";
        private const float Fps = 30f;
        private static double nextPoll;

        static ClearIdleRetarget() => EditorApplication.update += AutoRun;

        private static void AutoRun()
        {
            if (EditorApplication.timeSinceStartup < nextPoll) return;
            nextPoll = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating) return;
            if (File.Exists(MarkerPath)) { File.Delete(MarkerPath); Run(); }
            else if (File.Exists(RevertMarkerPath)) { File.Delete(RevertMarkerPath); Revert(); }
        }

        [MenuItem("Tools/The Delivery/Clear - Idle igual ao do vizinho")]
        public static void Run()
        {
            var log = new StringBuilder("[ClearIdleRetarget]\n");
            try
            {
                var clip = Bake(ClearFbx, TempFbx, OutClip, "ClearBreathingIdle", log);
                if (clip != null) Wire(clip, log);
            }
            finally
            {
                AssetDatabase.DeleteAsset(TempFbx);
                AssetDatabase.DeleteAsset(TempSourceFbx);
                Debug.Log(log.ToString());
                File.WriteAllText("Temp/ClearIdleRetarget.log", log.ToString());
            }
        }

        [MenuItem("Tools/The Delivery/Clear - Voltar idle original")]
        public static void Revert()
        {
            var original = AssetDatabase.LoadAllAssetsAtPath(ClearFbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Idle");
            var log = new StringBuilder("[ClearIdleRetarget] revert\n");
            if (original == null) { log.AppendLine("ERRO: Idle original não encontrado no Clear.fbx"); }
            else Wire(original, log);
            Debug.Log(log.ToString());
        }

        // ---------------------------------------------------------------------------------------------

        /// <summary>Assa o Breathing Idle do vizinho no esqueleto Generic de <paramref name="modelFbx"/> (2026-12-20: também os
        /// figurantes da conversa livre, para ficarem no MESMO idle da Clear enquanto conversam). Apaga o FBX temporário.</summary>
        public static AnimationClip BakeFor(string modelFbx, string outClip, string clipName, StringBuilder log)
        {
            string tmp = System.IO.Path.GetDirectoryName(modelFbx).Replace("\\", "/") + "/_" + System.IO.Path.GetFileNameWithoutExtension(modelFbx) + "HumanoidTmp.fbx";
            try { return Bake(modelFbx, tmp, outClip, clipName, log); }
            finally { AssetDatabase.DeleteAsset(tmp); AssetDatabase.DeleteAsset(TempSourceFbx); }
        }

        private static AnimationClip Bake(string modelFbx, string tempFbx, string outClip, string clipName, StringBuilder log)
        {
            var source = AssetDatabase.LoadAllAssetsAtPath(SourceFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (source == null || !source.humanMotion) { log.AppendLine("ERRO: Breathing Idle humanoide não encontrado em " + SourceFbx); return null; }
            log.AppendLine($"fonte: {source.name}  {source.length:0.00}s  humanMotion={source.humanMotion}");

            // 1) cópia humanoide do esqueleto da Clear
            AssetDatabase.DeleteAsset(tempFbx);
            if (!AssetDatabase.CopyAsset(modelFbx, tempFbx)) { log.AppendLine("ERRO: não consegui copiar " + modelFbx); return null; }
            var src = (ModelImporter)AssetImporter.GetAtPath(modelFbx);
            var imp = (ModelImporter)AssetImporter.GetAtPath(tempFbx);
            imp.globalScale = src.globalScale;
            imp.useFileScale = src.useFileScale;
            imp.bakeAxisConversion = src.bakeAxisConversion;
            imp.animationType = ModelImporterAnimationType.Human;
            imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            imp.importAnimation = false;
            imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.isReadable = true;   // para medir o plano da palma na malha
            imp.SaveAndReimport();
            var avatar = AssetDatabase.LoadAllAssetsAtPath(tempFbx).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman) { log.AppendLine("ERRO: o esqueleto da Clear não virou avatar humanoide válido."); return null; }
            foreach (var hb in avatar.humanDescription.human.OrderBy(h => h.humanName))
                log.AppendLine($"  osso {hb.humanName,-22} ← {hb.boneName}");

            var model = AssetDatabase.LoadAssetAtPath<GameObject>(tempFbx);
            var inst = Object.Instantiate(model);
            inst.hideFlags = HideFlags.HideAndDontSave;
            GameObject srcInst = null;
            try
            {
                inst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                inst.transform.localScale = Vector3.one;
                var bones = inst.GetComponentsInChildren<Transform>(true)
                    .Where(t => t != inst.transform && t.GetComponent<Renderer>() == null)
                    .ToArray();
                string hipsName = avatar.humanDescription.human.First(h => h.humanName == "Hips").boneName;
                string lFootName = avatar.humanDescription.human.First(h => h.humanName == "LeftFoot").boneName;
                string rFootName = avatar.humanDescription.human.First(h => h.humanName == "RightFoot").boneName;
                Transform hips = bones.First(b => b.name == hipsName);
                Transform lFoot = bones.First(b => b.name == lFootName);
                Transform rFoot = bones.First(b => b.name == rFootName);
                float restFootY = Mathf.Min(lFoot.position.y, rFoot.position.y);

                // 2) curvas de músculo do clipe fonte
                var curves = new Dictionary<string, AnimationCurve>();
                foreach (var b in AnimationUtility.GetCurveBindings(source))
                    if (string.IsNullOrEmpty(b.path) && b.type == typeof(Animator))
                        curves[b.propertyName] = AnimationUtility.GetEditorCurve(source, b);
                string[] muscleNames = HumanTrait.MuscleName;
                var muscleCurves = new AnimationCurve[muscleNames.Length];
                int found = 0;
                for (int i = 0; i < muscleNames.Length; i++)
                    if (curves.TryGetValue(ClipAttribute(muscleNames[i]), out var c)) { muscleCurves[i] = c; found++; }
                log.AppendLine($"músculos no clipe: {found}/{muscleNames.Length}");
                float Eval(string n, float t, float def) => curves.TryGetValue(n, out var c) ? c.Evaluate(t) : def;

                var handler = new HumanPoseHandler(avatar, inst.transform);
                var pose = new HumanPose { muscles = new float[muscleNames.Length] };

                // o próprio vizinho (BreathingIdle.fbx no avatar dele) recebe a MESMA pose a cada quadro: os braços e as
                // pernas da Clear copiam a DIREÇÃO dos ossos dele (o retarget por músculos sozinho deixava os braços
                // dela ~15° mais abertos, por causa da pose de referência diferente dos dois rigs)
                var srcAvatar = AssetDatabase.LoadAllAssetsAtPath(SourceFbx).OfType<Avatar>().FirstOrDefault(a => a.isHuman && a.isValid);
                if (srcAvatar == null) { log.AppendLine("ERRO: avatar humanoide do vizinho não encontrado em " + SourceFbx); return null; }
                srcInst = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(SourceFbx));
                srcInst.hideFlags = HideFlags.HideAndDontSave;
                srcInst.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                var srcHandler = new HumanPoseHandler(srcAvatar, srcInst.transform);
                Transform Bone(Avatar av, GameObject root, string human)
                {
                    string n = av.humanDescription.human.FirstOrDefault(h => h.humanName == human).boneName;
                    return string.IsNullOrEmpty(n) ? null : root.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == n);
                }
                // BRAÇOS E PERNAS: cada osso aponta para onde aponta o do vizinho (de pai para filho)
                string[][] chains =
                {
                    new[] { "LeftUpperArm", "LeftLowerArm" }, new[] { "LeftLowerArm", "LeftHand" },
                    new[] { "RightUpperArm", "RightLowerArm" }, new[] { "RightLowerArm", "RightHand" },
                    new[] { "LeftUpperLeg", "LeftLowerLeg" }, new[] { "LeftLowerLeg", "LeftFoot" }, new[] { "LeftFoot", "LeftToes" },
                    new[] { "RightUpperLeg", "RightLowerLeg" }, new[] { "RightLowerLeg", "RightFoot" }, new[] { "RightFoot", "RightToes" },
                };
                var dstChain = chains.Select(c => (Bone(avatar, inst, c[0]), Bone(avatar, inst, c[1]))).ToArray();
                var srcChain = chains.Select(c => (Bone(srcAvatar, srcInst, c[0]), Bone(srcAvatar, srcInst, c[1]))).ToArray();
                var fixSum = new float[chains.Length];
                for (int k = 0; k < chains.Length; k++)
                    if (dstChain[k].Item1 == null || dstChain[k].Item2 == null || srcChain[k].Item1 == null || srcChain[k].Item2 == null)
                        log.AppendLine("  AVISO: cadeia sem osso: " + string.Join("→", chains[k]));

                // MÃOS: giro do antebraço/punho para a palma ficar virada como a dele. As poses de ligação dos dois
                // rigs não giram os ossos do mesmo jeito (copiar a rotação inteira virava a palma para a frente), então
                // o plano da palma é MEDIDO na malha de cada um (PCA dos vértices da mão, no espaço do osso da mão)
                var sides = new[] { "Left", "Right" };
                var dFore = sides.Select(sd => Bone(avatar, inst, sd + "LowerArm")).ToArray();
                var dHand = sides.Select(sd => Bone(avatar, inst, sd + "Hand")).ToArray();
                var sHand = sides.Select(sd => Bone(srcAvatar, srcInst, sd + "Hand")).ToArray();
                var dPalm = new Vector3[2]; var sPalm = new Vector3[2]; var twistSum = new float[2];
                var palmOk = new bool[2];
                GameObject srcMeshInst = null;
                try
                {
                    srcMeshInst = ReadableCopy(SourceFbx, TempSourceFbx, srcInst, log);
                    for (int sd = 0; sd < 2; sd++)
                    {
                        int nd = PalmNormal(inst, dHand[sd], out dPalm[sd]);
                        Transform sh = srcMeshInst == srcInst ? sHand[sd] : srcMeshInst.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => sHand[sd] != null && t.name == sHand[sd].name);
                        int ns = PalmNormal(srcMeshInst, sh, out sPalm[sd]);
                        palmOk[sd] = nd >= 20 && ns >= 20;
                        log.AppendLine($"  palma {sides[sd]}: {nd} vértices na Clear, {ns} no vizinho{(palmOk[sd] ? "" : "  → SEM correção de giro")}");
                    }
                }
                finally
                {
                    if (srcMeshInst != null && srcMeshInst != srcInst) Object.DestroyImmediate(srcMeshInst);
                    AssetDatabase.DeleteAsset(TempSourceFbx);
                }
                int frames = Mathf.Max(2, Mathf.RoundToInt(source.length * Fps) + 1);
                var rot = new Quaternion[bones.Length][];
                for (int b = 0; b < bones.Length; b++) rot[b] = new Quaternion[frames];
                var hipsPos = new Vector3[frames];
                float minDy = float.MaxValue, maxDy = float.MinValue;
                Vector2 footXZMin = new Vector2(float.MaxValue, float.MaxValue), footXZMax = new Vector2(float.MinValue, float.MinValue);

                for (int f = 0; f < frames; f++)
                {
                    float t = Mathf.Min(source.length, f / Fps);
                    pose.bodyPosition = new Vector3(Eval("RootT.x", t, 0f), Eval("RootT.y", t, 1f), Eval("RootT.z", t, 0f));
                    pose.bodyRotation = new Quaternion(Eval("RootQ.x", t, 0f), Eval("RootQ.y", t, 0f), Eval("RootQ.z", t, 0f), Eval("RootQ.w", t, 1f)).normalized;
                    for (int i = 0; i < muscleNames.Length; i++) pose.muscles[i] = muscleCurves[i] != null ? muscleCurves[i].Evaluate(t) : 0f;
                    handler.SetHumanPose(ref pose);
                    var srcPose = pose; srcPose.muscles = (float[])pose.muscles.Clone();
                    srcHandler.SetHumanPose(ref srcPose);
                    for (int k = 0; k < chains.Length; k++)
                    {
                        var (a, b) = dstChain[k]; var (sa, sb) = srcChain[k];
                        if (a == null || b == null || sa == null || sb == null) continue;
                        Vector3 want = (sb.position - sa.position).normalized, have = (b.position - a.position).normalized;
                        fixSum[k] += Vector3.Angle(have, want);
                        a.rotation = Quaternion.FromToRotation(have, want) * a.rotation;
                    }
                    for (int sd = 0; sd < 2; sd++)
                    {
                        if (!palmOk[sd]) continue;
                        Vector3 axis = (dHand[sd].position - dFore[sd].position).normalized;
                        Vector3 target = sHand[sd].rotation * sPalm[sd];
                        float th = Twist(dHand[sd].rotation * dPalm[sd], target, axis);
                        twistSum[sd] += Mathf.Abs(th);
                        dFore[sd].rotation = Quaternion.AngleAxis(th * 0.5f, axis) * dFore[sd].rotation;   // metade no antebraço
                        float th2 = Twist(dHand[sd].rotation * dPalm[sd], target, axis);
                        dHand[sd].rotation = Quaternion.AngleAxis(th2, axis) * dHand[sd].rotation;          // resto no punho
                    }

                    // pés na altura de repouso (o retarget sem IK de pés pode afundar/levantar o corpo alguns mm)
                    float dy = restFootY - Mathf.Min(lFoot.position.y, rFoot.position.y);
                    hips.position += Vector3.up * dy;
                    minDy = Mathf.Min(minDy, dy); maxDy = Mathf.Max(maxDy, dy);
                    Vector2 fx = new Vector2((lFoot.position.x + rFoot.position.x) * 0.5f, (lFoot.position.z + rFoot.position.z) * 0.5f);
                    footXZMin = Vector2.Min(footXZMin, fx); footXZMax = Vector2.Max(footXZMax, fx);

                    for (int b = 0; b < bones.Length; b++)
                    {
                        Quaternion q = bones[b].localRotation;
                        if (f > 0 && Quaternion.Dot(q, rot[b][f - 1]) < 0f) q = new Quaternion(-q.x, -q.y, -q.z, -q.w);
                        rot[b][f] = q;
                    }
                    hipsPos[f] = hips.localPosition;
                }
                handler.Dispose();
                srcHandler.Dispose();
                for (int k = 0; k < chains.Length; k++) log.AppendLine($"  direção do vizinho {string.Join("→", chains[k]),-28} correção média {fixSum[k] / frames:0.0}°");
                for (int sd = 0; sd < 2; sd++) log.AppendLine($"  giro da palma {sides[sd],-5} correção média {twistSum[sd] / frames:0.0}°");
                log.AppendLine($"quadros: {frames}  correção dos pés: {minDy * 100f:0.0}..{maxDy * 100f:0.0} cm  deriva dos pés XZ: {(footXZMax - footXZMin).magnitude * 100f:0.0} cm");

                // 3) clipe Generic
                var clip = new AnimationClip { name = clipName, frameRate = Fps };
                var bindings = new List<EditorCurveBinding>();
                var outCurves = new List<AnimationCurve>();
                int keys = 0, animatedBones = 0;
                for (int b = 0; b < bones.Length; b++)
                {
                    string path = AnimationUtility.CalculateTransformPath(bones[b], inst.transform);
                    bool moves = false;
                    for (int f = 1; f < frames && !moves; f++) moves = Quaternion.Angle(rot[b][0], rot[b][f]) > 0.01f;
                    if (moves) animatedBones++;
                    // um conjunto de chaves por osso para as 4 componentes (o Unity junta as 4 numa curva de quaternion)
                    var q4 = new float[4][];
                    for (int k = 0; k < 4; k++) { q4[k] = new float[frames]; for (int f = 0; f < frames; f++) q4[k][f] = rot[b][f][k]; }
                    var at = moves ? KeyFrames(q4, 0.0005f) : new List<int> { 0, frames - 1 };
                    for (int k = 0; k < 4; k++)
                    {
                        var curve = Curve(q4[k], at);
                        keys += curve.length;
                        bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalRotation." + "xyzw"[k]));
                        outCurves.Add(curve);
                    }
                    if (bones[b] == hips)
                    {
                        var p3 = new float[3][];
                        for (int k = 0; k < 3; k++) { p3[k] = new float[frames]; for (int f = 0; f < frames; f++) p3[k][f] = hipsPos[f][k]; }
                        var atp = KeyFrames(p3, 0.0003f);
                        for (int k = 0; k < 3; k++)
                        {
                            var curve = Curve(p3[k], atp);
                            keys += curve.length;
                            bindings.Add(EditorCurveBinding.FloatCurve(path, typeof(Transform), "m_LocalPosition." + "xyz"[k]));
                            outCurves.Add(curve);
                        }
                    }
                }
                AnimationUtility.SetEditorCurves(clip, bindings.ToArray(), outCurves.ToArray());
                var settings = AnimationUtility.GetAnimationClipSettings(clip);
                settings.loopTime = true;
                AnimationUtility.SetAnimationClipSettings(clip, settings);
                clip.EnsureQuaternionContinuity();

                // mesmas rotas de ossos que os clipes do Clear.fbx?
                var refClip = AssetDatabase.LoadAllAssetsAtPath(modelFbx).OfType<AnimationClip>().FirstOrDefault(c => c.name == "Idle") ?? AssetDatabase.LoadAllAssetsAtPath(modelFbx).OfType<AnimationClip>().FirstOrDefault(c => !c.name.StartsWith("__preview__"));
                if (refClip != null)
                {
                    var refPaths = new HashSet<string>(AnimationUtility.GetCurveBindings(refClip).Select(x => x.path));
                    var mine = new HashSet<string>(bindings.Select(x => x.path));
                    log.AppendLine($"rotas: {mine.Count} no clipe novo, {refPaths.Count} no Idle original, {mine.Intersect(refPaths).Count()} em comum");
                }
                log.AppendLine($"ossos que se mexem: {animatedBones}/{bones.Length}  chaves: {keys}");

                var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(outClip);
                if (existing != null) { EditorUtility.CopySerialized(clip, existing); existing.name = clipName; EditorUtility.SetDirty(existing); clip = existing; }
                else AssetDatabase.CreateAsset(clip, outClip);
                AssetDatabase.SaveAssets();
                log.AppendLine("salvo: " + outClip);
                return AssetDatabase.LoadAssetAtPath<AnimationClip>(outClip);
            }
            finally { Object.DestroyImmediate(inst); if (srcInst != null) Object.DestroyImmediate(srcInst); }
        }

        /// <summary>Liga o clipe como Idle nos dois controllers da Clear.</summary>
        private static void Wire(AnimationClip idle, StringBuilder log)
        {
            var c3 = AssetDatabase.LoadAssetAtPath<AnimatorController>(ClearController);
            if (c3 != null)
            {
                foreach (var s in c3.layers[0].stateMachine.states)
                    if (s.state.name == "Idle") { s.state.motion = idle; log.AppendLine("Clear.controller: Idle → " + idle.name); }
                EditorUtility.SetDirty(c3);
            }
            var c1 = AssetDatabase.LoadAssetAtPath<AnimatorController>(FirstPersonController);
            if (c1 != null)
            {
                foreach (var s in c1.layers[0].stateMachine.states)
                    if (s.state.motion is BlendTree tree)
                    {
                        var ch = tree.children;
                        for (int i = 0; i < ch.Length; i++)
                            if (Mathf.Approximately(ch[i].threshold, 0f) && ch[i].motion is AnimationClip)
                            { ch[i].motion = idle; log.AppendLine($"ClearFirstPerson.controller: {s.state.name}[{i}] (Speed 0) → {idle.name}"); }
                        tree.children = ch;
                        EditorUtility.SetDirty(tree);
                    }
                EditorUtility.SetDirty(c1);
            }
            AssetDatabase.SaveAssets();
        }

        /// <summary>Instância com malha legível do modelo (a própria, se já for legível; senão uma cópia temporária do FBX).</summary>
        private static GameObject ReadableCopy(string fbx, string tmp, GameObject inst, StringBuilder log)
        {
            var smr = inst.GetComponentInChildren<SkinnedMeshRenderer>(true);
            if (smr != null && smr.sharedMesh != null && smr.sharedMesh.isReadable) return inst;
            AssetDatabase.DeleteAsset(tmp);
            if (!AssetDatabase.CopyAsset(fbx, tmp)) { log.AppendLine("  AVISO: não copiei " + fbx); return inst; }
            var imp = (ModelImporter)AssetImporter.GetAtPath(tmp);
            imp.isReadable = true; imp.importAnimation = false; imp.materialImportMode = ModelImporterMaterialImportMode.None;
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.SaveAndReimport();
            var copy = Object.Instantiate(AssetDatabase.LoadAssetAtPath<GameObject>(tmp));
            copy.hideFlags = HideFlags.HideAndDontSave;
            return copy;
        }

        /// <summary>Normal do plano da palma no espaço do osso da mão (pose de ligação): menor eixo da PCA dos vértices
        /// presos (peso ≥ 0,5) à mão e aos dedos. Devolve quantos vértices entraram.</summary>
        private static int PalmNormal(GameObject root, Transform hand, out Vector3 normal)
        {
            normal = Vector3.up;
            if (hand == null) return 0;
            var pts = new List<Vector3>();
            foreach (var smr in root.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var mesh = smr.sharedMesh;
                if (mesh == null || !mesh.isReadable) continue;
                var bones = smr.bones;
                int hi = System.Array.IndexOf(bones, hand);
                if (hi < 0) continue;
                var inHand = bones.Select(b => b != null && (b == hand || b.IsChildOf(hand))).ToArray();
                Matrix4x4 bp = mesh.bindposes[hi];
                var verts = mesh.vertices; var bw = mesh.boneWeights;
                for (int v = 0; v < verts.Length; v++)
                {
                    var w = bw[v];
                    float sum = (inHand[w.boneIndex0] ? w.weight0 : 0f) + (inHand[w.boneIndex1] ? w.weight1 : 0f)
                              + (inHand[w.boneIndex2] ? w.weight2 : 0f) + (inHand[w.boneIndex3] ? w.weight3 : 0f);
                    if (sum >= 0.5f) pts.Add(bp.MultiplyPoint3x4(verts[v]));
                }
            }
            if (pts.Count < 3) return pts.Count;
            normal = SmallestAxis(pts);
            // lado da palma: na pose de ligação (T ou A) a palma dos dois rigs aponta para BAIXO
            if ((hand.rotation * normal).y > 0f) normal = -normal;
            return pts.Count;
        }

        /// <summary>Menor eixo principal (Jacobi na covariância 3×3).</summary>
        private static Vector3 SmallestAxis(List<Vector3> pts)
        {
            Vector3 m = Vector3.zero; foreach (var p in pts) m += p; m /= pts.Count;
            var a = new double[3, 3];
            foreach (var p in pts)
            {
                Vector3 d = p - m; double[] x = { d.x, d.y, d.z };
                for (int i = 0; i < 3; i++) for (int j = 0; j < 3; j++) a[i, j] += x[i] * x[j];
            }
            var v = new double[3, 3] { { 1, 0, 0 }, { 0, 1, 0 }, { 0, 0, 1 } };
            for (int sweep = 0; sweep < 60; sweep++)
                for (int p = 0; p < 2; p++)
                    for (int q = p + 1; q < 3; q++)
                    {
                        if (System.Math.Abs(a[p, q]) < 1e-14) continue;
                        double theta = (a[q, q] - a[p, p]) / (2 * a[p, q]);
                        double t = (theta >= 0 ? 1 : -1) / (System.Math.Abs(theta) + System.Math.Sqrt(theta * theta + 1));
                        double c = 1 / System.Math.Sqrt(t * t + 1), s = t * c;
                        for (int k = 0; k < 3; k++) { double akp = a[k, p], akq = a[k, q]; a[k, p] = c * akp - s * akq; a[k, q] = s * akp + c * akq; }
                        for (int k = 0; k < 3; k++) { double apk = a[p, k], aqk = a[q, k]; a[p, k] = c * apk - s * aqk; a[q, k] = s * apk + c * aqk; }
                        for (int k = 0; k < 3; k++) { double vkp = v[k, p], vkq = v[k, q]; v[k, p] = c * vkp - s * vkq; v[k, q] = s * vkp + c * vkq; }
                    }
            int mi = 0; for (int i = 1; i < 3; i++) if (a[i, i] < a[mi, mi]) mi = i;
            return new Vector3((float)v[0, mi], (float)v[1, mi], (float)v[2, mi]).normalized;
        }

        /// <summary>Giro (graus) em torno de <paramref name="axis"/> que alinha o plano de normal <paramref name="from"/> ao de
        /// <paramref name="to"/> (as normais já vêm com o lado da palma resolvido em <see cref="PalmNormal"/>).</summary>
        private static float Twist(Vector3 from, Vector3 to, Vector3 axis)
        {
            Vector3 a = Vector3.ProjectOnPlane(from, axis), b = Vector3.ProjectOnPlane(to, axis);
            if (a.sqrMagnitude < 1e-8f || b.sqrMagnitude < 1e-8f) return 0f;
            return Vector3.SignedAngle(a, b, axis);
        }

        /// <summary>"Left Thumb 1 Stretched" (HumanTrait) → "LeftHand.Thumb.1 Stretched" (nome da curva no clipe).</summary>
        private static string ClipAttribute(string muscle)
        {
            var m = Regex.Match(muscle, @"^(Left|Right) (Thumb|Index|Middle|Ring|Little) (.+)$");
            return m.Success ? $"{m.Groups[1].Value}Hand.{m.Groups[2].Value}.{m.Groups[3].Value}" : muscle;
        }

        /// <summary>Quadros a manter: os que a interpolação linear (em todas as componentes juntas) não reproduz com erro &lt; eps.</summary>
        private static List<int> KeyFrames(float[][] ch, float eps)
        {
            int n = ch[0].Length;
            var keep = new List<int> { 0 };
            int last = 0;
            for (int i = 1; i < n - 1; i++)
            {
                bool ok = true;
                for (int j = last + 1; j <= i && ok; j++)
                {
                    float u = (float)(j - last) / (i + 1 - last);
                    foreach (var v in ch)
                        if (Mathf.Abs(Mathf.Lerp(v[last], v[i + 1], u) - v[j]) >= eps) { ok = false; break; }
                }
                if (!ok) { keep.Add(i); last = i; }
            }
            keep.Add(n - 1);
            return keep;
        }

        /// <summary>Curva com chaves lineares nos quadros dados.</summary>
        private static AnimationCurve Curve(float[] v, List<int> at)
        {
            var curve = new AnimationCurve(at.Select(i => new Keyframe(i / Fps, v[i])).ToArray());
            for (int i = 0; i < curve.length; i++)
            {
                AnimationUtility.SetKeyLeftTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
                AnimationUtility.SetKeyRightTangentMode(curve, i, AnimationUtility.TangentMode.Linear);
            }
            return curve;
        }
    }
}
