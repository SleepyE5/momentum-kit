// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumConfig.h"

// Keep ReadParams and WriteParams in step with FMomentumParams. The automation tests check every field.

void UMomentumConfig::ReadParams(FMomentumParams& OutParams) const
{
	OutParams.MaxSpeed = MaxSpeed;
	OutParams.GroundAcceleration = GroundAcceleration;
	OutParams.GroundDeceleration = GroundDeceleration;
	OutParams.GroundTurnAcceleration = GroundTurnAcceleration;
	OutParams.AirAcceleration = AirAcceleration;
	OutParams.AirDeceleration = AirDeceleration;
	OutParams.AirTurnAcceleration = AirTurnAcceleration;

	OutParams.JumpHeight = JumpHeight;
	OutParams.TimeToJumpApex = TimeToJumpApex;
	OutParams.FallGravityMultiplier = FallGravityMultiplier;
	OutParams.JumpCutGravityMultiplier = JumpCutGravityMultiplier;
	OutParams.MaxFallSpeed = MaxFallSpeed;
	OutParams.MaxAirJumps = MaxAirJumps;

	OutParams.ApexVelocityThreshold = ApexVelocityThreshold;
	OutParams.ApexGravityMultiplier = ApexGravityMultiplier;
	OutParams.ApexSpeedBonus = ApexSpeedBonus;

	OutParams.CoyoteTime = CoyoteTime;
	OutParams.JumpBufferTime = JumpBufferTime;
	OutParams.CornerCorrectionDistance = CornerCorrectionDistance;
	OutParams.WallStickTime = WallStickTime;
	OutParams.LandEventThreshold = LandEventThreshold;

	OutParams.bEnableWallMechanics = bEnableWallMechanics;
	OutParams.WallSlideMaxSpeed = WallSlideMaxSpeed;
	OutParams.WallSlideAcceleration = WallSlideAcceleration;
	OutParams.WallJumpVelocity = WallJumpVelocity;
	OutParams.WallJumpControlLockTime = WallJumpControlLockTime;

	OutParams.bEnableDash = bEnableDash;
	OutParams.bAllowDiagonalDash = bAllowDiagonalDash;
	OutParams.DashSpeed = DashSpeed;
	OutParams.DashDuration = DashDuration;
	OutParams.DashCooldown = DashCooldown;
	OutParams.MaxAirDashes = MaxAirDashes;
	OutParams.DashEndMomentumMultiplier = DashEndMomentumMultiplier;

	OutParams.TimeStep = TimeStep;
	OutParams.MaxSubSteps = MaxSubSteps;
	OutParams.UnitsPerMeter = UnitsPerMeter;
	OutParams.SkinWidth = SkinWidth;
	OutParams.MaxDepenetrationDepth = MaxDepenetrationDepth;
	OutParams.InputDeadzone = InputDeadzone;

	OutParams.ClampFields();
}

void UMomentumConfig::WriteParams(const FMomentumParams& InParams)
{
	MaxSpeed = InParams.MaxSpeed;
	GroundAcceleration = InParams.GroundAcceleration;
	GroundDeceleration = InParams.GroundDeceleration;
	GroundTurnAcceleration = InParams.GroundTurnAcceleration;
	AirAcceleration = InParams.AirAcceleration;
	AirDeceleration = InParams.AirDeceleration;
	AirTurnAcceleration = InParams.AirTurnAcceleration;

	JumpHeight = InParams.JumpHeight;
	TimeToJumpApex = InParams.TimeToJumpApex;
	FallGravityMultiplier = InParams.FallGravityMultiplier;
	JumpCutGravityMultiplier = InParams.JumpCutGravityMultiplier;
	MaxFallSpeed = InParams.MaxFallSpeed;
	MaxAirJumps = InParams.MaxAirJumps;

	ApexVelocityThreshold = InParams.ApexVelocityThreshold;
	ApexGravityMultiplier = InParams.ApexGravityMultiplier;
	ApexSpeedBonus = InParams.ApexSpeedBonus;

	CoyoteTime = InParams.CoyoteTime;
	JumpBufferTime = InParams.JumpBufferTime;
	CornerCorrectionDistance = InParams.CornerCorrectionDistance;
	WallStickTime = InParams.WallStickTime;
	LandEventThreshold = InParams.LandEventThreshold;

	bEnableWallMechanics = InParams.bEnableWallMechanics;
	WallSlideMaxSpeed = InParams.WallSlideMaxSpeed;
	WallSlideAcceleration = InParams.WallSlideAcceleration;
	WallJumpVelocity = InParams.WallJumpVelocity;
	WallJumpControlLockTime = InParams.WallJumpControlLockTime;

	bEnableDash = InParams.bEnableDash;
	bAllowDiagonalDash = InParams.bAllowDiagonalDash;
	DashSpeed = InParams.DashSpeed;
	DashDuration = InParams.DashDuration;
	DashCooldown = InParams.DashCooldown;
	MaxAirDashes = InParams.MaxAirDashes;
	DashEndMomentumMultiplier = InParams.DashEndMomentumMultiplier;

	TimeStep = InParams.TimeStep;
	MaxSubSteps = InParams.MaxSubSteps;
	UnitsPerMeter = InParams.UnitsPerMeter;
	SkinWidth = InParams.SkinWidth;
	MaxDepenetrationDepth = InParams.MaxDepenetrationDepth;
	InputDeadzone = InParams.InputDeadzone;
}

FMomentumParams UMomentumConfig::GetParams() const
{
	FMomentumParams Params;
	ReadParams(Params);
	return Params;
}

void UMomentumConfig::ResetToDefaults()
{
	WriteParams(FMomentumParams());
	ClampFields();
}

void UMomentumConfig::ClampFields()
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

#if WITH_EDITOR
void UMomentumConfig::PostEditChangeProperty(FPropertyChangedEvent& PropertyChangedEvent)
{
	Super::PostEditChangeProperty(PropertyChangedEvent);
	ClampFields();
}
#endif
