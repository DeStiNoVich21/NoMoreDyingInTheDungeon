using System;
using System.Collections.Generic;
using Game.Animations;
using Game.Combat;
using Game.Enemies;
using Game.Core;
using Game.Gameplay;
using Game.Gameplay.Rollback;
using Game.Spells;
using UnityEngine;

namespace Game.Style
{
    /// <summary>
    /// Очки стиля = благосклонность ГМ-бога. Он смотрит на отыгрыш наследника героя и за эффектные трюки
    /// поднимает бонус вдохновения: +1 → +2 → … , на максимуме — ещё и преимущество.
    /// Бонус прибавляется к d20 спасброска (d20 + бонус) и тратится на нём (как Inspiration в D&D).
    ///
    /// Слушает события игры через EventBus. Против фарма: повтор одного и того же
    /// действия стоит всё меньше; действия подряд складываются в комбо; в движении стиль стекает медленнее,
    /// стоя на месте — быстрее; урон по игроку роняет ранг.
    /// </summary>
    [RequireComponent(typeof(Movement))]
    public sealed class StyleMeter : RollbackParticipant, IInspirationSource
    {
        [Serializable]
        public struct ActionValue
        {
            public StyleAction Action;
            [Min(0f)] public float Points;

            public ActionValue(StyleAction action, float points)
            {
                Action = action;
                Points = points;
            }
        }

        [Serializable]
        public struct FreshnessTier
        {
            [Range(0f, 1f)] public float Min;
            [Min(0f)] public float Multiplier;

            public FreshnessTier(float min, float multiplier)
            {
                Min = min;
                Multiplier = multiplier;
            }
        }

        /// <summary>Стихии со свежестью (как оружие): одной и той же ГМ-богу быстро становится скучно.</summary>
        public static readonly DamageType[] Elements = { DamageType.Fire, DamageType.Wind, DamageType.Stone, DamageType.Lightning };

        [Header("Ранги")]
        [SerializeField, Min(1f), Tooltip("Очков на один ранг.")]
        private float _pointsPerRank = 100f;
        [SerializeField, Tooltip("Фиксированный бонус к d20 на спасброске по рангам D, C, B, A, S, SS, SSS. Длина = число рангов.")]
        private int[] _rankBonus = { 0, 1, 2, 3, 4, 5, 5 };
        [SerializeField, Tooltip("Преимущество на спасброске (2d20, лучший) только на последнем ранге.")]
        private bool _advantageOnMaxRank = true;

        [Header("Очки за действия")]
        [SerializeField] private ActionValue[] _values =
        {
            new(StyleAction.Kill, 25f),
            new(StyleAction.AirKill, 40f),
            new(StyleAction.MultiKill, 30f),
            new(StyleAction.Ricochet, 12f),
            new(StyleAction.BoostedRicochet, 25f),
            new(StyleAction.ChainJump, 8f),
            new(StyleAction.TeleportFinisher, 35f),
            new(StyleAction.StoneImpact, 20f),
            new(StyleAction.RocketJump, 15f),
            new(StyleAction.AirCrystal, 15f),
            new(StyleAction.WallRun, 6f),
            new(StyleAction.WallToWall, 14f),
            new(StyleAction.HighSpeed, 10f),
            new(StyleAction.BackwardWalk, 8f),
            new(StyleAction.BackwardJump, 12f),
            new(StyleAction.BackwardWallRun, 20f),
            new(StyleAction.CoinShot, 35f),
            new(StyleAction.CombatDodge, 12f),
            new(StyleAction.GestureJump, 5f),
            new(StyleAction.ArcaneParry, 75f),
            new(StyleAction.CounterSpell, 45f),
            new(StyleAction.CounterBoost, 30f),
        };
        [SerializeField, Min(0f), Tooltip("Каждый следующий выстрел в тот же камень даёт на столько больше (0.5 = x1.5, x2, x2.5…). Повторы тут не дешевеют.")]
        private float _coinStackBonus = 0.5f;
        [SerializeField, Min(0f), Tooltip("Очков в секунду, пока бежим по стене (без ленты и комбо).")]
        private float _wallRunPerSecond = 4f;
        [SerializeField, Range(0f, 90f), Tooltip("Насколько должна отличаться нормаль новой стены, чтобы это считалось другой стеной, градусы.")]
        private float _newWallAngle = 35f;
        [SerializeField, Min(0f), Tooltip("Та же плоскость, но дальше этого от точки схода — тоже другая стена (соседняя колонна).")]
        private float _newWallDistance = 4f;
        [Header("Спиной вперёд")]
        [SerializeField, Range(-1f, 0f), Tooltip("Движение «спиной»: косинус между скоростью и взглядом не больше этого (-0.5 = отвернулся больше чем на 120°).")]
        private float _backwardDot = -0.5f;
        [SerializeField, Min(0f), Tooltip("Минимальная скорость, чтобы движение спиной засчитывалось.")]
        private float _backwardMinSpeed = 3f;
        [SerializeField, Min(0f), Tooltip("Очков в секунду за ходьбу/бег спиной по земле.")]
        private float _backwardPerSecond = 3f;
        [SerializeField, Min(0f), Tooltip("Доп. очков в секунду за бег спиной по стене (сверх обычного стенрана).")]
        private float _backwardWallPerSecond = 6f;
        [SerializeField, Min(0.1f), Tooltip("Каждые столько секунд спиной — запись в ленту.")]
        private float _backwardSustainTime = 2.5f;

