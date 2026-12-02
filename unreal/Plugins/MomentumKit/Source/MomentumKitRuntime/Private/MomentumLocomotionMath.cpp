// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumLocomotionMath.h"

FVector2D MomentumLocomotionMath::Drive(const FVector2D& Current, const FVector2D& Desired, float Acceleration,
	float Deceleration, float TurnAcceleration, float DeltaTime)
{
	const FVector2D Delta = Desired - Current;
	const double Distance = Delta.Size();
	if (Distance < 1e-6)
	{
		return Current;
	}

	float Rate = Desired.SizeSquared() < Current.SizeSquared() ? Deceleration : Acceleration;
	if (FVector2D::DotProduct(Current, Desired) < 0.0)
	{
		Rate = TurnAcceleration;
	}

	return Current + Delta / Distance * FMath::Min(Distance, static_cast<double>(Rate * DeltaTime));
}

float MomentumLocomotionMath::ApplyGravity(float VerticalVelocity, float Gravity, float DeltaTime, float MaxFallSpeed)
{
	return FMath::Max(VerticalVelocity - Gravity * DeltaTime, -FMath::Abs(MaxFallSpeed));
}

FVector2D MomentumLocomotionMath::BasisMove(float ViewYawDegrees, const FVector2D& Stick)
{
	const FRotationMatrix View(FRotator(0.0, ViewYawDegrees, 0.0));
	const FVector World = View.GetUnitAxis(EAxis::X) * Stick.Y + View.GetUnitAxis(EAxis::Y) * Stick.X;
	return FVector2D(World.X, World.Y).GetClampedToMaxSize(1.0);
}

float MomentumLocomotionMath::TurnToward(float CurrentDegrees, float TargetDegrees, float DegreesPerSecond, float DeltaTime)
{
	const float Difference = FMath::FindDeltaAngleDegrees(CurrentDegrees, TargetDegrees);
	const float Step = DegreesPerSecond * DeltaTime;
	return FRotator::NormalizeAxis(CurrentDegrees + FMath::Clamp(Difference, -Step, Step));
}

FVector2D MomentumLocomotionMath::WithDeadzone(const FVector2D& Raw, float Deadzone)
{
	const double Size = Raw.Size();
	if (Size <= Deadzone)
	{
		return FVector2D::ZeroVector;
	}

	return Raw / Size * FMath::Clamp((Size - Deadzone) / FMath::Max(1e-6, 1.0 - Deadzone), 0.0, 1.0);
}
