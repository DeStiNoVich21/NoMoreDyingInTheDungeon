using System;
using UnityEngine;

namespace Game.Style
{
    public enum StyleGesture { None, Taunt, Peace }

    [Serializable]
    internal sealed class StyleGestureSettings
    {
        private const float MinimumTierGap = 0.01f;

        [Header("Накопление")]
        [InspectorName("Минимум удержания, сек")]
        [SerializeField, Min(0f), Tooltip("Непрерывное удержание перед началом роста. До этого уворот тоже не даёт заряд.")]
        private float _minimumHold = 0.45f;
        [InspectorName("Темп провокации F")]
        [SerializeField, Min(0f), Tooltip("x1 — обычный темп, x2 — вдвое быстрее после минимального удержания. 0 отключает рост от времени.")]
        private float _tauntChargeRate = 0.4f;
        [InspectorName("Темп знака мира G")]
        [SerializeField, Min(0f), Tooltip("Темп роста жеста G после минимального удержания. 0 отключает рост от времени.")]
        private float _peaceChargeRate = 0.4f;

        [Header("Ступени")]
        [InspectorName("Порог первой ступени, сек")]
        [SerializeField, Min(0f), Tooltip("Полное время удержания при темпе x1, включая минимум удержания.")]
        private float _firstTierTime = 1f;
        [InspectorName("Множитель первой ступени")]
        [SerializeField, Min(1f)] private float _firstTierValue = 1.2f;
        [InspectorName("Порог второй ступени, сек")]
        [SerializeField, Min(0f)] private float _secondTierTime = 2f;
        [InspectorName("Множитель второй ступени")]
        [SerializeField, Min(1f)] private float _secondTierValue = 1.5f;
        [InspectorName("Порог третьей ступени, сек")]
        [SerializeField, Min(0f)] private float _thirdTierTime = 3f;
        [InspectorName("Максимальный множитель")]
        [SerializeField, Min(1f)] private float _thirdTierValue = 2f;

        [Header("Уворот с F")]
        [InspectorName("Поднять на ступень")]
        [SerializeField, Tooltip("Рывок или подкат в опасности сразу поднимает на следующую ступень. Если выключено, прибавляется указанный заряд.")]
        private bool _dodgeRaisesTier;
        [InspectorName("Добавочный заряд, сек")]
        [SerializeField, Min(0f), Tooltip("Сколько секунд заряда прибавляет уворот, если подъём на ступень выключен. 0 отключает заряд от уворота.")]
        private float _dodgeCharge = 0.2f;

        [Header("Удержание бонуса")]
        [InspectorName("Длительность после отпускания, сек")]
        [SerializeField, Min(0f)] private float _activeDuration = 3.5f;
        [InspectorName("Затухание полного заряда, сек")]
        [SerializeField, Min(0f), Tooltip("Время спада от максимума до x1.0. Частичный заряд убывает быстрее. 0 — мгновенный сброс.")]
        private float _fadeDuration = 1f;
        [InspectorName("Действия продлевают бонус")]
        [SerializeField, Tooltip("Подходящее действие возвращает таймер удержания бонуса к полной длительности.")]
        private bool _refreshOnAction = true;

        public float MinimumHold => Mathf.Max(0f, _minimumHold);
        public float FirstCharge => Mathf.Max(MinimumTierGap, _firstTierTime - MinimumHold);
        public float SecondCharge => Mathf.Max(FirstCharge + MinimumTierGap, _secondTierTime - MinimumHold);
        public float MaxCharge => Mathf.Max(SecondCharge + MinimumTierGap, _thirdTierTime - MinimumHold);
        public float FirstValue => Mathf.Max(1f, _firstTierValue);
        public float SecondValue => Mathf.Max(FirstValue, _secondTierValue);
        public float MaxValue => Mathf.Max(SecondValue, _thirdTierValue);
        public bool DodgeRaisesTier => _dodgeRaisesTier;
        public float DodgeCharge => Mathf.Max(0f, _dodgeCharge);
        public float ActiveDuration => Mathf.Max(0f, _activeDuration);
        public float FadeDuration => Mathf.Max(0f, _fadeDuration);
        public bool RefreshOnAction => _refreshOnAction;

