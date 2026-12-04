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
        [SerializeField, Tooltip("Створки двери. Пусто — одинарная дверь, створка — сам объект. Две створки — двойная дверь, петли у внешних краёв.")]
        private Transform[] _leaves = new Transform[0];

        [Header("Распах")]
        [SerializeField, Tooltip("Одинарная дверь: петля у левого края (по локальной X). Выкл — у правого.")] private bool _hingeLeft = true;
        [SerializeField, Range(10f, 180f)] private float _swingAngle = 105f;

        [Header("Подъём")]
        [SerializeField, Min(0f), Tooltip("На сколько уезжает вверх, доля высоты створки.")] private float _slideHeight = 1.05f;

        [Header("Анимация")]
        [SerializeField, Min(0.01f)] private float _openTime = 0.22f;
        [SerializeField, Range(0f, 0.5f), Tooltip("Перелёт с отскоком назад в конце открытия.")] private float _overshoot = 0.12f;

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
        public bool IsHatch => Mathf.Abs(Vector3.Dot(transform.forward, Vector3.up)) > 0.7f;

        private void Awake() => _colliders = GetComponentsInChildren<Collider>();

        public void OnDashHit(in DashHit hit)
        {
            if (_open || hit.Kind != ImpactKind.Dash && hit.Kind != ImpactKind.Explosion && !IsHatch) return;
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
                    StartCoroutine(Slide());
                    break;
                default:
                    StartCoroutine(Swing(PushDirection(hit.Direction)));
                    break;
            }
        }

        private Vector3 PushDirection(Vector3 dash)
        {
            dash = Vector3.ProjectOnPlane(dash, transform.up);
            if (dash.sqrMagnitude < 0.0001f) dash = transform.forward;
            return dash.normalized;
        }

        private Transform[] Leaves()
        {
            int count = 0;
            foreach (Transform leaf in _leaves)
                if (leaf) count++;
            if (count == 0) return new[] { transform };

            var leaves = new Transform[count];
            int i = 0;
            foreach (Transform leaf in _leaves)
                if (leaf) leaves[i++] = leaf;
            return leaves;
        }

        private IEnumerator Swing(Vector3 push)
        {
            Transform[] leaves = Leaves();
            Vector3 middle = transform.position;
            var hinges = new Vector3[leaves.Length];
            var signs = new float[leaves.Length];
            var startPositions = new Vector3[leaves.Length];
            var startRotations = new Quaternion[leaves.Length];
            Vector3 axis = transform.up;

            for (int i = 0; i < leaves.Length; i++)
            {
                Transform leaf = leaves[i];
                Bounds bounds = LocalBounds(leaf);
                Vector3 left = leaf.TransformPoint(new Vector3(bounds.min.x, bounds.center.y, bounds.center.z));
                Vector3 right = leaf.TransformPoint(new Vector3(bounds.max.x, bounds.center.y, bounds.center.z));
                bool hingeLeft = leaves.Length > 1
                    ? (left - middle).sqrMagnitude >= (right - middle).sqrMagnitude
                    : _hingeLeft;
                hinges[i] = hingeLeft ? left : right;

                Vector3 arm = leaf.TransformPoint(bounds.center) - hinges[i];
                signs[i] = Vector3.Dot(Vector3.Cross(axis, arm), push) >= 0f ? 1f : -1f;
                startPositions[i] = leaf.position;
                startRotations[i] = leaf.rotation;
            }

            for (float t = 0f; t < _openTime; t += Time.deltaTime)
            {
                float angle = _swingAngle * Ease(t / _openTime);
                for (int i = 0; i < leaves.Length; i++)
                    Place(leaves[i], hinges[i], axis, startPositions[i], startRotations[i], signs[i] * angle);
                yield return null;
            }

            for (int i = 0; i < leaves.Length; i++)
                Place(leaves[i], hinges[i], axis, startPositions[i], startRotations[i], signs[i] * _swingAngle);
        }

        private static void Place(Transform leaf, Vector3 hinge, Vector3 axis, Vector3 startPosition, Quaternion startRotation, float angle)
        {
            Quaternion turn = Quaternion.AngleAxis(angle, axis);
            leaf.SetPositionAndRotation(hinge + turn * (startPosition - hinge), turn * startRotation);
        }

        private IEnumerator Slide()
        {
            Transform[] leaves = Leaves();
            var starts = new Vector3[leaves.Length];
            var ends = new Vector3[leaves.Length];
            for (int i = 0; i < leaves.Length; i++)
            {
                starts[i] = leaves[i].position;
                ends[i] = starts[i] + transform.up * (LocalBounds(leaves[i]).size.y * leaves[i].lossyScale.y * _slideHeight);
            }

            for (float t = 0f; t < _openTime; t += Time.deltaTime)
            {
                float k = Ease(t / _openTime);
                for (int i = 0; i < leaves.Length; i++)
                    leaves[i].position = Vector3.LerpUnclamped(starts[i], ends[i], k);
                yield return null;
            }

            for (int i = 0; i < leaves.Length; i++) leaves[i].position = ends[i];
        }

        private float Ease(float t)
        {
            t = Mathf.Clamp01(t);
            float s = 1f + _overshoot * 10f;
            float u = t - 1f;
            return 1f + u * u * ((s + 1f) * u + s);
        }

        private static Bounds LocalBounds(Transform leaf)
        {
            if (leaf.TryGetComponent(out MeshFilter filter) && filter.sharedMesh) return filter.sharedMesh.bounds;
            if (leaf.TryGetComponent(out BoxCollider box)) return new Bounds(box.center, box.size);
            return new Bounds(Vector3.zero, Vector3.one);
        }

        private void SetSolid(bool solid)
        {
            foreach (Collider collider in _colliders)
                if (collider) collider.enabled = solid;
        }
    }
}
