using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>What collided during one move.</summary>
    public readonly struct MotorContact
    {
        public readonly bool BlockedPlanar;

        public readonly bool BlockedUp;

        public readonly bool BlockedDown;

        public readonly int PlanarBlockSign;

        public readonly float PlanarDistanceTravelled;

        public readonly float VerticalDistanceTravelled;

        public MotorContact(
            bool blockedPlanar,
            bool blockedUp,
            bool blockedDown,
            int planarBlockSign,
            float planarDistanceTravelled,
            float verticalDistanceTravelled)
        {
            BlockedPlanar = blockedPlanar;
            BlockedUp = blockedUp;
            BlockedDown = blockedDown;
            PlanarBlockSign = planarBlockSign;
            PlanarDistanceTravelled = planarDistanceTravelled;
            VerticalDistanceTravelled = verticalDistanceTravelled;
        }

        public static MotorContact None => new MotorContact(false, false, false, 0, 0f, 0f);
    }

    /// <summary>
    /// The collision side of the simulation. Implement this to run the state machine on another
    /// physics backend.
    /// </summary>
    public interface IMovementSurface
    {
        MotorSpace Space { get; }

        /// <summary>Result of the last probe, refreshed after every move.</summary>
        bool IsGrounded { get; }

        /// <summary>Side the wall is on: +1 right, -1 left, 0 none.</summary>
        int WallNormalX { get; }

        /// <summary>
        /// Unit direction from the body into the wall, (x, z) in 3D and (x, 0) in 2D. Zero when
        /// there is none.
        /// </summary>
        Vector2 WallDirection => new Vector2(WallNormalX, 0f);

        Vector3 WorldPosition { get; }

        /// <summary>
        /// Sweeps the body. planarDelta is (x, z) in 3D and (x, 0) in 2D; verticalDelta is along
        /// world up.
        /// </summary>
        MotorContact Move(Vector2 planarDelta, float verticalDelta);

        /// <summary>Lifts the body over a ledge corner that blocked it. Returns true if it moved.</summary>
        bool TryCornerNudge(float maxUpDistance);

        /// <summary>Moves the body without sweeping or firing events.</summary>
        void Teleport(Vector3 worldPosition);

        bool IsOnMovingPlatform { get; }
    }
}
