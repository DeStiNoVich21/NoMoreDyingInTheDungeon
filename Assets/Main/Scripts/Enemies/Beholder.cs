using Game.Audio;
using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class Beholder : Enemy
    {
        #region Variables & Serialized Fields
        private const string IdleStateName = "Idle";
        private const string AttackStateName = "Attack";

        [Header("Бехолдер")]
        [SerializeField, Min(0f)] private float _hoverHeight = 3f;
        [SerializeField, Min(0f)] private float _minDistance = 7f;
        [SerializeField, Min(0f)] private float _maxDistance = 15f;
        [SerializeField, Min(0.1f), Tooltip("Сколько секунд держать игрока в луче до смертельного выстрела.")]
        private float _chargeTime = 5f;
        [SerializeField, Min(0f), Tooltip("Как быстро заряд падает, когда игрок спрятался: долей в секунду.")]
        private float _chargeDecay = 1f;
        [SerializeField, Min(0f), Tooltip("Пауза после выстрела, сек.")] private float _cooldown = 2f;
        [SerializeField, Min(0f), Tooltip("Урон выстрела. Больше ХП игрока — смертельно, дальше спасбросок.")]
        private float _beamDamage = 999f;
        [SerializeField, Tooltip("Главный глаз. Пусто — глаза из EnemyVision.")] private Transform _eye;
        [SerializeField] private LayerMask _ground = Physics.DefaultRaycastLayers;
        [SerializeField, Tooltip("Звук зарядки луча. Обрывается, если игрок спрятался.")] private EventSound _chargeSound;

        [Header("Эффект зарядки")]
        [SerializeField] private ParticleSystem _chargeParticles;
        [SerializeField] private MeshRenderer _chargeCore;
        [SerializeField, Min(0.12f)] private float _chargeCoreDiameter = 0.9f;

        [Header("Анимация")]
        [SerializeField] private Animator _animator;
        [SerializeField, Tooltip("Клип зарядки. Скорость подстраивается под Charge Time.")]
        private AnimationClip _chargeAnimation;
        [SerializeField, Min(0f)] private float _animationFade = 0.08f;

        private Hover _combat;
        private Hover _search;
        private Hover _return;
        private LineRenderer _beam;
        private float _charge;
        private float _cooldownUntil;
        private AudioSource _chargeSource;
        private AudioClip _chargeClip;
        private bool _charging;
        private int _idleHash;
        private int _attackHash;
        #endregion

        #region Unity Lifecycle
        protected override void Awake()
        {
            base.Awake();
            _idleHash = Animator.StringToHash(IdleStateName);
            _attackHash = Animator.StringToHash(AttackStateName);
            Debug.Assert(_animator != null && _chargeAnimation != null, "Beholder requires its Animator and charge animation.", this);
            _combat = new Hover(new KeepDistance(_minDistance, _maxDistance, 0.35f), _hoverHeight, _ground);
            _search = new Hover(base.SearchStrategy, _hoverHeight, _ground);
            _return = new Hover(base.ReturnStrategy, _hoverHeight, _ground);
            _beam = EnemyFx.CreateLine("Beam", transform, Color.yellow, 0.05f);
            _beam.enabled = false;
            InitializeChargeVisual();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SetCharging(false);
        }
        #endregion

        #region Public API
        public float Charge => _charge;
        #endregion

        #region Private Logic Methods
        protected override MovementStrategy CombatStrategy => _combat;
        protected override MovementStrategy SearchStrategy => _search;
        protected override MovementStrategy ReturnStrategy => _return;

        protected override void Tick()
        {
            bool locked = State == Awareness.Combat && Vision.CanSee && Target;
            bool ready = Time.time >= _cooldownUntil;

            if (locked && ready) _charge += Time.deltaTime / _chargeTime;
            else _charge = Mathf.Max(0f, _charge - _chargeDecay * Time.deltaTime);

            Vector3 eye = _eye ? _eye.position : Vision.EyePosition;
            Vector3 point = Vision.TargetPoint;
            DrawBeam(locked, eye, point);
            SetCharging(locked && ready);
            if (_charging)
            {
                UpdateChargeVisual(eye, point);
                ShowAttackTelegraph(eye, (1f - _charge) * _chargeTime, _chargeTime);
            }
            else ClearAttackTelegraph();

            if (locked && ready && (1f - _charge) * _chargeTime <= 0.18f &&
                Target.TryGetComponent(out Game.Spells.Counterspell counter) && counter.TryParryAttack(gameObject, eye))
            {
                _charge = 0f;
                _cooldownUntil = Time.time + _cooldown;
                SetCharging(false);
                ClearAttackTelegraph();
                _beam.enabled = false;
                return;
            }

            if (!locked || _charge < 1f) return;
            SetCharging(false);
            ClearAttackTelegraph();
            Target.TakeHit(new HitInfo(_beamDamage, DamageType.Generic, gameObject, Team.Enemy).At(point, (point - eye).normalized));
            _charge = 0f;
            _cooldownUntil = Time.time + _cooldown;
        }

        private void DrawBeam(bool visible, Vector3 eye, Vector3 point)
        {
            _beam.enabled = visible;
            if (!visible) return;

            float charge = Mathf.Clamp01(_charge);
            Color color = Color.Lerp(new Color(1f, 0.9f, 0.3f, 0.35f), new Color(1f, 0.1f, 0.05f, 0.95f), charge);
            if (Time.time < _cooldownUntil) color = new Color(1f, 1f, 1f, 0.15f);
            _beam.startColor = color;
            _beam.endColor = color;
            _beam.widthMultiplier = Mathf.Lerp(0.03f, 0.22f, charge * charge);
            _beam.SetPosition(0, eye);
            _beam.SetPosition(1, point);
        }

        private void InitializeChargeVisual()
        {
            if (!_chargeParticles) return;

            const float radius = 0.95f;
            const float lifetime = 0.35f;
            _chargeParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = _chargeParticles.main;
            main.loop = true;
            main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.scalingMode = ParticleSystemScalingMode.Local;
            main.startLifetime = lifetime;
            main.startSpeed = -radius / lifetime;
            main.startSize = new ParticleSystem.MinMaxCurve(0.07f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(
                new Color(1f, 1f, 1f, 0.55f), Color.white);
            main.gravityModifier = 0f;

            var shape = _chargeParticles.shape;
            shape.enabled = true;
            shape.shapeType = ParticleSystemShapeType.Sphere;
            shape.radius = radius;
            shape.radiusThickness = 0f;
            shape.randomDirectionAmount = 0f;
            shape.sphericalDirectionAmount = 0f;
        }

        private void UpdateChargeVisual(Vector3 eye, Vector3 point)
        {
            if (!_chargeParticles) return;

            float progress = Mathf.Clamp01(_charge);
            _chargeParticles.transform.position = eye + (point - eye).normalized * 0.25f;

            var emission = _chargeParticles.emission;
            emission.rateOverTime = Mathf.Lerp(24f, 84f, progress);
            if (!_chargeParticles.isPlaying) _chargeParticles.Play(false);

            if (!_chargeCore) return;

            float diameter = Mathf.SmoothStep(0.12f, _chargeCoreDiameter, progress);
            _chargeCore.transform.localScale = Vector3.one * diameter;
            _chargeCore.enabled = true;
        }

        private void SetCharging(bool charging)
        {
            if (charging == _charging) return;
            _charging = charging;
            UpdateChargeAnimation(charging);
            if (charging)
            {
                _chargeSource = _chargeSound ? AudioManager.Instance.PlayAt(_chargeSound, transform.position) : null;
                _chargeClip = _chargeSource ? _chargeSource.clip : null;
                return;
            }

            if (_chargeParticles) _chargeParticles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            if (_chargeCore) _chargeCore.enabled = false;

            if (_chargeSource && _chargeSource.clip == _chargeClip) AudioManager.Instance.Stop(_chargeSource);
            _chargeSource = null;
            _chargeClip = null;
        }

        private void UpdateChargeAnimation(bool charging)
        {
            if (_animator == null) return;
            if (charging)
            {
                _animator.speed = _chargeAnimation != null ? _chargeAnimation.length / _chargeTime : 1f;
                // Charge decays while hidden, so reacquiring the player must resume the retained progress.
                _animator.Play(_attackHash, 0, Mathf.Clamp01(_charge));
                return;
            }

            _animator.speed = 1f;
            _animator.CrossFadeInFixedTime(_idleHash, _animationFade, 0);
        }

        protected override void OnDeath()
        {
            SetCharging(false);
            if (_beam) _beam.enabled = false;
        }

        protected override void OnResetState()
        {
            SetCharging(false);
            _charge = 0f;
            _cooldownUntil = 0f;
            if (_beam) _beam.enabled = false;
        }
        #endregion

        #region Event Handlers
        #endregion
    }
}