        [Header("Свежесть стихий")]
        [SerializeField, Range(0f, 1f), Tooltip("Сколько свежести стихии съедает выстрел заговором.")]
        private float _freshCantripCost = 0.05f;
        [SerializeField, Range(0f, 1f), Tooltip("Сколько свежести съедает заклинание.")]
        private float _freshSpellCost = 0.2f;
        [SerializeField, Min(0f), Tooltip("Восстановление свежести в секунду у стихий, которыми сейчас не пользуемся.")]
        private float _freshRecovery = 0.12f;
        [SerializeField, Min(0f), Tooltip("Стихия начинает восстанавливаться через столько секунд после последнего каста.")]
        private float _freshRecoverDelay = 1f;
        [SerializeField, Tooltip("Ступени свежести сверху вниз: от Min и выше — этот множитель очков.")]
        private FreshnessTier[] _freshTiers =
        {
            new(0.75f, 1.5f),
            new(0.45f, 1f),
            new(0.15f, 0.5f),
            new(0f, 0f),
        };

        [Header("Скорость")]
        [SerializeField, Min(0f), Tooltip("С этой горизонтальной скорости ГМ-бог начинает ценить темп. Обычный бег ~7.")]
        private float _speedThreshold = 16f;
        [SerializeField, Min(0f), Tooltip("На этой скорости очки за темп максимальные (x2 от начальных).")]
        private float _speedFull = 26f;
        [SerializeField, Min(0f), Tooltip("Очков в секунду на пороговой скорости (без ленты и комбо).")]
        private float _speedPerSecond = 4f;
        [SerializeField, Min(0.1f), Tooltip("Каждые столько секунд без сброса скорости — «НА СКОРОСТИ» в ленту (с комбо).")]
        private float _speedSustainTime = 3f;

        [SerializeField, Min(0f), Tooltip("Удар камнем засчитывается с этой высоты падения (или если задел врагов).")]
        private float _stoneMinHeight = 3f;
        [SerializeField, Min(0f), Tooltip("Окно мультикилла, сек.")]
        private float _multiKillWindow = 1.5f;

        [Header("Против фарма")]
        [SerializeField, Range(0f, 1f), Tooltip("Каждый повтор одного действия подряд стоит во столько раз меньше.")]
        private float _repeatMultiplier = 0.6f;
        [SerializeField, Min(0.1f), Tooltip("За сколько секунд «забывается» один повтор.")]
        private float _repeatRecovery = 2f;

        [Header("Комбо")]
        [SerializeField, Min(0.1f), Tooltip("Действия с паузой меньше этой — одно комбо.")]
        private float _comboWindow = 2.5f;
        [SerializeField, Min(0f), Tooltip("Прибавка к множителю за каждое действие в комбо.")]
        private float _comboStep = 0.1f;
        [SerializeField, Min(0f), Tooltip("Максимальная прибавка от комбо (1 = x2).")]
        private float _comboMaxBonus = 1f;

        [Header("Стекание")]
        [SerializeField, Min(0f), Tooltip("Сек после действия без стекания.")]
        private float _decayDelay = 1.5f;
        [SerializeField, Min(0f), Tooltip("Очков в секунду на нулевом ранге.")]
        private float _decayBase = 3f;
        [SerializeField, Min(0f), Tooltip("Плюс очков в секунду за каждый ранг.")]
        private float _decayPerRank = 5f;
        [SerializeField, Min(0f), Tooltip("Множитель стекания в воздухе и на стене.")]
        private float _decayInMotion = 0.35f;
        [SerializeField, Min(0f), Tooltip("Множитель стекания, если стоим на месте.")]
        private float _decayStanding = 1.75f;

