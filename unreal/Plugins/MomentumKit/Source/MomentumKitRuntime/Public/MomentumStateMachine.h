// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "MomentumTypes.h"

/** Everything the simulation remembers between ticks. */
struct MOMENTUMKITRUNTIME_API FMomentumContext
{
	FMomentumParams Params;

	/** Metres/second. X and Y are the ground plane (X is the wall axis), Z is up. */
	FVector Velocity = FVector::ZeroVector;

	/** Latched when the dash starts. */
	FVector2D DashDirection = FVector2D::ZeroVector;

	float CoyoteTimer = 0.0f;
	float JumpBufferTimer = 0.0f;
	float DashTimer = 0.0f;
	float DashCooldownTimer = 0.0f;
	float WallStickTimer = 0.0f;
	float WallJumpLockoutTimer = 0.0f;

	int32 AirDashesRemaining = 0;
	int32 AirJumpsRemaining = 0;
	FVector2D WallDirection = FVector2D::ZeroVector;
	int32 WallNormalX = 0;
	bool bTouchingWall = false;
	int32 TickCount = 0;
	int32 DroppedTicks = 0;

	bool bApexWindowAllowed = false;

	/** Decided once per tick from the starting velocity, so the drive, the gravity and the snapshot agree. */
	bool bApexWindowThisTick = false;

	bool bJumpHeldAtTakeoff = false;
	bool bLastJumpUsedCoyote = false;
	bool bLastJumpUsedBuffer = false;
	bool bCornerCorrectionReported = false;
	bool bApexHangReported = false;
	bool bGrounded = false;

	float DeltaTime = 0.0f;
	float Time = 0.0f;
	float TimeInState = 0.0f;

	EMomentumState CurrentState = EMomentumState::Grounded;
	FMomentumFrameInput Input = FMomentumFrameInput::Neutral();
	FMomentumContact Contact = FMomentumContact::None();

	bool IsInApexWindow() const { return bApexWindowThisTick; }
};

/**
 * The platformer simulation. Runs the tick order in spec section 4 and leaves position and collision to
 * IMomentumSurface.
 */
class MOMENTUMKITRUNTIME_API FMomentumStateMachine
{
public:
	FMomentumStateMachine();

	/** Surface points at a member, so the machine cannot be copied or moved. */
	FMomentumStateMachine(const FMomentumStateMachine&) = delete;
	FMomentumStateMachine& operator=(const FMomentumStateMachine&) = delete;
	FMomentumStateMachine(FMomentumStateMachine&&) = delete;
	FMomentumStateMachine& operator=(FMomentumStateMachine&&) = delete;

	/** Pass nullptr to run without a collision scene. */
	void Initialise(const FMomentumParams& InParams, IMomentumSurface* InSurface = nullptr);

	bool IsInitialised() const { return bInitialised; }

	void SetSurface(IMomentumSurface* InSurface)
	{
		HeadlessSurface.Delegate = InSurface;
		Surface = &HeadlessSurface;
	}

	/** Changes the parameters without resetting velocity, timers or state. */
	void UpdateParams(const FMomentumParams& InParams);

	/** Respawn in place. Fires no events. */
	void Reset(EMomentumState InitialState = EMomentumState::Grounded);

	/** Respawn at a position, in metres. Fires no events. */
	void ResetTo(const FVector& StartPositionMetres, EMomentumState InitialState = EMomentumState::Grounded);

	/** Runs one fixed step. Gameplay goes through UpdateFixed. */
	void Tick(float dt, const FMomentumFrameInput& Input);

	/** One step with the ground and wall flags supplied by the caller, for tests. */
	void TickSimulation(
		float dt,
		const FMomentumFrameInput& Input,
		bool bIsGrounded,
		bool bIsTouchingWall,
		int32 WallNormalX,
		FVector& InOutVelocity);

	/** Splits a frame into fixed ticks. */
	void UpdateFixed(float FrameDelta, const FMomentumFrameInput& FrameInput);

	const FMomentumStateSnapshot& GetSnapshot() const { return Snapshot; }
	EMomentumState GetState() const { return Ctx.CurrentState; }
	const FMomentumParams& GetParams() const { return Ctx.Params; }
	FVector GetVelocityMetres() const { return Ctx.Velocity; }
	void SetVelocityMetres(const FVector& NewVelocity) { Ctx.Velocity = NewVelocity; }
	FVector GetPositionMetres() const;
	int32 GetTickCount() const { return Ctx.TickCount; }
	float GetTime() const { return Ctx.Time; }
	float GetTimeInState() const { return Ctx.TimeInState; }
	bool IsGrounded() const { return Ctx.bGrounded; }
	int32 GetWallNormalX() const { return Ctx.WallNormalX; }
	int32 GetAirDashesRemaining() const { return Ctx.AirDashesRemaining; }
	int32 GetDroppedTicks() const { return Ctx.DroppedTicks; }
	bool IsInApexWindow() const { return Ctx.IsInApexWindow(); }

