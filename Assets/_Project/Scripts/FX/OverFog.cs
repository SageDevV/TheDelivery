using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.RenderGraphModule; using UnityEngine.Rendering.Universal;

namespace TheDelivery.FX
{
    /// <summary>
    /// Desenha depois da névoa tudo o que tem o passe LightMode "OverFog" (poeira, chama, brasa). A névoa volumétrica usa a profundidade dos
    /// sólidos e era composta por cima dos transparentes: a poeira sumia no fundo e sobrava recortada nos objetos. Ligado pelo DustLamps.
    /// </summary>
    public static class OverFog
    {
        private static int users; private static Pass pass;
        public static void Add() { if (users++ > 0) return; pass ??= new Pass(); RenderPipelineManager.beginCameraRendering += Queue; }
        public static void Remove() { if (--users > 0) return; users = 0; RenderPipelineManager.beginCameraRendering -= Queue; }
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)] private static void Zero() { RenderPipelineManager.beginCameraRendering -= Queue; users = 0; pass = null; }
        private static void Queue(ScriptableRenderContext _, Camera cam) { if (cam.cameraType == CameraType.Game) cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass); }

        private sealed class Pass : ScriptableRenderPass
        {
            private sealed class Data { public RendererListHandle list; }
            private static readonly ShaderTagId Tag = new ShaderTagId("OverFog");
            public Pass() { renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1; ConfigureInput(ScriptableRenderPassInput.Depth); }
            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); if (res.isActiveTargetBackBuffer) return; var data = frame.Get<UniversalRenderingData>(); var cam = frame.Get<UniversalCameraData>(); var light = frame.Get<UniversalLightData>();
                var draw = RenderingUtils.CreateDrawingSettings(Tag, data, cam, light, SortingCriteria.CommonTransparent); var filter = new FilteringSettings(RenderQueueRange.transparent, cam.camera.cullingMask);
                using var b = graph.AddRasterRenderPass<Data>("Por cima da névoa", out var d); d.list = graph.CreateRendererList(new RendererListParams(data.cullResults, draw, filter)); b.UseRendererList(d.list); b.UseAllGlobalTextures(true);
                b.SetRenderAttachment(res.activeColorTexture, 0); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read); b.SetRenderFunc(static (Data x, RasterGraphContext c) => c.cmd.DrawRendererList(x.list));
            }
        }
    }
}