        [Header("Жесты")]
        [SerializeField, Min(0f), Tooltip("Радиус живых врагов для жестов стиля, м.")]
        private float _gestureEnemyRadius = 12f;
        [SerializeField, InspectorName("Множитель жестов")]
        private StyleGestureSettings _gestureSettings = new();

        [Header("Потери")]
        [SerializeField, Min(0), Tooltip("Сколько рангов уходит на спасбросок. Много = вдохновение тратится целиком.")]
        private int _ranksLostOnSpend = 99;

        [Header("Временный HUD")]
        [SerializeField] private bool _debugHud = true;

        public float Points { get; private set; }
        public int Rank { get; private set; }
        public int MaxRank => Mathf.Max(0, _rankBonus.Length - 1);
        public int Combo { get; private set; }
        /// <summary>0..1 — заполнение текущего ранга.</summary>
        public float RankProgress => Rank >= MaxRank ? 1f : Mathf.Repeat(Points, _pointsPerRank) / _pointsPerRank;

        public int InspirationBonus => _rankBonus.Length > 0 ? _rankBonus[Mathf.Clamp(Rank, 0, _rankBonus.Length - 1)] : 0;
        public bool Advantage => _advantageOnMaxRank && Rank >= MaxRank && MaxRank > 0;

        /// <summary>Оценка ГМ-бога для текущего ранга («Эпично!»).</summary>
        public string CurrentLine => RankLine(Rank);

        /// <summary>Действие засчитано (то же, что идёт в EventBus).</summary>
        public event Action<StyleActionEvent> ActionScored;
        public event Action<StyleRankChangedEvent> RankChanged;
        public event Action<int, int> GestureTierChanged;
        public event Action GestureBroken;

        public float GestureMultiplier => _gesture?.Value ?? 1f;
        public int GestureTier => _gesture?.Tier ?? 0;
        public StyleGesture ActiveGesture => _gesture?.ActiveGesture ?? StyleGesture.None;

        private readonly Dictionary<StyleAction, ActionValue> _table = new();
        private readonly Dictionary<StyleAction, float> _repeats = new();
        private readonly List<StyleAction> _repeatKeys = new();
        private StyleGestureMultiplier _gesture;
        private Movement _movement;
        private ArmAnimator _arm;
        private CharacterController _capsule;
        private HealthComponent _health;
        private float _lastActionTime = float.NegativeInfinity;
        private float _lastKillTime = float.NegativeInfinity;
        private int _killStreak;
        private MovementState _previousState;
        private float _speedTimer;
        private float _backwardTimer;
        private readonly Dictionary<DamageType, float> _freshness = new();
        private readonly Dictionary<DamageType, float> _lastCast = new();
        private DamageType _lastUsedElement;
        private SpellSystem _spellSystem;
        private bool _wallChain;
        private bool _hasLastWall;
        private Vector3 _lastWallNormal;
        private Vector3 _lastWallPoint;

        private void Awake()
        {
            _gesture = new StyleGestureMultiplier(_gestureSettings ??= new StyleGestureSettings());
            _movement = GetComponent<Movement>();
            _health = GetComponent<HealthComponent>();
            _spellSystem = GetComponent<SpellSystem>();
            _arm = GetComponentInChildren<ArmAnimator>(true);
            _capsule = GetComponent<CharacterController>();
            _previousState = _movement.State;
            foreach (ActionValue value in _values) _table[value.Action] = value;
            _table.TryAdd(StyleAction.CombatDodge, new ActionValue(StyleAction.CombatDodge, 12f));
            _table.TryAdd(StyleAction.GestureJump, new ActionValue(StyleAction.GestureJump, 5f));
            _table.TryAdd(StyleAction.ArcaneParry, new ActionValue(StyleAction.ArcaneParry, 75f));
            _table.TryAdd(StyleAction.CounterSpell, new ActionValue(StyleAction.CounterSpell, 45f));
            _table.TryAdd(StyleAction.CounterBoost, new ActionValue(StyleAction.CounterBoost, 30f));
            ResetFreshness();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<KillEvent>(OnKill);
            EventBus.Subscribe<RicochetEvent>(OnRicochet);
            EventBus.Subscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Subscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Subscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Subscribe<ExplosionEvent>(OnExplosion);
            EventBus.Subscribe<ManaCrystalEvent>(OnCrystal);
            EventBus.Subscribe<SpellCastEvent>(OnSpellCast);
            EventBus.Subscribe<TrickshotHitEvent>(OnTrickshotHit);
            if (_health) _health.Hit += OnPlayerHit;
            if (_movement) _movement.Dodged += OnDodge;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<KillEvent>(OnKill);
            EventBus.Unsubscribe<RicochetEvent>(OnRicochet);
            EventBus.Unsubscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Unsubscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Unsubscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Unsubscribe<ExplosionEvent>(OnExplosion);
            EventBus.Unsubscribe<ManaCrystalEvent>(OnCrystal);
            EventBus.Unsubscribe<SpellCastEvent>(OnSpellCast);
            EventBus.Unsubscribe<TrickshotHitEvent>(OnTrickshotHit);
            if (_health) _health.Hit -= OnPlayerHit;
            if (_movement) _movement.Dodged -= OnDodge;
            _gesture.Reset();
        }

