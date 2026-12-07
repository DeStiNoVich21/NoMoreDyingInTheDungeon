using System;
using Game.Combat;
using Game.Gameplay;
using Game.Gameplay.Rollback;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>
    /// Книга спеллов игрока: массив спеллов и активный из них. Переключение — 1-2-3-4 (<see cref="Select"/>).
    /// ЛКМ держит заговор активного спелла, ПКМ кастует его заклинание. Ввод пишет InputPlayer.
    /// </summary>
    [RequireComponent(typeof(Movement), typeof(ManaPool))]
    public sealed class SpellSystem : RollbackParticipant
    {
        [SerializeField, Tooltip("Порядок = клавиши 1, 2, 3, 4. Пусто — собираются из детей.")]
        private BasicSpell[] _spells = Array.Empty<BasicSpell>();
        [SerializeField, Tooltip("Откуда целимся. Пусто — камера в детях игрока.")]
        private Transform _aim;
        [SerializeField, Min(0f), Tooltip("Насколько впереди прицела появляются снаряды.")]
        private float _muzzleOffset = 0.6f;
        [SerializeField, Tooltip("Временный HUD: активный спелл, мана, откаты. Убрать, когда будет настоящий.")]
        private bool _debugHud = true;
        [SerializeField, Min(0f), Tooltip("Клик во время отката заговора запоминается на столько секунд и стреляет, как только откат пройдёт.")]
        private float _cantripClickBuffer = 0.15f;

        private bool _cantripHeld;
        private float _cantripQueuedUntil = -1f;

        public int ActiveIndex { get; private set; }
        public BasicSpell Active => IsUnlocked(ActiveIndex) ? _spells[ActiveIndex] : null;
        public bool AnyUnlocked => FirstUnlocked(0, 1) >= 0;
        public BasicSpell[] Spells => _spells;

        public Movement Movement { get; private set; }
        public ManaPool Mana { get; private set; }
        public HealthComponent Health { get; private set; }
        public Ricochet Ricochet { get; private set; }
        public Transform Aim => _aim;
        public GameObject Owner => gameObject;
        public Vector3 MuzzlePosition => _aim.position + _aim.forward * _muzzleOffset;

        /// <summary>(новый активный спелл, его индекс). Для смены руки/книги в анимации.</summary>
        public event Action<BasicSpell, int> ActiveChanged;

        /// <summary>(спелл, его индекс, открыт ли теперь).</summary>
        public event Action<BasicSpell, int, bool> UnlockChanged;

        private bool[] _knownUnlocks = Array.Empty<bool>();

        private void Awake()
        {
            Movement = GetComponent<Movement>();
            Mana = GetComponent<ManaPool>();
            Health = GetComponent<HealthComponent>();
            Ricochet = GetComponent<Ricochet>();

            if (!_aim)
            {
                Camera camera = GetComponentInChildren<Camera>();
                _aim = camera ? camera.transform : transform;
            }

            if (_spells.Length == 0)
                _spells = GetComponentsInChildren<BasicSpell>();
            foreach (BasicSpell spell in _spells)
                if (spell) spell.Bind(this);
            RememberUnlocks();
        }

        private void Start()
        {
            if (!Active)
            {
                int first = FirstUnlocked(ActiveIndex, 1);
                if (first >= 0) ActiveIndex = first;
            }

            ActiveChanged?.Invoke(Active, ActiveIndex);
        }

        private void Update()
        {
            if (!CanAct) return;

            // Буфер клика: нажал чуть раньше конца отката — выстрел всё равно будет.
            if (Time.time <= _cantripQueuedUntil && Active.CantripReady)
            {
                _cantripQueuedUntil = -1f;
                Active.TryCastCantrip();
                return;
            }

            if (_cantripHeld && Active.CantripAutoFire)
                Active.TryCastCantrip();
        }

        private bool CanAct => isActiveAndEnabled && !Movement.Frozen && !Game.Core.TimeManager.IsFrozen && Active;

        /// <summary>Делает активным спелл по индексу (0 — клавиша 1).</summary>
        public void Select(int index)
        {
            if (!IsUnlocked(index) || (index == ActiveIndex && Active)) return;
            ActiveIndex = index;
            _cantripQueuedUntil = -1f;
            ActiveChanged?.Invoke(Active, ActiveIndex);
        }

        public void SelectNext(int direction)
        {
            if (_spells.Length == 0) return;
            int step = direction >= 0 ? 1 : -1;
            int next = FirstUnlocked(ActiveIndex + step, step);
            if (next >= 0) Select(next);
        }

        public bool IsUnlocked(int index) => index >= 0 && index < _spells.Length && _spells[index] && _spells[index].Unlocked;

        public bool IsUnlocked(BasicSpell spell) => IsUnlocked(Array.IndexOf(_spells, spell));

        public void SetUnlocked(int index, bool unlocked)
        {
            if (index < 0 || index >= _spells.Length || !_spells[index] || _spells[index].Unlocked == unlocked) return;
            _spells[index].SetUnlockedSilently(unlocked);
            RefreshUnlocks();
        }

        public void SetUnlocked(BasicSpell spell, bool unlocked) => SetUnlocked(Array.IndexOf(_spells, spell), unlocked);

        public void SetUnlocked(DamageType element, bool unlocked)
        {
            for (int i = 0; i < _spells.Length; i++)
                if (_spells[i] && _spells[i].Element == element) SetUnlocked(i, unlocked);
        }

        [ContextMenu("Unlock All Spells")]
        public void UnlockAll() => SetAll(true);

        [ContextMenu("Lock All Spells")]
        public void LockAll() => SetAll(false);

        public void SetAll(bool unlocked)
        {
            foreach (BasicSpell spell in _spells)
                if (spell) spell.SetUnlockedSilently(unlocked);
            RefreshUnlocks();
        }

        internal void RefreshUnlocks()
        {
            if (_knownUnlocks.Length != _spells.Length) RememberUnlocks();
            bool activeLost = false;
            for (int i = 0; i < _spells.Length; i++)
            {
                bool unlocked = IsUnlocked(i);
                if (_knownUnlocks[i] == unlocked) continue;
                _knownUnlocks[i] = unlocked;
                if (!unlocked && i == ActiveIndex)
                {
                    _spells[i].Interrupt();
                    activeLost = true;
                }
                UnlockChanged?.Invoke(_spells[i], i, unlocked);
                if (unlocked && !IsUnlocked(ActiveIndex))
                {
                    ActiveIndex = i;
                    activeLost = false;
                    ActiveChanged?.Invoke(Active, ActiveIndex);
                }
            }

            if (!activeLost) return;
            _cantripHeld = false;
            _cantripQueuedUntil = -1f;
            int next = FirstUnlocked(ActiveIndex + 1, 1);
            if (next >= 0) ActiveIndex = next;
            ActiveChanged?.Invoke(Active, ActiveIndex);
        }

        private void RememberUnlocks()
        {
            _knownUnlocks = new bool[_spells.Length];
            for (int i = 0; i < _spells.Length; i++) _knownUnlocks[i] = IsUnlocked(i);
        }

        private int FirstUnlocked(int from, int step)
        {
            int count = _spells.Length;
            for (int i = 0; i < count; i++)
            {
                int index = ((from + step * i) % count + count) % count;
                if (IsUnlocked(index)) return index;
            }
            return -1;
        }

        /// <summary>
        /// Нажатие — выстрел (или в буфер, если идёт откат). Зажатая кнопка стреляет дальше
        /// только у заговоров с автоогнём; у «пистолетных» каждый выстрел — отдельный клик.
        /// </summary>
        public void SetCantripHeld(bool held)
        {
            bool pressed = held && !_cantripHeld;
            _cantripHeld = held;
            if (!pressed || !CanAct) return;

            if (Active.CantripReady) Active.TryCastCantrip();
            else _cantripQueuedUntil = Time.time + _cantripClickBuffer;
        }

        /// <summary>Заклинание активного спелла. Тратит ману; без маны не срабатывает.</summary>
        public bool CastSpell() => CanAct && Active.TryCastSpell();

        public bool SpellHeld { get; set; }

        public void ResetCooldowns()
        {
            foreach (BasicSpell spell in _spells)
                if (spell) spell.ResetCooldowns();
        }

        public void InterruptAll()
        {
            foreach (BasicSpell spell in _spells)
                if (spell) spell.Interrupt();
        }

        private void OnDisable()
        {
            _cantripHeld = false;
            InterruptAll();
        }

        public override void OnRespawn(DeathContext context)
        {
            InterruptAll();
            ResetCooldowns();
            if (Ricochet) Ricochet.CancelBoost();
        }

        public override void OnRunRestart()
        {
            InterruptAll();
            ResetCooldowns();
            if (Ricochet) Ricochet.CancelBoost();
        }

        private void OnGUI()
        {
            if (!_debugHud || _spells.Length == 0) return;

            const float x = 20f, width = 260f, line = 22f;
            float y = Screen.height - 40f - line * (_spells.Length + 1);
            GUI.Label(new Rect(x, y, width, line), $"Мана: {new string('●', Mana.Slots)}{new string('○', Mana.MaxSlots - Mana.Slots)}");
            for (int i = 0; i < _spells.Length; i++)
            {
                BasicSpell spell = _spells[i];
                if (!spell || !spell.Unlocked) continue;
                y += line;
                float cd = spell.SpellCooldownLeft;
                string text = $"{(i == ActiveIndex ? "▶" : "  ")} {i + 1}. {spell.DisplayName}  [{spell.ManaCost}]" +
                              (cd > 0f ? $"  {cd:0.0}с" : "");
                Color previous = GUI.color;
                GUI.color = i == ActiveIndex ? spell.Color : new Color(1f, 1f, 1f, 0.6f);
                GUI.Label(new Rect(x, y, width, line), text);
                GUI.color = previous;
            }
        }
    }
}
