using System;
using UnityEngine;
using UnityEngine.UI;

namespace Game.Dice
{
    /// <summary>Окно на HUD, куда выводится камера кубика. DiceStage находит его через <see cref="Current"/>.</summary>
    [RequireComponent(typeof(RawImage), typeof(CanvasGroup))]
    public sealed class DiceView : MonoBehaviour
    {
        [SerializeField, Tooltip("Необязательная подпись результата.")]
        private Text _resultLabel;
        [SerializeField, Min(0f), Tooltip("Длительность появления и исчезновения, сек реального времени.")]
        private float _fadeTime = 0.15f;

        [Header("Спасбросок")]
        [SerializeField] private Color _bonusColor = new(1f, 0.82f, 0.3f);
        [SerializeField] private Color _noBonusColor = new(0.7f, 0.7f, 0.7f, 0.8f);
        [SerializeField] private Color _advantageColor = new(0.55f, 0.9f, 1f);
        [SerializeField] private Color _successColor = new(0.45f, 1f, 0.5f);
        [SerializeField] private Color _failColor = new(1f, 0.35f, 0.3f);
        [SerializeField] private Color _critColor = new(1f, 0.85f, 0.2f);

        private CanvasGroup _group;
        private float _targetAlpha;

        private Text _header;
        private Text _bonus;
        private Text _advantage;
        private Text _verdict;
        private float _bonusShownAt = -10f;
        private float _outcomeAt = -10f;
        private int _saveFrame = -1;
        private bool _hasBonus;
        private Color _verdictColor;

        public static DiceView Current { get; private set; }

        /// <summary>Появилось новое окно (например, HUD заспавнился позже сцены кубика).</summary>
        public static event Action<DiceView> CurrentChanged;

        public RawImage Image { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Current = null;
            CurrentChanged = null;
        }

        private void Awake()
        {
            Image = GetComponent<RawImage>();
            Image.raycastTarget = false;
            _group = GetComponent<CanvasGroup>();
            _group.alpha = 0f;
            _group.blocksRaycasts = false;
            _group.interactable = false;
            BuildSaveLabels();
        }

        private void OnEnable()
        {
            Current = this;
            CurrentChanged?.Invoke(this);
        }

        private void OnDisable()
        {
            if (Current == this) Current = null;
        }

        private void Update()
        {
            // Реальное время: окно должно появляться и при замороженном мире.
            float step = _fadeTime > 0f ? Time.unscaledDeltaTime / _fadeTime : 1f;
            _group.alpha = Mathf.MoveTowards(_group.alpha, _targetAlpha, step);
            AnimateSave();
        }

        public void SetVisible(bool visible)
        {
            _targetAlpha = visible ? 1f : 0f;
            if (visible && _resultLabel) _resultLabel.text = "";
            if (visible && _saveFrame != Time.frameCount) ClearSave();
        }

        public void ShowSave(int dc, int bonus, bool advantage)
        {
            _saveFrame = Time.frameCount;
            _hasBonus = bonus > 0;
            _bonusShownAt = Time.unscaledTime;
            _outcomeAt = -10f;
            SetText(_header, $"SAVING THROW  ·  DC {dc}", Color.white);
            SetText(_bonus, _hasBonus ? $"+{bonus} INSPIRATION" : "NO INSPIRATION", _hasBonus ? _bonusColor : _noBonusColor);
            SetText(_advantage, advantage ? "ADVANTAGE  ·  ROLL 2d20, KEEP BEST" : "", _advantageColor);
            SetText(_verdict, "", Color.white);
        }

        public void ShowOutcome(int roll, int bonus, int total, int dc, bool success, bool critical)
        {
            _outcomeAt = Time.unscaledTime;
            ShowText(bonus != 0 ? $"{roll} <color=#{ColorUtility.ToHtmlStringRGB(_bonusColor)}>{(bonus > 0 ? "+" : "-")} {Mathf.Abs(bonus)}</color> = {total}" : total.ToString());
            _verdictColor = critical ? _critColor : success ? _successColor : _failColor;
            SetText(_verdict, critical ? "CRITICAL!" : success ? $"SUCCESS  ({total} vs DC {dc})" : $"FAIL  ({total} vs DC {dc})", _verdictColor);
        }

