using System;
using System.Collections;
using System.Collections.Generic;
using Game.UI;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Dice
{
    /// <summary>
    /// Корень сцены кубика. Если сцена загружена со своей физикой, сам симулирует её по реальному времени:
    /// кубики катятся, даже когда мир заморожен. <see cref="Paused"/> замораживает и кубики.
    /// Кидает сколько угодно кубиков за раз: d20 — модель из сцены, d4/d6/d8/d10/d12 строятся кодом.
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

        [Header("Набор кубиков")]
        [SerializeField, Tooltip("Цвет кубиков, построенных кодом (d4–d12).")]
        private Color _dieColor = new(1f, 0.78f, 0.28f);
        [SerializeField] private Color _inkColor = new(0.16f, 0.08f, 0.02f);
        [SerializeField, Tooltip("Площадка в лотке, где появляются кубики (X, Z), от центра лотка.")]
        private Vector2 _spawnArea = new(4.2f, 3.6f);
        [SerializeField, Min(1), Tooltip("Сколько кубиков помещается без уменьшения.")]
        private int _comfortableCount = 4;
        [SerializeField, Tooltip("Набор для проверки из меню компонента (Test Roll) в Play Mode.")]
        private int[] _testRoll = { 20, 20, 12, 10, 8, 6, 4 };

        private PhysicsScene _physics;
        private bool _ownPhysics;
        private float _accumulator;
        private Coroutine _hide;

        private readonly Dictionary<int, GameObject> _templates = new();
        private readonly Dictionary<int, List<DiceRoller>> _pool = new();
        private readonly List<DiceRoller> _active = new();
        private readonly Dictionary<DiceRoller, int> _slots = new();
        private Material _dieMaterial;
        private Vector3 _d20Scale;
        private float _d20Radius = 0.5f;
        private Vector3 _d20Origin;
        private int _layer;

        private int[] _results;
        private int _pending;
        private Action<int[]> _completed;

        public static DiceStage Instance { get; private set; }

        /// <summary>Замораживает кубики (пауза меню). Симуляция и таймеры стоят.</summary>
        public bool Paused { get; set; }

        public bool IsRolling => _pending > 0;

        /// <summary>Бросок закончился: значение первого кубика. Для бросков набором — см. RollMany.</summary>
        public event Action<int> OnComplete;

        /// <summary>Бросок набора закончился: значения в порядке запроса.</summary>
        public event Action<int[]> OnCompleteMany;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics() => Instance = null;

        private void Awake()
        {
            Instance = this;
            _physics = gameObject.scene.GetPhysicsScene();
            _ownPhysics = _physics != Physics.defaultPhysicsScene;
            _layer = _die.gameObject.layer;
            _d20Scale = _die.transform.localScale;
            _d20Origin = _die.transform.position;
            if (_die.TryGetComponent(out Renderer renderer)) _d20Radius = renderer.bounds.extents.magnitude / Mathf.Sqrt(3f);
            Register(_die, 20);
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
            if (_dieMaterial) Destroy(_dieMaterial);
            if (Instance == this) Instance = null;
        }

        private void Update()
        {
            if (!_ownPhysics || Paused) return;

            float step = 1f / _physicsRate;
            _accumulator = Mathf.Min(_accumulator + Time.unscaledDeltaTime, 0.25f);
            while (_accumulator >= step)
            {
                _physics.Simulate(step);
                foreach (DiceRoller roller in _active) roller.Step(step);
                _accumulator -= step;
            }
        }

        /// <summary>Бросает один d20. Результат придёт в <see cref="OnComplete"/>. False — кубики ещё катятся.</summary>
        public bool Roll() => RollMany(new[] { 20 });

        /// <summary>
        /// Бросает набор кубиков за раз (любое количество, грани 4/6/8/10/12/20).
        /// <paramref name="completed"/> получит значения в том же порядке. False — прошлый бросок ещё катится.
        /// </summary>
        public bool RollMany(IReadOnlyList<int> sides, Action<int[]> completed = null)
        {
            if (IsRolling || sides == null || sides.Count == 0) return false;

            if (_hide != null) StopCoroutine(_hide);
            _hide = null;
            ReleaseAll();

            int count = sides.Count;
            _results = new int[count];
            _pending = count;
            _completed = completed;

            float shrink = count <= _comfortableCount ? 1f : Mathf.Clamp(Mathf.Sqrt((float)_comfortableCount / count), 0.35f, 1f);
            List<Vector3> spots = Layout(count);
            for (int i = 0; i < count; i++)
            {
                DiceRoller roller = Take(sides[i]);
                _slots[roller] = i;
                roller.transform.localScale = ScaleFor(sides[i]) * shrink;
                roller.gameObject.SetActive(true);
                roller.ManualStepping = _ownPhysics;
                roller.SetOrigin(spots[i]);
                _active.Add(roller);
            }

            SetVisible(true);
            foreach (DiceRoller roller in _active) roller.Roll();
            return true;
        }

        [ContextMenu("Test Roll")]
        private void TestRoll() => RollMany(_testRoll, values => Debug.Log("Dice: " + string.Join(", ", values), this));

        private void OnDieRolled(DiceRoller roller, int value)
        {
            if (_pending <= 0 || !_slots.TryGetValue(roller, out int slot) || slot < 0 || slot >= _results.Length) return;
            _slots[roller] = -1;
            _results[slot] = value;
            if (--_pending > 0) return;

            int[] results = _results;
            DiceView.Current?.ShowText(results.Length == 1 ? results[0].ToString() : string.Join("  ", results));
            Action<int[]> completed = _completed;
            _completed = null;
            completed?.Invoke(results);
            OnCompleteMany?.Invoke(results);
            OnComplete?.Invoke(results[0]);
            _hide = StartCoroutine(HideLater());
        }

        private DiceRoller Take(int sides)
        {
            if (sides != 20 && !DieFactory.Supports(sides)) sides = 20;
            if (!_pool.TryGetValue(sides, out List<DiceRoller> list))
            {
                list = new List<DiceRoller>();
                _pool[sides] = list;
            }

            foreach (DiceRoller free in list)
                if (!_active.Contains(free)) return free;

            GameObject template = sides == 20 ? _die.gameObject : Template(sides);
            GameObject copy = Instantiate(template, transform);
            copy.name = $"d{sides}";
            var roller = copy.GetComponent<DiceRoller>();
            Register(roller, sides);
            return roller;
        }

        private void Register(DiceRoller roller, int sides)
        {
            if (!_pool.TryGetValue(sides, out List<DiceRoller> list))
            {
                list = new List<DiceRoller>();
                _pool[sides] = list;
            }
            if (list.Contains(roller)) return;
            list.Add(roller);
            _slots[roller] = -1;
            roller.Rolled += value => OnDieRolled(roller, value);
        }

        private GameObject Template(int sides)
        {
            if (_templates.TryGetValue(sides, out GameObject template)) return template;
            _dieMaterial ??= CreateMaterial();
            template = DieFactory.Create(sides, transform, _layer, _dieMaterial, _inkColor, _die.GetComponent<Rigidbody>());
            template.SetActive(false);
            _templates[sides] = template;
            return template;
        }

        private Material CreateMaterial()
        {
            Material source = _die.TryGetComponent(out Renderer renderer) ? renderer.sharedMaterial : null;
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            var material = shader ? new Material(shader) : new Material(source);
            material.SetColor("_BaseColor", _dieColor);
            material.color = _dieColor;
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.55f);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", 0.25f);
            return material;
        }

        private Vector3 ScaleFor(int sides)
        {
            if (sides == 20 || !DieFactory.Supports(sides)) return _d20Scale;
            float factor = sides switch { 4 => 1.25f, 6 => 0.95f, _ => 1.05f };
            return Vector3.one * (_d20Radius * factor);
        }

        private List<Vector3> Layout(int count)
        {
            var spots = new List<Vector3>(count);
            int columns = Mathf.CeilToInt(Mathf.Sqrt(count));
            int rows = Mathf.CeilToInt((float)count / columns);
            float cellX = _spawnArea.x / columns;
            float cellZ = _spawnArea.y / rows;
            Vector3 center = new(transform.position.x, _d20Origin.y, transform.position.z);
            for (int i = 0; i < count; i++)
            {
                int column = i % columns;
                int row = i / columns;
                float x = (column + 0.5f) * cellX - _spawnArea.x * 0.5f + UnityEngine.Random.Range(-0.2f, 0.2f) * cellX;
                float z = (row + 0.5f) * cellZ - _spawnArea.y * 0.5f + UnityEngine.Random.Range(-0.2f, 0.2f) * cellZ;
                float y = UnityEngine.Random.Range(0f, 0.4f) + (count > 1 ? (i % 3) * 0.25f : 0f);
                spots.Add(count == 1 ? _d20Origin : center + new Vector3(x, y, z));
            }
            return spots;
        }

        private void ReleaseAll()
        {
            foreach (DiceRoller roller in _active)
            {
                if (!roller) continue;
                _slots[roller] = -1;
                if (roller != _die) roller.gameObject.SetActive(false);
            }
            _active.Clear();
            _die.gameObject.SetActive(false);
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
