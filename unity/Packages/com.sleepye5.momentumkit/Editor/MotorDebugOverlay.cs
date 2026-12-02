using System.Globalization;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace SleepyE5.MomentumKit.Editor
{
    /// <summary>
    /// Scene view overlay for the platformer motors: collision probes, velocity and
    /// timers.
    /// </summary>
    public sealed class MotorDebugOverlay : EditorWindow
    {
        static readonly Color GroundHitColor = new Color(0.18f, 0.75f, 0.44f, 1f);   // spec 14 emerald
        static readonly Color GroundMissColor = new Color(0.31f, 0.76f, 0.97f, 0.75f);
        static readonly Color WallColor = new Color(0.61f, 0.36f, 0.90f, 1f);        // violet
        static readonly Color CornerColor = new Color(0.96f, 0.77f, 0.09f, 1f);      // gold
        static readonly Color VelocityColor = new Color(1f, 0.30f, 0.55f, 1f);       // pink
        static readonly Color VerticalColor = new Color(0.45f, 0.85f, 1f, 1f);
        static readonly Color BarBack = new Color(0.08f, 0.08f, 0.10f, 0.85f);
        static readonly Color BarFill = new Color(0.30f, 0.90f, 0.60f, 0.95f);

        const float BarWidth = 1.2f;
        const float BarHeight = 0.12f;
        const float BarGap = 0.16f;

        static MotorDebugOverlay instance;
        static bool overlayEnabled = true;

        bool showCasts = true;
        bool showCorner = true;
        bool showVelocity = true;
        bool showTimers = true;
        bool followSelection = true;
        float velocityArrowScale = 0.08f;

        readonly Vector3[] rect = new Vector3[4];
        readonly StringBuilder text = new StringBuilder(160);
        readonly GUIContent label = new GUIContent();

        PlatformerMotor2D motor2D;
        PlatformerMotor3D motor3D;
        int lastId = 0;

        [MenuItem("Window/Momentum Kit/Debug Overlay")]
        static void Open()
        {
            MotorDebugOverlay window = GetWindow<MotorDebugOverlay>("Momentum Kit Overlay");
            window.minSize = new Vector2(260f, 220f);
            instance = window;
        }

        public static bool OverlayEnabled
        {
            get => overlayEnabled;
            set => overlayEnabled = value;
        }

        void OnEnable()
        {
            instance = this;
            SceneView.duringSceneGui += OnSceneGUI;
        }

        void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
            if (instance == this)
            {
                instance = null;
            }
        }

        void OnGUI()
        {
            overlayEnabled = EditorGUILayout.Toggle("Overlay enabled", overlayEnabled);
            followSelection = EditorGUILayout.Toggle("Follow selection", followSelection);
            showCasts = EditorGUILayout.Toggle("Ground / wall casts", showCasts);
            showCorner = EditorGUILayout.Toggle("Corner candidate", showCorner);
            showVelocity = EditorGUILayout.Toggle("Velocity split", showVelocity);
            showTimers = EditorGUILayout.Toggle("Forgiveness meters", showTimers);
            velocityArrowScale = EditorGUILayout.Slider("Arrow scale", velocityArrowScale, 0.01f, 0.3f);

            EditorGUILayout.Space();
            IPlatformerMotor motor = ResolveMotor();
            if (motor == null)
            {
                EditorGUILayout.HelpBox(
                    "No PlatformerMotor2D or PlatformerMotor3D found. Select a character, or turn off" +
                    " \"Follow selection\" to auto-find the first motor in the scene.",
                    MessageType.Info);
            }
            else
            {
                DrawStatus(motor);
            }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Drawn from the motor's DebugInfo; the overlay never writes"
                + " to the simulation.", EditorStyles.miniLabel);
        }

        void DrawStatus(IPlatformerMotor motor)
        {
            MotorStateSnapshot snapshot = motor.Snapshot;
            text.Length = 0;
            text.Append("state ").Append(snapshot.State.ToString()).Append("  tick ").Append(snapshot.TickCount);
            EditorGUILayout.LabelField(text.ToString());
            text.Length = 0;
            text.Append("planar ").Append(snapshot.PlanarVelocity.x.ToString("0.00", CultureInfo.InvariantCulture))
                .Append(", ").Append(snapshot.PlanarVelocity.y.ToString("0.00", CultureInfo.InvariantCulture))
                .Append("  vertical ").Append(snapshot.VerticalVelocity.ToString("0.00", CultureInfo.InvariantCulture));
            EditorGUILayout.LabelField(text.ToString());
            text.Length = 0;
            text.Append("grounded ").Append(snapshot.IsGrounded)
                .Append("  wall ").Append(snapshot.WallNormalX)
                .Append("  air dashes ").Append(snapshot.AirDashesRemaining);
            EditorGUILayout.LabelField(text.ToString());
        }

        IPlatformerMotor ResolveMotor()
        {
            if (followSelection)
            {
                GameObject selected = Selection.activeGameObject;
                int instanceId = selected != null ? selected.GetInstanceID() : 0;
                if (instanceId != lastId)
                {
                    lastId = instanceId;
                    motor2D = null;
                    motor3D = null;
                    if (selected != null)
                    {
                        motor2D = selected.GetComponent<PlatformerMotor2D>();
                        motor3D = selected.GetComponent<PlatformerMotor3D>();
                    }
                }
            }
            else
            {
                if (motor2D == null && motor3D == null)
                {
                    motor2D = UnityEngine.Object.FindFirstObjectByType<PlatformerMotor2D>();
                    motor3D = UnityEngine.Object.FindFirstObjectByType<PlatformerMotor3D>();
                }
            }

            if (motor2D != null && motor3D != null)
            {
                return motor3D.isActiveAndEnabled ? (IPlatformerMotor)motor3D : motor2D;
            }

            return motor2D != null ? (IPlatformerMotor)motor2D : motor3D;
        }

        void OnSceneGUI(SceneView sceneView)
        {
            if (!overlayEnabled)
            {
                return;
            }

            IPlatformerMotor motor = ResolveMotor();
            if (motor == null)
            {
                return;
            }

            if (motor.Space == MotorSpace.TwoDimensional)
            {
                Draw2D((PlatformerMotor2D)motor);
            }
            else
            {
                Draw3D((PlatformerMotor3D)motor);
            }
        }

        void Draw2D(PlatformerMotor2D motor)
        {
            PlatformerMotor2D.DebugInfo d = motor.BuildDebugInfo();
            float z = motor.WorldPosition.z;

            if (showCasts)
            {
                DrawBox2D(d.BodyCentre, d.BoxSize, z, new Color(1f, 1f, 1f, 0.35f));
                DrawBox2D(d.GroundOrigin, d.GroundSize, z, d.GroundHit ? GroundHitColor : GroundMissColor);
                DrawLine2D(d.BodyCentre, d.BodyCentre + d.GroundNormal * 0.6f, z, GroundHitColor);

                DrawBox2D(d.WallOrigin, d.WallSize, z, d.WallNormal != Vector2.zero ? WallColor : new Color(WallColor.r, WallColor.g, WallColor.b, 0.25f));

                Vector2 size = d.WallSize;
                DrawBox2D(d.WallOrigin + Vector2.left * size.x, size, z, d.LeftWallHit ? WallColor : new Color(0f, 0f, 0f, 0f));
                DrawBox2D(d.WallOrigin + Vector2.right * size.x, size, z, d.RightWallHit ? WallColor : new Color(0f, 0f, 0f, 0f));
            }

            if (showCorner && d.CornerCandidate)
            {
                DrawBox2D(d.CornerBoxCentre, d.CornerBoxSize, z, CornerColor);
                DrawLine2D(d.BodyCentre, d.CornerBoxCentre, z, CornerColor);
            }

            DrawVelocity2D(motor, d, z);
            DrawTimersWorld2D(motor, d.BodyCentre + Vector2.up * (d.BoxSize.y * 0.5f + 0.35f), z);
        }

        void DrawVelocity2D(PlatformerMotor2D motor, PlatformerMotor2D.DebugInfo d, float z)
        {
            if (!showVelocity)
            {
                return;
            }

            Vector2 planar = motor.PlanarVelocity;
            Vector2 origin = d.BodyCentre;

            DrawLine2D(origin, origin + planar * velocityArrowScale, z, VelocityColor);
            DrawLine2D(origin + Vector2.up * (planar.y * velocityArrowScale),
                origin + planar * velocityArrowScale + Vector2.up * (motor.VerticalVelocity * velocityArrowScale),
                z, VerticalColor);

            text.Length = 0;
            text.Append("v (").Append(planar.x.ToString("0.0", CultureInfo.InvariantCulture))
                .Append(", ").Append(planar.y.ToString("0.0", CultureInfo.InvariantCulture))
                .Append(")  vy ").Append(motor.VerticalVelocity.ToString("0.0", CultureInfo.InvariantCulture));
            label.text = text.ToString();
            Handles.Label(new Vector3(origin.x, origin.y - d.BoxSize.y * 0.5f - 0.25f, z), label);
        }

        void DrawTimersWorld2D(IPlatformerMotor motor, Vector2 anchor, float z)
        {
            if (!showTimers)
            {
                return;
            }

            MotorConfig config = motor.Config;
            MotorStateSnapshot snapshot = motor.Snapshot;
            Vector2 cursor = anchor;

            DrawBar2D(ref cursor, "coyote", snapshot.RemainingCoyoteTime, config != null ? config.CoyoteTime : 0f, GroundHitColor, z);
            DrawBar2D(ref cursor, "buffer", snapshot.RemainingJumpBufferTime, config != null ? config.JumpBufferTime : 0f, CornerColor, z);
            DrawBar2D(ref cursor, "dash cd", snapshot.RemainingDashCooldown, config != null ? config.DashCooldown : 0f, VelocityColor, z);
            DrawBar2D(ref cursor, "stick", snapshot.RemainingWallStickTime, config != null ? config.WallStickTime : 0f, WallColor, z);
            DrawBar2D(ref cursor, "lockout", snapshot.RemainingWallJumpLockout, config != null ? config.WallJumpControlLockTime : 0f, VerticalColor, z);
        }

        void DrawBar2D(ref Vector2 cursor, string name, float remaining, float total, Color color, float z)
        {
            float fill = total > 0f ? Mathf.Clamp01(remaining / total) : 0f;

            rect[0] = new Vector3(cursor.x - BarWidth * 0.5f, cursor.y, z);
            rect[1] = new Vector3(cursor.x + BarWidth * 0.5f, cursor.y, z);
            rect[2] = new Vector3(cursor.x + BarWidth * 0.5f, cursor.y + BarHeight, z);
            rect[3] = new Vector3(cursor.x - BarWidth * 0.5f, cursor.y + BarHeight, z);
            Handles.DrawSolidRectangleWithOutline(rect, BarBack, new Color(0f, 0f, 0f, 0f));

            rect[1].x = cursor.x - BarWidth * 0.5f + BarWidth * fill;
            rect[2].x = rect[1].x;
            Handles.DrawSolidRectangleWithOutline(rect, color, new Color(0f, 0f, 0f, 0f));

            text.Length = 0;
            text.Append(name).Append(' ').Append(remaining.ToString("0.000", CultureInfo.InvariantCulture));
            label.text = text.ToString();
            Handles.Label(new Vector3(cursor.x - BarWidth * 0.5f, cursor.y - BarHeight * 0.6f, z), label);

            cursor.y -= BarHeight + BarGap;
        }

        void DrawBox2D(Vector2 centre, Vector2 size, float z, Color color)
        {
            if (color.a <= 0.01f)
            {
                return;
            }

            Handles.color = color;
            Handles.DrawWireCube(new Vector3(centre.x, centre.y, z), new Vector3(size.x, size.y, 0.0001f));
        }

        void DrawLine2D(Vector2 a, Vector2 b, float z, Color color)
        {
            Handles.color = color;
            Handles.DrawLine(new Vector3(a.x, a.y, z), new Vector3(b.x, b.y, z));
        }

        void Draw3D(PlatformerMotor3D motor)
        {
            PlatformerMotor3D.DebugInfo d = motor.BuildDebugInfo();

            if (showCasts)
            {
                DrawCapsuleOutline(d.Feet, d.CapsuleTop, d.Radius, new Color(1f, 1f, 1f, 0.35f));
                DrawProbe(d.GroundOrigin, d.GroundNormal, d.GroundDistance, d.GroundHit ? GroundHitColor : GroundMissColor);
                DrawCapsuleOutline(d.LeftCastOrigin, d.LeftCastTop, d.Radius * 0.5f,
                    d.LeftWallHit ? WallColor : new Color(WallColor.r, WallColor.g, WallColor.b, 0.2f));
                DrawCapsuleOutline(d.RightCastOrigin, d.RightCastTop, d.Radius * 0.5f,
                    d.RightWallHit ? WallColor : new Color(WallColor.r, WallColor.g, WallColor.b, 0.2f));
            }

            if (showCorner && d.CornerCandidate)
            {
                DrawCapsuleOutline(d.CornerCapsuleBottom, d.CornerCapsuleTop, d.Radius, CornerColor);
                Handles.color = CornerColor;
                Handles.DrawLine(d.Feet, d.CornerCapsuleBottom);
            }

            if (showVelocity)
            {
                Vector2 planar = motor.PlanarVelocity;
                Vector3 planarWorld = new Vector3(planar.x, 0f, planar.y);
                Vector3 origin = d.Centre;
                Vector3 planarEnd = origin + planarWorld * velocityArrowScale;

                DrawArrow(origin, planarEnd, VelocityColor);
                DrawArrow(planarEnd, planarEnd + Vector3.up * (motor.VerticalVelocity * velocityArrowScale), VerticalColor);

                text.Length = 0;
                text.Append("v ").Append(planarWorld.magnitude.ToString("0.0", CultureInfo.InvariantCulture))
                    .Append("  vy ").Append(motor.VerticalVelocity.ToString("0.0", CultureInfo.InvariantCulture));
                label.text = text.ToString();
                Handles.Label(origin + Vector3.up * (d.Radius + 0.4f), label);
            }

            if (showTimers)
            {
                MotorConfig config = motor.Config;
                MotorStateSnapshot snapshot = motor.Snapshot;
                Vector3 anchor = d.CapsuleTop + Vector3.up * 0.4f;
                float z = anchor.z;
                Vector2 cursor = new Vector2(anchor.x, anchor.y);

                DrawBar2D(ref cursor, "coyote", snapshot.RemainingCoyoteTime, config != null ? config.CoyoteTime : 0f, GroundHitColor, z);
                DrawBar2D(ref cursor, "buffer", snapshot.RemainingJumpBufferTime, config != null ? config.JumpBufferTime : 0f, CornerColor, z);
                DrawBar2D(ref cursor, "dash cd", snapshot.RemainingDashCooldown, config != null ? config.DashCooldown : 0f, VelocityColor, z);
                DrawBar2D(ref cursor, "stick", snapshot.RemainingWallStickTime, config != null ? config.WallStickTime : 0f, WallColor, z);
                DrawBar2D(ref cursor, "lockout", snapshot.RemainingWallJumpLockout, config != null ? config.WallJumpControlLockTime : 0f, VerticalColor, z);
            }
        }

        static void DrawProbe(Vector3 origin, Vector3 normal, float distance, Color color)
        {
            Handles.color = color;
            Handles.DrawWireDisc(origin, Vector3.up, 0.25f);
            Handles.DrawLine(origin, origin - Vector3.up * Mathf.Max(0.01f, distance));
        }

        static void DrawCapsuleOutline(Vector3 bottom, Vector3 top, float radius, Color color)
        {
            Handles.color = color;
            Vector3 axis = top - bottom;
            float length = axis.magnitude;
            if (length <= 0.0001f)
            {
                Handles.DrawWireDisc(bottom, Vector3.up, radius);
                return;
            }

            Vector3 direction = axis / length;
            Handles.DrawWireDisc(bottom, direction, radius);
            Handles.DrawWireDisc(top, direction, radius);
            Handles.DrawLine(bottom + direction * radius, top - direction * radius);
            Handles.DrawLine(bottom - direction * radius, top - direction * radius);
        }

        static void DrawArrow(Vector3 from, Vector3 to, Color color)
        {
            Handles.color = color;
            Handles.DrawLine(from, to);

            Vector3 delta = to - from;
            float length = delta.magnitude;
            if (length <= 0.0001f)
            {
                return;
            }

            Quaternion rotation = Quaternion.LookRotation(delta / length);
            float size = HandleUtility.GetHandleSize(to) * 0.08f;
            Handles.CapFunction cap = Handles.ArrowHandleCap;
            cap(0, to, rotation, size, EventType.Repaint);
        }
    }
}
