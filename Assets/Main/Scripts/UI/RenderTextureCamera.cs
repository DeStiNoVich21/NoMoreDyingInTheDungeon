using UnityEngine;
using UnityEngine.UI;

namespace Game.UI
{
    /// <summary>
    /// Рендерит камеру в RenderTexture, созданную в памяти, и показывает её в RawImage на канвасе.
    /// Текстура создаётся при включении, освобождается при выключении и пересоздаётся, если RawImage сменил размер.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class RenderTextureCamera : MonoBehaviour
    {
        public enum Msaa { None = 1, X2 = 2, X4 = 4, X8 = 8 }

        [SerializeField, Tooltip("Куда выводить картинку камеры.")]
        private RawImage _target;

        [Header("Размер")]
        [SerializeField, Tooltip("Брать размер текстуры из размера RawImage на экране.")]
        private bool _matchTargetSize = true;
        [SerializeField, Range(0.1f, 2f), Tooltip("Множитель разрешения относительно RawImage. Меньше 1 — пикселизация и экономия.")]
        private float _resolutionScale = 1f;
        [SerializeField, Tooltip("Фиксированный размер, если не берём его из RawImage.")]
        private Vector2Int _fixedSize = new(512, 512);

        [Header("Картинка")]
        [SerializeField, Tooltip("Прозрачный фон: на канвасе видно только то, что сняла камера.")]
        private bool _transparentBackground = true;
        [SerializeField] private Msaa _antiAliasing = Msaa.X4;
        [SerializeField] private FilterMode _filterMode = FilterMode.Bilinear;

        private const int MinSize = 16;

        private Camera _camera;
        private Vector2Int _currentSize;

        /// <summary>Текущая текстура; null, пока компонент выключен.</summary>
        public RenderTexture Texture { get; private set; }

        public RawImage Target => _target;

        private void Awake()
        {
            _camera = GetComponent<Camera>();
            if (_transparentBackground)
            {
                _camera.clearFlags = CameraClearFlags.SolidColor;
                Color background = _camera.backgroundColor;
                background.a = 0f;
                _camera.backgroundColor = background;
            }
        }

        private void OnEnable() => Create(GetDesiredSize());

        private void OnDisable() => Release();

        private void LateUpdate()
        {
            // Канвас мог ещё не посчитать layout в первом кадре или окно поменяло размер.
            if (!_matchTargetSize) return;
            Vector2Int size = GetDesiredSize();
            if (size != _currentSize)
                Create(size);
        }

        /// <summary>Меняет RawImage, в который выводится картинка (например, при загрузке уровня с другим HUD).</summary>
        public void SetTarget(RawImage target)
        {
            if (_target && _target.texture == Texture)
                _target.texture = null;

            _target = target;
            if (isActiveAndEnabled)
                Create(GetDesiredSize());
        }

        private Vector2Int GetDesiredSize()
        {
            if (!_matchTargetSize || !_target)
                return new Vector2Int(Mathf.Max(MinSize, _fixedSize.x), Mathf.Max(MinSize, _fixedSize.y));

            Canvas canvas = _target.canvas;
            float pixelsPerUnit = canvas ? canvas.rootCanvas.scaleFactor : 1f;
            Vector2 size = _target.rectTransform.rect.size * (pixelsPerUnit * _resolutionScale);
            return new Vector2Int(Mathf.Max(MinSize, Mathf.RoundToInt(size.x)), Mathf.Max(MinSize, Mathf.RoundToInt(size.y)));
        }

        private void Create(Vector2Int size)
        {
            Release();

            Texture = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32)
            {
                name = $"{name} RT",
                antiAliasing = (int)_antiAliasing,
                filterMode = _filterMode,
                useMipMap = false,
            };
            Texture.Create();
            _currentSize = size;

            _camera.targetTexture = Texture;
            if (_target) _target.texture = Texture;
        }

        private void Release()
        {
            if (!Texture) return;

            if (_camera && _camera.targetTexture == Texture) _camera.targetTexture = null;
            if (_target && _target.texture == Texture) _target.texture = null;

            Texture.Release();
            Destroy(Texture);
            Texture = null;
        }
    }
}
