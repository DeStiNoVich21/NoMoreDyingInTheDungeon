using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class SkeletonArcher : Enemy
    {
        [Header("Лучник")]
        [SerializeField, Min(0f), Tooltip("Ближе — отходит.")] private float _minDistance = 6f;
        [SerializeField, Min(0f), Tooltip("Дальше — подходит.")] private float _maxDistance = 14f;
        [SerializeField, Min(1)] private int _shotsPerVolley = 2;
        [SerializeField, Min(0f), Tooltip("Пауза между выстрелами в залпе, сек.")] private float _shotInterval = 1.5f;
        [SerializeField, Min(0f), Tooltip("Пауза после залпа, сек.")] private float _volleyCooldown = 2f;
        [SerializeField, Min(0f), Tooltip("Задержка перед первым выстрелом, когда увидел игрока.")] private float _aimTime = 0.4f;
        [SerializeField, Tooltip("Откуда летят стрелы. Пусто — от глаз.")] private Transform _muzzle;
        [SerializeField, Tooltip("Префаб стрелы. Пусто — шарик.")] private EnemyProjectile _arrowPrefab;
        [SerializeField] private EnemyProjectileSettings _arrow = Arrow();

        private KeepDistance _keepDistance;
        private int _shotsLeft;
        private float _nextShot;

        protected override MovementStrategy CombatStrategy => _keepDistance;

        protected override void Awake()
        {
            base.Awake();
            _keepDistance = new KeepDistance(_minDistance, _maxDistance);
            _shotsLeft = _shotsPerVolley;
        }

        protected override void Tick()
        {
            if (State != Awareness.Combat || !Vision.CanSee)
            {
                _nextShot = Mathf.Max(_nextShot, Time.time + _aimTime);
                return;
            }

            if (Time.time < _nextShot) return;
            Shoot();

            if (--_shotsLeft > 0)
            {
                _nextShot = Time.time + _shotInterval;
                return;
            }

            _shotsLeft = _shotsPerVolley;
            _nextShot = Time.time + _volleyCooldown;
        }

        private void Shoot()
        {
            Vector3 origin = _muzzle ? _muzzle.position : Vision.EyePosition + transform.forward * 0.6f;
            Vector3 direction = (Vision.TargetPoint - origin).normalized;
            EnemyProjectile.Spawn(_arrowPrefab, origin, direction * _arrow.Speed, _arrow, gameObject);
        }

        protected override void OnResetState()
        {
            _shotsLeft = _shotsPerVolley;
            _nextShot = 0f;
        }

        private static EnemyProjectileSettings Arrow()
        {
            EnemyProjectileSettings settings = EnemyProjectileSettings.Default;
            settings.Speed = 20f;
            settings.Radius = 0.15f;
            settings.Type = DamageType.Projectile;
            settings.Color = new Color(0.92f, 0.9f, 0.8f);
            return settings;
        }
    }
}
