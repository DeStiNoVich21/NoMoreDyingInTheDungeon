using Unity.Cinemachine;
using UnityEngine;

/// <summary>
/// Иллюзия скорости: чем быстрее летим, тем шире FOV. Медленно — FOV возвращается (или сужается ниже базового).
/// Если на камере есть CameraEffects — отдаём ему добавку (он сам смешивает её со стенраном и подкатом),
/// иначе пишем в линзу CinemachineCamera сами.
/// </summary>
public sealed class SpeedFov : MonoBehaviour
{
    [SerializeField, Tooltip("Чью скорость берём. Пусто — ищется в родителях.")]
    private Movement _movement;
    [SerializeField, Tooltip("Пусто — ищется на этом объекте. Если есть, FOV пишет он.")]
    private CameraEffects _cameraEffects;
    [SerializeField, Tooltip("Нужна, только если CameraEffects нет. Пусто — ищется на этом объекте.")]
    private CinemachineCamera _camera;

    [Header("Скорость")]
    [SerializeField, Tooltip("Считать только горизонтальную скорость (падение не расширяет FOV).")]
    private bool _horizontalOnly = true;
    [SerializeField, Min(0f), Tooltip("До этой скорости — минимальная добавка. Обычный бег ~5.")]
    private float _minSpeed = 6f;
    [SerializeField, Min(0f), Tooltip("С этой скорости — максимальная добавка.")]
    private float _maxSpeed = 24f;
    [SerializeField, Min(0.1f), Tooltip("Форма кривой: 1 — линейно, >1 — эффект включается позже и резче, <1 — раньше и мягче.")]
    private float _curve = 1.5f;

    [Header("FOV")]
    [SerializeField, Tooltip("Добавка к FOV на медленной скорости. Минус — чуть сужаем на месте, чтобы контраст был сильнее.")]
    private float _minOffset = 0f;
    [SerializeField, Tooltip("Добавка к FOV на максимальной скорости, градусы.")]
    private float _maxOffset = 14f;
    [SerializeField, Min(0f), Tooltip("Как быстро FOV расширяется при разгоне.")]
    private float _expandSpeed = 10f;
    [SerializeField, Min(0f), Tooltip("Как быстро FOV возвращается при торможении. Медленнее разгона — приятнее.")]
    private float _shrinkSpeed = 4f;

    private float _offset;
    private float _baseFov;

    /// <summary>Текущая добавка к FOV, градусы.</summary>
    public float Offset => _offset;

    private void Awake()
    {
        if (!_movement) _movement = GetComponentInParent<Movement>();
        if (!_cameraEffects) _cameraEffects = GetComponent<CameraEffects>();
        if (!_camera) _camera = GetComponent<CinemachineCamera>();
        if (_camera) _baseFov = _camera.Lens.FieldOfView;
    }

    private void Update()
    {
        if (!_movement) return;

        Vector3 velocity = _movement.Velocity;
        if (_horizontalOnly) velocity.y = 0f;

        float t = Mathf.InverseLerp(_minSpeed, Mathf.Max(_minSpeed + 0.01f, _maxSpeed), velocity.magnitude);
        float target = Mathf.Lerp(_minOffset, _maxOffset, Mathf.Pow(t, _curve));

        float rate = target > _offset ? _expandSpeed : _shrinkSpeed;
        _offset = Mathf.Lerp(_offset, target, 1f - Mathf.Exp(-rate * Time.deltaTime));

        if (_cameraEffects)
        {
            _cameraEffects.SpeedFovOffset = _offset;
        }
        else if (_camera)
        {
            LensSettings lens = _camera.Lens;
            lens.FieldOfView = Mathf.Clamp(_baseFov + _offset, 1f, 179f);
            _camera.Lens = lens;
        }
    }

    private void OnDisable()
    {
        _offset = 0f;
        if (_cameraEffects) _cameraEffects.SpeedFovOffset = 0f;
    }
}
