using System;
using UnityEngine;

namespace SleepyE5.MomentumKit.Tests
{
    public readonly struct ApexMeasurement
    {
        public readonly float Height;
        public readonly int Tick;
        public readonly float VelocityAtPeak;

        public ApexMeasurement(float height, int tick, float velocityAtPeak)
        {
            Height = height;
            Tick = tick;
            VelocityAtPeak = velocityAtPeak;
        }

        public override string ToString()
        {
            return "apex " + Height.ToString("0.0000") + " m at tick " + Tick;
        }
    }

    /// <summary>An IMovementSurface made of planes: a floor, walls, a ceiling and one ledge block.</summary>
    public sealed class MotorTestHarness : IMovementSurface
    {
        public const float Epsilon = 1e-6f;

        readonly float[] heightLog;
        readonly float[] velocityLog;
        readonly Action<MotorEvent> observer;

        int loggedTicks;

        public MotorStateMachine Machine { get; private set; }
        public MotorConfig Config => Machine != null ? Machine.Config : null;

        float groundY;
        float groundMinX;
        float groundMaxX;
        bool groundEnabled;
        bool hover;
        float ceilingY;
        float rightWallX;
        float leftWallX;
        float ledgeBlockMinX;
        float ledgeBlockTopY;
        float halfWidth;

        /// <summary>Top surface of the ground plane.</summary>
        public float GroundY
        {
            get => groundY;
            set { groundY = value; ProbeSensors(); }
        }

        /// <summary>Ground exists only between these two X values, so a ledge can be walked off.</summary>
        public float GroundMinX
        {
            get => groundMinX;
            set { groundMinX = value; ProbeSensors(); }
        }

        public float GroundMaxX
        {
            get => groundMaxX;
            set { groundMaxX = value; ProbeSensors(); }
        }

        /// <summary>Turns the floor on and off.</summary>
        public bool GroundEnabled
        {
            get => groundEnabled;
            set { groundEnabled = value; ProbeSensors(); }
        }

        /// <summary>Holds the body in mid-air and reports airborne.</summary>
        public bool Hover
        {
            get => hover;
            set { hover = value; ProbeSensors(); }
        }

        /// <summary>Downward-facing ceiling plane, float.MaxValue when absent.</summary>
        public float CeilingY
        {
            get => ceilingY;
            set { ceilingY = value; ProbeSensors(); }
        }

        /// <summary>Wall on the body's right.</summary>
        public float RightWallX
        {
            get => rightWallX;
            set { rightWallX = value; ProbeSensors(); }
        }

        /// <summary>Wall on the body's left.</summary>
        public float LeftWallX
        {
            get => leftWallX;
            set { leftWallX = value; ProbeSensors(); }
        }

        /// <summary>Solid for x >= LedgeBlockMinX below LedgeBlockTopY.</summary>
        public float LedgeBlockMinX
        {
            get => ledgeBlockMinX;
            set { ledgeBlockMinX = value; ProbeSensors(); }
        }

        public float LedgeBlockTopY
        {
            get => ledgeBlockTopY;
            set { ledgeBlockTopY = value; ProbeSensors(); }
        }

        public float HalfWidth
        {
            get => halfWidth;
            set { halfWidth = value; ProbeSensors(); }
        }

        public bool Platform { get; set; }

        public Vector3 PlatformDelta { get; set; }

        public MotorSpace Space { get; set; }

        public Vector3 Position { get; private set; }

        public int MoveCallCount { get; private set; }
        public int NudgeCallCount { get; private set; }
        public int NudgeSuccessCount { get; private set; }
        public float LastNudgeAmount { get; private set; }
        public float TotalPlanarTravel { get; private set; }
        public float TotalVerticalTravel { get; private set; }
        public MotorContact LastContact { get; private set; }

        public int LastGroundedTick { get; private set; }

        /// <summary>1 on the first airborne tick.</summary>
        public int AirborneTickIndex => (Machine != null ? Machine.Context.TickCount : 0) - LastGroundedTick;

        public bool IsGrounded { get; private set; }
        public int WallNormalX { get; private set; }

        public Vector3 WorldPosition => Position;
        public bool IsOnMovingPlatform => IsGrounded && Platform;

        public int JumpCount;
        public int LandCount;
        public int WallJumpCount;
        public int DashStartCount;
        public int DashEndCount;
        public int CoyoteForgivenessCount;
        public int BufferForgivenessCount;
        public int CornerCorrectionCount;
        public int ApexHangCount;
        public int DashMomentumCount;
        public int StateChangeCount;
        public int LastWallJumpNormal;
        public int LastEventTick;
        public MotorEventType LastEventType;
        public ForgivenessReason LastForgivenessReason;

