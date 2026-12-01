using System.Linq;
using TheDelivery.Act5;
using TheDelivery.AI;
using TheDelivery.FX;
using TheDelivery.Interaction;
using TheDelivery.Narrative;
using TheDelivery.Player;
using UnityEditor;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// SONS DO ATO 5 (fase 4, 2026-11-26; ElevenLabs, flow "The Delivery - Ato 5 (navio)"). Liga os 18 sons às peças do
    /// navio: ambiente em loop, gemidos do casco (avulsos), gotas no metal/água (DripEmitter), passos na água (WaterZone),
    /// partida e motor dos geradores, portão subindo, bipe do painel, cela, gancho, chapa, balde, sinais do Lenin (porta,
    /// passos e cantarolar ao longe), passos do Lenin (CreatureFootsteps) e passos da Clear no aço. Chamado no fim do
    /// <see cref="ShipFinishSetup"/>.
    /// </summary>
    public static class ShipAudioSetup
    {
        private static AudioClip C(string n)
        {
            foreach (var e in new[] { ".wav", ".mp3", ".ogg" })
            {
                var c = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/SoundEffects/" + n + e);
                if (c != null) return c;
            }
            return null;
        }
        private static AudioClip[] Many(string prefix, int n) =>
            Enumerable.Range(1, n).Select(i => C($"{prefix}_{i:00}")).Where(c => c != null).ToArray();

        private static void Set(Object o, string prop, Object v)
        {
            var so = new SerializedObject(o); var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning($"[ShipAudio] {o.GetType().Name}.{prop} não existe"); return; }
            p.objectReferenceValue = v; so.ApplyModifiedPropertiesWithoutUndo();
        }
        private static void SetArr(Object o, string prop, AudioClip[] v)
        {
            var so = new SerializedObject(o); var p = so.FindProperty(prop);
            if (p == null) { Debug.LogWarning($"[ShipAudio] {o.GetType().Name}.{prop} não existe"); return; }
            p.arraySize = v.Length; for (int i = 0; i < v.Length; i++) p.GetArrayElementAtIndex(i).objectReferenceValue = v[i];
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        public static void Apply(Transform R, Scene scene, System.Text.StringBuilder log)
        {
            int n = 0;
            // ambiente do porão (2D, loop) + gemidos avulsos do casco
            var amb = new GameObject("ShipAudio"); amb.transform.SetParent(R, false);
            var src = amb.AddComponent<AudioSource>();
            src.clip = C("ShipAmbienceLoop"); src.loop = true; src.playOnAwake = true; src.volume = 0.85f; src.spatialBlend = 0f;
            var groans = amb.AddComponent<AmbientOneShots>();
            SetArr(groans, "clips", Many("ShipHullGroan", 4)); n += 2;

            var motion = new SerializedObject(amb.AddComponent<ShipMotion>());
            var chains = R.Find("Dressing").Cast<Transform>().Where(t => t.name.StartsWith("HangingChain")).ToArray();
            var chainRefs = motion.FindProperty("chains");
            chainRefs.arraySize = chains.Length;
            for (int i = 0; i < chains.Length; i++) chainRefs.GetArrayElementAtIndex(i).objectReferenceValue = chains[i];
            motion.FindProperty("water").objectReferenceValue = R.GetComponentInChildren<WaterRipples>();
            motion.ApplyModifiedPropertiesWithoutUndo();

            // gotas
            var metal = Many("ShipDripMetal", 4); var water = Many("ShipDripWater", 4);
            foreach (var de in R.GetComponentsInChildren<DripEmitter>(true))
            {
                var so = new SerializedObject(de); bool wet = so.FindProperty("wet").boolValue;
                de.SetImpactClips(wet ? water : metal); EditorUtility.SetDirty(de);
                SetArr(de, "impactClips", wet ? water : metal);
            }
            n += 2;

            // água: passos de quem anda dentro dela
            var dripMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/_Project/Materials/Ship/Ship_Drip.mat");
            foreach (var wz in R.GetComponentsInChildren<WaterZone>(true)) { SetArr(wz, "wadeSteps", Many("ShipWadeStep", 6)); Set(wz, "splashMaterial", dripMat); }
            n++;

            // geradores
            foreach (var g in R.GetComponentsInChildren<GeneratorStation>(true))
            { Set(g, "startClip", C("ShipGeneratorStart")); Set(g, "runLoop", C("ShipGeneratorLoop")); }
            n += 2;

            // portão e painel
            foreach (var gate in R.GetComponentsInChildren<ShipGate>(true))
            { Set(gate, "openClip", C("ShipGateOpen")); Set(gate, "powerClip", C("ShipPanelBeep")); }
            n += 2;

            // puzzle da cela
            foreach (var pz in R.GetComponentsInChildren<PuzzleInteractable>(true))
            {
                string clip = pz.Id switch
                {
                    "CellLock" => "ShipCellUnlock", "KeyReach" => "ShipHookKey", "LoosePanel" => "ShipPanelPry", "Bucket" => "ShipBucket", _ => null
                };
                if (clip != null) Set(pz, "useClip", C(clip));
            }
            var door = R.GetComponentsInChildren<Door>(true).FirstOrDefault(d => d.name == "CellDoor");
            if (door != null) Set(door, "openClip", null);       // o rangido já está no som da fechadura
            n += 4;

            // diretor: sinais do Lenin + passos da Clear no aço
            var dir = Object.FindObjectsByType<Act5Director>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(d => d.gameObject.scene == scene);
            if (dir != null)
            {
                SetArr(dir, "signalClips", new[] { C("ShipDistantSlam"), C("ShipDistantSteps"), C("ShipLeninHumming") }.Where(c => c != null).ToArray());
                SetArr(dir, "shipFootsteps", Many("ShipClearStep", 8));
                Set(dir, "flashlightClick", C("PhoneTap_01"));
                Set(dir, "stalledStarter", C("ShipGeneratorStall"));
                Set(dir, "huntDoor", C("ShipHuntDoor"));
                if (!dir.TryGetComponent<ChaseMusic>(out var chase)) chase = dir.gameObject.AddComponent<ChaseMusic>();
                Set(chase, "chaseLoop", C("KillerChaseLoop"));
                Set(chase, "chaseSting", C("KillerChaseSting"));
                n += 8;
            }

            // passos do Lenin no aço
            var lenin = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.gameObject.scene == scene);
            if (lenin != null)
            {
                var fs = lenin.GetComponent<CreatureFootsteps>(); if (fs == null) fs = lenin.gameObject.AddComponent<CreatureFootsteps>();
                var so = new SerializedObject(fs);
                so.FindProperty("enableFootsteps").boolValue = true;
                so.FindProperty("footstepMode").intValue = (int)FootstepMode.PerStepClips;
                var arr = so.FindProperty("footstepClips"); var steps = Many("ShipLeninStep", 8);
                arr.arraySize = steps.Length; for (int i = 0; i < steps.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = steps[i];
                so.FindProperty("stepCadence").intValue = (int)FootstepCadence.Distance;
                so.FindProperty("stepStride").floatValue = 0.8f;
                so.FindProperty("stepPitchRange").vector2Value = new Vector2(0.93f, 1.04f);
                so.FindProperty("stepVolume").floatValue = 0.95f;
                so.FindProperty("basePitch").floatValue = 1f;
                so.FindProperty("matchPitchToPace").boolValue = false;
                so.FindProperty("spatialBlend").floatValue = 1f;
                so.FindProperty("minDistance").floatValue = 1.5f;
                so.FindProperty("maxDistance").floatValue = 24f;
                so.ApplyModifiedPropertiesWithoutUndo();
                n++;
            }
            ApplyHides(R, scene, log); n++;
            ApplyFlashlight(scene, log);
            log.AppendLine($"Sons do Ato 5 ligados ({n} ligações).");
        }

        /// <summary>Esconderijos do navio (2026-11-30): o "abre e puxa" do Ato 4 no Lenin e o som de cada esconderijo.
        /// Também roda sozinho na cena atual (marcador Temp/ShipHideAudio.pending), sem reconstruir o navio.</summary>
        /// <summary>Ato 4 (2026-11-30): o farfalhar ao guardar o celular e o arrasto do sequestro no Act4Director do
        /// Apartamento. Marcador próprio Temp/Act4PocketDrag.pending (não reconstrói nada).</summary>
        public static string ApplyAct4PocketDrag()
        {
            const string path = "Assets/Scenes/Apartment.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            try
            {
                var dir = Object.FindObjectsByType<Act4Director>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.gameObject.scene == scene);
                if (dir == null) return "SEM Act4Director";
                Set(dir, "pocketPhoneSound", C("ClearClothRustle_02"));
                Set(dir, "kidnapDragSound", C("BodyDragKidnap"));
                UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                return "Act4Director: pocketPhoneSound=ClearClothRustle_02, kidnapDragSound=BodyDragKidnap";
            }
            finally { if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
        }

        private static double nextPocket;
        [InitializeOnLoadMethod]
        private static void WatchPocket() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextPocket) return; nextPocket = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !System.IO.File.Exists("Temp/Act4PocketDrag.pending")) return;
            System.IO.File.Delete("Temp/Act4PocketDrag.pending");
            string r = ApplyAct4PocketDrag();
            System.IO.File.WriteAllText("Temp/Act4PocketDrag.txt", r);
            Debug.Log("[Act4PocketDrag] " + r);
        };

        /// <summary>Lanterna com bateria fraca (2026-11-30): os chiados FlickerBuzz_01..04 (ElevenLabs, do Ato 3) no diretor.</summary>
        public static void ApplyFlashlight(Scene scene, System.Text.StringBuilder log)
        {
            var dir = Object.FindObjectsByType<Act5Director>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.gameObject.scene == scene);
            if (dir == null) { log.AppendLine("Lanterna: SEM Act5Director"); return; }
            var so = new SerializedObject(dir); var arr = so.FindProperty("flashlightFlicker");
            arr.arraySize = 4;
            for (int i = 0; i < 4; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = C($"FlickerBuzz_{i + 1:00}");
            so.ApplyModifiedPropertiesWithoutUndo();
            log.AppendLine("Lanterna: 4 chiados de bateria fraca ligados.");
        }

        public static void ApplyHides(Transform R, Scene scene, System.Text.StringBuilder log)
        {
            int n = 0;
            var lenin = Object.FindObjectsByType<AntagonistAI>(FindObjectsInactive.Include, FindObjectsSortMode.None).FirstOrDefault(a => a.gameObject.scene == scene);
            if (lenin != null)
            {
                var po = lenin.GetComponent<HideSpotPullOut>(); if (po == null) po = lenin.gameObject.AddComponent<HideSpotPullOut>();
                Set(po, "antagonistAI", lenin);
                Set(po, "grabSound", C("GrabNeck"));
                Set(po, "screamSound", C("ClearScream_Grab"));
                Set(po, "doorOpenSound", null);
                var cap = lenin.GetComponent<KillerCapture>();
                if (cap != null) Set(cap, "pullOut", po);
                n++;
            }
            int spots = 0;
            foreach (var hs in R.GetComponentsInChildren<HideSpot>(true))
            {
                // armário e gabinete: a porta de metal arrancada; contêiner aberto: sem porta (só o agarrão e o grito)
                string house = hs.transform.parent != null ? hs.transform.parent.name : hs.name;
                AudioClip reveal = house.StartsWith("Container") ? null : C("ReceptionProductsDoorCreak");
                Set(hs, "revealSound", reveal); spots++;
            }
            log.AppendLine($"Esconderijos: {spots} com som de descoberta; Lenin com o abre-e-puxa do Ato 4.");
        }

        private static double nextCheck;
        [InitializeOnLoadMethod]
        private static void Watch() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < nextCheck) return; nextCheck = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !System.IO.File.Exists("Temp/ShipHideAudio.pending")) return;
            System.IO.File.Delete("Temp/ShipHideAudio.pending");
            const string path = "Assets/Scenes/Escape.unity";
            var scene = SceneManager.GetSceneByPath(path);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = UnityEditor.SceneManagement.EditorSceneManager.OpenScene(path, UnityEditor.SceneManagement.OpenSceneMode.Additive);
            var log = new System.Text.StringBuilder();
            try
            {
                var root = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Ship_Greybox");
                if (root == null) log.AppendLine("SEM Ship_Greybox");
                else
                {
                    ApplyHides(root.transform, scene, log);
                    ApplyFlashlight(scene, log);
                    UnityEditor.SceneManagement.EditorSceneManager.MarkSceneDirty(scene);
                    UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene);
                }
            }
            finally { if (opened) UnityEditor.SceneManagement.EditorSceneManager.CloseScene(scene, true); }
            System.IO.File.WriteAllText("Temp/ShipHideAudio.txt", log.ToString());
            Debug.Log("[ShipHideAudio] " + log);
        };
    }
}
