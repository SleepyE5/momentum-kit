// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumStateMachine.h"

// Spec 11.4. Never overshoots.
float FMomentumStateMachine::Approach(float Current, float Target, float MaxDelta)
{
	const float Delta = Target - Current;
	if (FMath::Abs(Delta) <= MaxDelta)
	{
		return Target;
	}

	return Current + (Delta > 0.0f ? MaxDelta : -MaxDelta);
}

FMomentumStateMachine::FMomentumStateMachine()
{
	Surface = &HeadlessSurface;
}

// Indexed by EMomentumState.
const FMomentumStateMachine::FStateHandlers FMomentumStateMachine::StateHandlers[4] =
{
	/* Grounded   */ { &FMomentumStateMachine::EnterGrounded,   &FMomentumStateMachine::TickGrounded,   &FMomentumStateMachine::ExitGrounded },
	/* Airborne   */ { &FMomentumStateMachine::EnterAirborne,   &FMomentumStateMachine::TickAirborne,   &FMomentumStateMachine::ExitAirborne },
	/* WallSlide  */ { &FMomentumStateMachine::EnterWallSlide,  &FMomentumStateMachine::TickWallSlide,  &FMomentumStateMachine::ExitWallSlide },
	/* Dash       */ { &FMomentumStateMachine::EnterDash,       &FMomentumStateMachine::TickDash,       &FMomentumStateMachine::ExitDash }
};

void FMomentumStateMachine::Initialise(const FMomentumParams& InParams, IMomentumSurface* InSurface)
{
	Ctx.Params = InParams;
	Ctx.Params.ClampFields();

	// The machine always ticks through the wrapper, which is where TickSimulation injects its ground and wall
	// flags.
	HeadlessSurface.Delegate = InSurface;
	Surface = &HeadlessSurface;

	bInitialised = true;
	Reset(EMomentumState::Grounded);
}

void FMomentumStateMachine::UpdateParams(const FMomentumParams& InParams)
{
	Ctx.Params = InParams;
	Ctx.Params.ClampFields();

	// A config with fewer air dashes than the ones already spent must not go negative.
	Ctx.AirDashesRemaining = FMath::Min(Ctx.AirDashesRemaining, Ctx.Params.MaxAirDashes);
	Ctx.AirJumpsRemaining = FMath::Min(Ctx.AirJumpsRemaining, Ctx.Params.MaxAirJumps);
}

void FMomentumStateMachine::Reset(EMomentumState InitialState)
{
	ResetTo(Surface->GetPositionMetres(), InitialState);
}

void FMomentumStateMachine::ResetTo(const FVector& StartPositionMetres, EMomentumState InitialState)
{
	Ctx.Velocity = FVector::ZeroVector;
	Ctx.DashDirection = FVector2D::ZeroVector;

	Ctx.CoyoteTimer = 0.0f;
	Ctx.JumpBufferTimer = 0.0f;
	Ctx.DashTimer = 0.0f;
	Ctx.DashCooldownTimer = 0.0f;
	Ctx.WallStickTimer = 0.0f;
	Ctx.WallJumpLockoutTimer = 0.0f;

	Ctx.AirDashesRemaining = Ctx.Params.MaxAirDashes;
	Ctx.AirJumpsRemaining = Ctx.Params.MaxAirJumps;
	Ctx.bApexWindowAllowed = false;
	Ctx.bApexWindowThisTick = false;
	Ctx.bJumpHeldAtTakeoff = false;
	Ctx.bLastJumpUsedCoyote = false;
	Ctx.bLastJumpUsedBuffer = false;
	Ctx.bCornerCorrectionReported = false;
	Ctx.bApexHangReported = false;

	Ctx.Time = 0.0f;
	Ctx.TimeInState = 0.0f;
	Ctx.TickCount = 0;
	Ctx.DroppedTicks = 0;
	Ctx.Contact = FMomentumContact::None();
	Ctx.Input = FMomentumFrameInput::Neutral();

	Ctx.bGrounded = (InitialState == EMomentumState::Grounded);
	Ctx.WallNormalX = 0;
	Ctx.WallDirection = FVector2D::ZeroVector;
	Ctx.bTouchingWall = false;

	Accumulator = 0.0f;
	bJumpPressPending = false;
	bDashPressPending = false;
	HistoryHead = 0;
	HistoryCount = 0;
	Events.Clear();

	Surface->SetPositionMetres(StartPositionMetres);

	Ctx.CurrentState = InitialState;
	HistoryStates[0] = InitialState;
	HistoryTimes[0] = 0.0f;
	HistoryHead = 1;
	HistoryCount = 1;

	// Enter without SetState, so a respawn fires no events.
	(this->*(StateHandlers[static_cast<int32>(InitialState)].Enter))();
	PublishSnapshot();
}

