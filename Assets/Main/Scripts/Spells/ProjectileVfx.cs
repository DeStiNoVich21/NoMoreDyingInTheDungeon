using UnityEngine;

namespace Game.Spells
{
    [RequireComponent(typeof(Projectile))]
    public sealed class ProjectileVfx : MonoBehaviour
    {
        [Header("Шлейф")]
        [SerializeField, Tooltip("Префаб шлейфа: TrailRenderer и/или ParticleSystem. При попадании отцепляется и догорает сам.")]
        private GameObject _trailPrefab;
        [SerializeField, Min(0f), Tooltip("Множитель ширины шлейфа.")] private float _trailWidth = 1f;
        [SerializeField, Min(0.01f), Tooltip("Множитель длины шлейфа (времени жизни следа). Снаряды быстрые — шлейфы из паков слишком длинные.")]
        private float _trailTime = 0.25f;

        [Header("Попадание")]
        [SerializeField, Tooltip("Префаб вспышки попадания, проигрывается один раз.")] private GameObject _impactPrefab;
        [SerializeField, Min(0f)] private float _impactScale = 1f;
        [SerializeField, Min(0.1f), Tooltip("Через сколько секунд удалить вспышку.")] private float _impactLifetime = 2f;

        private Projectile _projectile;
        private GameObject _trail;

        private void Awake()
        {
            _projectile = GetComponent<Projectile>();
            _projectile.Impact += OnImpact;
            if (_trailPrefab) _trail = SpawnTrail();
        }

        private void OnDestroy()
        {
            if (_projectile) _projectile.Impact -= OnImpact;
        }

        private GameObject SpawnTrail()
        {
            GameObject trail = Instantiate(_trailPrefab, transform);
            trail.transform.localPosition = Vector3.zero;
            trail.transform.localRotation = Quaternion.identity;
            Vector3 parent = transform.lossyScale;
            trail.transform.localScale = new Vector3(1f / Mathf.Max(parent.x, 0.0001f), 1f / Mathf.Max(parent.y, 0.0001f), 1f / Mathf.Max(parent.z, 0.0001f));
            foreach (TrailRenderer renderer in trail.GetComponentsInChildren<TrailRenderer>())
            {
                renderer.widthMultiplier *= _trailWidth;
                renderer.time *= _trailTime;
                renderer.Clear();
            }
            return trail;
        }

        private void OnImpact(Projectile projectile, Vector3 point)
        {
            if (_impactPrefab)
            {
                Vector3 back = -projectile.Velocity;
                Quaternion rotation = back.sqrMagnitude > 0.0001f ? Quaternion.LookRotation(back) : Quaternion.identity;
                GameObject impact = Instantiate(_impactPrefab, point, rotation);
                impact.transform.localScale *= _impactScale;
                Destroy(impact, _impactLifetime);
            }

            ReleaseTrail();
        }

        private void ReleaseTrail()
        {
            if (!_trail) return;
            _trail.transform.SetParent(null, true);

            float linger = 0f;
            foreach (TrailRenderer renderer in _trail.GetComponentsInChildren<TrailRenderer>())
            {
                renderer.emitting = false;
                linger = Mathf.Max(linger, renderer.time);
            }

            foreach (ParticleSystem system in _trail.GetComponentsInChildren<ParticleSystem>())
            {
                system.Stop(false, ParticleSystemStopBehavior.StopEmitting);
                ParticleSystem.MainModule main = system.main;
                linger = Mathf.Max(linger, main.startLifetime.constantMax);
            }

            Destroy(_trail, linger + 0.1f);
            _trail = null;
        }
    }
}
