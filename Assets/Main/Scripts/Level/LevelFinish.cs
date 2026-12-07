using Game.Core;
using Game.Gameplay.Rollback;
using Game.Style;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.SceneManagement;

namespace Game.Level
{
    [RequireComponent(typeof(BoxCollider), typeof(Rigidbody))]
    public sealed class LevelFinish : MonoBehaviour
    {
        [SerializeField, Tooltip("Меню результатов, которое откроется на финише.")]
        private LevelFinishMenu _menu;
        [SerializeField, Tooltip("Сервис отката для счётчика откатов. Пусто — найдётся на сцене.")]
        private RollbackService _rollback;
        [SerializeField, Tooltip("Как считаются очки уровня: эталонное время и веса стиля и скорости.")]
        private ScoreRules _scoring = ScoreRules.Default;
        [SerializeField, Tooltip("Вызывается, когда игрок пересёк финиш.")]
        private UnityEvent _onFinished;
        [SerializeField, Tooltip("Бегущая лента FINISH вокруг триггера. Если на объекте нет TriggerBand, он добавится при запуске.")]
        private bool _band = true;

        public static readonly Color BandColor = new(0.2f, 1f, 0.4f, 1f);

        private bool _finished;
        private Movement _player;
        private StyleMeter _style;
        private LevelTimer _timer;
        private float _rankTime;
        private float _trackedTime;
        private int _peakRank;
        private int _finalScore;

        public bool Finished => _finished;
        public int CurrentScore => _finished ? _finalScore :
            _timer && (_timer.Running || _timer.Elapsed > 0f) ? ScoreFor(_timer.Elapsed) : GoldenEggs.Points;
        public float AverageRank => _trackedTime > 0f ? _rankTime / _trackedTime : CurrentRank();

        private void Reset()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            box.isTrigger = true;
            box.size = new Vector3(6f, 4f, 2f);
            box.center = new Vector3(0f, 2f, 0f);
            Rigidbody body = GetComponent<Rigidbody>();
            body.isKinematic = true;
            body.useGravity = false;
        }

        private void Awake()
        {
            if (_band && !TryGetComponent(out TriggerBand _))
                gameObject.AddComponent<TriggerBand>().Configure("FINISH", BandColor);
        }

        private void Start()
        {
            if (!_rollback) _rollback = FindAnyObjectByType<RollbackService>();
            if (_rollback) _rollback.RunRestarted += ResetRun;
            _player = PlayerLock.Find(null);
            if (!_player) return;
            _style = _player.GetComponent<StyleMeter>();
            _timer = _player.GetComponent<LevelTimer>();
        }

        private void OnDestroy()
        {
            if (_rollback) _rollback.RunRestarted -= ResetRun;
        }

        private void ResetRun()
        {
            _finished = false;
            _rankTime = _trackedTime = 0f;
            _peakRank = _finalScore = 0;
        }

        private void Update()
        {
            if (_finished || !_style || !_timer || !_timer.Running || TimeManager.IsFrozen) return;
            float delta = Time.unscaledDeltaTime;
            _rankTime += CurrentRank() * delta;
            _trackedTime += delta;
            _peakRank = Mathf.Max(_peakRank, _style.Rank);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_finished || !other.TryGetComponent(out Movement player)) return;
            Finish(player);
        }

        public void Finish(Movement player)
        {
            if (_finished || !player) return;
            _finished = true;

            LevelTimer timer = player.GetComponent<LevelTimer>();
            if (timer) timer.Stop();
            float time = timer ? timer.Elapsed : Time.timeSinceLevelLoad;

            if (!_rollback) _rollback = FindAnyObjectByType<RollbackService>();
            int rollbacks = _rollback ? _rollback.RespawnCount : 0;

            if (!_style) _style = player.GetComponent<StyleMeter>();
            float average = _style ? AverageRank : 0f;
            int maxRank = _style ? _style.MaxRank : 6;
            int shownRank = Mathf.Clamp(Mathf.RoundToInt(average), 0, maxRank);
            if (_style) _peakRank = Mathf.Max(_peakRank, _style.Rank);
            string letter = StyleMeter.RankLetter(shownRank);
            string rank = _style ? $"{letter} · {StyleMeter.RankLine(shownRank)}  (peak {StyleMeter.RankLetter(_peakRank)})" : "-";

            int eggsTotal = GoldenEggs.Total;
            int eggsCollected = GoldenEggs.Collected;
            int eggPoints = GoldenEggs.Points;
            int score = _finalScore = ScoreFor(time);
            string scene = SceneManager.GetActiveScene().name;
            int previousScore = LevelProgress.GetBestScore(scene);
            bool newBest = LevelProgress.SubmitScore(scene, score);
            LevelProgress.SubmitTime(scene, time);
            if (player.TryGetComponent(out GhostRun ghost)) ghost.Finish(scene, time);
            var result = new LevelResult(scene, time, rollbacks, rank, letter, average, score,
                newBest ? score : previousScore, LevelProgress.GetBestTime(scene), newBest, eggsCollected, eggsTotal, eggPoints);

            _onFinished?.Invoke();
            if (_menu) _menu.Show(result, player);
            else PlayerLock.Lock(player);
        }

        private int ScoreFor(float time) =>
            LevelScoring.Compute(_style ? AverageRank : 0f, _style ? _style.MaxRank : 6, time, _scoring) + GoldenEggs.Points;

        private float CurrentRank() => _style ? Mathf.Min(_style.Rank + _style.RankProgress, _style.MaxRank) : 0f;

        private void OnDrawGizmos()
        {
            if (!TryGetComponent(out BoxCollider box)) return;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 0.25f);
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.color = new Color(0.2f, 1f, 0.4f, 1f);
            Gizmos.DrawWireCube(box.center, box.size);
        }
    }
}
