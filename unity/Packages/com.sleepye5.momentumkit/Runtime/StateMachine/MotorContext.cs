using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>Shared state and movement formulas used by the state classes.</summary>
    public sealed class MotorContext
    {
        public MotorConfig Config;
        public IMovementSurface Surface;
        public MotorEventQueue Events;
        public MotorSpace Space;

        public Vector2 PlanarVelocity;
        public float VerticalVelocity;

        public float CoyoteTimer;
        public float JumpBufferTimer;
        public float DashTimer;
        public float DashCooldownTimer;
        public float WallStickTimer;
        public float WallJumpLockoutTimer;

        public int AirDashesRemaining;
        public int AirJumpsRemaining;
        public bool ApexWindowAllowed;
        public bool JumpHeldAtTakeoff;
        public bool LastJumpUsedCoyote;
        public bool LastJumpUsedBuffer;
        public bool CornerCorrectionReported;
        public bool ApexHangReported;

        public Vector2 DashDirection;

        public bool Grounded;
        public int WallNormalX;
        public Vector2 WallDirection;
        public bool TouchingWall;
        public MotorContact Contact;
        public MotorFrameInput Input;
        public float DeltaTime;
        public float Time;
        public float TimeInState;
        public int TickCount;
        public int DroppedTicks;
        public MotorStateId CurrentState;

        /// <summary>True while the apex hang applies.</summary>
        public bool IsInApexWindow
        {
            get
            {
                return ApexWindowAllowed
                    && CurrentState != MotorStateId.Grounded
                    && CurrentState != MotorStateId.Dash
                    && Mathf.Abs(VerticalVelocity) <= Config.ApexVelocityThreshold;
            }
        }

        /// <summary>Spec 11.4. Never overshoots.</summary>
        public static float Approach(float current, float target, float maxDelta)
        {
            float delta = target - current;
            if (Mathf.Abs(delta) <= maxDelta)
            {
                return target;
            }

            return current + (delta > 0f ? maxDelta : -maxDelta);
        }

        /// <summary>Spec 5.1.</summary>
        public void ApplyHorizontalDrive()
        {
            float dt = DeltaTime;
            Vector2 move = Input.Move;

            if (Space == MotorSpace.TwoDimensional)
            {
                move.y = 0f;
            }

            float moveSqr = move.sqrMagnitude;
            bool hasInput = moveSqr > Config.InputDeadzone * Config.InputDeadzone;

            if (WallJumpLockoutTimer > 0f)
            {
                return;
            }

            if (!hasInput)
            {
                float decel = CurrentState == MotorStateId.Grounded ? Config.GroundDeceleration : Config.AirDeceleration;
                float brakeLimit = decel * dt;
                PlanarVelocity = new Vector2(Approach(PlanarVelocity.x, 0f, brakeLimit), Approach(PlanarVelocity.y, 0f, brakeLimit));
                return;
            }

            Vector2 direction = move.normalized;
            bool turning = Vector2.Dot(PlanarVelocity, direction) < 0f;

            float accel = CurrentState == MotorStateId.Grounded
                ? (turning ? Config.GroundTurnAcceleration : Config.GroundAcceleration)
                : (turning ? Config.AirTurnAcceleration : Config.AirAcceleration);

            float maxSpeed = Config.MaxSpeed;
            if (IsInApexWindow)
            {
                maxSpeed *= Config.ApexSpeedBonus;
            }

            Vector2 target = direction * maxSpeed;
            float limit = accel * dt;

            PlanarVelocity = new Vector2(
                Approach(PlanarVelocity.x, target.x, limit),
                Approach(PlanarVelocity.y, target.y, limit));
        }

        /// <summary>Spec 5.2, first match wins. Returns the gravity scale that was used.</summary>
        public float ApplyGravity()
        {
            float dt = DeltaTime;
            float scale;
            float gravity;

            if (CurrentState == MotorStateId.Dash)
            {
                return 0f;
            }

            if (VerticalVelocity > 0f && !Input.JumpHeld)
            {
                scale = Config.JumpCutGravityMultiplier;
                gravity = Config.BaseGravityMagnitude * scale;
            }
            else if (IsInApexWindow)
            {
                scale = Config.ApexGravityMultiplier;
                gravity = Config.BaseGravityMagnitude * scale;
                if (!ApexHangReported)
                {
                    ApexHangReported = true;
                    Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.ApexHang);
                }
            }
            else if (VerticalVelocity < 0f)
            {
                scale = Config.FallGravityMultiplier;
                gravity = Config.BaseGravityMagnitude * scale;
            }
            else
            {
                scale = 1f;
                gravity = Config.BaseGravityMagnitude;
            }

            VerticalVelocity -= gravity * dt;
            return scale;
        }

        /// <summary>Spec 7.1. Used by ground, coyote and buffered jumps.</summary>
        public void ApplyJump()
        {
            VerticalVelocity = Config.InitialJumpVelocity;
            CoyoteTimer = 0f;
            JumpBufferTimer = 0f;
            JumpHeldAtTakeoff = Input.JumpHeld;
            ApexWindowAllowed = true;
            CornerCorrectionReported = false;
            ApexHangReported = false;

            LastJumpUsedCoyote = false;
            LastJumpUsedBuffer = false;
        }

        /// <summary>Spec 8.</summary>
        public void ApplyWallJump()
        {
            Vector2 impulse = Config.WallJumpVelocity;
            Vector2 alongWall = PlanarVelocity - WallDirection * Vector2.Dot(PlanarVelocity, WallDirection);
            PlanarVelocity = alongWall - WallDirection * impulse.x;
            VerticalVelocity = impulse.y;
            WallJumpLockoutTimer = Config.WallJumpControlLockTime;
            CoyoteTimer = 0f;
            JumpBufferTimer = 0f;
            ApexWindowAllowed = true;
            LastJumpUsedCoyote = false;
            LastJumpUsedBuffer = false;
        }

        /// <summary>Spec 10.</summary>
        public Vector2 ResolveDashDirection()
        {
            Vector2 move = Input.Move;

            if (Space == MotorSpace.TwoDimensional)
            {
                if (!Config.AllowDiagonalDash)
                {
                    float x = move.x != 0f ? Mathf.Sign(move.x) : 1f;
                    return new Vector2(x, 0f);
                }

                if (move.sqrMagnitude <= Config.InputDeadzone * Config.InputDeadzone)
                {
                    return new Vector2(1f, 0f);
                }

                return move.normalized;
            }

            if (!Config.AllowDiagonalDash)
            {
                if (move.sqrMagnitude <= Config.InputDeadzone * Config.InputDeadzone)
                {
                    return FallbackFacing();
                }

                return Mathf.Abs(move.x) >= Mathf.Abs(move.y)
                    ? new Vector2(Mathf.Sign(move.x), 0f)
                    : new Vector2(0f, Mathf.Sign(move.y));
            }

            if (move.sqrMagnitude <= Config.InputDeadzone * Config.InputDeadzone)
            {
                return FallbackFacing();
            }

            return move.normalized;
        }

        /// <summary>No input: dash where the body is heading, or +X when standing still.</summary>
        Vector2 FallbackFacing()
        {
            if (Space == MotorSpace.ThreeDimensional && PlanarVelocity.sqrMagnitude > Config.InputDeadzone * Config.InputDeadzone)
            {
                return PlanarVelocity.normalized;
            }

            return new Vector2(1f, 0f);
        }

        public void ResetVelocity()
        {
            PlanarVelocity = Vector2.zero;
            VerticalVelocity = 0f;
            DashDirection = Vector2.zero;
        }

        public void Teleport(Vector3 worldPosition)
        {
            Surface?.Teleport(worldPosition);
        }
    }
}
