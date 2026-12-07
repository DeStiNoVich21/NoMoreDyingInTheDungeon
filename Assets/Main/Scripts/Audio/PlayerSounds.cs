using System;
using Game.Combat;
using Game.Core;
using Game.Gameplay;
using Game.Gameplay.Rollback;
using Game.Spells;
using Game.Style;
using UnityEngine;

namespace Game.Audio
{
    public sealed class PlayerSounds : MonoBehaviour
    {
        [Header("Движение")]
        [SerializeField] private EventSound _footstep;
        [SerializeField, Tooltip("Шаги по слоям из Wet Layers.")] private EventSound _footstepWet;
        [SerializeField] private LayerMask _wetLayers = 1 << 4;
        [SerializeField] private EventSound _jump;
        [SerializeField] private EventSound _slide;
        [SerializeField, Tooltip("Приземление после падения.")] private EventSound _land;
        [SerializeField, Tooltip("С какой скорости падения (м/с вниз) звучит приземление.")] private float _landSpeed = 4f;
        [SerializeField] private EventSound _ricochetSound;
        [SerializeField] private EventSound _trampoline;

        [Header("Заговоры")]
        [SerializeField] private EventSound _fireCantrip;
        [SerializeField] private EventSound _windCantrip;
        [SerializeField] private EventSound _stoneCantrip;
        [SerializeField] private EventSound _lightningCantrip;

        [Header("Заклинания")]
        [SerializeField] private EventSound _fireSpell;
        [SerializeField] private EventSound _windSpell;
        [SerializeField] private EventSound _stoneSpell;
        [SerializeField, Tooltip("Играет в момент удара телепорта, а не при касте.")] private EventSound _lightningTeleport;
        [SerializeField] private EventSound _stoneImpact;
        [SerializeField] private EventSound _chainJump;
        [SerializeField] private EventSound _fireExplosion;
        [SerializeField, Tooltip("Снаряд ветра исчез (кончилось время или врезался в стену).")] private EventSound _windFade;
        [SerializeField, Tooltip("Разряд молнии исчез.")] private EventSound _lightningFade;
        [SerializeField, Min(0f)] private float _fadeInterval = 0.06f;

        [Header("Бой")]
        [SerializeField] private EventSound _hitmarker;
        [SerializeField] private EventSound _killmarker;
        [SerializeField] private EventSound _trickshot;
        [SerializeField, Min(0f), Tooltip("Минимальный интервал хитмаркера: дробовик не должен звучать семь раз за кадр.")]
        private float _hitmarkerInterval = 0.05f;
        [SerializeField] private EventSound _manaCrystal;

        [Header("ГМ и кубик")]
        [SerializeField] private EventSound _rankUp;
        [SerializeField] private EventSound _gestureBreak;
        [SerializeField, Tooltip("Озвучка конкретных рангов. Если назначена, заменяет общий Rank Up звук.")]
        private StyleRankAnnouncer _rankAnnouncer;
        [SerializeField] private EventSound _saveSuccess;
        [SerializeField] private EventSound _saveFail;
        [SerializeField] private EventSound _saveCritical;

        private Movement _movement;
        private SpellSystem _spells;
        private Ricochet _ricochet;
        private StyleMeter _style;
        private SavingThrow _save;
        private CameraEffects _camera;
        private MovementState _previousState;
        private float _fallSpeed;
        private float _nextHitmarker;
        private float _nextWindFade;
        private float _nextLightningFade;

        private void Awake()
        {
            _movement = GetComponentInParent<Movement>();
            _spells = GetComponentInParent<SpellSystem>();
            _ricochet = GetComponentInParent<Ricochet>();
            _style = GetComponentInParent<StyleMeter>();
            _save = GetComponentInParent<SavingThrow>();
            _camera = _movement ? _movement.GetComponentInChildren<CameraEffects>() : null;
            if (_movement) _previousState = _movement.State;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<SpellCastEvent>(OnCast);
            EventBus.Subscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Subscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Subscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Subscribe<DamageEvent>(OnDamage);
            EventBus.Subscribe<TrickshotHitEvent>(OnTrickshot);
            EventBus.Subscribe<ManaCrystalEvent>(OnCrystal);
            EventBus.Subscribe<TrampolineBounceEvent>(OnTrampoline);
            EventBus.Subscribe<ExplosionEvent>(OnExplosion);
            EventBus.Subscribe<ProjectileImpactEvent>(OnProjectileImpact);
            if (_camera) _camera.Footstep += OnFootstep;
            if (_ricochet) _ricochet.Ricocheted += OnRicochet;
            if (_style)
            {
                _style.RankChanged += OnRankChanged;
                _style.GestureTierChanged += OnGestureTierChanged;
                _style.GestureBroken += OnGestureBroken;
            }
            if (_save) _save.Resolved += OnSave;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<SpellCastEvent>(OnCast);
            EventBus.Unsubscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Unsubscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Unsubscribe<ChainJumpEvent>(OnChainJump);
            EventBus.Unsubscribe<DamageEvent>(OnDamage);
            EventBus.Unsubscribe<TrickshotHitEvent>(OnTrickshot);
            EventBus.Unsubscribe<ManaCrystalEvent>(OnCrystal);
            EventBus.Unsubscribe<TrampolineBounceEvent>(OnTrampoline);
            EventBus.Unsubscribe<ExplosionEvent>(OnExplosion);
            EventBus.Unsubscribe<ProjectileImpactEvent>(OnProjectileImpact);
            if (_camera) _camera.Footstep -= OnFootstep;
            if (_ricochet) _ricochet.Ricocheted -= OnRicochet;
            if (_style)
            {
                _style.RankChanged -= OnRankChanged;
                _style.GestureTierChanged -= OnGestureTierChanged;
                _style.GestureBroken -= OnGestureBroken;
            }
            if (_save) _save.Resolved -= OnSave;
        }

