namespace SleepyE5.MomentumKit
{
    /// <summary>State ids. They index the state array, so append new ones at the end.</summary>
    public enum MotorStateId : byte
    {
        Grounded = 0,
        Airborne = 1,
        WallSlide = 2,
        Dash = 3
    }

    public enum MotorSpace : byte
    {
        /// <summary>X/Y plane. Input y is aim only.</summary>
        TwoDimensional = 0,

        /// <summary>X/Z plane with Y up. Both input components move the body.</summary>
        ThreeDimensional = 1
    }
}
