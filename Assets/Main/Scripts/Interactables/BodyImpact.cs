using System.Collections.Generic;
using Game.Spells;
using UnityEngine;

namespace Game.Interactables
{
    public sealed class BodyImpact : MonoBehaviour
    {
        [SerializeField, Tooltip("Пусто — ищется в родителях.")] private Movement _movement;
        [SerializeField, Tooltip("Пусто — ищется в детях игрока. Удар камнем вниз всегда ломает люки.")] private StoneSpell _stone;
        [SerializeField, Min(0f), Tooltip("Падение быстрее этого (ед./с) пробивает люки и мусор под ногами.")] private float _fallSpeed = 18f;
        [SerializeField, Min(0f), Tooltip("Взлёт быстрее этого (ед./с) — рокетджамп, сундук — пробивает люки над головой. Обычный прыжок ≈ 13.")]
        private float _riseSpeed = 14f;
        [SerializeField, Min(0f), Tooltip("Насколько дальше капсулы игрока бьёт, м.")] private float _reach = 0.4f;
        [SerializeField] private LayerMask _mask = Physics.DefaultRaycastLayers;

        private readonly List<(Collider Collider, Vector3 Point)> _found = new();
        private readonly HashSet<Object> _struck = new();
        private CharacterController _controller;

        private void Awake()
        {
            if (!_movement) _movement = GetComponentInParent<Movement>();
            if (!_stone) _stone = (_movement ? _movement.transform : transform).GetComponentInChildren<StoneSpell>(true);
            if (_movement) _controller = _movement.GetComponent<CharacterController>();
        }

        private void LateUpdate()
        {
            if (!_movement || !_controller || _movement.Frozen) return;

            Vector3 velocity = _movement.Velocity;
            bool slamming = _stone && _stone.Current == StoneSpell.Phase.Fall;
            ImpactKind? kind = slamming || velocity.y <= -_fallSpeed ? ImpactKind.Fall
                : velocity.y >= _riseSpeed ? ImpactKind.Rise
                : null;
            if (kind == null)
            {
                _struck.Clear();
                return;
            }

            Vector3 direction = kind == ImpactKind.Fall ? Vector3.down : Vector3.up;
            float speed = Mathf.Abs(velocity.y);
            BodySweep.Collect(_controller, direction, speed * Time.deltaTime * 2f, _reach, _mask, _found);
            foreach ((Collider collider, Vector3 point) in _found)
            {
                var target = collider.GetComponentInParent<IDashTarget>();
                if (target == null || !_struck.Add((Object)target)) continue;
                target.OnDashHit(new DashHit(_movement.gameObject, point, direction, speed, kind.Value));
            }
        }
    }
}
