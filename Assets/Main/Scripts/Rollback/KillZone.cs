using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Charges fall damage once and returns the player to their checkpoint.</summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class KillZone : MonoBehaviour
    {
        [SerializeField, Tooltip("Сервис отката уровня.")] private RollbackService _service;
        [SerializeField, Min(0f), Tooltip("Урон за падение.")] private float _fallDamage = 1f;

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_service && _service.IsPlayer(other))
                _service.Fall(_fallDamage);
        }
    }
}
