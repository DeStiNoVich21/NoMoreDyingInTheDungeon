using Game.Combat;
using Game.Core;
using Game.Gameplay.Rollback;
using Game.Level;
using Game.Spells;
using Game.Style;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UIElements;
using TextCoreFontAsset = UnityEngine.TextCore.Text.FontAsset;

namespace Game.UI
{
    [RequireComponent(typeof(UIDocument))]
    public sealed class HudController : MonoBehaviour
    {
        [SerializeField, FormerlySerializedAs("_font"), Tooltip("Крутые подписи: ранг, оценка ГМ, комбо, лента, d20, цифры урона.")]
        private Font _accentFont;
        [SerializeField, Tooltip("Технический текст: таймер, спидометр, мана, меню.")]
        private Font _technicalFont;
        [SerializeField, Min(0.1f), Tooltip("Сколько секунд строка ленты очков висит на экране.")]
        private float _feedLifetime = 1.8f;
        [SerializeField, Min(1)] private int _feedMax = 5;
        [SerializeField, Min(0f), Tooltip("Сколько секунд d20 показывает результат спасброска вместо DC.")]
        private float _throwResultHold = 2.5f;
        [SerializeField, Min(0.1f), Tooltip("Скорость доезда шкалы ранга, долей в секунду.")]
        private float _barSpeed = 2.5f;
        [SerializeField, Min(0.1f), Tooltip("Скорость, на которой спидометр полностью окрашен, м/с.")]
        private float _speedForColor = 26f;
        [SerializeField, Min(1f), Tooltip("Дальность, на которой прицел замечает врага.")]
        private float _aimRange = 80f;
        [SerializeField, Min(0f), Tooltip("Толщина луча прицела: небольшой запас, чтобы не мигал на краю врага.")]
        private float _aimRadius = 0.15f;
        [SerializeField] private LayerMask _aimMask = Physics.DefaultRaycastLayers;

        private UIDocument _document;
        private HealthComponent _health;
        private ManaPool _mana;
        private StyleMeter _style;
        private SavingThrow _save;
        private LevelTimer _timer;
        private LevelFinish _finish;
        private Movement _movement;
        private SpellSystem _spells;
        private Counterspell _counterspell;
        private VisualElement _counterspellFlash;
        private float _startHeight;

        private VisualElement _root;
        private D20Element _d20;
        private Label _d20Value;
        private HeartRowElement _hearts;
        private SkullRowElement _skulls;
        private Label _timerMinutes, _timerSeconds, _timerHundredths;
        private Label _speedValue, _heightValue;
        private Label _scoreValue;
        private int _shownScore = -1;
        private Label _rankDie, _rankLine, _rankAdvantage, _rankInspiration;
        private Label _gestureMultiplier;
        private HudFx _gestureFx;
        private float _gestureBrokenUntil;
        private int _displayedGestureValue = -1;
        private VisualElement _styleBlock;
        private SkewBarElement _rankBar;
        private Label _combo;
        private VisualElement _feed;
        private ManaBarElement _manaBar;
        private DamageNumberLayer _damageNumbers;
        private CrosshairElement _crosshair;
        private static readonly RaycastHit[] AimHits = new RaycastHit[16];
        private Camera _camera;

        private HudFx _rankFx, _lineFx, _comboFx, _d20ValueFx;
        private int _shownCombo, _shownDc = -1, _shownSkulls = -1;
        private int _shownSpeed = int.MinValue, _shownHeight = int.MinValue;
        private int _shownMinutes = -1, _shownSeconds = -1, _shownHundredths = -1;
        private float _resultUntil;
        private bool _started;
        private static readonly string[] AccentElements = { "style", "d20", "damage-numbers", "checkpoint-toast" };
        private static TextCoreFontAsset _accentAsset, _technicalAsset;

        private void Awake()
        {
            _document = GetComponent<UIDocument>();
            _health = GetComponentInParent<HealthComponent>();
            _mana = GetComponentInParent<ManaPool>();
            _style = GetComponentInParent<StyleMeter>();
            _save = GetComponentInParent<SavingThrow>();
            _timer = GetComponentInParent<LevelTimer>();
            _movement = GetComponentInParent<Movement>();
            _spells = GetComponentInParent<SpellSystem>();
            _counterspell = GetComponentInParent<Counterspell>();
            if (_movement) _startHeight = _movement.transform.position.y;
            _camera = _health ? _health.GetComponentInChildren<Camera>() : null;
        }

