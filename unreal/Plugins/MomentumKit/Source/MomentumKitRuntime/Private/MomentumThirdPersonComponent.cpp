// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumThirdPersonComponent.h"

#include "GameFramework/PlayerController.h"
#include "MomentumLocomotionMath.h"

UMomentumThirdPersonComponent::UMomentumThirdPersonComponent()
{
	Acceleration = 12.0f;
	Deceleration = 14.0f;
	TurnAcceleration = 20.0f;
}

void UMomentumThirdPersonComponent::BeginPlay()
{
	Super::BeginPlay();
	BodyYaw = OrbitYaw = GetOwner()->GetActorRotation().Yaw;
}

void UMomentumThirdPersonComponent::Simulate(float DeltaTime, const FMomentumLocomotionInput& Input)
{
	Orbit(Input.Look);

	const float Speed = Input.bRunHeld ? RunSpeed : WalkSpeed;
	const FVector2D Desired = MomentumLocomotionMath::BasisMove(bCameraRelative ? OrbitYaw : 0.0f, Input.Move) * Speed;
	Drive(Desired, DeltaTime);
	Face(Desired, DeltaTime);

	CoyoteTimer = IsOnGround() ? CoyoteTime : FMath::Max(0.0f, CoyoteTimer - DeltaTime);
	ApplyGravity(DeltaTime);

	if (Input.bJumpPressed && CoyoteTimer > 0.0f)
	{
		CoyoteTimer = 0.0f;
		Jump(JumpHeight);
	}

	MoveBody(DeltaTime);
}

void UMomentumThirdPersonComponent::Orbit(const FVector2D& Delta)
{
	OrbitYaw = FRotator::NormalizeAxis(OrbitYaw + Delta.X * OrbitDegreesPerPixel);
	OrbitPitch = FMath::Clamp(OrbitPitch + Delta.Y * OrbitDegreesPerPixel, PitchLimit.X, PitchLimit.Y);

	if (APlayerController* Controller = GetPlayerController())
	{
		Controller->SetControlRotation(FRotator(OrbitPitch, OrbitYaw, 0.0));
	}
}

void UMomentumThirdPersonComponent::Face(const FVector2D& Desired, float DeltaTime)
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
