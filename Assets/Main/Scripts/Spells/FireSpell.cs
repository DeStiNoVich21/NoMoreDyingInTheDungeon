using Game.Combat;
using UnityEngine;

namespace Game.Spells
{
    /// <summary>
    /// Огонь. Заговор — маленькие огненные шарики. Заклинание — фаербол со взрывом по площади,
    /// взрыв толкает самого игрока: выстрел себе под ноги = рокетджамп.
    /// </summary>
    public sealed class FireSpell : BasicSpell
    {
        [Header("Фаербол")]
        [SerializeField, Tooltip("Снаряд фаербола. Пусто — тот же, что у заговора.")]
        private Projectile _fireball;
        [SerializeField] private ProjectileSettings _fireballSettings = new()
        {
            Speed = 38f, Radius = 0.3f, Damage = 2f, Type = DamageType.Fire, Lifetime = 3f,
            ExplosionRadius = 4f, ExplosionDamage = 2f, ExplosionEdge = 0.5f, SelfKnockback = 17f,
            HitMask = Physics.DefaultRaycastLayers,
        };

        [SerializeField, Tooltip("Заговор отражается от своего камня-«монетки» в ближайшего врага.")]
        private bool _cantripUsesCoin = true;

        protected override void CastCantrip()
        {
            ProjectileSettings settings = _cantripSettings;
            settings.Redirectable |= _cantripUsesCoin;
            Fire(_cantripProjectile, settings);
        }

        protected override void CastSpell() => Fire(_fireball ? _fireball : _cantripProjectile, _fireballSettings);

        protected override bool CanCastSpell() => _fireball || _cantripProjectile;
    }
}
