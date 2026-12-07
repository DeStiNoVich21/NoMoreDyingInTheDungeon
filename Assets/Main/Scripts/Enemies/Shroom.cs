using Game.Animations;
using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class Shroom : Enemy
    {
        #region Variables & Serialized Fields
        [Header("Шрум")]
        [SerializeField, Min(0f), Tooltip("На каком расстоянии от игрока останавливается.")] private float _chaseStop = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("Раз во сколько секунд выпускает споры.")] private float _sporeInterval = 3f;
        [SerializeField, Min(0f), Tooltip("Выпускает споры, только если игрок ближе этого.")] private float _triggerDistance = 5f;
        [SerializeField] private EnemyHazardSettings _spores = Spores();

        [Header("Анимация")]
        [SerializeField, Tooltip("Модель гриба: прыжок при выпуске спор, затем возврат в покой.")]
        private ModelAnimator _animator;

        private ChaseTarget _chase;
        private float _nextSpores;
        #endregion

        #region Unity Lifecycle
        protected override void Awake()
        {
            base.Awake();
            _chase = new ChaseTarget(_chaseStop);
            Debug.Assert(_animator != null, "Shroom requires its model animation reference.", this);
        }
        #endregion

        #region Public API
        #endregion

        #region Private Logic Methods
        protected override MovementStrategy CombatStrategy => _chase;

        protected override void Tick()
        {
            if (State != Awareness.Combat || !Vision.CanSee || Time.time < _nextSpores) return;
            if (Vector3.Distance(transform.position, Vision.TargetPoint) > _triggerDistance) return;

            if (_animator != null) _animator.PlayAction();
            EnemyHazard.Spawn(transform.position + Vector3.up * 0.6f, _spores, gameObject, parryable: true);
            _nextSpores = Time.time + _sporeInterval;
        }

        protected override void OnResetState()
        {
            _nextSpores = 0f;
            if (_animator != null) _animator.PlayIdle();
        }

        private static EnemyHazardSettings Spores() => new()
        {
            Radius = 3f,
            GrowTime = 0.5f,
            Duration = 0.7f,
            Damage = 1f,
            TickInterval = 0f,
            Type = DamageType.Generic,
            Color = new Color(0.62f, 0.9f, 0.32f, 0.35f),
            Flat = false,
            HitMask = Physics.DefaultRaycastLayers,
        };
        #endregion

        #region Event Handlers
        #endregion
    }
}
