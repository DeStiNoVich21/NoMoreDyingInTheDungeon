using Game.Audio;
using Game.Core;
using UnityEngine;

namespace Game.Combat
{
    /// <summary>Scene-wide hit stop and sounds driven by combat events. Put one in the scene.</summary>
    public sealed class CombatFeedback : MonoBehaviour
    {
        [System.Serializable]
        private struct HitStopSettings
        {
            [Min(0f)] public float Duration;
            [Range(0f, 1f)] public float TimeScale;
            [Min(0f)] public float Recover;

            public HitStopSettings(float duration, float timeScale, float recover)
            {
                Duration = duration;
                TimeScale = timeScale;
                Recover = recover;
            }

            public void Play()
            {
                if (Duration > 0f) TimeManager.HitStop(Duration, TimeScale, Recover);
            }
        }

        [Header("Hit stop")]
        [SerializeField] private HitStopSettings _enemyHit = new(0.03f, 0.1f, 0.02f);
        [SerializeField] private HitStopSettings _enemyKill = new(0.08f, 0.05f, 0.06f);
        [SerializeField] private HitStopSettings _playerHurt = new(0.2f, 0.2f, 0.1f);

        [Header("Sounds")]
        [SerializeField] private EventSound _enemyHitSound;
        [SerializeField] private EventSound _enemyKillSound;
        [SerializeField] private EventSound _playerHurtSound;

        private void OnEnable()
        {
            EventBus.Subscribe<DamageEvent>(OnDamage);
            EventBus.Subscribe<KillEvent>(OnKill);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DamageEvent>(OnDamage);
            EventBus.Unsubscribe<KillEvent>(OnKill);
        }

        private void OnDamage(DamageEvent evt)
        {
            HitInfo hit = evt.Hit;
            if (!hit.Target) return;

            if (hit.Target.Team == Team.Player)
            {
                if (hit.Type == DamageType.Fall) return;
                _playerHurt.Play();
                if (_playerHurtSound) AudioManager.Instance.Play(_playerHurtSound);
            }
            else if (!hit.IsLethal)
            {
                _enemyHit.Play();
                if (_enemyHitSound) AudioManager.Instance.PlayAt(_enemyHitSound, hit.GetPosition());
            }
        }

        private void OnKill(KillEvent evt)
        {
            HitInfo hit = evt.Hit;
            if (!hit.Target || hit.Target.Team == Team.Player) return;

            _enemyKill.Play();
            if (_enemyKillSound) AudioManager.Instance.PlayAt(_enemyKillSound, hit.GetPosition());
        }
    }
}
