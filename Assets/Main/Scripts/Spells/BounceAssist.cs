using UnityEngine;

namespace Game.Spells
{
    [DisallowMultipleComponent]
    public sealed class BounceAssist : MonoBehaviour
    {
        [SerializeField, Min(0f), Tooltip("Снаряд игрока после отскока от стены летит в ближайшего видимого врага в этом радиусе от точки отскока. 0 — выключено.")]
        private float _range = 10f;
        [SerializeField, Range(0f, 180f), Tooltip("Насколько сильно можно довернуть отражённый снаряд к врагу, градусы. 180 — в любую сторону.")]
        private float _maxAngle = 180f;

        public float Range => isActiveAndEnabled ? _range : 0f;
        public float MaxAngle => _maxAngle;
    }
}
