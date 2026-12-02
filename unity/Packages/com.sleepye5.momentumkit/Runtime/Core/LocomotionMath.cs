using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>Movement maths shared by the first-person, third-person and top-down motors.</summary>
    public static class LocomotionMath
    {
        /// <summary>Moves current toward target by at most maxDelta without overshooting.</summary>
        public static float Approach(float current, float target, float maxDelta)
        {
            return Mathf.MoveTowards(current, target, maxDelta);
        }

        /// <summary>
        /// Accelerates toward a desired velocity, with separate rates for speeding up, slowing down
        /// and turning around.
        /// </summary>
        public static Vector2 Drive(Vector2 current, Vector2 desired, float acceleration,
            float deceleration, float turnAcceleration, float deltaTime)
        {
            Vector2 delta = desired - current;
            if (delta.sqrMagnitude < 1e-12f)
            {
                return current;
            }

            float rate;
            bool opposing = Vector2.Dot(current, desired) < 0f;
            if (desired.sqrMagnitude < current.sqrMagnitude)
            {
                rate = opposing ? turnAcceleration : deceleration;
            }
            else
            {
                rate = opposing ? turnAcceleration : acceleration;
            }

            return current + delta.normalized * Mathf.Min(delta.magnitude, rate * deltaTime);
        }

        public static Vector2 ClampToCircle(Vector2 velocity, float maxSpeed)
        {
            return Vector2.ClampMagnitude(velocity, maxSpeed);
        }

        /// <summary>
        /// One gravity step, capped at maxFallSpeed. Apply the result to position
        /// afterwards.
        /// </summary>
        public static float ApplyGravity(float verticalVelocity, float gravityMagnitude, float deltaTime,
            float maxFallSpeed)
        {
            float next = verticalVelocity - gravityMagnitude * deltaTime;
            return Mathf.Max(next, -Mathf.Abs(maxFallSpeed));
        }

        /// <summary>
        /// Maps stick input onto the ground plane. The basis is flattened so looking at the floor
        /// does not slow you down. Returns (world X, world Z).
        /// </summary>
        public static Vector2 BasisMove(Vector3 forward, Vector3 right, Vector2 input)
        {
            Vector3 flatForward = forward;
            flatForward.y = 0f;
            Vector3 flatRight = right;
            flatRight.y = 0f;

            if (flatForward.sqrMagnitude < 1e-6f)
            {
                flatForward = Vector3.forward;
            }

            if (flatRight.sqrMagnitude < 1e-6f)
            {
                flatRight = Vector3.right;
            }

            Vector3 direction = flatForward.normalized * input.y + flatRight.normalized * input.x;
            return Vector2.ClampMagnitude(new Vector2(direction.x, direction.z), 1f);
        }

        /// <summary>Turns toward an angle the short way round. A rate of zero freezes the angle.</summary>
        public static float TurnToward(float currentDegrees, float targetDegrees, float maxDegreesPerSecond,
            float deltaTime)
        {
            return Mathf.MoveTowardsAngle(currentDegrees, targetDegrees, maxDegreesPerSecond * deltaTime);
        }

        /// <summary>Radial deadzone, rescaled so full tilt still reads as 1.</summary>
        public static Vector2 WithDeadzone(Vector2 raw, float deadzone)
        {
            float magnitude = raw.magnitude;
            if (magnitude <= deadzone)
            {
                return Vector2.zero;
            }

            return raw / magnitude * Mathf.Clamp01((magnitude - deadzone) / Mathf.Max(1e-6f, 1f - deadzone));
        }

        public static bool HasIntent(Vector2 input, float deadzone)
        {
            return input.sqrMagnitude > deadzone * deadzone;
        }
    }
}
