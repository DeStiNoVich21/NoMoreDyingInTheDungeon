using UnityEngine;

/// <summary>
/// «Зависание» на пике прыжка: когда вертикальная скорость около нуля, гравитация слабее,
/// поэтому игрок дольше в воздухе на вершине и успевает прицелиться/скастовать.
/// Плавно: чем ближе к пику, тем слабее гравитация.
/// </summary>
[DefaultExecutionOrder(-10)] // до Movement, чтобы множитель действовал в этом же кадре
[RequireComponent(typeof(Movement))]
public sealed class ApexHang : MonoBehaviour
{
    [SerializeField, Min(0.1f), Tooltip("Окно пика: |вертикальная скорость| меньше этого, ед./с.")]
    private float _apexThreshold = 3f;
    [SerializeField, Range(0f, 1f), Tooltip("Множитель гравитации в самой верхней точке. 1 — без эффекта.")]
    private float _apexGravityScale = 0.4f;
    [SerializeField, Tooltip("Работает, только пока держишь прыжок (отпустил — падаешь как обычно).")]
    private bool _requireJumpHeld = false;
    [SerializeField, Tooltip("Работает и на спуске после пика. Выкл — только на подъёме к пику.")]
    private bool _afterApex = true;

    private Movement _movement;

    private void Awake() => _movement = GetComponent<Movement>();

    private void Update()
    {
        _movement.GravityScale = GetScale();
    }

    private float GetScale()
    {
        if (!_movement.IsInAir) return 1f;
        if (_requireJumpHeld && !_movement.Input.JumpHeld) return 1f;

        float vertical = _movement.Velocity.y;
        if (!_afterApex && vertical < 0f) return 1f;

        float distanceToApex = Mathf.Abs(vertical);
        if (distanceToApex >= _apexThreshold) return 1f;

        // 0 на самом пике → 1 на краю окна.
        float t = distanceToApex / _apexThreshold;
        return Mathf.Lerp(_apexGravityScale, 1f, t * t);
    }

    private void OnDisable()
    {
        if (_movement) _movement.GravityScale = 1f;
    }
}