void FMomentumStateMachine::Tick(float dt, const FMomentumFrameInput& Input)
{
	if (!bInitialised)
	{
		return;
	}

	if (dt <= 0.0f)
	{
		return;
	}

	dt = FMath::Min(dt, Ctx.Params.TimeStep * Ctx.Params.MaxSubSteps);

	AdvanceClocks(dt);   // 2
	TickTimers(dt);      // 3
	ReadSurface();
	LatchInput(Input);   // 4 + 5

	// Steps 6 and 7. World transitions first, so a landing and its buffered jump share a tick.
	EvaluateWorldTransitions();
	EvaluateActionTransitions();

	// After the transitions and before the handlers, so the drive, the gravity and the snapshot agree.
	Ctx.bApexWindowThisTick = EvaluateApexWindow();

	// Steps 8-10
	const FStateHandlers& Handlers = StateHandlers[static_cast<int32>(Ctx.CurrentState)];
	(this->*(Handlers.TickState))(dt);
	IntegrateAndCollide(dt);

	// Step 11
	Ctx.Velocity.Z = FMath::Max(Ctx.Velocity.Z, -Ctx.Params.MaxFallSpeed);

	// Step 12
	PublishSnapshot();
}

void FMomentumStateMachine::AdvanceClocks(float dt)
{
	Ctx.DeltaTime = dt;
	Ctx.Time += dt;
	Ctx.TimeInState += dt;
	Ctx.TickCount++;
}

// Before input is read, so a press on the expiry tick still counts.
void FMomentumStateMachine::TickTimers(float dt)
{
	Ctx.JumpBufferTimer = FMath::Max(0.0f, Ctx.JumpBufferTimer - dt);
	Ctx.CoyoteTimer = FMath::Max(0.0f, Ctx.CoyoteTimer - dt);
	Ctx.DashCooldownTimer = FMath::Max(0.0f, Ctx.DashCooldownTimer - dt);

	Ctx.DashTimer = FMath::Max(0.0f, Ctx.DashTimer - dt);

	Ctx.WallStickTimer = FMath::Max(0.0f, Ctx.WallStickTimer - dt);
	Ctx.WallJumpLockoutTimer = FMath::Max(0.0f, Ctx.WallJumpLockoutTimer - dt);
}

void FMomentumStateMachine::ReadSurface()
{
	// The ground probe can still reach the floor on the first ticks of a low jump.
	const bool bRising = Ctx.CurrentState == EMomentumState::Airborne && Ctx.Velocity.Z > 0.0f;
	Ctx.bGrounded = Surface->GetIsGrounded() && !bRising;

	const FVector2D WallDirection = Surface->GetWallDirection();
	Ctx.bTouchingWall = !WallDirection.IsNearlyZero();

	// During the stick grace the last wall side is kept, so a wall jump still knows which way to go.
	const bool bInStickGrace = Ctx.CurrentState == EMomentumState::WallSlide && Ctx.WallStickTimer > 0.0f;
	if (Ctx.bTouchingWall || !bInStickGrace)
	{
		Ctx.WallDirection = WallDirection;
		Ctx.WallNormalX = Surface->GetWallNormalX();
	}
}

