using Game.Gameplay.Rollback;
using UnityEngine;

namespace Game.Level
{
    public sealed class Weathervane : MonoBehaviour
    {
        [Header("Связи")]
        [SerializeField, Tooltip("Секция, чей триггер раскручивает флюгер. Пусто — ищется в родителях.")]
        private SectionCheckpoint _section;
        [SerializeField, Tooltip("Что крутится. Пусто — этот объект.")]
        private Transform _rotor;
        [SerializeField, Tooltip("Ось вращения в локальных координатах ротора.")]
        private Vector3 _axis = Vector3.up;

        [Header("Когда крутится")]
        [SerializeField, Min(0f), Tooltip("С какой скорости игрока флюгер раскручивается, ед./с. Обычный бег — 12.")]
        private float _minSpeed = 15f;
        [SerializeField, Tooltip("Дэш раскручивает флюгер при любой скорости.")]
        private bool _spinOnDash = true;

        [Header("Как крутится")]
        [SerializeField, Min(0f), Tooltip("Градусов в секунду на каждую единицу скорости игрока.")]
        private float _spinPerSpeed = 45f;
        [SerializeField, Min(0f), Tooltip("Скорость вращения от дэша, градусов в секунду.")]
        private float _dashSpin = 1800f;
        [SerializeField, Min(0f), Tooltip("Потолок скорости вращения, градусов в секунду.")]
        private float _maxSpin = 2400f;
        [SerializeField, Min(0f), Tooltip("Как быстро флюгер разгоняется до нужной скорости, 1/с.")]
        private float _spinUp = 10f;
        [SerializeField, Min(0f), Tooltip("Как быстро флюгер замедляется сам, 1/с. Меньше — дольше крутится.")]
        private float _drag = 0.8f;
        [SerializeField, Min(0f), Tooltip("Ниже этой скорости вращение останавливается, градусов в секунду.")]
        private float _stopSpeed = 5f;

        [Header("Покой")]
        [SerializeField, Min(0f), Tooltip("Лёгкое покачивание в покое, градусы. 0 — стоит неподвижно.")]
        private float _idleSway = 4f;
        [SerializeField, Min(0f), Tooltip("Частота покачивания, Гц.")]
        private float _idleSwayRate = 0.25f;

        private Quaternion _baseRotation;
        private Movement _player;
        private float _angle;
        private float _velocity;
        private float _target;
        private float _sign = 1f;
        private float _phase;

        public float SpinSpeed => Mathf.Abs(_velocity);

        private void Awake()
        {
            if (!_rotor) _rotor = transform;
            if (!_section) _section = GetComponentInParent<SectionCheckpoint>();
            _baseRotation = _rotor.localRotation;
            _phase = Random.value * 10f;
        }

        private void OnEnable()
        {
            if (!_section) return;
            _section.PlayerEntered += OnEntered;
            _section.PlayerExited += OnExited;
        }

        private void OnDisable()
        {
            if (_section)
            {
                _section.PlayerEntered -= OnEntered;
                _section.PlayerExited -= OnExited;
            }
            _player = null;
        }

        private void OnEntered(Movement player) => _player = player;

        private void OnExited(Movement player)
        {
            if (_player == player) _player = null;
        }

        private void Update()
        {
            float delta = Time.deltaTime;
            if (delta <= 0f) return;

            _target = 0f;
            if (_player && _player.isActiveAndEnabled && !_player.Frozen) Push(_player);

            if (_target > Mathf.Abs(_velocity))
                _velocity = Mathf.MoveTowards(_velocity, _target * _sign, (_target - Mathf.Abs(_velocity) + 1f) * _spinUp * delta);
            else
                _velocity *= Mathf.Exp(-_drag * delta);

            if (_target <= 0f && Mathf.Abs(_velocity) < _stopSpeed) _velocity = 0f;

            _angle = Mathf.Repeat(_angle + _velocity * delta, 360f);
            float sway = _idleSway > 0f ? Mathf.Sin((Time.time + _phase) * _idleSwayRate * Mathf.PI * 2f) * _idleSway : 0f;
            float swayWeight = 1f - Mathf.Clamp01(Mathf.Abs(_velocity) / Mathf.Max(_stopSpeed * 4f, 0.01f));
            _rotor.localRotation = _baseRotation * Quaternion.AngleAxis(_angle + sway * swayWeight, _axis);
        }

        private void Push(Movement player)
        {
            Vector3 velocity = player.Velocity;
            Vector3 flat = new(velocity.x, 0f, velocity.z);
            bool dashing = _spinOnDash && player.IsDashing;
            float speed = player.DisplaySpeed;
            if (!dashing && speed < _minSpeed) return;

            float spin = Mathf.Max(speed * _spinPerSpeed, dashing ? _dashSpin : 0f);
            _target = Mathf.Min(spin, _maxSpin);

            if (Mathf.Abs(_velocity) < _stopSpeed && flat.sqrMagnitude > 0.01f)
            {
                Vector3 axis = _rotor.TransformDirection(_axis);
                Vector3 offset = player.transform.position - _rotor.position;
                float side = Vector3.Dot(Vector3.Cross(offset, flat), axis);
                _sign = side < 0f ? -1f : 1f;
            }
        }
    }
}
