using UnityEngine;

namespace Game.Enemies
{
    public abstract class MovementStrategy
    {
        public abstract Vector3 GetDirection(Enemy enemy);

        protected static Vector3 Toward(Enemy enemy, Vector3 point, float stopDistance)
        {
            Vector3 delta = point - enemy.transform.position;
            if (!enemy.Motor.Flying) delta.y = 0f;
            float distance = delta.magnitude;
            if (distance <= stopDistance || distance < 0.0001f) return Vector3.zero;
            return delta / distance;
        }
    }

    public sealed class StandStill : MovementStrategy
    {
        public override Vector3 GetDirection(Enemy enemy) => Vector3.zero;
    }

    public sealed class MoveToPoint : MovementStrategy
    {
        public Vector3 Point;
        public float StopDistance;

        public MoveToPoint(float stopDistance) => StopDistance = stopDistance;

        public override Vector3 GetDirection(Enemy enemy) => Toward(enemy, Point, StopDistance);
    }

    public sealed class ChaseTarget : MovementStrategy
    {
        public float StopDistance;

        public ChaseTarget(float stopDistance) => StopDistance = stopDistance;

        public override Vector3 GetDirection(Enemy enemy) => Toward(enemy, enemy.Vision.LastSeenPosition, StopDistance);
    }

    public sealed class KeepDistance : MovementStrategy
    {
        public float Min;
        public float Max;
        public float Strafe;
        public float StrafeFlipTime;

        private float _strafeSign = 1f;
        private float _nextFlip;

        public KeepDistance(float min, float max, float strafe = 0.6f, float strafeFlipTime = 2.5f)
        {
            Min = min;
            Max = max;
            Strafe = strafe;
            StrafeFlipTime = strafeFlipTime;
        }

        public override Vector3 GetDirection(Enemy enemy)
        {
            Vector3 delta = enemy.Vision.LastSeenPosition - enemy.transform.position;
            delta.y = 0f;
            float distance = delta.magnitude;
            if (distance < 0.0001f) return Vector3.zero;
            Vector3 toward = delta / distance;

            if (distance > Max) return toward;
            if (distance < Min) return -toward;
            if (Strafe <= 0f || !enemy.Vision.CanSee) return Vector3.zero;

            if (Time.time >= _nextFlip)
            {
                _strafeSign = Random.value < 0.5f ? -1f : 1f;
                _nextFlip = Time.time + StrafeFlipTime * Random.Range(0.6f, 1.4f);
            }

            return Vector3.Cross(Vector3.up, toward) * (_strafeSign * Strafe);
        }
    }

    public sealed class Hover : MovementStrategy
    {
        private readonly MovementStrategy _inner;
        private readonly LayerMask _ground;
        public float Height;
        public float Gain;

        public Hover(MovementStrategy inner, float height, LayerMask ground, float gain = 1.5f)
        {
            _inner = inner;
            Height = height;
            _ground = ground;
            Gain = gain;
        }

        public override Vector3 GetDirection(Enemy enemy)
        {
            Vector3 direction = _inner.GetDirection(enemy);
            direction.y = 0f;

            Vector3 origin = enemy.transform.position;
            float altitude = Physics.Raycast(origin, Vector3.down, out RaycastHit hit, Height * 3f, _ground,
                QueryTriggerInteraction.Ignore) ? hit.distance : Height * 3f;
            direction.y = Mathf.Clamp((Height - altitude) * Gain, -1f, 1f);
            return direction;
        }
    }
}
