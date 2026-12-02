using System;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// Every tunable of the platformer simulation. Defaults come from docs/movement-math-spec.md
    /// section 3.
    /// </summary>
    [CreateAssetMenu(fileName = "MotorConfig", menuName = "Momentum Kit/Movement Config", order = 0)]
    public sealed class MotorConfig : ScriptableObject
    {
        const float DMaxSpeed = 11f;
        const float DGroundAcceleration = 95f;
        const float DGroundDeceleration = 110f;
        const float DGroundTurnAcceleration = 150f;
        const float DAirAcceleration = 65f;
        const float DAirDeceleration = 45f;
        const float DAirTurnAcceleration = 85f;

        const float DJumpHeight = 3.6f;
        const float DTimeToJumpApex = 0.36f;
        const float DFallGravityMultiplier = 1.65f;
        const float DJumpCutGravityMultiplier = 2.8f;
        const float DMaxFallSpeed = 24f;
        const int DMaxAirJumps = 0;

        const float DApexVelocityThreshold = 2.2f;
        const float DApexGravityMultiplier = 0.45f;
        const float DApexSpeedBonus = 1.15f;

        const float DCoyoteTime = 0.12f;
        const float DJumpBufferTime = 0.14f;
        const float DCornerCorrectionDistance = 0.28f;
        const float DWallStickTime = 0.10f;
        const float DLandEventThreshold = 1f;

        const bool DEnableWallMechanics = true;
        const float DWallSlideMaxSpeed = 3.2f;
        const float DWallSlideAcceleration = 25f;
        static readonly Vector2 DWallJumpVelocity = new Vector2(12.5f, 15.5f);
        const float DWallJumpControlLockTime = 0.14f;

        const bool DEnableDash = true;
        const bool DAllowDiagonalDash = true;
        const float DDashSpeed = 24f;
        const float DDashDuration = 0.16f;
        const float DDashCooldown = 0.25f;
        const int DMaxAirDashes = 1;
        const float DDashEndMomentumMultiplier = 0.55f;

        const float DTimeStep = 1f / 60f;
        const int DMaxSubSteps = 4;
        const float DUnitsPerMeter = 1f;
        const float DSkinWidth = 0.01f;
        const float DMaxDepenetrationDepth = 0.2f;
        const float DInputDeadzone = 0.01f;

        [Header("Run")]
        [SerializeField, Tooltip("Horizontal speed cap in m/s. Dashes ignore it.")]
        float maxSpeed = DMaxSpeed;
        [SerializeField, Tooltip("Acceleration toward the input direction while grounded.")]
        float groundAcceleration = DGroundAcceleration;
        [SerializeField, Tooltip("Braking rate with no input while grounded.")]
        float groundDeceleration = DGroundDeceleration;
        [SerializeField, Tooltip("Acceleration used when the input opposes the current velocity.")]
        float groundTurnAcceleration = DGroundTurnAcceleration;
        [SerializeField, Tooltip("Acceleration toward the input direction while airborne.")]
        float airAcceleration = DAirAcceleration;
        [SerializeField, Tooltip("Airborne braking with no input.")]
        float airDeceleration = DAirDeceleration;
        [SerializeField, Tooltip("Airborne turning rate.")]
        float airTurnAcceleration = DAirTurnAcceleration;

        [Header("Jump & Gravity")]
        [SerializeField, Min(0.05f), Tooltip("Jump height in metres. Gravity is derived from this and TimeToJumpApex.")]
        float jumpHeight = DJumpHeight;
        [SerializeField, Range(0.05f, 2f), Tooltip("Seconds from take-off to the top of the arc.")]
        float timeToJumpApex = DTimeToJumpApex;
        [SerializeField, Range(0.5f, 4f), Tooltip("Gravity multiplier while descending. Above 1 the fall is faster than the rise.")]
        float fallGravityMultiplier = DFallGravityMultiplier;
        [SerializeField, Range(1f, 6f), Tooltip("Gravity multiplier after an early jump release. Higher means shorter hops.")]
        float jumpCutGravityMultiplier = DJumpCutGravityMultiplier;
        [SerializeField, Min(1f), Tooltip("Downward speed cap in m/s.")]
        float maxFallSpeed = DMaxFallSpeed;
        [SerializeField, Range(0, 4), Tooltip("Extra jumps before landing. 1 is a double jump.")]
        int maxAirJumps = DMaxAirJumps;

        [Header("Apex Hang")]
        [SerializeField, Min(0f), Tooltip("Vertical speed window around the apex, in m/s. Inside it the hang gravity applies.")]
        float apexVelocityThreshold = DApexVelocityThreshold;
        [SerializeField, Range(0.1f, 1f), Tooltip("Gravity multiplier near the apex. Lower means a longer hang.")]
        float apexGravityMultiplier = DApexGravityMultiplier;
        [SerializeField, Range(1f, 1.5f), Tooltip("MaxSpeed multiplier near the apex.")]
        float apexSpeedBonus = DApexSpeedBonus;

        [Header("Forgiveness")]
        [SerializeField, Range(0f, 0.5f), Tooltip("Seconds after leaving the ground that a jump still counts as grounded.")]
        float coyoteTime = DCoyoteTime;
        [SerializeField, Range(0f, 0.5f), Tooltip("Seconds before landing that a jump press is stored and fired on contact.")]
        float jumpBufferTime = DJumpBufferTime;
        [SerializeField, Range(0f, 1f), Tooltip("Most the body may be lifted over a ledge corner, in metres.")]
        float cornerCorrectionDistance = DCornerCorrectionDistance;
        [SerializeField, Range(0f, 0.5f), Tooltip("Seconds the slide continues after losing the wall.")]
        float wallStickTime = DWallStickTime;
        [SerializeField, Min(0f), Tooltip("Minimum downward speed for a Landed event.")]
        float landEventThreshold = DLandEventThreshold;

        [Header("Wall Slide & Wall Jump")]
        [SerializeField] bool enableWallMechanics = DEnableWallMechanics;
        [SerializeField, Min(0.1f), Tooltip("Downward speed cap while sliding.")]
        float wallSlideMaxSpeed = DWallSlideMaxSpeed;
        [SerializeField, Min(0.1f), Tooltip("Rate of speeding up to the cap when touching a wall below it.")]
        float wallSlideAcceleration = DWallSlideAcceleration;
        [SerializeField, Tooltip("Wall jump launch speed (lateral, vertical).")]
        Vector2 wallJumpVelocity = DWallJumpVelocity;
        [SerializeField, Range(0f, 0.5f), Tooltip("Seconds without air control after a wall jump.")]
        float wallJumpControlLockTime = DWallJumpControlLockTime;

        [Header("Dash")]
        [SerializeField] bool enableDash = DEnableDash;
        [SerializeField] bool allowDiagonalDash = DAllowDiagonalDash;
        [SerializeField, Min(1f)] float dashSpeed = DDashSpeed;
        [SerializeField, Range(0.02f, 1f), Tooltip("Rounded up to whole ticks.")]
        float dashDuration = DDashDuration;
        [SerializeField, Range(0f, 2f)] float dashCooldown = DDashCooldown;
        [SerializeField, Range(0, 4), Tooltip("Air dashes before landing.")]
        int maxAirDashes = DMaxAirDashes;
        [SerializeField, Range(0f, 1f), Tooltip("Fraction of dash speed kept when the dash ends.")]
        float dashEndMomentumMultiplier = DDashEndMomentumMultiplier;

        [Header("Simulation")]
        [SerializeField, Range(1f / 240f, 1f / 15f), Tooltip("Fixed simulation step in seconds.")]
        float timeStep = DTimeStep;
        [SerializeField, Range(1, 8), Tooltip("Most ticks run in one frame. Time beyond this is dropped.")]
        int maxSubSteps = DMaxSubSteps;
        [SerializeField, Min(1f), Tooltip("Engine units per metre. Leave at 1 in Unity.")]
        float unitsPerMeter = DUnitsPerMeter;
        [SerializeField, Range(0f, 0.1f), Tooltip("Collision skin width in metres.")]
        float skinWidth = DSkinWidth;
        [SerializeField, Range(0f, 1f)] float maxDepenetrationDepth = DMaxDepenetrationDepth;
        [SerializeField, Range(0f, 0.2f)] float inputDeadzone = DInputDeadzone;

        public float MaxSpeed { get => maxSpeed; set { maxSpeed = value; ClampFields(); } }
        public float GroundAcceleration { get => groundAcceleration; set { groundAcceleration = value; ClampFields(); } }
        public float GroundDeceleration { get => groundDeceleration; set { groundDeceleration = value; ClampFields(); } }
        public float GroundTurnAcceleration { get => groundTurnAcceleration; set { groundTurnAcceleration = value; ClampFields(); } }
        public float AirAcceleration { get => airAcceleration; set { airAcceleration = value; ClampFields(); } }
        public float AirDeceleration { get => airDeceleration; set { airDeceleration = value; ClampFields(); } }
        public float AirTurnAcceleration { get => airTurnAcceleration; set { airTurnAcceleration = value; ClampFields(); } }

        public float JumpHeight { get => jumpHeight; set { jumpHeight = value; ClampFields(); } }
        public float TimeToJumpApex { get => timeToJumpApex; set { timeToJumpApex = value; ClampFields(); } }
        public float FallGravityMultiplier { get => fallGravityMultiplier; set { fallGravityMultiplier = value; ClampFields(); } }
        public float JumpCutGravityMultiplier { get => jumpCutGravityMultiplier; set { jumpCutGravityMultiplier = value; ClampFields(); } }
        public float MaxFallSpeed { get => maxFallSpeed; set { maxFallSpeed = value; ClampFields(); } }

        public int MaxAirJumps { get => maxAirJumps; set { maxAirJumps = value; ClampFields(); } }

        public float ApexVelocityThreshold { get => apexVelocityThreshold; set { apexVelocityThreshold = value; ClampFields(); } }
        public float ApexGravityMultiplier { get => apexGravityMultiplier; set { apexGravityMultiplier = value; ClampFields(); } }
        public float ApexSpeedBonus { get => apexSpeedBonus; set { apexSpeedBonus = value; ClampFields(); } }

        public float CoyoteTime { get => coyoteTime; set { coyoteTime = value; ClampFields(); } }
        public float JumpBufferTime { get => jumpBufferTime; set { jumpBufferTime = value; ClampFields(); } }
        public float CornerCorrectionDistance { get => cornerCorrectionDistance; set { cornerCorrectionDistance = value; ClampFields(); } }
        public float WallStickTime { get => wallStickTime; set { wallStickTime = value; ClampFields(); } }
        public float LandEventThreshold { get => landEventThreshold; set { landEventThreshold = value; ClampFields(); } }

        public bool EnableWallMechanics { get => enableWallMechanics; set { enableWallMechanics = value; ClampFields(); } }
        public float WallSlideMaxSpeed { get => wallSlideMaxSpeed; set { wallSlideMaxSpeed = value; ClampFields(); } }
        public float WallSlideAcceleration { get => wallSlideAcceleration; set { wallSlideAcceleration = value; ClampFields(); } }
        public Vector2 WallJumpVelocity { get => wallJumpVelocity; set { wallJumpVelocity = value; ClampFields(); } }
        public float WallJumpControlLockTime { get => wallJumpControlLockTime; set { wallJumpControlLockTime = value; ClampFields(); } }

        public bool EnableDash { get => enableDash; set { enableDash = value; ClampFields(); } }
        public bool AllowDiagonalDash { get => allowDiagonalDash; set { allowDiagonalDash = value; ClampFields(); } }
        public float DashSpeed { get => dashSpeed; set { dashSpeed = value; ClampFields(); } }
        public float DashDuration { get => dashDuration; set { dashDuration = value; ClampFields(); } }
        public float DashCooldown { get => dashCooldown; set { dashCooldown = value; ClampFields(); } }
        public int MaxAirDashes { get => maxAirDashes; set { maxAirDashes = value; ClampFields(); } }
        public float DashEndMomentumMultiplier { get => dashEndMomentumMultiplier; set { dashEndMomentumMultiplier = value; ClampFields(); } }

        public float TimeStep { get => timeStep; set { timeStep = value; ClampFields(); } }
        public int MaxSubSteps { get => maxSubSteps; set { maxSubSteps = value; ClampFields(); } }
        public float UnitsPerMeter { get => unitsPerMeter; set { unitsPerMeter = value; ClampFields(); } }
        public float SkinWidth { get => skinWidth; set { skinWidth = value; ClampFields(); } }
        public float MaxDepenetrationDepth { get => maxDepenetrationDepth; set { maxDepenetrationDepth = value; ClampFields(); } }
        public float InputDeadzone { get => inputDeadzone; set { inputDeadzone = value; ClampFields(); } }

        public float BaseGravityMagnitude => (2f * jumpHeight) / (timeToJumpApex * timeToJumpApex);

        public float InitialJumpVelocity => BaseGravityMagnitude * timeToJumpApex;

        public float RiseGravity => BaseGravityMagnitude;
        public float FallGravity => BaseGravityMagnitude * fallGravityMultiplier;
        public float CutGravity => BaseGravityMagnitude * jumpCutGravityMultiplier;
        public float ApexGravity => BaseGravityMagnitude * apexGravityMultiplier;

        /// <summary>Height of the continuous arc. The simulated apex is slightly lower (spec 5.3).</summary>
        public float JumpApexHeight => jumpHeight;

        public float TimeToFallFromApex => timeToJumpApex / Mathf.Sqrt(fallGravityMultiplier);

        public float DashEndVelocity => dashSpeed * dashEndMomentumMultiplier;

        public int CoyoteTimeInTicks => Mathf.FloorToInt(coyoteTime / timeStep + 1e-4f);

        public int JumpBufferTimeInTicks => Mathf.FloorToInt(jumpBufferTime / timeStep + 1e-4f);

        public void ResetToDefaults()
        {
            maxSpeed = DMaxSpeed;
            groundAcceleration = DGroundAcceleration;
            groundDeceleration = DGroundDeceleration;
            groundTurnAcceleration = DGroundTurnAcceleration;
            airAcceleration = DAirAcceleration;
            airDeceleration = DAirDeceleration;
            airTurnAcceleration = DAirTurnAcceleration;

            jumpHeight = DJumpHeight;
            timeToJumpApex = DTimeToJumpApex;
            fallGravityMultiplier = DFallGravityMultiplier;
            jumpCutGravityMultiplier = DJumpCutGravityMultiplier;
            maxFallSpeed = DMaxFallSpeed;
            maxAirJumps = DMaxAirJumps;

            apexVelocityThreshold = DApexVelocityThreshold;
            apexGravityMultiplier = DApexGravityMultiplier;
            apexSpeedBonus = DApexSpeedBonus;

            coyoteTime = DCoyoteTime;
            jumpBufferTime = DJumpBufferTime;
            cornerCorrectionDistance = DCornerCorrectionDistance;
            wallStickTime = DWallStickTime;
            landEventThreshold = DLandEventThreshold;

            enableWallMechanics = DEnableWallMechanics;
            wallSlideMaxSpeed = DWallSlideMaxSpeed;
            wallSlideAcceleration = DWallSlideAcceleration;
            wallJumpVelocity = DWallJumpVelocity;
            wallJumpControlLockTime = DWallJumpControlLockTime;

            enableDash = DEnableDash;
            allowDiagonalDash = DAllowDiagonalDash;
            dashSpeed = DDashSpeed;
            dashDuration = DDashDuration;
            dashCooldown = DDashCooldown;
            maxAirDashes = DMaxAirDashes;
            dashEndMomentumMultiplier = DDashEndMomentumMultiplier;

            timeStep = DTimeStep;
            maxSubSteps = DMaxSubSteps;
            unitsPerMeter = DUnitsPerMeter;
            skinWidth = DSkinWidth;
            maxDepenetrationDepth = DMaxDepenetrationDepth;
            inputDeadzone = DInputDeadzone;
        }

        /// <summary>An in-memory config with the default values.</summary>
        public static MotorConfig Create()
        {
            MotorConfig config = CreateInstance<MotorConfig>();
            config.name = "MotorConfig";
            return config;
        }

        /// <summary>Copy used at runtime, so playing never changes the asset.</summary>
        public MotorConfig CreateRuntimeClone()
        {
            MotorConfig clone = Instantiate(this);
            clone.name = name + " (runtime)";
            clone.hideFlags = HideFlags.DontSave;
            return clone;
        }

        void OnEnable() => ClampFields();
        void OnValidate() => ClampFields();

        void ClampFields()
        {
            timeToJumpApex = Mathf.Max(0.05f, timeToJumpApex);
            jumpHeight = Mathf.Max(0.05f, jumpHeight);
            timeStep = Mathf.Max(1f / 240f, timeStep);
            maxSubSteps = Mathf.Max(1, maxSubSteps);
            maxSpeed = Mathf.Max(0.1f, maxSpeed);
            maxFallSpeed = Mathf.Max(1f, maxFallSpeed);
            dashSpeed = Mathf.Max(1f, dashSpeed);
            dashDuration = Mathf.Max(0.02f, dashDuration);
            maxAirDashes = Mathf.Clamp(maxAirDashes, 0, 4);
            maxAirJumps = Mathf.Clamp(maxAirJumps, 0, 4);
            apexVelocityThreshold = Mathf.Max(0f, apexVelocityThreshold);
            unitsPerMeter = Mathf.Max(1f, unitsPerMeter);
        }
    }
}
