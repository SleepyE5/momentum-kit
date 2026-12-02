using UnityEngine;

namespace SleepyE5.MomentumKit.States
{
    /// <summary>Fixed-speed burst in a locked direction, without gravity.</summary>
    public sealed class DashState : IMotorState
    {
        public MotorStateId Id => MotorStateId.Dash;

        public void Enter(MotorContext context)
        {
            context.DashTimer = context.Config.DashDuration;
            ApplyLockedVelocity(context, 1f);
        }

        public void Tick(MotorContext context, in MotorFrameInput input, float deltaTime)
        {
            ApplyLockedVelocity(context, 1f);
        }

        public void Exit(MotorContext context)
        {
            MotorConfig config = context.Config;
            bool blockedIntoWall = context.Contact.BlockedPlanar;

            // No momentum is kept after hitting a wall.
            float keep = blockedIntoWall ? 0f : config.DashEndMomentumMultiplier;
            ApplyLockedVelocity(context, keep);

            context.DashTimer = 0f;
            context.DashCooldownTimer = config.DashCooldown;
            context.ApexWindowAllowed = false;
            context.Events.Enqueue(MotorEventType.DashEnded, valueA: keep);

            if (!blockedIntoWall && !context.Grounded && keep > 0f)
            {
                context.Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.DashMomentum);
            }
        }

        /// <summary>DashDirection is (x, y) in 2D and (x, z) in 3D.</summary>
        static void ApplyLockedVelocity(MotorContext context, float scale)
        {
            float speed = context.Config.DashSpeed * scale;
            Vector2 direction = context.DashDirection;

            if (context.Space == MotorSpace.TwoDimensional)
            {
                context.PlanarVelocity = new Vector2(direction.x * speed, 0f);
                context.VerticalVelocity = direction.y * speed;
            }
            else
            {
                context.PlanarVelocity = direction * speed;
                context.VerticalVelocity = 0f;
            }
        }
    }
}
