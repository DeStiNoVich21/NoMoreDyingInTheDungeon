using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Owns a checkpoint and the resettable objects under its hierarchy.</summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class LevelSection : MonoBehaviour
    {
        [SerializeField, Tooltip("Позиция и направление игрока после отката.")]
        private Transform _spawnPoint;

        private RollbackService _service;
        private readonly List<IResettable> _items = new();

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
            if (_service && _service.IsPlayer(other))
                _service.ReachCheckpoint(this);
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
