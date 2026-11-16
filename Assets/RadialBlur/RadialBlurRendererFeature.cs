using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.Rendering.RenderGraphModule;

public class RadialBlurRendererFeature : ScriptableRendererFeature
{
    [SerializeField] private Shader shader;
    private Material material;
    private RadialBlurPass blurPass;

    public override void Create()
    {
        if (shader == null) return;
        material = CoreUtils.CreateEngineMaterial(shader);
        blurPass = new RadialBlurPass(material);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (material == null) return;

        var stack = VolumeManager.instance.stack;
        var customEffect = stack.GetComponent<RadialBlurVolume>();

        if (customEffect != null && customEffect.IsActive())
        {
            blurPass.Setup(customEffect);
            renderer.EnqueuePass(blurPass);
        }
    }

    protected override void Dispose(bool disposing)
    {
        CoreUtils.Destroy(material);
    }

    class RadialBlurPass : ScriptableRenderPass
    {
        private Material material;
        private RadialBlurVolume settings;

        public RadialBlurPass(Material mat)
        {
            material = mat;
            renderPassEvent = RenderPassEvent.AfterRenderingPostProcessing;
        }

        public void Setup(RadialBlurVolume volumeSettings) => settings = volumeSettings;

        // Данные для передачи в Render Graph
        private class PassData
        {
            public Material material;
            public TextureHandle source;
            public float strength;
            public int samples;
            public Vector2 center;
        }

        public override void RecordRenderGraph(RenderGraph renderGraph, ContextContainer frameData)
        {
            UniversalResourceData resourceData = frameData.Get<UniversalResourceData>();
            UniversalCameraData cameraData = frameData.Get<UniversalCameraData>();

            // Проверка корректности цели
            if (resourceData.isActiveTargetBackBuffer) return;

            TextureHandle source = resourceData.activeColorTexture;

            // Создаем описание для временной текстуры (копия экрана)
            RenderTextureDescriptor desc = cameraData.cameraTargetDescriptor;
            desc.msaaSamples = 1; // Для постобработки MSAA не нужен
            desc.depthBufferBits = 0; // Глубина тоже не нужна
            TextureHandle destination = UniversalRenderer.CreateRenderGraphTexture(renderGraph, desc, "RadialBlurTemp", true);

            // ПЕРВЫЙ ПРОХОД: Копируем экран во временную текстуру с применением эффекта
            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Radial Blur Pass", out var passData))
            {
                passData.material = material;
                passData.source = source;
                passData.strength = settings.strength.value;
                passData.samples = settings.samples.value;
                passData.center = settings.center.value;

                // Читаем из оригинала, пишем в копию
                builder.UseTexture(source, AccessFlags.Read);
                builder.SetRenderAttachment(destination, 0, AccessFlags.Write);

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    data.material.SetFloat("_BlurStrength", data.strength);
                    data.material.SetFloat("_BlurSamples", data.samples);
                    data.material.SetVector("_BlurCenter", data.center);

                    // Blit из source в destination
                    Blitter.BlitTexture(context.cmd, data.source, new Vector4(1, 1, 0, 0), data.material, 0);
                });
            }

            // ВТОРОЙ ПРОХОД: Копируем результат обратно в основной буфер камеры
            // Это стандартный шаг для интеграции кастомных эффектов в цепочку URP
            using (var builder = renderGraph.AddRasterRenderPass<PassData>("Radial Blur Copy Back", out var passData))
            {
                builder.UseTexture(destination, AccessFlags.Read);
                builder.SetRenderAttachment(source, 0, AccessFlags.Write);

                builder.SetRenderFunc((PassData data, RasterGraphContext context) =>
                {
                    // Простое копирование без шейдера (используем встроенный блит)
                    Blitter.BlitTexture(context.cmd, destination, new Vector4(1, 1, 0, 0), 0, false);
                });
            }
        }

    }
}
