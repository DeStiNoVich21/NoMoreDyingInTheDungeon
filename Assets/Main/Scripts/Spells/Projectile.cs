using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using UnityEngine;
using Random = UnityEngine.Random;

namespace Game.Spells
{
    [Serializable]
    public struct ProjectileSettings
    {
        [Tooltip("Скорость, ед./с.")] public float Speed;
        [Tooltip("Гравитация снаряда, ед./с². 0 — летит прямо, больше — дугой.")] public float Gravity;
        [Tooltip("Радиус снаряда для попадания.")] public float Radius;
        [Tooltip("Урон прямым попаданием.")] public float Damage;
        public DamageType Type;
        [Tooltip("Время жизни, сек.")] public float Lifetime;
        [Tooltip("Сколько раз отскакивает от стен (рикошет).")] public int Bounces;

        [Header("Отбрасывание")]
        [Tooltip("Толчок цели при прямом попадании, ед./с. по направлению полёта.")] public float Knockback;
        [Tooltip("Доп. подброс цели вверх при толчке, ед./с.")] public float KnockbackLift;

        [Header("Взрыв")]
        [Tooltip("0 — без взрыва.")] public float ExplosionRadius;
        public float ExplosionDamage;
        [Tooltip("Доля урона на краю взрыва.")] public float ExplosionEdge;
        [Tooltip("Толчок целей от центра взрыва, ед./с.")] public float ExplosionKnockback;
        [Tooltip("Толчок своего игрока взрывом (рокетджамп), ед./с. в центре.")] public float SelfKnockback;
        [Tooltip("Взрывается при падении на пол (нормаль вверх), а от стен — рикошетит, пока есть отскоки.")]
        public bool ExplodeOnFloor;

        [Header("Цепь (молния)")]
        [Tooltip("Сколько раз перекидывается на следующую цель после попадания. 0 — без цепи.")] public int ChainCount;
        [Tooltip("Радиус поиска следующей цели.")] public float ChainRange;
        [Tooltip("Множитель урона на каждом перескоке.")] public float ChainDamageMultiplier;

        [Header("Монетка (камень)")]
        [Tooltip("Этот снаряд — «монетка»: другие снаряды (Redirectable), задев его, летят в ближайшего врага. Сам не исчезает.")]
        public bool Deflector;
        [Tooltip("Этот снаряд можно перенаправить, попав им в «монетку».")]
        public bool Redirectable;
        [Tooltip("Монетка: насколько легче в неё попасть (прибавка к радиусу), м.")] public float DeflectHitRadius;
        [Tooltip("Монетка: радиус поиска врага.")] public float DeflectRange;
        [Tooltip("Монетка: множитель урона перенаправленного снаряда.")] public float DeflectDamageMultiplier;
        [Tooltip("Монетка: множитель скорости перенаправленного снаряда.")] public float DeflectSpeedMultiplier;

        public LayerMask HitMask;

        public static ProjectileSettings Default => new()
        {
            Speed = 40f, Radius = 0.15f, Damage = 1f, Type = DamageType.Projectile, Lifetime = 3f,
            ExplosionEdge = 0.5f, ChainRange = 10f, ChainDamageMultiplier = 0.7f, HitMask = Physics.DefaultRaycastLayers,
        };
    }

    /// <summary>Взрыв снаряда — для VFX, звука, тряски камеры.</summary>
    public readonly struct ExplosionEvent
    {
        public readonly Vector3 Point;
        public readonly float Radius;
        public readonly DamageType Type;
        /// <summary>Взрыв подбросил своего игрока (рокетджамп).</summary>
        public readonly bool OwnerLaunched;
        public ExplosionEvent(Vector3 point, float radius, DamageType type, bool ownerLaunched = false)
        {
            Point = point;
            Radius = radius;
            Type = type;
            OwnerLaunched = ownerLaunched;
        }
    }

    /// <summary>Снаряд отразился от своего камня-«монетки» — для VFX, звука и очков стиля.</summary>
    public readonly struct DeflectEvent
    {
        public readonly Vector3 Point;
        public readonly Vector3 Target;
        public readonly bool HasTarget;
        /// <summary>Какой это по счёту снаряд, отражённый от этого камня (1, 2, 3…).</summary>
        public readonly int CountOnDeflector;
        public readonly DamageType Type;
        public readonly GameObject Owner;

        public DeflectEvent(Vector3 point, Vector3 target, bool hasTarget, int countOnDeflector, DamageType type, GameObject owner)
        {
            Point = point;
            Target = target;
            HasTarget = hasTarget;
            CountOnDeflector = countOnDeflector;
            Type = type;
            Owner = owner;
        }
    }

