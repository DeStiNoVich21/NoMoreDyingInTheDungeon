using System;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

[Serializable, VolumeComponentMenu("Post-processing/Radial Blur")]
public class RadialBlurVolume : VolumeComponent, IPostProcessComponent
{
    public ClampedFloatParameter strength = new ClampedFloatParameter(0f, 0f, 0.2f);
    public ClampedIntParameter samples = new ClampedIntParameter(8, 1, 32);
    public Vector2Parameter center = new Vector2Parameter(new Vector2(0.5f, 0.5f));

    public bool IsActive() => strength.value > 0f && active;
    public bool IsTileCompatible() => false;
}