void FMomentumStateMachine::LatchInput(const FMomentumFrameInput& Input)
{
	Ctx.Input = Input;

	if (Input.bJumpPressed)
	{
		Ctx.JumpBufferTimer = Ctx.Params.JumpBufferTime;
	}

	// Step 5. ApplyJump zeroes it again if a jump follows this tick.
	if (Ctx.bGrounded)
	{
		Ctx.CoyoteTimer = Ctx.Params.CoyoteTime;
	}
}

void FMomentumStateMachine::EvaluateWorldTransitions()
{
	switch (Ctx.CurrentState)
	{
	case EMomentumState::Grounded:
		if (!Ctx.bGrounded)
		{
			SetState(EMomentumState::Airborne);
		}
		break;

	case EMomentumState::Airborne:
		if (Ctx.bGrounded)
		{
			ReportLanding();
			SetState(EMomentumState::Grounded);
		}
		else if (CanEnterWallSlide())
		{
			SetState(EMomentumState::WallSlide);
		}
		break;

	case EMomentumState::WallSlide:
		if (Ctx.bGrounded)
		{
			ReportLanding();
			SetState(EMomentumState::Grounded);
		}
		else if (Ctx.bTouchingWall)
		{
			Ctx.WallStickTimer = Ctx.Params.WallStickTime;
		}
		else if (Ctx.Velocity.Z > 0.0f || Ctx.WallStickTimer <= 0.0f)
		{
			Ctx.WallNormalX = 0;
			Ctx.WallDirection = FVector2D::ZeroVector;
			SetState(EMomentumState::Airborne);
		}
		break;

	case EMomentumState::Dash:
		if (Ctx.DashTimer <= 0.0f || Ctx.Contact.bBlockedPlanar)
		{
			SetState(Ctx.bGrounded ? EMomentumState::Grounded : EMomentumState::Airborne);
		}
		break;

	default:
		break;
	}
}

void FMomentumStateMachine::EvaluateActionTransitions()
{
	if (Ctx.CurrentState == EMomentumState::Dash)
	{
		return;
	}

	// A dash wins over a jump on the same tick.
	if (CanStartDash())
	{
		Ctx.DashDirection = ResolveDashDirection();

		if (!Ctx.bGrounded && Ctx.AirDashesRemaining > 0)
		{
			Ctx.AirDashesRemaining--;
		}

		SetState(EMomentumState::Dash);
		Events.Enqueue(EMomentumEventType::DashStarted, EMomentumState::Grounded, EMomentumState::Dash,
			EMomentumForgivenessReason::Coyote, Ctx.DashDirection.X, Ctx.DashDirection.Y, 0);
		return;
	}

	const bool bJumpWanted = Ctx.Input.bJumpPressed || Ctx.JumpBufferTimer > 0.0f;
	if (!bJumpWanted)
	{
		return;
	}

	if (Ctx.CurrentState == EMomentumState::Grounded)
	{
		const bool bRescuedByBuffer = !Ctx.Input.bJumpPressed;
		ApplyJump();
		Ctx.bLastJumpUsedBuffer = bRescuedByBuffer;

		if (bRescuedByBuffer)
		{
			Events.Enqueue(EMomentumEventType::Forgiveness, EMomentumState::Grounded, EMomentumState::Grounded,
				EMomentumForgivenessReason::Buffer);
		}

		Events.Enqueue(EMomentumEventType::Jumped);
		SetState(EMomentumState::Airborne);
		return;
	}

	if (CanWallJump())
	{
		const bool bRescuedByBuffer = !Ctx.Input.bJumpPressed;
		ApplyWallJump();
		Ctx.bLastJumpUsedBuffer = bRescuedByBuffer;

		if (bRescuedByBuffer)
		{
			Events.Enqueue(EMomentumEventType::Forgiveness, EMomentumState::WallSlide, EMomentumState::WallSlide,
				EMomentumForgivenessReason::Buffer);
		}

		if (!Ctx.bTouchingWall)
		{
			Events.Enqueue(EMomentumEventType::Forgiveness, EMomentumState::WallSlide, EMomentumState::WallSlide,
				EMomentumForgivenessReason::WallStick);
		}

		Events.Enqueue(EMomentumEventType::WallJumped, EMomentumState::WallSlide, EMomentumState::Airborne,
			EMomentumForgivenessReason::Coyote, Ctx.WallDirection.X, Ctx.WallDirection.Y, Ctx.WallNormalX);
		SetState(EMomentumState::Airborne);
		return;
	}

	if (Ctx.CoyoteTimer > 0.0f)
	{
		ApplyJump();
		Ctx.bLastJumpUsedCoyote = true;
		Events.Enqueue(EMomentumEventType::Forgiveness, EMomentumState::Airborne, EMomentumState::Airborne,
			EMomentumForgivenessReason::Coyote);
		Events.Enqueue(EMomentumEventType::Jumped);
		SetState(EMomentumState::Airborne);
		return;
	}

	// Only a fresh press: a buffered one is waiting for the ground.
	if (Ctx.Input.bJumpPressed && Ctx.AirJumpsRemaining > 0)
	{
		Ctx.AirJumpsRemaining--;
		ApplyJump();
		Events.Enqueue(EMomentumEventType::Jumped, EMomentumState::Airborne, EMomentumState::Airborne,
			EMomentumForgivenessReason::Coyote, 0.0f, 0.0f, 1);
		SetState(EMomentumState::Airborne);
	}
}