        private void Update()
        {
            float dt = Time.deltaTime;
            TrackGesture(dt);
            TrackMovement(dt);
            TrackSpeed(dt);
            RecoverFreshness(dt);
            RecoverRepeats(dt);

            if (Time.time - _lastActionTime > _comboWindow) Combo = 0;
            if (Time.time - _lastActionTime > _decayDelay) Decay(dt);
        }

        // ── Источники ───────────────────────────────────────────────────────────

        private bool IsMine(GameObject attacker) => attacker && attacker.transform.IsChildOf(transform);

        private bool Airborne => _movement.IsInAir || _movement.State == MovementState.WallRun;

        private void OnKill(KillEvent e)
        {
            if (!IsMine(e.Hit.Attacker)) return;

            bool enemyKill = e.Hit.Target && e.Hit.Target.Team == Team.Enemy;
            Score(Airborne ? StyleAction.AirKill : StyleAction.Kill, element: e.Hit.Type, enemyKill: enemyKill);

            _killStreak = Time.time - _lastKillTime <= _multiKillWindow ? _killStreak + 1 : 1;
            _lastKillTime = Time.time;
            if (_killStreak >= 2)
                Score(StyleAction.MultiKill, _killStreak switch { 2 => "DOUBLE KILL", 3 => "TRIPLE KILL", _ => "MULTIKILL x" + _killStreak }, _killStreak - 1, enemyKill: enemyKill);
        }

        private void OnRicochet(RicochetEvent e) => Score(e.Boost > 1f ? StyleAction.BoostedRicochet : StyleAction.Ricochet);

        private void OnChainJump(ChainJumpEvent e)
        {
            if (e.HasTarget) Score(StyleAction.ChainJump, null, 1f, " x" + e.JumpIndex, DamageType.Lightning);
        }

        private void OnTeleport(LightningTeleportEvent e)
        {
            if (e.Killed) Score(StyleAction.TeleportFinisher, element: DamageType.Lightning,
                enemyKill: e.Target && e.Target.Team == Team.Enemy);
        }

        private void OnStoneImpact(StoneImpactEvent e)
        {
            if (e.FallHeight < _stoneMinHeight && e.TargetsHit == 0) return;
            float scale = Mathf.Clamp(e.FallHeight / 6f, 0.5f, 2f) + e.TargetsHit * 0.5f;
            Score(StyleAction.StoneImpact, null, scale, element: DamageType.Stone, combat: e.TargetsHit > 0);
        }

        private void OnExplosion(ExplosionEvent e)
        {
            if (e.OwnerLaunched) Score(StyleAction.RocketJump, element: e.Type);
        }

        /// <summary>Огонь/молния отразились от своего камня. Несколько выстрелов в один камень — всё дороже.</summary>
        private void OnTrickshotHit(TrickshotHitEvent e)
        {
            if (!IsMine(e.Owner)) return;
            float scale = 1f + _coinStackBonus * (e.CountOnDeflector - 1);
            Score(StyleAction.CoinShot, null, scale, e.CountOnDeflector > 1 ? " x" + e.CountOnDeflector : null,
                ignoreRepeats: e.CountOnDeflector > 1);
        }

        private void OnCrystal(ManaCrystalEvent e)
        {
            if (e.InAir) Score(StyleAction.AirCrystal);
        }

        private StyleGesture HeldGesture => _arm ? _arm.HeldStyleGesture : StyleGesture.None;

        private bool IsThreatened()
        {
            if (Enemy.HasLivingEnemyNear(transform.position, _gestureEnemyRadius)) return true;
            if (!_capsule) return false;
            Bounds body = _capsule.bounds;
            return EnemyProjectile.IsThreatenedByProjectile(body.center, Mathf.Max(0.6f, body.extents.y));
        }

