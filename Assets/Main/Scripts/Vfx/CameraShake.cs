using Game.Combat;
using Game.Core;
using Game.Gameplay;
using Game.Spells;
using Unity.Cinemachine;
using UnityEngine;

namespace Game.Vfx
{
    [DisallowMultipleComponent]
    public sealed class CameraShake : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Общий множитель всей тряски.")] private float _gain = 1f;
        [SerializeField, Min(0f), Tooltip("Потолок силы одного толчка.")] private float _maxForce = 0.8f;

        [Header("Взрывы и удары по миру (слабеют с расстоянием)")]
        [SerializeField, Min(0f), Tooltip("Сила взрыва на единицу радиуса.")] private float _explosionPerRadius = 0.07f;
        [SerializeField, Min(0f), Tooltip("Множитель, если взрыв подбросил самого игрока (рокетджамп).")] private float _rocketJumpBonus = 1.4f;
        [SerializeField, Min(0f)] private float _stoneImpact = 0.45f;
        [SerializeField, Min(1f), Tooltip("Дальше этого расстояния взрывы почти не трясут.")] private float _falloffDistance = 35f;

        [Header("Толчки игрока")]
        [SerializeField, Min(0f)] private float _teleport = 0.2f;
        [SerializeField, Min(0f)] private float _kill = 0.07f;
        [SerializeField, Min(0f)] private float _ricochet = 0.1f;
        [SerializeField, Min(0f)] private float _coin = 0.05f;
        [SerializeField, Min(0f)] private float _playerHurt = 0.3f;

        private CinemachineImpulseSource _world;
        private CinemachineImpulseSource _local;
        private Ricochet _ricochetSource;
        private HealthComponent _health;

        private void Awake()
        {
            _health = GetComponentInParent<HealthComponent>();
            _ricochetSource = GetComponentInParent<Ricochet>();
            EnsureListener();

            _world = CreateSource("World Shake", CinemachineImpulseDefinition.ImpulseShapes.Explosion,
                CinemachineImpulseDefinition.ImpulseTypes.Dissipating, 0.4f);
            _local = CreateSource("Local Shake", CinemachineImpulseDefinition.ImpulseShapes.Bump,
                CinemachineImpulseDefinition.ImpulseTypes.Uniform, 0.2f);
        }

        private void OnEnable()
        {
            EventBus.Subscribe<ExplosionEvent>(OnExplosion);
            EventBus.Subscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Subscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Subscribe<KillEvent>(OnKill);
            EventBus.Subscribe<DamageEvent>(OnDamage);
            EventBus.Subscribe<DeflectEvent>(OnDeflect);
            if (_ricochetSource) _ricochetSource.Ricocheted += OnRicochet;
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<ExplosionEvent>(OnExplosion);
            EventBus.Unsubscribe<StoneImpactEvent>(OnStoneImpact);
            EventBus.Unsubscribe<LightningTeleportEvent>(OnTeleport);
            EventBus.Unsubscribe<KillEvent>(OnKill);
            EventBus.Unsubscribe<DamageEvent>(OnDamage);
            EventBus.Unsubscribe<DeflectEvent>(OnDeflect);
            if (_ricochetSource) _ricochetSource.Ricocheted -= OnRicochet;
        }

        private void OnExplosion(ExplosionEvent evt)
        {
            float force = evt.Radius * _explosionPerRadius * (evt.OwnerLaunched ? _rocketJumpBonus : 1f);
            World(evt.Point, force);
        }

        private void OnStoneImpact(StoneImpactEvent evt) =>
            World(evt.Point, _stoneImpact * Mathf.Lerp(0.6f, 1.3f, Mathf.Clamp01(evt.FallHeight / 12f)));

        private void OnTeleport(LightningTeleportEvent evt) => Local(_teleport * (evt.Killed ? 1.3f : 1f));

        private void OnKill(KillEvent evt)
        {
            if (evt.Hit.AttackerTeam == Team.Player && evt.Hit.Target && evt.Hit.Target.Team == Team.Enemy) Local(_kill);
        }

        private void OnDamage(DamageEvent evt)
        {
            HitInfo hit = evt.Hit;
            if (!hit.Target || hit.Target != _health || hit.Type == DamageType.Fall || hit.DamageDealt <= 0f) return;
            Local(_playerHurt * (hit.IsLethal ? 1.5f : 1f));
        }

        private void OnDeflect(DeflectEvent evt) => Local(_coin);

        private void OnRicochet(RicochetEvent evt) => Local(_ricochet * Mathf.Max(1f, evt.Boost));

        private void World(Vector3 point, float force)
        {
            force = Mathf.Min(force * _gain, _maxForce);
            if (force <= 0.001f || !_world) return;
            _world.ImpulseDefinition.DissipationDistance = _falloffDistance;
            _world.GenerateImpulseAtPositionWithVelocity(point, RandomDirection() * force);
        }

        private void Local(float force)
        {
            force = Mathf.Min(force * _gain, _maxForce);
            if (force <= 0.001f || !_local) return;
            _local.GenerateImpulseAtPositionWithVelocity(transform.position, RandomDirection() * force);
        }

        private static Vector3 RandomDirection()
        {
            Vector3 direction = Random.onUnitSphere;
            direction.y = -Mathf.Abs(direction.y) - 0.3f;
            return direction.normalized;
        }

        private void EnsureListener()
        {
            var camera = GetComponentInParent<Movement>()?.GetComponentInChildren<CinemachineCamera>(true);
            if (!camera) camera = GetComponentInChildren<CinemachineCamera>(true);
            if (!camera || camera.GetComponent<CinemachineImpulseListener>()) return;

            var listener = camera.gameObject.AddComponent<CinemachineImpulseListener>();
            listener.ApplyAfter = CinemachineCore.Stage.Aim;
            listener.ChannelMask = 1;
            listener.Gain = 1f;
            listener.Use2DDistance = false;
            listener.UseCameraSpace = true;
            listener.ReactionSettings = new CinemachineImpulseListener.ImpulseReaction
            {
                AmplitudeGain = 1f,
                FrequencyGain = 1f,
                Duration = 1f,
            };
        }

        private CinemachineImpulseSource CreateSource(string sourceName, CinemachineImpulseDefinition.ImpulseShapes shape,
            CinemachineImpulseDefinition.ImpulseTypes type, float duration)
        {
            var go = new GameObject(sourceName);
            go.transform.SetParent(transform, false);
            var source = go.AddComponent<CinemachineImpulseSource>();
            CinemachineImpulseDefinition definition = source.ImpulseDefinition;
            definition.ImpulseChannel = 1;
            definition.ImpulseShape = shape;
            definition.ImpulseType = type;
            definition.ImpulseDuration = duration;
            definition.DissipationDistance = _falloffDistance;
            definition.DissipationRate = 0.4f;
            definition.OnValidate();
            return source;
        }
    }
}
