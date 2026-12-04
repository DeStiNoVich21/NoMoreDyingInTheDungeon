using Game.Audio;
using Game.Core;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Interactables
{
    public sealed class DashBreakable : MonoBehaviour, IDashTarget
    {
        [SerializeField, Tooltip("Готовая разбитая версия (для будущих моделей). Пусто — объект сам рассыпается на кубики.")]
        private GameObject _brokenPrefab;
        [SerializeField, Min(1), Tooltip("Примерное число осколков при авто-разбиении.")] private int _pieces = 8;
        [SerializeField, Min(0f)] private float _impulse = 6f;
        [SerializeField, Range(0f, 2f)] private float _spread = 0.8f;
        [SerializeField, Min(0f)] private float _upward = 3f;
        [SerializeField, Min(0f), Tooltip("Сколько осколки лежат, прежде чем исчезнуть, сек.")] private float _shardLifetime = 2.5f;
        [SerializeField, Min(0.01f)] private float _shardShrink = 0.4f;
        [SerializeField, Range(0f, 1f), Tooltip("Сколько скорости дэша теряется на ударе. 0 — пролетаем насквозь без потерь.")]
        private float _speedLoss = 0f;
        [SerializeField] private EventSound _breakSound;
        [SerializeField] private UnityEvent _onBroken = new();

        private bool _broken;

        public float SpeedLoss => _speedLoss;

        public void OnDashHit(in DashHit hit)
        {
            if (_broken) return;
            _broken = true;

            Shatter.Settings settings = new()
            {
                Pieces = _pieces, Impulse = _impulse, Spread = _spread, Upward = _upward,
                Lifetime = _shardLifetime, Shrink = _shardShrink,
            };

            if (_brokenPrefab)
            {
                GameObject broken = Instantiate(_brokenPrefab, transform.position, transform.rotation);
                broken.transform.localScale = transform.lossyScale;
                Shatter.Push(broken, hit, settings);
            }
            else
            {
                Shatter.Burst(gameObject, hit, settings);
            }

            if (_breakSound != null) AudioManager.Instance.PlayAt(_breakSound, transform.position);
            EventBus.Raise(new DashSmashEvent(gameObject, hit.Point, false));
            _onBroken.Invoke();
            Destroy(gameObject);
        }
    }
}
