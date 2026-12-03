using UnityEngine;

namespace Game.Combat
{
    /// <summary>Кого можно отбросить. Реализуют враги (ИИ сам решает, как гасить толчок).</summary>
    public interface IKnockbackReceiver
    {
        /// <param name="velocity">Скорость толчка, ед./с.</param>
        void ApplyKnockback(Vector3 velocity);
    }

    /// <summary>Толчок от снарядов и взрывов: сначала IKnockbackReceiver, иначе неподвижный Rigidbody.</summary>
    public static class Knockback
    {
        /// <returns>True, если цель отбросило.</returns>
        public static bool Apply(Component target, Vector3 velocity)
        {
            if (!target || velocity.sqrMagnitude < 0.0001f) return false;

            var receiver = target.GetComponentInParent<IKnockbackReceiver>();
            if (receiver != null)
            {
                receiver.ApplyKnockback(velocity);
                return true;
            }

            Rigidbody body = target.GetComponentInParent<Rigidbody>();
            if (body && !body.isKinematic)
            {
                body.AddForce(velocity, ForceMode.VelocityChange);
                return true;
            }

            return false;
        }
    }
}