        private void TrackGesture(float dt)
        {
            StyleGesture held = HeldGesture;
            int previous = _gesture.Tier;
            _gesture.Tick(held, held != StyleGesture.None && IsThreatened(), dt);
            NotifyGestureTier(previous);
        }

        private void OnDodge()
        {
            StyleGesture held = HeldGesture;
            if (held != StyleGesture.Taunt && ActiveGesture != StyleGesture.Taunt) return;
            if (!IsThreatened()) return;

            int previous = _gesture.Tier;
            _gesture.BoostDodge(held, threatened: true);
            NotifyGestureTier(previous);
            if (ActiveGesture == StyleGesture.Taunt && GestureMultiplier > 1f) Score(StyleAction.CombatDodge);
        }

        private void NotifyGestureTier(int previous)
        {
            if (previous != _gesture.Tier) GestureTierChanged?.Invoke(previous, _gesture.Tier);
        }

        private void OnPlayerHit(HitInfo hit)
        {
            bool broken = _arm && _arm.BreakStyleGesture();
            float rankProgress = Mathf.Clamp01((Points - Rank * _pointsPerRank) / _pointsPerRank);
            float lostRanks = Rank switch
            {
                0 => rankProgress * 0.3f,
                1 => rankProgress * 0.4f,
                2 => rankProgress * 0.5f,
                3 => 1f,
                4 => 1.5f,
                5 => 2f,
                _ => Rank + rankProgress - 2f
            };

            if (broken)
            {
                _gesture.Reset();
                GestureBroken?.Invoke();
                lostRanks += 1f;
            }

            SetPoints(Points - lostRanks * _pointsPerRank);
            Combo = 0;
        }

        private bool IsNewWall()
        {
            if (!_hasLastWall) return true;
            Vector3 normal = _movement.WallNormal;
            if (Vector3.Angle(normal, _lastWallNormal) >= _newWallAngle) return true;
            return Vector3.ProjectOnPlane(_movement.transform.position - _lastWallPoint, normal).magnitude >= _newWallDistance;
        }

        /// <summary>Бег по стене: очки за вход (со стены на стену — больше) и понемногу, пока бежим.</summary>
        private void TrackMovement(float dt)
        {
            MovementState state = _movement.State;
            bool wallRun = state == MovementState.WallRun;

            bool backward = MovingBackward;

            if (wallRun && _previousState != MovementState.WallRun && IsNewWall())
            {
                Score(_wallChain ? StyleAction.WallToWall : StyleAction.WallRun);
                if (backward) Score(StyleAction.BackwardWallRun);
                _wallChain = true;
            }

            if (wallRun)
            {
                _hasLastWall = true;
                _lastWallNormal = _movement.WallNormal;
                _lastWallPoint = _movement.transform.position;
            }

            // Прыжок спиной: только что оттолкнулись (с земли или со стены), летим спиной вперёд.
            if (state == MovementState.Jumping && _previousState is not (MovementState.Jumping or MovementState.Falling))
            {
                if (backward) Score(StyleAction.BackwardJump);
                else if (ActiveGesture == StyleGesture.Peace && GestureMultiplier > 1f && !IsThreatened())
                    Score(StyleAction.GestureJump);
            }

            TrackBackward(dt, state, backward);

            if (state is MovementState.Idle or MovementState.Walking or MovementState.Sliding && !_movement.IsInAir)
            {
                _wallChain = false;
                _hasLastWall = false;
            }

            if (wallRun && _wallRunPerSecond > 0f)
                AddContinuousStyle(_wallRunPerSecond * dt);

            _previousState = state;
        }

        /// <summary>Скорость направлена спиной вперёд относительно взгляда.</summary>
        private bool MovingBackward
        {
            get
            {
                Vector3 velocity = _movement.Velocity;
                velocity.y = 0f;
                if (velocity.magnitude < Mathf.Max(0.01f, _backwardMinSpeed)) return false;
                Vector3 forward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
                return Vector3.Dot(velocity.normalized, forward) <= _backwardDot;
            }
        }

        /// <summary>Идём или бежим по стене спиной: очки капают, периодически — запись в ленту.</summary>
        private void TrackBackward(float dt, MovementState state, bool backward)
        {
            bool onWall = state == MovementState.WallRun;
            bool onGround = state is MovementState.Walking or MovementState.Sliding;
            if (!backward || !(onWall || onGround))
            {
                _backwardTimer = 0f;
                return;
            }

            AddContinuousStyle((onWall ? _backwardWallPerSecond : _backwardPerSecond) * dt);

            _backwardTimer += dt;
            if (_backwardTimer < _backwardSustainTime) return;
            _backwardTimer = 0f;
            Score(onWall ? StyleAction.BackwardWallRun : StyleAction.BackwardWalk);
        }

