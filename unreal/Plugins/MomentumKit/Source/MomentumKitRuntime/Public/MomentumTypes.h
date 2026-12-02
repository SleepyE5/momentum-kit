// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "MomentumTypes.generated.h"

/** The simulation works in metres; Unreal works in centimetres. */
namespace MomentumUnits
{
	inline constexpr float UnitsPerMeter = 100.0f;
}

/** Default values from spec section 3. */
namespace MomentumDefaults
{
	inline constexpr float MaxSpeed = 11.0f;
	inline constexpr float GroundAcceleration = 95.0f;
	inline constexpr float GroundDeceleration = 110.0f;
	inline constexpr float GroundTurnAcceleration = 150.0f;
	inline constexpr float AirAcceleration = 65.0f;
	inline constexpr float AirDeceleration = 45.0f;
	inline constexpr float AirTurnAcceleration = 85.0f;

	inline constexpr float JumpHeight = 3.6f;
	inline constexpr float TimeToJumpApex = 0.36f;
	inline constexpr float FallGravityMultiplier = 1.65f;
	inline constexpr float JumpCutGravityMultiplier = 2.8f;
	inline constexpr float MaxFallSpeed = 24.0f;
	inline constexpr int32 MaxAirJumps = 0;

	inline constexpr float ApexVelocityThreshold = 2.2f;
	inline constexpr float ApexGravityMultiplier = 0.45f;
	inline constexpr float ApexSpeedBonus = 1.15f;

	inline constexpr float CoyoteTime = 0.12f;
	inline constexpr float JumpBufferTime = 0.14f;
	inline constexpr float CornerCorrectionDistance = 0.28f;
	inline constexpr float WallStickTime = 0.10f;
	inline constexpr float LandEventThreshold = 1.0f;

	inline constexpr bool bEnableWallMechanics = true;
	inline constexpr float WallSlideMaxSpeed = 3.2f;
	inline constexpr float WallSlideAcceleration = 25.0f;
	inline constexpr float WallJumpVelocityX = 12.5f;
	inline constexpr float WallJumpVelocityY = 15.5f;
	inline constexpr float WallJumpControlLockTime = 0.14f;

	inline constexpr bool bEnableDash = true;
	inline constexpr bool bAllowDiagonalDash = true;
	inline constexpr float DashSpeed = 24.0f;
	inline constexpr float DashDuration = 0.16f;
	inline constexpr float DashCooldown = 0.25f;
	inline constexpr int32 MaxAirDashes = 1;
	inline constexpr float DashEndMomentumMultiplier = 0.55f;

	inline constexpr float TimeStep = 1.0f / 60.0f;
	inline constexpr int32 MaxSubSteps = 4;
	inline constexpr float UnitsPerMeter = 100.0f;
	inline constexpr float SkinWidth = 0.01f;
	inline constexpr float MaxDepenetrationDepth = 0.2f;
	inline constexpr float InputDeadzone = 0.01f;
}

/** State ids. They index the handler table, so append new ones at the end. */
UENUM(BlueprintType)
enum class EMomentumState : uint8
{
	Grounded UMETA(DisplayName = "Grounded"),
	Airborne UMETA(DisplayName = "Airborne"),
	WallSlide UMETA(DisplayName = "Wall Slide"),
	Dash UMETA(DisplayName = "Dash")
};

/** Which forgiveness mechanic helped the player. */
UENUM(BlueprintType)
enum class EMomentumForgivenessReason : uint8
{
	Coyote UMETA(DisplayName = "Coyote Time"),
	Buffer UMETA(DisplayName = "Jump Buffer"),
	CornerCorrection UMETA(DisplayName = "Corner Correction"),
	WallStick UMETA(DisplayName = "Wall Stick"),
	ApexHang UMETA(DisplayName = "Apex Hang"),
	DashMomentum UMETA(DisplayName = "Dash Momentum")
};

UENUM(BlueprintType)
enum class EMomentumEventType : uint8
{
	None UMETA(Hidden),
	StateChanged UMETA(DisplayName = "State Changed"),
	Jumped UMETA(DisplayName = "Jumped"),
	Landed UMETA(DisplayName = "Landed"),
	WallJumped UMETA(DisplayName = "Wall Jumped"),
	DashStarted UMETA(DisplayName = "Dash Started"),
	DashEnded UMETA(DisplayName = "Dash Ended"),
	Forgiveness UMETA(DisplayName = "Forgiveness")
};

