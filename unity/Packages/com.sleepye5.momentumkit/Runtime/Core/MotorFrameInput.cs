using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// One tick of player input. In 3D Move is (x, z). In 2D Move.x drives the body and Move.y only
    /// aims a dash.
    /// </summary>
    public readonly struct MotorFrameInput
    {
        public readonly Vector2 Move;

        /// <summary>True only on the tick the key went down.</summary>
        public readonly bool JumpPressed;

        public readonly bool JumpHeld;

        /// <summary>True only on the tick the key went down.</summary>
        public readonly bool DashPressed;

        public MotorFrameInput(Vector2 move, bool jumpPressed, bool jumpHeld, bool dashPressed)
        {
            float magnitude = move.magnitude;
            if (magnitude > 1f)
            {
                move /= magnitude;
            }

            Move = move;
            JumpPressed = jumpPressed;
            JumpHeld = jumpHeld;
            DashPressed = dashPressed;
        }

        public static MotorFrameInput Neutral => new MotorFrameInput(Vector2.zero, false, false, false);

        public static MotorFrameInput Held(Vector2 move) => new MotorFrameInput(move, false, true, false);

        public MotorFrameInput WithDeadzone(float deadzone)
        {
            if (Move.sqrMagnitude <= deadzone * deadzone)
            {
                return new MotorFrameInput(Vector2.zero, JumpPressed, JumpHeld, DashPressed);
            }

            return this;
        }
    }
}