        // ── Свежесть ────────────────────────────────────────────────────────────

        private void OnSpellCast(SpellCastEvent e)
        {
            if (!e.Spell || !_spellSystem || Array.IndexOf(_spellSystem.Spells, e.Spell) < 0) return;
            DamageType element = e.Spell.Element;
            if (!_freshness.TryGetValue(element, out float fresh)) return;

            float cost = e.Mode == SpellMode.Spell ? _freshSpellCost : _freshCantripCost;
            _freshness[element] = Mathf.Max(0f, fresh - cost);
            _lastCast[element] = Time.time;
            _lastUsedElement = element;
        }

        internal void ScoreCounterspell(StyleAction action)
        {
            if (action is StyleAction.CounterSpell or StyleAction.CounterBoost &&
                _freshness.TryGetValue(_lastUsedElement, out float fresh))
                _freshness[_lastUsedElement] = Mathf.Min(1f, fresh + 0.5f);

            Score(action, ignoreRepeats: true, combat: true);
        }

        private void RecoverFreshness(float dt)
        {
            foreach (DamageType element in Elements)
            {
                if (_lastCast.TryGetValue(element, out float last) && Time.time - last < _freshRecoverDelay) continue;
                _freshness[element] = Mathf.Min(1f, _freshness[element] + _freshRecovery * dt);
            }
        }

        private void ResetFreshness()
        {
            foreach (DamageType element in Elements) _freshness[element] = 1f;
            _lastCast.Clear();
            _lastUsedElement = DamageType.Generic;
        }

        /// <summary>Свежесть стихии 0..1 (1 — не надоела). Для HUD.</summary>
        public float GetFreshness(DamageType element) => _freshness.TryGetValue(element, out float value) ? value : 1f;

        /// <summary>Ступень свежести: множитель очков и подпись.</summary>
        public FreshnessTier GetFreshnessTier(DamageType element) =>
            _freshTiers.Length > 0 ? _freshTiers[GetFreshnessIndex(element)] : new FreshnessTier(0f, 1f);

        public int GetFreshnessIndex(DamageType element)
        {
            float fresh = GetFreshness(element);
            for (int i = 0; i < _freshTiers.Length; i++)
                if (fresh >= _freshTiers[i].Min) return i;
            return Mathf.Max(0, _freshTiers.Length - 1);
        }

        public string GetFreshnessLabel(DamageType element) => FreshnessLabel(GetFreshnessIndex(element));

        /// <summary>Держишь высокую скорость — очки капают, а каждые _speedSustainTime сек — запись в ленту.</summary>
        private void TrackSpeed(float dt)
        {
            float speed = _movement.HorizontalSpeed;
            if (_speedThreshold <= 0f || speed < _speedThreshold)
            {
                _speedTimer = 0f;
                return;
            }

            float t = Mathf.InverseLerp(_speedThreshold, Mathf.Max(_speedThreshold + 0.1f, _speedFull), speed);
            AddContinuousStyle(_speedPerSecond * (1f + t) * dt);

            _speedTimer += dt;
            if (_speedTimer < _speedSustainTime) return;
            _speedTimer = 0f;
            Score(StyleAction.HighSpeed);
        }

        private bool Fast => _speedThreshold > 0f && _movement.HorizontalSpeed >= _speedThreshold;

        // ── Подсчёт ─────────────────────────────────────────────────────────────

