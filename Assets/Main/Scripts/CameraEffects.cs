using UnityEngine;
using Unity.Cinemachine;

public class CameraEffects : MonoBehaviour
{
    [SerializeField] private Movement movement;
    [SerializeField] private PlayerCamera playerCamera;
    [SerializeField] private CinemachineCamera virtualCamera;
    [SerializeField] private CinemachineImpulseSource landingImpulse;

    [Header("Wall run")]
    [SerializeField] private float wallRoll = 17f;
    [SerializeField] private float wallFovBoost = 12f;

    [Header("Slide")]
    [SerializeField, Range(-15f, 15f), Tooltip("Крен камеры при подкате в градусах. Знак задаёт сторону.")]
    private float _slideRoll = 6f;
    [SerializeField] private float slideFovBoost = 15f;
    [SerializeField] private float slideEyeDrop = 0.12f;

    // Скорости для настройки силы расширения FOV.
    [SerializeField] private float slideFovStartSpeed = 5f;
    [SerializeField] private float slideFovFullSpeed = 18f;

    [Header("Landing")]
    [SerializeField] private float landingStrength = 0.075f;

    /// <summary>Добавка к FOV от скорости. Пишет SpeedFov.</summary>
    public float SpeedFovOffset { get; set; }

    private Vector3 _restPosition;
    private float _baseFov;
    private float _eyeHeight;
    private float _roll;

    private bool _wasGrounded;
    private bool _wasSliding;

    private void Start()
    {
        if (movement == null)
            movement = GetComponentInParent<Movement>();

        _restPosition = virtualCamera.transform.localPosition;
        _eyeHeight = _restPosition.y;
        _baseFov = virtualCamera.Lens.FieldOfView;

        _wasGrounded = IsGroundState();
        _wasSliding = movement.IsSliding;
    }

    internal void ResetAfterTeleport()
    {
        _eyeHeight = _restPosition.y;
        _roll = 0f;
        _wasGrounded = true;
        _wasSliding = false;
        virtualCamera.transform.SetLocalPositionAndRotation(_restPosition, Quaternion.identity);

        var lens = virtualCamera.Lens;
        lens.FieldOfView = _baseFov;
        virtualCamera.Lens = lens;
    }

    private bool IsGroundState()
    {
        return movement.State == MovementState.Idle ||
               movement.State == MovementState.Walking ||
               movement.State == MovementState.Sliding;
    }

    private void LateUpdate()
    {
        float deltaTime = Time.deltaTime;

        bool wallRunning =
            movement.State == MovementState.WallRun;

        bool sliding = movement.IsSliding;
        bool grounded = IsGroundState();

        float blend = 1f - Mathf.Exp(-12f * deltaTime);

        // Крен стены имеет приоритет при переходе из подката в бег по стене.
        float targetRoll = sliding ? _slideRoll : 0f;
        if (wallRunning)
            targetRoll = movement.WallSide * wallRoll;

        _roll = Mathf.Lerp(_roll, targetRoll, blend);

        // Опускание учитывает реальную высоту капсулы:
        // под потолком камера тоже останется низкой.
        float targetHeight = Mathf.Max(
            0.1f,
            _restPosition.y -
            movement.HeightLoss -
            (sliding ? slideEyeDrop : 0f)
        );

        _eyeHeight = Mathf.MoveTowards(
            _eyeHeight,
            targetHeight,
            (sliding ? 19f : 6f) * deltaTime
        );

        float pitch = wallRunning
            ? Mathf.Clamp(playerCamera.Pitch, -50f, 50f)
            : playerCamera.Pitch;

        virtualCamera.transform.SetLocalPositionAndRotation(
            new Vector3(
                _restPosition.x,
                _eyeHeight,
                _restPosition.z
            ),
            Quaternion.Euler(pitch, 0f, _roll)
        );

        // Чем выше скорость подката, тем сильнее эффект FOV.
        float speedFactor = Mathf.Sqrt(
            Mathf.InverseLerp(
                slideFovStartSpeed,
                Mathf.Max(
                    slideFovStartSpeed + 0.1f,
                    slideFovFullSpeed
                ),
                movement.HorizontalSpeed
            )
        );

        float boost = wallRunning
            ? wallFovBoost
            : sliding
                ? slideFovBoost * speedFactor
                : 0f;

        var lens = virtualCamera.Lens;

        lens.FieldOfView = Mathf.Lerp(
            lens.FieldOfView,
            Mathf.Clamp(_baseFov + boost + SpeedFovOffset, 1f, 179f),
            blend
        );

        virtualCamera.Lens = lens;

        // Импульс при касании земли.
        if (!_wasGrounded && grounded)
        {
            landingImpulse.GenerateImpulseWithVelocity(
                Vector3.down * landingStrength
            );
        }

        // Короткий импульс при запуске подката на земле.
        if (!_wasSliding && sliding && grounded)
        {
            landingImpulse.GenerateImpulseWithVelocity(
                Vector3.down * 0.035f
            );
        }

        _wasGrounded = grounded;
        _wasSliding = sliding;
    }
}
