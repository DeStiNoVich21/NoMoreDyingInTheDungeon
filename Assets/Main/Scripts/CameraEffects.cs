using System;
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
    [SerializeField, Min(0f), Tooltip("Насколько глаза ниже верха капсулы, когда она сжата (подкат, низкий потолок), м.")]
    private float eyeBelowCapsuleTop = 0.25f;

    // Скорости для настройки силы расширения FOV.
    [SerializeField] private float slideFovStartSpeed = 5f;
    [SerializeField] private float slideFovFullSpeed = 18f;

    [Header("Landing")]
    [SerializeField] private float landingStrength = 0.075f;

    [Header("Head bob")]
    [SerializeField, Min(0f), Tooltip("Покачивание вверх-вниз, м.")]
    private float _bobAmplitude = 0.045f;
    [SerializeField, Min(0f), Tooltip("Покачивание влево-вправо, м.")]
    private float _bobSideAmplitude = 0.025f;
    [SerializeField, Min(0f), Tooltip("Лёгкий крен в такт шагам, градусы.")]
    private float _bobRoll = 0.6f;
    [SerializeField, Min(0.1f), Tooltip("Длина шага, м: такт покачивания идёт от пройденного пути, а не от времени.")]
    private float _bobStepLength = 2.2f;
    [SerializeField, Min(0.1f), Tooltip("С этой скорости покачивание в полную силу.")]
    private float _bobFullSpeed = 8f;
    [SerializeField, Range(0f, 1f), Tooltip("Сила покачивания при беге по стене (доля от обычной).")]
    private float _wallRunBobScale = 0.6f;
    [SerializeField, Min(0f), Tooltip("Как быстро покачивание появляется/затухает.")]
    private float _bobBlendSpeed = 10f;

    [Header("Wall run camera")]
    [SerializeField, Min(0f), Tooltip("Насколько камера сдвигается ОТ стены при беге по ней, м.")]
    private float _wallCameraOffset = 0.25f;
    [SerializeField, Min(0f)] private float _wallOffsetSpeed = 8f;

    [Header("Anti-clipping")]
    [SerializeField, Tooltip("Во что камера не должна проваливаться.")]
    private LayerMask _collisionMask = Physics.DefaultRaycastLayers;
    [SerializeField, Min(0.01f), Tooltip("Минимальная «толщина» камеры. Реальная берётся не меньше, чем размер ближней плоскости отсечения (near clip + FOV), иначе её углы режут стену.")]
    private float _cameraRadius = 0.15f;
    [SerializeField, Min(0f), Tooltip("Если стена прямо перед камерой ближе этого — камеру отодвигаем назад.")]
    private float _minWallDistance = 0.35f;
    [SerializeField, Min(0f), Tooltip("Максимум, на сколько камеру можно отодвинуть назад, м.")]
    private float _maxPushBack = 0.35f;
    [SerializeField, Min(0f)] private float _pushBackSpeed = 20f;

    /// <summary>Шаг в такт покачиванию (низ «волны»). Для звука шагов.</summary>
    public event Action Footstep;

    /// <summary>Добавка к FOV от скорости. Пишет SpeedFov.</summary>
    public float SpeedFovOffset { get; set; }

    private Vector3 _restPosition;
    private float _baseFov;
    private float _eyeHeight;
    private float _roll;

    private float _bobPhase;
    private float _bobWeight;
    private int _lastStep;
    private Vector3 _wallOffset;
    private float _pushBack;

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
        _bobWeight = 0f;
        _wallOffset = Vector3.zero;
        _pushBack = 0f;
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
            Mathf.Min(_restPosition.y, movement.CapsuleTop - eyeBelowCapsuleTop),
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

        Vector3 bob = UpdateHeadBob(deltaTime, wallRunning, out float bobRoll);
        UpdateWallOffset(deltaTime, wallRunning);

        Quaternion localRotation = Quaternion.Euler(pitch, 0f, _roll + bobRoll);
        Vector3 localPosition = new Vector3(_restPosition.x, _eyeHeight, _restPosition.z) + bob + _wallOffset;
        localPosition = ResolveClipping(localPosition, localRotation, deltaTime);

        virtualCamera.transform.SetLocalPositionAndRotation(localPosition, localRotation);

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

    /// <summary>
    /// Покачивание при беге: такт — от пройденного пути (шаг = _bobStepLength), сила — от скорости.
    /// Вверх-вниз два раза за цикл, влево-вправо один (как ноги). В воздухе и в подкате плавно затухает.
    /// </summary>
    private Vector3 UpdateHeadBob(float deltaTime, bool wallRunning, out float roll)
    {
        float speed = movement.HorizontalSpeed;
        float target = movement.State == MovementState.Walking ? 1f
            : wallRunning ? _wallRunBobScale
            : 0f;
        target *= Mathf.Clamp01(speed / _bobFullSpeed);
        _bobWeight = Mathf.Lerp(_bobWeight, target, 1f - Mathf.Exp(-_bobBlendSpeed * deltaTime));

        if (target > 0f)
        {
            // Один шаг = половина цикла (π).
            _bobPhase += speed * deltaTime / _bobStepLength * Mathf.PI;
            int step = Mathf.FloorToInt(_bobPhase / Mathf.PI);
            if (step != _lastStep)
            {
                _lastStep = step;
                Footstep?.Invoke();
            }
        }

        roll = Mathf.Sin(_bobPhase) * _bobRoll * _bobWeight;
        if (_bobWeight < 0.001f) return Vector3.zero;

        // Низ «волны» — в момент шага: -|cos| даёт резкий удар ногой и мягкий подъём.
        float vertical = (0.5f - Mathf.Abs(Mathf.Cos(_bobPhase))) * 2f * _bobAmplitude;
        float side = Mathf.Sin(_bobPhase) * _bobSideAmplitude;
        return new Vector3(side, vertical, 0f) * _bobWeight;
    }

    /// <summary>При беге по стене сдвигаем камеру от стены (в локальных осях тела игрока).</summary>
    private void UpdateWallOffset(float deltaTime, bool wallRunning)
    {
        Vector3 target = Vector3.zero;
        if (wallRunning)
        {
            Vector3 away = Vector3.ProjectOnPlane(movement.WallNormal, Vector3.up);
            Transform parent = virtualCamera.transform.parent;
            if (away.sqrMagnitude > 0.0001f)
                target = (parent ? parent.InverseTransformDirection(away.normalized) : away.normalized) * _wallCameraOffset;
        }

        _wallOffset = Vector3.Lerp(_wallOffset, target, 1f - Mathf.Exp(-_wallOffsetSpeed * deltaTime));
    }

    /// <summary>
    /// Не даёт камере провалиться в стену: 1) от центра головы до желаемой точки — sphere cast, камера встаёт до стены;
    /// 2) если стена прямо по взгляду ближе _minWallDistance — отодвигаем камеру назад (если сзади свободно).
    /// </summary>
    private Vector3 ResolveClipping(Vector3 localPosition, Quaternion localRotation, float deltaTime)
    {
        Transform parent = virtualCamera.transform.parent;
        if (!parent) return localPosition;

        // Безопасная точка: ось капсулы на высоте глаз — она всегда внутри игрока.
        Vector3 pivot = parent.TransformPoint(new Vector3(0f, localPosition.y, 0f));
        Vector3 desired = parent.TransformPoint(localPosition);
        Vector3 toDesired = desired - pivot;
        float distance = toDesired.magnitude;
        float radius = CameraRadius();

        if (Physics.CheckSphere(pivot, radius, _collisionMask, QueryTriggerInteraction.Ignore) && OverlapsWorld(pivot, radius))
        {
            // Даже центр головы слишком близко к стене (капсула уже упирается) — убираем боковой сдвиг совсем.
            desired = pivot;
        }
        else if (distance > 0.001f &&
                 Physics.SphereCast(pivot, radius, toDesired / distance, out RaycastHit hit, distance, _collisionMask,
                     QueryTriggerInteraction.Ignore) && !IsPlayer(hit.collider))
        {
            desired = pivot + toDesired / distance * hit.distance;
        }

        // Стена прямо по взгляду (горизонтально) слишком близко — отходим назад.
        Vector3 forward = Vector3.ProjectOnPlane(parent.rotation * localRotation * Vector3.forward, Vector3.up);
        float targetPush = 0f;
        if (forward.sqrMagnitude > 0.0001f && _minWallDistance > 0f)
        {
            forward.Normalize();
            if (Physics.SphereCast(desired, radius, forward, out RaycastHit front, _minWallDistance, _collisionMask,
                    QueryTriggerInteraction.Ignore) && !IsPlayer(front.collider))
            {
                targetPush = Mathf.Min(_maxPushBack, _minWallDistance - front.distance);

                // Сзади тоже стена (узкий коридор) — отходим не дальше неё.
                if (Physics.SphereCast(desired, radius, -forward, out RaycastHit back, targetPush, _collisionMask,
                        QueryTriggerInteraction.Ignore) && !IsPlayer(back.collider))
                    targetPush = back.distance;
            }
        }

        _pushBack = Mathf.Lerp(_pushBack, targetPush, 1f - Mathf.Exp(-_pushBackSpeed * deltaTime));
        desired -= forward * _pushBack;
        return parent.InverseTransformPoint(desired);
    }

    private bool IsPlayer(Collider collider) => movement && collider.transform.IsChildOf(movement.transform);

    private static readonly Collider[] Overlaps = new Collider[8];

    private bool OverlapsWorld(Vector3 point, float radius)
    {
        int count = Physics.OverlapSphereNonAlloc(point, radius, Overlaps, _collisionMask, QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++)
            if (!IsPlayer(Overlaps[i])) return true;
        return false;
    }

    /// <summary>
    /// Сколько места нужно камере: расстояние до угла ближней плоскости отсечения.
    /// При near 0.3 и широком FOV это ~0.45 м — поэтому стена режется, даже если сама камера в неё не входит.
    /// </summary>
    private float CameraRadius()
    {
        LensSettings lens = virtualCamera.Lens;
        float halfV = Mathf.Tan(lens.FieldOfView * 0.5f * Mathf.Deg2Rad);
        Camera output = Camera.main;
        float aspect = output ? output.aspect : 16f / 9f;
        float corner = lens.NearClipPlane * Mathf.Sqrt(1f + halfV * halfV * (1f + aspect * aspect));
        return Mathf.Max(_cameraRadius, corner + 0.02f);
    }
}
