using System.Collections.Generic;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class Crystalite : Enemy
    {
        private static readonly Collider[] Overlaps = new Collider[64];

        [Header("Кристалит")]
        [SerializeField, Min(1)] private int _maxShields = 3;
        [SerializeField, Min(0f), Tooltip("Радиус, в котором ищет союзников для щита.")] private float _shieldRange = 10f;
        [SerializeField, Min(0.1f)] private float _rescanInterval = 1f;
        [SerializeField, Min(0f)] private float _hoverHeight = 2.5f;
        [SerializeField, Min(0f), Tooltip("Держится от игрока не ближе этого.")] private float _fleeDistance = 6f;
        [SerializeField, Min(0f), Tooltip("На каком расстоянии от центра союзников зависает.")] private float _guardDistance = 2f;
        [SerializeField] private LayerMask _ground = Physics.DefaultRaycastLayers;
        [SerializeField] private LayerMask _allyMask = Physics.DefaultRaycastLayers;

        private readonly List<Enemy> _shielded = new();
        private readonly List<LineRenderer> _links = new();
        private Hover _guard;
        private float _nextScan;

        public IReadOnlyList<Enemy> Shielded => _shielded;

        protected override MovementStrategy CombatStrategy => _guard;
        protected override MovementStrategy SelectStrategy() => _guard;

        protected override void Awake()
        {
            base.Awake();
            _guard = new Hover(new GuardAllies(this), _hoverHeight, _ground);
            for (int i = 0; i < _maxShields; i++)
            {
                LineRenderer link = EnemyFx.CreateLine("Shield Link " + i, transform, new Color(0.4f, 0.85f, 1f, 0.6f), 0.04f);
                link.enabled = false;
                _links.Add(link);
            }
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            ReleaseAll();
        }

        protected override void Tick()
        {
            if (Time.time >= _nextScan)
            {
                _nextScan = Time.time + _rescanInterval;
                Rescan();
            }

            DrawLinks();
        }

        private void Rescan()
        {
            for (int i = _shielded.Count - 1; i >= 0; i--)
            {
                Enemy ally = _shielded[i];
                if (ally && ally.isActiveAndEnabled && !ally.IsDead &&
                    Vector3.Distance(transform.position, ally.transform.position) <= _shieldRange * 1.25f)
                    continue;

                if (ally) ally.RemoveShield();
                _shielded.RemoveAt(i);
            }

            if (_shielded.Count >= _maxShields) return;

            int count = Physics.OverlapSphereNonAlloc(transform.position, _shieldRange, Overlaps, _allyMask, QueryTriggerInteraction.Ignore);
            var candidates = new List<Enemy>();
            for (int i = 0; i < count; i++)
            {
                Enemy ally = Overlaps[i].GetComponentInParent<Enemy>();
                if (!ally || ally is Crystalite || ally.IsDead || _shielded.Contains(ally) || candidates.Contains(ally)) continue;
                candidates.Add(ally);
            }

            Vector3 origin = transform.position;
            candidates.Sort((a, b) => (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));
            foreach (Enemy ally in candidates)
            {
                if (_shielded.Count >= _maxShields) break;
                ally.AddShield();
                _shielded.Add(ally);
            }
        }

        private void DrawLinks()
        {
            for (int i = 0; i < _links.Count; i++)
            {
                bool active = i < _shielded.Count && _shielded[i];
                _links[i].enabled = active;
                if (!active) continue;
                _links[i].SetPosition(0, transform.position);
                _links[i].SetPosition(1, _shielded[i].transform.position + Vector3.up * 0.9f);
            }
        }

        private void ReleaseAll()
        {
            foreach (Enemy ally in _shielded)
                if (ally) ally.RemoveShield();
            _shielded.Clear();
            foreach (LineRenderer link in _links)
                if (link) link.enabled = false;
        }

        protected override void OnDeath() => ReleaseAll();

        protected override void OnResetState()
        {
            ReleaseAll();
            _nextScan = 0f;
        }

        private sealed class GuardAllies : MovementStrategy
        {
            private readonly Crystalite _owner;

            public GuardAllies(Crystalite owner) => _owner = owner;

            public override Vector3 GetDirection(Enemy enemy)
            {
                Vector3 position = enemy.transform.position;
                Vector3 center = enemy.HomePosition;
                if (_owner._shielded.Count > 0)
                {
                    center = Vector3.zero;
                    int alive = 0;
                    foreach (Enemy ally in _owner._shielded)
                    {
                        if (!ally) continue;
                        center += ally.transform.position;
                        alive++;
                    }

                    center = alive > 0 ? center / alive : enemy.HomePosition;
                }

                Vector3 direction = Toward(enemy, center, _owner._guardDistance);
                if (enemy.Vision.Aware)
                {
                    Vector3 away = position - enemy.Vision.LastSeenPosition;
                    away.y = 0f;
                    float distance = away.magnitude;
                    if (distance < _owner._fleeDistance && distance > 0.001f)
                        direction += away / distance * (1f - distance / _owner._fleeDistance) * 2f;
                }

                direction.y = 0f;
                return Vector3.ClampMagnitude(direction, 1f);
            }
        }
    }
}