        /// <summary>Засчитывает действие: база × усталость от повторов × комбо.</summary>
        /// <param name="element">Стихия действия — очки умножаются на её свежесть. Generic и прочие — без свежести.</param>
        /// <param name="ignoreRepeats">Не учитывать и не копить усталость от повтора (серия в одну цель).</param>
        public void Score(StyleAction action, string labelOverride = null, float scale = 1f, string suffix = null,
            DamageType element = DamageType.Generic, bool ignoreRepeats = false, bool combat = false, bool enemyKill = true)
        {
            if (!_table.TryGetValue(action, out ActionValue value) || value.Points <= 0f || scale <= 0f) return;

            float freshMultiplier = 1f;
            if (_freshness.ContainsKey(element))
            {
                FreshnessTier tier = GetFreshnessTier(element);
                freshMultiplier = tier.Multiplier;
                if (freshMultiplier <= 0f) return; // ГМ-богу скучно — не засчитываем вовсе
                if (!Mathf.Approximately(freshMultiplier, 1f)) suffix += $" ({GetFreshnessLabel(element)})";
            }

            float fatigue = 1f;
            if (!ignoreRepeats)
            {
                _repeats.TryGetValue(action, out float repeats);
                fatigue = Mathf.Pow(_repeatMultiplier, repeats);
                _repeats[action] = repeats + 1f;
            }

            Combo = Time.time - _lastActionTime <= _comboWindow ? Combo + 1 : 1;
            _lastActionTime = Time.time;
            float comboMultiplier = 1f + Mathf.Min((Combo - 1) * _comboStep, _comboMaxBonus);

            bool kill = action is StyleAction.Kill or StyleAction.AirKill or StyleAction.MultiKill or StyleAction.TeleportFinisher;
            combat |= kill || action is StyleAction.ChainJump or StyleAction.CoinShot or StyleAction.CombatDodge;
            float gestureMultiplier = ApplyGesture(combat, kill && enemyKill, refresh: true);
            float points = value.Points * scale * fatigue * comboMultiplier * freshMultiplier * gestureMultiplier;
            SetPoints(Points + points);

            string label = (labelOverride ?? ActionLabel(action)) + suffix;
            var evt = new StyleActionEvent(action, label, points, Combo);
            ActionScored?.Invoke(evt);
            EventBus.Raise(evt);
            PushFeed(label, points);
        }

        private float ApplyGesture(bool combat, bool kill, bool refresh)
        {
            if (ActiveGesture == StyleGesture.None) return 1f;
            bool threatened = !(kill && ActiveGesture == StyleGesture.Taunt) && IsThreatened();
            return _gesture.Apply(combat, kill, threatened, refresh);
        }

        private void AddContinuousStyle(float points) =>
            SetPoints(Points + points * ApplyGesture(combat: false, kill: false, refresh: false));

        private void RecoverRepeats(float dt)
        {
            if (_repeats.Count == 0) return;
            float recovered = dt / _repeatRecovery;
            _repeatKeys.Clear();
            _repeatKeys.AddRange(_repeats.Keys);
            foreach (StyleAction key in _repeatKeys)
            {
                float value = _repeats[key] - recovered;
                if (value <= 0f) _repeats.Remove(key);
                else _repeats[key] = value;
            }
        }

        private void Decay(float dt)
        {
            if (Points <= 0f) return;

            float rate = _decayBase + _decayPerRank * Rank;
            if (Airborne || Fast) rate *= _decayInMotion;
            else if (_movement.HorizontalSpeed < 1f) rate *= _decayStanding;
            SetPoints(Points - rate * dt);
        }

        private void SetPoints(float points)
        {
            float max = (MaxRank + 1) * _pointsPerRank - 0.01f;
            Points = Mathf.Clamp(points, 0f, max);

            int rank = Mathf.Min(MaxRank, Mathf.FloorToInt(Points / _pointsPerRank));
            if (rank == Rank) return;

            int previous = Rank;
            Rank = rank;
            string line = RankLine(rank);
            var evt = new StyleRankChangedEvent(rank, previous, InspirationBonus, Advantage, line);
            RankChanged?.Invoke(evt);
            EventBus.Raise(evt);
            _gmLineUntil = Time.unscaledTime + 2f;
        }

        // ── Вдохновение (спасбросок) ────────────────────────────────────────────

        public void SpendInspiration()
        {
            SetPoints((Rank - _ranksLostOnSpend) * _pointsPerRank);
            Combo = 0;
            _repeats.Clear();
        }

        // ── Откат ───────────────────────────────────────────────────────────────

        public override void OnRespawn(DeathContext context)
        {
            _gesture.Reset();
            Combo = 0;
            _killStreak = 0;
            _wallChain = false;
            _hasLastWall = false;
        }

        public override void OnRunRestart()
        {
            _gesture.Reset();
            Combo = 0;
            _killStreak = 0;
            _wallChain = false;
            _hasLastWall = false;
            _repeats.Clear();
            ResetFreshness();
            SetPoints(0f);
        }

        // ── Временный HUD ───────────────────────────────────────────────────────

        private struct FeedLine
        {
            public string Text;
            public float Until;
        }

        private readonly List<FeedLine> _feed = new();
        private float _gmLineUntil;

        private void PushFeed(string label, float points)
        {
            if (!_debugHud) return;
            _feed.Insert(0, new FeedLine { Text = $"+{label}  {points:0}", Until = Time.unscaledTime + 2f });
            if (_feed.Count > 6) _feed.RemoveAt(_feed.Count - 1);
        }

