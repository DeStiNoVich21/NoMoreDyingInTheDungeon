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
        [SerializeField, Tooltip("Вызывается, когда игрок пересёк финиш.")]
        private UnityEvent _onFinished;

        private bool _finished;

        public bool Finished => _finished;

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

            StyleMeter style = player.GetComponent<StyleMeter>();
            string rank = style ? $"{StyleMeter.RankLetter(style.Rank)} · {style.CurrentLine}" : "-";
            float points = style ? style.Points : 0f;

            string scene = SceneManager.GetActiveScene().name;
            float previousBest = LevelProgress.GetBestTime(scene);
            bool newBest = LevelProgress.SubmitTime(scene, time);
            var result = new LevelResult(scene, time, rollbacks, rank, points, newBest ? time : previousBest, newBest);

            _onFinished?.Invoke();
            if (_menu) _menu.Show(result, player);
            else PlayerLock.Lock(player);
        }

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
