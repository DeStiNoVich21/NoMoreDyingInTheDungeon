using Game.Animations;
using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class LavaWorm : Enemy
    {
        [Header("Лавовый червь")]
        [SerializeField, Min(0f)] private float _minDistance = 5f;
        [SerializeField, Min(0f)] private float _maxDistance = 13f;
        [SerializeField, Min(0.1f), Tooltip("Раз во сколько секунд плюётся.")] private float _spitInterval = 2.5f;
        [SerializeField, Min(0f), Tooltip("Задержка перед первым плевком, когда увидел игрока.")] private float _aimTime = 0.6f;
        [SerializeField, Tooltip("Рот. Пусто — от глаз.")] private Transform _mouth;
        [SerializeField, Tooltip("Префаб плевка. Пусто — шарик.")] private EnemyProjectile _spitPrefab;
        [SerializeField] private EnemyProjectileSettings _spit = Spit();
        [SerializeField, Tooltip("Оставлять горящую лужу там, куда упал плевок.")] private bool _leavePuddle = true;
        [SerializeField] private EnemyHazardSettings _puddle = Puddle();

        [Header("Анимация")]
        [SerializeField, Tooltip("Пусто — ищется на объекте. Перед плевком играет атаку.")] private ModelAnimator _animator;
        [SerializeField, Min(0f), Tooltip("Через сколько секунд после начала атаки вылетает плевок (кадр, где открыта пасть).")]
        private float _spitDelay = 0.25f;

        private KeepDistance _keepDistance;
        private float _nextSpit;
        private float _spitAt = -1f;
        private float SpitWindup => Mathf.Max(0.2f, _spitDelay);
        private Vector3 SpitOrigin => _mouth ? _mouth.position : Vision.EyePosition + transform.forward * 0.6f;

        protected override MovementStrategy CombatStrategy => _keepDistance;

        protected override void Awake()
        {
            base.Awake();
            _keepDistance = new KeepDistance(_minDistance, _maxDistance, 0f);
            if (!_animator) _animator = GetComponentInChildren<ModelAnimator>();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            _spitAt = -1f;
        }

        protected override void Tick()
        {
            if (State != Awareness.Combat || !Vision.CanSee)
            {
                _nextSpit = Mathf.Max(_nextSpit, Time.time + _aimTime);
                _spitAt = -1f;
                ClearAttackTelegraph();
                return;
            }

            if (_spitAt >= 0f)
            {
                if (Time.time < _spitAt)
                {
                    ShowAttackTelegraph(SpitOrigin, _spitAt - Time.time, SpitWindup);
                    return;
                }

                ClearAttackTelegraph();
                _spitAt = -1f;
                LaunchSpit();
                return;
            }

            if (Time.time < _nextSpit) return;
            _nextSpit = Time.time + _spitInterval;
            if (_animator) _animator.PlayAction();
            _spitAt = Time.time + SpitWindup;
            ShowAttackTelegraph(SpitOrigin, SpitWindup, SpitWindup);
        }

        private void LaunchSpit()
        {
            Vector3 origin = SpitOrigin;
            Vector3 target = Vision.TargetPoint;
            if (!TryLaunchVelocity(origin, target, _spit.Speed, _spit.Gravity, out Vector3 velocity))
                velocity = (target - origin).normalized * _spit.Speed;

            EnemyProjectile.Spawn(_spitPrefab, origin, velocity, _spit, gameObject, _leavePuddle ? SpawnPuddle : null);
        }

        private void SpawnPuddle(Vector3 point)
        {
            if (Physics.Raycast(point + Vector3.up * 0.3f, Vector3.down, out RaycastHit hit, 3f, _puddle.HitMask,
                    QueryTriggerInteraction.Ignore))
                point = hit.point;
            EnemyHazard.Spawn(point, _puddle, gameObject);
        }

        private static bool TryLaunchVelocity(Vector3 from, Vector3 to, float speed, float gravity, out Vector3 velocity)
        {
            Vector3 delta = to - from;
            Vector3 flat = new(delta.x, 0f, delta.z);
            float x = flat.magnitude;
            float y = delta.y;
            velocity = Vector3.zero;
            if (gravity <= 0f || x < 0.01f || speed <= 0f) return false;

            float v2 = speed * speed;
            float discriminant = v2 * v2 - gravity * (gravity * x * x + 2f * y * v2);
            if (discriminant < 0f) return false;

            float angle = Mathf.Atan((v2 - Mathf.Sqrt(discriminant)) / (gravity * x));
            velocity = (flat / x * Mathf.Cos(angle) + Vector3.up * Mathf.Sin(angle)) * speed;
            return true;
        }

        protected override void OnResetState()
        {
            _nextSpit = 0f;
            _spitAt = -1f;
            if (_animator) _animator.PlayIdle();
        }

        private static EnemyProjectileSettings Spit()
        {
            EnemyProjectileSettings settings = EnemyProjectileSettings.Default;
            settings.Speed = 14f;
            settings.Gravity = 20f;
            settings.Radius = 0.25f;
            settings.Type = DamageType.Fire;
            settings.Color = new Color(1f, 0.45f, 0.08f);
            return settings;
        }

        private static EnemyHazardSettings Puddle() => new()
        {
            Radius = 1.4f,
            GrowTime = 0.2f,
            Duration = 3f,
            Damage = 1f,
            TickInterval = 1f,
            Type = DamageType.Fire,
            Color = new Color(1f, 0.35f, 0.05f, 0.6f),
            Flat = true,
            HitMask = Physics.DefaultRaycastLayers,
        };
    }
}
