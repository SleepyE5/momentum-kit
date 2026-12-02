namespace SleepyE5.MomentumKit.States
{
    /// <summary>Standing on something. Entering it refills air dashes and air jumps.</summary>
    public sealed class GroundedState : IMotorState
    {
        public MotorStateId Id => MotorStateId.Grounded;

        public void Enter(MotorContext context)
        {
            context.VerticalVelocity = 0f;
            context.ApexWindowAllowed = false;
            context.ApexHangReported = false;
            context.CornerCorrectionReported = false;
            context.WallStickTimer = 0f;
            context.AirDashesRemaining = context.Config.MaxAirDashes;
            context.AirJumpsRemaining = context.Config.MaxAirJumps;
        }

        public void Tick(MotorContext context, in MotorFrameInput input, float deltaTime)
        {
            context.ApplyHorizontalDrive();
        }

        public void Exit(MotorContext context)
        {
        }
    }
}
