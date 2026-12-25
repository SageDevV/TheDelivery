using UnityEngine; using UnityEngine.Rendering; using UnityEngine.Rendering.RenderGraphModule; using UnityEngine.Rendering.Universal;

namespace TheDelivery.FX
{
    /// <summary>
    /// A entidade das sombras é preta de verdade: a névoa é composta por cima da cena e clareava o corpo a poucos metros. Este passo
    /// redesenha só ela depois da névoa e antes do pós, respeitando a profundidade (o que está na frente continua na frente).
    /// Usa o passe "Over" do ShadeEntity.shader; só roda com a entidade ligada (dois botes por partida).
    /// </summary>
    public sealed class ShadeOverFog : MonoBehaviour
    {
        [Tooltip("A fumaça que ela solta: também é desenhada depois da névoa, senão some nela.")] [SerializeField] private Renderer smoke;
        private Pass pass;
        private void OnEnable() { pass = new Pass(GetComponentInChildren<SkinnedMeshRenderer>(true), smoke); RenderPipelineManager.beginCameraRendering += Add; }
        private void OnDisable() => RenderPipelineManager.beginCameraRendering -= Add;
        private void Add(ScriptableRenderContext _, Camera cam) { if (cam.cameraType == CameraType.Game && pass.Ready) cam.GetUniversalAdditionalCameraData().scriptableRenderer.EnqueuePass(pass); }

        private sealed class Pass : ScriptableRenderPass
        {
            private sealed class Data { public Renderer body, smoke; public Material mat; public int subs, index; public int[] halo; }
            private readonly Renderer body, smoke; private readonly Material mat; private readonly int subs, index = -1; private readonly int[] halo = new int[3];
            public bool Ready => body != null && index >= 0;
            public Pass(SkinnedMeshRenderer r, Renderer smoke) { this.smoke = smoke; renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing + 1; if (r == null) return; body = r; mat = r.sharedMaterial; subs = r.sharedMesh.subMeshCount; if (mat == null) return; index = mat.FindPass("Over"); for (int i = 0; i < 3; i++) halo[i] = mat.FindPass("Halo" + (i + 1)); }

            public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
            {
                var res = frame.Get<UniversalResourceData>(); if (res.isActiveTargetBackBuffer) return;
                using var b = graph.AddRasterRenderPass<Data>("Sombra por cima da névoa", out var d);
                d.body = body; d.mat = mat; d.subs = subs; d.index = index; d.halo = halo; d.smoke = smoke;
                b.SetRenderAttachment(res.activeColorTexture, 0); b.SetRenderAttachmentDepth(res.activeDepthTexture, AccessFlags.Read); b.AllowPassCulling(false);
                b.SetRenderFunc(static (Data x, RasterGraphContext c) =>
                {
                    if (x.smoke != null && x.smoke.enabled) c.cmd.DrawRenderer(x.smoke, x.smoke.sharedMaterial, 0, 0);
                    foreach (int h in x.halo) if (h >= 0) for (int i = 0; i < x.subs; i++) c.cmd.DrawRenderer(x.body, x.mat, i, h);
                    for (int i = 0; i < x.subs; i++) c.cmd.DrawRenderer(x.body, x.mat, i, x.index);
                });
            }
        }
    }
}
