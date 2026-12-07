using System;
using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    [Serializable]
    public struct EnemyProjectileSettings
    {
        [Min(0f)] public float Speed;
        [Min(0f)] public float Gravity;
        [Min(0.01f)] public float Radius;
        [Min(0f)] public float Damage;
        [Min(0.05f)] public float Lifetime;
        public DamageType Type;
        public Color Color;
        public LayerMask HitMask;

        public static EnemyProjectileSettings Default => new()
        {
            Speed = 16f,
            Gravity = 0f,
            Radius = 0.2f,
            Damage = 1f,
            Lifetime = 5f,
            Type = DamageType.Projectile,
            Color = new Color(0.9f, 0.9f, 0.8f),
            HitMask = Physics.DefaultRaycastLayers,
        };
    }

    public sealed class EnemyProjectile : MonoBehaviour
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly System.Collections.Generic.HashSet<EnemyProjectile> ActiveProjectiles = new();

        internal static System.Collections.Generic.IReadOnlyCollection<EnemyProjectile> CounterspellCandidates => ActiveProjectiles;

        private EnemyProjectileSettings _settings;
        private bool _reserved;
        private bool _reflected;
        internal bool CanBeCountered => isActiveAndEnabled && !_reserved && !_reflected && _settings.Damage > 0f && Time.time < _dieAt;
        private Vector3 _velocity;
        private GameObject _owner;
        private float _dieAt;
        private Action<Vector3> _onImpact;
        private Material _ownedMaterial;

        public static EnemyProjectile Spawn(EnemyProjectile prefab, Vector3 position, Vector3 velocity,
            EnemyProjectileSettings settings, GameObject owner, Action<Vector3> onImpact = null)
        {
            EnemyProjectile projectile;
            if (prefab)
            {
                projectile = Instantiate(prefab, position, Quaternion.LookRotation(velocity));
            }
            else
            {
                GameObject sphere = EnemyFx.CreateSphere("Enemy Projectile", null, position, settings.Radius * 2f, settings.Color);
                projectile = sphere.AddComponent<EnemyProjectile>();
                projectile._ownedMaterial = sphere.GetComponent<MeshRenderer>().sharedMaterial;
            }

            projectile._settings = settings;
            projectile._reserved = projectile._reflected = false;
            projectile._velocity = velocity;
            projectile._owner = owner;
            projectile._onImpact = onImpact;
            projectile._dieAt = Time.time + settings.Lifetime;
            return projectile;
        }

        private void OnEnable() => ActiveProjectiles.Add(this);
        private void OnDisable() => ActiveProjectiles.Remove(this);

        internal static bool IsThreatenedByProjectile(Vector3 point, float radius)
        {
            foreach (EnemyProjectile projectile in ActiveProjectiles)
                if (projectile && projectile.Threatens(point, radius)) return true;
            return false;
        }

        internal bool ReserveCounterspell()
        {
            if (!CanBeCountered) return false;
            _reserved = true;
            return true;
        }

        internal void ReleaseCounterspell() => _reserved = false;

        internal void ReflectCounterspell(GameObject owner, Vector3 direction, float minimumSpeed)
        {
            if (!_reserved || _reflected) return;
            _reserved = false;
            _reflected = true;
            _owner = owner;
            _velocity = direction * Mathf.Max(minimumSpeed, _velocity.magnitude);
            _settings.Gravity = 0f;
            _onImpact = null;
            _dieAt = Time.time + 3f;
            transform.rotation = Quaternion.LookRotation(direction);
        }

        private bool Threatens(Vector3 target, float radius)
        {
            if (_reserved || _reflected) return false;
            float time = Mathf.Min(1f, _dieAt - Time.time);
            if (time <= 0f || _settings.Damage <= 0f) return false;

            Vector3 start = transform.position;
            float reach = radius + _settings.Radius;
            for (int step = 1; step <= 4; step++)
            {
                float t = time * step / 4f;
                Vector3 end = transform.position + _velocity * t + Vector3.down * (0.5f * _settings.Gravity * t * t);
                Vector3 segment = end - start;
                float squared = segment.sqrMagnitude;
                float along = squared > 0.0001f ? Vector3.Dot(target - start, segment) / squared : 0f;
                if (along > 0f && (target - start - segment * Mathf.Clamp01(along)).sqrMagnitude <= reach * reach)
                    return true;
                start = end;
            }
            return false;
        }

        private void Update()
        {
            if (_reserved || Time.deltaTime <= 0f) return;
            if (Time.time >= _dieAt)
            {
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            _velocity += Vector3.down * (_settings.Gravity * dt);
            Vector3 step = _velocity * dt;
            float distance = step.magnitude;
            if (distance <= 0f) return;

            Vector3 direction = step / distance;
            if (TryHit(transform.position, direction, distance, out RaycastHit hit))
            {
                Impact(hit, direction);
                return;
            }

            transform.position += step;
            transform.rotation = Quaternion.LookRotation(direction);
        }

        private bool TryHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(origin, _settings.Radius, direction, Hits, distance,
                _settings.HitMask, QueryTriggerInteraction.Ignore);

            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (hit.distance >= best || Ignored(hit.collider)) continue;
                if (hit.distance <= 0f) hit.point = origin;
                best = hit.distance;
                nearest = hit;
            }

            return best < float.MaxValue;
        }

        private bool Ignored(Collider collider)
        {
            if (_owner && collider.transform.IsChildOf(_owner.transform)) return true;
            return Damage.TryGetHealth(collider, out HealthComponent health) && health.Team == (_reflected ? Team.Player : Team.Enemy);
        }

        private void Impact(RaycastHit hit, Vector3 direction)
        {
            Vector3 point = hit.point;
            if (Damage.TryGetHealth(hit.collider, out HealthComponent target))
            {
                if (!_reflected && target.TryGetComponent(out Game.Spells.Counterspell counter) &&
                    counter.TryCaptureIncoming(this, point, impact: true))
                    return;

                Team team = _reflected ? Team.Player : Team.Enemy;
                if (_reflected && target.Team == Team.Enemy)
                    target.TakeCounterspellHit(_owner, _settings.Type, point, direction);
                else
                    target.TakeHit(new HitInfo(_settings.Damage, _settings.Type, _owner, team).At(point, direction));
            }

            _onImpact?.Invoke(point + hit.normal * 0.05f);
            _dieAt = Time.time;
            Destroy(gameObject);
        }

        private void OnDestroy()
        {
            if (_ownedMaterial) Destroy(_ownedMaterial);
        }
    }
}