void FMomentumStateMachine::IntegrateAndCollide(float dt)
{
	const FVector2D PlanarDelta(Ctx.Velocity.X * dt, Ctx.Velocity.Y * dt);
	const float VerticalDelta = Ctx.Velocity.Z * dt;

	Ctx.Contact = Surface->Move(PlanarDelta, VerticalDelta);

	// Spec 9. A blocked move while rising may be a ledge corner.
	if (Ctx.Contact.bBlockedPlanar
		&& Ctx.Velocity.Z > 0.0f
		&& Ctx.CurrentState == EMomentumState::Airborne
		&& Surface->TryCornerNudge(Ctx.Params.CornerCorrectionDistance))
	{
		Surface->Move(PlanarDelta, 0.0f);

		if (!Ctx.bCornerCorrectionReported)
		{
			Ctx.bCornerCorrectionReported = true;
			Events.Enqueue(EMomentumEventType::Forgiveness, EMomentumState::Airborne, EMomentumState::Airborne,
				EMomentumForgivenessReason::CornerCorrection);
		}
	}

	if (Ctx.Contact.bBlockedUp && Ctx.Velocity.Z > 0.0f)
	{
		Ctx.Velocity.Z = 0.0f;
	}
}

void FMomentumStateMachine::SetState(EMomentumState Next)
{
	const EMomentumState Previous = Ctx.CurrentState;
	if (Previous == Next)
	{
		return;
	}

	const FStateHandlers& PreviousHandlers = StateHandlers[static_cast<int32>(Previous)];
	const FStateHandlers& NextHandlers = StateHandlers[static_cast<int32>(Next)];

	(this->*(PreviousHandlers.Exit))();
	Ctx.CurrentState = Next;
	Ctx.TimeInState = 0.0f;

	HistoryStates[HistoryHead] = Next;
	HistoryTimes[HistoryHead] = Ctx.Time;
	HistoryHead = (HistoryHead + 1) % HistoryCapacity;
	if (HistoryCount < HistoryCapacity)
	{
		HistoryCount++;
	}

	Events.Enqueue(EMomentumEventType::StateChanged, Previous, Next);
	(this->*(NextHandlers.Enter))();
}

void FMomentumStateMachine::ReportLanding()
{
	const float Impact = -Ctx.Velocity.Z;

	if (Impact >= Ctx.Params.LandEventThreshold)
	{
		Events.Enqueue(EMomentumEventType::Landed, EMomentumState::Airborne, EMomentumState::Grounded,
			EMomentumForgivenessReason::Coyote, Impact);
	}
}

