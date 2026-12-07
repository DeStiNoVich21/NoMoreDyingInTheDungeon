using Game.Combat;
using Game.Spells;
using UnityEngine;

namespace Game.Animations
{
    [RequireComponent(typeof(ArmAnimator))]
    public sealed class ArmSpellCircle : MonoBehaviour
    {
        [SerializeField] private GameObject _circlePrefab;
        [SerializeField] private Camera _armCamera;
        [SerializeField, Tooltip("Пусто — используется кость Hand из Arm.")]
        private Transform _hand;
        [SerializeField, Min(0.01f)] private float _cantripSize = 0.18f;
        [SerializeField, Min(0.01f)] private float _spellSize = 0.25f;
        [SerializeField, Min(0.01f)] private float _cantripDuration = 0.22f;
        [SerializeField, Min(0.01f)] private float _spellDuration = 0.48f;
        [SerializeField, Min(0f)] private float _cameraOffset = 0.05f;
        [SerializeField, Min(0.1f)] private float _rotationSpeed = 4f;

        [Header("Стихии")]
        [SerializeField] private Color _fire = new(1f, 0.44f, 0.08f);
        [SerializeField] private Color _wind = new(0.24f, 1f, 0.36f);
        [SerializeField] private Color _stone = new(0.65f, 0.32f, 0.13f);
        [SerializeField] private Color _lightning = new(0.69f, 0.29f, 1f);

        private ArmAnimator _arm;
        private Transform _finger;
        private GameObject _instance;
        private MagicCircle _circle;
        private MeshRenderer _renderer;
        private float _elapsed;
        private float _duration;
        private float _size;

        private void Awake()
        {
            _arm = GetComponent<ArmAnimator>();
            foreach (Transform bone in GetComponentsInChildren<Transform>(true))
            {
                if (!_hand && bone.name == "Hand") _hand = bone;
                if (bone.name == "IndexFinger1") _finger = bone;
            }

            Debug.Assert(_circlePrefab && _armCamera && _hand,
                "ArmSpellCircle requires its cast-circle prefab, arm camera and Hand bone.", this);
        }

        private void OnEnable()
        {
            _arm.SpellAnimationStarted += Show;
            _arm.StateChanged += OnStateChanged;
        }

        private void OnDisable()
        {
            _arm.SpellAnimationStarted -= Show;
            _arm.StateChanged -= OnStateChanged;
            Hide();
        }

        private void OnDestroy()
        {
            if (_instance) Destroy(_instance);
        }

        private void LateUpdate()
        {
            if (!_renderer || !_renderer.enabled) return;
            _elapsed += Time.deltaTime;
            if (_elapsed >= _duration)
            {
                Hide();
                return;
            }

            PlaceCircle();
        }

        private void Show(SpellCastEvent cast)
        {
            if (!_hand || !_armCamera || !EnsureCircle()) return;

            bool special = cast.Mode == SpellMode.Spell;
            _size = special ? _spellSize : _cantripSize;
            _duration = special ? _spellDuration : _cantripDuration;
            _elapsed = 0f;
            _circle.SetTint(cast.Spell.Element switch
            {
                DamageType.Fire => _fire,
                DamageType.Wind => _wind,
                DamageType.Stone => _stone,
                DamageType.Lightning => _lightning,
                _ => cast.Spell.Color
            });
            _circle.Restart();
            PlaceCircle();
            _renderer.enabled = true;
        }

        private bool EnsureCircle()
        {
            if (_instance) return _circle && _renderer;
            if (!_circlePrefab) return false;

            _instance = Instantiate(_circlePrefab, _armCamera.transform);
            _circle = _instance.GetComponentInChildren<MagicCircle>();
            if (_circle) _renderer = _circle.GetComponent<MeshRenderer>();
            if (!_renderer)
            {
                _instance.SetActive(false);
                Debug.LogError("The arm magic circle prefab must contain MagicCircle and MeshRenderer.", this);
                return false;
            }

            _renderer.gameObject.layer = gameObject.layer;
            _renderer.enabled = false;
            _circle.PlaybackSpeed = _rotationSpeed;
            return true;
        }

        private void PlaceCircle()
        {
            Transform view = _armCamera.transform;
            Vector3 palm = _finger ? Vector3.Lerp(_hand.position, _finger.position, 0.55f) : _hand.position;
            Vector3 point = view.InverseTransformPoint(palm);
            point.z = Mathf.Max(_armCamera.nearClipPlane + 0.015f, point.z - _cameraOffset);

            Transform circleTransform = _instance.transform;
            circleTransform.localPosition = point;
            circleTransform.localRotation = Quaternion.identity;
            float progress = _elapsed / _duration;
            float grow = Mathf.SmoothStep(0.65f, 1f, Mathf.InverseLerp(0f, 0.2f, progress));
            float shrink = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.65f, 1f, progress));
            circleTransform.localScale = Vector3.one * (_size * grow * shrink);
        }

        private void OnStateChanged(string _) => Hide();

        private void Hide()
        {
            if (!_renderer || !_renderer.enabled) return;
            _renderer.enabled = false;
            _circle.Pause();
        }
    }
}
