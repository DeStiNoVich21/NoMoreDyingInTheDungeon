using Game.Animations;
using Game.Combat;
using Game.Core;
using Game.Gameplay.Rollback;
using Game.Spells;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Interactables
{
    [RequireComponent(typeof(HealthComponent))]
    public sealed class MimicChest : MonoBehaviour, IResettable
    {
        [Header("Пробуждение")]
        [SerializeField, Min(0f), Tooltip("Ближе этого к игроку — сундук просыпается и «оживает».")] private float _wakeRange = 14f;
        [SerializeField, Min(0f), Tooltip("Дальше этого — снова притворяется закрытым сундуком.")] private float _sleepRange = 18f;
        [SerializeField, Range(0f, 1f), Tooltip("Кадр покоя (доля клипа), на котором сундук замирает закрытым.")] private float _closedPose = 0f;
        [SerializeField, Min(0f), Tooltip("Ближе этого — щёлкает пастью (анимация атаки, без урона).")] private float _tauntRange = 4f;
        [SerializeField, Min(0.1f)] private float _tauntCooldown = 2.5f;
        [SerializeField, Tooltip("Пусто — ищется в детях.")] private ModelAnimator _animator;
        [SerializeField, Tooltip("Поворачивается к игроку только во время анимации прыжка. Выкл — следит за игроком постоянно.")]
        private bool _turnOnlyWhenActing = true;

        [Header("Взрыв")]
        [SerializeField, Min(0.1f), Tooltip("Радиус взрыва для эффектов и взаимодействий.")] private float _radius = 5f;
        [SerializeField, Min(0.1f), Tooltip("Радиус, в котором взрыв подбрасывает игрока.")] private float _launchRadius = 15f;
        [SerializeField, Min(0f)] private float _fullLaunchRadius = 9f;
        [SerializeField, Min(0.1f)] private float _minimumGroundLift = 6f;
        [SerializeField, Min(1f)] private float _launchSpeedLimit = 110f;
        [SerializeField, Min(0f), Tooltip("Вертикальный импульс взрыва после удара камнем в зоне полной силы, ед./с.")]
        private float _stoneSlamLift = 32f;
        [SerializeField, Min(0f), Tooltip("Сила подброса в центре, ед./с. Урона нет.")] private float _launch = 24f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля силы на краю радиуса.")] private float _edgeLaunch = 0.5f;
        [SerializeField, Range(0f, 1f), Tooltip("Насколько подброс направлен строго вверх: 0 — от центра взрыва, 1 — вертикально.")]
        private float _upBias = 0.7f;
        [SerializeField, Tooltip("Стихия взрыва для эффектов и звука.")] private DamageType _visualType = DamageType.Fire;
        [SerializeField] private UnityEvent _onExploded = new();

        private HealthComponent _health;
        private Renderer[] _renderers;
        private Collider[] _colliders;
        private Movement _player;
        private bool _awake;
        private bool _exploded;
        private float _nextTaunt;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            if (!_animator) _animator = GetComponentInChildren<ModelAnimator>();
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
        }

        private void OnEnable() => _health.Died += OnDied;

        private void OnDisable() => _health.Died -= OnDied;

        private void Start() => Sleep();

        private void Update()
        {
            if (_exploded) return;
            if (!_player) _player = FindAnyObjectByType<Movement>();
            if (!_player) return;

            float distance = Vector3.Distance(transform.position, _player.transform.position);
            if (!_awake && distance <= _wakeRange) Wake();
            else if (_awake && distance >= Mathf.Max(_sleepRange, _wakeRange)) Sleep();

            if (_awake && distance <= _tauntRange && Time.time >= _nextTaunt && _animator && !_animator.Acting)
            {
                _nextTaunt = Time.time + _tauntCooldown;
                _animator.PlayAction();
            }

            if (_awake && (!_turnOnlyWhenActing || _animator && _animator.Acting)) FacePlayer();
        }

        private void FacePlayer()
        {
            Vector3 look = _player.transform.position - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude < 0.01f) return;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), 180f * Time.deltaTime);
        }

        private void Wake()
        {
            _awake = true;
            if (_animator) _animator.Freeze(false);
        }

        private void Sleep()
        {
            _awake = false;
            if (_animator) _animator.Freeze(true, _closedPose);
        }

        private void OnDied(HitInfo hit)
        {
            if (_exploded) return;
            _exploded = true;
            Vector3 center = Center();
            ExplosionImpact.Apply(center, _radius, hit.Attacker, Physics.DefaultRaycastLayers);
            bool launched = LaunchPlayer(center, hit.IsStoneSlam);
            EventBus.Raise(new ExplosionEvent(center, _radius, _visualType, launched));
            _onExploded.Invoke();
            SetVisible(false);
        }

        private bool LaunchPlayer(Vector3 point, bool stoneSlam)
        {
            if (!_player) _player = FindAnyObjectByType<Movement>();
            if (!_player || _launch <= 0f) return false;

            var controller = _player.GetComponent<CharacterController>();
            Vector3 body = controller ? controller.bounds.center : _player.transform.position;
            Vector3 closest = controller ? controller.ClosestPoint(point) : body;
            float distance = Vector3.Distance(point, closest);
            if (distance > _launchRadius) return false;

            Vector3 away = body - point;
            away = away.sqrMagnitude > 0.0001f ? away.normalized : Vector3.up;
            Vector3 direction = Vector3.Slerp(away, Vector3.up, _upBias).normalized;
            float fullRadius = Mathf.Min(_fullLaunchRadius, _launchRadius);
            float falloff = Mathf.InverseLerp(fullRadius, _launchRadius, distance);
            float strength = Mathf.Lerp(1f, _edgeLaunch, falloff);
            Vector3 impulse = direction * (_launch * strength);
            if (stoneSlam) impulse.y = Mathf.Max(impulse.y, _stoneSlamLift * strength);
            return _player.AddExplosionImpulse(impulse, _minimumGroundLift, _launchSpeedLimit);
        }

        private Vector3 Center()
        {
            foreach (Renderer r in _renderers)
                if (r && r.enabled) return r.bounds.center;
            return transform.position + Vector3.up * 0.5f;
        }

        private void SetVisible(bool visible)
        {
            foreach (Renderer r in _renderers)
                if (r) r.enabled = visible;
            foreach (Collider c in _colliders)
                if (c) c.enabled = visible;
        }

        public void CaptureInitialState() { }

        public void ResetState()
        {
            _exploded = false;
            _nextTaunt = 0f;
            SetVisible(true);
            _health.SetHealth(_health.maxHealth);
            Sleep();
        }
    }
}
