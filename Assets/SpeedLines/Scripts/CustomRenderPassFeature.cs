using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

public class CustomRenderPassFeature : ScriptableRendererFeature
{
    [System.Serializable]
    public class CustomRenderPassSettings
    {
        public Material material;
        public RenderPassEvent renderPassEvent = RenderPassEvent.AfterRenderingTransparents;
    }

    /// <summary>
    /// Подмена материала во время игры (копия от SpeedLinesEffect), чтобы рантайм не менял сам ассет.
    /// null — рисуем материалом из настроек.
    /// </summary>
    public static Material RuntimeMaterial { get; set; }

    /// <summary>Материал, которым рисуем сейчас.</summary>
    public Material ActiveMaterial => RuntimeMaterial ? RuntimeMaterial : settings.material;

    CustomRenderPass m_ScriptablePass;
    public CustomRenderPassSettings settings = new CustomRenderPassSettings();

    /// <inheritdoc/>
    /// 
    public override void Create()
    {
        m_ScriptablePass = new CustomRenderPass(this);
    }

    public override void AddRenderPasses(ScriptableRenderer renderer, ref RenderingData renderingData)
    {
        if (ActiveMaterial == null || renderingData.cameraData.cameraType != CameraType.Game)
            return;

        m_ScriptablePass.renderPassEvent = settings.renderPassEvent;
        renderer.EnqueuePass(m_ScriptablePass);
    }
}
