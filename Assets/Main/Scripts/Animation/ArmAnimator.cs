using System;
using Game.Combat;
using Game.Core;
using Game.Style;
using Game.Spells;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Game.Animations
{
    public sealed class ArmAnimator : MonoBehaviour
    {
        [Serializable]
        private struct SpellClip
        {
            public DamageType Element;
            public string State;

            public SpellClip(DamageType element, string state)
            {
                Element = element;
                State = state;
            }
        }

        [Serializable]
        private struct Emote
        {
            public string State;
            public InputAction Key;
            [Tooltip("Сыграть один раз по нажатию. Выключено — играет, пока клавиша зажата.")]
            public bool TapOnly;
            [Range(0f, 1f), Tooltip("Доля клипа, на которой поза замирает, пока клавиша зажата. После отпускания доигрывается конец клипа. 0 — без паузы: клип стоит на последнем кадре (или крутится, если включён Loop Time) и обрывается при отпускании.")]
            public float HoldAt;

            public Emote(string state, string binding, float holdAt = 0f)
            {
                State = state;
                Key = new InputAction(state, InputActionType.Button, binding);
                TapOnly = false;
                HoldAt = holdAt;
            }
        }

        [SerializeField] private Animator _animator;
        [SerializeField, Tooltip("Пусто — ищется в родителях.")] private Movement _movement;
        [SerializeField, Tooltip("Пусто — ищется в родителях.")] private SpellSystem _spells;
        [SerializeField, Tooltip("Префикс имён стейтов в контроллере (имена клипов из FBX).")]
        private string _statePrefix = "ArmArmature|";

        [Header("Передвижение")]
        [SerializeField] private string _idle = "ArmIdle";
        [SerializeField, Tooltip("Рука вниз — только пока идёт падение камнем. Обычное падение без анимации.")]
        private string _fall = "ArmDown";
        [SerializeField, Min(0f)] private float _locomotionFade = 0.15f;
        [SerializeField, Tooltip("Покой руки ускоряется вместе со скоростью игрока.")]
        private IdleSpeedScaler _idleSpeed = new();

        [Header("Дэш")]
        [SerializeField, Tooltip("Анимация на время дэша ветром.")] private string _dash = "ArmSprint";
        [SerializeField, Min(0f), Tooltip("Минимум, сколько держать анимацию дэша, сек: сам дэш короткий.")]
        private float _dashMinTime = 0.35f;

        [Header("Каст")]
        [SerializeField, Tooltip("Выстрелы заговорами по очереди, у всех стихий общие.")]
        private string[] _cantripShots = { "ArmShoot1", "ArmShoot2", "ArmShoot3" };
        [SerializeField, Tooltip("Анимация заклинания по стихии. Стихии нет в списке — играет очередной выстрел.")]
        private SpellClip[] _spellClips = { new(DamageType.Lightning, "ArmLightning") };
        [SerializeField, Min(0f)] private float _actionFade = 0.04f;
        [SerializeField, Range(0.1f, 1f), Tooltip("На какой доле клипа разовая анимация отдаёт руку обратно передвижению.")]
        private float _actionExit = 0.9f;

        [Header("Эмоции")]
        [SerializeField] private Emote[] _emotes =
        {
            new("ArmPeaceSign", "<Keyboard>/g", 0.6f),
            new("ArmStrongestSpell", "<Keyboard>/f", 0.35f),
        };
        [SerializeField, Tooltip("Каст прерывает эмоцию. Выключить — эмоция доигрывается, каст без анимации.")]
        private bool _castInterruptsEmote = true;

        private AnimationRules _rules;
        private string _current;
        private string _action;
        private bool _actionIsEmote;
        private bool _actionEntered;
        private Func<bool> _holdWhile;
        private bool _holdLoop;
        private float _holdAt;
        private int _shotIndex;
        private WindSpell _wind;
        private StoneSpell _stone;
        private float _dashUntil;
        private Emote? _heldGesture;

        public StyleGesture HeldStyleGesture => !_movement || _movement.Frozen ||
            _heldGesture is not Emote emote || !emote.Key.IsPressed() ? StyleGesture.None : GestureFor(emote.State);

        public bool IsActing => _action != null;
        public bool IsShowingStyleGesture => isActiveAndEnabled && _actionIsEmote &&
            GestureFor(_action) != StyleGesture.None;
        public event Action<string> StateChanged;
        public event Action<SpellCastEvent> SpellAnimationStarted;

        private void Awake()
        {
            if (!_animator) _animator = GetComponentInChildren<Animator>();
            if (!_movement) _movement = GetComponentInParent<Movement>();
            if (!_spells) _spells = GetComponentInParent<SpellSystem>();

            _rules = new AnimationRules(Play)
                .Hold(() => !_movement || _movement.Frozen)
                .CrossFade(_dash, _actionFade, IsDashing)
                .CrossFade(_fall, _actionFade, IsStoneFalling)
                .Hold(() => _action != null)
                .CrossFade(_idle, _locomotionFade, null);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SpellCastEvent>(OnCast);
            foreach (Emote emote in _emotes)
            {
                if (emote.Key == null) continue;
                emote.Key.performed += OnEmoteKey;
                emote.Key.Enable();
            }
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SpellCastEvent>(OnCast);
            if (_heldGesture.HasValue) StopAction();
            _heldGesture = null;
            foreach (Emote emote in _emotes)
            {
                if (emote.Key == null) continue;
                emote.Key.performed -= OnEmoteKey;
                emote.Key.Disable();
            }
        }

        private void Update()
        {
            if (!_animator) return;
            TrackAction();
            ResumeGesture();
            _rules.Tick();
            _idleSpeed.Apply(_animator, Hash(_idle), _movement);
        }

        public void PlayHeld(string state, Func<bool> holdWhile, bool loop = true, bool emote = false, float holdAt = 0f)
        {
            if (!TryPlayAction(state, emote)) return;
            HoldAction(holdWhile, loop, holdAt);
        }

        private void HoldAction(Func<bool> holdWhile, bool loop, float holdAt)
        {
            _holdWhile = holdWhile;
            _holdLoop = loop;
            _holdAt = holdAt;
        }

        public void PlayAction(string state, bool emote = false) => TryPlayAction(state, emote);

        private bool TryPlayAction(string state, bool emote)
        {
            if (string.IsNullOrEmpty(state) || !_animator || IsDashing() || IsStoneFalling()) return false;
            int hash = Hash(state);
            if (!_animator.HasState(0, hash))
            {
                Debug.LogWarning($"ArmAnimator: в контроллере нет стейта '{_statePrefix}{state}'.", this);
                return false;
            }

            _action = state;
            _actionIsEmote = emote;
            _actionEntered = false;
            _holdWhile = null;
            _holdAt = 0f;
            _animator.CrossFadeInFixedTime(hash, _actionFade, 0, 0f);
            SetCurrent(state);
            return true;
        }

        public void PlayEmote(int index)
        {
            if (index < 0 || index >= _emotes.Length) return;
            if (_action != null && !_actionIsEmote) return;
            if (_movement && _movement.Frozen) return;
            Emote emote = _emotes[index];
            if (emote.TapOnly || emote.Key == null) PlayAction(emote.State, true);
            else if (TryPlayAction(emote.State, emote: true))
            {
                HoldAction(emote.Key.IsPressed, false, emote.HoldAt);
                if (GestureFor(emote.State) != StyleGesture.None) _heldGesture = emote;
            }
        }

        private static StyleGesture GestureFor(string state) => state switch
        {
            "ArmStrongestSpell" => StyleGesture.Taunt,
            "ArmPeaceSign" => StyleGesture.Peace,
            _ => StyleGesture.None
        };

        private void ResumeGesture()
        {
            if (_heldGesture is not Emote emote) return;
            if (HeldStyleGesture == StyleGesture.None)
            {
                _heldGesture = null;
                return;
            }

            if (_action == null) PlayHeld(emote.State, emote.Key.IsPressed, false, true, emote.HoldAt);
        }

        internal bool BreakStyleGesture()
        {
            if (HeldStyleGesture == StyleGesture.None) return false;
            _heldGesture = null;
            if (_actionIsEmote && GestureFor(_action) != StyleGesture.None)
            {
                StopAction();
                int idle = Hash(_idle);
                if (_animator && _animator.HasState(0, idle))
                {
                    _animator.Play(idle, 0, 0f);
                    SetCurrent(_idle);
                }
            }
            return true;
        }

        public void StopAction()
        {
            _action = null;
            _holdWhile = null;
            _holdAt = 0f;
        }

        private void OnCast(SpellCastEvent evt)
        {
            if (!_spells || evt.Spell == null || Array.IndexOf(_spells.Spells, evt.Spell) < 0) return;
            if (evt.Mode == SpellMode.Spell && evt.Spell is WindSpell wind)
            {
                _wind = wind;
                _dashUntil = Time.time + _dashMinTime;
                StopAction();
                Play(_dash, _actionFade);
                if (_current == _dash) SpellAnimationStarted?.Invoke(evt);
                return;
            }

            if (evt.Mode == SpellMode.Spell && evt.Spell is StoneSpell stone)
            {
                _stone = stone;
                StopAction();
                Play(_fall, _actionFade);
                if (_current == _fall) SpellAnimationStarted?.Invoke(evt);
                return;
            }

            if (_action != null && _actionIsEmote && !_castInterruptsEmote) return;

            string state = evt.Mode == SpellMode.Spell ? SpellState(evt.Spell.Element) : null;
            if (TryPlayAction(state ?? NextShot(), emote: false)) SpellAnimationStarted?.Invoke(evt);
        }

        private void OnEmoteKey(InputAction.CallbackContext context)
        {
            for (int i = 0; i < _emotes.Length; i++)
                if (_emotes[i].Key == context.action)
                {
                    PlayEmote(i);
                    return;
                }
        }

        private void TrackAction()
        {
            if (_action == null) return;

            bool holding = _holdWhile != null && _holdWhile();
            if (holding && _movement && _movement.Frozen)
            {
                StopAction();
                return;
            }

            if (_holdWhile != null && !holding)
            {
                if (_holdAt <= 0f)
                {
                    StopAction();
                    return;
                }
                _holdWhile = null;
                _holdAt = 0f;
            }

            AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
            int hash = Hash(_action);
            bool inAction = info.shortNameHash == hash || info.fullPathHash == hash;
            if (!inAction)
            {
                if (_actionEntered && !_animator.IsInTransition(0)) StopAction();
                return;
            }

            _actionEntered = true;
            if (holding && _holdAt > 0f)
            {
                if (info.normalizedTime >= _holdAt) _animator.Play(hash, 0, _holdAt);
                return;
            }

            if (_animator.IsInTransition(0) || info.normalizedTime < (holding ? 1f : _actionExit)) return;

            if (!holding) StopAction();
            else if (_holdLoop && !info.loop) _animator.Play(hash, 0, 0f);
        }

        private string SpellState(DamageType element)
        {
            foreach (SpellClip clip in _spellClips)
                if (clip.Element == element && !string.IsNullOrEmpty(clip.State))
                    return clip.State;
            return null;
        }

        private string NextShot()
        {
            if (_cantripShots == null || _cantripShots.Length == 0) return null;
            string state = _cantripShots[_shotIndex % _cantripShots.Length];
            _shotIndex = (_shotIndex + 1) % _cantripShots.Length;
            return state;
        }

        private void Play(string state, float fade)
        {
            if (state == _current) return;
            int hash = Hash(state);
            if (!_animator.HasState(0, hash)) return;
            _animator.CrossFadeInFixedTime(hash, fade, 0);
            SetCurrent(state);
        }

        private void SetCurrent(string state)
        {
            _current = state;
            StateChanged?.Invoke(state);
        }

        private bool IsStoneFalling() => _stone && _stone.IsStone;

        private bool IsDashing() => Time.time < _dashUntil || (_wind && _wind.IsDashing);

        private int Hash(string state) => Animator.StringToHash(_statePrefix + state);
    }
}
