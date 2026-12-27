using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// Draw the nearest fading surface over the already rendered character. Reuse the
// camera depth and each shader's own leaf cutout / wind deformation. Without this,
// several layers of tiles or leaf cards quickly compound to near-total opacity.
internal sealed class OcclusionDepthPass : ScriptableRenderPass
{
    internal const int Queue = 2989;
    static readonly ShaderTagId DepthOnly = new("DepthOnly");
    static readonly FilteringSettings Fading = new(new RenderQueueRange(Queue, Queue));

    internal OcclusionDepthPass()
    {
        renderPassEvent = RenderPassEvent.BeforeRenderingTransparents - 1;
    }

    sealed class Data
    {
        internal RendererListHandle list;
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frame)
    {
        var scene = frame.Get<UniversalRenderingData>();
        var camera = frame.Get<UniversalCameraData>();
        var drawing = RenderingUtils.CreateDrawingSettings(DepthOnly, scene, camera,
            frame.Get<UniversalLightData>(), camera.defaultOpaqueSortFlags);
        drawing.perObjectData = PerObjectData.None;
        using var pass = graph.AddRasterRenderPass<Data>("Foreground occlusion depth", out var data);
        data.list = graph.CreateRendererList(new RendererListParams(scene.cullResults, drawing, Fading));
        pass.UseRendererList(data.list);
        pass.SetRenderAttachmentDepth(frame.Get<UniversalResourceData>().activeDepthTexture, AccessFlags.ReadWrite);
        pass.SetRenderFunc(static (Data d, RasterGraphContext ctx) => ctx.cmd.DrawRendererList(d.list));
    }
}