        private void OnEnable()
        {
            if (_health) _health.OnHealthValueChange += OnHealthChanged;
            if (_mana) _mana.Changed += OnManaChanged;
            if (_style)
            {
                _style.ActionScored += OnActionScored;
                _style.RankChanged += OnRankChanged;
                _style.GestureTierChanged += OnGestureTierChanged;
                _style.GestureBroken += OnGestureBroken;
            }
            if (_save) _save.Resolved += OnThrowResolved;
            EventBus.Subscribe<DamageEvent>(OnDamage);
            EventBus.Subscribe<SpellCastEvent>(OnSpellCast);

            if (_started) Bind();
        }

        private void Start()
        {
            _started = true;
            Bind();
        }

        private void OnDisable()
        {
            if (_health) _health.OnHealthValueChange -= OnHealthChanged;
            if (_mana) _mana.Changed -= OnManaChanged;
            if (_style)
            {
                _style.ActionScored -= OnActionScored;
                _style.RankChanged -= OnRankChanged;
                _style.GestureTierChanged -= OnGestureTierChanged;
                _style.GestureBroken -= OnGestureBroken;
            }
            if (_save) _save.Resolved -= OnThrowResolved;
            EventBus.Unsubscribe<DamageEvent>(OnDamage);
            EventBus.Unsubscribe<SpellCastEvent>(OnSpellCast);
            _damageNumbers?.Clear();
            _root = null;
        }

        private void ApplyFonts()
        {
            StyleFontDefinition technical = ToDefinition(_technicalFont, ref _technicalAsset);
            if (technical.keyword != StyleKeyword.Null) _root.style.unityFontDefinition = technical;

            StyleFontDefinition accent = ToDefinition(_accentFont, ref _accentAsset);
            if (accent.keyword == StyleKeyword.Null) return;
            foreach (string name in AccentElements)
            {
                VisualElement element = _root.Q(name);
                if (element != null) element.style.unityFontDefinition = accent;
            }
        }

        private static StyleFontDefinition ToDefinition(Font font, ref TextCoreFontAsset cache)
        {
            if (!font) return new StyleFontDefinition(StyleKeyword.Null);
            if (!cache || cache.sourceFontFile != font) cache = TextCoreFontAsset.CreateFontAsset(font);
            return cache
                ? new StyleFontDefinition(FontDefinition.FromSDFFont(cache))
                : new StyleFontDefinition(FontDefinition.FromFont(font));
        }

