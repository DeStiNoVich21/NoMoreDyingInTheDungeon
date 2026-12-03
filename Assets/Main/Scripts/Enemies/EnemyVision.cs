using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class EnemyVision : MonoBehaviour
    {
        private static readonly Collider[] Overlaps = new Collider[32];

        [SerializeField, Tooltip("Откуда смотрит. Пусто — центр объекта + Eye Height.")]
        private Transform _eye;
        [SerializeField, Min(0f)] private float _eyeHeight = 1.4f;
        [SerializeField, Min(0f), Tooltip("Дальность, с которой враг может впервые заметить игрока.")]
        private float _viewDistance = 15f;
        [SerializeField, Range(1f, 360f), Tooltip("Угол обзора, пока враг спокоен. 360 — видит во все стороны.")]
        private float _viewAngle = 360f;
        [SerializeField, Min(0f), Tooltip("Дальность, на которой встревоженный враг продолжает видеть игрока.")]
        private float _trackDistance = 20f;
        [SerializeField, Min(0.02f), Tooltip("Как часто проверять видимость, сек.")]
        private float _checkInterval = 0.1f;
        [SerializeField, Tooltip("Что закрывает обзор: стены, пол, колонны.")]
        private LayerMask _obstacles = Physics.DefaultRaycastLayers;
        [SerializeField, Tooltip("Где искать игрока.")]
        private LayerMask _targetMask = Physics.DefaultRaycastLayers;

        private Collider _targetCollider;
        private float _nextCheck;
        private float _lastSeenTime = float.NegativeInfinity;

        public HealthComponent Target { get; private set; }
        public bool CanSee { get; private set; }
        public bool Aware { get; private set; }
        public Vector3 LastSeenPosition { get; private set; }
        public float TimeSinceSeen => Time.time - _lastSeenTime;
        public Vector3 EyePosition => _eye ? _eye.position : transform.position + Vector3.up * _eyeHeight;

        public Vector3 TargetPoint
        {
            get
            {
                if (_targetCollider) return _targetCollider.bounds.center;
                return Target ? Target.transform.position + Vector3.up : LastSeenPosition;
            }
        }

        private void Update()
        {
            if (Time.time < _nextCheck) return;
            _nextCheck = Time.time + _checkInterval;
            Evaluate();
        }

        public void Alert(Vector3 point)
        {
            LastSeenPosition = point;
            _lastSeenTime = Time.time;
            Aware = true;
        }

        public void Forget()
        {
            Aware = false;
            CanSee = false;
            _lastSeenTime = float.NegativeInfinity;
        }

        public bool HasLineOfSight(Vector3 from, Vector3 to)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.01f) return true;
            if (!Physics.Raycast(from, delta / distance, out RaycastHit hit, distance, _obstacles, QueryTriggerInteraction.Ignore))
                return true;
            return Target && hit.collider.transform.IsChildOf(Target.transform);
        }

        private void Evaluate()
        {
            if (!Target || !Target.isActiveAndEnabled) FindTarget();
            CanSee = Target && Target.IsAlive && Check();
            if (!CanSee) return;

            LastSeenPosition = TargetPoint;
            _lastSeenTime = Time.time;
            Aware = true;
        }

        private bool Check()
        {
            Vector3 eye = EyePosition;
            Vector3 point = TargetPoint;
            Vector3 delta = point - eye;
            float range = Aware ? _trackDistance : _viewDistance;
            if (delta.sqrMagnitude > range * range) return false;

            if (!Aware && _viewAngle < 360f)
            {
                Vector3 flat = new(delta.x, 0f, delta.z);
                Vector3 forward = new(transform.forward.x, 0f, transform.forward.z);
                if (flat.sqrMagnitude > 0.0001f && Vector3.Angle(forward, flat) > _viewAngle * 0.5f) return false;
            }

            return HasLineOfSight(eye, point);
        }

        private void FindTarget()
        {
            Target = null;
            _targetCollider = null;
            float range = Mathf.Max(_viewDistance, _trackDistance);
            int count = Physics.OverlapSphereNonAlloc(transform.position, range, Overlaps, _targetMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                if (!Damage.TryGetHealth(Overlaps[i], out HealthComponent health) || health.Team != Team.Player) continue;
                Target = health;
                _targetCollider = health.GetComponent<Collider>();
                return;
            }
        }

        private void OnDrawGizmosSelected()
        {
            Vector3 eye = EyePosition;
            Gizmos.color = new Color(1f, 0.9f, 0.2f, 0.6f);
            Gizmos.DrawWireSphere(transform.position, _viewDistance);
            if (_viewAngle < 360f)
            {
                Vector3 left = Quaternion.Euler(0f, -_viewAngle * 0.5f, 0f) * transform.forward;
                Vector3 right = Quaternion.Euler(0f, _viewAngle * 0.5f, 0f) * transform.forward;
                Gizmos.DrawRay(eye, left * _viewDistance);
                Gizmos.DrawRay(eye, right * _viewDistance);
            }
            if (!Aware) return;
            Gizmos.color = Color.red;
            Gizmos.DrawLine(eye, LastSeenPosition);
        }
    }
}
