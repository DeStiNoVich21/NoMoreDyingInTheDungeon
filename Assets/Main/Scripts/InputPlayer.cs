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

    // Спеллы: ЛКМ (Attack) — заговор, пока зажата; ПКМ — заклинание; 1-4 — выбор; колесо — листать.
    private Game.Spells.SpellSystem _spells;
    private InputActionMap _spellMap;

    internal void BindRollback(RollbackService service) => _rollback = service;
    private void Awake()
    {
        _inputActionAsset = new InputSystem_Actions();
        _rollbackAction = new InputAction("Rollback", InputActionType.Button,
            "<Keyboard>/r", interactions: "hold(duration=0.3)");
        _movement = GetComponent<Movement>();
        _playerCamera = GetComponentInChildren<PlayerCamera>();
        _spells = GetComponent<Game.Spells.SpellSystem>();
        CreateSpellActions();
    }

    private void CreateSpellActions()
    {
        _spellMap = new InputActionMap("Spells");
        InputAction cast = _spellMap.AddAction("CastSpell", InputActionType.Button);
        cast.AddBinding("<Mouse>/rightButton");
        cast.AddBinding("<Gamepad>/rightShoulder");
        cast.performed += _ => { if (_spells && !_movement.Frozen) _spells.CastSpell(); };
        cast.started += _ => { if (_spells) _spells.SpellHeld = true; };
        cast.canceled += _ => { if (_spells) _spells.SpellHeld = false; };

        for (int i = 0; i < 4; i++)
        {
            int index = i;
            InputAction select = _spellMap.AddAction($"Select{i + 1}", InputActionType.Button, $"<Keyboard>/{i + 1}");
            select.performed += _ => { if (_spells) _spells.Select(index); };
        }

        InputAction scroll = _spellMap.AddAction("Scroll", InputActionType.Value, "<Mouse>/scroll/y");
        scroll.performed += context =>
        {
            float value = context.ReadValue<float>();
            if (_spells && Mathf.Abs(value) > 0.01f) _spells.SelectNext(value > 0f ? -1 : 1);
        };
    }

    private void OnCantrip(InputAction.CallbackContext context)
    {
        if (_spells) _spells.SetCantripHeld(context.ReadValueAsButton() && !_movement.Frozen);
    }

    private void OnEnable()
    {
        _spellMap.Enable();
        _inputActionAsset.Player.Attack.performed += OnCantrip;
        _inputActionAsset.Player.Attack.canceled += OnCantrip;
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
        _spellMap.Disable();
        _inputActionAsset.Player.Attack.performed -= OnCantrip;
        _inputActionAsset.Player.Attack.canceled -= OnCantrip;
        if (_spells)
        {
            _spells.SetCantripHeld(false);
            _spells.SpellHeld = false;
        }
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
        _movement.Input.ReleaseSlide();
    }

    // Инпут только записывает намерения в Movement.Input; исполнять их или нет — решают стейты Movement.
    private void OnMove(InputAction.CallbackContext context)
    {
        Vector2 input = context.ReadValue<Vector2>();
        _movement.Input.Direction = new Vector3(input.x, 0f, input.y);
    }

    private void OnJump(InputAction.CallbackContext context)
    {
        if (_movement.Frozen) return;
        _movement.Input.PressJump();
    }

    private void OnJumpCanceled(InputAction.CallbackContext context)
    {
        _movement.Input.ReleaseJump();
    }

    private void OnSlide(InputAction.CallbackContext context)
    {
        if (_movement.Frozen) return;
        _movement.Input.PressSlide();
    }

    private void OnSlideCanceled(InputAction.CallbackContext context)
    {
        _movement.Input.ReleaseSlide();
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
        _spellMap?.Dispose();
        _inputActionAsset?.Dispose();
    }
}
