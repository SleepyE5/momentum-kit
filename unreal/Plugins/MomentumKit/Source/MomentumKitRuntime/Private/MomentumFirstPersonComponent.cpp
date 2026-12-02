// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumFirstPersonComponent.h"

#include "Camera/CameraComponent.h"
#include "GameFramework/PlayerController.h"
#include "MomentumLocomotionMath.h"

namespace
{
	constexpr float CmPerMetre = 100.0f;
}

void UMomentumFirstPersonComponent::BeginPlay()
{
	Super::BeginPlay();

	YawDegrees = GetOwner()->GetActorRotation().Yaw;
	Camera = GetOwner()->FindComponentByClass<UCameraComponent>();
	if (Camera)
	{
		CameraStandZ = Camera->GetRelativeLocation().Z;
	}
}

void UMomentumFirstPersonComponent::Simulate(float DeltaTime, const FMomentumLocomotionInput& Input)
{
	Look(Input.Look);
	Crouch(Input.bCrouchHeld, DeltaTime);

	const float Speed = bCrouching ? CrouchSpeed : (Input.bRunHeld ? RunSpeed : WalkSpeed);
	Drive(MomentumLocomotionMath::BasisMove(YawDegrees, Input.Move) * Speed, DeltaTime);
	ApplyGravity(DeltaTime);

	if (Input.bJumpPressed && IsOnGround())
	{
		Jump(JumpHeight);
	}

	MoveBody(DeltaTime);
}

void UMomentumFirstPersonComponent::Look(const FVector2D& Delta)
{
	YawDegrees = FRotator::NormalizeAxis(YawDegrees + Delta.X * DegreesPerPixel);
	PitchDegrees = FMath::Clamp(PitchDegrees + Delta.Y * DegreesPerPixel, PitchLimit.X, PitchLimit.Y);

	SetYaw(YawDegrees);
	if (APlayerController* Controller = GetPlayerController())
	{
		Controller->SetControlRotation(GetViewRotation());
	}
}

void UMomentumFirstPersonComponent::Crouch(bool bWanted, float DeltaTime)
{
	const float Current = Surface.GetCapsuleHalfHeightCm();
	const float Target = (bWanted ? CrouchHeight : StandHeight) * 0.5f * CmPerMetre;
	const float Next = FMath::FInterpConstantTo(Current, Target, DeltaTime, HeightChangeSpeed * 0.5f * CmPerMetre);

	bCrouching = bWanted;
	if (Next != Current && !Surface.SetHalfHeightCm(Next))
	{
		bCrouching = true;
	}

	// The capsule's centre has already dropped by half of the change.
	if (Camera)
	{
		FVector Location = Camera->GetRelativeLocation();
		Location.Z = CameraStandZ - FMath::Max(0.0f, StandHeight * 0.5f * CmPerMetre - Surface.GetCapsuleHalfHeightCm());
		Camera->SetRelativeLocation(Location);
	}
}
