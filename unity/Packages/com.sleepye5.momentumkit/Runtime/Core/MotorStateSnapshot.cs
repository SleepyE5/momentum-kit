using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>Read-only copy of the simulation state after a tick.</summary>
    public readonly struct MotorStateSnapshot
    {
        public readonly MotorStateId State;
        public readonly Vector2 PlanarVelocity;
        public readonly float VerticalVelocity;

        /// <summary>Planar speed plus absolute vertical speed.</summary>
        public readonly float Speed;

        public readonly float RemainingCoyoteTime;
        public readonly float RemainingJumpBufferTime;
        public readonly float RemainingDashCooldown;
        public readonly float RemainingWallStickTime;
        public readonly float RemainingWallJumpLockout;
        public readonly int AirDashesRemaining;
        public readonly int AirJumpsRemaining;

        public readonly bool IsAtJumpApex;
        public readonly bool IsGrounded;
        public readonly int WallNormalX;

        /// <summary>Set by the last jump, cleared by the next.</summary>
        public readonly bool LastJumpUsedCoyote;

        /// <summary>Set by the last jump, cleared by the next.</summary>
        public readonly bool LastJumpUsedBuffer;

        public readonly float TimeInState;
        public readonly float Time;
        public readonly int TickCount;

        /// <summary>Ticks skipped because the frame was longer than MaxSubSteps.</summary>
        public readonly int DroppedTicks;

        public readonly int DroppedEventCount;

        public MotorStateSnapshot(
            MotorStateId state,
            Vector2 planarVelocity,
            float verticalVelocity,
            float speed,
            float remainingCoyoteTime,
            float remainingJumpBufferTime,
            float remainingDashCooldown,
            float remainingWallStickTime,
            float remainingWallJumpLockout,
            int airDashesRemaining,
            bool isAtJumpApex,
            bool isGrounded,
            int wallNormalX,
            bool lastJumpUsedCoyote,
            bool lastJumpUsedBuffer,
            float timeInState,
            float time,
            int tickCount,
            int droppedTicks,
            int droppedEventCount,
            int airJumpsRemaining = 0)
        {
            State = state;
            PlanarVelocity = planarVelocity;
            VerticalVelocity = verticalVelocity;
            Speed = speed;
            RemainingCoyoteTime = remainingCoyoteTime;
            RemainingJumpBufferTime = remainingJumpBufferTime;
            RemainingDashCooldown = remainingDashCooldown;
            RemainingWallStickTime = remainingWallStickTime;
            RemainingWallJumpLockout = remainingWallJumpLockout;
            AirDashesRemaining = airDashesRemaining;
            AirJumpsRemaining = airJumpsRemaining;
            IsAtJumpApex = isAtJumpApex;
            IsGrounded = isGrounded;
            WallNormalX = wallNormalX;
            LastJumpUsedCoyote = lastJumpUsedCoyote;
            LastJumpUsedBuffer = lastJumpUsedBuffer;
            TimeInState = timeInState;
            Time = time;
            TickCount = tickCount;
            DroppedTicks = droppedTicks;
            DroppedEventCount = droppedEventCount;
        }
    }
}