    public readonly struct TrickshotHitEvent
    {
        public readonly Vector3 Point;
        public readonly int CountOnDeflector;
        public readonly DamageType Type;
        public readonly GameObject Owner;

        public TrickshotHitEvent(Vector3 point, int countOnDeflector, DamageType type, GameObject owner)
        {
            Point = point;
            CountOnDeflector = countOnDeflector;
            Type = type;
            Owner = owner;
        }
    }

    public enum ProjectileImpactKind { Bounce, Wall, Target, Expired }

    public readonly struct ProjectileImpactEvent
    {
        public readonly Vector3 Point;
        public readonly Vector3 Normal;
        public readonly Vector3 Direction;
        public readonly DamageType Type;
        public readonly ProjectileImpactKind Kind;
        public readonly float Speed;

        public ProjectileImpactEvent(Vector3 point, Vector3 normal, Vector3 direction, DamageType type, ProjectileImpactKind kind, float speed)
        {
            Point = point;
            Normal = normal;
            Direction = direction;
            Type = type;
            Kind = kind;
            Speed = speed;
        }
    }

    /// <summary>Перескок цепной молнии — для VFX дуги From → To.</summary>
    public readonly struct ChainJumpEvent
    {
        public readonly Vector3 From;
        public readonly Vector3 To;
        public readonly int JumpIndex;
        public readonly bool HasTarget;
        public ChainJumpEvent(Vector3 from, Vector3 to, int jumpIndex, bool hasTarget)
        {
            From = from;
            To = to;
            JumpIndex = jumpIndex;
            HasTarget = hasTarget;
        }
    }

    /// <summary>
    /// Снаряд заговоров и заклинаний. Летит сам, попадание — sphere cast по пути за кадр (без своего коллайдера).
    /// Умеет: урон, отбрасывание, рикошет от стен, взрыв (в т.ч. только при падении на пол), цепь по врагам.
    /// </summary>
    public sealed class Projectile : MonoBehaviour
    {
        private static readonly RaycastHit[] Hits = new RaycastHit[16];
        private static readonly Collider[] Overlaps = new Collider[64];
        private const float FloorNormal = 0.6f;

        private ProjectileSettings _settings;
        private Vector3 _velocity;
        private GameObject _owner;
        private HealthComponent _ownerHealth;
        private Movement _ownerMovement;
        private float _dieAt;
        private int _bouncesLeft;
        private bool _launched;

        // Цепь
        private int _chainsLeft;
        private int _chainIndex;
        private float _damage;
        private Collider _homingTarget;
        private float _assistRange;
        private float _assistAngle;
        private readonly HashSet<Component> _struck = new();

        // Монетка
        private static readonly List<Projectile> Deflectors = new();
        private static readonly HashSet<Projectile> ActiveProjectiles = new();
        internal static IReadOnlyCollection<Projectile> CounterspellCandidates => ActiveProjectiles;
        private bool _counterReserved;
        private bool _counterBoosted;
        private readonly HashSet<Projectile> _usedDeflectors = new();
        private int _deflectCount;
        private int _coinStack;

        public event Action<Projectile, Vector3> Impact;

        public Vector3 Velocity => _velocity;
        internal bool IsFireball => _settings.Type == DamageType.Fire && _settings.ExplosionRadius > 0f;

        public void Launch(ProjectileSettings settings, Vector3 direction, GameObject owner)
        {
            _settings = settings;
            _velocity = direction.normalized * settings.Speed;
            _owner = owner;
            _ownerHealth = owner ? owner.GetComponent<HealthComponent>() : null;
            _ownerMovement = owner ? owner.GetComponent<Movement>() : null;
            BounceAssist assist = owner ? owner.GetComponentInChildren<BounceAssist>() : null;
            _assistRange = assist ? assist.Range : 0f;
            _assistAngle = assist ? assist.MaxAngle : 0f;
            _bouncesLeft = settings.Bounces;
            _chainsLeft = settings.ChainCount;
            _chainIndex = 0;
            _damage = settings.Damage;
            _homingTarget = null;
            _struck.Clear();
            _usedDeflectors.Clear();
            _deflectCount = 0;
            _coinStack = 0;
            _dieAt = Time.time + Mathf.Max(0.05f, settings.Lifetime);
            _launched = true;
            _counterReserved = _counterBoosted = false;
            ActiveProjectiles.Add(this);
            if (settings.Deflector && !Deflectors.Contains(this)) Deflectors.Add(this);
            Face();
        }

