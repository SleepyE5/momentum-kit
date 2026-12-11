using UnityEngine;
using UnityEngine.Events;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// Fills while a platformer motor keeps its speed and chains moves, drains when it slows down.
    /// Full flow gives a slightly higher jump and a shorter dash cooldown. Rules in docs/flow-meter.md.
    /// </summary>
    [DisallowMultipleComponent]
    [AddComponentMenu("Momentum Kit/Flow Meter")]
    public sealed class FlowMeter : MonoBehaviour
    {
        [Header("Build")]
        [Tooltip("Flow builds at or above this fraction of MaxSpeed.")]
        [SerializeField, Range(0f, 1.5f)] float buildSpeedRatio = FlowModel.DefaultBuildSpeedRatio;
        [Tooltip("Flow gained per second at speed. 0.5 fills the meter in two seconds.")]
        [SerializeField, Min(0f)] float buildRate = FlowModel.DefaultBuildRate;

        [Header("Decay")]
        [Tooltip("Seconds below speed before flow starts to drain.")]
        [SerializeField, Min(0f)] float decayDelay = FlowModel.DefaultDecayDelay;
        [SerializeField, Min(0f)] float decayRate = FlowModel.DefaultDecayRate;

        [Header("Chains")]
        [Tooltip("A jump this soon after landing counts as a chain.")]
        [SerializeField, Min(0f)] float chainWindow = FlowModel.DefaultChainWindow;
        [SerializeField, Range(0f, 1f)] float chainJumpBonus = FlowModel.DefaultChainJumpBonus;
        [SerializeField, Range(0f, 1f)] float airJumpBonus = FlowModel.DefaultAirJumpBonus;
        [SerializeField, Range(0f, 1f)] float wallJumpBonus = FlowModel.DefaultWallJumpBonus;
        [SerializeField, Range(0f, 1f)] float dashBonus = FlowModel.DefaultDashBonus;
        [Tooltip("Lost when a dash ends against a wall.")]
        [SerializeField, Range(0f, 1f)] float wallBonkPenalty = FlowModel.DefaultWallBonkPenalty;

        [Header("Boosts")]
        [Tooltip("Writes the boosts into the motor's runtime config. Off makes the meter read-only.")]
        [SerializeField] bool applyBoosts = true;
        [Tooltip("Extra jump height at full flow, as a fraction. 0.12 is 12 percent higher.")]
        [SerializeField, Range(0f, 0.5f)] float maxJumpHeightBonus = 0.12f;
        [Tooltip("Dash cooldown cut at full flow, as a fraction.")]
        [SerializeField, Range(0f, 0.9f)] float maxDashCooldownCut = 0.35f;
        [Tooltip("When off the meter never ticks itself; call Tick instead.")]
        [SerializeField] bool driveFromUpdate = true;

        [Header("Events")]
        public UnityEvent filled = new UnityEvent();
        public UnityEvent emptied = new UnityEvent();

        readonly FlowModel model = new FlowModel();
        IPlatformerMotor motor;
        Respawner respawner;

        // The runtime config the boosts were last written to, and its values before boosting.
        MotorConfig boostedConfig;
        float baseJumpHeight;
        float baseDashCooldown;
        bool boostsWritten;

        public float CurrentFlow => model.Value;
        public bool IsFull => model.Value >= 1f;
        public FlowModel Model => model;
        public bool ApplyBoosts { get => applyBoosts; set => applyBoosts = value; }
        public bool DriveFromUpdate { get => driveFromUpdate; set => driveFromUpdate = value; }
        public float JumpHeightMultiplier => 1f + maxJumpHeightBonus * model.Value;
        public float DashCooldownMultiplier => 1f - maxDashCooldownCut * model.Value;

        /// <summary>Jump height before the boost. Set this instead of motor.Config.JumpHeight while boosting.</summary>
        public float BaseJumpHeight
        {
            get => baseJumpHeight;
            set => baseJumpHeight = Mathf.Max(0.05f, value);
        }

        /// <summary>Dash cooldown before the boost.</summary>
        public float BaseDashCooldown
        {
            get => baseDashCooldown;
            set => baseDashCooldown = Mathf.Max(0f, value);
        }

        void Awake()
        {
            PushSettings();
        }

        // Motors create their state machine in Awake, so this has to wait for Start.
        void Start()
        {
            motor = GetComponent<IPlatformerMotor>();
            if (motor == null)
            {
                Debug.LogError("FlowMeter needs a PlatformerMotor2D or PlatformerMotor3D on the same GameObject.", this);
                enabled = false;
                return;
            }

            motor.Subscribe(OnMotorEvent);
            TrackConfig();

            respawner = GetComponent<Respawner>();
            if (respawner != null)
            {
                respawner.Respawned += ResetFlow;
            }
        }

        void OnValidate()
        {
            PushSettings();
        }

        void OnDisable()
        {
            RestoreBaseValues();
        }

        void OnDestroy()
        {
            motor?.Unsubscribe(OnMotorEvent);

            if (respawner != null)
            {
                respawner.Respawned -= ResetFlow;
            }
        }

        void Update()
        {
            if (driveFromUpdate)
            {
                Tick(Time.deltaTime);
            }
        }

        /// <summary>Advances the meter. Call after the motor has stepped.</summary>
        public void Tick(float deltaTime)
        {
            if (motor == null || !motor.IsInitialised)
            {
                return;
            }

            TrackConfig();

            float before = model.Value;
            float maxSpeed = Mathf.Max(0.01f, motor.Config.MaxSpeed);
            float speedRatio = motor.PlanarVelocity.magnitude / maxSpeed;
            MotorStateId state = motor.StateId;
            bool holding = state == MotorStateId.WallSlide || state == MotorStateId.Dash;

            model.Tick(deltaTime, speedRatio, holding);

            if (applyBoosts)
            {
                WriteBoosts();
            }
            else if (boostsWritten)
            {
                RestoreBaseValues();
            }

            if (before < 1f && model.Value >= 1f)
            {
                filled.Invoke();
            }
            else if (before > 0f && model.Value <= 0f)
            {
                emptied.Invoke();
            }
        }

        public void AddFlow(float amount)
        {
            model.Add(amount);
        }

        /// <summary>Empties the meter. A Respawner on the same GameObject calls this for you.</summary>
        public void ResetFlow()
        {
            model.Reset();

            if (applyBoosts && boostedConfig != null)
            {
                WriteBoosts();
            }
        }

        void OnMotorEvent(MotorEvent e)
        {
            switch (e.Type)
            {
                case MotorEventType.StateChanged:
                    if (e.NewState == MotorStateId.Grounded)
                    {
                        model.OnLanded();
                    }

                    break;
                case MotorEventType.Jumped:
                    model.OnJumped(e.IntA == 1);
                    break;
                case MotorEventType.WallJumped:
                    model.OnWallJumped();
                    break;
                case MotorEventType.DashStarted:
                    model.OnDashStarted();
                    break;
                case MotorEventType.DashEnded:
                    // A dash that keeps nothing by design is not a bonk.
                    model.OnDashEnded(e.ValueA <= 0f && motor.Config.DashEndMomentumMultiplier > 0f);
                    break;
            }
        }

        // ApplyConfig and Inspector edits swap in a fresh clone, so the base values are read again.
        void TrackConfig()
        {
            MotorConfig live = motor.Config;
            if (live == null || live == boostedConfig)
            {
                return;
            }

            boostedConfig = live;
            boostsWritten = false;
            baseJumpHeight = live.JumpHeight;
            baseDashCooldown = live.DashCooldown;
        }

        void WriteBoosts()
        {
            // Jump height also sets gravity, so it only changes on the ground, never mid-jump.
            if (motor.StateId == MotorStateId.Grounded)
            {
                boostedConfig.JumpHeight = baseJumpHeight * JumpHeightMultiplier;
            }

            boostedConfig.DashCooldown = baseDashCooldown * DashCooldownMultiplier;
            boostsWritten = true;
        }

        void RestoreBaseValues()
        {
            if (!boostsWritten || boostedConfig == null)
            {
                return;
            }

            boostedConfig.JumpHeight = baseJumpHeight;
            boostedConfig.DashCooldown = baseDashCooldown;
            boostsWritten = false;
        }

        void PushSettings()
        {
            model.BuildSpeedRatio = buildSpeedRatio;
            model.BuildRate = buildRate;
            model.DecayDelay = decayDelay;
            model.DecayRate = decayRate;
            model.ChainWindow = chainWindow;
            model.ChainJumpBonus = chainJumpBonus;
            model.AirJumpBonus = airJumpBonus;
            model.WallJumpBonus = wallJumpBonus;
            model.DashBonus = dashBonus;
            model.WallBonkPenalty = wallBonkPenalty;
        }
    }
}
