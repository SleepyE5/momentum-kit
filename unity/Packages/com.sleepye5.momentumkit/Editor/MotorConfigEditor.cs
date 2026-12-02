using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SleepyE5.MomentumKit.Editor
{
    /// <summary>Inspector for MotorConfig. Shows the derived values next to the authored ones.</summary>
    [CustomEditor(typeof(MotorConfig))]
    public sealed class MotorConfigEditor : UnityEditor.Editor
    {
        const string SpecPath = "docs/movement-math-spec.md";
        const string NumberFormat = "0.000000";

        static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

        readonly GUIContent resetContent = new GUIContent(
            "Reset to spec defaults",
            "Restores every field to the section 3 defaults, for when an edit goes sideways.");
        readonly GUIContent copyGoldenContent = new GUIContent(
            "Copy 12.1 constants to clipboard",
            "Copies the derived constants in the same order as the specification's golden list.");

        readonly StringBuilder builder = new StringBuilder(256);

        string cachedReadout = string.Empty;
        int cachedHash;

        void OnEnable()
        {
            cachedHash = 0;
            cachedReadout = string.Empty;
        }

        MotorConfig Config => (MotorConfig)target;

        public override void OnInspectorGUI()
        {
            MotorConfig config = Config;

            EditorGUI.BeginChangeCheck();
            DrawDefaultInspector();
            if (EditorGUI.EndChangeCheck() && Application.isPlaying)
            {
                ApplyToRunningMotors(config);
            }

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Values and derived formulas are normative in " + SpecPath +
                " (sections 3 and 12). The simulation integrates at a fixed TimeStep, so the numbers a" +
                " player feels are the tick-integrated ones below, not the continuous formulas.",
                MessageType.Info);

            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Derived (spec 3.2)", EditorStyles.boldLabel);
            DrawRow("BaseGravityMagnitude", config.BaseGravityMagnitude, "m/s^2");
            DrawRow("InitialJumpVelocity", config.InitialJumpVelocity, "m/s");
            DrawRow("RiseGravity", config.RiseGravity, "m/s^2");
            DrawRow("CutGravity", config.CutGravity, "m/s^2");
            DrawRow("FallGravity", config.FallGravity, "m/s^2");
            DrawRow("ApexGravity", config.ApexGravity, "m/s^2");
            DrawRow("TimeToFallFromApex", config.TimeToFallFromApex, "s");
            DrawRow("DashEndVelocity", config.DashEndVelocity, "m/s");
            EditorGUILayout.LabelField("Coyote window",
                config.CoyoteTimeInTicks + " ticks / " + config.CoyoteTime.ToString("0.000", Invariant) + " s");
            EditorGUILayout.LabelField("Buffer window",
                config.JumpBufferTimeInTicks + " ticks / " + config.JumpBufferTime.ToString("0.000", Invariant) + " s");
            EditorGUILayout.LabelField("Corner correction budget",
                config.CornerCorrectionDistance.ToString("0.000", Invariant) + " m");
            EditorGUILayout.EndVertical();

            DrawApexComparison(config);

            EditorGUILayout.Space();
            EditorGUILayout.BeginHorizontal();

            if (GUILayout.Button(resetContent))
            {
                ResetInUndo(config);
            }

            if (GUILayout.Button(copyGoldenContent))
            {
                string text = GetGoldenReadout(config);
                EditorGUIUtility.systemCopyBuffer = text;
                Debug.Log("Momentum Kit: section 12.1 constants for " + config.name + ":\n" + text);
            }

            EditorGUILayout.EndHorizontal();
        }

        // Motors run a clone of their config, so an edit made in play mode has to be pushed to them.
        static void ApplyToRunningMotors(MotorConfig config)
        {
            foreach (PlatformerMotor2D motor in FindObjectsByType<PlatformerMotor2D>(FindObjectsSortMode.None))
            {
                if (motor.config == config)
                {
                    motor.ApplyConfig(config);
                }
            }

            foreach (PlatformerMotor3D motor in FindObjectsByType<PlatformerMotor3D>(FindObjectsSortMode.None))
            {
                if (motor.config == config)
                {
                    motor.ApplyConfig(config);
                }
            }
        }

        static void DrawRow(string label, float value, string unit)
        {
            EditorGUILayout.LabelField(label, value.ToString(NumberFormat, Invariant) + " " + unit);
        }

        void DrawApexComparison(MotorConfig config)
        {
            ApexEstimate full = EstimateApex(config, true, true);
            ApexEstimate noHang = EstimateApex(config, true, false);
            ApexEstimate cut = EstimateApex(config, false, true);

            EditorGUILayout.Space();
            EditorGUILayout.BeginVertical(EditorStyles.helpBox);
            EditorGUILayout.LabelField("Apex: measured vs analytic", EditorStyles.boldLabel);
            EditorGUILayout.LabelField("Authored JumpHeight", config.JumpHeight.ToString("0.0000", Invariant) + " m");
            EditorGUILayout.LabelField("Full hold, tick integrated",
                full.Height.ToString("0.0000", Invariant) + " m at tick " + full.Tick.ToString(Invariant));
            EditorGUILayout.LabelField("Same arc with ApexGravityMultiplier = 1",
                noHang.Height.ToString("0.0000", Invariant) + " m at tick " + noHang.Tick.ToString(Invariant));
            EditorGUILayout.LabelField("Released at take-off (pure cut)",
                cut.Height.ToString("0.0000", Invariant) + " m at tick " + cut.Tick.ToString(Invariant));
            EditorGUILayout.LabelField("Integrator loss",
                (noHang.Height - config.JumpHeight).ToString("+0.0000;-0.0000", Invariant) + " m");
            EditorGUILayout.LabelField("Hang lift",
                (full.Height - noHang.Height).ToString("+0.0000;-0.0000", Invariant) + " m");
            EditorGUILayout.LabelField("Variable-height range",
                (full.Height - cut.Height).ToString("0.0000", Invariant) + " m (" +
                (100f * (1f - cut.Height / full.Height)).ToString("0.0", Invariant) + " %)");
            EditorGUILayout.LabelField("Step",
                config.TimeStep.ToString("0.000000", Invariant) + " s, max " + config.MaxSubSteps + " substeps/frame");
            EditorGUILayout.HelpBox(
                "The integrated apex sits slightly below JumpHeight because velocity is updated before" +
                " position (semi-implicit Euler). If the gap grows, lower TimeStep.",
                MessageType.None);
            EditorGUILayout.EndVertical();
        }

        string GetGoldenReadout(MotorConfig config)
        {
            int hash = ComputeHash(config);
            if (hash == cachedHash && cachedReadout.Length > 0)
            {
                return cachedReadout;
            }

            cachedHash = hash;
            builder.Length = 0;
            builder.Append("BaseGravityMagnitude = ").Append(config.BaseGravityMagnitude.ToString(NumberFormat, Invariant));
            builder.AppendLine();
            builder.Append("InitialJumpVelocity  = ").Append(config.InitialJumpVelocity.ToString(NumberFormat, Invariant));
            builder.AppendLine();
            builder.Append("TimeToFallFromApex   = ").Append(config.TimeToFallFromApex.ToString(NumberFormat, Invariant));
            builder.AppendLine();
            builder.Append("DashEndVelocity      = ").Append(config.DashEndVelocity.ToString(NumberFormat, Invariant));
            cachedReadout = builder.ToString();
            return cachedReadout;
        }

        static int ComputeHash(MotorConfig config)
        {
            return (int)(config.JumpHeight * 1000f)
                ^ ((int)(config.TimeToJumpApex * 10000f) << 3)
                ^ ((int)(config.FallGravityMultiplier * 1000f) << 7)
                ^ ((int)(config.CutGravity * 100f) << 11)
                ^ ((int)(config.ApexGravityMultiplier * 1000f) << 17);
        }

        void ResetInUndo(MotorConfig config)
        {
            Undo.RecordObject(config, "Reset Movement Config");
            config.ResetToDefaults();
            cachedHash = 0;
            EditorUtility.SetDirty(config);
        }

        /// <summary>Same precedence and integration order as MotorContext.ApplyGravity.</summary>
        static ApexEstimate EstimateApex(MotorConfig config, bool held, bool allowHang)
        {
            float dt = config.TimeStep;
            float baseGravity = config.BaseGravityMagnitude;
            float apexThreshold = config.ApexVelocityThreshold;
            float v = config.InitialJumpVelocity;
            float y = 0f;
            float apex = 0f;
            int apexTick = 0;
            bool apexWindowOpen = true;

            for (int tick = 1; tick <= 240; tick++)
            {
                float gravity;

                if (v > 0f && !held)
                {
                    gravity = baseGravity * config.JumpCutGravityMultiplier;
                }
                else if (apexWindowOpen && allowHang && Mathf.Abs(v) <= apexThreshold)
                {
                    gravity = baseGravity * config.ApexGravityMultiplier;
                }
                else if (v < 0f)
                {
                    gravity = baseGravity * config.FallGravityMultiplier;
                    apexWindowOpen = false;
                }
                else
                {
                    gravity = baseGravity;
                }

                v -= gravity * dt;
                y += v * dt;

                if (y > apex)
                {
                    apex = y;
                    apexTick = tick;
                }

                if (v < 0f && y < apex - 0.5f)
                {
                    break;
                }
            }

            ApexEstimate estimate;
            estimate.Height = apex;
            estimate.Tick = apexTick;
            return estimate;
        }

        struct ApexEstimate
        {
            public float Height;
            public int Tick;
        }
    }
}