        private void OnEnable()
        {
            if (!_launched) return;
            ActiveProjectiles.Add(this);
            if (_settings.Deflector && !Deflectors.Contains(this)) Deflectors.Add(this);
        }

        private void OnDisable()
        {
            Deflectors.Remove(this);
            ActiveProjectiles.Remove(this);
            _counterReserved = false;
        }

        internal bool CanCounterBoost(GameObject owner) => _owner == owner && _launched && IsFireball && isActiveAndEnabled &&
            !_counterReserved && !_counterBoosted && _velocity.sqrMagnitude > 1f && Time.time < _dieAt;

        internal bool ReserveCounterBoost(GameObject owner)
        {
            if (!CanCounterBoost(owner)) return false;
            _counterReserved = true;
            return true;
        }

        internal void ReleaseCounterBoost() => _counterReserved = false;

        internal bool BoostCounterspell(Vector3 direction, float speedMultiplier, float damageMultiplier)
        {
            if (!_counterReserved || !_launched || !isActiveAndEnabled || _counterBoosted) return false;
            _counterReserved = false;
            _counterBoosted = true;
            _velocity = direction * Mathf.Max(_velocity.magnitude, _settings.Speed) * speedMultiplier;
            _homingTarget = null;
            _damage *= damageMultiplier;
            _settings.ExplosionDamage *= damageMultiplier;
            _dieAt = Mathf.Max(_dieAt, Time.time + 0.8f);
            Face();
            return true;
        }

        private void Update()
        {
            if (!_launched || _counterReserved || Time.deltaTime <= 0f) return;
            if (Time.time >= _dieAt)
            {
                EventBus.Raise(new ProjectileImpactEvent(transform.position, Vector3.up, _velocity.normalized, _settings.Type,
                    ProjectileImpactKind.Expired, _velocity.magnitude));
                Explode(transform.position);
                return;
            }

            float dt = Time.deltaTime;
            Home();
            _velocity += Vector3.down * (_settings.Gravity * dt);
            Vector3 step = _velocity * dt;
            float distance = step.magnitude;
            if (distance <= 0f) return;

            bool hitSomething = TryHit(transform.position, step / distance, distance, out RaycastHit hit);

            // Монетка раньше стены/врага на этом шаге — отражаемся от неё.
            if (_settings.Redirectable && TryHitDeflector(transform.position, step / distance, hitSomething ? hit.distance : distance,
                    out Projectile deflector, out float along))
            {
                Deflect(deflector, transform.position + step / distance * along);
                return;
            }

            if (hitSomething)
            {
                OnHit(hit);
                return;
            }

            transform.position += step;
            Face();
        }

