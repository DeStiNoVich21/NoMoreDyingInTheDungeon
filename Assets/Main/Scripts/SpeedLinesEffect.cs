using UnityEngine;

public sealed class SpeedLinesEffect : MonoBehaviour
{
    [SerializeField, Tooltip("Ассет материала. Во время игры меняется его копия, сам ассет не трогаем.")]
    private Material _material;
    [SerializeField] private CharacterController _characterController;
    [SerializeField] private Camera _viewCamera;
    private Vector3 _effectDirection = Vector3.forward;
    private Material _runtimeMaterial;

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
        // Копия: рантайм-значения не попадают в ассет (и в git).
        _runtimeMaterial = new Material(_material) { name = _material.name + " (Runtime)" };
        _runtimeMaterial.SetFloat("_SpeedLinesRemap", 1);
        _runtimeMaterial.SetVector("_SpeedLinesDirection", new Vector4(0f, 0f, 1f, 0f));
    }

    private void OnEnable()
    {
        if (_runtimeMaterial) CustomRenderPassFeature.RuntimeMaterial = _runtimeMaterial;
    }

    private void OnDisable()
    {
        if (CustomRenderPassFeature.RuntimeMaterial == _runtimeMaterial)
            CustomRenderPassFeature.RuntimeMaterial = null;
    }

    private void OnDestroy()
    {
        if (_runtimeMaterial) Destroy(_runtimeMaterial);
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
        _runtimeMaterial.SetFloat("_SpeedLinesRemap", 1f - intensity);
        _runtimeMaterial.SetVector("_SpeedLinesDirection",
            new Vector4(viewDirection.x, viewDirection.y, viewDirection.z, 0f));
    }
}
