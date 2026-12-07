using System;
using Game.Combat;
using Game.Gameplay.Rollback;
using UnityEngine;

namespace Game.Enemies
{
    public enum Awareness { Idle, Combat, Search, Return }

    [RequireComponent(typeof(HealthComponent), typeof(EnemyMotor), typeof(EnemyVision))]
    public abstract class Enemy : MonoBehaviour, IResettable
    {
        private const float TelegraphSeconds = 0.3f;
        private static readonly System.Collections.Generic.HashSet<Enemy> ActiveEnemies = new();

        [Header("Поведение")]
        [SerializeField, Min(0f), Tooltip("Сколько ждать на месте, где последний раз видел игрока.")]
        private float _searchTime = 3f;
        [SerializeField, Min(0.1f), Tooltip("На каком расстоянии от точки поиска считать, что дошёл.")]
        private float _searchReach = 1f;
        [SerializeField, Min(0f), Tooltip("Если за столько секунд не дошёл до точки поиска — сдаётся.")]
        private float _searchGiveUp = 8f;
        [SerializeField, Tooltip("Потеряв игрока, возвращаться на место спавна.")]
        private bool _returnHome = true;

        [Header("Щит")]
        [SerializeField, Tooltip("Визуал щита. Пусто — создаётся прозрачная сфера.")]
        private GameObject _shieldVisual;
        [SerializeField, Min(0.1f)] private float _shieldRadius = 1.3f;

        private readonly StandStill _idle = new();
        private ChaseTarget _search;
        private MoveToPoint _return;
        private float _searchStarted;
        private float _arrivedAt = -1f;
        private int _shields;
        private bool _dead;
        private EnemyAttackTelegraph _attackTelegraph;

        private Vector3 _homePosition;
        private Quaternion _homeRotation;
        private bool _initiallyActive;

        public HealthComponent Health { get; private set; }
        public EnemyMotor Motor { get; private set; }
        public EnemyVision Vision { get; private set; }
        public Awareness State { get; private set; }
        public MovementStrategy Strategy { get; private set; }
        public Vector3 HomePosition => _homePosition;
        public bool Shielded => _shields > 0;
        public bool IsDead => _dead || !Health.IsAlive;

        public event Action<Awareness> StateChanged;

        protected HealthComponent Target => Vision.Target;
        protected abstract MovementStrategy CombatStrategy { get; }
        protected virtual MovementStrategy IdleStrategy => _idle;
        protected virtual MovementStrategy SearchStrategy => _search;
        protected virtual MovementStrategy ReturnStrategy => _return;

        protected virtual void Awake()
        {
            Health = GetComponent<HealthComponent>();
            Motor = GetComponent<EnemyMotor>();
            Vision = GetComponent<EnemyVision>();
            _search = new ChaseTarget(_searchReach * 0.5f);
            _return = new MoveToPoint(0.4f);
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _return.Point = _homePosition;
            Strategy = _idle;
        }

        internal static bool HasLivingEnemyNear(Vector3 position, float radius)
        {
            float radiusSquared = radius * radius;
            foreach (Enemy enemy in ActiveEnemies)
                if (enemy && !enemy.IsDead && (enemy.transform.position - position).sqrMagnitude <= radiusSquared)
                    return true;
            return false;
        }

        protected virtual void OnEnable()
        {
            ActiveEnemies.Add(this);
            Health.Hit += OnHit;
            Health.Died += OnDied;
        }

        protected virtual void OnDisable()
        {
            ActiveEnemies.Remove(this);
            ClearAttackTelegraph();
            Health.Hit -= OnHit;
            Health.Died -= OnDied;
        }

        private void Update()
        {
            if (_dead)
            {
                gameObject.SetActive(false);
                return;
            }

            if (Time.deltaTime <= 0f) return;

            UpdateAwareness();
            Strategy = SelectStrategy();
            Motor.Move(Strategy != null ? Strategy.GetDirection(this) : Vector3.zero, SpeedScale);
            if (State == Awareness.Combat && Vision.CanSee) Motor.LookAt(Vision.TargetPoint);
            Tick();
        }

        protected virtual float SpeedScale => 1f;

