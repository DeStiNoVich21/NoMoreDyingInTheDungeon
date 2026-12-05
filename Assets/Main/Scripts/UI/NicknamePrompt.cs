using Game.Core;
using Game.Level;
using UnityEngine;
using UnityEngine.UIElements;
using Cursor = UnityEngine.Cursor;

namespace Game.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class NicknamePrompt : MonoBehaviour
    {
        public const string ResourcePath = "UI/NicknamePrompt";
        private const string HiddenClass = "hidden";

        private static NicknamePrompt _instance;

        private UIDocument _document;
        private VisualElement _panel;
        private TextField _field;
        private Label _error;
        private Button _confirm;
        private Movement _player;
        private bool _frozeTime;
        private CursorLockMode _cursorLock;
        private bool _cursorVisible;

        public static bool IsOpen { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
            IsOpen = false;
        }

        public static void ShowIfNeeded()
        {
            if (PlayerName.Has) return;
            if (!_instance)
            {
                var prefab = Resources.Load<NicknamePrompt>(ResourcePath);
                if (!prefab)
                {
                    Debug.LogWarning($"NicknamePrompt: нет префаба Resources/{ResourcePath}. Создай его через Tools/Level/Leaderboard/Create Nickname Prompt Prefab.");
                    return;
                }

                _instance = Instantiate(prefab);
                _instance.name = "[NicknamePrompt]";
                DontDestroyOnLoad(_instance.gameObject);
            }

            _instance.Open();
        }

        private void Awake()
        {
            if (_instance && _instance != this)
            {
                Destroy(gameObject);
                return;
            }

            _instance = this;
            _document = GetComponent<UIDocument>();
        }

        private void OnEnable() => Bind();

        private void OnDisable()
        {
            if (IsOpen) Release();
            Unbind();
        }

        private void OnDestroy()
        {
            if (_instance == this) _instance = null;
        }

        private void Update()
        {
            if (IsOpen && _player) PlayerLock.Lock(_player);
        }

        public void Open()
        {
            Bind();
            if (IsOpen || _panel == null) return;
            IsOpen = true;

            _player = FindAnyObjectByType<Movement>();
            PlayerLock.Lock(_player);
            TimeManager.Freeze();
            _frozeTime = true;
            _cursorLock = Cursor.lockState;
            _cursorVisible = Cursor.visible;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _error.AddToClassList(HiddenClass);
            _field.SetValueWithoutNotify(PlayerName.Get());
            _panel.RemoveFromClassList(HiddenClass);
            _field.schedule.Execute(() => _field.Focus());
        }

        public void Confirm()
        {
            if (!IsOpen) return;
            if (!PlayerName.TrySet(_field.value))
            {
                _error.text = $"Nickname must be {PlayerName.MinLength}-{PlayerName.MaxLength} characters.";
                _error.RemoveFromClassList(HiddenClass);
                _field.Focus();
                return;
            }

            _panel.AddToClassList(HiddenClass);
            Release();
        }

        private void Release()
        {
            IsOpen = false;
            if (_frozeTime)
            {
                _frozeTime = false;
                TimeManager.Unfreeze();
            }

            if (_player)
            {
                PlayerLock.Unlock(_player);
                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
            }
            else
            {
                Cursor.lockState = _cursorLock;
                Cursor.visible = _cursorVisible;
            }
            _player = null;
        }

        private void OnKey(KeyDownEvent evt)
        {
            if (evt.keyCode != KeyCode.Return && evt.keyCode != KeyCode.KeypadEnter) return;
            Confirm();
            evt.StopPropagation();
        }

        private void Bind()
        {
            if (_panel != null || !_document || _document.rootVisualElement == null) return;
            VisualElement root = _document.rootVisualElement;
            root.pickingMode = PickingMode.Ignore;
            _panel = root.Q("nickname-prompt");
            if (_panel == null) return;
            _field = root.Q<TextField>("nickname");
            _error = root.Q<Label>("nickname-error");
            _confirm = root.Q<Button>("nickname-confirm");
            _field.maxLength = PlayerName.MaxLength;
            _confirm.clicked += Confirm;
            _field.RegisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            if (!IsOpen) _panel.AddToClassList(HiddenClass);
        }

        private void Unbind()
        {
            if (_panel == null) return;
            _confirm.clicked -= Confirm;
            _field.UnregisterCallback<KeyDownEvent>(OnKey, TrickleDown.TrickleDown);
            _panel = null;
        }
    }
}
