using System.Collections.Generic;
using Game.Gameplay.Rollback;
using Game.Spells;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Game.Level
{
    [RequireComponent(typeof(LevelTimer), typeof(CharacterController))]
    [DefaultExecutionOrder(1100)]
    public sealed class GhostRun : RollbackParticipant
    {
        private const double SampleInterval = 1d / 20d;
        [SerializeField] private Material _ghostMaterial;

        private readonly List<GhostPose> _poses = new(2048);
        private readonly List<GhostEvent> _events = new(128);
        private LevelTimer _timer;
        private CharacterController _body;
        private Movement _movement;
        private Counterspell _counterspell;
        private SpellSystem _spells;
        private Transform _camera;
        private GhostPresentation _presentation;
        private GhostReplayData _replay;
        private GhostPose _previousPose;
        private string _scene;
        private int _nextSample;
        private int _poseIndex;
        private int _eventIndex;
        private bool _recording;
        private bool _overflowed;

        private void Awake()
        {
            _timer = GetComponent<LevelTimer>();
            _body = GetComponent<CharacterController>();
            _movement = GetComponent<Movement>();
            _counterspell = GetComponent<Counterspell>();
            _spells = GetComponent<SpellSystem>();
        }

        private void OnEnable()
        {
            _timer.RunStarted += BeginRun;
            _timer.RunHeld += ClearRun;
            if (_movement) _movement.DashStarted += OnDash;
            if (_counterspell) _counterspell.Parried += OnParry;
        }

        private void OnDisable()
        {
            _timer.RunStarted -= BeginRun;
            _timer.RunHeld -= ClearRun;
            if (_movement) _movement.DashStarted -= OnDash;
            if (_counterspell) _counterspell.Parried -= OnParry;
            ClearRun();
        }

        private void OnDestroy() => _presentation?.Dispose();

        private void BeginRun()
        {
            ClearRun();
            _scene = SceneManager.GetActiveScene().name;
            _camera = _spells ? _spells.Aim : null;
            if (!_camera && GetComponentInChildren<Camera>() is Camera camera) _camera = camera.transform;
            _previousPose = ReadPose(0f);
            _poses.Add(_previousPose);
            _nextSample = 1;
            _recording = true;

            _replay = GhostReplayData.Load(_scene);
            if (_replay == null || !_ghostMaterial) return;
            _presentation ??= new GhostPresentation(_ghostMaterial);
            PlayAt(0f);
        }

        private void ClearRun()
        {
            _recording = _overflowed = false;
            _poseIndex = _eventIndex = 0;
            _poses.Clear();
            _events.Clear();
            _replay = null;
            _presentation?.Hide();
        }

        private void LateUpdate()
        {
            if (!_timer.Running)
            {
                _presentation?.Hide();
                return;
            }

            float time = _timer.Elapsed;
            if (_recording && time > _previousPose.Time) Observe(ReadPose(time));
            if (_replay != null && _presentation != null) PlayAt(time);
        }

        private GhostPose ReadPose(float time, bool cut = false) =>
            new(time, transform.TransformPoint(_body.center), transform.rotation, cut);

        private void Observe(GhostPose current)
        {
            if (_overflowed) return;

            while ((float)(_nextSample * SampleInterval) <= current.Time)
            {
                if (_poses.Count >= GhostReplayData.MaxPoses - 2)
                {
                    _overflowed = true;
                    return;
                }

                var time = (float)(_nextSample++ * SampleInterval);
                float t = Mathf.InverseLerp(_previousPose.Time, current.Time, time);
                _poses.Add(new GhostPose(time, Vector3.Lerp(_previousPose.Position, current.Position, t),
                    Quaternion.Slerp(_previousPose.Rotation, current.Rotation, t)));
            }

            _previousPose = current;
        }

        public override void OnRespawn(DeathContext context) => RecordCut();
        public override void OnRunRestart() => ClearRun();

        private void RecordCut()
        {
            if (!_recording || _overflowed) return;
            float time = _timer.Elapsed;
            Observe(new GhostPose(time, _previousPose.Position, _previousPose.Rotation));
            if (_overflowed || _poses.Count >= GhostReplayData.MaxPoses - 1)
            {
                _overflowed = true;
                return;
            }
            _previousPose = ReadPose(time, cut: true);
            _poses.Add(_previousPose);
        }

        private void OnDash(Vector3 direction) => Mark(GhostEventKind.Dash, ReadPose(_timer.Elapsed).Position, direction);

        private void OnParry(Vector3 position, Vector3 direction) => Mark(GhostEventKind.Parry, position, direction);

        private void Mark(GhostEventKind kind, Vector3 position, Vector3 direction)
        {
            if (!_recording || !_timer.Running || _overflowed) return;
            if (_events.Count >= GhostReplayData.MaxEvents)
            {
                _overflowed = true;
                return;
            }

            _events.Add(new GhostEvent(_timer.Elapsed, kind, position, direction));
        }

        internal void Finish(string scene, float time)
        {
            if (_recording && !_overflowed && scene == _scene && time > 0f &&
                (_replay == null || time < _replay.Duration))
            {
                GhostPose finish = ReadPose(time);
                Observe(finish);
                if (!_overflowed)
                {
                    _poses.Add(finish);
                    GhostReplayData.SaveIfFaster(scene, time, _poses, _events);
                }
            }

            ClearRun();
        }

        private void PlayAt(float time)
        {
            bool withinReplay = time <= _replay.Duration;
            float replayTime = Mathf.Min(time, _replay.Duration);
            GhostPose[] poses = _replay.Poses;
            bool cut = false;
            while (_poseIndex + 1 < poses.Length && poses[_poseIndex + 1].Time <= replayTime)
            {
                _poseIndex++;
                cut |= poses[_poseIndex].Cut;
            }

            GhostPose from = poses[_poseIndex];
            GhostPose to = poses[Mathf.Min(_poseIndex + 1, poses.Length - 1)];
            float t = to.Cut ? 0f : Mathf.InverseLerp(from.Time, to.Time, replayTime);
            _presentation.Move(Vector3.Lerp(from.Position, to.Position, t), Quaternion.Slerp(from.Rotation, to.Rotation, t),
                cut, withinReplay, _camera);

            GhostEvent[] events = _replay.Events;
            while (_eventIndex < events.Length && events[_eventIndex].Time <= replayTime)
                _presentation.Spawn(events[_eventIndex++], time);

            _presentation.TickEffects(time, _camera);
        }
    }
}
