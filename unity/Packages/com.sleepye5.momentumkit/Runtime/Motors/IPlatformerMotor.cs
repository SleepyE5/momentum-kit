using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>What the 2D and 3D platformer motors have in common.</summary>
    public interface IPlatformerMotor
    {
        MotorSpace Space { get; }

        /// <summary>The runtime clone of the assigned config.</summary>
        MotorConfig Config { get; }

        MotorStateMachine StateMachine { get; }

        bool IsInitialised { get; }

        MotorStateSnapshot Snapshot { get; }

        MotorStateId StateId { get; }

        /// <summary>(x, z) in 3D, (x, 0) in 2D. Metres per second.</summary>
        Vector2 PlanarVelocity { get; }

        float VerticalVelocity { get; }

        bool IsGrounded { get; }

        /// <summary>Side the wall is on: +1 right, -1 left, 0 none.</summary>
        int WallNormalX { get; }

        /// <summary>+1 or -1, for flipping a sprite.</summary>
        int Facing { get; }

        Vector3 WorldPosition { get; }

        /// <summary>Returns false when all observer slots are taken.</summary>
        bool Subscribe(Action<MotorEvent> observer);

        void Unsubscribe(Action<MotorEvent> observer);

        /// <summary>Moves the body to a spawn point without firing events.</summary>
        void Respawn(Vector3 worldPosition);

        void Respawn(Vector3 worldPosition, MotorStateId initial);

        /// <summary>Swaps the config at runtime, keeping velocity, timers and state.</summary>
        bool ApplyConfig(MotorConfig config);

        /// <summary>Advances the simulation with the given input instead of sampling it.</summary>
        void Step(float deltaTime, in MotorFrameInput input);
    }
}
