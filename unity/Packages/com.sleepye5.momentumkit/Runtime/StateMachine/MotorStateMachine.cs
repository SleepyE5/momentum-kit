using System;
using SleepyE5.MomentumKit.States;
using UnityEngine;

namespace SleepyE5.MomentumKit
{
    /// <summary>
    /// The platformer simulation. Runs the tick order in spec section 4 and leaves position and
    /// collision to IMovementSurface.
    /// </summary>
    public sealed class MotorStateMachine
    {
        const int HistoryCapacity = 8;
        const int MaxObservers = 8;

        readonly MotorContext context = new MotorContext();
        readonly IMotorState[] states = new IMotorState[Enum.GetValues(typeof(MotorStateId)).Length];
        readonly MotorStateId[] historyStates = new MotorStateId[HistoryCapacity];
        readonly float[] historyTimes = new float[HistoryCapacity];
        readonly Action<MotorEvent>[] observers = new Action<MotorEvent>[MaxObservers];
        int observerCount;
        int historyHead;
        int historyCount;
        float accumulator;
        bool jumpPressPending;
        bool dashPressPending;

        public MotorConfig Config => context.Config;
        public MotorStateId StateId => context.CurrentState;
        public MotorStateSnapshot Snapshot { get; private set; }
        public MotorContext Context => context;
        public IMovementSurface Surface => context.Surface;
        public bool IsInitialised { get; private set; }

        public int StateEnteredAtTick { get; private set; } = -1;

        public MotorStateMachine()
        {
            states[(int)MotorStateId.Grounded] = new GroundedState();
            states[(int)MotorStateId.Airborne] = new AirborneState();
            states[(int)MotorStateId.WallSlide] = new WallSlideState();
            states[(int)MotorStateId.Dash] = new DashState();
        }

        public void Initialise(MotorConfig config, IMovementSurface surface)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            if (surface == null)
            {
                throw new ArgumentNullException(nameof(surface));
            }

            context.Config = config.CreateRuntimeClone();
            context.Surface = surface;
            context.Space = surface.Space;
            context.Events = new MotorEventQueue();
            IsInitialised = true;
            ResetTo(surface.WorldPosition, MotorStateId.Grounded);
        }

        /// <summary>Swaps the profile while keeping velocity, timers and state.</summary>
        public void ApplyConfig(MotorConfig config)
        {
            if (config == null)
            {
                throw new ArgumentNullException(nameof(config));
            }

            MotorConfig previous = context.Config;
            context.Config = config.CreateRuntimeClone();
            context.AirDashesRemaining = Mathf.Min(context.AirDashesRemaining, context.Config.MaxAirDashes);
            context.AirJumpsRemaining = Mathf.Min(context.AirJumpsRemaining, context.Config.MaxAirJumps);

            if (previous != null)
            {
                UnityEngine.Object.Destroy(previous);
            }
        }

        /// <summary>Respawn path. Fires no events.</summary>
        public void ResetTo(Vector3 worldPosition, MotorStateId initial)
        {
            MotorConfig config = context.Config;

            context.ResetVelocity();
            context.CoyoteTimer = 0f;
            context.JumpBufferTimer = 0f;
            context.DashTimer = 0f;
            context.DashCooldownTimer = 0f;
            context.WallStickTimer = 0f;
            context.WallJumpLockoutTimer = 0f;
            context.AirDashesRemaining = config != null ? config.MaxAirDashes : 0;
            context.AirJumpsRemaining = config != null ? config.MaxAirJumps : 0;
            context.ApexWindowAllowed = false;
            context.JumpHeldAtTakeoff = false;
            context.LastJumpUsedCoyote = false;
            context.LastJumpUsedBuffer = false;
            context.CornerCorrectionReported = false;
            context.ApexHangReported = false;
            context.Time = 0f;
            context.TimeInState = 0f;
            context.TickCount = 0;
            context.DroppedTicks = 0;
            context.Contact = MotorContact.None;
            context.Input = MotorFrameInput.Neutral;
            context.Grounded = false;
            context.WallNormalX = 0;
            context.WallDirection = Vector2.zero;
            context.TouchingWall = false;
            accumulator = 0f;
            jumpPressPending = false;
            dashPressPending = false;
            historyHead = 0;
            historyCount = 0;
            context.Events?.Clear();
            context.Teleport(worldPosition);

            context.CurrentState = initial;
            StateEnteredAtTick = 0;
            states[(int)initial].Enter(context);
            PublishSnapshot();
        }

