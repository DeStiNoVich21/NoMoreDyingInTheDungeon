using UnityEngine;

public sealed class SpeedLinesEffect : MonoBehaviour
{
    [SerializeField] private Material _material;
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private Camera _viewCamera;
    private Vector3 _effectDirection = Vector3.forward;

    [Tooltip("Скорость, с которой эффект только начинает появляться")]
    [SerializeField] private float minEffectSpeed = 6f;

    [Tooltip("Скорость, на которой эффект достигает 100% мощности")]
    [SerializeField] private float maxEffectSpeed = 18f;
    
    [Tooltip("Как быстро эффект реагирует на изменение скорости (чтобы не дергался)")]
    [SerializeField] private float smoothTime = 8f;
    
    public float EffectIntensity { get; private set; }
    void Awake()
    {
        if(_characterController == null) _characterController = GetComponentInParent(typeof(CharacterController)) as CharacterController;
        if (_viewCamera == null) _viewCamera = GetComponentInChildren<Camera>();
        if (_viewCamera == null) _viewCamera = Camera.main;
        if (_material == null || _characterController == null || _viewCamera == null)
        {
            Debug.LogError("SpeedLinesEffect requires a material, CharacterController and view camera.", this);
            enabled = false;
            return;
        }
        _material.SetFloat("_SpeedLinesRemap", 1);
        _material.SetVector("_SpeedLinesDirection", new Vector4(0f, 0f, 1f, 0f));
    }

    void LateUpdate()
    {
        Vector3 currentVelocity = _characterController.velocity;
        float speed = currentVelocity.magnitude;
        float targetIntensity = Mathf.InverseLerp(minEffectSpeed, maxEffectSpeed, speed);
        float blend = 1f - Mathf.Exp(-smoothTime * Time.deltaTime);
        EffectIntensity = Mathf.Lerp(EffectIntensity, targetIntensity, blend);

        if (speed > 0.01f)
        {
            Vector3 direction = _viewCamera.transform.InverseTransformDirection(currentVelocity / speed);
            _effectDirection = Vector3.Lerp(_effectDirection, direction, blend);
        }

        ApplyEffects(EffectIntensity, _effectDirection);
    }

    private void ApplyEffects(float intensity, Vector3 viewDirection)
    {
        // Intensity remains controlled by Remap.
        _material.SetFloat("_SpeedLinesRemap", 1f - intensity);
        _material.SetVector("_SpeedLinesDirection",
            new Vector4(viewDirection.x, viewDirection.y, viewDirection.z, 0f));
    }
}
