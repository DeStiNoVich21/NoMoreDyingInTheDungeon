using System;
using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Spells
{
    [Serializable]
    public struct ProjectileSettings
    {
        [Tooltip("Скорость, ед./с.")] public float Speed;
        [Tooltip("Гравитация снаряда, ед./с². 0 — летит прямо.")] public float Gravity;
        [Tooltip("Радиус снаряда для попадания.")] public float Radius;
        [Tooltip("Урон прямым попаданием.")] public float Damage;
        public DamageType Type;
        [Tooltip("Время жизни, сек.")] public float Lifetime;
        [Tooltip("Сколько раз отскакивает от стен (рикошет пуль).")] public int Bounces;

        [Header("Взрыв")]
        [Tooltip("0 — без взрыва.")] public float ExplosionRadius;
        public float ExplosionDamage;
        [Tooltip("Доля урона на краю взрыва.")] public float ExplosionEdge;
        [Tooltip("Толчок своего игрока взрывом (рокетджамп), ед./с. в центре.")] public float SelfKnockback;

        public LayerMask HitMask;

        public static ProjectileSettings Default => new()
        {
            Speed = 40f, Radius = 0.15f, Damage = 1f, Type = DamageType.Projectile, Lifetime = 3f,
            ExplosionEdge = 0.5f, HitMask = Physics.DefaultRaycastLayers,
        };
    }

    /// <summary>Взрыв снаряда — для VFX, звука, тряски камеры.</summary>
    public readonly struct ExplosionEvent
    {
        public readonly Vector3 Point;
        public readonly float Radius;
        public readonly DamageType Type;
        public ExplosionEvent(Vector3 point, float radius, DamageType type)
        {
            Point = point;
            Radius = radius;
            Type = type;
        }
    }

    /// <summary>
    /// Снаряд заговоров и заклинаний. Летит сам, попадание — sphere cast по пути за кадр (без своего коллайдера).
    /// Урон по HealthComponent, взрыв по площади, отскок от стен, толчок хозяина взрывом.
    /// </summary>
    public sealed class Projectile : MonoBehaviour
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];

        private ProjectileSettings _settings;
        private Vector3 _velocity;
        private GameObject _owner;
        private HealthComponent _ownerHealth;
        private Movement _ownerMovement;
        private float _dieAt;
        private int _bouncesLeft;
        private bool _launched;

        public event Action<Projectile, Vector3> Impact;

        public void Launch(ProjectileSettings settings, Vector3 direction, GameObject owner)
        {
            _settings = settings;
            _velocity = direction.normalized * settings.Speed;
            _owner = owner;
            _ownerHealth = owner ? owner.GetComponent<HealthComponent>() : null;
            _ownerMovement = owner ? owner.GetComponent<Movement>() : null;
            _bouncesLeft = settings.Bounces;
            _dieAt = Time.time + Mathf.Max(0.05f, settings.Lifetime);
            _launched = true;
            transform.rotation = Quaternion.LookRotation(_velocity);
        }

        private void Update()
        {
            if (!_launched) return;
            if (Time.time >= _dieAt)
            {
                Explode(transform.position);
                return;
            }

            float dt = Time.deltaTime;
            _velocity += Vector3.down * (_settings.Gravity * dt);
            Vector3 step = _velocity * dt;
            float distance = step.magnitude;
            if (distance <= 0f) return;

            if (TryHit(transform.position, step / distance, distance, out RaycastHit hit))
            {
                OnHit(hit);
                return;
            }

            transform.position += step;
            transform.rotation = Quaternion.LookRotation(_velocity);
        }

        private bool TryHit(Vector3 origin, Vector3 direction, float distance, out RaycastHit nearest)
        {
            int count = Physics.SphereCastNonAlloc(origin, Mathf.Max(0.01f, _settings.Radius), direction, Hits,
                distance, _settings.HitMask, QueryTriggerInteraction.Ignore);

            nearest = default;
            float best = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = Hits[i];
                if (IsOwner(hit.collider) || hit.distance >= best) continue;
                // distance 0 — уже внутри коллайдера на старте: точка = где стоим.
                if (hit.distance <= 0f) hit.point = origin;
                best = hit.distance;
                nearest = hit;
            }

            return best < float.MaxValue;
        }

        private bool IsOwner(Collider collider) => _owner && collider.transform.IsChildOf(_owner.transform);

        private void OnHit(RaycastHit hit)
        {
            transform.position = hit.point;
            bool damageable = Damage.TryGetHealth(hit.collider, out HealthComponent target);

            if (damageable && _settings.Damage > 0f)
            {
                var info = new HitInfo(_settings.Damage, _settings.Type, _owner, Team.Player)
                    .At(hit.point, _velocity.normalized);
                target.TakeHit(info);
            }

            // Рикошет от стены: только если не попали во что-то живое и не взрываемся.
            if (!damageable && _bouncesLeft > 0 && _settings.ExplosionRadius <= 0f)
            {
                _bouncesLeft--;
                _velocity = Vector3.Reflect(_velocity, hit.normal);
                transform.position = hit.point + hit.normal * (_settings.Radius + 0.01f);
                return;
            }

            Explode(hit.point);
        }

        private void Explode(Vector3 point)
        {
            _launched = false;
            Impact?.Invoke(this, point);

            float radius = _settings.ExplosionRadius;
            if (radius > 0f)
            {
                if (_settings.ExplosionDamage > 0f)
                {
                    var info = new HitInfo(_settings.ExplosionDamage, _settings.Type, _owner, Team.Player);
                    Damage.HitArea(point, radius, info, _settings.HitMask, _settings.ExplosionEdge, _ownerHealth);
                }

                PushOwner(point, radius);
                EventBus.Raise(new ExplosionEvent(point, radius, _settings.Type));
            }

            Destroy(gameObject);
        }

        /// <summary>Рокетджамп: толкаем хозяина от точки взрыва. Падение гасится, чтобы толчок вверх работал всегда.</summary>
        private void PushOwner(Vector3 point, float radius)
        {
            if (!_ownerMovement || _settings.SelfKnockback <= 0f) return;

            var controller = _ownerMovement.GetComponent<CharacterController>();
            Vector3 center = controller ? controller.bounds.center : _ownerMovement.transform.position;
            Vector3 closest = controller ? controller.ClosestPoint(point) : center;
            float distance = Vector3.Distance(point, closest);
            if (distance > radius) return;

            Vector3 direction = center - point;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.up;
            direction.Normalize();

            float force = _settings.SelfKnockback * Mathf.Lerp(1f, 0.4f, distance / radius);
            Vector3 velocity = _ownerMovement.Velocity;
            if (velocity.y < 0f) velocity.y = 0f;
            _ownerMovement.SetVelocity(velocity + direction * force);
        }
    }
}