        /// <summary>
        /// Runs one fixed step. Gameplay goes through UpdateFixed; tests call this
        /// directly.
        /// </summary>
        public void Tick(float dt, in MotorFrameInput input)
        {
            if (!IsInitialised)
            {
                return;
            }

            MotorConfig config = context.Config;
            float timeStep = config.TimeStep;

            if (dt <= 0f)
            {
                return;
            }

            dt = Mathf.Min(dt, timeStep * config.MaxSubSteps);

            // Step 2
            context.DeltaTime = dt;
            context.Time += dt;
            context.TimeInState += dt;
            context.TickCount++;

            // Step 3. Before input is read, so a press on the expiry tick still counts.
            context.JumpBufferTimer = Mathf.Max(0f, context.JumpBufferTimer - dt);
            context.CoyoteTimer = Mathf.Max(0f, context.CoyoteTimer - dt);
            context.DashTimer = Mathf.Max(0f, context.DashTimer - dt);
            context.DashCooldownTimer = Mathf.Max(0f, context.DashCooldownTimer - dt);
            context.WallStickTimer = Mathf.Max(0f, context.WallStickTimer - dt);
            context.WallJumpLockoutTimer = Mathf.Max(0f, context.WallJumpLockoutTimer - dt);

            // Step 4
            ReadSurface();
            context.Input = input;

            if (input.JumpPressed)
            {
                context.JumpBufferTimer = config.JumpBufferTime;
            }

            // Step 5. ApplyJump zeroes it again if a jump follows this tick.
            if (context.Grounded)
            {
                context.CoyoteTimer = config.CoyoteTime;
            }

            // Steps 6 and 7. World transitions first, so a landing and its buffered jump share a tick.
            EvaluateWorldTransitions();
            EvaluateActionTransitions();

            // Steps 8-10
            states[(int)context.CurrentState].Tick(context, in input, dt);
            IntegrateAndCollide(dt);

            // Step 11
            context.VerticalVelocity = Mathf.Max(context.VerticalVelocity, -config.MaxFallSpeed);

            // Step 12
            PublishSnapshot();
            DrainEvents();
        }

        void ReadSurface()
        {
            // The ground probe can still reach the floor on the first ticks of a low jump.
            bool rising = context.CurrentState == MotorStateId.Airborne && context.VerticalVelocity > 0f;
            context.Grounded = context.Surface.IsGrounded && !rising;

            Vector2 wallDirection = context.Surface.WallDirection;
            context.TouchingWall = wallDirection != Vector2.zero;

            // During the stick grace the last wall side is kept, so a wall jump still knows which way to go.
            bool inStickGrace = context.CurrentState == MotorStateId.WallSlide && context.WallStickTimer > 0f;
            if (context.TouchingWall || !inStickGrace)
            {
                context.WallDirection = wallDirection;
                context.WallNormalX = context.Surface.WallNormalX;
            }
        }

        /// <summary>
        /// Splits a frame into fixed ticks. Time beyond MaxSubSteps is dropped, so a hitch slows the
        /// game instead of teleporting the body.
        /// </summary>
        public void UpdateFixed(float frameDelta, in MotorFrameInput frameInput)
        {
            if (!IsInitialised)
            {
                return;
            }

            float timeStep = context.Config.TimeStep;
            float budget = timeStep * context.Config.MaxSubSteps;

            if (frameDelta > budget)
            {
                context.DroppedTicks = Mathf.FloorToInt((frameDelta - budget) / timeStep);
                frameDelta = budget;
            }
            else
            {
                context.DroppedTicks = 0;
            }

            accumulator += frameDelta;

            // A frame shorter than one tick runs nothing, so presses are held until a tick consumes them.
            jumpPressPending |= frameInput.JumpPressed;
            dashPressPending |= frameInput.DashPressed;

            int ticked = 0;
            while (accumulator >= timeStep && ticked < context.Config.MaxSubSteps)
            {
                MotorFrameInput tickInput = new MotorFrameInput(
                    frameInput.Move, jumpPressPending, frameInput.JumpHeld, dashPressPending);
                jumpPressPending = false;
                dashPressPending = false;

                Tick(timeStep, in tickInput);
                accumulator -= timeStep;
                ticked++;
            }
        }