        private void Face()
        {
            if (_velocity.sqrMagnitude > 0.0001f) transform.rotation = Quaternion.LookRotation(_velocity);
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
                if (hit.distance >= best || IsOwner(hit.collider) || AlreadyStruck(hit.collider)) continue;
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
            Vector3 direction = _velocity.normalized;
            Vector3 normal = hit.normal.sqrMagnitude > 0.0001f ? hit.normal : -direction;
            if (damageable)
                EventBus.Raise(new ProjectileImpactEvent(hit.point, normal, direction, _settings.Type, ProjectileImpactKind.Target, _velocity.magnitude));

            if (damageable && _damage > 0f)
            {
                var info = new HitInfo(_damage, _settings.Type, _owner, Team.Player).At(hit.point, direction);
                if (target.TakeHit(info) && target.Team == Team.Enemy) RaiseTrickshot(hit.point);
            }

            if (_settings.Knockback > 0f || _settings.KnockbackLift > 0f)
                Knockback.Apply(hit.collider, direction * _settings.Knockback + Vector3.up * _settings.KnockbackLift);

            // Цепь: попали во врага или проводник — перекидываемся дальше.
            if (_settings.ChainCount > 0 && TryGetChainTarget(hit.collider, out Component struck))
            {
                _struck.Add(struck);
                if (struck is LightningConductor conductor) conductor.Strike();

                if (_chainsLeft <= 0)
                {
                    Explode(hit.point);
                    return;
                }

                _chainsLeft--;
                _chainIndex++;
                _damage *= _settings.ChainDamageMultiplier;
                JumpToNext(hit.point);
                return;
            }

            bool floor = hit.normal.y >= FloorNormal;
            bool explodeHere = damageable || (_settings.ExplodeOnFloor ? floor : _settings.ExplosionRadius > 0f);
            if (!explodeHere && _bouncesLeft > 0)
            {
                _bouncesLeft--;
                EventBus.Raise(new ProjectileImpactEvent(hit.point, normal, direction, _settings.Type, ProjectileImpactKind.Bounce, _velocity.magnitude));
                _velocity = Vector3.Reflect(_velocity, hit.normal);
                transform.position = hit.point + hit.normal * (_settings.Radius + 0.01f);
                _homingTarget = null;
                AssistBounce();
                Face();
                return;
            }

            if (!damageable)
                EventBus.Raise(new ProjectileImpactEvent(hit.point, normal, direction, _settings.Type, ProjectileImpactKind.Wall, _velocity.magnitude));
            Explode(hit.point);
        }

        private void AssistBounce()
        {
            if (_assistRange <= 0f) return;
            Vector3 from = transform.position;
            Collider target = FindEnemy(from, _assistRange);
            if (!target) return;

            Vector3 toTarget = target.bounds.center - from;
            if (toTarget.sqrMagnitude < 0.0001f || Vector3.Angle(_velocity, toTarget) > _assistAngle) return;

            float speed = Mathf.Max(_velocity.magnitude, 1f);
            _homingTarget = target;
            _velocity = toTarget.normalized * speed;
            _dieAt = Mathf.Max(_dieAt, Time.time + toTarget.magnitude / speed + 0.3f);
        }

        // ── Цепь ────────────────────────────────────────────────────────────────

        /// <summary>Враг (живой, команда Enemy) или проводник молнии, к которому принадлежит коллайдер.</summary>
        private static bool TryGetChainTarget(Collider collider, out Component target)
        {
            var conductor = collider.GetComponentInParent<LightningConductor>();
            if (conductor && conductor.isActiveAndEnabled)
            {
                target = conductor;
                return true;
            }

            if (Damage.TryGetHealth(collider, out HealthComponent health) && health.Team == Team.Enemy)
            {
                target = health;
                return true;
            }

            target = null;
            return false;
        }

        private bool AlreadyStruck(Collider collider)
        {
            if (_struck.Count == 0) return false;
            return TryGetChainTarget(collider, out Component target) && _struck.Contains(target);
        }

        /// <summary>Летим к ближайшей видимой цели в радиусе; нет цели — в случайную сторону, пока не кончится время жизни.</summary>
        private void JumpToNext(Vector3 from)
        {
            Collider next = FindNextTarget(from);
            Vector3 direction;
            if (next)
            {
                _homingTarget = next;
                direction = next.bounds.center - from;
            }
            else
            {
                _homingTarget = null;
                direction = Random.onUnitSphere;
                direction.y *= 0.35f; // в основном вбок, а не в пол/небо
            }

            if (direction.sqrMagnitude < 0.0001f) direction = transform.forward;
            _velocity = direction.normalized * _settings.Speed;
            Face();
            EventBus.Raise(new ChainJumpEvent(from, next ? next.bounds.center : from + _velocity.normalized * 3f, _chainIndex, next));
        }

        private Collider FindNextTarget(Vector3 from)
        {
            float range = Mathf.Max(0.5f, _settings.ChainRange);
            int count = Physics.OverlapSphereNonAlloc(from, range, Overlaps, _settings.HitMask, QueryTriggerInteraction.Ignore);

            Collider best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider candidate = Overlaps[i];
                if (IsOwner(candidate) || !TryGetChainTarget(candidate, out Component target) || _struck.Contains(target))
                    continue;
                if (target is HealthComponent health && !health.IsAlive)
                    continue;
                if (target is LightningConductor conductor && !conductor.AttractsChain)
                    continue;

                Vector3 center = candidate.bounds.center;
                float distance = Vector3.Distance(from, center);
                if (distance >= bestDistance || !Visible(from, center, target)) continue;

                best = candidate;
                bestDistance = distance;
            }