/** One tick of player input. Move.X is world X (the wall axis) and Move.Y is world Y. */
USTRUCT(BlueprintType)
struct MOMENTUMKITRUNTIME_API FMomentumFrameInput
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FVector2D Move = FVector2D::ZeroVector;

	/** True only on the tick the key went down. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bJumpPressed = false;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bJumpHeld = false;

	/** True only on the tick the key went down. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bDashPressed = false;

	FMomentumFrameInput() = default;

	FMomentumFrameInput(const FVector2D& InMove, bool bInJumpPressed, bool bInJumpHeld, bool bInDashPressed)
		: Move(InMove)
		, bJumpPressed(bInJumpPressed)
		, bJumpHeld(bInJumpHeld)
		, bDashPressed(bInDashPressed)
	{
		const float Magnitude = Move.Size();
		if (Magnitude > 1.0f)
		{
			Move /= Magnitude;
		}
	}

	static FMomentumFrameInput Neutral()
	{
		return FMomentumFrameInput(FVector2D::ZeroVector, false, false, false);
	}

	static FMomentumFrameInput Held(const FVector2D& InMove)
	{
		return FMomentumFrameInput(InMove, false, true, false);
	}
};

/** What collided during one move. */
USTRUCT(BlueprintType)
struct MOMENTUMKITRUNTIME_API FMomentumContact
{
	GENERATED_BODY()

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Contact")
	bool bBlockedPlanar = false;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Contact")
	bool bBlockedUp = false;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Contact")
	bool bBlockedDown = false;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Contact")
	int32 PlanarBlockSign = 0;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Contact")
	FVector2D PlanarDistanceTravelled = FVector2D::ZeroVector;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Contact")
	float VerticalDistanceTravelled = 0.0f;

	static FMomentumContact None()
	{
		return FMomentumContact();
	}
};

/** State of the simulation after a tick. Metres per second. */
USTRUCT(BlueprintType)
struct MOMENTUMKITRUNTIME_API FMomentumStateSnapshot
{
	GENERATED_BODY()

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	EMomentumState State = EMomentumState::Grounded;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	FVector Velocity = FVector::ZeroVector;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float VerticalVelocity = 0.0f;

	/** Planar speed plus absolute vertical speed. */
	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float Speed = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float RemainingCoyoteTime = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float RemainingJumpBufferTime = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float RemainingDashCooldown = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float RemainingWallStickTime = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float RemainingWallJumpLockout = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	int32 AirDashesRemaining = 0;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	int32 AirJumpsRemaining = 0;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	bool bIsAtJumpApex = false;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	bool bIsGrounded = false;

	/** Side the wall is on: +1 right, -1 left, 0 none. */
	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	int32 WallNormalX = 0;

	/** Set by the last jump, cleared by the next. */
	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	bool bLastJumpUsedCoyote = false;

	/** Set by the last jump, cleared by the next. */
	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	bool bLastJumpUsedBuffer = false;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float TimeInState = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	float Time = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	int32 TickCount = 0;

	/** Ticks skipped because the frame was longer than MaxSubSteps. */
	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	int32 DroppedTicks = 0;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	int32 DroppedEventCount = 0;

	/** Metres. */
	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Snapshot")
	FVector Position = FVector::ZeroVector;
};

/** One queued event. Which value fields are used depends on Type. */
struct MOMENTUMKITRUNTIME_API FMomentumEvent
{
	EMomentumEventType Type = EMomentumEventType::None;
	EMomentumState OldState = EMomentumState::Grounded;
	EMomentumState NewState = EMomentumState::Grounded;
	EMomentumForgivenessReason Reason = EMomentumForgivenessReason::Coyote;
	float ValueA = 0.0f;
	float ValueB = 0.0f;
	int32 IntA = 0;
};

/** Fixed ring of events. When full it drops the oldest and counts the drop. */
class MOMENTUMKITRUNTIME_API FMomentumEventQueue
{
public:
	static constexpr int32 Capacity = 16;

	int32 GetCount() const { return Count; }
	int32 GetDroppedCount() const { return DroppedCount; }
	int32 GetTotalDispatched() const { return TotalDispatched; }

	void Clear()
	{
		Head = 0;
		Count = 0;
	}

	void Enqueue(
		EMomentumEventType Type,
		EMomentumState OldState = EMomentumState::Grounded,
		EMomentumState NewState = EMomentumState::Grounded,
		EMomentumForgivenessReason Reason = EMomentumForgivenessReason::Coyote,
		float InValueA = 0.0f,
		float InValueB = 0.0f,
		int32 InIntA = 0)
	{
		int32 Index = (Head + Count) % Capacity;

		if (Count == Capacity)
		{
			Head = (Head + 1) % Capacity;
			Index = (Head + Capacity - 1) % Capacity;
			DroppedCount++;
		}
		else
		{
			Count++;
		}

		FMomentumEvent& Slot = Slots[Index];
		Slot.Type = Type;
		Slot.OldState = OldState;
		Slot.NewState = NewState;
		Slot.Reason = Reason;
		Slot.ValueA = InValueA;
		Slot.ValueB = InValueB;
		Slot.IntA = InIntA;
	}

