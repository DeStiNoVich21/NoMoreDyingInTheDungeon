using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>Удар камнем о землю — для VFX, тряски камеры и очков стиля (убийства быстрым падением).</summary>
    public readonly struct StoneImpactEvent
    {
        public readonly Vector3 Point;
        public readonly float Radius;
        public readonly float FallHeight;
        public readonly int TargetsHit;
        public StoneImpactEvent(Vector3 point, float radius, float fallHeight, int targetsHit)
        {
            Point = point;
            Radius = radius;
            FallHeight = fallHeight;
            TargetsHit = targetsHit;
        }
    }

    /// <summary>
    /// Камень. Заговор — тяжёлые камешки по дуге. Заклинание (только в воздухе): игрок каменеет,
    /// почти теряет инерцию и резко падает вниз. Удар о землю бьёт по площади, игрок отскакивает вверх и расколдовывается.
    /// </summary>
    public sealed class StoneSpell : BasicSpell
    {
        public enum Phase { None, Hang, Fall }

        [Header("Падение камнем")]
        [SerializeField, Min(0f), Tooltip("Зависание перед падением, сек. Та самая короткая инерция.")]
        private float _hangTime = 0.06f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля горизонтальной скорости, что остаётся при окаменении.")]
        private float _keepHorizontal = 0.25f;
        [SerializeField, Min(0f), Tooltip("За сколько секунд падения гаснет оставшаяся горизонталь.")]
        private float _inertiaFade = 0.25f;
        [SerializeField, Min(1f), Tooltip("Скорость падения, ед./с.")]
        private float _fallSpeed = 38f;
        [SerializeField, Min(0.1f), Tooltip("Страховка: дольше этого не падаем.")]
        private float _maxFallTime = 3f;
        [SerializeField, Tooltip("Неуязвим, пока камень.")]
        private bool _invulnerable = true;

        [Header("Удар")]
        [SerializeField, Min(0f)] private float _impactRadius = 3.5f;
        [SerializeField, Min(0f)] private float _impactDamage = 2f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля урона на краю.")] private float _impactEdge = 0.5f;
        [SerializeField] private LayerMask _impactMask = Physics.DefaultRaycastLayers;

        [Header("Отскок")]
        [SerializeField, Min(0f), Tooltip("Отскок вверх после короткого падения, ед./с.")]
        private float _minBounce = 9f;
        [SerializeField, Min(0f), Tooltip("Отскок вверх после падения с высоты _bounceFullHeight.")]
        private float _maxBounce = 17f;
        [SerializeField, Min(0.1f), Tooltip("С какой высоты отскок максимальный, м.")]
        private float _bounceFullHeight = 12f;
        [SerializeField, Tooltip("Если кнопка заклинания зажата в момент удара о землю — не отскакиваем, остаёмся внизу. Одно нажатие — обычный отскок.")]
        private bool _holdToStay = true;

        [Header("Монетка (заговор)")]
        [SerializeField, Tooltip("Камень заговора — «монетка»: огонь и молния, попав в него, летят в ближайшего врага.")]
        private bool _cantripIsCoin = true;
        [SerializeField, Min(0f), Tooltip("Насколько легче попасть в камень, м (прибавка к радиусу).")]
        private float _coinHitRadius = 0.35f;
        [SerializeField, Min(1f), Tooltip("Радиус поиска врага от камня.")]
        private float _coinRange = 30f;
        [SerializeField, Min(1f), Tooltip("Множитель урона отражённого снаряда.")]
        private float _coinDamageMultiplier = 2f;
        [SerializeField, Min(0.1f), Tooltip("Множитель скорости отражённого снаряда.")]
        private float _coinSpeedMultiplier = 1.3f;

        [Header("Заряд рикошета")]
        [SerializeField, Min(1f), Tooltip("Во сколько раз сильнее следующий рикошет от стены. 1 — без заряда.")]
        private float _ricochetBoost = 1.4f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после удара о землю заряд живёт: отскочил и врезался в стену — рикошет сильнее.")]
        private float _ricochetBoostTime = 0.6f;

        private Phase _phase;
        private float _timer;
        private Vector3 _horizontal;
        private float _startY;
        private bool _wasInvulnerable;
        private CharacterController _controller;

        public Phase Current => _phase;
        public bool IsStone => _phase != Phase.None;

        private void Start() => _controller = System ? System.Movement.GetComponent<CharacterController>() : null;

        protected override bool CanCastSpell() => !IsStone && !_controller.isGrounded;

        protected override void CastCantrip()
        {
            ProjectileSettings settings = _cantripSettings;
            if (_cantripIsCoin)
            {
                settings.Deflector = true;
                settings.DeflectHitRadius = _coinHitRadius;
                settings.DeflectRange = _coinRange;
                settings.DeflectDamageMultiplier = _coinDamageMultiplier;
                settings.DeflectSpeedMultiplier = _coinSpeedMultiplier;
            }

            Fire(_cantripProjectile, settings);
        }

        protected override void CastSpell()
        {
            Vector3 velocity = System.Movement.Velocity;
            _horizontal = new Vector3(velocity.x, 0f, velocity.z) * _keepHorizontal;
            _startY = System.Movement.transform.position.y;
            _timer = 0f;
            _phase = _hangTime > 0f ? Phase.Hang : Phase.Fall;

            if (_invulnerable && System.Health)
            {
                _wasInvulnerable = System.Health.Invulnerable;
                System.Health.Invulnerable = true;
            }

            System.Movement.SetVelocity(_horizontal);
        }

        private void LateUpdate()
        {
            if (!IsStone) return;

            Movement movement = System.Movement;
            if (movement.Frozen)
            {
                Interrupt();
                return;
            }

            // Камень за стены не цепляется.
            movement.LockWallRun(0.1f);
            _timer += Time.deltaTime;

            if (_phase == Phase.Hang)
            {
                movement.SetVelocity(_horizontal);
                if (_timer < _hangTime) return;
                _phase = Phase.Fall;
                _timer = 0f;
            }

            // Приземлились этим кадром (Movement уже сдвинул контроллер в своём Update).
            if (_controller.isGrounded && _timer > 0f)
            {
                Impact();
                return;
            }

            if (_timer >= _maxFallTime)
            {
                Interrupt();
                return;
            }

            float fade = _inertiaFade > 0f ? Mathf.Clamp01(1f - _timer / _inertiaFade) : 0f;
            movement.SetVelocity(_horizontal * fade + Vector3.down * _fallSpeed);
        }

        private void Impact()
        {
            Movement movement = System.Movement;
            Vector3 feet = new(_controller.bounds.center.x, _controller.bounds.min.y, _controller.bounds.center.z);
            float fallHeight = Mathf.Max(0f, _startY - movement.transform.position.y);

            int hits = 0;
            if (_impactDamage > 0f && _impactRadius > 0f)
            {
                var info = new HitInfo(_impactDamage, DamageType.Stone, System.Owner, Team.Player);
                hits = Damage.HitArea(feet, _impactRadius, info, _impactMask, _impactEdge, System.Health);
            }

            EndStone();

            if (Game.Gameplay.Trampoline.TryFindUnder(_controller, out Game.Gameplay.Trampoline trampoline))
            {
                Vector3 velocity = movement.Velocity;
                Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z) * trampoline.StoneHorizontalMultiplier;
                movement.SetVelocityOverspeed(horizontal + Vector3.up * trampoline.StoneBounceSpeed);
                trampoline.StoneBounce(feet);
                if (System.Ricochet) System.Ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime);
            }
            else if (_holdToStay && System.SpellHeld)
            {
                movement.SetVelocity(Vector3.zero);
            }
            else
            {
                float bounce = Mathf.Lerp(_minBounce, _maxBounce, fallHeight / _bounceFullHeight);
                movement.SetVelocity(Vector3.up * bounce);
                if (System.Ricochet) System.Ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime);
            }
            EventBus.Raise(new StoneImpactEvent(feet, _impactRadius, fallHeight, hits));
        }

        public override void Interrupt()
        {
            if (IsStone) EndStone();
        }

        private void EndStone()
        {
            _phase = Phase.None;
            if (_invulnerable && System.Health)
                System.Health.Invulnerable = _wasInvulnerable;
        }
    }
}