void FMomentumStateMachine::PublishSnapshot()
{
	FMomentumStateSnapshot Next;
	Next.State = Ctx.CurrentState;
	Next.Velocity = Ctx.Velocity;
	Next.VerticalVelocity = Ctx.Velocity.Z;
	Next.Speed = FVector2D(Ctx.Velocity.X, Ctx.Velocity.Y).Size() + FMath::Abs(Ctx.Velocity.Z);
	Next.RemainingCoyoteTime = Ctx.CoyoteTimer;
	Next.RemainingJumpBufferTime = Ctx.JumpBufferTimer;
	Next.RemainingDashCooldown = Ctx.DashCooldownTimer;
	Next.RemainingWallStickTime = Ctx.WallStickTimer;
	Next.RemainingWallJumpLockout = Ctx.WallJumpLockoutTimer;
	Next.AirDashesRemaining = Ctx.AirDashesRemaining;
	Next.AirJumpsRemaining = Ctx.AirJumpsRemaining;
	Next.bIsAtJumpApex = Ctx.IsInApexWindow();
	Next.bIsGrounded = Ctx.bGrounded;
	Next.WallNormalX = Ctx.WallNormalX;
	Next.bLastJumpUsedCoyote = Ctx.bLastJumpUsedCoyote;
	Next.bLastJumpUsedBuffer = Ctx.bLastJumpUsedBuffer;
	Next.TimeInState = Ctx.TimeInState;
	Next.Time = Ctx.Time;
	Next.TickCount = Ctx.TickCount;
	Next.DroppedTicks = Ctx.DroppedTicks;
	Next.DroppedEventCount = Events.GetDroppedCount();
	Next.Position = Surface->GetPositionMetres();

	Snapshot = Next;
}

void FMomentumStateMachine::TickSimulation(
	float dt,
	const FMomentumFrameInput& Input,
	bool bIsGrounded,
	bool bIsTouchingWall,
	int32 WallNormalX,
	FVector& InOutVelocity)
{
	// Same code path as the component, with the ground and wall flags supplied by the caller.
	HeadlessSurface.bOverrideQueries = true;
	HeadlessSurface.bHasGround = bIsGrounded;
	HeadlessSurface.WallNormalX = bIsTouchingWall ? WallNormalX : 0;

	Ctx.Velocity = InOutVelocity;
	Tick(dt, Input);
	InOutVelocity = Ctx.Velocity;

	HeadlessSurface.bOverrideQueries = false;
}

void FMomentumStateMachine::UpdateFixed(float FrameDelta, const FMomentumFrameInput& FrameInput)
{
	if (!bInitialised)
	{
		return;
	}

	const float TimeStep = Ctx.Params.TimeStep;
	const float Budget = TimeStep * Ctx.Params.MaxSubSteps;

	// The epsilon covers float error: 1.0 / (1/60) floors to 59.
	const int32 WantedTicks = FMath::FloorToInt(FrameDelta / TimeStep + 1e-4f);

	// Time beyond MaxSubSteps is dropped, so a hitch slows the game instead of teleporting the body.
	if (FrameDelta > Budget)
	{
		FrameDelta = Budget;
	}

	Accumulator += FrameDelta;

	// A frame shorter than one tick runs nothing, so presses are held until a tick consumes them.
	bJumpPressPending |= FrameInput.bJumpPressed;
	bDashPressPending |= FrameInput.bDashPressed;

	int32 Ticked = 0;
	while (Accumulator >= TimeStep && Ticked < Ctx.Params.MaxSubSteps)
	{
		const FMomentumFrameInput TickInput(FrameInput.Move, bJumpPressPending, FrameInput.bJumpHeld, bDashPressPending);
		bJumpPressPending = false;
		bDashPressPending = false;

		Tick(TimeStep, TickInput);
		Accumulator -= TimeStep;
		Ticked++;
	}

	// Set after the loop so the frame that hitched is the one that reports it.
	Ctx.DroppedTicks = FMath::Max(0, WantedTicks - Ticked);
	Snapshot.DroppedTicks = Ctx.DroppedTicks;
}

FVector FMomentumStateMachine::GetPositionMetres() const
{
	return Surface->GetPositionMetres();
}

