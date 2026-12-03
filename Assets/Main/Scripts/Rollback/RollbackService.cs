using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Game.Gameplay.Rollback
{
    /// <summary>Owns checkpoint progress and resolves one rollback at a time for its player.</summary>
    public sealed class RollbackService : MonoBehaviour
    {
        public enum Phase { Playing, Resolving }

        [Header("Scene references")]
        [SerializeField, Tooltip("Корень игрока с Movement и HealthComponent.")] private Movement _player;
        [SerializeField, Tooltip("Общий родитель секций. Порядок детей задаёт порядок чекпоинтов.")]
        private Transform _sectionsRoot;
        [SerializeField, Tooltip("Необязательное затемнение экрана.")] private ScreenFader _fader;
        [SerializeField, Min(0f), Tooltip("Длительность одной фазы затемнения.")]
        private float _fadeTime = 0.25f;
        [SerializeField, Min(0.1f), Tooltip("Сколько секунд ждать зависший перехватчик.")]
        private float _interceptorTimeout = 10f;

        private readonly List<LevelSection> _sections = new();
        private readonly HashSet<TransientObject> _transients = new();
        private RollbackParticipant[] _participants;
        private readonly List<IDeathInterceptor> _interceptors = new();
        private HealthComponent _health;
        private InputPlayer _input;
        private CameraEffects _cameraEffects;
        private PlayerCamera _camera;
        private Coroutine _resolution;
        private DeathContext _context;
        private double _interceptorDeadline;
        private bool _applyingFall;

        public Phase Current { get; private set; }
        public LevelSection ActiveSection { get; private set; }
        public int RespawnCount { get; private set; }

        public event Action<LevelSection> CheckpointReached;
        public event Action<DeathContext> DeathStarted;
        public event Action<DeathContext> Respawned;
        public event Action RunRestarted;

        private void Start()
        {
            if (!_player || !_sectionsRoot || !_player.TryGetComponent(out _health))
            {
                Debug.LogError("RollbackService requires a player with HealthComponent and a sections root.", this);
                enabled = false;
                return;
            }

            _player.TryGetComponent(out _input);
            _camera = _player.GetComponentInChildren<PlayerCamera>();
            _cameraEffects = _player.GetComponentInChildren<CameraEffects>();
            foreach (Transform child in _sectionsRoot)
                if (child.TryGetComponent(out LevelSection section))
                    _sections.Add(section);

            if (_sections.Count == 0)
            {
                Debug.LogError("RollbackService requires at least one direct child LevelSection.", this);
                enabled = false;
                return;
            }

            _participants = _player.GetComponentsInChildren<RollbackParticipant>(true);
            Array.Sort(_participants, (first, second) => first.Order.CompareTo(second.Order));
            foreach (RollbackParticipant participant in _participants)
                if (participant is IDeathInterceptor interceptor)
                    _interceptors.Add(interceptor);

            _interceptors.Sort((first, second) => first.Priority.CompareTo(second.Priority));
            foreach (LevelSection section in _sections)
                section.Capture(this);

            _health.isDie.AddListener(OnPlayerDeath);
            if (_input) _input.BindRollback(this);
            Activate(_sections[0]);
        }

        private void OnDisable()
        {
            if (_resolution != null) StopCoroutine(_resolution);
            FinishResolution();
        }

        private void OnDestroy()
        {
            if (_health) _health.isDie.RemoveListener(OnPlayerDeath);
            if (_input) _input.BindRollback(null);
        }

        private void Update()
        {
            if (_interceptorDeadline == 0 || Time.unscaledTimeAsDouble < _interceptorDeadline)
                return;

            Debug.LogWarning("Death interceptor timed out. Continuing with rollback.", this);
            DeathContext context = _context;
            if (_resolution != null) StopCoroutine(_resolution);
            if (Current != Phase.Resolving)
            {
                // Stopping a coroutine can dispose its iterator and execute its finally block.
                Current = Phase.Resolving;
                FreezePlayer(true);
            }

            _context = context;
            _interceptorDeadline = 0;
            Coroutine continuation = StartCoroutine(Resolve(context, false));
            if (Current == Phase.Resolving) _resolution = continuation;
        }

        internal bool IsPlayer(Collider collider) =>
            _player && collider.transform == _player.transform;

        /// <summary>Records a forward checkpoint owned by this service.</summary>
        public void ReachCheckpoint(LevelSection section)
        {
            if (!isActiveAndEnabled || Current != Phase.Playing || !_sections.Contains(section) ||
                (ActiveSection && section.Index <= ActiveSection.Index))
                return;

            Activate(section);
        }

        /// <summary>Applies fall damage and schedules either a soft or lethal rollback.</summary>
        public void Fall(float damage)
        {
            if (!CanResolve() || _applyingFall) return;

            _applyingFall = true;
            try
            {
                _health.TakeHit(new Game.Combat.HitInfo(damage, Game.Combat.DamageType.Fall));
            }
            finally
            {
                _applyingFall = false;
                Die(DeathCause.Fall, _health.currentHealth <= 0f);
            }
        }

        /// <summary>Starts a rollback. Lethal requests run death interceptors first.</summary>
        public void Die(DeathCause cause, bool lethal)
        {
            if (!CanResolve() || _applyingFall) return;

            Current = Phase.Resolving;
            FreezePlayer(true);
            _context = new DeathContext(cause, lethal);
            Coroutine resolution = StartCoroutine(Resolve(_context, true));
            if (Current == Phase.Resolving) _resolution = resolution;
        }

        internal void Register(TransientObject item) => _transients.Add(item);
        internal void Unregister(TransientObject item) => _transients.Remove(item);

        private bool CanResolve() => isActiveAndEnabled && ActiveSection && Current == Phase.Playing;

        private void OnPlayerDeath() => Die(DeathCause.Damage, true);

        private void Activate(LevelSection section)
        {
            ActiveSection = section;
            foreach (RollbackParticipant participant in _participants)
                if (participant && participant.isActiveAndEnabled)
                    participant.OnCheckpointReached(section);
            CheckpointReached?.Invoke(section);
        }

        private IEnumerator Resolve(DeathContext context, bool begin)
        {
            bool restored = false;
            try
            {
                if (begin)
                {
                    DeathStarted?.Invoke(context);
                    if (context.Lethal)
                    {
                        foreach (IDeathInterceptor interceptor in _interceptors)
                        {
                            if (interceptor is not RollbackParticipant participant ||
                                !participant || !participant.isActiveAndEnabled)
                                continue;

                            _interceptorDeadline = Time.unscaledTimeAsDouble + _interceptorTimeout;
                            yield return RunInterceptor(interceptor, context);
                            _interceptorDeadline = 0;
                        }
                    }
                }

                if (_fader) yield return _fader.Fade(1f, _fadeTime);
                Restore(context);
                if (_fader) yield return _fader.Fade(0f, _fadeTime);
                restored = true;
            }
            finally
            {
                FinishResolution();
            }

            if (restored) Respawned?.Invoke(context);
        }

        private IEnumerator RunInterceptor(IDeathInterceptor interceptor, DeathContext context)
        {
            var stack = new Stack<IEnumerator>();
            try
            {
                IEnumerator root = interceptor.Resolve(context);
                if (root != null) stack.Push(root);
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }

            try
            {
                while (stack.Count > 0)
                {
                    IEnumerator routine = stack.Peek();
                    bool hasNext;
                    object step;
                    try
                    {
                        hasNext = routine.MoveNext();
                        step = hasNext ? routine.Current : null;
                    }
                    catch (Exception exception)
                    {
                        Debug.LogException(exception, this);
                        break;
                    }

                    if (!hasNext) DisposeInterceptor(stack.Pop());
                    else if (step is IEnumerator nested) stack.Push(nested);
                    else yield return step;
                }
            }
            finally
            {
                while (stack.Count > 0) DisposeInterceptor(stack.Pop());
            }
        }

        private void DisposeInterceptor(IEnumerator routine)
        {
            try
            {
                (routine as IDisposable)?.Dispose();
            }
            catch (Exception exception)
            {
                Debug.LogException(exception, this);
            }
        }

        private void Restore(DeathContext context)
        {
            foreach (TransientObject item in new List<TransientObject>(_transients))
                if (item) item.Despawn();

            bool restart = context.Outcome == RespawnKind.RestartRun;
            foreach (LevelSection section in _sections)
                if (section && (restart || section.Index >= ActiveSection.Index))
                    section.ResetContent();

            if (restart)
            {
                foreach (RollbackParticipant participant in _participants)
                    if (participant && participant.isActiveAndEnabled) participant.OnRunRestart();

                RespawnCount = 0;
                Activate(_sections[0]);
            }
            else
            {
                RespawnCount++;
            }

            Vector3 positionBefore = _player.transform.position;
            _player.Teleport(ActiveSection.SpawnPosition, ActiveSection.SpawnRotation);
            if (_camera) _camera.ResetAfterTeleport(_player.transform.position - positionBefore);
            if (_cameraEffects) _cameraEffects.ResetAfterTeleport();

            if (restart || context.RestoreVitals)
                _health.SetHealth(_health.maxHealth);

            if (restart) RunRestarted?.Invoke();
            else
                foreach (RollbackParticipant participant in _participants)
                    if (participant && participant.isActiveAndEnabled) participant.OnRespawn(context);
        }

        private void FreezePlayer(bool frozen)
        {
            if (_player) _player.Frozen = frozen;
            if (_health) _health.RoomDamageBlocked = frozen;
        }

        private void FinishResolution()
        {
            _resolution = null;
            _context = null;
            _interceptorDeadline = 0;
            if (_fader && _fader.isActiveAndEnabled) _fader.Clear();
            FreezePlayer(false);
            Current = Phase.Playing;
        }
    }
}