            return best;
        }

        /// <summary>Между точкой и целью нет стен (только сама цель или уже поражённые).</summary>
        private bool Visible(Vector3 from, Vector3 to, Component target)
        {
            Vector3 delta = to - from;
            float distance = delta.magnitude;
            if (distance < 0.01f) return true;

            int count = Physics.RaycastNonAlloc(from, delta / distance, Hits, distance, _settings.HitMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                Collider collider = Hits[i].collider;
                if (IsOwner(collider)) continue;
                if (TryGetChainTarget(collider, out Component other) && (other == target || _struck.Contains(other))) continue;
                return false;
            }

            return true;
        }

        /// <summary>Доворот к цели цепи каждый кадр, чтобы не промахнуться по движущемуся врагу.</summary>
        private void Home()
        {
            if (!_homingTarget) return;
            if (!_homingTarget.gameObject.activeInHierarchy ||
                (_homingTarget.GetComponentInParent<HealthComponent>() is { IsAlive: false }))
            {
                _homingTarget = null;
                return;
            }

            Vector3 toTarget = _homingTarget.bounds.center - transform.position;
            if (toTarget.sqrMagnitude > 0.0001f)
                _velocity = toTarget.normalized * _velocity.magnitude;
        }

        // ── Монетка ─────────────────────────────────────────────────────────────

        /// <summary>Ближайшая своя «монетка» на отрезке пути (ещё не использованная этим снарядом).</summary>
        private bool TryHitDeflector(Vector3 origin, Vector3 direction, float maxDistance, out Projectile nearest, out float along)
        {
            nearest = null;
            along = float.MaxValue;
            for (int i = Deflectors.Count - 1; i >= 0; i--)
            {
                Projectile deflector = Deflectors[i];
                if (!deflector || !deflector._launched)
                {
                    Deflectors.RemoveAt(i);
                    continue;
                }

                if (deflector == this || deflector._owner != _owner || _usedDeflectors.Contains(deflector)) continue;

                Vector3 center = deflector.transform.position;
                float t = Mathf.Clamp(Vector3.Dot(center - origin, direction), 0f, maxDistance);
                float reach = deflector._settings.Radius + _settings.Radius + deflector._settings.DeflectHitRadius;
                if ((origin + direction * t - center).sqrMagnitude > reach * reach || t >= along) continue;

                nearest = deflector;
                along = t;
            }

            return nearest;
        }

        /// <summary>Отскок от монетки: летим в ближайшего видимого врага, сильнее и быстрее. Монетка остаётся.</summary>
        private void Deflect(Projectile deflector, Vector3 point)
        {
            _usedDeflectors.Add(deflector);
            int count = ++deflector._deflectCount;
            _coinStack = count;
            Vector3 from = deflector.transform.position;
            transform.position = from;

            ProjectileSettings coin = deflector._settings;
            float damageMultiplier = coin.DeflectDamageMultiplier > 0f ? coin.DeflectDamageMultiplier : 2f;
            float speedMultiplier = coin.DeflectSpeedMultiplier > 0f ? coin.DeflectSpeedMultiplier : 1.3f;
            float range = coin.DeflectRange > 0f ? coin.DeflectRange : 30f;

            _damage *= damageMultiplier;
            float speed = _velocity.magnitude * speedMultiplier;
            _dieAt = Mathf.Max(_dieAt, Time.time + 1.5f); // хватит долететь
            _bouncesLeft = Mathf.Max(_bouncesLeft, 1);

            Collider target = FindEnemy(from, range);
            Vector3 direction;
            if (target)
            {
                _homingTarget = target;
                direction = target.bounds.center - from;
            }
            else
            {
                // Врага нет — отскакиваем вверх-вбок, как от настоящей монетки.
                _homingTarget = null;
                direction = Vector3.Reflect(_velocity, Random.onUnitSphere);
                direction.y = Mathf.Abs(direction.y);
            }

            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.up;
            _velocity = direction.normalized * speed;
            Face();
            EventBus.Raise(new DeflectEvent(from, target ? target.bounds.center : from + _velocity.normalized * 3f,
                target, count, _settings.Type, _owner));
        }