int32 FMomentumStateMachine::GetTransitionHistory(EMomentumState* OutStates, float* OutTimes, int32 MaxCount) const
{
	if (OutStates == nullptr || OutTimes == nullptr)
	{
		return 0;
	}

	const int32 Usable = FMath::Min(FMath::Min(MaxCount, HistoryCapacity), HistoryCount);
	const int32 Start = (HistoryHead - HistoryCount + HistoryCapacity * 2) % HistoryCapacity;

	for (int32 i = 0; i < Usable; i++)
	{
		const int32 Index = (Start + i) % HistoryCapacity;
		OutStates[i] = HistoryStates[Index];
		OutTimes[i] = HistoryTimes[Index];
	}

	return Usable;
}

// Spec 5.1.
void FMomentumStateMachine::ApplyHorizontalDrive()
{
	const FMomentumParams& Params = Ctx.Params;
	const float dt = Ctx.DeltaTime;

	if (Ctx.WallJumpLockoutTimer > 0.0f)
	{
		return;
	}

	const FVector2D Move = Ctx.Input.Move;
	const bool bHasInput = Move.SizeSquared() > Params.InputDeadzone * Params.InputDeadzone;

	if (!bHasInput)
	{
		const float Decel = Ctx.CurrentState == EMomentumState::Grounded ? Params.GroundDeceleration : Params.AirDeceleration;
		const float BrakeLimit = Decel * dt;
		Ctx.Velocity.X = Approach(Ctx.Velocity.X, 0.0f, BrakeLimit);
		Ctx.Velocity.Y = Approach(Ctx.Velocity.Y, 0.0f, BrakeLimit);
		return;
	}

	const FVector2D Direction = Move.GetSafeNormal();
	const bool bTurning = FVector2D::DotProduct(FVector2D(Ctx.Velocity.X, Ctx.Velocity.Y), Direction) < 0.0f;

	const float Accel = Ctx.CurrentState == EMomentumState::Grounded
		? (bTurning ? Params.GroundTurnAcceleration : Params.GroundAcceleration)
		: (bTurning ? Params.AirTurnAcceleration : Params.AirAcceleration);

	float MaxSpeed = Params.MaxSpeed;
	if (Ctx.IsInApexWindow())
	{
		MaxSpeed *= Params.ApexSpeedBonus;
	}

	const FVector2D Target = Direction * MaxSpeed;
	const float Limit = Accel * dt;

	Ctx.Velocity.X = Approach(Ctx.Velocity.X, Target.X, Limit);
	Ctx.Velocity.Y = Approach(Ctx.Velocity.Y, Target.Y, Limit);
}

// Reads the velocity at the start of the tick (spec 12.2).
bool FMomentumStateMachine::EvaluateApexWindow() const
{
	return Ctx.bApexWindowAllowed
		&& Ctx.CurrentState != EMomentumState::Grounded
		&& Ctx.CurrentState != EMomentumState::Dash
		&& FMath::Abs(Ctx.Velocity.Z) <= Ctx.Params.ApexVelocityThreshold;
}

// Spec 5.2, first match wins. Returns the gravity scale that was used.
float FMomentumStateMachine::ApplyGravity()
{
	const FMomentumParams& Params = Ctx.Params;
	const float dt = Ctx.DeltaTime;

	if (Ctx.CurrentState == EMomentumState::Dash)
	{
		return 0.0f;
	}

	float Scale = 1.0f;
	float Gravity = Params.GetBaseGravityMagnitude();

	if (Ctx.Velocity.Z > 0.0f && !Ctx.Input.bJumpHeld)
	{
		Scale = Params.JumpCutGravityMultiplier;
		Gravity = Params.GetBaseGravityMagnitude() * Scale;
	}
	else if (Ctx.IsInApexWindow())
	{
		Scale = Params.ApexGravityMultiplier;
		Gravity = Params.GetBaseGravityMagnitude() * Scale;

		if (!Ctx.bApexHangReported)
		{
			Ctx.bApexHangReported = true;
			Events.Enqueue(EMomentumEventType::Forgiveness, Ctx.CurrentState, Ctx.CurrentState,
				EMomentumForgivenessReason::ApexHang);
		}
	}
	else if (Ctx.Velocity.Z < 0.0f)
	{
		Scale = Params.FallGravityMultiplier;
		Gravity = Params.GetBaseGravityMagnitude() * Scale;
	}

	Ctx.Velocity.Z -= Gravity * dt;
	return Scale;
}

