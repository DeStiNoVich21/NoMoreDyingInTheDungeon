using System;
using System.Collections.Generic;
using Game.Level;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Owns a checkpoint and the resettable objects under its hierarchy.</summary>
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class SectionCheckpoint : MonoBehaviour
    {
        [SerializeField, Tooltip("Позиция и направление игрока после отката.")]
        private Transform _spawnPoint;
        [SerializeField, Tooltip("Название чекпоинта в меню паузы. Пусто — «Checkpoint N», для первой секции — «Start».")]
        private string _displayName;
        [SerializeField, Tooltip("Бегущая лента CHECKPOINT вокруг триггера. Если на объекте нет TriggerBand, он добавится при запуске.")]
        private bool _band = true;

        private RollbackService _service;
        private TriggerBand _bandView;
        private readonly List<IResettable> _items = new();

        public event Action<Movement> PlayerEntered;
        public event Action<Movement> PlayerExited;
        public event Action<Movement> Reached;

        public int Index => transform.GetSiblingIndex();
        public string DisplayName => !string.IsNullOrWhiteSpace(_displayName) ? _displayName : Index == 0 ? "Start" : $"Checkpoint {Index}";
        public Vector3 SpawnPosition => _spawnPoint ? _spawnPoint.position : transform.position;
        public Quaternion SpawnRotation => _spawnPoint ? _spawnPoint.rotation : transform.rotation;

        public static readonly Color BandColor = new(0.2f, 0.75f, 1f, 1f);

        private void Awake()
        {
            if (_band && !TryGetComponent(out TriggerBand _))
                gameObject.AddComponent<TriggerBand>().Configure("CHECKPOINT", BandColor);
        }

        internal void Capture(RollbackService service)
        {
            if (_service) _service.CheckpointReached -= OnCheckpointReached;
            _service = service;
            _service.CheckpointReached += OnCheckpointReached;
            TryGetComponent(out _bandView);
            _items.Clear();
            foreach (MonoBehaviour component in GetComponentsInChildren<MonoBehaviour>(true))
                if (component is IResettable resettable && !SectionSaveContainer.Owns(component))
                    _items.Add(resettable);

            _items.Sort((first, second) => first.ResetOrder.CompareTo(second.ResetOrder));
            foreach (IResettable item in _items)
                item.CaptureInitialState();
        }

        private void OnCheckpointReached(SectionCheckpoint active)
        {
            if (_bandView) _bandView.enabled = !active || Index > active.Index;
        }

        private void OnDestroy()
        {
            if (_service) _service.CheckpointReached -= OnCheckpointReached;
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
            other.TryGetComponent(out Movement player);
            if (player) PlayerEntered?.Invoke(player);
            if (!_service || !_service.IsPlayer(other)) return;

            bool wasActive = _service.ActiveSection == this;
            _service.ReachCheckpoint(this);
            if (!wasActive && _service.ActiveSection == this) Reached?.Invoke(player);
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
