using UnityEngine;

namespace SleepyE5.MomentumKit.States
{
    /// <summary>Sliding down a wall at a capped speed.</summary>
    public sealed class WallSlideState : IMotorState
    {
        public MotorStateId Id => MotorStateId.WallSlide;

        public void Enter(MotorContext context)
        {
            MotorConfig config = context.Config;
            context.WallStickTimer = config.WallStickTime;
            context.VerticalVelocity = Mathf.Max(context.VerticalVelocity, -config.WallSlideMaxSpeed);
        }

        public void Tick(MotorContext context, in MotorFrameInput input, float deltaTime)
        {
            MotorConfig config = context.Config;

            context.ApplyHorizontalDrive();
            context.VerticalVelocity = MotorContext.Approach(
                context.VerticalVelocity,
                -config.WallSlideMaxSpeed,
                config.WallSlideAcceleration * deltaTime);

            // Pushing away from the wall ends the stick grace at once.
            if (Vector2.Dot(input.Move, context.WallDirection) < -config.InputDeadzone)
            {
                context.WallStickTimer = 0f;
            }
        }

        public void Exit(MotorContext context)
        {
        }
    }
}