// Spec 7.1. Used by ground, coyote and buffered jumps.
void FMomentumStateMachine::ApplyJump()
{
	Ctx.Velocity.Z = Ctx.Params.GetInitialJumpVelocity();
	Ctx.CoyoteTimer = 0.0f;
	Ctx.JumpBufferTimer = 0.0f;
	Ctx.bJumpHeldAtTakeoff = Ctx.Input.bJumpHeld;
	Ctx.bApexWindowAllowed = true;
	Ctx.bCornerCorrectionReported = false;
	Ctx.bApexHangReported = false;

	Ctx.bLastJumpUsedCoyote = false;
	Ctx.bLastJumpUsedBuffer = false;
}

// Spec 8.
void FMomentumStateMachine::ApplyWallJump()
{
	const FVector2D Impulse = Ctx.Params.WallJumpVelocity;
	const FVector2D Planar(Ctx.Velocity.X, Ctx.Velocity.Y);
	const FVector2D AlongWall = Planar - Ctx.WallDirection * FVector2D::DotProduct(Planar, Ctx.WallDirection);
	Ctx.Velocity.X = AlongWall.X - Ctx.WallDirection.X * Impulse.X;
	Ctx.Velocity.Y = AlongWall.Y - Ctx.WallDirection.Y * Impulse.X;
	Ctx.Velocity.Z = Impulse.Y;
	Ctx.WallJumpLockoutTimer = Ctx.Params.WallJumpControlLockTime;
	Ctx.CoyoteTimer = 0.0f;
	Ctx.JumpBufferTimer = 0.0f;
	Ctx.bApexWindowAllowed = true;
	Ctx.bLastJumpUsedCoyote = false;
	Ctx.bLastJumpUsedBuffer = false;
}

// Spec 10. No input: dash where the body is heading, or +X when standing still.
FVector2D FMomentumStateMachine::ResolveDashDirection() const
{
	const FVector2D Move = Ctx.Input.Move;

	if (!Ctx.Params.bAllowDiagonalDash)
	{
		if (Move.SizeSquared() <= Ctx.Params.InputDeadzone * Ctx.Params.InputDeadzone)
		{
			return FallbackFacing();
		}

		return FMath::Abs(Move.X) >= FMath::Abs(Move.Y)
			? FVector2D(Move.X > 0.0f ? 1.0f : -1.0f, 0.0f)
			: FVector2D(0.0f, Move.Y > 0.0f ? 1.0f : -1.0f);
	}

	if (Move.SizeSquared() <= Ctx.Params.InputDeadzone * Ctx.Params.InputDeadzone)
	{
		return FallbackFacing();
	}

	return Move.GetSafeNormal();
}

FVector2D FMomentumStateMachine::FallbackFacing() const
{
	const FVector2D Planar(Ctx.Velocity.X, Ctx.Velocity.Y);
	if (Planar.SizeSquared() > Ctx.Params.InputDeadzone * Ctx.Params.InputDeadzone)
	{
		return Planar.GetSafeNormal();
	}

	return FVector2D(1.0f, 0.0f);
}

void FMomentumStateMachine::ApplyLockedDashVelocity(float Scale)
{
	const float Speed = Ctx.Params.DashSpeed * Scale;
	Ctx.Velocity.X = Ctx.DashDirection.X * Speed;
	Ctx.Velocity.Y = Ctx.DashDirection.Y * Speed;

	// A 3D dash is flat.
	Ctx.Velocity.Z = 0.0f;
}