        private void RaiseTrickshot(Vector3 point)
        {
            if (_coinStack <= 0) return;
            EventBus.Raise(new TrickshotHitEvent(point, _coinStack, _settings.Type, _owner));
            _coinStack = 0;
        }

        /// <summary>Ближайший живой видимый враг (команда Enemy) в радиусе.</summary>
        private Collider FindEnemy(Vector3 from, float range)
        {
            int count = Physics.OverlapSphereNonAlloc(from, range, Overlaps, _settings.HitMask, QueryTriggerInteraction.Ignore);
            Collider best = null;
            float bestDistance = float.MaxValue;
            for (int i = 0; i < count; i++)
            {
                Collider candidate = Overlaps[i];
                if (IsOwner(candidate) || !Damage.TryGetHealth(candidate, out HealthComponent health) ||
                    health.Team != Team.Enemy || !health.IsAlive || _struck.Contains(health))
                    continue;

                Vector3 center = candidate.bounds.center;
                float distance = Vector3.Distance(from, center);
                if (distance >= bestDistance || !Visible(from, center, health)) continue;

                best = candidate;
                bestDistance = distance;
            }

            return best;
        }

        // ── Взрыв ───────────────────────────────────────────────────────────────

        private void Explode(Vector3 point)
        {
            _launched = false;
            ActiveProjectiles.Remove(this);
            Deflectors.Remove(this);
            Impact?.Invoke(this, point);

            float radius = _settings.ExplosionRadius;
            if (radius > 0f)
            {
                Game.Interactables.ExplosionImpact.Apply(point, radius, _owner, _settings.HitMask);
                if (_settings.ExplosionDamage > 0f)
                {
                    var info = new HitInfo(_settings.ExplosionDamage, _settings.Type, _owner, Team.Player);
                    if (Damage.HitArea(point, radius, info, _settings.HitMask, _settings.ExplosionEdge, _ownerHealth) > 0)
                        RaiseTrickshot(point);
                }

                if (_settings.ExplosionKnockback > 0f) PushTargets(point, radius);
                bool launched = PushOwner(point, radius);
                EventBus.Raise(new ExplosionEvent(point, radius, _settings.Type, launched));
            }

            Destroy(gameObject);
        }

        private void PushTargets(Vector3 point, float radius)
        {
            int count = Physics.OverlapSphereNonAlloc(point, radius, Overlaps, _settings.HitMask, QueryTriggerInteraction.Ignore);
            var pushed = new HashSet<HealthComponent>();
            for (int i = 0; i < count; i++)
            {
                Collider collider = Overlaps[i];
                if (IsOwner(collider) || !Damage.TryGetHealth(collider, out HealthComponent health) || !pushed.Add(health))
                    continue;

                Vector3 away = collider.bounds.center - point;
                float t = Mathf.Clamp01(away.magnitude / radius);
                away.y = Mathf.Max(away.y, 0f);
                if (away.sqrMagnitude < 0.0001f) away = Vector3.up;
                Vector3 push = away.normalized * (_settings.ExplosionKnockback * Mathf.Lerp(1f, 0.4f, t)) +
                               Vector3.up * _settings.KnockbackLift;
                Knockback.Apply(collider, push);
            }
        }

        /// <summary>Рокетджамп: толкаем хозяина от точки взрыва. Падение гасится, чтобы толчок вверх работал всегда.</summary>
        private bool PushOwner(Vector3 point, float radius)
        {
            if (!_ownerMovement || _settings.SelfKnockback <= 0f) return false;

            var controller = _ownerMovement.GetComponent<CharacterController>();
            Vector3 center = controller ? controller.bounds.center : _ownerMovement.transform.position;
            Vector3 closest = controller ? controller.ClosestPoint(point) : center;
            float distance = Vector3.Distance(point, closest);
            if (distance > radius) return false;

            Vector3 direction = center - point;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector3.up;
            direction.Normalize();

            float force = _settings.SelfKnockback * Mathf.Lerp(1f, 0.4f, distance / radius);
            Vector3 velocity = _ownerMovement.Velocity;
            if (velocity.y < 0f) velocity.y = 0f;
            _ownerMovement.SetVelocity(velocity + direction * force);
            return true;
        }
    }
}
