using Game.Combat;
using Game.Core;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>Режим работы спелла: заговор — бесплатные «пульки», заклинание — способность за ячейки маны.</summary>
    public enum SpellMode { Cantrip, Spell }

    public enum SpellFailReason { Cooldown, NoMana, Condition }

    /// <summary>Каст удался. Для анимаций, звуков и стиля.</summary>
    public readonly struct SpellCastEvent
    {
        public readonly BasicSpell Spell;
        public readonly SpellMode Mode;
        public SpellCastEvent(BasicSpell spell, SpellMode mode) { Spell = spell; Mode = mode; }
    }

    /// <summary>Каст не прошёл (нет маны, откат, нет цели). Для «пшика» в руке и подсказок HUD.</summary>
    public readonly struct SpellFailedEvent
    {
        public readonly BasicSpell Spell;
        public readonly SpellMode Mode;
        public readonly SpellFailReason Reason;
        public SpellFailedEvent(BasicSpell spell, SpellMode mode, SpellFailReason reason)
        {
            Spell = spell;
            Mode = mode;
            Reason = reason;
        }
    }

    /// <summary>
    /// База всех спеллов. Два режима:
    /// <see cref="SpellMode.Cantrip"/> — заговор, бесплатный, только откат; по умолчанию стреляет снарядом.
    /// <see cref="SpellMode.Spell"/> — заклинание, всегда списывает <see cref="ManaCost"/> ячеек; без маны не кастуется.
    /// Наследник описывает только <see cref="CastSpell"/> (и при желании свой заговор и условия).
    /// </summary>
    public abstract class BasicSpell : MonoBehaviour
    {
        [Header("Спелл")]
        [SerializeField] private string _displayName = "Spell";
        [SerializeField] private DamageType _element = DamageType.Generic;
        [SerializeField, Tooltip("Цвет для временного HUD и будущих эффектов.")]
        private Color _color = Color.white;

        [SerializeField, Tooltip("Спелл открыт. Закрытый нельзя выбрать, переключение и книга его пропускают. В Play Mode можно щёлкать прямо тут.")]
        private bool _unlocked = true;

        [Header("Заклинание")]
        [SerializeField, Min(0), Tooltip("Ячеек маны за каст. Списываются всегда.")]
        private int _manaCost = 1;
        [SerializeField, Min(0f), Tooltip("Откат заклинания, сек.")]
        private float _spellCooldown = 0.6f;

        [Header("Заговор")]
        [SerializeField, Min(0.02f), Tooltip("Пауза между выстрелами заговора, сек.")]
        private float _cantripCooldown = 0.3f;
        [SerializeField, Tooltip("Вкл — стреляет, пока кнопка зажата. Выкл — как пистолет: один клик = один выстрел.")]
        private bool _cantripAutoFire = true;
        [SerializeField, Tooltip("Снаряд заговора. Пусто — заговора нет (или наследник стреляет сам).")]
        protected Projectile _cantripProjectile;
        [SerializeField, Tooltip("Параметры снаряда заговора.")]
        protected ProjectileSettings _cantripSettings = ProjectileSettings.Default;

        private float _spellReadyAt;
        private float _cantripReadyAt;

        public string DisplayName => _displayName;
        public DamageType Element => _element;
        public Color Color => _color;
        public int ManaCost => _manaCost;
        public float SpellCooldown => _spellCooldown;
        public float SpellCooldownLeft => Mathf.Max(0f, _spellReadyAt - Time.time);
        public bool IsActive => System && System.Active == this;
        public bool Unlocked => _unlocked;
        public bool CantripAutoFire => _cantripAutoFire;
        /// <summary>Откат заговора прошёл.</summary>
        public bool CantripReady => Time.time >= _cantripReadyAt;

        /// <summary>Хозяин: даёт доступ к движению, мане, прицелу.</summary>
        protected SpellSystem System { get; private set; }

        internal void Bind(SpellSystem system) => System = system;

        internal void SetUnlockedSilently(bool unlocked) => _unlocked = unlocked;

        /// <summary>Выстрел заговором. False — откат или условие.</summary>
        public bool TryCastCantrip()
        {
            if (Time.time < _cantripReadyAt)
                return false; // автоогонь при зажатой кнопке — без событий о провале

            if (!CanCastCantrip())
                return Fail(SpellMode.Cantrip, SpellFailReason.Condition);

            CastCantrip();
            _cantripReadyAt = Time.time + _cantripCooldown;
            EventBus.Raise(new SpellCastEvent(this, SpellMode.Cantrip));
            return true;
        }

        /// <summary>Каст заклинания: откат → условие → списание маны → эффект.</summary>
        public bool TryCastSpell()
        {
            if (Time.time < _spellReadyAt)
                return Fail(SpellMode.Spell, SpellFailReason.Cooldown);
            if (!CanCastSpell())
                return Fail(SpellMode.Spell, SpellFailReason.Condition);
            if (!System.Mana.TrySpend(_manaCost))
                return Fail(SpellMode.Spell, SpellFailReason.NoMana);

            CastSpell();
            _spellReadyAt = Time.time + _spellCooldown;
            EventBus.Raise(new SpellCastEvent(this, SpellMode.Spell));
            return true;
        }

        /// <summary>Сбрасывает откаты (подбор кристалла, убийство, респавн).</summary>
        public void ResetCooldowns()
        {
            _spellReadyAt = 0f;
            _cantripReadyAt = 0f;
        }

        /// <summary>Обрывает идущий эффект (дэш, падение камнем). Зовётся при откате и смене уровня.</summary>
        public virtual void Interrupt() { }

        protected virtual bool CanCastCantrip() => _cantripProjectile;

        /// <summary>Доп. условие заклинания (есть цель, в воздухе). Проверяется до списания маны.</summary>
        protected virtual bool CanCastSpell() => true;

        protected virtual void CastCantrip() => Fire(_cantripProjectile, _cantripSettings);

        protected abstract void CastSpell();

        /// <summary>Выпускает снаряд из точки прицела по направлению взгляда.</summary>
        protected Projectile Fire(Projectile prefab, ProjectileSettings settings) =>
            Fire(prefab, settings, AssistedAim(settings));

        private AimAssist _aimAssist;
        private bool _aimAssistResolved;

        protected Vector3 AssistedAim(ProjectileSettings settings)
        {
            Vector3 forward = System.Aim.forward;
            if (!_aimAssistResolved)
            {
                _aimAssist = System.Owner.GetComponentInChildren<AimAssist>();
                _aimAssistResolved = true;
            }

            return _aimAssist ? _aimAssist.Adjust(System.Aim.position, forward, settings.Speed) : forward;
        }

        /// <summary>Выпускает снаряд из точки прицела в заданном направлении (разброс дробовика и т.п.).</summary>
        protected Projectile Fire(Projectile prefab, ProjectileSettings settings, Vector3 direction)
        {
            if (!prefab) return null;

            Projectile projectile = Instantiate(prefab, System.MuzzlePosition, Quaternion.LookRotation(direction));
            projectile.Launch(settings, direction, System.Owner);
            return projectile;
        }

        private bool Fail(SpellMode mode, SpellFailReason reason)
        {
            EventBus.Raise(new SpellFailedEvent(this, mode, reason));
            return false;
        }

        protected virtual void OnValidate()
        {
            if (string.IsNullOrEmpty(_displayName)) _displayName = GetType().Name;
            if (Application.isPlaying && System) System.RefreshUnlocks();
        }
    }
}