bool FMomentumStateMachine::CanStartDash() const
{
	if (!Ctx.Params.bEnableDash || !Ctx.Input.bDashPressed)
	{
		return false;
	}

	if (Ctx.DashCooldownTimer > 0.0f || Ctx.WallJumpLockoutTimer > 0.0f)
	{
		return false;
	}

	return Ctx.bGrounded || Ctx.AirDashesRemaining > 0;
}

bool FMomentumStateMachine::CanWallJump() const
{
	return Ctx.Params.bEnableWallMechanics
		&& !Ctx.WallDirection.IsNearlyZero()
		&& Ctx.WallJumpLockoutTimer <= 0.0f
		&& (Ctx.CurrentState == EMomentumState::WallSlide || Ctx.WallStickTimer > 0.0f);
}

bool FMomentumStateMachine::CanEnterWallSlide() const
{
	return Ctx.Params.bEnableWallMechanics
		&& !Ctx.WallDirection.IsNearlyZero()
		&& Ctx.Velocity.Z < 0.0f
		&& Ctx.WallJumpLockoutTimer <= 0.0f;
}

void FMomentumStateMachine::EnterGrounded()
{
	Ctx.Velocity.Z = 0.0f;
	Ctx.bApexWindowAllowed = false;
	Ctx.bApexHangReported = false;
	Ctx.bCornerCorrectionReported = false;
	Ctx.WallStickTimer = 0.0f;
	Ctx.AirDashesRemaining = Ctx.Params.MaxAirDashes;
	Ctx.AirJumpsRemaining = Ctx.Params.MaxAirJumps;
}

void FMomentumStateMachine::TickGrounded(float dt)
{
	ApplyHorizontalDrive();
}

void FMomentumStateMachine::ExitGrounded()
{
}

void FMomentumStateMachine::EnterAirborne()
{
}

void FMomentumStateMachine::TickAirborne(float dt)
{
	ApplyHorizontalDrive();
	ApplyGravity();
}

void FMomentumStateMachine::ExitAirborne()
{
}

void FMomentumStateMachine::EnterWallSlide()
{
	Ctx.WallStickTimer = Ctx.Params.WallStickTime;

	Ctx.Velocity.Z = FMath::Max(Ctx.Velocity.Z, -Ctx.Params.WallSlideMaxSpeed);
}

void FMomentumStateMachine::TickWallSlide(float dt)
{
	ApplyHorizontalDrive();

	Ctx.Velocity.Z = Approach(Ctx.Velocity.Z, -Ctx.Params.WallSlideMaxSpeed, Ctx.Params.WallSlideAcceleration * dt);

	// Pushing away from the wall ends the stick grace at once.
	if (FVector2D::DotProduct(Ctx.Input.Move, Ctx.WallDirection) < -Ctx.Params.InputDeadzone)
	{
		Ctx.WallStickTimer = 0.0f;
	}
}

void FMomentumStateMachine::ExitWallSlide()
{
}

void FMomentumStateMachine::EnterDash()
{
	Ctx.DashTimer = Ctx.Params.DashDuration;
	ApplyLockedDashVelocity(1.0f);
}

void FMomentumStateMachine::TickDash(float dt)
{
	ApplyLockedDashVelocity(1.0f);
}

void FMomentumStateMachine::ExitDash()
{
	const bool bBlockedIntoWall = Ctx.Contact.bBlockedPlanar;

	// No momentum is kept after hitting a wall.
	const float Keep = bBlockedIntoWall ? 0.0f : Ctx.Params.DashEndMomentumMultiplier;
	ApplyLockedDashVelocity(Keep);

	Ctx.DashTimer = 0.0f;
	Ctx.DashCooldownTimer = Ctx.Params.DashCooldown;
	Ctx.bApexWindowAllowed = false;

	Events.Enqueue(EMomentumEventType::DashEnded, EMomentumState::Dash, Ctx.CurrentState,
		EMomentumForgivenessReason::Coyote, Keep);

	if (!bBlockedIntoWall && !Ctx.bGrounded && Keep > 0.0f)
	{
		Events.Enqueue(EMomentumEventType::Forgiveness, Ctx.CurrentState, Ctx.CurrentState,
			EMomentumForgivenessReason::DashMomentum);
	}
}