        private void Bind()
        {
            _root = _document.rootVisualElement;
            if (_root == null) return;

            _root.pickingMode = PickingMode.Ignore;
            ApplyFonts();

            _d20 = _root.Q<D20Element>("d20");
            _d20Value = _root.Q<Label>("d20-value");
            _hearts = _root.Q<HeartRowElement>("hearts");
            _skulls = _root.Q<SkullRowElement>("skulls");
            _scoreValue = _root.Q<Label>("run-score-value");
            _shownScore = -1;
            if (!_finish) _finish = FindFirstObjectByType<LevelFinish>();
            _timerMinutes = _root.Q<Label>("timer-min");
            _timerSeconds = _root.Q<Label>("timer-sec");
            _timerHundredths = _root.Q<Label>("timer-cs");
            _speedValue = _root.Q<Label>("speed-value");
            _heightValue = _root.Q<Label>("height-value");
            _rankDie = _root.Q<Label>("rank-die");
            _counterspellFlash = _root.Q("counterspell-flash");
            _gestureMultiplier = _root.Q<Label>("gesture-multiplier");
            _gestureFx = _gestureMultiplier != null ? new HudFx(_gestureMultiplier) : null;
            _displayedGestureValue = -1;
            _rankLine = _root.Q<Label>("rank-line");
            _rankAdvantage = _root.Q<Label>("rank-adv");
            _rankInspiration = _root.Q<Label>("rank-insp");
            _styleBlock = _root.Q("style");
            _rankBar = _root.Q<SkewBarElement>("rank-bar");
            _combo = _root.Q<Label>("combo");
            _feed = _root.Q("feed");
            _manaBar = _root.Q<ManaBarElement>("mana");
            _crosshair = _root.Q<CrosshairElement>("crosshair");
            VisualElement numbers = _root.Q("damage-numbers");
            _damageNumbers = numbers != null ? new DamageNumberLayer(numbers, _camera) : null;

            _rankFx = _rankDie != null ? new HudFx(_rankDie) : null;
            _lineFx = _rankLine != null ? new HudFx(_rankLine) : null;
            _comboFx = _combo != null ? new HudFx(_combo) : null;
            _d20ValueFx = _d20Value != null ? new HudFx(_d20Value) : null;

            _feed?.Clear();
            _shownCombo = 0;
            _shownDc = -1;
            _shownSkulls = -1;
            _shownSpeed = _shownHeight = int.MinValue;
            _shownMinutes = _shownSeconds = _shownHundredths = -1;
            _resultUntil = 0f;

            if (_health) OnHealthChanged(_health.currentHealth, false);
            if (_mana) _manaBar?.SetMana(_mana.Slots, _mana.MaxSlots, _mana.RegenProgress, false);
            if (_style)
            {
                ShowRank(_style.Rank);
                if (_rankBar != null) _rankBar.Value = _style.RankProgress;
            }
            SetCombo(0, false);
            RefreshSave(false);
            RefreshTimer();
            RefreshScore();
        }

        private void Update()
        {
            if (_root == null) return;

            if (_counterspellFlash != null)
                _counterspellFlash.style.opacity = _counterspell ? _counterspell.FlashOpacity : 0f;

            if (_mana) _manaBar?.SetMana(_mana.Slots, _mana.MaxSlots, _mana.RegenProgress, false);

            if (_style)
            {
                if (_rankBar != null)
                    _rankBar.Value = Mathf.MoveTowards(_rankBar.Value, _style.RankProgress, _barSpeed * Time.unscaledDeltaTime);
                SetCombo(_style.Combo, true);
                bool showGesture = RefreshGesture();
                _styleBlock?.EnableInClassList("style--empty", !showGesture && _style.Rank <= 0 && _style.Points <= 0.01f);
            }

            RefreshSave(true);
            RefreshTimer();
            RefreshScore();
            RefreshMeters();
            RefreshCrosshair();
        }

        private void RefreshScore()
        {
            if (_scoreValue == null) return;
            int score = _finish ? _finish.CurrentScore : GoldenEggs.Points;
            if (score == _shownScore) return;
            _shownScore = score;
            _scoreValue.text = score.ToString("N0");
        }

        private void RefreshCrosshair()
        {
            if (_crosshair == null) return;
            _crosshair.SetTarget(AimingAtEnemy());
            _crosshair.Tick(Time.unscaledDeltaTime);
        }

        private bool AimingAtEnemy()
        {
            if (!_camera) return false;
            Transform view = _camera.transform;
            int count = Physics.SphereCastNonAlloc(view.position, _aimRadius, view.forward, AimHits, _aimRange, _aimMask,
                QueryTriggerInteraction.Ignore);
            Transform self = _health ? _health.transform : transform.root;
            float best = float.MaxValue;
            Collider nearest = null;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = AimHits[i];
                if (hit.collider.transform.IsChildOf(self) || hit.distance >= best) continue;
                best = hit.distance;
                nearest = hit.collider;
            }

            return nearest && Damage.TryGetHealth(nearest, out HealthComponent health) && health.IsAlive &&
                   health.Team == Team.Enemy;
        }

        private void OnSpellCast(SpellCastEvent evt)
        {
            if (_crosshair == null || !_spells || System.Array.IndexOf(_spells.Spells, evt.Spell) < 0) return;
            _crosshair.Kick();
        }