        void EvaluateWorldTransitions()
        {
            switch (context.CurrentState)
            {
                case MotorStateId.Grounded:
                    if (!context.Grounded)
                    {
                        SetState(MotorStateId.Airborne);
                    }

                    break;

                case MotorStateId.Airborne:
                    if (context.Grounded)
                    {
                        ReportLanding();
                        SetState(MotorStateId.Grounded);
                    }
                    else if (CanEnterWallSlide())
                    {
                        SetState(MotorStateId.WallSlide);
                    }

                    break;

                case MotorStateId.WallSlide:
                    if (context.Grounded)
                    {
                        ReportLanding();
                        SetState(MotorStateId.Grounded);
                    }
                    else if (context.TouchingWall)
                    {
                        context.WallStickTimer = context.Config.WallStickTime;
                    }
                    else if (context.VerticalVelocity > 0f || context.WallStickTimer <= 0f)
                    {
                        context.WallNormalX = 0;
                        context.WallDirection = Vector2.zero;
                        SetState(MotorStateId.Airborne);
                    }

                    break;

                case MotorStateId.Dash:
                    if (context.DashTimer <= 0f || context.Contact.BlockedPlanar)
                    {
                        SetState(context.Grounded ? MotorStateId.Grounded : MotorStateId.Airborne);
                    }

                    break;
            }
        }

        void EvaluateActionTransitions()
        {
            if (context.CurrentState == MotorStateId.Dash)
            {
                return;
            }

            if (CanStartDash())
            {
                context.DashDirection = context.ResolveDashDirection();

                if (!context.Grounded && context.AirDashesRemaining > 0)
                {
                    context.AirDashesRemaining--;
                }

                SetState(MotorStateId.Dash);
                context.Events.Enqueue(MotorEventType.DashStarted, valueA: context.DashDirection.x, valueB: context.DashDirection.y);
                return;
            }

            bool jumpWanted = context.Input.JumpPressed || context.JumpBufferTimer > 0f;
            if (!jumpWanted)
            {
                return;
            }

            if (context.CurrentState == MotorStateId.Grounded)
            {
                bool rescuedByBuffer = !context.Input.JumpPressed;
                context.ApplyJump();
                context.LastJumpUsedBuffer = rescuedByBuffer;

                if (rescuedByBuffer)
                {
                    context.Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.Buffer);
                }

                context.Events.Enqueue(MotorEventType.Jumped);
                SetState(MotorStateId.Airborne);
                return;
            }

            if (CanWallJump())
            {
                bool rescuedByBuffer = !context.Input.JumpPressed;
                context.ApplyWallJump();
                context.LastJumpUsedBuffer = rescuedByBuffer;

                if (rescuedByBuffer)
                {
                    context.Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.Buffer);
                }

