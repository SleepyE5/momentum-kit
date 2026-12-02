// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "Engine/DataAsset.h"
#include "MomentumTypes.h"
#include "MomentumConfig.generated.h"

/** Every tunable of the platformer simulation. Defaults come from docs/movement-math-spec.md section 3. */
UCLASS(BlueprintType, hidecategories = (Object))
class MOMENTUMKITRUNTIME_API UMomentumConfig : public UDataAsset
{
	GENERATED_BODY()

public:

	/** Horizontal speed cap, metres/s. Ignored during Dash and widened by ApexSpeedBonus near the apex. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "0.1", ClampMax = "200.0", Units = "MetersPerSecond"))
	float MaxSpeed = MomentumDefaults::MaxSpeed;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float GroundAcceleration = MomentumDefaults::GroundAcceleration;

	/** Braking rate with no input while grounded. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float GroundDeceleration = MomentumDefaults::GroundDeceleration;

	/** Used when input opposes velocity. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float GroundTurnAcceleration = MomentumDefaults::GroundTurnAcceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float AirAcceleration = MomentumDefaults::AirAcceleration;

	/** Kept low so a jump keeps the arc it committed to at take-off. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "0.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float AirDeceleration = MomentumDefaults::AirDeceleration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Run", meta = (ClampMin = "1.0", ClampMax = "2000.0", Units = "MetersPerSecondSquared"))
	float AirTurnAcceleration = MomentumDefaults::AirTurnAcceleration;

	/** Jump height in metres. Gravity is derived from this and TimeToJumpApex. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0.05", ClampMax = "50.0", Units = "Meters"))
	float JumpHeight = MomentumDefaults::JumpHeight;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0.05", ClampMax = "2.0", Units = "Seconds"))
	float TimeToJumpApex = MomentumDefaults::TimeToJumpApex;

	/** Above 1 the fall is faster than the rise. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0.5", ClampMax = "4.0"))
	float FallGravityMultiplier = MomentumDefaults::FallGravityMultiplier;

	/** Gravity multiplier after an early release. Higher means shorter hops. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "1.0", ClampMax = "6.0"))
	float JumpCutGravityMultiplier = MomentumDefaults::JumpCutGravityMultiplier;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "1.0", ClampMax = "200.0", Units = "MetersPerSecond"))
	float MaxFallSpeed = MomentumDefaults::MaxFallSpeed;

	/** Extra jumps before landing. 1 is a double jump. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Jump", meta = (ClampMin = "0", ClampMax = "4"))
	int32 MaxAirJumps = MomentumDefaults::MaxAirJumps;

	/** Vertical speed below which the hang gravity applies. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Apex", meta = (ClampMin = "0.0", ClampMax = "20.0", Units = "MetersPerSecond"))
	float ApexVelocityThreshold = MomentumDefaults::ApexVelocityThreshold;

	/** Gravity multiplier near the apex. Adds hang time more than height. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Apex", meta = (ClampMin = "0.1", ClampMax = "1.0"))
	float ApexGravityMultiplier = MomentumDefaults::ApexGravityMultiplier;

	/** MaxSpeed multiplier near the apex. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Apex", meta = (ClampMin = "1.0", ClampMax = "1.5"))
	float ApexSpeedBonus = MomentumDefaults::ApexSpeedBonus;

	/** Seconds after leaving the ground that a jump still counts as grounded. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float CoyoteTime = MomentumDefaults::CoyoteTime;

	/** Seconds before landing that a jump press is stored and fired on contact. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float JumpBufferTime = MomentumDefaults::JumpBufferTime;

	/** Most the body may be lifted over a ledge corner. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "1.0", Units = "Meters"))
	float CornerCorrectionDistance = MomentumDefaults::CornerCorrectionDistance;

	/** Seconds the slide continues after losing the wall. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float WallStickTime = MomentumDefaults::WallStickTime;

	/** Minimum downward speed for OnLanded to fire, so stepping off a kerb is not an impact. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Forgiveness", meta = (ClampMin = "0.0", ClampMax = "50.0", Units = "MetersPerSecond"))
	float LandEventThreshold = MomentumDefaults::LandEventThreshold;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall")
	bool bEnableWallMechanics = MomentumDefaults::bEnableWallMechanics;

	/** Downward speed cap while sliding. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall", meta = (ClampMin = "0.1", ClampMax = "100.0", Units = "MetersPerSecond"))
	float WallSlideMaxSpeed = MomentumDefaults::WallSlideMaxSpeed;

	/** Rate of speeding up to the cap when touching a wall below it. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall", meta = (ClampMin = "0.1", ClampMax = "500.0", Units = "MetersPerSecondSquared"))
	float WallSlideAcceleration = MomentumDefaults::WallSlideAcceleration;

	/** (lateral, vertical) launch speed. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall")
	FVector2D WallJumpVelocity = FVector2D(MomentumDefaults::WallJumpVelocityX, MomentumDefaults::WallJumpVelocityY);

	/** Seconds without air control after a wall jump. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Wall", meta = (ClampMin = "0.0", ClampMax = "0.5", Units = "Seconds"))
	float WallJumpControlLockTime = MomentumDefaults::WallJumpControlLockTime;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash")
	bool bEnableDash = MomentumDefaults::bEnableDash;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash")
	bool bAllowDiagonalDash = MomentumDefaults::bAllowDiagonalDash;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "1.0", ClampMax = "400.0", Units = "MetersPerSecond"))
	float DashSpeed = MomentumDefaults::DashSpeed;

	/** Rounded up to whole ticks. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0.02", ClampMax = "1.0", Units = "Seconds"))
	float DashDuration = MomentumDefaults::DashDuration;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0.0", ClampMax = "2.0", Units = "Seconds"))
	float DashCooldown = MomentumDefaults::DashCooldown;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0", ClampMax = "4"))
	int32 MaxAirDashes = MomentumDefaults::MaxAirDashes;

	/** Fraction of dash speed kept when the dash ends. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Dash", meta = (ClampMin = "0.0", ClampMax = "1.0"))
	float DashEndMomentumMultiplier = MomentumDefaults::DashEndMomentumMultiplier;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0041666", ClampMax = "0.0666666", Units = "Seconds"))
	float TimeStep = MomentumDefaults::TimeStep;

	/** Ticks per frame. Time beyond this is dropped. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "1", ClampMax = "8"))
	int32 MaxSubSteps = MomentumDefaults::MaxSubSteps;

	/** Unreal units are centimetres, so 100. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "1.0", ClampMax = "1000.0"))
	float UnitsPerMeter = MomentumDefaults::UnitsPerMeter;

	/** Collision skin width in metres. Adapter-only. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0", ClampMax = "0.1", Units = "Meters"))
	float SkinWidth = MomentumDefaults::SkinWidth;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0", ClampMax = "1.0", Units = "Meters"))
	float MaxDepenetrationDepth = MomentumDefaults::MaxDepenetrationDepth;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Simulation", meta = (ClampMin = "0.0", ClampMax = "0.2"))
	float InputDeadzone = MomentumDefaults::InputDeadzone;

	// Derived values

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetBaseGravityMagnitude() const { return (2.0f * JumpHeight) / (TimeToJumpApex * TimeToJumpApex); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetInitialJumpVelocity() const { return GetBaseGravityMagnitude() * TimeToJumpApex; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetRiseGravity() const { return GetBaseGravityMagnitude(); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetFallGravity() const { return GetBaseGravityMagnitude() * FallGravityMultiplier; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetCutGravity() const { return GetBaseGravityMagnitude() * JumpCutGravityMultiplier; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetApexGravity() const { return GetBaseGravityMagnitude() * ApexGravityMultiplier; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetDashEndVelocity() const { return DashSpeed * DashEndMomentumMultiplier; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetTimeToFallFromApex() const { return TimeToJumpApex / FMath::Sqrt(FallGravityMultiplier); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	float GetJumpApexHeight() const { return JumpHeight; }

	void ReadParams(FMomentumParams& OutParams) const;

	void WriteParams(const FMomentumParams& InParams);

	UFUNCTION(BlueprintPure, Category = "Momentum Kit|Config")
	FMomentumParams GetParams() const;

	UFUNCTION(BlueprintCallable, Category = "Momentum Kit|Config")
	void ResetToDefaults();

#if WITH_EDITOR
	virtual void PostEditChangeProperty(FPropertyChangedEvent& PropertyChangedEvent) override;
#endif

private:
	void ClampFields();
};
