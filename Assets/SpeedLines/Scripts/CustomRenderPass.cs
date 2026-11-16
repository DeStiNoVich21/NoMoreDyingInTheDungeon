using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class CustomRenderPass : ScriptableRenderPass
{
    private readonly CustomRenderPassFeature.CustomRenderPassSettings settings;

    public CustomRenderPass(CustomRenderPassFeature.CustomRenderPassSettings settings)
    {
        this.settings = settings;
        renderPassEvent = settings.renderPassEvent;
        requiresIntermediateTexture = true;
    }

    private class PassData
    {
        public TextureHandle source;
        public Material material;
    }

    public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
    {
        var resources = frameData.Get<UniversalResourceData>();
        if (resources.isActiveTargetBackBuffer || settings.material == null)
            return;

        TextureHandle source = resources.activeColorTexture;
        var descriptor = renderGraph.GetTextureDesc(source);
        descriptor.name = "Anime Speed Lines";
        descriptor.clearBuffer = false;
        TextureHandle destination = renderGraph.CreateTexture(descriptor);

        using (var builder = renderGraph.AddRasterRenderPass<PassData>("Anime Speed Lines", out var data))
        {
            data.source = source;
            data.material = settings.material;
            builder.UseTexture(source, AccessFlags.Read);
            builder.SetRenderAttachment(destination, 0, AccessFlags.Write);
            builder.SetRenderFunc((PassData pass, RasterGraphContext context) =>
            {
                Blitter.BlitTexture(context.cmd, pass.source, new Vector4(1f, 1f, 0f, 0f), pass.material, 0);
            });
        }

        resources.cameraColor = destination;
    }
}