                if (!context.TouchingWall)
                {
                    context.Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.WallStick);
                }

                context.Events.Enqueue(MotorEventType.WallJumped, valueA: context.WallDirection.x,
                    valueB: context.WallDirection.y, intA: context.WallNormalX);
                SetState(MotorStateId.Airborne);
                return;
            }

            if (context.CoyoteTimer > 0f)
            {
                context.ApplyJump();
                context.LastJumpUsedCoyote = true;
                context.Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.Coyote);
                context.Events.Enqueue(MotorEventType.Jumped);
                SetState(MotorStateId.Airborne);
                return;
            }

            // Only a fresh press: a buffered one is waiting for the ground.
            if (context.Input.JumpPressed && context.AirJumpsRemaining > 0)
            {
                context.AirJumpsRemaining--;
                context.ApplyJump();
                context.Events.Enqueue(MotorEventType.Jumped, intA: 1);
                SetState(MotorStateId.Airborne);
            }
        }

        bool CanStartDash()
        {
            MotorConfig config = context.Config;

            if (!config.EnableDash || !context.Input.DashPressed)
            {
                return false;
            }

            if (context.DashCooldownTimer > 0f || context.WallJumpLockoutTimer > 0f)
            {
                return false;
            }

            return context.Grounded || context.AirDashesRemaining > 0;
        }

        bool CanWallJump()
        {
            return context.Config.EnableWallMechanics
                && context.WallDirection != Vector2.zero
                && context.WallJumpLockoutTimer <= 0f
                && (context.CurrentState == MotorStateId.WallSlide || context.WallStickTimer > 0f);
        }

        bool CanEnterWallSlide()
        {
            MotorConfig config = context.Config;

            return config.EnableWallMechanics
                && context.WallDirection != Vector2.zero
                && context.VerticalVelocity < 0f
                && context.WallJumpLockoutTimer <= 0f;
        }

        void ReportLanding()
        {
            float impact = -context.VerticalVelocity;

            if (impact >= context.Config.LandEventThreshold)
            {
                context.Events.Enqueue(MotorEventType.Landed, valueA: impact);
            }
        }

        void IntegrateAndCollide(float dt)
        {
            Vector2 planarDelta = context.PlanarVelocity * dt;
            float verticalDelta = context.VerticalVelocity * dt;

            context.Contact = context.Surface.Move(planarDelta, verticalDelta);

            // Spec 9. A blocked move while rising may be a ledge corner.
            if (context.Contact.BlockedPlanar
                && context.VerticalVelocity > 0f
                && context.CurrentState == MotorStateId.Airborne
                && context.Surface.TryCornerNudge(context.Config.CornerCorrectionDistance))
            {
                context.Surface.Move(planarDelta, 0f);

                if (!context.CornerCorrectionReported)
                {
                    context.CornerCorrectionReported = true;
                    context.Events.Enqueue(MotorEventType.Forgiveness, reason: ForgivenessReason.CornerCorrection);
                }
            }

            if (context.Contact.BlockedUp && context.VerticalVelocity > 0f)
            {
                context.VerticalVelocity = 0f;
            }
        }

        void SetState(MotorStateId next)
        {
            MotorStateId previous = context.CurrentState;
            if (previous == next)
            {
                return;
            }

            states[(int)previous].Exit(context);
            context.CurrentState = next;
            StateEnteredAtTick = context.TickCount;
            context.TimeInState = 0f;

            historyStates[historyHead] = next;
            historyTimes[historyHead] = context.Time;
            historyHead = (historyHead + 1) % HistoryCapacity;
            if (historyCount < HistoryCapacity)
            {
                historyCount++;
            }

            context.Events.Enqueue(MotorEventType.StateChanged, oldState: previous, newState: next);
            states[(int)next].Enter(context);
        }

        void PublishSnapshot()
        {
            MotorConfig config = context.Config;
            float speed = context.PlanarVelocity.magnitude + Mathf.Abs(context.VerticalVelocity);

            Snapshot = new MotorStateSnapshot(
                context.CurrentState,
                context.PlanarVelocity,
                context.VerticalVelocity,
                speed,
                context.CoyoteTimer,
                context.JumpBufferTimer,
                context.DashCooldownTimer,
                context.WallStickTimer,
                context.WallJumpLockoutTimer,
                context.AirDashesRemaining,
                context.IsInApexWindow,
                context.Grounded,
                context.WallNormalX,
                context.LastJumpUsedCoyote,
                context.LastJumpUsedBuffer,
                context.TimeInState,
                context.Time,
                context.TickCount,
                context.DroppedTicks,
                context.Events.DroppedCount,
                context.AirJumpsRemaining);

            DebugMaxCoyote = config.CoyoteTime;
            DebugMaxBuffer = config.JumpBufferTime;
        }

        public float DebugMaxCoyote { get; private set; }
        public float DebugMaxBuffer { get; private set; }

        void DrainEvents()
        {
            int pending = context.Events.Count;
            if (pending == 0)
            {
                return;
            }

            for (int i = 0; i < pending; i++)
            {
                MotorEvent motorEvent = context.Events[i];

                for (int o = 0; o < observerCount; o++)
                {
                    observers[o]?.Invoke(motorEvent);
                }
            }

            context.Events.Clear();
        }

        /// <summary>Returns false when all observer slots are taken.</summary>
        public bool AddEventObserver(Action<MotorEvent> observer)
        {
            if (observer == null || observerCount == MaxObservers)
            {
                return false;
            }

            observers[observerCount++] = observer;
            return true;
        }

        public void RemoveEventObserver(Action<MotorEvent> observer)
        {
            for (int i = observerCount - 1; i >= 0; i--)
            {
                if (observers[i] == observer)
                {
                    if (i < observerCount - 1)
                    {
                        Array.Copy(observers, i + 1, observers, i, observerCount - i - 1);
                    }

                    observers[--observerCount] = null;
                    return;
                }
            }
        }

        /// <summary>Most recent transitions, oldest first.</summary>
        public int GetTransitionHistory(MotorStateId[] output, float[] times)
        {
            if (output == null || times == null)
            {
                return 0;
            }

            int usable = Mathf.Min(Mathf.Min(output.Length, times.Length), historyCount);
            int start = (historyHead - historyCount + HistoryCapacity * 2) % HistoryCapacity;

            for (int i = 0; i < usable; i++)
            {
                int index = (start + i) % HistoryCapacity;
                output[i] = historyStates[index];
                times[i] = historyTimes[index];
            }

            return usable;
        }

        public MotorStateId PreviousState => historyCount > 1
            ? historyStates[(historyHead - 2 + HistoryCapacity * 2) % HistoryCapacity]
            : context.CurrentState;
    }
}
