using System;
using System.Collections;
using Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Dice
{
    /// <summary>
    /// Корень сцены кубика. Если сцена загружена со своей физикой, сам симулирует её по реальному времени:
    /// кубик катится, даже когда мир заморожен. <see cref="Paused"/> замораживает и кубик.
    /// </summary>
    public sealed class DiceStage : MonoBehaviour
    {
        [SerializeField] private DiceRoller _die;
        [SerializeField] private Camera _camera;
        [SerializeField] private RenderTextureCamera _renderTexture;
        [SerializeField, Tooltip("Слой кубика. Остальные камеры его не рендерят.")]
        private LayerMask _diceLayer;
        [SerializeField, Min(10), Tooltip("Шагов физики в секунду.")]
        private int _physicsRate = 60;
        [SerializeField, Min(0f), Tooltip("Сколько секунд показывать результат перед тем, как спрятать окно.")]
        private float _hideDelay = 1.2f;

        private PhysicsScene _physics;
        private bool _ownPhysics;
        private float _accumulator;
        private Coroutine _hide;

        public static DiceStage Instance { get; private set; }

        /// <summary>Замораживает кубик (пауза меню). Симуляция и таймеры стоят.</summary>
        public bool Paused { get; set; }

        public bool IsRolling => _die && _die.IsRolling;

        /// <summary>Бросок закончился: выпавшее значение. Подписывается кто угодно, кубик не знает, зачем его бросали.</summary>
        public event Action<int> OnComplete;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            _physics = gameObject.scene.GetPhysicsScene();
            // Сцена, открытая в редакторе вместе с уровнем, живёт в общей физике — тогда кубик шагает сам.
            _ownPhysics = _physics != Physics.defaultPhysicsScene;
            _die.ManualStepping = _ownPhysics;
            _die.Rolled += OnRolled;
            _camera.enabled = false;
        }

        private void OnEnable()
        {
            DiceView.CurrentChanged += BindView;
            SceneManager.sceneLoaded += OnSceneLoaded;
            HideDiceLayerFromOtherCameras();
            BindView(DiceView.Current);
        }

        private void OnDisable()
        {
            DiceView.CurrentChanged -= BindView;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        private void OnDestroy()
        {
            if (_die) _die.Rolled -= OnRolled;
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_ownPhysics || Paused) return;

            float step = 1f / _physicsRate;
            // Не догоняем больше четверти секунды (после лага или паузы).
            _accumulator = Mathf.Min(_accumulator + Time.unscaledDeltaTime, 0.25f);
            while (_accumulator >= step)
            {
                _physics.Simulate(step);
                _die.Step(step);
                _accumulator -= step;
            }
        }

        /// <summary>Бросает кубик и показывает окно. Результат придёт в <see cref="OnComplete"/>. False — кубик ещё катится.</summary>
        public bool Roll()
        {
            if (IsRolling) return false;

            if (_hide != null) StopCoroutine(_hide);
            SetVisible(true);
            _die.Roll();
            return true;
        }

        private void OnRolled(int value)
        {
            DiceView.Current?.ShowResult(value);
            OnComplete?.Invoke(value);
            _hide = StartCoroutine(HideLater());
        }

        private IEnumerator HideLater()
        {
            for (float t = 0f; t < _hideDelay;)
            {
                if (!Paused) t += Time.unscaledDeltaTime;
                yield return null;
            }

            SetVisible(false);
            _hide = null;
        }

        private void SetVisible(bool visible)
        {
            _camera.enabled = visible;
            DiceView.Current?.SetVisible(visible);
        }

        private void BindView(DiceView view)
        {
            if (view && _renderTexture) _renderTexture.SetTarget(view.Image);
        }

        private void OnSceneLoaded(Scene scene, LoadSceneMode mode) => HideDiceLayerFromOtherCameras();

        private void HideDiceLayerFromOtherCameras()
        {
            foreach (Camera other in Camera.allCameras)
                if (other != _camera)
                    other.cullingMask &= ~_diceLayer.value;
        }
    }
}