        public MotorTestHarness(int logCapacity = 256)
        {
            heightLog = new float[logCapacity + 1];
            velocityLog = new float[logCapacity + 1];
            observer = RecordEvent;

            GroundY = 0f;
            GroundMinX = -1000f;
            GroundMaxX = 1000f;
            GroundEnabled = true;
            Hover = false;
            CeilingY = float.MaxValue;
            RightWallX = float.MaxValue;
            LeftWallX = float.MinValue;
            LedgeBlockMinX = float.MaxValue;
            LedgeBlockTopY = 0f;
            HalfWidth = 0f;
            Space = MotorSpace.TwoDimensional;
            Position = Vector3.zero;
        }

        /// <summary>
        /// Default config with optional JSON overrides, e.g.
        /// {"apexGravityMultiplier":1.0}.
        /// </summary>
        public static MotorConfig CreateConfig(string jsonOverrides = null)
        {
            MotorConfig config = MotorConfig.Create();
            if (!string.IsNullOrEmpty(jsonOverrides))
            {
                UnityEngine.JsonUtility.FromJsonOverwrite(jsonOverrides, config);
            }

            return config;
        }

        public static void DestroyConfig(MotorConfig config)
        {
            if (config != null)
            {
                UnityEngine.Object.Destroy(config);
            }
        }

        public void Initialise(MotorConfig config, Vector3 start = default)
        {
            Position = start;
            Machine = new MotorStateMachine();
            Machine.Initialise(config, this);
            Machine.AddEventObserver(observer);
            loggedTicks = 0;
            LastGroundedTick = 0;
            ProbeSensors();
        }

        public void Reset(Vector3 start = default, MotorStateId initial = MotorStateId.Grounded)
        {
            ResetCounters();
            Machine.ResetTo(start, initial);
            loggedTicks = 0;
            ProbeSensors();
        }

        public void ResetCounters()
        {
            JumpCount = 0;
            LandCount = 0;
            WallJumpCount = 0;
            DashStartCount = 0;
            DashEndCount = 0;
            CoyoteForgivenessCount = 0;
            BufferForgivenessCount = 0;
            CornerCorrectionCount = 0;
            ApexHangCount = 0;
            DashMomentumCount = 0;
            StateChangeCount = 0;
            LastWallJumpNormal = 0;
            LastEventTick = -1;
            LastEventType = MotorEventType.None;
            MoveCallCount = 0;
            NudgeCallCount = 0;
            NudgeSuccessCount = 0;
            LastNudgeAmount = 0f;
            TotalPlanarTravel = 0f;
            TotalVerticalTravel = 0f;
        }

        /// <summary>Moves the body without ticking.</summary>
        public void Place(Vector3 worldPosition)
        {
            Position = worldPosition;
            ProbeSensors();
        }

        public int TickCount => Machine != null ? Machine.Context.TickCount : 0;
        public float Time => Machine != null ? Machine.Context.Time : 0f;
        public MotorStateId StateId => Machine.StateId;
        public MotorStateSnapshot Snapshot => Machine.Snapshot;
        public Vector2 PlanarVelocity => Machine.Context.PlanarVelocity;
        public float VerticalVelocity => Machine.Context.VerticalVelocity;
        public float Height => Position.y;
        public float TravelledX => Position.x;

        public void SetVerticalVelocity(float value)
        {
            Machine.Context.VerticalVelocity = value;
        }

        public void SetPlanarVelocityX(float value)
        {
            Vector2 v = Machine.Context.PlanarVelocity;
            Machine.Context.PlanarVelocity = new Vector2(value, v.y);
        }

        public void Tick(int count, in MotorFrameInput input)
        {
            float dt = Config.TimeStep;
            for (int i = 0; i < count; i++)
            {
                Machine.Tick(dt, input);
                Log();
            }
        }

        public void Tick(int count)
        {
            Tick(count, MotorFrameInput.Neutral);
        }

        /// <summary>Presses jump on the first tick, then holds. releaseTick counts from that press.</summary>
        public void TickJump(int count, Vector2 move = default, int releaseTick = int.MaxValue)
        {
            float dt = Config.TimeStep;
            int startTick = TickCount;
            for (int i = 0; i < count; i++)
            {
                int relative = TickCount - startTick + 1;
                bool pressed = relative == 1;
                bool held = relative < releaseTick;
                Machine.Tick(dt, new MotorFrameInput(move, pressed, held, false));
                Log();
            }
        }

