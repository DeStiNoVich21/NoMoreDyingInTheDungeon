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

        private CanvasGroup _group;
        private float _targetAlpha;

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
        }

        public void SetVisible(bool visible)
        {
            _targetAlpha = visible ? 1f : 0f;
            if (visible && _resultLabel) _resultLabel.text = "";
        }

        public void ShowResult(int value) => ShowText(value.ToString());

        public void ShowText(string text)
        {
            if (_resultLabel) _resultLabel.text = text;
        }
    }
}
