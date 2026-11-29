using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Registers a spawned object with one rollback service for its active lifetime.</summary>
    public sealed class TransientObject : MonoBehaviour
    {
        [SerializeField, Tooltip("Сервис сцены. Для префабов назначается спавнером через Bind.")]
        private RollbackService _service;

        /// <summary>Assigns ownership to the service that spawned this object.</summary>
        public void Bind(RollbackService service)
        {
            if (_service) _service.Unregister(this);
            _service = service;
            if (_service && isActiveAndEnabled) _service.Register(this);
        }

        private void OnEnable()
        {
            if (_service) _service.Register(this);
        }

        private void OnDisable()
        {
            if (_service) _service.Unregister(this);
        }

        internal void Despawn()
        {
            gameObject.SetActive(false);
            Destroy(gameObject);
        }
    }
}
