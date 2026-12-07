using Game.Animations;
using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class SkeletonArcher : Enemy
    {
        #region Variables & Serialized Fields
        private const float NoPendingShot = -1f;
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

        [Header("Анимация")]
        [SerializeField] private ModelAnimator _animator;
        [SerializeField, Min(0f), Tooltip("Задержка от начала SkeletonShoot до выпуска стрелы, сек.")]
        private float _shotDelay = 0.25f;

        private KeepDistance _keepDistance;
        private int _shotsLeft;
        private float _nextShot;
        private float _shootAt = NoPendingShot;
        private float ShotWindup => Mathf.Max(0.2f, _shotDelay);
        private Vector3 ShotOrigin => _muzzle ? _muzzle.position : Vision.EyePosition + transform.forward * 0.6f;
        #endregion

        #region Unity Lifecycle
        protected override void Awake()
        {
            base.Awake();
            _keepDistance = new KeepDistance(_minDistance, _maxDistance);
            _shotsLeft = _shotsPerVolley;
            Debug.Assert(_animator != null, "SkeletonArcher requires its model animation reference.", this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _shootAt = NoPendingShot;
        }
        #endregion

        #region Public API
        #endregion

        #region Private Logic Methods
        protected override MovementStrategy CombatStrategy => _keepDistance;

        protected override void Tick()
        {
            if (State != Awareness.Combat || !Vision.CanSee)
            {
                CancelShot();
                _nextShot = Mathf.Max(_nextShot, Time.time + _aimTime);
                return;
            }

            if (_shootAt >= 0f)
            {
                if (Time.time < _shootAt)
                {
                    ShowAttackTelegraph(ShotOrigin, _shootAt - Time.time, ShotWindup);
                    return;
                }

                ClearAttackTelegraph();
                _shootAt = NoPendingShot;
                Shoot();
                return;
            }

            if (Time.time < _nextShot) return;
            if (_animator != null) _animator.PlayAction();
            _shootAt = Time.time + ShotWindup;
            ShowAttackTelegraph(ShotOrigin, ShotWindup, ShotWindup);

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
            Vector3 origin = ShotOrigin;
            Vector3 direction = (Vision.TargetPoint - origin).normalized;
            EnemyProjectile.Spawn(_arrowPrefab, origin, direction * _arrow.Speed, _arrow, gameObject);
        }

        private void CancelShot()
        {
            if (_shootAt < 0f) return;
            ClearAttackTelegraph();
            _shootAt = NoPendingShot;
            if (_animator != null) _animator.PlayIdle();
        }

        protected override void OnResetState()
        {
            _shotsLeft = _shotsPerVolley;
            _nextShot = 0f;
            _shootAt = NoPendingShot;
            if (_animator != null) _animator.PlayIdle();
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
        #endregion

        #region Event Handlers
        #endregion
    }
}
