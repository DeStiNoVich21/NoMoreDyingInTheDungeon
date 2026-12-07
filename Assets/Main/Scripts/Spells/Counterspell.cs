using Game.Audio;
using Game.Combat;
using Game.Core;
using Game.Enemies;
using Game.Gameplay.Rollback;
using Game.Style;
using Unity.Cinemachine;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Spells
{
    [RequireComponent(typeof(SpellSystem), typeof(HealthComponent))]
    [DefaultExecutionOrder(1000)]
    public sealed class Counterspell : RollbackParticipant
    {
        [SerializeField, Min(0.01f)] private float _window = 0.16f;
        [SerializeField, Min(0.01f)] private float _missCooldown = 1.1f;
        [SerializeField, Min(0f)] private float _successCooldown = 0.2f;
        [SerializeField, Min(0.01f)] private float _hitStop = 0.25f;
        [SerializeField, Min(0.1f)] private float _reach = 2.4f;
        [SerializeField, Range(0f, 1f)] private float _aimDot = 0.45f;
        [SerializeField] private LayerMask _aimMask = Physics.DefaultRaycastLayers;
        [SerializeField, Min(1f)] private float _ownProjectileSpeed = 2f;
        [SerializeField, Min(1f)] private float _ownProjectileDamage = 1.5f;
        [SerializeField, Min(0f)] private float _playerBoost = 13f;
        [SerializeField, Min(0f), Tooltip("Толчок игрока вперёд при парировании своего взрывного фаербола.")]
        private float _fireballPlayerBoost = 55f;
        [SerializeField, Min(1f)] private float _reflectedSpeed = 50f;

        [Header("Эффекты")]
        [SerializeField] private EventSound _successSound;
        [SerializeField] private Camera _armCamera;
        [SerializeField] private GameObject _circlePrefab;
        [SerializeField] private Color _circleColor = new(0.14f, 0.53f, 1f);
        [SerializeField, Min(0.01f)] private float _circleSize = 0.25f;

        private readonly RaycastHit[] _aimHits = new RaycastHit[24];
        private InputAction _input;
        private SpellSystem _spells;
        private HealthComponent _health;
        private StyleMeter _style;
        private CinemachineBrain _brain;
        private bool _previousClockMode;
        private EnemyProjectile _enemyShot;
        private Projectile _ownShot;
        private Enemy _attacker;
        private GameObject _circleInstance;
        private MagicCircle _circle;
        private MeshRenderer _circleRenderer;
        private float _nextAttempt;
        private float _windowEnd = -1f;
        private float _freezeUntil;
        private bool _frozen;

        private bool WindowOpen => isActiveAndEnabled && !_frozen && !TimeManager.IsFrozen &&
            _health.IsAlive && !_spells.Movement.Frozen && Time.timeScale > 0f && Time.time < _windowEnd;

        public event System.Action<Vector3, Vector3> Parried;

        public float FlashOpacity => _frozen
            ? Mathf.Pow(Mathf.Clamp01((_freezeUntil - Time.unscaledTime) / _hitStop), 2f)
            : 0f;

        private void Awake()
        {
            _spells = GetComponent<SpellSystem>();
            _health = GetComponent<HealthComponent>();
            _style = GetComponent<StyleMeter>();
            _input = new InputAction("Counterspell", InputActionType.Button, "<Keyboard>/e");
        }

        private void OnEnable()
        {
            _input.performed += OnPressed;
            _input.Enable();
            _health.Died += OnDied;
        }

        private void OnDisable()
        {
            _input.performed -= OnPressed;
            _input.Disable();
            _health.Died -= OnDied;
            Cancel();
        }

        private void OnDestroy()
        {
            _input?.Dispose();
            if (_circleInstance) Destroy(_circleInstance);
        }

        private void OnDied(HitInfo _) => Cancel();
        public override void OnRespawn(DeathContext context) => ResetCounterspell();
        public override void OnRunRestart() => ResetCounterspell();

        private void ResetCounterspell()
        {
            Cancel();
            _nextAttempt = 0f;
        }

        private void OnPressed(InputAction.CallbackContext _)
        {
            if (!_health.IsAlive || _spells.Movement.Frozen || !_spells.Aim ||
                Cursor.lockState != CursorLockMode.Locked || Time.timeScale <= 0f || TimeManager.IsFrozen ||
                Time.time < _nextAttempt)
                return;

            _nextAttempt = Time.time + _missCooldown;
            _windowEnd = Time.time + _window;
            ShowCircle();
            FindProjectile();
        }

        private void LateUpdate()
        {
            if (_frozen)
            {
                if (_spells.Movement.Frozen || !_health.IsAlive) Cancel();
                else if (Time.unscaledTime >= _freezeUntil) Resolve();
                return;
            }

            if (WindowOpen) FindProjectile();
            else HideCircle();
        }

        private void FindProjectile()
        {
            EnemyProjectile incoming = null;
            float closest = float.PositiveInfinity;
            foreach (EnemyProjectile projectile in EnemyProjectile.CounterspellCandidates)
            {
                if (!projectile || !projectile.CanBeCountered) continue;
                float distance = TargetDistance(projectile.transform.position);
                if (distance >= closest) continue;
                closest = distance;
                incoming = projectile;
            }

            if (incoming && TryCaptureIncoming(incoming, incoming.transform.position)) return;

            Projectile own = null;
            closest = float.PositiveInfinity;
            foreach (Projectile projectile in Projectile.CounterspellCandidates)
            {
                if (!projectile || !projectile.CanCounterBoost(gameObject)) continue;
                float distance = TargetDistance(projectile.transform.position);
                if (distance >= closest) continue;
                closest = distance;
                own = projectile;
            }

            if (!own || !own.ReserveCounterBoost(gameObject)) return;
            _ownShot = own;
            Succeed(StyleAction.CounterBoost);
        }

        internal bool TryCaptureIncoming(EnemyProjectile projectile, Vector3 point, bool impact = false)
        {
            if (!WindowOpen || !projectile || !projectile.CanBeCountered) return false;
            if (impact ? !Faces(point, -0.2f) : float.IsPositiveInfinity(TargetDistance(point))) return false;
            if (!projectile.ReserveCounterspell()) return false;
            _enemyShot = projectile;
            Succeed(StyleAction.CounterSpell);
            return true;
        }

        internal bool TryParryAttack(GameObject attacker, Vector3 origin)
        {
            if (!WindowOpen || !attacker || !attacker.TryGetComponent(out Enemy enemy) ||
                enemy.IsDead || !Faces(origin, _aimDot))
                return false;

            _attacker = enemy;
            Succeed(StyleAction.ArcaneParry);
            return true;
        }

        private float TargetDistance(Vector3 point)
        {
            Vector3 delta = point - _spells.Aim.position;
            float distance = delta.magnitude;
            if (distance > _reach || !Faces(point, _aimDot)) return float.PositiveInfinity;
            if (distance > 0.02f && TryAimHit(_spells.Aim.position, delta / distance, distance - 0.02f, out _))
                return float.PositiveInfinity;
            return distance;
        }

        private bool Faces(Vector3 point, float minDot)
        {
            Vector3 delta = point - _spells.Aim.position;
            return delta.sqrMagnitude < 0.01f || Vector3.Dot(delta.normalized, _spells.Aim.forward) >= minDot;
        }

        private bool TryAimHit(Vector3 origin, Vector3 direction, float range, out RaycastHit closest)
        {
            int count = Physics.RaycastNonAlloc(origin, direction, _aimHits, range, _aimMask, QueryTriggerInteraction.Ignore);
            closest = default;
            float distance = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = _aimHits[i];
                if (hit.distance >= distance || hit.collider.transform.IsChildOf(transform) ||
                    hit.collider.GetComponentInParent<Projectile>() || hit.collider.GetComponentInParent<EnemyProjectile>())
                    continue;
                closest = hit;
                distance = hit.distance;
            }
            return distance < float.PositiveInfinity;
        }

        private void Succeed(StyleAction action)
        {
            _windowEnd = -1f;
            _nextAttempt = Time.time + _successCooldown;
            _freezeUntil = Time.unscaledTime + _hitStop;
            _frozen = true;
            _brain = _spells.Aim.GetComponent<CinemachineBrain>();
            if (_brain)
            {
                _previousClockMode = _brain.IgnoreTimeScale;
                _brain.IgnoreTimeScale = true;
            }
            TimeManager.Freeze();

            Vector3 point = _enemyShot ? _enemyShot.transform.position :
                _ownShot ? _ownShot.transform.position : _spells.MuzzlePosition;
            Parried?.Invoke(point, _spells.Aim.forward);
            if (_successSound) AudioManager.Instance.Play(_successSound);
            if (_style) _style.ScoreCounterspell(action);
        }

        private void Resolve()
        {
            try
            {
                Transform aim = _spells.Aim;
                Vector3 point = TryAimHit(aim.position, aim.forward, 160f, out RaycastHit hit)
                    ? hit.point
                    : aim.position + aim.forward * 160f;

                if (_enemyShot)
                    _enemyShot.ReflectCounterspell(gameObject, DirectionTo(point, _enemyShot.transform.position), _reflectedSpeed);

                if (_ownShot && _ownShot.BoostCounterspell(DirectionTo(point, _ownShot.transform.position),
                        _ownProjectileSpeed, _ownProjectileDamage))
                {
                    float boost = _ownShot.IsFireball ? _fireballPlayerBoost : _playerBoost;
                    Vector3 launch = _spells.Movement.Velocity + aim.forward * boost;
                    _spells.Movement.SetVelocityOverspeed(launch);
                }

                if (_attacker && !_attacker.IsDead)
                    _attacker.Health.TakeCounterspellHit(gameObject, DamageType.Generic,
                        _attacker.transform.position, _attacker.transform.position - aim.position);

            }
            finally
            {
                Cancel();
            }
        }

        private Vector3 DirectionTo(Vector3 point, Vector3 from)
        {
            Vector3 direction = point - from;
            return direction.sqrMagnitude > 0.001f && Vector3.Dot(direction, _spells.Aim.forward) > 0f
                ? direction.normalized : _spells.Aim.forward;
        }

        private void Cancel()
        {
            _windowEnd = -1f;
            if (_enemyShot) _enemyShot.ReleaseCounterspell();
            if (_ownShot) _ownShot.ReleaseCounterBoost();
            _enemyShot = null;
            _ownShot = null;
            _attacker = null;
            EndFreeze();
            HideCircle();
        }

        private void EndFreeze()
        {
            if (!_frozen) return;
            _frozen = false;
            if (_brain) _brain.IgnoreTimeScale = _previousClockMode;
            _brain = null;
            TimeManager.Unfreeze();
        }

        private void ShowCircle()
        {
            if (!_circleInstance && _armCamera && _circlePrefab)
            {
                _circleInstance = Instantiate(_circlePrefab, _armCamera.transform);
                _circleInstance.transform.localPosition = Vector3.forward * (_armCamera.nearClipPlane + 0.45f);
                _circleInstance.transform.localRotation = Quaternion.identity;
                _circleInstance.transform.localScale = Vector3.one * _circleSize;
                _circle = _circleInstance.GetComponentInChildren<MagicCircle>();
                if (_circle) _circleRenderer = _circle.GetComponent<MeshRenderer>();
                if (_circleRenderer)
                {
                    int hands = LayerMask.NameToLayer("Hands");
                    if (hands >= 0) _circleRenderer.gameObject.layer = hands;
                    _circle.UseUnscaledTime = true;
                    _circle.PlaybackSpeed = 4f;
                    _circle.SetTint(_circleColor);
                }
            }

            if (!_circleRenderer) return;
            _circle.Restart();
            _circleRenderer.enabled = true;
        }

        private void HideCircle()
        {
            if (!_circleRenderer || !_circleRenderer.enabled) return;
            _circleRenderer.enabled = false;
            _circle.Pause();
        }
    }
}
