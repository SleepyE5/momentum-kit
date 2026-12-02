// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"

/** Movement maths shared by the first-person, third-person and top-down components. */
namespace MomentumLocomotionMath
{
	/** Accelerates toward a desired velocity, with separate rates for speeding up, slowing down and turning around. */
	MOMENTUMKITRUNTIME_API FVector2D Drive(const FVector2D& Current, const FVector2D& Desired, float Acceleration,
		float Deceleration, float TurnAcceleration, float DeltaTime);

	/** One gravity step, capped at MaxFallSpeed. */
	MOMENTUMKITRUNTIME_API float ApplyGravity(float VerticalVelocity, float Gravity, float DeltaTime, float MaxFallSpeed);

	/** Maps a stick (X right, Y forward) onto the ground plane of a view yaw. Returns world X and Y. */
	MOMENTUMKITRUNTIME_API FVector2D BasisMove(float ViewYawDegrees, const FVector2D& Stick);

	/** Turns toward an angle the short way round. A rate of zero freezes the angle. */
	MOMENTUMKITRUNTIME_API float TurnToward(float CurrentDegrees, float TargetDegrees, float DegreesPerSecond, float DeltaTime);

	/** Radial deadzone, rescaled so full tilt still reads as 1. */
	MOMENTUMKITRUNTIME_API FVector2D WithDeadzone(const FVector2D& Raw, float Deadzone);
}
