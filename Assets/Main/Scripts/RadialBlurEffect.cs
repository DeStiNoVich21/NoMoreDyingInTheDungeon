using UnityEngine;
using UnityEngine.Rendering;

public sealed class RadialBlurEffect : MonoBehaviour
{
    [SerializeField] private Volume _volume;
    [SerializeField] private CharacterController _characterController;
    [Tooltip("Скорость, с которой эффект только начинает появляться")]
    [SerializeField] private float minEffectSpeed = 6f;

    [Tooltip("Скорость, на которой эффект достигает 100% мощности")]
    [SerializeField] private float maxEffectSpeed = 18f;
    
    [Tooltip("Как быстро эффект реагирует на изменение скорости (чтобы не дергался)")]
    [SerializeField] private float smoothTime = 8f;
    
    private RadialBlurVolume _radialBlurEffectInstance;
    public float EffectIntensity { get; private set; }
    void Awake()
    {
        if(_characterController == null) _characterController = GetComponentInParent(typeof(CharacterController)) as CharacterController;
        if (_volume.profile.TryGet(out _radialBlurEffectInstance))
            _radialBlurEffectInstance.strength.value = 0f;
    }

    void Update()
    {
        Vector3 currentVelocity = _characterController.velocity;
        
        float forwardSpeed = Vector3.Dot(currentVelocity, transform.forward);
        
        float targetIntensity = Mathf.InverseLerp(minEffectSpeed, maxEffectSpeed, forwardSpeed);
        
        EffectIntensity = Mathf.Lerp(EffectIntensity, targetIntensity, Time.deltaTime * smoothTime);
        
        ApplyEffects(EffectIntensity);
    }

    private void ApplyEffects(float Intesity)
    {
       float targetIntensity = Mathf.Lerp(0f, 0.2f, Intesity);
       _radialBlurEffectInstance.strength.value = targetIntensity;
    }
}