	/** Events since the last ClearEvents, oldest first. */
	int32 GetPendingEventCount() const { return Events.GetCount(); }
	const FMomentumEvent& GetPendingEvent(int32 Index) const { return Events[Index]; }
	int32 GetDroppedEventCount() const { return Events.GetDroppedCount(); }
	void ClearEvents() { Events.MarkDispatched(); }

	/** Most recent transitions, oldest first. Returns the number written. */
	int32 GetTransitionHistory(EMomentumState* OutStates, float* OutTimes, int32 MaxCount) const;

	/** Spec 11.4. Never overshoots. */
	static float Approach(float Current, float Target, float MaxDelta);

private:
	// Tick steps
	void AdvanceClocks(float dt);
	void TickTimers(float dt);
	void ReadSurface();
	void LatchInput(const FMomentumFrameInput& Input);
	void EvaluateWorldTransitions();
	void EvaluateActionTransitions();
	void IntegrateAndCollide(float dt);
	void PublishSnapshot();

	void SetState(EMomentumState Next);
	bool CanStartDash() const;
	bool CanWallJump() const;
	bool CanEnterWallSlide() const;
	void ReportLanding();

	bool EvaluateApexWindow() const;

	// State handlers. See the StateHandlers table.
	void EnterGrounded();
	void TickGrounded(float dt);
	void ExitGrounded();

	void EnterAirborne();
	void TickAirborne(float dt);
	void ExitAirborne();

	void EnterWallSlide();
	void TickWallSlide(float dt);
	void ExitWallSlide();

	void EnterDash();
	void TickDash(float dt);
	void ExitDash();

	void ApplyLockedDashVelocity(float Scale);

	// Formulas
	void ApplyHorizontalDrive();
	float ApplyGravity();
	void ApplyJump();
	void ApplyWallJump();
	FVector2D ResolveDashDirection() const;
	FVector2D FallbackFacing() const;

	struct FStateHandlers
	{
		void (FMomentumStateMachine::*Enter)();
		void (FMomentumStateMachine::*TickState)(float);
		void (FMomentumStateMachine::*Exit)();
	};

	// Indexed by EMomentumState.
	static const FStateHandlers StateHandlers[4];

	/**
	 * Forwards to Delegate, or integrates its own position when there is none. TickSimulation overrides the
	 * queries.
	 */
	class FHeadlessSurface : public IMomentumSurface
	{
	public:
		IMomentumSurface* Delegate = nullptr;
		bool bOverrideQueries = false;
		bool bHasGround = false;
		int32 WallNormalX = 0;
		FVector PositionMetres = FVector::ZeroVector;

		virtual bool GetIsGrounded() const override
		{
			if (bOverrideQueries)
			{
				return bHasGround;
			}

			return Delegate ? Delegate->GetIsGrounded() : false;
		}

		virtual int32 GetWallNormalX() const override
		{
			if (bOverrideQueries)
			{
				return WallNormalX;
			}

			return Delegate ? Delegate->GetWallNormalX() : 0;
		}

		virtual FVector2D GetWallDirection() const override
		{
			return Delegate && !bOverrideQueries ? Delegate->GetWallDirection() : FVector2D(GetWallNormalX(), 0.0);
		}

		virtual FVector GetPositionMetres() const override
		{
			return Delegate ? Delegate->GetPositionMetres() : PositionMetres;
		}

		virtual void SetPositionMetres(const FVector& NewPositionMetres) override
		{
			if (Delegate)
			{
				Delegate->SetPositionMetres(NewPositionMetres);
			}
			else
			{
				PositionMetres = NewPositionMetres;
			}
		}

		virtual FMomentumContact Move(const FVector2D& PlanarDeltaMetres, float VerticalDeltaMetres) override
		{
			if (Delegate)
			{
				return Delegate->Move(PlanarDeltaMetres, VerticalDeltaMetres);
			}

			PositionMetres.X += PlanarDeltaMetres.X;
			PositionMetres.Y += PlanarDeltaMetres.Y;
			PositionMetres.Z += VerticalDeltaMetres;

			return FMomentumContact::None();
		}

		virtual bool TryCornerNudge(float MaxUpDistanceMetres) override
		{
			return Delegate ? Delegate->TryCornerNudge(MaxUpDistanceMetres) : false;
		}

		virtual bool IsOnMovingPlatform() const override
		{
			return Delegate ? Delegate->IsOnMovingPlatform() : false;
		}
	};

	static constexpr int32 HistoryCapacity = 8;

	FMomentumContext Ctx;
	FMomentumEventQueue Events;
	FMomentumStateSnapshot Snapshot;

	IMomentumSurface* Surface = nullptr;
	FHeadlessSurface HeadlessSurface;

	EMomentumState HistoryStates[HistoryCapacity] = { EMomentumState::Grounded };
	float HistoryTimes[HistoryCapacity] = { 0.0f };
	int32 HistoryHead = 0;
	int32 HistoryCount = 0;

	float Accumulator = 0.0f;
	bool bJumpPressPending = false;
	bool bDashPressPending = false;
	bool bInitialised = false;
};
