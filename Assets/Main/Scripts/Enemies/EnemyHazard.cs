using System;
using Game.Combat;
using UnityEngine;

namespace Game.Enemies
{
    [Serializable]
    public struct EnemyHazardSettings
    {
        [Min(0.1f)] public float Radius;
        [Min(0f), Tooltip("Сколько растёт до полного радиуса, сек. Первый урон — когда вырос.")]
        public float GrowTime;
        [Min(0f), Tooltip("Сколько висит после того, как вырос, сек.")]
        public float Duration;
        [Min(0f)] public float Damage;
        [Min(0f), Tooltip("Повтор урона, сек. 0 — урон один раз.")]
        public float TickInterval;
        public DamageType Type;
        public Color Color;
        [Tooltip("Плоская лужа вместо шара.")]
        public bool Flat;
        public LayerMask HitMask;
    }

    public sealed class EnemyHazard : MonoBehaviour
    {
        private EnemyHazardSettings _settings;
        private GameObject _owner;
        private float _born;
        private float _nextTick;
        private bool _parryable;
        private Material _material;
        private Color _color;

        public static EnemyHazard Spawn(Vector3 position, EnemyHazardSettings settings, GameObject owner, bool parryable = false)
        {
            GameObject visual = EnemyFx.CreateSphere(settings.Flat ? "Puddle" : "Cloud", null, position, 0.01f, settings.Color);
            var hazard = visual.AddComponent<EnemyHazard>();
            hazard._settings = settings;
            hazard._owner = owner;
            hazard._parryable = parryable;
            hazard._born = Time.time;
            hazard._nextTick = Time.time + settings.GrowTime;
            hazard._material = visual.GetComponent<MeshRenderer>().sharedMaterial;
            hazard._color = settings.Color;
            return hazard;
        }

        private void Update()
        {
            if (Time.deltaTime <= 0f) return;
            float age = Time.time - _born;
            float grow = _settings.GrowTime > 0f ? Mathf.Clamp01(age / _settings.GrowTime) : 1f;
            float end = _settings.GrowTime + _settings.Duration;
            float fade = _settings.Duration > 0f ? Mathf.Clamp01((end - age) / Mathf.Min(0.4f, _settings.Duration)) : 1f;

            float diameter = _settings.Radius * 2f * (1f - (1f - grow) * (1f - grow));
            transform.localScale = _settings.Flat ? new Vector3(diameter, 0.08f, diameter) : Vector3.one * diameter;
            if (_material) _material.color = new Color(_color.r, _color.g, _color.b, _color.a * fade);

            if (grow >= 1f && Time.time >= _nextTick)
            {
                Hurt();
                _nextTick = _settings.TickInterval > 0f ? Time.time + _settings.TickInterval : float.PositiveInfinity;
            }

            if (age >= end) Destroy(gameObject);
        }

        private void Hurt()
        {
            if (_settings.Damage <= 0f) return;
            var info = new HitInfo(_settings.Damage, _settings.Type, _owner, Team.Enemy);
            if (_parryable) info = info.ParryFrom(transform.position);
            Damage.HitArea(transform.position, _settings.Radius, info, _settings.HitMask);
        }

        private void OnDestroy()
        {
            if (_material) Destroy(_material);
        }
    }
}
