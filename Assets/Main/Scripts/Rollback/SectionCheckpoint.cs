using System;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Owns a checkpoint and the resettable objects under its hierarchy.</summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class SectionCheckpoint : MonoBehaviour
    {
        [SerializeField, Tooltip("Позиция и направление игрока после отката.")]
        private Transform _spawnPoint;

        private RollbackService _service;
        private readonly List<IResettable> _items = new();

        public event Action<Movement> PlayerEntered;
        public event Action<Movement> PlayerExited;

        public int Index => transform.GetSiblingIndex();
        public Vector3 SpawnPosition => _spawnPoint ? _spawnPoint.position : transform.position;
        public Quaternion SpawnRotation => _spawnPoint ? _spawnPoint.rotation : transform.rotation;

        internal void Capture(RollbackService service)
        {
            _service = service;
            _items.Clear();
            foreach (MonoBehaviour component in GetComponentsInChildren<MonoBehaviour>(true))
                if (component is IResettable resettable)
                    _items.Add(resettable);

            _items.Sort((first, second) => first.ResetOrder.CompareTo(second.ResetOrder));
            foreach (IResettable item in _items)
                item.CaptureInitialState();
        }

        internal void ResetContent()
        {
            foreach (IResettable item in _items)
                if (item is MonoBehaviour component && component)
                    item.ResetState();
        }

        private void Reset()
        {
            GetComponent<BoxCollider>().isTrigger = true;
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (other.TryGetComponent(out Movement player)) PlayerEntered?.Invoke(player);
            if (_service && _service.IsPlayer(other))
                _service.ReachCheckpoint(this);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.TryGetComponent(out Movement player)) PlayerExited?.Invoke(player);
        }

        private void OnDrawGizmos()
        {
            if (!TryGetComponent(out BoxCollider box)) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.18f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(0.2f, 0.75f, 1f, 0.9f);
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = Matrix4x4.identity;
        }

        private void OnDrawGizmosSelected()
        {
            if (!_spawnPoint) return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(_spawnPoint.position, 0.25f);
            Gizmos.DrawRay(_spawnPoint.position, _spawnPoint.forward);
        }
    }
}