        private void OnGUI()
        {
            if (!_debugHud) return;

            const float width = 260f, line = 22f;
            float x = Screen.width - width - 20f, y = 20f;

            int bonus = InspirationBonus;
            string dieText = bonus > 0 ? "+" + bonus : "—";
            if (Advantage) dieText += " + преимущество";
            GUI.Label(new Rect(x, y, width, line), $"Вдохновение: {dieText}   (ранг {Rank}/{MaxRank})");
            y += line;

            GUI.Box(new Rect(x, y, width, 10f), GUIContent.none);
            GUI.Box(new Rect(x, y, width * RankProgress, 10f), GUIContent.none);
            y += 16f;

            if (Combo > 1)
            {
                GUI.Label(new Rect(x, y, width, line), $"Комбо x{Combo}");
                y += line;
            }

            // Текущая оценка ГМ-бога висит всегда; в момент смены ранга — крупнее.
            string current = CurrentLine;
            if (!string.IsNullOrEmpty(current))
            {
                bool fresh = Time.unscaledTime < _gmLineUntil;
                GUIStyle style = new GUIStyle(GUI.skin.label) { fontSize = fresh ? 22 : 16, fontStyle = FontStyle.Bold };
                float height = fresh ? 30f : line;
                GUI.Label(new Rect(x, y, width, height), $"ГМ: «{current}»", style);
                y += height;
            }

            var freshText = new System.Text.StringBuilder();
            foreach (DamageType element in Elements)
            {
                if (freshText.Length > 0) freshText.Append("  ");
                freshText.Append(ElementShort(element)).Append(':').Append(GetFreshnessLabel(element));
            }
            GUI.Label(new Rect(x, y, width + 60f, line), freshText.ToString());
            y += line;

            for (int i = _feed.Count - 1; i >= 0; i--)
                if (Time.unscaledTime > _feed[i].Until) _feed.RemoveAt(i);
            foreach (FeedLine feed in _feed)
            {
                GUI.Label(new Rect(x, y, width, line), feed.Text);
                y += line;
            }
        }

        public static string ActionLabel(StyleAction action) => action switch
        {
            StyleAction.Kill => "KILL",
            StyleAction.AirKill => "AIR KILL",
            StyleAction.MultiKill => "MULTIKILL",
            StyleAction.Ricochet => "RICOCHET",
            StyleAction.BoostedRicochet => "BOOSTED RICOCHET",
            StyleAction.ChainJump => "CHAIN",
            StyleAction.TeleportFinisher => "THUNDERSTRIKE",
            StyleAction.StoneImpact => "ROCKFALL",
            StyleAction.RocketJump => "ROCKET JUMP",
            StyleAction.AirCrystal => "AIR CRYSTAL",
            StyleAction.WallRun => "WALLRUN",
            StyleAction.WallToWall => "WALL TO WALL",
            StyleAction.HighSpeed => "HIGH SPEED",
            StyleAction.BackwardWalk => "MOONWALK",
            StyleAction.BackwardJump => "BACKFLIP",
            StyleAction.BackwardWallRun => "BACKWARD WALLRUN",
            StyleAction.CoinShot => "TRICKSHOT",
            StyleAction.CombatDodge => "DODGE",
            StyleAction.GestureJump => "PARKOUR",
            StyleAction.ArcaneParry => "ARCANE PARRY",
            StyleAction.CounterSpell => "COUNTER-SPELL",
            StyleAction.CounterBoost => "COUNTER-BOOST",
            _ => action.ToString().ToUpperInvariant(),
        };

        public static string RankLine(int rank) => rank switch
        {
            <= 0 => "Dull",
            1 => "Cunning",
            2 => "Bold",
            3 => "Arcane",
            4 => "Spectacular",
            5 => "Spellbound",
            _ => "Sung by Bards",
        };

        public static string RankLetter(int rank) => rank switch
        {
            <= 0 => "D",
            1 => "C",
            2 => "B",
            3 => "A",
            4 => "S",
            5 => "SS",
            _ => "SSS",
        };

        private static string FreshnessLabel(int index) => index switch
        {
            0 => "Fresh",
            1 => "Okay",
            2 => "Stale",
            _ => "Boring",
        };

        private static string ElementShort(DamageType element) => element switch
        {
            DamageType.Fire => "Огонь",
            DamageType.Wind => "Ветер",
            DamageType.Stone => "Камень",
            DamageType.Lightning => "Молния",
            _ => element.ToString(),
        };
    }
}
