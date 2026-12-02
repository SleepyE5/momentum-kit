namespace SleepyE5.MomentumKit.States
{
    /// <summary>Rising or falling.</summary>
    public sealed class AirborneState : IMotorState
    {
        public MotorStateId Id => MotorStateId.Airborne;

        public void Enter(MotorContext context)
        {
        }

        public void Tick(MotorContext context, in MotorFrameInput input, float deltaTime)
        {
            context.ApplyHorizontalDrive();
            context.ApplyGravity();
        }

        public void Exit(MotorContext context)
        {
        }
    }
}
