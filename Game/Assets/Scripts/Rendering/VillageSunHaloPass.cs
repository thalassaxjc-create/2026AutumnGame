using System;
using UnityEngine;
using UnityEngine.Experimental.Rendering;
using UnityEngine.Rendering;
using UnityEngine.Rendering.RenderGraphModule;
using UnityEngine.Rendering.Universal;

// One pass per exterior lighting rig. The graph owns the small masks for this frame.
internal sealed class VillageSunHaloPass : ScriptableRenderPass, IDisposable
{
    static readonly int Halo = Shader.PropertyToID("_SunHalo");
    readonly Material material;
    internal bool Active { get; private set; }

    internal VillageSunHaloPass()
    {
        renderPassEvent = RenderPassEvent.BeforeRenderingPostProcessing;
        requiresIntermediateTexture = true;
        var shader = Resources.Load<Shader>("Rendering/VillageSunHalo");
        if (shader && shader.isSupported) material = CoreUtils.CreateEngineMaterial(shader);
    }

    internal void SetLight(float strength, float radius, float rose)
    {
        Active = material && strength > .0001f;
        if (Active) material.SetVector(Halo, new Vector4(strength, radius, rose, 0));
    }

    sealed class DrawData
    {
        public TextureHandle source;
        public Material material;
        public int pass;
    }

    void Draw(RenderGraph graph, string name, TextureHandle source, TextureHandle target, int pass)
    {
        using var builder = graph.AddRasterRenderPass<DrawData>(name, out var data);
        data.source = source;
        data.material = material;
        data.pass = pass;
        builder.UseTexture(source, AccessFlags.Read);
        // The final additive draw loads the scene and preserves its alpha.
        builder.SetRenderAttachment(target, 0, pass == 3 ? AccessFlags.ReadWrite : AccessFlags.WriteAll);
        builder.SetRenderFunc(static (DrawData d, RasterGraphContext ctx) =>
            Blitter.BlitTexture(ctx.cmd, d.source, new Vector4(1, 1, 0, 0), d.material, d.pass));
    }

    public override void RecordRenderGraph(RenderGraph graph, ContextContainer frameData)
    {
        var resources = frameData.Get<UniversalResourceData>();
        if (!Active || resources.isActiveTargetBackBuffer) return;
        var scene = resources.activeColorTexture;
        var target = frameData.Get<UniversalCameraData>().cameraTargetDescriptor;
        // Keep the Gaussian taps close together even on high-resolution displays.
        float scale = Mathf.Max(4f, target.height / 180f);
        var desc = new TextureDesc(Mathf.CeilToInt(target.width / scale), Mathf.CeilToInt(target.height / scale))
        {
            format = GraphicsFormat.R8G8_UNorm,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp,
            name = "Sun highlights"
        };
        var mask = graph.CreateTexture(desc);
        desc.name = "Sun horizontal";
        var horizontal = graph.CreateTexture(desc);
        desc.name = "Sun vertical";
        var vertical = graph.CreateTexture(desc);
        Draw(graph, "Extract sun highlights", scene, mask, 0);
        Draw(graph, "Spread sunlight horizontally", mask, horizontal, 1);
        Draw(graph, "Spread sunlight vertically", horizontal, vertical, 2);
        Draw(graph, "Blend sun halo", vertical, scene, 3);
    }

    public void Dispose()
    {
        Active = false;
        CoreUtils.Destroy(material);
    }
}
