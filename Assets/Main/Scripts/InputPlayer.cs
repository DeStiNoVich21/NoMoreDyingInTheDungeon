using Game.Gameplay.Rollback;
using UnityEngine;
using UnityEngine.InputSystem;

public sealed class InputPlayer : MonoBehaviour
{
    private InputSystem_Actions _inputActionAsset;
    private Movement _movement;
    private PlayerCamera _playerCamera;
    private InputAction _rollbackAction;
    private RollbackService _rollback;

    internal void BindRollback(RollbackService service) => _rollback = service;
    private void Awake()
    {
        _inputActionAsset = new InputSystem_Actions();
        _rollbackAction = new InputAction("Rollback", InputActionType.Button,
            "<Keyboard>/r", interactions: "hold(duration=0.3)");
        _movement = GetComponent<Movement>();
        _playerCamera = GetComponentInChildren<PlayerCamera>();
    }
    
    private void OnEnable()
    {
        _inputActionAsset.Enable();
        _rollbackAction.performed += OnRollback;
        _rollbackAction.Enable();
        _inputActionAsset.Player.Move.Enable();
        _inputActionAsset.Player.Jump.Enable();
        _inputActionAsset.Player.Look.Enable();
        
        _inputActionAsset.Player.Look.performed += OnLook;
        
        _inputActionAsset.Player.Move.performed += OnMove;
        _inputActionAsset.Player.Move.canceled += OnMove;

        _inputActionAsset.Player.Jump.performed += OnJump;
        _inputActionAsset.Player.Jump.canceled += OnJumpCanceled;
        
        _inputActionAsset.Player.Crouch.performed += OnSlide;
        _inputActionAsset.Player.Crouch.canceled += OnSlideCanceled;
    }

    private void OnDisable()
    {
        _rollbackAction.performed -= OnRollback;
        _rollbackAction.Disable();
        _inputActionAsset.Disable();
        _inputActionAsset.Player.Move.Disable();
        _inputActionAsset.Player.Jump.Disable();
        _inputActionAsset.Player.Look.Disable();
        
        _inputActionAsset.Player.Look.performed -= OnLook;
        
        _inputActionAsset.Player.Move.performed -= OnMove;
        _inputActionAsset.Player.Move.canceled -= OnMove;
        
        _inputActionAsset.Player.Jump.performed -= OnJump;
        _inputActionAsset.Player.Jump.canceled -= OnJumpCanceled;
        
        _inputActionAsset.Player.Crouch.performed -= OnSlide;
        _inputActionAsset.Player.Crouch.canceled -= OnSlideCanceled;
        _movement.SlideHeld = false;
    }

    private void OnMove(InputAction.CallbackContext context)
    {
        Vector2 input = context.ReadValue<Vector2>();
        _movement.Direction = new Vector3(input.x, 0f, input.y);
    }

    private void OnJumpCanceled(InputAction.CallbackContext context)
    {
        _movement.JumpHeld = false;
    }
    private void OnJump(InputAction.CallbackContext context)
    {
        if (_movement.Frozen) return;
        _movement.JumpHeld = context.ReadValueAsButton();
        _movement.Jump();
    }
    private void OnSlide(InputAction.CallbackContext context)
    {
        if (_movement.Frozen) return;
        _movement.SlideHeld = true;
        _movement.RequestSlide();
    }

    private void OnSlideCanceled(InputAction.CallbackContext context)
    {
        _movement.SlideHeld = false;
    }
    private void OnLook(InputAction.CallbackContext context)
    {
        if (_movement.Frozen) return;
        Vector2 input = context.ReadValue<Vector2>();
        bool isPointer = context.control.device is Pointer;

        _playerCamera.Look(input, isPointer);
    }
    private void OnRollback(InputAction.CallbackContext context)
    {
        if (_rollback) _rollback.Die(DeathCause.Manual, false);
    }

    private void OnDestroy()
    {
        _rollbackAction?.Dispose();
        _inputActionAsset?.Dispose();
    }
}
