#if UNITY_EDITOR
using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace TheDelivery.Player
{
    /// <summary>
    /// SÓ EDITOR. Grava quadros (JPG) e, opcionalmente, o ÁUDIO do jogo (WAV, via
    /// <see cref="AudioRenderer"/>) em <see cref="OutputDir"/>, com o tempo de jogo travado no
    /// ritmo da gravação (Time.captureFramerate) — imagem e som saem sincronizados mesmo se
    /// o Editor renderizar devagar. Ações de roteiro entram com <see cref="At"/>.
    /// Ao terminar escreve <see cref="DoneMarker"/> ("quadros fps").
    /// </summary>
    public sealed class DemoFrameRecorder : MonoBehaviour
    {
        public const string OutputDir = "Temp/DemoFrames";
        public const string DoneMarker = "Temp/DemoFrames/done.txt";
        public const string AudioFile = "Temp/DemoFrames/audio.wav";

        private float duration = 10f;
        private int fps = 24;
        private bool recordAudio;
        private readonly List<(float time, Action action)> cues = new List<(float, Action)>();
        private readonly List<float> audioSamples = new List<float>();
        private int audioChannels = 2;

        public void Begin(float duration, int fps, bool recordAudio)
        {
            this.duration = duration;
            this.fps = fps;
            this.recordAudio = recordAudio;
            StartCoroutine(Record());
        }

        /// <summary>Encerra a gravação no próximo quadro (roteiros que terminam antes da duração prevista).</summary>
        public void FinishEarly() => duration = 0f;

        /// <summary>Agenda uma ação para <paramref name="time"/> s depois do início da gravação.</summary>
        public void At(float time, Action action) => cues.Add((time, action));

        private IEnumerator Record()
        {
            if (Directory.Exists(OutputDir))
                Directory.Delete(OutputDir, true);
            Directory.CreateDirectory(OutputDir);

            Time.captureFramerate = fps;
            audioChannels = AudioSettings.speakerMode == AudioSpeakerMode.Mono ? 1 : 2;
            if (recordAudio)
            {
                // Uma gravação interrompida (Play encerrado no meio) deixaria o AudioRenderer
                // aberto e o Start seguinte falharia ("already recording") — quem fecha é o
                // OnDestroy (audioOpen). Não chamar Stop aqui: sem gravação aberta ele loga
                // ERRO, e com "Error Pause" ligado o Editor pausa o Play.
                AudioRenderer.Start();
                audioOpen = true;
            }

            float t0 = Time.time;
            int frame = 0;
            while (Time.time - t0 <= duration)
            {
                float t = Time.time - t0;
                for (int i = cues.Count - 1; i >= 0; i--)
                {
                    if (t >= cues[i].time)
                    {
                        try { cues[i].action?.Invoke(); }
                        catch (Exception e) { Debug.LogException(e); }
                        cues.RemoveAt(i);
                    }
                }

                yield return new WaitForEndOfFrame();

                // A captura pode vir nula num quadro sem Game View pronta (troca de cena, saída
                // do Play): pula o quadro em vez de matar a gravação inteira.
                Texture2D tex = RenderCamera != null || RenderActiveCamera ? CaptureFromCamera() : ScreenCapture.CaptureScreenshotAsTexture();
                if (tex == null) tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex == null)
                    continue;
                File.WriteAllBytes(Path.Combine(OutputDir, $"f{frame:0000}.jpg"), tex.EncodeToJPG(90));
                Destroy(tex);

                if (recordAudio)
                {
                    int n = AudioRenderer.GetSampleCountForCaptureFrame();
                    if (n > 0)
                    {
                        var buf = new NativeArray<float>(n * audioChannels, Allocator.Temp);
                        if (AudioRenderer.Render(buf))
                            audioSamples.AddRange(buf);
                        buf.Dispose();
                    }
                }
                frame++;
            }

            if (recordAudio)
            {
                AudioRenderer.Stop();
                audioOpen = false;
                WriteWav(AudioFile, audioSamples, audioChannels, AudioSettings.outputSampleRate);
            }
            Time.captureFramerate = 0;
            File.WriteAllText(DoneMarker, $"{frame} {fps}");
            Debug.Log($"[DemoFrameRecorder] {frame} quadros ({fps} fps){(recordAudio ? $" + áudio {audioSamples.Count / Mathf.Max(1, audioChannels)} amostras" : "")} em {OutputDir}.");
        }

        private static void WriteWav(string path, List<float> samples, int channels, int rate)
        {
            using var fs = new FileStream(path, FileMode.Create);
            using var w = new BinaryWriter(fs);
            int dataBytes = samples.Count * 2;
            w.Write(new[] { 'R', 'I', 'F', 'F' });
            w.Write(36 + dataBytes);
            w.Write(new[] { 'W', 'A', 'V', 'E', 'f', 'm', 't', ' ' });
            w.Write(16);
            w.Write((short)1);
            w.Write((short)channels);
            w.Write(rate);
            w.Write(rate * channels * 2);
            w.Write((short)(channels * 2));
            w.Write((short)16);
            w.Write(new[] { 'd', 'a', 't', 'a' });
            w.Write(dataBytes);
            foreach (float s in samples)
                w.Write((short)Mathf.Clamp(Mathf.RoundToInt(s * 32767f), short.MinValue, short.MaxValue));
        }

        /// <summary>
        /// OPCIONAL: grava desta câmera num RenderTexture de <see cref="RenderSize"/>, em vez de
        /// capturar a Game View. A Game View segue o layout do Editor — encolhida, ela dava quadros
        /// de 875×237. Overlays de UI não entram (as gravações de cinema já os desligam).
        /// </summary>
        public Camera RenderCamera;
        /// <summary>Sem <see cref="RenderCamera"/>: grava a câmera LIGADA de maior depth em cada quadro
        /// (segue cortes de câmera de cutscene, como o take em 3ª pessoa do agarrão).</summary>
        public bool RenderActiveCamera;
        /// <summary>Grava o próprio quadro do jogo: a câmera ativa já desenha num alvo do tamanho pedido, em vez de desenhar de novo. É o que mantém certos os
        /// vetores de movimento (desfoque de movimento) quando a Game View não é 16:9.</summary>
        public bool Direct; private readonly List<Camera> lent = new List<Camera>();
        private void LateUpdate()
        {
            if (!Direct || !RenderActiveCamera) return; EnsureTarget(); lent.Clear(); foreach (var c in Camera.allCameras) if (c.targetTexture == null || c.targetTexture == renderTarget) { c.targetTexture = renderTarget; lent.Add(c); }
        }
        private void EnsureTarget()
        {
            if (renderTarget != null && renderTarget.width == RenderSize.x && renderTarget.height == RenderSize.y) return;
            if (renderTarget != null) renderTarget.Release(); renderTarget = new RenderTexture(RenderSize.x, RenderSize.y, 24, RenderTextureFormat.ARGB32);
        }
        public Vector2Int RenderSize = new Vector2Int(1920, 1080);
        private RenderTexture renderTarget;
        private readonly List<Canvas> overlayCanvases = new List<Canvas>();

        /// <summary>
        /// Desenha a câmera de novo, sob demanda, num RenderTexture do tamanho pedido — COM a UI.
        /// Os Canvas em Overlay (legenda, faixas de cinema, pensamentos, pálpebras, fade) não aparecem num render de câmera.
        /// Antes eles viravam Screen Space - Camera DESTA câmera e entravam antes do pós-processamento: o desfoque de foco do
        /// close borrava a legenda e as faixas pretas seguiam a profundidade da cena (a cabeça "furava" a faixa de cima).
        /// Agora, como no jogo, a UI vai POR CIMA do quadro pronto: uma câmera só de UI (sem pós, sem névoa, sem volume)
        /// desenha os Canvas duas vezes — sobre preto e sobre branco —, o que dá cor e transparência exatas por pixel, e o
        /// resultado é composto sobre o quadro (2026-12-20).
        /// </summary>
        private Texture2D CaptureFromCamera()
        {
            bool ready = Direct && lent.Count > 0; foreach (var c in lent) if (c != null) c.targetTexture = null; lent.Clear();
            Camera cam = RenderCamera;
            if (cam == null || !cam.isActiveAndEnabled)
            {
                cam = null;
                foreach (var c in Camera.allCameras)
                    if (c.targetTexture == null && (cam == null || c.depth > cam.depth)) cam = c;
            }
            if (cam == null) return null;

            EnsureTarget();

            if (!ready)
            {
            var prevTarget = cam.targetTexture;
            cam.targetTexture = renderTarget;
            // limpa de preto: uma câmera com recorte (tela larga) não pinta as faixas
            var prevActive = RenderTexture.active;
            RenderTexture.active = renderTarget; GL.Clear(true, true, Color.black); RenderTexture.active = prevActive;
            cam.Render();
            cam.targetTexture = prevTarget;
            }

            overlayCanvases.Clear();
            foreach (var cv in FindObjectsByType<Canvas>(FindObjectsInactive.Exclude))
                if (cv.isRootCanvas && cv.enabled && cv.renderMode == RenderMode.ScreenSpaceOverlay)
                    overlayCanvases.Add(cv);
            RenderTexture final = renderTarget;
            if (overlayCanvases.Count > 0 && RenderUi())
            {
                if (compositeMat == null)
                {
                    var sh = Shader.Find("Hidden/TheDelivery/UiOverComposite");
                    if (sh != null) compositeMat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
                }
                if (compositeMat != null)
                {
                    compositeMat.SetTexture("_UiB", uiOnBlack);
                    compositeMat.SetTexture("_UiW", uiOnWhite);
                    Graphics.Blit(renderTarget, composite, compositeMat);
                    final = composite;
                }
            }

            var tex = new Texture2D(RenderSize.x, RenderSize.y, TextureFormat.RGB24, false);
            ReadInto(final, tex);
            return tex;
        }

        private Camera uiCam;
        private RenderTexture uiOnBlack, uiOnWhite, composite;
        private Material compositeMat;

        private static void ReadInto(RenderTexture rt, Texture2D t)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            t.Apply(false);
            RenderTexture.active = prev;
        }

        private static int FreeLayer()
        {
            // (2026-12-21) nunca a layer do estúdio da vitrine/inventário (ItemStudio, 31): a câmera da UI filmaria o item
            for (int l = 31; l >= 8; l--) if (l != TheDelivery.UI.ItemStudio.Layer && string.IsNullOrEmpty(LayerMask.LayerToName(l))) return l;
            return 31;
        }

        private RenderTexture Sized(RenderTexture rt, int depth)
        {
            if (rt != null && rt.width == RenderSize.x && rt.height == RenderSize.y) return rt;
            if (rt != null) rt.Release();
            return new RenderTexture(RenderSize.x, RenderSize.y, depth, RenderTextureFormat.ARGB32);
        }

        /// <summary>Os Canvas em Overlay, sozinhos, sobre preto e sobre branco. Falso se não deu para montar a câmera.</summary>
        private bool RenderUi()
        {
            if (uiCam == null)
            {
                var go = new GameObject("DemoFrameRecorder_UiCam") { hideFlags = HideFlags.HideAndDontSave };
                go.transform.position = new Vector3(0f, -5000f, 0f);
                uiCam = go.AddComponent<Camera>();
                uiCam.enabled = false;
                uiCam.clearFlags = CameraClearFlags.SolidColor;
                uiCam.nearClipPlane = 0.01f; uiCam.farClipPlane = 10f;
                uiCam.allowHDR = false; uiCam.allowMSAA = false; uiCam.useOcclusionCulling = false;
                var data = uiCam.GetUniversalAdditionalCameraData();
                data.renderPostProcessing = false;
                data.antialiasing = AntialiasingMode.None;
                data.renderShadows = false;
                data.volumeLayerMask = 0;              // nenhum Volume: sem névoa volumétrica, sem cor, sem nada
                data.requiresDepthOption = CameraOverrideOption.Off;
                data.requiresColorOption = CameraOverrideOption.Off;
            }
            uiOnBlack = Sized(uiOnBlack, 24);
            uiOnWhite = Sized(uiOnWhite, 24);
            composite = Sized(composite, 0);
            int tmp = FreeLayer();
            uiCam.cullingMask = 1 << tmp;             // a névoa Pure e o resto da cena ficam de fora
            uiCam.targetTexture = uiOnBlack;          // antes de converter: o canvas se dimensiona pelo quadro 16:9

            var sub = new List<Canvas>();
            var subLayers = new List<int>();
            foreach (var cv in overlayCanvases)
            {
                cv.renderMode = RenderMode.ScreenSpaceCamera;
                cv.worldCamera = uiCam;
                cv.planeDistance = 1f;
                foreach (var c in cv.GetComponentsInChildren<Canvas>(true)) { sub.Add(c); subLayers.Add(c.gameObject.layer); c.gameObject.layer = tmp; }
            }
            Canvas.ForceUpdateCanvases();
            try
            {
                uiCam.backgroundColor = Color.black; uiCam.targetTexture = uiOnBlack; uiCam.Render();
                uiCam.backgroundColor = Color.white; uiCam.targetTexture = uiOnWhite; uiCam.Render();
            }
            finally
            {
                for (int i = 0; i < sub.Count; i++) if (sub[i] != null) sub[i].gameObject.layer = subLayers[i];
                foreach (var cv in overlayCanvases)
                {
                    if (cv == null) continue;
                    cv.renderMode = RenderMode.ScreenSpaceOverlay;
                    cv.worldCamera = null;
                }
                uiCam.targetTexture = null;
            }
            return true;
        }

        private bool audioOpen;

        private void OnDestroy()
        {
            Time.captureFramerate = 0;
            if (renderTarget != null) renderTarget.Release();
            if (uiOnBlack != null) uiOnBlack.Release();
            if (uiOnWhite != null) uiOnWhite.Release();
            if (composite != null) composite.Release();
            if (uiCam != null) Destroy(uiCam.gameObject);
            if (compositeMat != null) Destroy(compositeMat);
            if (audioOpen)
            {
                AudioRenderer.Stop(); // não deixa o AudioRenderer aberto para a próxima gravação
                audioOpen = false;
            }
        }
    }
}
#endif
