using System;
using Game.Core;
using UnityEngine;

namespace Game.Gameplay
{
    /// <summary>Raised when the player bounces off a wall.</summary>
    public readonly struct RicochetEvent
    {
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        /// <summary>Скорость, с которой врезались в стену (по нормали), ед./с.</summary>
        public readonly float ImpactSpeed;

        public RicochetEvent(Vector3 point, Vector3 normal, float impactSpeed)
        {
            Point = point;
            Normal = normal;
            ImpactSpeed = impactSpeed;
        }
    }

    /// <summary>
    /// Делает игрока «резиновым»: при быстром ударе в прямую стену отражает скорость от неё.
    /// Срабатывает от любого источника скорости (дэш, рокетджамп, подкат). Во время бега по стене не работает.
    /// </summary>
    [RequireComponent(typeof(Movement), typeof(CharacterController))]
    public sealed class Ricochet : MonoBehaviour
    {
        [Header("Когда отскакиваем")]
        [SerializeField, Tooltip("Слои, от которых можно отскочить.")]
        private LayerMask _mask = ~0;
        [SerializeField, Min(0f), Tooltip("Минимальная скорость именно в стену (по нормали), ед./с. Обычный бег — 5.")]
        private float _minImpactSpeed = 9f;
        [SerializeField, Range(0f, 89f), Tooltip("Максимальный угол между скоростью и нормалью стены. 0 — только лоб в лоб.")]
        private float _maxAngleFromNormal = 55f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Насколько стена может быть наклонена: |normal.y| не больше этого.")]
        private float _maxWallTilt = 0.2f;
        [SerializeField, Tooltip("Не отскакивать от стены, по которой можно побежать (ввод вдоль стены). Лобовые удары отскакивают всегда.")]
        private bool _preferWallRun = true;

        [Header("Как отскакиваем")]
        [SerializeField, Range(0f, 1.5f), Tooltip("Доля скорости в стену, которая возвращается обратно. 1 — идеальный мяч.")]
        private float _bounciness = 0.8f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля скорости вдоль стены, которая сохраняется.")]
        private float _keepAlongWall = 1f;
        [SerializeField, Min(0f), Tooltip("Подброс вверх при отскоке, ед./с.")]
        private float _upwardBoost = 2f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после отскока нельзя зацепиться за стену.")]
        private float _wallRunLock = 0.2f;
        [SerializeField, Min(0f), Tooltip("Защита от двойного срабатывания об один угол.")]
        private float _cooldown = 0.1f;

        /// <summary>Для эффектов и звука на самом игроке. Глобально то же событие идёт через EventBus.</summary>
        public event Action<RicochetEvent> Ricocheted;

        private Movement _movement;
        private CharacterController _controller;
        private float _readyTime;

        private void Awake()
        {
            _movement = GetComponent<Movement>();
            _controller = GetComponent<CharacterController>();
        }

        // CharacterController рассылает это всем скриптам на объекте во время Move.
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!enabled || _movement.Frozen || _movement.State == MovementState.WallRun)
                return;

            if ((_mask.value & (1 << hit.gameObject.layer)) == 0)
                return;

            // Только прямые стены, не пол и не склоны.
            if (Mathf.Abs(hit.normal.y) > _maxWallTilt)
                return;

            // Ступеньки и бордюры, на которые CharacterController и так шагает, не считаем стеной.
            if (hit.point.y < _controller.bounds.min.y + _controller.stepOffset)
                return;

            // Стенран в приоритете: игрок держит ввод вдоль стены — значит, хочет бежать по ней, а не отскочить.
            if (_preferWallRun && _movement.CanWallRunOn(hit.normal, hit.gameObject.layer))
                return;

            TryRicochet(hit.normal, hit.point);
        }

        /// <summary>
        /// Отражает скорость игрока от поверхности с этой нормалью, если удар достаточно сильный и прямой.
        /// Можно вызывать снаружи: камень, рикошет от выстрела.
        /// </summary>
        public bool TryRicochet(Vector3 normal, Vector3 point)
        {
            if (Time.time < _readyTime)
                return false;

            Vector3 wallNormal = Vector3.ProjectOnPlane(normal, Vector3.up).normalized;
            if (wallNormal == Vector3.zero)
                return false;

            Vector3 velocity = _movement.Velocity;
            Vector3 horizontal = new(velocity.x, 0f, velocity.z);

            float intoWall = -Vector3.Dot(horizontal, wallNormal);
            if (intoWall < _minImpactSpeed)
                return false;

            if (Vector3.Angle(-horizontal, wallNormal) > _maxAngleFromNormal)
                return false;

            Vector3 alongWall = horizontal + wallNormal * intoWall;
            Vector3 bounced = alongWall * _keepAlongWall + wallNormal * (intoWall * _bounciness);
            float vertical = Mathf.Max(velocity.y, 0f) + _upwardBoost;

            _movement.SetVelocity(bounced + Vector3.up * vertical);
            _movement.LockWallRun(_wallRunLock);
            _readyTime = Time.time + _cooldown;

            var evt = new RicochetEvent(point, wallNormal, intoWall);
            Ricocheted?.Invoke(evt);
            EventBus.Raise(evt);
            return true;
        }
    }
}
