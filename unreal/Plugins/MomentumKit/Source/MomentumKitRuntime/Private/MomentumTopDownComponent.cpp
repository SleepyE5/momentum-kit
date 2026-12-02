// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumTopDownComponent.h"

#include "GameFramework/Actor.h"
#include "MomentumLocomotionMath.h"

UMomentumTopDownComponent::UMomentumTopDownComponent()
{
	Acceleration = 18.0f;
	Deceleration = 20.0f;
	TurnAcceleration = 30.0f;
}

void UMomentumTopDownComponent::BeginPlay()
{
	Super::BeginPlay();
	BodyYaw = GetOwner()->GetActorRotation().Yaw;
}

void UMomentumTopDownComponent::Simulate(float DeltaTime, const FMomentumLocomotionInput& Input)
{
	const float Speed = MoveSpeed * (Input.bRunHeld ? SprintMultiplier : 1.0f);
	const FVector2D Desired = Snap(MomentumLocomotionMath::BasisMove(ViewYaw, Input.Move)) * Speed;
	Drive(Desired, DeltaTime);
	Face(Desired, DeltaTime);

	if (bUseGravity)
	{
		ApplyGravity(DeltaTime);
	}

	MoveBody(DeltaTime);
}

// Keeps the magnitude, so a half-tilted stick still walks.
FVector2D UMomentumTopDownComponent::Snap(const FVector2D& Direction) const
{
	if (!bSnapToEightDirections || Direction.IsNearlyZero())
	{
		return Direction;
	}

	const double Step = FMath::DegreesToRadians(bSnapToFourDirections ? 90.0 : 45.0);
	const double Angle = FMath::RoundToDouble(FMath::Atan2(Direction.Y, Direction.X) / Step) * Step;
	return FVector2D(FMath::Cos(Angle), FMath::Sin(Angle)) * Direction.Size();
}

void UMomentumTopDownComponent::Face(const FVector2D& Desired, float DeltaTime)
{
	FVector2D Direction = Desired;
	if (AimTarget)
	{
		Direction = FVector2D(AimTarget->GetActorLocation() - GetOwner()->GetActorLocation());
	}

	if (!bFaceMovement || Direction.IsNearlyZero())
	{
		return;
	}

	const float Target = FMath::RadiansToDegrees(FMath::Atan2(Direction.Y, Direction.X));
	BodyYaw = MomentumLocomotionMath::TurnToward(BodyYaw, Target, TurnDegreesPerSecond, DeltaTime);
	SetYaw(BodyYaw);
}
