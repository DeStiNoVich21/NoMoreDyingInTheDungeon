using DG.Tweening;
using Unity.Cinemachine;
using UnityEngine;

[RequireComponent(typeof(CinemachineCamera))]
public sealed class PlayerCamera : MonoBehaviour
{
    [SerializeField] CinemachineCamera _cinemachineVirtualCamera;

    [SerializeField] private float mouseSensitivity = 0.12f;
    [SerializeField] private float stickTurnSpeed = 180f;
    [SerializeField] private Transform playerBody;

    //Camera turn limit
    [SerializeField, Range(0f,89f)] private float turnLimit = 85f;
    private float _currentPitch = 0f;
    public float Pitch => _currentPitch;

    private Tween _RotTween;
    
    private void Awake()
    {
        _cinemachineVirtualCamera = GetComponent<CinemachineCamera>();
        _currentPitch = Mathf.DeltaAngle(0f, _cinemachineVirtualCamera.transform.localEulerAngles.x);
    }
    void Start()
    {
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }
    internal void ResetAfterTeleport(Vector3 displacement)
    {
        _currentPitch = 0f;
        _cinemachineVirtualCamera.OnTargetObjectWarped(playerBody, displacement);
        _cinemachineVirtualCamera.PreviousStateIsValid = false;
    }

    /// <summary>
    /// Плавно разворачивает взгляд по направлению <paramref name="direction"/> (направление, не точка).
    /// Крутит те же величины, что и мышь: yaw тела и pitch. Доворот добавляется по шагам,
    /// поэтому мышь во время твина продолжает работать.
    /// </summary>
    /// <param name="keepPitch">true — только поворот влево/вправо, наклон не трогаем.</param>
    public void RotateTo(Vector3 direction, float duration = 0.2f, bool keepPitch = true)
    {
        Vector3 flat = Vector3.ProjectOnPlane(direction, Vector3.up);
        if (flat.sqrMagnitude < 0.0001f) return;

        Vector3 bodyForward = Vector3.ProjectOnPlane(playerBody.forward, Vector3.up);
        float yawDelta = Vector3.SignedAngle(bodyForward, flat, Vector3.up);

        // Положительный pitch — взгляд вниз.
        float targetPitch = keepPitch ? _currentPitch : -Mathf.Asin(Mathf.Clamp(direction.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
        float pitchDelta = Mathf.Clamp(targetPitch, -turnLimit, turnLimit) - _currentPitch;

        _RotTween?.Kill();
        float applied = 0f;
        _RotTween = DOVirtual.Float(0f, 1f, duration, t =>
            {
                float step = t - applied;
                applied = t;
                playerBody.Rotate(0f, yawDelta * step, 0f);
                _currentPitch = Mathf.Clamp(_currentPitch + pitchDelta * step, -turnLimit, turnLimit);
            })
            .SetEase(Ease.OutCubic)
            .SetUpdate(true); // хитстоп/слоумо не тормозят камеру
    }

    private void OnDestroy() => _RotTween?.Kill();

    public void Look(Vector2 input, bool isPointer)
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        
        float lookDelta = Time.timeScale <= 0f ? Time.unscaledDeltaTime : Time.deltaTime;
        Vector2 rotation = input * (isPointer ? mouseSensitivity : stickTurnSpeed * lookDelta);
        
        playerBody.Rotate(0f, rotation.x, 0f);
        //Влево вправо
        
        //Вверх вниз (+= инвертирует вращение когда дефолт -=) 
        _currentPitch -= rotation.y;
        _currentPitch = Mathf.Clamp(_currentPitch, -turnLimit, turnLimit);
        
        //_cinemachineVirtualCamera.transform.localRotation = Quaternion.Euler(_currentPitch, 0f, 0f);
    }
    
}