        public float ChargeRate(StyleGesture gesture) =>
            Mathf.Max(0f, gesture == StyleGesture.Taunt ? _tauntChargeRate : _peaceChargeRate);
    }

    internal sealed class StyleGestureMultiplier
    {
        private readonly StyleGestureSettings _settings;

        public StyleGestureMultiplier(StyleGestureSettings settings) => _settings = settings;


        private StyleGesture _held;
        private float _holdTime;
        private float _charge;
        private float _activeTimer;

        public StyleGesture ActiveGesture { get; private set; }
        public int Tier => _charge >= _settings.MaxCharge ? 3 :
            _charge >= _settings.SecondCharge ? 2 : _charge >= _settings.FirstCharge ? 1 : 0;

        public float Value
        {
            get
            {
                float first = _settings.FirstCharge;
                float second = _settings.SecondCharge;
                if (_charge <= first)
                    return Mathf.Lerp(1f, _settings.FirstValue, _charge / first);
                if (_charge <= second)
                    return Mathf.Lerp(_settings.FirstValue, _settings.SecondValue, (_charge - first) / (second - first));

                return Mathf.Lerp(_settings.SecondValue, _settings.MaxValue,
                    (_charge - second) / (_settings.MaxCharge - second));
            }
        }

        public void Tick(StyleGesture held, bool threatened, float dt)
        {
            if (_held != held)
            {
                _held = held;
                _holdTime = 0f;
            }

            float previousHold = _holdTime;
            if (held != StyleGesture.None) _holdTime += dt;
            bool canCharge = held == (threatened ? StyleGesture.Taunt : StyleGesture.Peace);
            float rate = _settings.ChargeRate(held);
            float minimumHold = _settings.MinimumHold;
            if (canCharge && rate > 0f && _holdTime > minimumHold)
            {
                float elapsed = _holdTime - Mathf.Max(previousHold, minimumHold);
                if (elapsed > 0f)
                {
                    Select(held);
                    _charge = Mathf.Min(_settings.MaxCharge, _charge + elapsed * rate);
                    _activeTimer = _settings.ActiveDuration;
                }
                return;
            }

            TickExpiry(dt);
        }

        public void BoostDodge(StyleGesture held, bool threatened)
        {
            if (held != StyleGesture.Taunt || _held != held ||
                _holdTime < _settings.MinimumHold || !threatened) return;
            if (!_settings.DodgeRaisesTier && _settings.DodgeCharge <= 0f) return;

            Select(held);
            _charge = _settings.DodgeRaisesTier
                ? Tier switch { 0 => _settings.FirstCharge, 1 => _settings.SecondCharge, _ => _settings.MaxCharge }
                : Mathf.Min(_settings.MaxCharge, _charge + _settings.DodgeCharge);
            _activeTimer = _settings.ActiveDuration;
        }

        public float Apply(bool combat, bool kill, bool threatened, bool refresh)
        {
            bool eligible = ActiveGesture switch
            {
                StyleGesture.Taunt => kill || threatened,
                StyleGesture.Peace => !combat && !threatened,
                _ => false
            };
            if (!eligible || _charge <= 0f) return 1f;
            if (refresh && _settings.RefreshOnAction) _activeTimer = _settings.ActiveDuration;
            return Value;
        }

        public void Reset()
        {
            _held = ActiveGesture = StyleGesture.None;
            _holdTime = _charge = _activeTimer = 0f;
        }

        private void Select(StyleGesture gesture)
        {
            if (ActiveGesture == gesture) return;
            ActiveGesture = gesture;
            _charge = 0f;
        }

        private void TickExpiry(float dt)
        {
            if (_charge <= 0f) return;
            float fadeTime = Mathf.Max(0f, dt - _activeTimer);
            _activeTimer = Mathf.Max(0f, _activeTimer - dt);
            if (fadeTime <= 0f) return;
            float fadeDuration = _settings.FadeDuration;
            _charge = fadeDuration > 0f ? Mathf.Max(0f, _charge - fadeTime * _settings.MaxCharge / fadeDuration) : 0f;
            if (_charge <= 0f) ActiveGesture = StyleGesture.None;
        }
    }
}