        /// <summary>Ticks with jump held until the arc turns over.</summary>
        public int RunToApex(int maxTicks = 120)
        {
            float dt = Config.TimeStep;
            for (int i = 0; i < maxTicks && !IsGrounded; i++)
            {
                if (VerticalVelocity <= 0f && i > 0)
                {
                    break;
                }

                Machine.Tick(dt, MotorFrameInput.Held(Vector2.zero));
                Log();
            }

            return TickCount;
        }

        /// <summary>Jumps and returns the peak height and tick.</summary>
        public ApexMeasurement MeasureApex(int maxTicks = 90, int releaseTick = int.MaxValue, Vector2 move = default, bool pressOnFirstTick = true)
        {
            float dt = Config.TimeStep;
            float best = Position.y;
            int bestTick = TickCount;
            float bestVelocity = VerticalVelocity;
            int startTick = TickCount;

            for (int i = 1; i <= maxTicks; i++)
            {
                int tick = startTick + i;
                bool pressed = pressOnFirstTick && tick - startTick == 1;
                bool held = tick - startTick < releaseTick;

                Machine.Tick(dt, new MotorFrameInput(move, pressed, held, false));
                Log();

                if (Position.y > best)
                {
                    best = Position.y;
                    bestTick = TickCount;
                    bestVelocity = VerticalVelocity;
                }

                if (bestTick < TickCount - 1 && VerticalVelocity < -2f)
                {
                    break;
                }

                if (IsGrounded && bestTick < TickCount)
                {
                    break;
                }
            }

            return new ApexMeasurement(best, bestTick, bestVelocity);
        }

        void Log()
        {
            int tick = TickCount;
            if (tick <= 0 || tick >= heightLog.Length)
            {
                return;
            }

            heightLog[tick] = Position.y;
            velocityLog[tick] = Machine.Context.VerticalVelocity;

            if (tick > loggedTicks)
            {
                loggedTicks = tick;
            }
        }

        public float HeightAtTick(int tick)
        {
            if (tick < 1 || tick > loggedTicks)
            {
                throw new ArgumentOutOfRangeException(nameof(tick), "logged ticks: " + loggedTicks);
            }

            return heightLog[tick];
        }

        public float VelocityYAtTick(int tick)
        {
            if (tick < 1 || tick > loggedTicks)
            {
                throw new ArgumentOutOfRangeException(nameof(tick), "logged ticks: " + loggedTicks);
            }

            return velocityLog[tick];
        }

        public int LoggedTicks => loggedTicks;

        void RecordEvent(MotorEvent motorEvent)
        {
            LastEventTick = TickCount;
            LastEventType = motorEvent.Type;

            switch (motorEvent.Type)
            {
                case MotorEventType.Jumped:
                    JumpCount++;
                    break;
                case MotorEventType.Landed:
                    LandCount++;
                    break;
                case MotorEventType.WallJumped:
                    WallJumpCount++;
                    LastWallJumpNormal = motorEvent.IntA;
                    break;
                case MotorEventType.DashStarted:
                    DashStartCount++;
                    break;
                case MotorEventType.DashEnded:
                    DashEndCount++;
                    break;
                case MotorEventType.StateChanged:
                    StateChangeCount++;
                    break;
                case MotorEventType.Forgiveness:
                    LastForgivenessReason = motorEvent.Reason;
                    switch (motorEvent.Reason)
                    {
                        case ForgivenessReason.Coyote:
                            CoyoteForgivenessCount++;
                            break;
                        case ForgivenessReason.Buffer:
                            BufferForgivenessCount++;
                            break;
                        case ForgivenessReason.CornerCorrection:
                            CornerCorrectionCount++;
                            break;
                        case ForgivenessReason.ApexHang:
                            ApexHangCount++;
                            break;
                        case ForgivenessReason.DashMomentum:
                            DashMomentumCount++;
                            break;
                    }
                    break;
            }
        }

        #region surface

