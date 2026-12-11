using Game.Audio;
using Game.Spells;
using UnityEngine;

namespace Game.Animations
{
    public sealed class SpellBookAnimator : MonoBehaviour
    {
        [SerializeField] private Animator _animator;
        [SerializeField, Tooltip("Пусто — ищется в родителях.")] private SpellSystem _spells;
        [SerializeField, Tooltip("Материал страницы, на которую подставляется текстура способности.")]
        private Material _pageMaterial;
        [SerializeField, Tooltip("Текстура страницы для каждой способности, по порядку SpellSystem (огонь, ветер, камень, молния). Пусто — страница не меняется.")]
        private Texture[] _pages = new Texture[4];
        [SerializeField, Tooltip("Префикс имён стейтов в контроллере (имена клипов из FBX).")]
        private string _statePrefix = "BookArmature|";

        [Header("Анимации")]
        [SerializeField, Tooltip("Покой: замедленный стейт BookSpeed (без префикса). Крутится по кругу, даже если у клипа выключен Loop Time.")]
        private string _idle = "BookSpeed";
        [SerializeField, Tooltip("Покой книги ускоряется вместе со скоростью игрока (поверх скорости стейта 0.24).")]
        private IdleSpeedScaler _idleSpeed = new();
        [SerializeField, Tooltip("Пусто — ищется в родителях.")] private Movement _movement;
        [SerializeField] private string _flip = "BookPagesFlip";
        [SerializeField, Min(0f)] private float _fade = 0.08f;
        [SerializeField, Range(0f, 1f), Tooltip("На какой доле кручения подменяется текстура страницы.")]
        private float _swapAt = 0.5f;
        [SerializeField, Range(0.1f, 1f), Tooltip("На какой доле кручения книга возвращается в покой.")]
        private float _flipExit = 0.95f;

        [Header("Звук")]
        [SerializeField, Tooltip("2D-звук в момент начала перелистывания при смене заклинания.")]
        private EventSound _pageFlipSound;

        private static readonly int BaseMapId = Shader.PropertyToID("_BaseMap");
        private static readonly int MainTexId = Shader.PropertyToID("_MainTex");
        private static readonly int ParryProgressId = Animator.StringToHash("ParryProgress");

        private Renderer _pageRenderer;
        private int _pageSlot = -1;
        private MaterialPropertyBlock _block;
        private int _idleHash;
        private int _flipHash;
        private int _parryHash;
        private Counterspell _counterspell;
        private AnimatorUpdateMode _previousUpdateMode;
        private bool _parrying;
        private bool _flipping;
        private bool _entered;
        private bool _swapped;
        private int _pendingPage = -1;
        private int _readyFrame = int.MaxValue;

        private void Awake()
        {
            if (!_spells) _spells = GetComponentInParent<SpellSystem>();
            if (!_movement) _movement = GetComponentInParent<Movement>();
            if (!_animator) _animator = GetComponentInChildren<Animator>(true);
            _block = new MaterialPropertyBlock();
            _idleHash = Resolve(_idle);
            _flipHash = Resolve(_flip);
            _counterspell = GetComponentInParent<Counterspell>();
            if (_counterspell) _parryHash = Resolve("BookParry");
            FindPage();
        }

        private void OnEnable()
        {
            if (_spells) _spells.ActiveChanged += OnActiveChanged;
            if (_counterspell) _counterspell.Attempted += OnParryAttempted;
        }

        private void OnDisable()
        {
            if (_spells) _spells.ActiveChanged -= OnActiveChanged;
            if (_counterspell) _counterspell.Attempted -= OnParryAttempted;
            if (_parrying)
            {
                StopParry();
                if (_pendingPage >= 0) SetPage(_pendingPage);
                _pendingPage = -1;
                if (_animator && _idleHash != 0) _animator.Play(_idleHash, 0, 0f);
            }
        }

        private void Start()
        {
            if (_spells) SetPage(_spells.ActiveIndex);
            _readyFrame = Time.frameCount;
        }

