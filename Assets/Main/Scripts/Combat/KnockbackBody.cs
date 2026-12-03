using UnityEngine;

namespace Game.Combat
{
    /// <summary>
    /// Простое отбрасывание для объектов без физики и ИИ (манекены, ящики): толчок сдвигает transform
    /// и гаснет трением. Препятствия учитываются sphere cast'ом, гравитации нет — объект возвращается на свою высоту.
    /// </summary>
    public sealed class KnockbackBody : MonoBehaviour, IKnockbackReceiver
    {
        [SerializeField, Range(0f, 1f), Tooltip("Насколько тяжёлый: 0 — пушинка, 1 — не двигается.")]
        private float _resistance = 0f;
        [SerializeField, Min(0f), Tooltip("Как быстро гаснет толчок, ед./с за секунду.")]
        private float _friction = 30f;
        [SerializeField, Tooltip("Возвращаться на исходную высоту после подброса.")]
        private bool _keepHeight = true;
        [SerializeField, Min(0f)] private float _returnSpeed = 6f;
        [SerializeField, Min(0.05f), Tooltip("Радиус для проверки препятствий.")]
        private float _radius = 0.4f;
        [SerializeField] private LayerMask _obstacles = Physics.DefaultRaycastLayers;

        private Vector3 _velocity;
        private float _baseY;

        private void Awake() => _baseY = transform.position.y;

        public void ApplyKnockback(Vector3 velocity) => _velocity += velocity * (1f - _resistance);

        private void Update()
        {
            float dt = Time.deltaTime;
            if (_velocity.sqrMagnitude > 0.0001f)
            {
                Vector3 step = _velocity * dt;
                float distance = step.magnitude;
                if (Physics.SphereCast(transform.position, _radius, step / distance, out RaycastHit hit, distance,
                        _obstacles, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(transform))
                {
                    // Упёрлись — гасим скорость в препятствие.
                    _velocity = Vector3.ProjectOnPlane(_velocity, hit.normal);
                    step = _velocity * dt;
                }

                transform.position += step;
                _velocity = Vector3.MoveTowards(_velocity, Vector3.zero, _friction * dt);
            }

            if (_keepHeight && _velocity.y <= 0.01f)
            {
                Vector3 position = transform.position;
                position.y = Mathf.MoveTowards(position.y, _baseY, _returnSpeed * dt);
                transform.position = position;
            }
        }
    }
}
