using UnityEngine;

/// <summary>
/// Намерения игрока на текущий момент. InputPlayer только пишет сюда, Movement только читает.
/// Стейт либо исполняет намерение (Consume), либо игнорирует его — тогда оно сгорает само:
/// прыжок по истечении буфера, подкат в конце кадра.
/// </summary>
public struct MovementInput
{
    /// <summary>Куда хочет идти игрок, в локальных осях (x — вбок, z — вперёд).</summary>
    public Vector3 Direction;

    /// <summary>Кнопка прыжка зажата (автобаннихоп).</summary>
    public bool JumpHeld;

    /// <summary>Кнопка подката зажата (подкат длится, пока держишь).</summary>
    public bool SlideHeld;

    private readonly float _jumpBufferTime;
    private float _jumpTimer;
    private bool _slidePressed;

    public MovementInput(float jumpBufferTime) : this() => _jumpBufferTime = jumpBufferTime;

    /// <summary>Прыжок нажат недавно и ещё не исполнен.</summary>
    public bool WantsJump => _jumpTimer > 0f;

    /// <summary>Подкат нажат в этом кадре и ещё не исполнен.</summary>
    public bool WantsSlide => _slidePressed;

    public void PressJump()
    {
        JumpHeld = true;
        // Хотя бы на один кадр, даже если буфер выключен.
        _jumpTimer = Mathf.Max(_jumpBufferTime, 0.0001f);
    }

    public void ReleaseJump() => JumpHeld = false;

    public void PressSlide()
    {
        SlideHeld = true;
        _slidePressed = true;
    }

    public void ReleaseSlide() => SlideHeld = false;

    /// <summary>Стейт исполнил прыжок.</summary>
    public void ConsumeJump() => _jumpTimer = 0f;

    /// <summary>Стейт исполнил подкат.</summary>
    public void ConsumeSlide() => _slidePressed = false;

    /// <summary>Вызывается Movement в конце кадра: сжигает неисполненные намерения.</summary>
    public void EndFrame(float deltaTime)
    {
        _jumpTimer = Mathf.Max(0f, _jumpTimer - deltaTime);
        _slidePressed = false;
    }

    /// <summary>Сбрасывает всё (телепорт, откат).</summary>
    public void Clear()
    {
        Direction = Vector3.zero;
        JumpHeld = false;
        SlideHeld = false;
        _jumpTimer = 0f;
        _slidePressed = false;
    }
}