        private void RefreshMeters()
        {
            if (!_movement) return;

            float speed = _movement.DisplaySpeed;
            int speedTenths = Mathf.RoundToInt(speed * 10f);
            if (_speedValue != null && speedTenths != _shownSpeed)
            {
                _shownSpeed = speedTenths;
                _speedValue.text = speed.ToString("0.0");
                _speedValue.style.color = Color.Lerp(Color.white, new Color(1f, 0.55f, 0.15f), speed / _speedForColor);
            }

            float height = _movement.transform.position.y - _startHeight;
            int heightTenths = Mathf.RoundToInt(height * 10f);
            if (_heightValue != null && heightTenths != _shownHeight)
            {
                _shownHeight = heightTenths;
                _heightValue.text = height.ToString("0.0");
            }
        }

        private void OnDamage(DamageEvent evt)
        {
            if (_root == null || !evt.Hit.Target || evt.Hit.Target.Team == Team.Player) return;
            _damageNumbers?.Show(evt.Hit);
            if (evt.Hit.AttackerTeam == Team.Player && evt.Hit.DamageDealt > 0f)
                _crosshair?.Hit(evt.Hit.IsLethal);
        }

        private void OnHealthChanged(float current) => OnHealthChanged(current, true);

        private void OnHealthChanged(float current, bool animate)
        {
            if (_root == null || !_health) return;
            _hearts?.SetHealth(current, _health.maxHealth, animate);
        }

        private void OnManaChanged(int slots, int max)
        {
            if (_root == null || !_mana) return;
            _manaBar?.SetMana(slots, max, _mana.RegenProgress, true);
        }

        private bool RefreshGesture()
        {
            if (_gestureMultiplier == null) return false;
            bool broken = Time.unscaledTime < _gestureBrokenUntil;
            int value = broken ? 10 : Mathf.RoundToInt(_style.GestureMultiplier * 10f);
            bool visible = broken || value > 10;
            _gestureMultiplier.EnableInClassList("style__gesture--hidden", !visible);
            if (!visible) return false;

            if (_displayedGestureValue != value)
            {
                _displayedGestureValue = value;
                _gestureMultiplier.text = $"x{value / 10}.{value % 10}";
            }

            int tier = _style.GestureTier;
            _gestureMultiplier.EnableInClassList("style__gesture--tier1", tier == 1);
            _gestureMultiplier.EnableInClassList("style__gesture--tier2", tier == 2);
            _gestureMultiplier.EnableInClassList("style__gesture--tier3", tier == 3);
            _gestureMultiplier.EnableInClassList("style__gesture--peace", _style.ActiveGesture == StyleGesture.Peace);
            _gestureMultiplier.EnableInClassList("style__gesture--broken", broken);
            return true;
        }

        private void OnGestureTierChanged(int previous, int tier)
        {
            if (tier > previous) _gestureFx?.Punch(1.45f, 0.3f);
        }

        private void OnGestureBroken()
        {
            _gestureBrokenUntil = Time.unscaledTime + 0.65f;
            _gestureFx?.Shake(10f, 0.4f);
        }

        private void OnRankChanged(StyleRankChangedEvent evt)
        {
            if (_root == null) return;
            ShowRank(evt.Rank);

            if (evt.Up)
            {
                if (_rankBar != null) _rankBar.Value = 0f;
                _rankFx?.Punch(1.7f, 0.4f);
                _rankFx?.Wobble(14f, 0.45f);
                _lineFx?.Punch(1.35f, 0.3f);
                _rankBar?.Fx.Flash(0.35f);
            }
            else
            {
                if (_rankBar != null) _rankBar.Value = 1f;
                _rankFx?.Shake(12f, 0.4f);
                _lineFx?.Shake(6f, 0.3f);
                _rankBar?.Fx.Shake(6f, 0.3f);
            }
        }

        private void ShowRank(int rank)
        {
            if (!_style) return;
            int bonus = _style.InspirationBonus;
            Color color = HudPalette.Rank(rank);

            if (_rankDie != null)
            {
                _rankDie.text = StyleMeter.RankLetter(rank);
                _rankDie.style.color = color;
                _rankDie.EnableInClassList("style__die--hidden", false);
            }
            if (_rankLine != null)
            {
                _rankLine.text = StyleMeter.RankLine(rank);
                _rankLine.style.color = color;
            }
            if (_rankInspiration != null)
            {
                _rankInspiration.text = "INSPIRATION +" + bonus;
                _rankInspiration.EnableInClassList("style__insp--hidden", bonus <= 0);
            }
            _rankAdvantage?.EnableInClassList("style__adv--hidden", !_style.Advantage);
            if (_rankBar != null) _rankBar.Fill = color;
            if (_rankFx != null) _rankFx.Jitter = _style.Advantage ? 1.5f : 0f;
        }

