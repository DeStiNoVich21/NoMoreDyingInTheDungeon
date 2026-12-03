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

    public void RotateTo(Vector3 dir)
    {
        _RotTween?.Kill();
        _RotTween = transform.DOLookAt(dir,0.2f);
    }

    public void Look(Vector2 input, bool isPointer)
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;
        
        Vector2 rotation = input * ( isPointer ? mouseSensitivity : stickTurnSpeed * Time.deltaTime);
        
        playerBody.Rotate(0f, rotation.x, 0f);
        //Влево вправо
        
        //Вверх вниз (+= инвертирует вращение когда дефолт -=) 
        _currentPitch -= rotation.y;
        _currentPitch = Mathf.Clamp(_currentPitch, -turnLimit, turnLimit);
        
        //_cinemachineVirtualCamera.transform.localRotation = Quaternion.Euler(_currentPitch, 0f, 0f);
    }
    
}
