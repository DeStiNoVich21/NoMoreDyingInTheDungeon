using System;
using System.Collections.Generic;
using Game.Combat;
using Game.Core;
using Game.Gameplay.Rollback;
using UnityEngine;

namespace Game.Level
{
    public readonly struct GoldenEggBrokenEvent
    {
        public readonly Vector3 Point;
        public readonly int Collected;
        public readonly int Total;

        public GoldenEggBrokenEvent(Vector3 point, int collected, int total)
        {
            Point = point;
            Collected = collected;
            Total = total;
        }
    }

    public static class GoldenEggs
    {
        private static readonly List<GoldenEgg> Eggs = new();

        public static event Action Changed;

        public static int Total
        {
            get
            {
                Prune();
                return Eggs.Count;
            }
        }

        public static int Collected
        {
            get
            {
                Prune();
                int count = 0;
                foreach (GoldenEgg egg in Eggs)
                    if (egg.Broken) count++;
                return count;
            }
        }

        public static int Points
        {
            get
            {
                Prune();
                int points = 0;
                foreach (GoldenEgg egg in Eggs)
                    if (egg.Broken) points += egg.Points;
                return points;
            }
        }

        internal static void Register(GoldenEgg egg)
        {
            if (!egg || Eggs.Contains(egg)) return;
            Eggs.Add(egg);
            Changed?.Invoke();
        }

        internal static void Unregister(GoldenEgg egg)
        {
            if (Eggs.Remove(egg)) Changed?.Invoke();
        }

        internal static void NotifyChanged() => Changed?.Invoke();

        private static void Prune() => Eggs.RemoveAll(egg => !egg);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Eggs.Clear();
            Changed = null;
        }
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(HealthComponent))]
    public sealed class GoldenEgg : MonoBehaviour
    {
        private const float UnbreakableHealth = 1000000f;

        [Header("Награда")]
        [SerializeField, Min(0), Tooltip("Дополнительные очки уровня за разбитое яйцо.")]
        private int _points = 500;

        [Header("Вид")]
        [SerializeField, Tooltip("Модель, которая крутится и покачивается. Пусто — первый дочерний объект или сам объект.")]
        private Transform _model;
        [SerializeField, Tooltip("Картинка духа, который вылетает из яйца.")]
        private Texture2D _spirit;
        [SerializeField, Tooltip("Цвет скорлупы и искр.")]
        private Color _shellColor = new(1f, 0.78f, 0.22f, 1f);
        [SerializeField, Tooltip("Скорость вращения модели, град/с.")]
        private float _spinSpeed = 45f;
        [SerializeField, Min(0f), Tooltip("Амплитуда покачивания вверх-вниз, м.")]
        private float _bobHeight = 0.12f;
        [SerializeField, Min(0f), Tooltip("Частота покачивания, раз/с.")]
        private float _bobSpeed = 0.6f;

        private HealthComponent _health;
        private Renderer[] _renderers;
        private Collider[] _colliders;
        private RollbackService _rollback;
        private Vector3 _modelRest;
        private float _phase;

        public bool Broken { get; private set; }
        public int Points => _points;
        public Color ShellColor => _shellColor;

        private void Awake()
        {
            _health = GetComponent<HealthComponent>();
            _health.maxHealth = Mathf.Max(_health.maxHealth, UnbreakableHealth);
            _health.currentHealth = _health.maxHealth;
            _renderers = GetComponentsInChildren<Renderer>(true);
            _colliders = GetComponentsInChildren<Collider>(true);
            if (!_model) _model = transform.childCount > 0 ? transform.GetChild(0) : transform;
            _modelRest = _model == transform ? Vector3.zero : _model.localPosition;
            _phase = UnityEngine.Random.value * Mathf.PI * 2f;
        }

        private void OnEnable()
        {
            _health.Hit += OnHit;
            GoldenEggs.Register(this);
        }

        private void OnDisable() => _health.Hit -= OnHit;

        private void Start()
        {
            _rollback = FindAnyObjectByType<RollbackService>();
            if (_rollback) _rollback.RunRestarted += Restore;
        }

        private void OnDestroy()
        {
            if (_rollback) _rollback.RunRestarted -= Restore;
            GoldenEggs.Unregister(this);
        }

        private void Update()
        {
            if (Broken || _model == transform) return;
            float t = Time.time * _bobSpeed * Mathf.PI * 2f + _phase;
            _model.localPosition = _modelRest + Vector3.up * (Mathf.Sin(t) * _bobHeight);
            _model.Rotate(Vector3.up, _spinSpeed * Time.deltaTime, Space.World);
        }

        private void OnHit(HitInfo hit)
        {
            if (Broken || hit.AttackerTeam == Team.Enemy) return;
            Break(hit.Direction);
        }

        public void Break(Vector3 direction = default)
        {
            if (Broken) return;
            Broken = true;
            _health.Invulnerable = true;

            Vector3 center = Center();
            foreach (Renderer item in _renderers)
                if (item) item.enabled = false;
            foreach (Collider item in _colliders)
                if (item) item.enabled = false;

            GoldenEggVfx.Play(center, direction, _shellColor);
            if (_spirit) GoldenEggSpirit.Spawn(_spirit, center, _shellColor);

            GoldenEggs.NotifyChanged();
            EventBus.Raise(new GoldenEggBrokenEvent(center, GoldenEggs.Collected, GoldenEggs.Total));
        }

        public void Restore()
        {
            if (!Broken) return;
            Broken = false;
            _health.Invulnerable = false;
            _health.SetHealth(_health.maxHealth);
            foreach (Renderer item in _renderers)
                if (item) item.enabled = true;
            foreach (Collider item in _colliders)
                if (item) item.enabled = true;
            GoldenEggs.NotifyChanged();
        }

        private Vector3 Center()
        {
            bool found = false;
            Bounds bounds = default;
            foreach (Renderer item in _renderers)
            {
                if (!item || !item.enabled) continue;
                if (!found) bounds = item.bounds;
                else bounds.Encapsulate(item.bounds);
                found = true;
            }

            return found ? bounds.center : transform.position;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = new Color(1f, 0.8f, 0.2f, 0.9f);
            Gizmos.DrawWireSphere(transform.position, 0.35f);
        }
    }
}
