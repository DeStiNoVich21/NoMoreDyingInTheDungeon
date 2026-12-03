using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class Shroom : Enemy
    {
        [Header("Шрум")]
        [SerializeField, Min(0f), Tooltip("На каком расстоянии от игрока останавливается.")] private float _chaseStop = 1.5f;
        [SerializeField, Min(0.1f), Tooltip("Раз во сколько секунд выпускает споры.")] private float _sporeInterval = 3f;
        [SerializeField, Min(0f), Tooltip("Выпускает споры, только если игрок ближе этого.")] private float _triggerDistance = 5f;
        [SerializeField] private EnemyHazardSettings _spores = Spores();

        private ChaseTarget _chase;
        private float _nextSpores;

        protected override MovementStrategy CombatStrategy => _chase;

        protected override void Awake()
        {
            base.Awake();
            _chase = new ChaseTarget(_chaseStop);
        }

        protected override void Tick()
        {
            if (State != Awareness.Combat || !Vision.CanSee || Time.time < _nextSpores) return;
            if (Vector3.Distance(transform.position, Vision.TargetPoint) > _triggerDistance) return;

            EnemyHazard.Spawn(transform.position + Vector3.up * 0.6f, _spores, gameObject);
            _nextSpores = Time.time + _sporeInterval;
        }

        protected override void OnResetState() => _nextSpores = 0f;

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
    }
}