        /// <summary>X first, then Y, like PlatformerMotor2D.</summary>
        public MotorContact Move(Vector2 planarDelta, float verticalDelta)
        {
            MoveCallCount++;

            Vector3 p = Position;
            float skin = Config != null ? Config.SkinWidth : 0.01f;

            float dx = planarDelta.x;
            float dz = Space == MotorSpace.ThreeDimensional ? planarDelta.y : 0f;
            float dy = Hover ? 0f : verticalDelta;

            if (Platform && !Hover)
            {
                p += PlatformDelta;
            }

            bool blockedPlanar = false;
            bool blockedUp = false;
            bool blockedDown = false;
            int sign = 0;

            float nx = p.x + dx;
            if (dx > Epsilon)
            {
                if (nx + HalfWidth >= RightWallX)
                {
                    nx = RightWallX - HalfWidth;
                    blockedPlanar = true;
                    sign = 1;
                }

                if (nx + HalfWidth >= LedgeBlockMinX && BelowLedge(p.y, skin))
                {
                    nx = LedgeBlockMinX - HalfWidth;
                    blockedPlanar = true;
                    sign = 1;
                }
            }
            else if (dx < -Epsilon)
            {
                if (nx - HalfWidth <= LeftWallX)
                {
                    nx = LeftWallX + HalfWidth;
                    blockedPlanar = true;
                    sign = -1;
                }
            }

            float nz = p.z + dz;

            float ny = p.y + dy;
            if (dy > Epsilon)
            {
                if (ny >= CeilingY)
                {
                    ny = CeilingY;
                    blockedUp = true;
                }

                // Only a body inside the block is pushed onto its top; a flush one is left for the corner
                // nudge.
                if (nx + HalfWidth > LedgeBlockMinX + Epsilon && ny >= LedgeBlockTopY && p.y < LedgeBlockTopY)
                {
                    ny = LedgeBlockTopY;
                    blockedUp = true;
                }
            }
            else if (dy < -Epsilon)
            {
                if (GroundEnabled && !Hover && InGroundSpan(nx) && ny <= GroundY)
                {
                    ny = GroundY;
                    blockedDown = true;
                }
            }

            float travelledPlanar = Mathf.Abs(nx - p.x) + Mathf.Abs(nz - p.z);
            float travelledVertical = ny - p.y;

            Position = new Vector3(nx, ny, nz);
            TotalPlanarTravel += travelledPlanar;
            TotalVerticalTravel += Mathf.Abs(travelledVertical);

            ProbeSensors();

            LastContact = new MotorContact(blockedPlanar, blockedUp, blockedDown, sign, travelledPlanar, travelledVertical);
            return LastContact;
        }

        bool BelowLedge(float y, float skin)
        {
            return y < LedgeBlockTopY - skin;
        }

        bool InGroundSpan(float x)
        {
            return x >= GroundMinX && x <= GroundMaxX;
        }

        /// <summary>Spec 9. Lifts just enough to clear the ledge, or not at all.</summary>
        public bool TryCornerNudge(float maxUpDistance)
        {
            NudgeCallCount++;
            LastNudgeAmount = 0f;

            if (maxUpDistance <= 0f || LedgeBlockMinX == float.MaxValue)
            {
                return false;
            }

            float skin = Config != null ? Config.SkinWidth : 0.01f;
            if (Position.x + HalfWidth < LedgeBlockMinX - skin)
            {
                return false;
            }

            if (Position.y >= LedgeBlockTopY)
            {
                return false;
            }

            float needed = LedgeBlockTopY - Position.y + skin;
            if (needed > maxUpDistance)
            {
                return false;
            }

            Position = new Vector3(Position.x, Position.y + needed, Position.z);
            LastNudgeAmount = needed;
            NudgeSuccessCount++;
            ProbeSensors();
            return true;
        }

        public void Teleport(Vector3 worldPosition)
        {
            Position = worldPosition;
            ProbeSensors();
        }

        public void ProbeSensors()
        {
            float skin = Config != null ? Config.SkinWidth : 0.01f;
            float reach = skin + 0.02f;

            IsGrounded = !Hover && GroundEnabled && InGroundSpan(Position.x) && Position.y <= GroundY + reach;
            WallNormalX = 0;

            if (Position.x + HalfWidth >= RightWallX - reach)
            {
                WallNormalX = 1;
            }
            else if (Position.x + HalfWidth >= LedgeBlockMinX - reach && Position.y < LedgeBlockTopY)
            {
                WallNormalX = 1;
            }
            else if (Position.x - HalfWidth <= LeftWallX + reach)
            {
                WallNormalX = -1;
            }

            if (IsGrounded)
            {
                LastGroundedTick = TickCount;
            }
        }

        public void SetGroundTest(bool enabled)
        {
            GroundEnabled = enabled;
            ProbeSensors();
        }

        #endregion
    }
}
