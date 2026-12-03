using Game.Gameplay;
using UnityEngine;

/// <summary>После рикошета разворачивает камеру от стены — туда, куда игрока отбросило.</summary>
public class RotateCamToRicochetDir : MonoBehaviour
{
    public Ricochet ricochet;
    public PlayerCamera playerCam;

    [SerializeField, Min(0.01f), Tooltip("Длительность доворота, сек.")]
    private float _duration = 0.2f;
    [SerializeField, Tooltip("Смотреть по скорости после отскока. Выкл — строго по нормали стены.")]
    private bool _useBounceVelocity = true;
    [SerializeField, Tooltip("Не менять наклон камеры, только поворот влево/вправо.")]
    private bool _keepPitch = true;

    [Header("Когда крутить")]
    [SerializeField, Min(0f), Tooltip("Крутим только от сильных ударов: скорость в стену, ед./с. Рикошет сам срабатывает от 9.")]
    private float _minImpactSpeed = 12f;
    [SerializeField, Range(0f, 180f), Tooltip("Крутим, только если взгляд расходится с направлением отскока больше, чем на столько градусов.")]
    private float _minTurnAngle = 60f;
    [SerializeField, Range(0f, 1f), Tooltip("Какую часть поворота делать. 1 — до конца, 0.6 — довернуть на 60%.")]
    private float _turnFraction = 1f;

    private Movement _movement;

    private void Awake()
    {
        if (ricochet) _movement = ricochet.GetComponent<Movement>();
    }

    public void OnEnable()
    {
        ricochet.Ricocheted += RotCam;
    }

    public void RotCam(RicochetEvent @event)
    {
        if (@event.ImpactSpeed < _minImpactSpeed) return;

        // Ricochet поднимает событие уже после SetVelocity — скорость = направление отскока.
        Vector3 direction = @event.Normal;
        if (_useBounceVelocity && _movement)
        {
            Vector3 velocity = _movement.Velocity;
            velocity.y = 0f;
            if (velocity.sqrMagnitude > 0.01f) direction = velocity;
        }

        Vector3 forward = Vector3.ProjectOnPlane(ricochet.transform.forward, Vector3.up);
        float angle = Vector3.SignedAngle(forward, direction, Vector3.up);
        if (Mathf.Abs(angle) < _minTurnAngle) return;

        // Неполный доворот: поворачиваем направление к взгляду на (1 - fraction).
        direction = Quaternion.AngleAxis(angle * (_turnFraction - 1f), Vector3.up) * direction;
        playerCam.RotateTo(direction, _duration, _keepPitch);
    }

    public void OnDisable()
    {
        ricochet.Ricocheted -= RotCam;
    }
}
