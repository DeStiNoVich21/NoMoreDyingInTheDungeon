using Game.Combat;
using Game.Core;
using Game.Gameplay;
using Game.Interactables;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>Удар камнем о землю — для VFX, тряски камеры и очков стиля (убийства быстрым падением).</summary>
    public readonly struct StoneImpactEvent
    {
        public readonly Vector3 Point;
        public readonly float Radius;
        public readonly float FallHeight;
        public readonly int TargetsHit;
        public StoneImpactEvent(Vector3 point, float radius, float fallHeight, int targetsHit)
        {
            Point = point;
            Radius = radius;
            FallHeight = fallHeight;
            TargetsHit = targetsHit;
        }
    }

    /// <summary>
    /// Камень. Заговор — тяжёлые камешки по дуге. Заклинание (только в воздухе): игрок каменеет,
    /// почти теряет инерцию и резко падает вниз. Удар о землю бьёт по площади, игрок отскакивает вверх и расколдовывается.
    /// </summary>
    public sealed class StoneSpell : BasicSpell
    {
        public enum Phase { None, Hang, Fall }

        [Header("Падение камнем")]
        [SerializeField, Min(0f), Tooltip("Зависание перед падением, сек. Та самая короткая инерция.")]
        private float _hangTime = 0.06f;
        [SerializeField, Range(0f, 1f)] private float _keepHorizontal = 0.6f;
        [SerializeField, Min(1f)] private float _fallSpeed = 55f;
        [SerializeField, Min(0f)] private float _fallAcceleration = 50f;
        [SerializeField, Min(1f)] private float _maxFallSpeed = 110f;
        [SerializeField, Range(0f, 1f)] private float _horizontalToFallSpeed = 0.5f;
        [SerializeField, Min(0.1f), Tooltip("Страховка: дольше этого не падаем.")]
        private float _maxFallTime = 3f;
        [SerializeField, Tooltip("Неуязвим, пока камень.")]
        private bool _invulnerable = true;

        [Header("Удар")]
        [SerializeField, Min(0f)] private float _impactRadius = 3.5f;
        [SerializeField, Min(0f)] private float _impactDamage = 2f;
        [SerializeField, Range(0f, 1f), Tooltip("Доля урона на краю.")] private float _impactEdge = 0.5f;
        [SerializeField] private LayerMask _impactMask = Physics.DefaultRaycastLayers;

        [Header("Отскок")]
        [SerializeField, Min(0f), Tooltip("Отскок вверх после короткого падения, ед./с.")]
        private float _minBounce = 9f;
        [SerializeField, Min(0f), Tooltip("Отскок вверх после падения с высоты _bounceFullHeight.")]
        private float _maxBounce = 17f;
        [SerializeField, Min(0.1f), Tooltip("С какой высоты отскок максимальный, м.")]
        private float _bounceFullHeight = 12f;
        [SerializeField, Tooltip("Если кнопка заклинания зажата в момент удара о землю — не отскакиваем, остаёмся внизу. Одно нажатие — обычный отскок.")]
        private bool _holdToStay = true;

        [Header("Монетка (заговор)")]
        [SerializeField, Tooltip("Камень заговора — «монетка»: огонь и молния, попав в него, летят в ближайшего врага.")]
        private bool _cantripIsCoin = true;
        [SerializeField, Min(0f), Tooltip("Насколько легче попасть в камень, м (прибавка к радиусу).")]
        private float _coinHitRadius = 0.35f;
        [SerializeField, Min(1f), Tooltip("Радиус поиска врага от камня.")]
        private float _coinRange = 30f;
        [SerializeField, Min(1f), Tooltip("Множитель урона отражённого снаряда.")]
        private float _coinDamageMultiplier = 2f;
        [SerializeField, Min(0.1f), Tooltip("Множитель скорости отражённого снаряда.")]
        private float _coinSpeedMultiplier = 1.3f;

        [Header("Заряд рикошета")]
        [SerializeField, Min(1f), Tooltip("Во сколько раз сильнее следующий рикошет от стены. 1 — без заряда.")]
        private float _ricochetBoost = 1.4f;
        [SerializeField, Min(0f), Tooltip("Сколько секунд после удара о землю заряд живёт: отскочил и врезался в стену — рикошет сильнее.")]
        private float _ricochetBoostTime = 0.6f;

        [Header("Маркер приземления")]
        [SerializeField] private GameObject _landingCirclePrefab;
        [SerializeField, ColorUsage(true, true)] private Color _landingColor = new(1.65f, 0.95f, 0.45f);
        [SerializeField, ColorUsage(true, true)] private Color _landingTargetColor = new(0.35f, 1.85f, 1.25f);
        [SerializeField, Min(0f)] private float _landingMarkerHeight = 1.4f;

        private readonly RaycastHit[] _landingHits = new RaycastHit[16];
        private readonly Collider[] _landingTargets = new Collider[48];
        private GameObject _landingMarker;
        private MagicCircle _landingCircle;
        private Material _landingStemMaterial;
        private LineRenderer _landingStem;

        private Phase _phase;
        private float _timer;
        private Vector3 _horizontal;
        private float _startY;
        private float _diveSpeed;
        private bool _wasInvulnerable;
        private CharacterController _controller;

        public Phase Current => _phase;
        public bool IsStone => _phase != Phase.None;

        private void Start() => _controller = System ? System.Movement.GetComponent<CharacterController>() : null;

        protected override bool CanCastSpell() => !IsStone && !_controller.isGrounded;

        protected override void CastCantrip()
        {
            ProjectileSettings settings = _cantripSettings;
            if (_cantripIsCoin)
            {
                settings.Deflector = true;
                settings.DeflectHitRadius = _coinHitRadius;
                settings.DeflectRange = _coinRange;
                settings.DeflectDamageMultiplier = _coinDamageMultiplier;
                settings.DeflectSpeedMultiplier = _coinSpeedMultiplier;
            }

            Fire(_cantripProjectile, settings);
        }

        protected override void CastSpell()
        {
            Vector3 velocity = System.Movement.Velocity;
            _horizontal = new Vector3(velocity.x, 0f, velocity.z) * _keepHorizontal;
            _startY = System.Movement.transform.position.y;
            _diveSpeed = GetEntryDiveSpeed(velocity);
            System.Movement.ExplosionImpulseApplied += OnExplosionImpulse;
            _timer = 0f;
            _phase = _hangTime > 0f ? Phase.Hang : Phase.Fall;

            if (_invulnerable && System.Health)
            {
                _wasInvulnerable = System.Health.Invulnerable;
                System.Health.Invulnerable = true;
            }

            System.Movement.SetVelocityOverspeed(_horizontal + (_phase == Phase.Fall ? Vector3.down * _diveSpeed : Vector3.zero));
        }

        private void LateUpdate()
        {
            UpdateLandingMarker();
            if (!IsStone || Time.deltaTime <= 0f) return;

            Movement movement = System.Movement;
            if (movement.Frozen)
            {
                Interrupt();
                return;
            }

            // Камень за стены не цепляется.
            movement.LockWallRun(0.1f);
            _timer += Time.deltaTime;

            if (_phase == Phase.Hang)
            {
                if (_timer < _hangTime) return;
                _phase = Phase.Fall;
                movement.SetVelocityOverspeed(_horizontal + Vector3.down * _diveSpeed);
                _timer = 0f;
                return;
            }

            // Приземлились этим кадром (Movement уже сдвинул контроллер в своём Update).
            if (_controller.isGrounded && _timer > 0f)
            {
                Impact();
                return;
            }

            if (_timer >= _maxFallTime)
            {
                Interrupt();
                return;
            }

            _diveSpeed = Mathf.MoveTowards(_diveSpeed, _maxFallSpeed, _fallAcceleration * Time.deltaTime);
            movement.SetVelocityOverspeed(_horizontal + Vector3.down * _diveSpeed);
        }

        private void Impact()
        {
            Movement movement = System.Movement;
            Vector3 feet = new(_controller.bounds.center.x, _controller.bounds.min.y, _controller.bounds.center.z);
            float fallHeight = Mathf.Max(0f, _startY - movement.transform.position.y);

            EndStone();
            bool stayedOnGround = false;

            if (Game.Gameplay.Trampoline.TryFindUnder(_controller, out Game.Gameplay.Trampoline trampoline))
            {
                Vector3 velocity = movement.Velocity;
                Vector3 horizontal = new Vector3(velocity.x, 0f, velocity.z) * trampoline.StoneHorizontalMultiplier;
                movement.SetVelocityOverspeed(horizontal + Vector3.up * trampoline.StoneBounceSpeed);
                trampoline.StoneBounce(feet);
                if (System.Ricochet) System.Ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime);
            }
            else if (_holdToStay && System.SpellHeld)
            {
                Vector3 velocity = movement.Velocity;
                velocity.y = 0f;
                movement.SetVelocityOverspeed(velocity);
                stayedOnGround = true;
            }
            else
            {
                float bounce = Mathf.Lerp(_minBounce, _maxBounce, fallHeight / _bounceFullHeight);
                Vector3 velocity = movement.Velocity;
                velocity.y = bounce;
                movement.SetVelocityOverspeed(velocity);
                if (System.Ricochet) System.Ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime);
            }
            // Damage can detonate mimics synchronously. Apply the landing velocity before their impulses.
            int hits = 0;
            if (_impactDamage > 0f && _impactRadius > 0f)
            {
                var info = new HitInfo(_impactDamage, DamageType.Stone, System.Owner, Team.Player)
                {
                    IsStoneSlam = true
                };
                hits = Damage.HitArea(feet, _impactRadius, info, _impactMask, _impactEdge, System.Health);
            }

            if (stayedOnGround && movement.Velocity.y > 0f && System.Ricochet)
                System.Ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime);

            EventBus.Raise(new StoneImpactEvent(feet, _impactRadius, fallHeight, hits));
        }

        public override void Interrupt()
        {
            if (IsStone) EndStone();
        }

        private void OnDisable()
        {
            Interrupt();
            if (_landingMarker) _landingMarker.SetActive(false);
        }

        private void OnDestroy()
        {
            if (_landingMarker) Destroy(_landingMarker);
            if (_landingStemMaterial) Destroy(_landingStemMaterial);
        }

        private float GetEntryDiveSpeed(Vector3 velocity)
        {
            float entrySpeed = _fallSpeed + new Vector2(velocity.x, velocity.z).magnitude * _horizontalToFallSpeed;
            return Mathf.Min(_maxFallSpeed, Mathf.Max(entrySpeed, -velocity.y));
        }

        private void UpdateLandingMarker()
        {
            bool visible = _landingCirclePrefab && _controller && IsActive && Unlocked &&
                !System.Movement.Frozen && !_controller.isGrounded && _impactRadius > 0f;
            if (!visible || !TryPredictLanding(out Vector3 point, out Vector3 normal))
            {
                if (_landingMarker) _landingMarker.SetActive(false);
                return;
            }

            if (!_landingMarker) CreateLandingMarker();
            if (!_landingCircle) return;

            Quaternion rotation = Quaternion.FromToRotation(Vector3.up, normal) * Quaternion.Euler(90f, 0f, 0f);
            _landingMarker.transform.SetPositionAndRotation(point + normal * 0.035f, rotation);
            _landingMarker.transform.localScale = Vector3.one * _impactRadius;
            _landingMarker.SetActive(true);

            Color color = HasLandingTarget(point) ? _landingTargetColor : _landingColor;
            bool ready = IsStone || (SpellCooldownLeft <= 0f && System.Mana.Slots >= ManaCost);
            _landingCircle.SetTint(ready ? color : color * 0.4f);

            if (!_landingStem) return;
            _landingStem.enabled = _landingMarkerHeight > 0f;
            _landingStem.SetPosition(0, point + normal * 0.04f);
            _landingStem.SetPosition(1, point + Vector3.up * _landingMarkerHeight);
            _landingStem.startColor = color;
            _landingStem.endColor = new Color(color.r, color.g, color.b, 0f);
        }

        private bool TryPredictLanding(out Vector3 point, out Vector3 normal)
        {
            Bounds bounds = _controller.bounds;
            float radius = Mathf.Max(0.05f, Mathf.Min(bounds.extents.x, bounds.extents.z) - _controller.skinWidth);
            Vector3 center = new(bounds.center.x, bounds.min.y + radius + 0.03f, bounds.center.z);
            Vector3 velocity = System.Movement.Velocity;
            Vector3 horizontal = IsStone ? _horizontal : new Vector3(velocity.x, 0f, velocity.z) * _keepHorizontal;
            float hang = _phase == Phase.Hang ? Mathf.Max(0f, _hangTime - _timer) : IsStone ? 0f : _hangTime;
            center += horizontal * hang;

            float speed = IsStone ? _diveSpeed : GetEntryDiveSpeed(velocity);
            float remaining = _phase == Phase.Fall ? _maxFallTime - _timer : _maxFallTime;
            float groundDot = Mathf.Max(0.01f, Mathf.Cos(_controller.slopeLimit * Mathf.Deg2Rad));
            const float stepTime = 0.12f;
            while (remaining > 0f)
            {
                float dt = Mathf.Min(remaining, stepTime);
                float nextSpeed = Mathf.MoveTowards(speed, _maxFallSpeed, _fallAcceleration * dt);
                Vector3 step = (horizontal + Vector3.down * ((speed + nextSpeed) * 0.5f)) * dt;
                float distance = step.magnitude;
                Vector3 direction = step / distance;
                int count = Physics.SphereCastNonAlloc(center, radius, direction, _landingHits, distance,
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                RaycastHit nearest = default;
                float nearestDistance = float.PositiveInfinity;
                for (int i = 0; i < count; i++)
                {
                    RaycastHit hit = _landingHits[i];
                    if (hit.distance >= nearestDistance || hit.collider.transform.IsChildOf(_controller.transform) ||
                        Physics.GetIgnoreLayerCollision(_controller.gameObject.layer, hit.collider.gameObject.layer))
                        continue;
                    nearest = hit;
                    nearestDistance = hit.distance;
                }

                if (nearest.collider)
                {
                    center += direction * Mathf.Max(0f, nearestDistance - 0.01f);
                    if (nearest.normal.y >= groundDot)
                    {
                        normal = nearest.normal;
                        point = center - Vector3.up * radius;
                        point -= Vector3.up * (Vector3.Dot(point - nearest.point, normal) / normal.y);
                        return true;
                    }

                    Vector3 wall = new(nearest.normal.x, 0f, nearest.normal.z);
                    if (wall.sqrMagnitude > 0.001f && Vector3.Dot(horizontal, wall) < 0f)
                        horizontal = Vector3.ProjectOnPlane(horizontal, wall);
                }
                else
                {
                    center += step;
                }

                speed = nextSpeed;
                remaining -= dt;
            }

            point = normal = default;
            return false;
        }

        private bool HasLandingTarget(Vector3 point)
        {
            int count = Physics.OverlapSphereNonAlloc(point, _impactRadius, _landingTargets,
                Physics.DefaultRaycastLayers, QueryTriggerInteraction.Collide);
            for (int i = 0; i < count; i++)
            {
                Collider target = _landingTargets[i];
                if (target.GetComponentInParent<Trampoline>()) return true;
                if ((_impactMask.value & (1 << target.gameObject.layer)) != 0 && !target.isTrigger &&
                    target.GetComponentInParent<MimicChest>()) return true;
            }

            return false;
        }

        private void CreateLandingMarker()
        {
            _landingMarker = Instantiate(_landingCirclePrefab);
            _landingMarker.name = "Stone Landing Marker";
            _landingCircle = _landingMarker.GetComponentInChildren<MagicCircle>();
            if (!_landingCircle)
            {
                _landingMarker.SetActive(false);
                return;
            }

            _landingCircle.Restart();

            Shader stemShader = Shader.Find("Sprites/Default");
            if (!stemShader) return;
            _landingStemMaterial = new Material(stemShader);
            _landingStem = _landingMarker.AddComponent<LineRenderer>();
            _landingStem.sharedMaterial = _landingStemMaterial;
            _landingStem.positionCount = 2;
            _landingStem.startWidth = 0.10f;
            _landingStem.endWidth = 0.025f;
            _landingStem.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            _landingStem.receiveShadows = false;
        }

        private void OnExplosionImpulse()
        {
            EndStone();
            if (System.Ricochet) System.Ricochet.ArmBoost(_ricochetBoost, _ricochetBoostTime);
        }

        private void EndStone()
        {
            System.Movement.ExplosionImpulseApplied -= OnExplosionImpulse;
            _phase = Phase.None;
            if (_invulnerable && System.Health)
                System.Health.Invulnerable = _wasInvulnerable;
        }
    }
}