        private void ClearSave()
        {
            _hasBonus = false;
            _bonusShownAt = _outcomeAt = -10f;
            SetText(_header, "", Color.white);
            SetText(_bonus, "", Color.white);
            SetText(_advantage, "", Color.white);
            SetText(_verdict, "", Color.white);
        }

        private void AnimateSave()
        {
            float now = Time.unscaledTime;
            if (_bonus && _bonus.text.Length > 0)
            {
                float t = now - _bonusShownAt;
                float pop = t < 0.35f ? 1f + 0.8f * Mathf.Pow(1f - t / 0.35f, 2f) * Mathf.Cos(t * 18f) : 1f;
                float punch = _outcomeAt > 0f ? 1f + 0.35f * Mathf.Exp(-(now - _outcomeAt) * 8f) : 1f;
                _bonus.rectTransform.localScale = Vector3.one * (pop * punch);
                if (_hasBonus)
                {
                    float glow = 0.5f + 0.5f * Mathf.Sin(now * 6f);
                    _bonus.color = Color.Lerp(_bonusColor, Color.white, glow * 0.45f);
                }
            }

            if (_advantage && _advantage.text.Length > 0)
                _advantage.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(now * 9f) * 2.5f);

            if (_verdict && _verdict.text.Length > 0 && _outcomeAt > 0f)
            {
                float t = now - _outcomeAt;
                _verdict.rectTransform.localScale = Vector3.one * (1f + 0.6f * Mathf.Exp(-t * 7f));
                Color c = _verdictColor;
                c.a = Mathf.Clamp01(t * 6f);
                _verdict.color = c;
            }

            if (_resultLabel && _outcomeAt > 0f)
                _resultLabel.rectTransform.localScale = Vector3.one * (1f + 0.4f * Mathf.Exp(-(now - _outcomeAt) * 8f));
            else if (_resultLabel)
                _resultLabel.rectTransform.localScale = Vector3.one;
        }

        private void BuildSaveLabels()
        {
            Font font = _resultLabel ? _resultLabel.font : Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _header = CreateLabel("Save Header", font, 34, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 150f), 60f);
            _bonus = CreateLabel("Save Bonus", font, 58, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 90f), 80f);
            _advantage = CreateLabel("Save Advantage", font, 28, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, 40f), 44f);
            _verdict = CreateLabel("Save Verdict", font, 52, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, -150f), 70f);
            if (_resultLabel) _resultLabel.supportRichText = true;
            ClearSave();
        }

        private Text CreateLabel(string labelName, Font font, int size, Vector2 anchorMin, Vector2 anchorMax, Vector2 position, float height)
        {
            var go = new GameObject(labelName, typeof(RectTransform));
            go.transform.SetParent(transform, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = new Vector2(400f, height);

            var text = go.AddComponent<Text>();
            text.font = font;
            text.fontSize = size;
            text.fontStyle = FontStyle.Bold;
            text.alignment = TextAnchor.MiddleCenter;
            text.horizontalOverflow = HorizontalWrapMode.Overflow;
            text.verticalOverflow = VerticalWrapMode.Overflow;
            text.raycastTarget = false;
            text.supportRichText = true;

            var outline = go.AddComponent<Outline>();
            outline.effectColor = new Color(0f, 0f, 0f, 0.85f);
            outline.effectDistance = new Vector2(2f, -2f);
            return text;
        }

        private static void SetText(Text label, string value, Color color)
        {
            if (!label) return;
            label.text = value;
            label.color = color;
        }

        public void ShowResult(int value) => ShowText(value.ToString());

        public void ShowText(string text)
        {
            if (_resultLabel) _resultLabel.text = text;
        }
    }
}
