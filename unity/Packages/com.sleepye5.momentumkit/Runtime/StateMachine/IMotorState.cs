namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// One state of the platformer. States are created once and reused, so they must not allocate or
    /// hold per-run data.
    /// </summary>
    public interface IMotorState
    {
        MotorStateId Id { get; }

        void Enter(MotorContext context);

        /// <summary>Sets velocity for this tick. Moving the body happens afterwards.</summary>
        void Tick(MotorContext context, in MotorFrameInput input, float deltaTime);

        void Exit(MotorContext context);
    }
}
