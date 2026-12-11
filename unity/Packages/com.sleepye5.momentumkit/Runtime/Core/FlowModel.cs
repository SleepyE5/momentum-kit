using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// The flow rules from docs/flow-meter.md, with no engine code in them. FlowMeter feeds it from a
    /// platformer motor; tests and your own code can drive it directly.
    /// </summary>
    public sealed class FlowModel
    {
        public const float DefaultBuildSpeedRatio = 0.7f;
        public const float DefaultBuildRate = 0.5f;
        public const float DefaultDecayDelay = 0.4f;
        public const float DefaultDecayRate = 0.6f;
        public const float DefaultChainWindow = 0.15f;
        public const float DefaultChainJumpBonus = 0.1f;
        public const float DefaultAirJumpBonus = 0.05f;
        public const float DefaultWallJumpBonus = 0.15f;
        public const float DefaultDashBonus = 0.1f;
        public const float DefaultWallBonkPenalty = 0.35f;

        public float BuildSpeedRatio = DefaultBuildSpeedRatio;
        public float BuildRate = DefaultBuildRate;
        public float DecayDelay = DefaultDecayDelay;
        public float DecayRate = DefaultDecayRate;
        public float ChainWindow = DefaultChainWindow;
        public float ChainJumpBonus = DefaultChainJumpBonus;
        public float AirJumpBonus = DefaultAirJumpBonus;
        public float WallJumpBonus = DefaultWallJumpBonus;
        public float DashBonus = DefaultDashBonus;
        public float WallBonkPenalty = DefaultWallBonkPenalty;

        float slowTimer;
        float sinceLanding = float.MaxValue;

        /// <summary>0 to 1.</summary>
        public float Value { get; private set; }

        /// <summary>
        /// speedRatio is planar speed over MaxSpeed. While holding (wall slide, dash) flow neither
        /// builds nor decays.
        /// </summary>
        public void Tick(float deltaTime, float speedRatio, bool holding)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            sinceLanding += deltaTime;

            if (holding)
            {
                slowTimer = 0f;
                return;
            }

            if (speedRatio >= BuildSpeedRatio)
            {
                slowTimer = 0f;
                Value = Mathf.Min(1f, Value + BuildRate * deltaTime);
                return;
            }

            slowTimer += deltaTime;
            if (slowTimer > DecayDelay)
            {
                Value = Mathf.Max(0f, Value - DecayRate * deltaTime);
            }
        }

        public void OnLanded()
        {
            sinceLanding = 0f;
        }

        public void OnJumped(bool airJump)
        {
            if (airJump)
            {
                Add(AirJumpBonus);
            }
            else if (sinceLanding <= ChainWindow)
            {
                Add(ChainJumpBonus);
            }
        }

        public void OnWallJumped()
        {
            Add(WallJumpBonus);
        }

        public void OnDashStarted()
        {
            Add(DashBonus);
        }

        public void OnDashEnded(bool blockedByWall)
        {
            if (blockedByWall)
            {
                Add(-WallBonkPenalty);
            }
        }

        public void Add(float amount)
        {
            Value = Mathf.Clamp01(Value + amount);
        }

        public void Reset()
        {
            Value = 0f;
            slowTimer = 0f;
            sinceLanding = float.MaxValue;
        }
    }
}
