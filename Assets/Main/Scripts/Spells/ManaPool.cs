using System;
using Game.Gameplay.Rollback;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>
    /// Ячейки маны. Заклинания тратят целые ячейки. Чекпоинт и респавн восстанавливают запас,
    /// на земле вне паркура (стоим или идём) мана медленно капает.
    /// </summary>
    public sealed class ManaPool : RollbackParticipant
    {
        [SerializeField, Min(1)] private int _maxSlots = 4;
        [SerializeField, Min(0f), Tooltip("Секунд на одну ячейку, пока стоим или идём по земле. 0 — без регена.")]
        private float _groundRegenTime = 3f;
        [SerializeField, Tooltip("Для регена. Пусто — ищется на этом объекте.")]
        private Movement _movement;

        private float _regen;

        public int Slots { get; private set; }
        public int MaxSlots => _maxSlots;

        /// <summary>0..1 — прогресс следующей ячейки от регена.</summary>
        public float RegenProgress => _groundRegenTime > 0f ? _regen / _groundRegenTime : 0f;

        /// <summary>(текущие, максимум).</summary>
        public event Action<int, int> Changed;

        private void Awake()
        {
            if (!_movement) TryGetComponent(out _movement);
            Slots = _maxSlots;
        }

        private void Start() => Changed?.Invoke(Slots, _maxSlots);

        private void Update()
        {
            if (_groundRegenTime <= 0f || Slots >= _maxSlots || !_movement || _movement.Frozen)
            {
                _regen = 0f;
                return;
            }

            bool calm = _movement.State is MovementState.Idle or MovementState.Walking;
            if (!calm)
            {
                _regen = 0f;
                return;
            }

            _regen += Time.deltaTime;
            if (_regen < _groundRegenTime) return;
            _regen = 0f;
            Add(1);
        }

        public bool CanSpend(int slots) => slots <= Slots;

        /// <summary>Списывает ячейки целиком. False — не хватает, ничего не списано.</summary>
        public bool TrySpend(int slots)
        {
            if (slots < 0 || slots > Slots) return false;
            if (slots == 0) return true;
            Set(Slots - slots);
            return true;
        }

        public void Add(int slots)
        {
            if (slots > 0) Set(Slots + slots);
        }

        public void Refill() => Set(_maxSlots);

        private void Set(int slots)
        {
            slots = Mathf.Clamp(slots, 0, _maxSlots);
            if (slots == Slots) return;
            Slots = slots;
            Changed?.Invoke(Slots, _maxSlots);
        }

        public override void OnCheckpointReached(SectionCheckpoint section) => Refill();
        public override void OnRespawn(DeathContext context) => Refill();
        public override void OnRunRestart() => Refill();
    }
}