        private void Update()
        {
            if (!_movement) return;
            MovementState state = _movement.State;
            if (_movement.IsInAir) _fallSpeed = Mathf.Max(_fallSpeed, -_movement.Velocity.y);
            if (state != _previousState && !_movement.Frozen)
            {
                bool wasInAir = _previousState is MovementState.Jumping or MovementState.Falling;
                if (wasInAir && !_movement.IsInAir && state != MovementState.WallRun && _fallSpeed >= _landSpeed) Play(_land);
                if (!_movement.IsInAir) _fallSpeed = 0f;
                if (state == MovementState.Jumping) Play(_jump);
                else if (state == MovementState.Sliding) Play(_slide);
            }
            _previousState = state;
        }

        private void OnCast(SpellCastEvent evt)
        {
            if (!_spells || evt.Spell == null || Array.IndexOf(_spells.Spells, evt.Spell) < 0) return;
            bool cantrip = evt.Mode == SpellMode.Cantrip;
            EventSound sound = evt.Spell.Element switch
            {
                DamageType.Fire => cantrip ? _fireCantrip : _fireSpell,
                DamageType.Wind => cantrip ? _windCantrip : _windSpell,
                DamageType.Stone => cantrip ? _stoneCantrip : _stoneSpell,
                DamageType.Lightning => cantrip ? _lightningCantrip : null,
                _ => null,
            };
            Play(sound);
        }

        private void OnTeleport(LightningTeleportEvent evt) => Play(_lightningTeleport);

        private void OnStoneImpact(StoneImpactEvent evt) => PlayAt(_stoneImpact, evt.Point);

        private void OnChainJump(ChainJumpEvent evt) => PlayAt(_chainJump, evt.To);

        private void OnExplosion(ExplosionEvent evt)
        {
            if (evt.Type == DamageType.Fire) PlayAt(_fireExplosion, evt.Point);
        }

        private void OnProjectileImpact(ProjectileImpactEvent evt)
        {
            if (evt.Kind is not (ProjectileImpactKind.Expired or ProjectileImpactKind.Wall)) return;
            if (evt.Type == DamageType.Wind) Throttled(_windFade, evt.Point, ref _nextWindFade);
            else if (evt.Type == DamageType.Lightning) Throttled(_lightningFade, evt.Point, ref _nextLightningFade);
        }

        private void Throttled(EventSound sound, Vector3 point, ref float next)
        {
            if (!sound || Time.unscaledTime < next) return;
            next = Time.unscaledTime + _fadeInterval;
            PlayAt(sound, point);
        }

        private void OnDamage(DamageEvent evt)
        {
            HitInfo hit = evt.Hit;
            if (hit.AttackerTeam != Team.Player || !hit.Target || hit.Target.Team != Team.Enemy || hit.DamageDealt <= 0f) return;

            if (hit.IsLethal)
            {
                Play(_killmarker);
                _nextHitmarker = Time.unscaledTime + _hitmarkerInterval;
                return;
            }

            if (Time.unscaledTime < _nextHitmarker) return;
            _nextHitmarker = Time.unscaledTime + _hitmarkerInterval;
            Play(_hitmarker);
        }

        private void OnTrickshot(TrickshotHitEvent evt) => Play(_trickshot);

        private void OnCrystal(ManaCrystalEvent evt) => PlayAt(_manaCrystal, evt.Point);

        private void OnTrampoline(TrampolineBounceEvent evt) => PlayAt(_trampoline, evt.Point);

        private void OnRicochet(RicochetEvent evt) => Play(_ricochetSound);

        private void OnRankChanged(StyleRankChangedEvent evt)
        {
            if (_rankAnnouncer != null)
            {
                _rankAnnouncer.Announce(evt);
                return;
            }
            if (evt.Up) Play(_rankUp);
        }

        private void OnGestureTierChanged(int previous, int tier)
        {
            if (!_rankUp) return;
            AudioSource source = AudioManager.Instance.Play(_rankUp);
            if (source) source.pitch *= tier > previous ? 1f + 0.17f * tier : 0.72f + 0.08f * tier;
        }

        private void OnGestureBroken() => Play(_gestureBreak);

        private void OnSave(SavingThrowResult result)
        {
            if (result.Roll >= 20) Play(_saveCritical ? _saveCritical : _saveSuccess);
            else Play(result.Success ? _saveSuccess : _saveFail);
        }

        private void OnFootstep()
        {
            if (!_movement || _movement.Frozen) return;
            Play(_footstepWet && OnWetGround() ? _footstepWet : _footstep);
        }

        private bool OnWetGround()
        {
            Vector3 origin = _movement.transform.position + Vector3.up * 0.5f;
            return Physics.Raycast(origin, Vector3.down, out RaycastHit hit, 2f, ~0, QueryTriggerInteraction.Collide) &&
                   (_wetLayers.value & (1 << hit.collider.gameObject.layer)) != 0;
        }

        private static void Play(EventSound sound)
        {
            if (sound) AudioManager.Instance.Play(sound);
        }

        private static void PlayAt(EventSound sound, Vector3 position)
        {
            if (sound) AudioManager.Instance.PlayAt(sound, position);
        }
    }
}
