using System.Collections;
using Game.Audio;
using Game.Core;
using UnityEngine;
using UnityEngine.Events;

namespace Game.Interactables
{
    public sealed class DashDoor : MonoBehaviour, IDashTarget
    {
        public enum OpenMode { Swing, SlideUp, Shatter }

        [SerializeField] private OpenMode _mode = OpenMode.Swing;

        [Header("Распах")]
        [SerializeField, Tooltip("Петля у левого края (по локальной X). Выкл — у правого.")] private bool _hingeLeft = true;
        [SerializeField, Range(10f, 180f)] private float _swingAngle = 105f;
        [SerializeField, Tooltip("Распахивается от игрока, в любую сторону.")] private bool _swingAway = true;

        [Header("Подъём")]
        [SerializeField, Min(0f), Tooltip("На сколько уезжает вверх, доля высоты двери.")] private float _slideHeight = 1.05f;

        [Header("Анимация")]
        [SerializeField, Min(0.01f)] private float _openTime = 0.22f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Перелёт с отскоком назад в конце открытия.")] private float _overshoot = 0.12f;
        [SerializeField, Tooltip("Коллайдер возвращается, когда дверь открыта (распахнутая створка снова твёрдая).")]
        private bool _solidWhenOpen = true;

        [Header("Осколки")]
        [SerializeField, Min(1)] private int _pieces = 12;
        [SerializeField, Min(0f)] private float _impulse = 8f;
        [SerializeField, Min(0f)] private float _shardLifetime = 3f;

        [Header("Реакция")]
        [SerializeField] private EventSound _openSound;
        [SerializeField] private UnityEvent _onOpened = new();

        private Collider[] _colliders;
        private bool _open;

        public bool IsOpen => _open;

        private void Awake() => _colliders = GetComponentsInChildren<Collider>();

        public void OnDashHit(in DashHit hit)
        {
            if (_open) return;
            Open(hit);
        }

        public void Open() => Open(new DashHit(null, transform.position, transform.forward, 0f));

        private void Open(in DashHit hit)
        {
            if (_open) return;
            _open = true;
            SetSolid(false);
            if (_openSound != null) AudioManager.Instance.PlayAt(_openSound, transform.position);
            EventBus.Raise(new DashSmashEvent(gameObject, hit.Point, true));
            _onOpened.Invoke();

            switch (_mode)
            {
                case OpenMode.Shatter:
                    Shatter.Burst(gameObject, hit, new Shatter.Settings
                    {
                        Pieces = _pieces, Impulse = _impulse, Spread = 0.6f, Upward = 2f, Lifetime = _shardLifetime, Shrink = 0.4f,
                    });
                    Destroy(gameObject);
                    break;
                case OpenMode.SlideUp:
                    StartCoroutine(Animate(Slide()));
                    break;
                default:
                    StartCoroutine(Animate(Swing(hit.Direction)));
                    break;
            }
        }

        private IEnumerator Animate(IEnumerator motion)
        {
            yield return motion;
            if (_solidWhenOpen) SetSolid(true);
        }

        private IEnumerator Swing(Vector3 dashDirection)
        {
            Bounds bounds = LocalBounds();
            float edge = _hingeLeft ? bounds.min.x : bounds.max.x;
            Vector3 hinge = transform.TransformPoint(new Vector3(edge, bounds.center.y, bounds.center.z));
            Vector3 axis = transform.up;

            float sign = _hingeLeft ? -1f : 1f;
            if (_swingAway && dashDirection != Vector3.zero)
            {
                Vector3 door = transform.TransformPoint(bounds.center) - hinge;
                Vector3 moved = Vector3.Cross(axis, door);
                sign = Vector3.Dot(moved, dashDirection) >= 0f ? 1f : -1f;
            }

            Vector3 startPosition = transform.position;
            Quaternion startRotation = transform.rotation;
            for (float t = 0f; t < _openTime; t += Time.deltaTime)
            {
                Place(hinge, axis, startPosition, startRotation, sign * _swingAngle * Ease(t / _openTime));
                yield return null;
            }

            Place(hinge, axis, startPosition, startRotation, sign * _swingAngle);
        }

        private void Place(Vector3 hinge, Vector3 axis, Vector3 startPosition, Quaternion startRotation, float angle)
        {
            Quaternion turn = Quaternion.AngleAxis(angle, axis);
            transform.SetPositionAndRotation(hinge + turn * (startPosition - hinge), turn * startRotation);
        }

        private IEnumerator Slide()
        {
            Vector3 start = transform.position;
            Vector3 end = start + transform.up * (LocalBounds().size.y * transform.lossyScale.y * _slideHeight);
            for (float t = 0f; t < _openTime; t += Time.deltaTime)
            {
                transform.position = Vector3.LerpUnclamped(start, end, Ease(t / _openTime));
                yield return null;
            }

            transform.position = end;
        }

        private float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            float s = 1f + _overshoot * 10f;
            float u = t - 1f;
            return 1f + u * u * ((s + 1f) * u + s);
        }

        private Bounds LocalBounds()
        {
            if (TryGetComponent(out MeshFilter filter) && filter.sharedMesh) return filter.sharedMesh.bounds;
            if (TryGetComponent(out BoxCollider box)) return new Bounds(box.center, box.size);
            return new Bounds(Vector3.zero, Vector3.one);
        }

        private void SetSolid(bool solid)
        {
            foreach (Collider collider in _colliders)
                if (collider) collider.enabled = solid;
        }
    }
}
