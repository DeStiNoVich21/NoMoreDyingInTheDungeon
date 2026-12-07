using System;
using System.Collections;
using Game.Audio;
using Game.Core;
using Game.Gameplay.Rollback;
using Game.UI;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Game.Level
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class LevelCountdown : MonoBehaviour
    {
        private const string HiddenClass = "hidden";
        private const string GoClass = "countdown__text--go";

        [Header("Запуск")]
        [SerializeField, Tooltip("Запустить отсчёт сам при старте сцены. Иначе — вызвать StartCountdown().")]
        private bool _playOnAwake = true;
        [SerializeField, Tooltip("Игрок. Пусто — найдётся на сцене.")]
        private Movement _player;
        [SerializeField, Tooltip("Таймер уровня. Пусто — возьмётся с игрока.")]
        private LevelTimer _timer;

        [Header("Отсчёт")]
        [SerializeField, Min(1), Tooltip("С какого числа считать.")]
        private int _from = 3;
        [SerializeField, Min(0.1f), Tooltip("Сколько секунд реального времени висит одна цифра.")]
        private float _stepTime = 0.8f;
        [SerializeField, Tooltip("Надпись после отсчёта.")]
        private string _goText = "RUN!!!";
        [SerializeField, Min(0f), Tooltip("Сколько секунд надпись старта остаётся на экране. Игрок уже может бежать.")]
        private float _goHold = 0.8f;

        [Header("Анимация")]
        [SerializeField, Min(1f), Tooltip("Во сколько раз цифра больше в момент появления.")]
        private float _popScale = 1.8f;
        [SerializeField, Range(0.05f, 0.9f), Tooltip("Какую долю шага цифра сжимается до нормального размера.")]
        private float _popPart = 0.25f;
        [SerializeField, Range(0f, 0.9f), Tooltip("Какую долю шага в конце цифра гаснет.")]
        private float _fadePart = 0.2f;

        [SerializeField, Tooltip("Вызывается в момент старта: игрок может бежать.")]
        private UnityEvent _onGo;

        private UIDocument _document;
        private VisualElement _root;
        private Label _text;
        private Coroutine _routine;
        private bool _locked;
        private bool _waitingAfterRestart;
        private RollbackService _rollback;
        private RestartLeaderboard _restartLeaderboard;

        public bool IsRunning => _routine != null;
        public event Action Go;

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            _player = PlayerLock.Find(_player);
            if (!_timer && _player) _timer = _player.GetComponent<LevelTimer>();
            if (_playOnAwake && _timer) _timer.Hold();
        }

        private void OnEnable()
        {
            Bind();
            Hide();
            _rollback = FindAnyObjectByType<RollbackService>();
            if (_rollback) _rollback.Respawned += OnRespawned;
        }

        private void Start()
        {
            if (!_playOnAwake) return;

            GameBootstrap bootstrap = GameBootstrap.Instance;
            StartCountdown(afterRestart: bootstrap && bootstrap.IsLevelReload);
        }

        private void OnDisable()
        {
            if (_routine != null) StopCoroutine(_routine);
            _routine = null;
            if (_rollback) _rollback.Respawned -= OnRespawned;
            EndRestartWait();
            if (_locked) Release();
            _restartLeaderboard = null;
            _root = null;
            _text = null;
        }

        [ContextMenu("Start Countdown")]
        public void StartCountdown() => StartCountdown(afterRestart: false);

        private void StartCountdown(bool afterRestart)
        {
            if (!isActiveAndEnabled) return;
            if (_routine != null) StopCoroutine(_routine);
            EndRestartWait();
            Bind();
            _routine = StartCoroutine(Run(afterRestart && _restartLeaderboard != null));
        }

        private IEnumerator Run(bool afterRestart)
        {
            _locked = true;
            PlayerLock.Lock(_player);
            if (_timer) _timer.Hold();
            if (afterRestart)
            {
                _waitingAfterRestart = true;
                AudioManager.SetMusicPaused(true);
                TimeManager.Freeze();
            }

            while (NicknamePrompt.IsOpen)
            {
                Hide();
                yield return null;
            }
            if (afterRestart)
            {
                PlayerLock.Lock(_player);
                _restartLeaderboard.Show(gameObject.scene.name);
                do
                {
                    yield return null;
                } while (Keyboard.current?.spaceKey.wasPressedThisFrame != true &&
                         Gamepad.current?.buttonSouth.wasPressedThisFrame != true);

                EndRestartWait();
            }
            else
            {
                PlayerLock.Lock(_player);
                if (_root != null) _root.RemoveFromClassList(HiddenClass);
                _text?.RemoveFromClassList(GoClass);

                for (int number = _from; number > 0; number--)
                    yield return Step(number.ToString(), _stepTime, true);

                _text?.AddToClassList(GoClass);
            }

            Release();
            SignalGo();
            if (!afterRestart)
                yield return Step(_goText, Mathf.Max(_goHold, 0.01f), _goHold > 0f);

            Hide();
            _routine = null;
        }

        private void OnRespawned(DeathContext context)
        {
            if (context.Outcome == RespawnKind.RestartRun) StartCountdown(afterRestart: true);
        }

        private void EndRestartWait()
        {
            if (!_waitingAfterRestart) return;
            _waitingAfterRestart = false;
            _restartLeaderboard?.Close();
            TimeManager.Unfreeze();
            AudioManager.SetMusicPaused(false);
        }

        private void SignalGo()
        {
            if (_timer) _timer.Restart();
            Go?.Invoke();
            _onGo?.Invoke();
        }

        private IEnumerator Step(string text, float duration, bool fade)
        {
            if (_text != null) _text.text = text;
            for (float time = 0f; time < duration; time += Time.unscaledDeltaTime)
            {
                if (_locked) PlayerLock.Lock(_player);
                Animate(time / duration, fade);
                yield return null;
            }
        }

        private void Animate(float progress, bool fade)
        {
            if (_text == null) return;
            float pop = Mathf.Clamp01(progress / _popPart);
            float eased = 1f - (1f - pop) * (1f - pop) * (1f - pop);
            float scale = Mathf.Lerp(_popScale, 1f, eased);
            float alpha = Mathf.Clamp01(progress / (_popPart * 0.5f));
            if (fade && _fadePart > 0f) alpha *= Mathf.Clamp01((1f - progress) / _fadePart);
            _text.style.scale = new Scale(new Vector3(scale, scale, 1f));
            _text.style.opacity = alpha;
        }

        private void Release()
        {
            _locked = false;
            PlayerLock.Unlock(_player);
        }

        private void Bind()
        {
            if (_root != null || !_document) return;
            _root = _document.rootVisualElement?.Q("countdown");
            _text = _root?.Q<Label>("countdown-text");
            VisualElement restart = _document.rootVisualElement?.Q("restart-start");
            if (restart != null) _restartLeaderboard = new RestartLeaderboard(restart);
        }

        private void Hide()
        {
            _root?.AddToClassList(HiddenClass);
        }
    }
}
