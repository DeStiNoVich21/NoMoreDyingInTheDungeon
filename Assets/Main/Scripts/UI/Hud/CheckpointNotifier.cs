using Game.Audio;
using Game.Gameplay.Rollback;
using UnityEngine;
using UnityEngine.UIElements;

namespace Game.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class CheckpointNotifier : RollbackParticipant
    {
        private const string ShownClass = "toast--shown";

        [Header("Звук")]
        [SerializeField, Tooltip("Звук чекпоинта (ангельский хор).")]
        private AudioClip _sound;
        [SerializeField, Range(0f, 1f)] private float _volume = 0.8f;

        [Header("Уведомление")]
        [SerializeField, Tooltip("Текст уведомления внизу экрана.")]
        private string _text = "CHECKPOINT REACHED";
        [SerializeField, Min(0.1f), Tooltip("Сколько секунд уведомление висит на экране.")]
        private float _showTime = 2.2f;
        [SerializeField, Tooltip("Не показывать для стартовой секции: она активируется сама при запуске уровня.")]
        private bool _skipFirstSection = true;

        private UIDocument _document;
        private IVisualElementScheduledItem _hide;

        private void Awake() => _document = GetComponent<UIDocument>();

        public override void OnCheckpointReached(SectionCheckpoint section)
        {
            if (_skipFirstSection && section && section.Index == 0) return;
            Show();
            if (_sound) AudioManager.Instance.PlaySfx(_sound, _volume);
        }

        public override void OnRunRestart() => Hide();

        private void Show()
        {
            VisualElement toast = _document ? _document.rootVisualElement?.Q("checkpoint-toast") : null;
            if (toast == null) return;

            Label label = toast.Q<Label>("checkpoint-text");
            if (label != null) label.text = _text;

            _hide?.Pause();
            toast.RemoveFromClassList(ShownClass);
            toast.schedule.Execute(() => toast.AddToClassList(ShownClass)).StartingIn(16);
            _hide = toast.schedule.Execute(() => toast.RemoveFromClassList(ShownClass));
            _hide.StartingIn((long)(_showTime * 1000f));
        }

        private void Hide()
        {
            _hide?.Pause();
            if (_document) _document.rootVisualElement?.Q("checkpoint-toast")?.RemoveFromClassList(ShownClass);
        }
    }
}
