// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumLocomotionComponent.h"

#include "Components/CapsuleComponent.h"
#include "GameFramework/Character.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/PlayerController.h"
#include "MomentumKitRuntimeModule.h"
#include "MomentumLocomotionMath.h"
#include "MomentumPlayerInput.h"

namespace
{
	constexpr float GroundPress = -0.5f;
	constexpr float LandEventSpeed = 1.0f;
}

UMomentumLocomotionComponent::UMomentumLocomotionComponent()
{
	PrimaryComponentTick.bCanEverTick = true;
}

void UMomentumLocomotionComponent::BeginPlay()
{
	Super::BeginPlay();

	ACharacter* Character = Cast<ACharacter>(GetOwner());
	if (Character == nullptr)
	{
		UE_LOG(LogMomentumKit, Warning, TEXT("%s: %s needs an ACharacter. Disabled."), *GetNameSafe(GetOwner()), *GetClass()->GetName());
		SetComponentTickEnabled(false);
		return;
	}

	Surface.Bind(Character->GetCapsuleComponent(), &Params);

	// CharacterMovementComponent would apply a second gravity to the same capsule, so turn it off.
	if (UCharacterMovementComponent* Movement = Character->GetCharacterMovement())
	{
		Movement->SetMovementMode(MOVE_None);
		Movement->SetComponentTickEnabled(false);
	}

	Character->bUseControllerRotationYaw = false;
}

void UMomentumLocomotionComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	Surface.Unbind();
	Super::EndPlay(EndPlayReason);
}

void UMomentumLocomotionComponent::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
	Super::TickComponent(DeltaTime, TickType, ThisTickFunction);

	if (Surface.IsBound() && DeltaTime > 0.0f)
	{
		Surface.CarryWithGround();
		Simulate(DeltaTime, SampleInput(DeltaTime));
	}
}

FMomentumLocomotionInput UMomentumLocomotionComponent::SampleInput(float DeltaTime)
{
	FMomentumLocomotionInput Input;

	if (bUseExternalInput)
	{
		Input = ExternalInput;
		ExternalInput.bJumpPressed = false;
		ExternalInput.Look = FVector2D::ZeroVector;
	}
	else if (const APlayerController* Controller = GetPlayerController())
	{
		const auto IsDown = [Controller](const FKey& Key, const FKey& Button)
		{
			return Controller->IsInputKeyDown(Key) || Controller->IsInputKeyDown(Button);
		};

		const bool bJumpDown = IsDown(JumpKey, JumpButton);
		Input.Move = MomentumPlayerInput::Move(*Controller);
		Input.Look = MomentumPlayerInput::Look(*Controller, DeltaTime);
		Input.bJumpPressed = bJumpDown && !bPreviousJumpDown;
		Input.bRunHeld = IsDown(RunKey, RunButton);
		Input.bCrouchHeld = IsDown(CrouchKey, CrouchButton);
		bPreviousJumpDown = bJumpDown;
	}

	Input.Move = MomentumLocomotionMath::WithDeadzone(Input.Move, InputDeadzone);
	return Input;
}

void UMomentumLocomotionComponent::Drive(const FVector2D& Desired, float DeltaTime)
{
	PlanarVelocity = MomentumLocomotionMath::Drive(PlanarVelocity, Desired, Acceleration, Deceleration, TurnAcceleration, DeltaTime);
}

void UMomentumLocomotionComponent::ApplyGravity(float DeltaTime)
{
	VerticalVelocity = MomentumLocomotionMath::ApplyGravity(VerticalVelocity, Gravity, DeltaTime, MaxFallSpeed);

	// Keep a small downward push instead of saving up fall speed.
	if (Surface.GetIsGrounded() && VerticalVelocity < 0.0f)
	{
		VerticalVelocity = GroundPress;
	}
}

void UMomentumLocomotionComponent::Jump(float Height)
{
	VerticalVelocity = FMath::Sqrt(2.0f * Gravity * Height);
	OnJumped.Broadcast();
}

void UMomentumLocomotionComponent::MoveBody(float DeltaTime)
{
	const bool bWasGrounded = Surface.GetIsGrounded();
	const bool bStanding = bWasGrounded && VerticalVelocity <= 0.0f;
	const float FallSpeed = -VerticalVelocity;

	// A level move on the ground is what lets the surface follow slopes and steps.
	const FMomentumContact Contact = Surface.Move(PlanarVelocity * DeltaTime, bStanding ? 0.0f : VerticalVelocity * DeltaTime);

	if (Contact.bBlockedUp && VerticalVelocity > 0.0f)
	{
		VerticalVelocity = 0.0f;
	}

	if (Surface.GetIsGrounded() && !bWasGrounded && FallSpeed > LandEventSpeed)
	{
		OnLanded.Broadcast(FallSpeed);
	}
}

void UMomentumLocomotionComponent::RespawnAt(const FVector& Location)
{
	Surface.SetPositionMetres(Location / Params.UnitsPerMeter);
	PlanarVelocity = FVector2D::ZeroVector;
	VerticalVelocity = 0.0f;
}

void UMomentumLocomotionComponent::SetYaw(float YawDegrees) const
{
	GetOwner()->SetActorRotation(FRotator(0.0, YawDegrees, 0.0));
}

APlayerController* UMomentumLocomotionComponent::GetPlayerController() const
{
	const APawn* Pawn = Cast<APawn>(GetOwner());
	return Pawn ? Cast<APlayerController>(Pawn->GetController()) : nullptr;
}