        protected virtual MovementStrategy SelectStrategy() => State switch
        {
            Awareness.Combat => CombatStrategy,
            Awareness.Search => SearchStrategy,
            Awareness.Return => ReturnStrategy,
            _ => IdleStrategy,
        };

        protected abstract void Tick();

        protected void ShowAttackTelegraph(Vector3 origin, float remaining, float windup = TelegraphSeconds)
        {
            float duration = Mathf.Min(windup, TelegraphSeconds);
            if (remaining <= 0f || remaining > duration)
            {
                ClearAttackTelegraph();
                return;
            }

            _attackTelegraph ??= new EnemyAttackTelegraph();
            _attackTelegraph.Show(transform, origin, 1f - remaining / duration);
        }

        protected void ClearAttackTelegraph() => _attackTelegraph?.Clear();

        protected virtual void OnDeath() { }

        protected virtual void OnResetState() { }

        private void UpdateAwareness()
        {
            if (Vision.CanSee)
            {
                SetState(Awareness.Combat);
                return;
            }

            switch (State)
            {
                case Awareness.Idle:
                    if (Vision.Aware) SetState(Awareness.Search);
                    break;
                case Awareness.Combat:
                    SetState(Awareness.Search);
                    break;
                case Awareness.Search:
                    UpdateSearch();
                    break;
                case Awareness.Return:
                    if (Vision.Aware) SetState(Awareness.Search);
                    else if (FlatDistance(transform.position, _homePosition) <= 0.6f) SetState(Awareness.Idle);
                    break;
            }
        }

        private void UpdateSearch()
        {
            bool reached = Vector3.Distance(transform.position, Vision.LastSeenPosition) <= _searchReach + 0.5f ||
                           FlatDistance(transform.position, Vision.LastSeenPosition) <= _searchReach;
            if (reached && _arrivedAt < 0f) _arrivedAt = Time.time;

            bool waited = _arrivedAt >= 0f && Time.time - _arrivedAt >= _searchTime;
            bool gaveUp = Time.time - _searchStarted >= _searchGiveUp + _searchTime;
            if (!waited && !gaveUp) return;

            Vision.Forget();
            SetState(_returnHome ? Awareness.Return : Awareness.Idle);
        }

        private void SetState(Awareness state)
        {
            if (State == state) return;
            State = state;
            if (state == Awareness.Search)
            {
                _searchStarted = Time.time;
                _arrivedAt = -1f;
            }

            StateChanged?.Invoke(state);
        }

        private void OnHit(HitInfo hit)
        {
            Vector3 from = hit.Attacker ? hit.Attacker.transform.position : hit.GetPosition();
            if (hit.Attacker || from != Vector3.zero) Vision.Alert(from);
        }

        private void OnDied(HitInfo hit)
        {
            if (_dead) return;
            _dead = true;
            ClearAttackTelegraph();
            Motor.Stop();
            OnDeath();
        }

        public void AddShield()
        {
            _shields++;
            RefreshShield();
        }

        public void RemoveShield()
        {
            _shields = Mathf.Max(0, _shields - 1);
            RefreshShield();
        }

        private void RefreshShield()
        {
            Health.Invulnerable = _shields > 0;
            if (_shields > 0 && !_shieldVisual)
                _shieldVisual = EnemyFx.CreateSphere("Shield", transform, Vector3.up * 0.9f, _shieldRadius * 2f,
                    new Color(0.4f, 0.85f, 1f, 0.28f));
            if (_shieldVisual) _shieldVisual.SetActive(_shields > 0);
        }

        protected static float FlatDistance(Vector3 a, Vector3 b)
        {
            a.y = 0f;
            b.y = 0f;
            return Vector3.Distance(a, b);
        }

        public int ResetOrder => 0;

        public void CaptureInitialState()
        {
            _homePosition = transform.position;
            _homeRotation = transform.rotation;
            _initiallyActive = gameObject.activeSelf;
            if (_return != null) _return.Point = _homePosition;
        }

        public void ResetState()
        {
            _dead = false;
            _shields = 0;
            RefreshShield();
            Motor.Teleport(_homePosition, _homeRotation);
            Health.SetHealth(Health.maxHealth);
            Vision.Forget();
            State = Awareness.Idle;
            Strategy = _idle;
            ClearAttackTelegraph();
            OnResetState();
            gameObject.SetActive(_initiallyActive);
        }
    }
}