        private void SetCombo(int combo, bool animate)
        {
            if (_combo == null || combo == _shownCombo && animate) return;

            if (combo > 1)
            {
                _combo.text = "×" + combo;
                if (animate && combo > _shownCombo) _comboFx?.Punch(1.4f + Mathf.Min(combo, 10) * 0.03f, 0.2f);
            }
            _combo.EnableInClassList("style__combo--hidden", combo <= 1);
            _shownCombo = combo;
        }

        private void OnActionScored(StyleActionEvent evt)
        {
            if (_root == null || _feed == null) return;

            var item = new Label($"{evt.Label} <size=70%>+{evt.Points:0}</size>") { pickingMode = PickingMode.Ignore };
            item.AddToClassList("feed-item");
            item.AddToClassList("feed-item--enter");
            _feed.Insert(0, item);

            while (_feed.childCount > _feedMax)
                _feed.RemoveAt(_feed.childCount - 1);

            item.schedule.Execute(() => item.RemoveFromClassList("feed-item--enter")).ExecuteLater(20);
            item.schedule.Execute(() => item.AddToClassList("feed-item--leave")).ExecuteLater((long)(_feedLifetime * 1000f));
            item.schedule.Execute(() => item.RemoveFromHierarchy()).ExecuteLater((long)(_feedLifetime * 1000f) + 350);

            _rankBar?.Fx.Punch(1.06f, 0.15f);
        }

        private void OnThrowResolved(SavingThrowResult result)
        {
            if (_root == null) return;
            _resultUntil = Time.unscaledTime + _throwResultHold;

            if (_d20Value != null) _d20Value.text = result.Total.ToString();
            if (_d20 != null)
            {
                _d20.Face = HudPalette.Get(result.Roll == 20 ? HudColor.DieCrit
                    : result.Success ? HudColor.DieSuccess : HudColor.DieFail);
                _d20.Fx.Flash(0.3f);
                _d20.Fx.Punch(1.35f, 0.4f);
                if (result.Roll == 20) _d20.Fx.Wobble(20f, 0.6f);
                else if (!result.Success) _d20.Fx.Shake(9f, 0.45f);
            }
            _d20ValueFx?.Punch(1.5f, 0.35f);
        }

        private void RefreshSave(bool animate)
        {
            if (!_save) return;

            if (_shownSkulls != _save.Skulls)
            {
                _skulls?.SetSkulls(_save.Skulls, _save.MaxSkulls, animate && _shownSkulls >= 0);
                _shownSkulls = _save.Skulls;
            }

            if (Time.unscaledTime < _resultUntil) return;

            bool resultExpired = _resultUntil > 0f;
            if (!resultExpired && _shownDc == _save.Dc) return;

            if (_d20Value != null) _d20Value.text = _save.Dc.ToString();
            if (_d20 != null) _d20.Face = HudPalette.Get(HudColor.DieFace);
            if (animate && _shownDc >= 0 && _shownDc != _save.Dc) _d20ValueFx?.Punch(1.3f, 0.25f);
            _shownDc = _save.Dc;
            _resultUntil = 0f;
        }

        private void RefreshTimer()
        {
            if (!_timer || _timerMinutes == null) return;

            int total = Mathf.FloorToInt(_timer.Elapsed * 100f);
            int hundredths = total % 100;
            int seconds = total / 100 % 60;
            int minutes = Mathf.Min(99, total / 6000);
            if (minutes != _shownMinutes)
            {
                _shownMinutes = minutes;
                _timerMinutes.text = minutes.ToString("00");
            }
            if (_timerSeconds != null && seconds != _shownSeconds)
            {
                _shownSeconds = seconds;
                _timerSeconds.text = seconds.ToString("00");
            }
            if (_timerHundredths != null && hundredths != _shownHundredths)
            {
                _shownHundredths = hundredths;
                _timerHundredths.text = hundredths.ToString("00");
            }
        }
    }
}
