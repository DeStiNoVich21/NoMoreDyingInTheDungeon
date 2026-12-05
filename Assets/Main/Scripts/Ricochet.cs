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
        /// <summary>Множитель заряда, с которым случился отскок. 1 — обычный рикошет.</summary>
        public readonly float Boost;

        public RicochetEvent(Vector3 point, Vector3 normal, float impactSpeed, float boost = 1f)
        {
            Point = point;
            Normal = normal;
            ImpactSpeed = impactSpeed;
            Boost = boost;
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
        [SerializeField, Tooltip("Отскок от стен при ударе. Выключено — игрок от стен не отскакивает вообще (даже с дэша).")]
        private bool _wallBounce = false;

        [Header("Как отскакиваем")]
        [SerializeField, Range(0f, 1.5f), Tooltip("Доля скорости в стену, которая возвращается обратно. 1 — идеальный мяч.")]
        private float _bounciness = 0.8f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля скорости вдоль стены, которая сохраняется.")]
        private float _keepAlongWall = 1f;
        [SerializeField, Min(0f), Tooltip("Подброс вверх при отскоке, ед./с.")]
        private float _upwardBoost = 2f;
        [SerializeField, Min(0f), Tooltip("Горизонтальная скорость удара выше этого не усиливает отскок, ед./с. Дэш (42) иначе отражается целиком.")]
        private float _maxImpactSpeed = 20f;
        [SerializeField, Min(0f), Tooltip("Сколько вертикальной скорости до удара переходит в отскок, не больше, ед./с. Дэш чуть вверх иначе запускает в небо.")]
        private float _maxInheritedRise = 4f;
        [SerializeField, Min(0f), Tooltip("Потолок вертикальной скорости после отскока, ед./с. Прыжок — около 13.")]
        private float _maxBounceUp = 14f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после отскока нельзя зацепиться за стену.")]
        private float _wallRunLock = 0.2f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после отскока зажатый ввод почти не крутит скорость (иначе W разворачивает отскок обратно в стену).")]
        private float _airControlLock = 0.3f;
        [SerializeField, Min(0f), Tooltip("Защита от двойного срабатывания об один угол.")]
        private float _cooldown = 0.1f;

        [Header("Заряд следующего рикошета")]
        [SerializeField, Tooltip("Множитель заряда влияет и на вертикальный подброс.")]
        private bool _boostVertical = true;
        [SerializeField, Tooltip("Усиленный рикошет пробивает потолок горизонтальной скорости Movement (maxHorizontalSpeed).")]
        private bool _boostBreaksSpeedCap = true;

        /// <summary>Для эффектов и звука на самом игроке. Глобально то же событие идёт через EventBus.</summary>
        public event Action<RicochetEvent> Ricocheted;

        /// <summary>Заряд появился или обновился (множитель, секунд осталось). Для свечения/следа.</summary>
        public event Action<float, float> BoostArmed;

        /// <summary>Заряд пропал: true — потрачен на рикошет, false — истёк по таймеру.</summary>
        public event Action<bool> BoostEnded;

        private Movement _movement;
        private CharacterController _controller;
        private float _readyTime;
        private float _boost = 1f;
        private float _boostLift;
        private float _boostEndTime;

        /// <summary>Следующий рикошет усилен.</summary>
        public bool IsBoosted => _boost > 1f && Time.time < _boostEndTime;
        public float BoostMultiplier => IsBoosted ? _boost : 1f;
        public float BoostTimeLeft => IsBoosted ? _boostEndTime - Time.time : 0f;

        private void Awake()
        {
            _movement = GetComponent<Movement>();
            _controller = GetComponent<CharacterController>();
        }

        private void Update()
        {
            // Дэш так и не врезался в стену — заряд сгорает.
            if (_boost > 1f && Time.time >= _boostEndTime)
                ClearBoost(false);
        }

        /// <summary>
        /// Заряжает следующий рикошет: он будет сильнее в <paramref name="multiplier"/> раз,
        /// если случится в течение <paramref name="duration"/> секунд. Повторный заряд берёт больший множитель,
        /// а таймер при <paramref name="refresh"/> начинается заново (иначе — остаётся больший из двух).
        /// </summary>
        /// <param name="lift">Дополнительный подброс вверх при усиленном отскоке, ед./с: отскок идёт не только назад, но и вверх.</param>
        public void ArmBoost(float multiplier, float duration, bool refresh = true, float lift = 0f)
        {
            if (multiplier <= 1f || duration <= 0f) return;

            bool active = IsBoosted;
            _boost = active ? Mathf.Max(_boost, multiplier) : multiplier;
            _boostLift = active ? Mathf.Max(_boostLift, lift) : lift;
            float end = Time.time + duration;
            _boostEndTime = active && !refresh ? Mathf.Max(_boostEndTime, end) : end;
            BoostArmed?.Invoke(_boost, _boostEndTime - Time.time);
        }

        /// <summary>Снимает заряд (смерть, телепорт и т.п.).</summary>
        public void CancelBoost()
        {
            if (_boost > 1f) ClearBoost(false);
        }

        private void ClearBoost(bool consumed)
        {
            _boost = 1f;
            _boostLift = 0f;
            _boostEndTime = 0f;
            BoostEnded?.Invoke(consumed);
        }

        // CharacterController рассылает это всем скриптам на объекте во время Move.
        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!enabled || _movement.Frozen || _movement.State == MovementState.WallRun)
                return;

            if (!_wallBounce)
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

            float boost = BoostMultiplier;
            float impactScale = horizontal.magnitude > _maxImpactSpeed ? _maxImpactSpeed / horizontal.magnitude : 1f;
            Vector3 alongWall = (horizontal + wallNormal * intoWall) * impactScale;
            float reflected = intoWall * impactScale * _bounciness;
            Vector3 bounced = (alongWall * _keepAlongWall + wallNormal * reflected) * boost;
            float lift = _boostVertical ? _upwardBoost * boost : _upwardBoost;
            float vertical = Mathf.Clamp(velocity.y, 0f, _maxInheritedRise) + lift;
            if (boost > 1f) vertical += _boostLift;
            vertical = Mathf.Min(vertical, _maxBounceUp);

            // Усиленный отскок может пробить потолок скорости Movement (перегон потом плавно гаснет).
            if (boost > 1f && _boostBreaksSpeedCap) _movement.SetVelocityOverspeed(bounced + Vector3.up * vertical);
            else _movement.SetVelocity(bounced + Vector3.up * vertical);
            _movement.LockWallRun(_wallRunLock);
            _movement.LockAirControl(_airControlLock);
            _readyTime = Time.time + _cooldown;
            if (boost > 1f) ClearBoost(true);

            var evt = new RicochetEvent(point, wallNormal, intoWall, boost);
            Ricocheted?.Invoke(evt);
            EventBus.Raise(evt);
            return true;
        }
    }
}
