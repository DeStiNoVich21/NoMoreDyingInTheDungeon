using UnityEngine;
using UnityEngine.Rendering;

// Legacy Built-in pipeline component. In URP, use CustomRenderPassFeature.
[ExecuteAlways]
public class CustomPostProcessing : MonoBehaviour
{
    public Material material;

    private void OnRenderImage(RenderTexture source, RenderTexture destination)
    {
        if (GraphicsSettings.currentRenderPipeline != null || material == null)
        {
            Graphics.Blit(source, destination);
            return;
        }

        // The shader uses the same source texture name as the URP Blitter.
        material.SetTexture("_BlitTexture", source);
        material.SetVector("_BlitScaleBias", new Vector4(1f, 1f, 0f, 0f));
        Graphics.Blit(source, destination, material);
    }
}
