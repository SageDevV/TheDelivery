using System.IO;
using System.Linq;
using TheDelivery.FX;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Video;

namespace TheDelivery.EditorTools
{
    /// <summary>
    /// NOTICIÁRIO DA TV SEM VIDEOPLAYER (Ato 3, 2026-11-30). O vídeo TV_FugitiveSuspectNews.mp4 virou 521 quadros
    /// (12 fps, 512x288, Assets/_Project/Video/TVNewsFrames) + a faixa de áudio original (TV_FugitiveSuspectNews_Audio.wav).
    /// Este setup importa os quadros (sem mipmap, compactados) e liga na TVScreen que tocava esse vídeo: quadros,
    /// áudio, a mesma AudioSource e a mesma Render Texture da tela. Marcador Temp/TVFramesSetup.pending.
    /// </summary>
    [InitializeOnLoad]
    public static class TVFramesSetup
    {
        private const string Dir = "Assets/_Project/Video/TVNewsFrames";
        private static double next;
        static TVFramesSetup() => EditorApplication.update += () =>
        {
            if (EditorApplication.timeSinceStartup < next) return; next = EditorApplication.timeSinceStartup + 1.0;
            if (EditorApplication.isPlayingOrWillChangePlaymode || EditorApplication.isCompiling || EditorApplication.isUpdating || !File.Exists("Temp/TVFramesSetup.pending")) return;
            File.Delete("Temp/TVFramesSetup.pending"); Run();
        };

        public static void Run()
        {
            var log = new System.Text.StringBuilder();
            var paths = Directory.GetFiles(Dir, "f*.jpg").Select(p => p.Replace('\\', '/')).OrderBy(p => p).ToArray();
            AssetDatabase.StartAssetEditing();
            try
            {
                foreach (var p in paths)
                {
                    var ti = AssetImporter.GetAtPath(p) as TextureImporter;
                    if (ti == null) continue;
                    if (ti.mipmapEnabled || ti.maxTextureSize != 512 || ti.npotScale != TextureImporterNPOTScale.None || ti.textureCompression != TextureImporterCompression.Compressed)
                    {
                        ti.textureType = TextureImporterType.Default; ti.mipmapEnabled = false; ti.maxTextureSize = 512;
                        ti.npotScale = TextureImporterNPOTScale.None; ti.textureCompression = TextureImporterCompression.Compressed;
                        ti.wrapMode = TextureWrapMode.Clamp; ti.filterMode = FilterMode.Bilinear; ti.sRGBTexture = true;
                        ti.SaveAndReimport();
                    }
                }
            }
            finally { AssetDatabase.StopAssetEditing(); }
            var frames = paths.Select(AssetDatabase.LoadAssetAtPath<Texture2D>).Where(t => t != null).ToArray();
            var audio = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/_Project/Video/TV_FugitiveSuspectNews_Audio.wav");
            var newsClip = AssetDatabase.LoadAssetAtPath<VideoClip>("Assets/_Project/Video/TV_FugitiveSuspectNews.mp4");
            log.AppendLine($"Quadros: {frames.Length}; áudio: {(audio != null ? audio.length.ToString("0.0") + " s" : "FALTANDO")}");

            const string scenePath = "Assets/Scenes/Apartment.unity";
            var scene = SceneManager.GetSceneByPath(scenePath);
            bool opened = !(scene.IsValid() && scene.isLoaded);
            if (opened) scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
            try
            {
                foreach (var tv in scene.GetRootGameObjects().SelectMany(g => g.GetComponentsInChildren<TVScreen>(true)))
                {
                    var so = new SerializedObject(tv);
                    var vp = so.FindProperty("videoPlayer").objectReferenceValue as VideoPlayer;
                    if (vp == null || vp.clip != newsClip) continue;
                    var arr = so.FindProperty("frames"); arr.arraySize = frames.Length;
                    for (int i = 0; i < frames.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = frames[i];
                    so.FindProperty("framesPerSecond").floatValue = 12f;
                    so.FindProperty("frameAudio").objectReferenceValue = audio;
                    so.FindProperty("frameAudioSource").objectReferenceValue = vp.audioOutputMode == VideoAudioOutputMode.AudioSource ? vp.GetTargetAudioSource(0) : null;
                    so.FindProperty("frameTarget").objectReferenceValue = vp.targetTexture;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    log.AppendLine($"TV {tv.name}: quadros ligados (Render Texture {vp.targetTexture?.name}, áudio em {vp.GetTargetAudioSource(0)?.name})");
                }
                EditorSceneManager.MarkSceneDirty(scene); EditorSceneManager.SaveScene(scene);
            }
            finally { if (opened) EditorSceneManager.CloseScene(scene, true); }
            File.WriteAllText("Temp/TVFramesSetup.txt", log.ToString());
            Debug.Log("[TVFramesSetup] " + log);
        }
    }
}
