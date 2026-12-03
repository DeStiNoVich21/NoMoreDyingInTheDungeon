using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    public sealed class Beholder : Enemy
    {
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

        private Hover _combat;
        private Hover _search;
        private Hover _return;
        private LineRenderer _beam;
        private float _charge;
        private float _cooldownUntil;

        public float Charge => _charge;

        protected override MovementStrategy CombatStrategy => _combat;
        protected override MovementStrategy SearchStrategy => _search;
        protected override MovementStrategy ReturnStrategy => _return;

        protected override void Awake()
        {
            base.Awake();
            _combat = new Hover(new KeepDistance(_minDistance, _maxDistance, 0.35f), _hoverHeight, _ground);
            _search = new Hover(base.SearchStrategy, _hoverHeight, _ground);
            _return = new Hover(base.ReturnStrategy, _hoverHeight, _ground);
            _beam = EnemyFx.CreateLine("Beam", transform, Color.yellow, 0.05f);
            _beam.enabled = false;
        }

        protected override void Tick()
        {
            bool locked = State == Awareness.Combat && Vision.CanSee && Target;
            bool ready = Time.time >= _cooldownUntil;

            if (locked && ready) _charge += Time.deltaTime / _chargeTime;
            else _charge = Mathf.Max(0f, _charge - _chargeDecay * Time.deltaTime);

            Vector3 eye = _eye ? _eye.position : Vision.EyePosition;
            Vector3 point = Vision.TargetPoint;
            DrawBeam(locked, eye, point);

            if (!locked || _charge < 1f) return;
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

        protected override void OnResetState()
        {
            _charge = 0f;
            _cooldownUntil = 0f;
            if (_beam) _beam.enabled = false;
        }
    }
}