        private void OnActiveChanged(BasicSpell spell, int index)
        {
            if (!spell) return;
            if (!_animator || _flipHash == 0 || Time.frameCount <= _readyFrame)
            {
                SetPage(index);
                return;
            }

            _pendingPage = index;
            if (!_parrying) BeginFlip();
        }

        private void BeginFlip()
        {
            _flipping = true;
            _entered = false;
            _swapped = false;
            _animator.CrossFadeInFixedTime(_flipHash, _fade, 0, 0f);
            if (_pageFlipSound != null)
                AudioManager.Instance.Play(_pageFlipSound);
        }

        private void OnParryAttempted()
        {
            if (!_animator || _parryHash == 0) return;

            if (_flipping)
            {
                if (!_swapped) SetPage(_pendingPage);
                _pendingPage = -1;
                _flipping = false;
            }

            if (!_parrying)
            {
                _previousUpdateMode = _animator.updateMode;
                _animator.updateMode = AnimatorUpdateMode.UnscaledTime;
                _parrying = true;
            }

            _idleSpeed.Apply(_animator, 0, _movement);
            _animator.SetFloat(ParryProgressId, 0f);
            _animator.CrossFadeInFixedTime(_parryHash, _fade * 0.5f, 0, 0f);
        }

        private void Update()
        {
            if (!_animator) return;
            if (_parrying)
            {
                float progress = _counterspell ? _counterspell.PresentationProgress : 1f;
                _animator.SetFloat(ParryProgressId, progress);
                if (progress >= 1f)
                {
                    StopParry();
                    if (_pendingPage >= 0) BeginFlip();
                    else if (_idleHash != 0) _animator.CrossFadeInFixedTime(_idleHash, _fade, 0, 0f);
                }
                return;
            }

            _idleSpeed.Apply(_animator, _flipping ? 0 : _idleHash, _movement);
            if (!_flipping) return;

            AnimatorStateInfo info = _animator.GetCurrentAnimatorStateInfo(0);
            bool inFlip = info.shortNameHash == _flipHash || info.fullPathHash == _flipHash;
            if (!inFlip)
            {
                if (_entered && !_animator.IsInTransition(0)) Finish();
                return;
            }

            _entered = true;
            if (!_swapped && info.normalizedTime >= _swapAt)
            {
                _swapped = true;
                SetPage(_pendingPage);
            }

            if (info.normalizedTime >= _flipExit && !_animator.IsInTransition(0)) Finish();
        }

        private void StopParry()
        {
            _parrying = false;
            if (_animator) _animator.updateMode = _previousUpdateMode;
        }

        private void Finish()
        {
            if (!_swapped) SetPage(_pendingPage);
            _flipping = false;
            _pendingPage = -1;
            if (_idleHash != 0) _animator.CrossFadeInFixedTime(_idleHash, _fade, 0);
        }

        private void SetPage(int index)
        {
            if (!_pageRenderer || _pageSlot < 0 || _pages == null || index < 0 || index >= _pages.Length || !_pages[index]) return;
            _pageRenderer.GetPropertyBlock(_block, _pageSlot);
            _block.SetTexture(BaseMapId, _pages[index]);
            _block.SetTexture(MainTexId, _pages[index]);
            _pageRenderer.SetPropertyBlock(_block, _pageSlot);
        }

        private void FindPage()
        {
            Transform root = _animator ? _animator.transform : transform;
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = r.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material m = materials[i];
                    if (!m || (_pageMaterial ? m != _pageMaterial : !m.name.StartsWith("BookMainPage"))) continue;
                    _pageRenderer = r;
                    _pageSlot = i;
                    return;
                }
            }

            Debug.LogWarning("SpellBookAnimator: не найден рендер со страницей книги.", this);
        }

        private int Resolve(string state)
        {
            if (!_animator || string.IsNullOrEmpty(state)) return 0;
            foreach (string name in new[] { state, _statePrefix + state })
            {
                int hash = Animator.StringToHash(name);
                if (_animator.HasState(0, hash)) return hash;
            }

            Debug.LogWarning($"SpellBookAnimator: в контроллере нет стейта '{state}'.", this);
            return 0;
        }
    }
}
