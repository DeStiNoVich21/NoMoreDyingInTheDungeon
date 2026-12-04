using System;
using UnityEngine;

namespace Game.Animations
{
    [Serializable]
    public sealed class IdleSpeedScaler
    {
        [SerializeField, Tooltip("Скорость проигрывания покоя, когда игрок стоит.")]
        private float _atRest = 1f;
        [SerializeField, Tooltip("Скорость проигрывания покоя на опорной скорости игрока и выше.")]
        private float _atFullSpeed = 3f;
        [SerializeField, Min(0.1f), Tooltip("Горизонтальная скорость игрока (м/с), на которой покой играет быстрее всего.")]
        private float _referenceSpeed = 14f;
        [SerializeField, Min(0f), Tooltip("Плавность изменения, больше — резче.")]
        private float _smoothing = 6f;

        private float _current = 1f;

        public void Apply(Animator animator, int idleHash, Movement movement)
        {
            if (!animator) return;
            bool idle = idleHash != 0 && IsIn(animator, idleHash);
            if (!idle)
            {
                _current = _atRest;
                animator.speed = 1f;
                return;
            }

            Vector3 velocity = movement ? movement.Velocity : Vector3.zero;
            float k = Mathf.Clamp01(new Vector2(velocity.x, velocity.z).magnitude / _referenceSpeed);
            float target = Mathf.Lerp(_atRest, _atFullSpeed, k);
            _current = _smoothing > 0f ? Mathf.Lerp(_current, target, 1f - Mathf.Exp(-_smoothing * Time.deltaTime)) : target;
            animator.speed = _current;
            Loop(animator, idleHash);
        }

        private static void Loop(Animator animator, int hash)
        {
            if (animator.IsInTransition(0)) return;
            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            if (!info.loop && info.normalizedTime >= 1f) animator.Play(hash, 0, info.normalizedTime % 1f);
        }

        private static bool IsIn(Animator animator, int hash)
        {
            if (animator.IsInTransition(0))
            {
                AnimatorStateInfo next = animator.GetNextAnimatorStateInfo(0);
                return next.shortNameHash == hash || next.fullPathHash == hash;
            }

            AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
            return info.shortNameHash == hash || info.fullPathHash == hash;
        }
    }
}