	/** Index 0 is the oldest queued event. */
	const FMomentumEvent& operator[](int32 OrderedIndex) const
	{
		const int32 Clamped = FMath::Clamp(OrderedIndex, 0, Capacity - 1);
		return Slots[(Head + Clamped) % Capacity];
	}

	void MarkDispatched()
	{
		TotalDispatched += Count;
		Head = 0;
		Count = 0;
	}

private:
	FMomentumEvent Slots[Capacity];
	int32 Head = 0;
	int32 Count = 0;
	int32 DroppedCount = 0;
	int32 TotalDispatched = 0;
};

/** The parameters the simulation reads. UMomentumConfig is the asset that fills them in. */
USTRUCT(BlueprintType)
struct MOMENTUMKITRUNTIME_API FMomentumParams
{
	GENERATED_BODY()

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "0.1", ClampMax = "200.0", Units = "MetersPerSecond"))
	float MaxSpeed = MomentumDefaults::MaxSpeed;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float GroundAcceleration = MomentumDefaults::GroundAcceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float GroundDeceleration = MomentumDefaults::GroundDeceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float GroundTurnAcceleration = MomentumDefaults::GroundTurnAcceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float AirAcceleration = MomentumDefaults::AirAcceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "0.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float AirDeceleration = MomentumDefaults::AirDeceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float AirTurnAcceleration = MomentumDefaults::AirTurnAcceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0.05", ClampMax = "50.0", Units = "Meters"))
	float JumpHeight = MomentumDefaults::JumpHeight;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0.05", ClampMax = "2.0", Units = "Seconds"))
	float TimeToJumpApex = MomentumDefaults::TimeToJumpApex;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0.5", ClampMax = "4.0"))
	float FallGravityMultiplier = MomentumDefaults::FallGravityMultiplier;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "1.0", ClampMax = "6.0"))
	float JumpCutGravityMultiplier = MomentumDefaults::JumpCutGravityMultiplier;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "1.0", ClampMax = "200.0", Units = "MetersPerSecond"))
	float MaxFallSpeed = MomentumDefaults::MaxFallSpeed;

	/** Extra jumps before landing. 1 is a double jump. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0", ClampMax = "4"))
	int32 MaxAirJumps = MomentumDefaults::MaxAirJumps;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Apex", meta = (ClampMin = "0.0", ClampMax = "20.0", Units = "MetersPerSecond"))
	float ApexVelocityThreshold = MomentumDefaults::ApexVelocityThreshold;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Apex", meta = (ClampMin = "0.1", ClampMax = "1.0"))
	float ApexGravityMultiplier = MomentumDefaults::ApexGravityMultiplier;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Apex", meta = (ClampMin = "1.0", ClampMax = "1.5"))
	float ApexSpeedBonus = MomentumDefaults::ApexSpeedBonus;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float CoyoteTime = MomentumDefaults::CoyoteTime;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float JumpBufferTime = MomentumDefaults::JumpBufferTime;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "1.0", Units = "Meters"))
	float CornerCorrectionDistance = MomentumDefaults::CornerCorrectionDistance;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float WallStickTime = MomentumDefaults::WallStickTime;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "50.0", Units = "MetersPerSecond"))
	float LandEventThreshold = MomentumDefaults::LandEventThreshold;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall")
	bool bEnableWallMechanics = MomentumDefaults::bEnableWallMechanics;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall", meta = (ClampMin = "0.1", ClampMax = "100.0", Units = "MetersPerSecond"))
	float WallSlideMaxSpeed = MomentumDefaults::WallSlideMaxSpeed;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall", meta = (ClampMin = "0.1", ClampMax = "500.0", Units = "MetersPerSecondSquared"))
	float WallSlideAcceleration = MomentumDefaults::WallSlideAcceleration;

	/** (lateral, vertical) launch speed. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall")
	FVector2D WallJumpVelocity = FVector2D(MomentumDefaults::WallJumpVelocityX, MomentumDefaults::WallJumpVelocityY);

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float WallJumpControlLockTime = MomentumDefaults::WallJumpControlLockTime;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash")
	bool bEnableDash = MomentumDefaults::bEnableDash;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash")
	bool bAllowDiagonalDash = MomentumDefaults::bAllowDiagonalDash;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "1.0", ClampMax = "400.0", Units = "MetersPerSecond"))
	float DashSpeed = MomentumDefaults::DashSpeed;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0.02", ClampMax = "1.0", Units = "Seconds"))
	float DashDuration = MomentumDefaults::DashDuration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0.0", ClampMax = "2.0", Units = "Seconds"))
	float DashCooldown = MomentumDefaults::DashCooldown;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0", ClampMax = "4"))
	int32 MaxAirDashes = MomentumDefaults::MaxAirDashes;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0.0", ClampMax = "1.0"))
	float DashEndMomentumMultiplier = MomentumDefaults::DashEndMomentumMultiplier;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0041666", ClampMax = "0.0666666", Units = "Seconds"))
	float TimeStep = MomentumDefaults::TimeStep;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "1", ClampMax = "8"))
	int32 MaxSubSteps = MomentumDefaults::MaxSubSteps;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "1.0", ClampMax = "1000.0"))
	float UnitsPerMeter = MomentumDefaults::UnitsPerMeter;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0", ClampMax = "0.1", Units = "Meters"))
	float SkinWidth = MomentumDefaults::SkinWidth;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0", ClampMax = "1.0", Units = "Meters"))
	float MaxDepenetrationDepth = MomentumDefaults::MaxDepenetrationDepth;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0", ClampMax = "0.2"))
	float InputDeadzone = MomentumDefaults::InputDeadzone;

	FMomentumParams() = default;

	/** Gravity divides by TimeToJumpApex squared, so it must not reach zero. */
	void ClampFields()
	{
		TimeToJumpApex = FMath::Max(0.05f, TimeToJumpApex);
		JumpHeight = FMath::Max(0.05f, JumpHeight);
		TimeStep = FMath::Max(1.0f / 240.0f, TimeStep);
		MaxSubSteps = FMath::Max(1, MaxSubSteps);
		MaxSpeed = FMath::Max(0.1f, MaxSpeed);
		MaxFallSpeed = FMath::Max(1.0f, MaxFallSpeed);
		DashSpeed = FMath::Max(1.0f, DashSpeed);
		DashDuration = FMath::Max(0.02f, DashDuration);
		MaxAirDashes = FMath::Clamp(MaxAirDashes, 0, 4);
		MaxAirJumps = FMath::Clamp(MaxAirJumps, 0, 4);
		ApexVelocityThreshold = FMath::Max(0.0f, ApexVelocityThreshold);
		UnitsPerMeter = FMath::Max(1.0f, UnitsPerMeter);
	}

	// Derived values

	float GetBaseGravityMagnitude() const { return (2.0f * JumpHeight) / (TimeToJumpApex * TimeToJumpApex); }

	float GetInitialJumpVelocity() const { return GetBaseGravityMagnitude() * TimeToJumpApex; }

	float GetRiseGravity() const { return GetBaseGravityMagnitude(); }
	float GetFallGravity() const { return GetBaseGravityMagnitude() * FallGravityMultiplier; }
	float GetCutGravity() const { return GetBaseGravityMagnitude() * JumpCutGravityMultiplier; }
	float GetApexGravity() const { return GetBaseGravityMagnitude() * ApexGravityMultiplier; }

	float GetDashEndVelocity() const { return DashSpeed * DashEndMomentumMultiplier; }

	float GetTimeToFallFromApex() const { return TimeToJumpApex / FMath::Sqrt(FallGravityMultiplier); }

	/** Height of the continuous arc. The simulated apex is slightly lower (spec 5.3). */
	float GetJumpApexHeight() const { return JumpHeight; }

	/** The epsilon keeps a whole number of ticks from flooring one short. */
	int32 GetCoyoteTimeInTicks() const { return FMath::FloorToInt(CoyoteTime / TimeStep + 1e-4f); }

	int32 GetJumpBufferTimeInTicks() const { return FMath::FloorToInt(JumpBufferTime / TimeStep + 1e-4f); }

	void ResetToDefaults()
	{
		*this = FMomentumParams();
	}
};

/**
 * The collision side of the simulation. Implement this to run the state machine on another collision backend.
 * Metres, Z up.
 */
class MOMENTUMKITRUNTIME_API IMomentumSurface
{
public:
	virtual ~IMomentumSurface() = default;

	/** Result of the last probe, refreshed after every move. */
	virtual bool GetIsGrounded() const = 0;

	/** Side the wall is on: +1 right, -1 left, 0 none. */
	virtual int32 GetWallNormalX() const = 0;

	/** Unit direction on the ground plane from the body into the wall. Zero when there is none. */
	virtual FVector2D GetWallDirection() const { return FVector2D(GetWallNormalX(), 0.0); }

	virtual FVector GetPositionMetres() const = 0;

	virtual void SetPositionMetres(const FVector& NewPositionMetres) = 0;

	/** Sweeps the body. */
	virtual FMomentumContact Move(const FVector2D& PlanarDeltaMetres, float VerticalDeltaMetres) = 0;

	/** Lifts the body over a ledge corner that blocked it. Returns true if it moved. */
	virtual bool TryCornerNudge(float MaxUpDistanceMetres) = 0;

	virtual bool IsOnMovingPlatform() const { return false; }
};
