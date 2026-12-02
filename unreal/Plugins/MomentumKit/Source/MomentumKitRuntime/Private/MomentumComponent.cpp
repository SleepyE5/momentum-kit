// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumComponent.h"

#include "Components/CapsuleComponent.h"
#include "DrawDebugHelpers.h"
#include "Engine/World.h"
#include "GameFramework/Character.h"
#include "GameFramework/CharacterMovementComponent.h"
#include "GameFramework/PlayerController.h"
#include "MomentumKitRuntimeModule.h"
#include "MomentumPlayerInput.h"

UMomentumComponent::UMomentumComponent()
{
	PrimaryComponentTick.bCanEverTick = true;
	PrimaryComponentTick.bStartWithTickEnabled = true;

	bTickInEditor = false;
}

void UMomentumComponent::BeginPlay()
{
	Super::BeginPlay();

	ACharacter* Character = Cast<ACharacter>(GetOwner());
	UCapsuleComponent* Capsule = Character ? Character->GetCapsuleComponent() : nullptr;

	if (Capsule == nullptr)
	{
		UE_LOG(LogMomentumKit, Warning, TEXT("%s: UMomentumComponent needs an ACharacter (or a capsule owner). Disabled."), *GetNameSafe(GetOwner()));
		SetComponentTickEnabled(false);
		return;
	}

	// Work on a copy so playing never changes the asset.
	OwnedConfig = Config ? DuplicateObject<UMomentumConfig>(Config, this) : NewObject<UMomentumConfig>(this);
	OwnedConfig->ReadParams(Params);

	Surface.Bind(Capsule, &Params);
	Machine.Initialise(Params, &Surface);

	// CharacterMovementComponent would apply a second gravity to the same capsule, so turn it off.
	if (Character)
	{
		if (UCharacterMovementComponent* Movement = Character->GetCharacterMovement())
		{
			Movement->SetMovementMode(EMovementMode::MOVE_None);
			Movement->SetComponentTickEnabled(false);
		}
	}

	Machine.ClearEvents();
	SetComponentTickEnabled(true);
}

void UMomentumComponent::EndPlay(const EEndPlayReason::Type EndPlayReason)
{
	Surface.Unbind();
	Machine.SetSurface(nullptr);
	Super::EndPlay(EndPlayReason);
}

void UMomentumComponent::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
	Super::TickComponent(DeltaTime, TickType, ThisTickFunction);

	if (!Machine.IsInitialised())
	{
		return;
	}

	Surface.CarryWithGround();
	const FMomentumFrameInput TickInput = BuildTickInput();

	Machine.UpdateFixed(DeltaTime, TickInput);
	LastSnapshot = Machine.GetSnapshot();

	// The machine holds an unconsumed press until its next tick, so the edges are done with here.
	ExternalInput.bJumpPressed = false;
	ExternalInput.bDashPressed = false;

	if (bFaceMovementDirection)
	{
		FaceMovementDirection();
	}

	BroadcastPendingEvents();

#if ENABLE_DRAW_DEBUG
	if (bDrawDebug)
	{
		DrawDebugPass(DeltaTime);
	}
#endif
}

void UMomentumComponent::FaceMovementDirection()
{
	const FVector Planar(LastSnapshot.Velocity.X, LastSnapshot.Velocity.Y, 0.0);
	if (Planar.SizeSquared() > 0.01)
	{
		GetOwner()->SetActorRotation(Planar.Rotation());
	}
}

FMomentumFrameInput UMomentumComponent::BuildTickInput()
{
	if (bUseExternalInput)
	{
		return ExternalInput;
	}

	const ACharacter* Character = Cast<ACharacter>(GetOwner());
	APlayerController* Controller = Character ? Cast<APlayerController>(Character->GetController()) : nullptr;
	if (Controller == nullptr && GetWorld())
	{
		Controller = GetWorld()->GetFirstPlayerController();
	}

	if (Controller == nullptr || Character == nullptr)
	{
		bPreviousJumpDown = false;
		bPreviousDashDown = false;
		return FMomentumFrameInput::Neutral();
	}

	FVector2D Move(MomentumPlayerInput::BoundAxis(*Character, MoveXAxisName), MomentumPlayerInput::BoundAxis(*Character, MoveYAxisName));
	if (bUseBuiltInKeys && Move.IsNearlyZero())
	{
		Move = MomentumPlayerInput::Move(*Controller);
	}

	if (bCameraRelativeInput)
	{
		const FRotationMatrix View(FRotator(0.0, Controller->GetControlRotation().Yaw, 0.0));
		const FVector World = View.GetUnitAxis(EAxis::X) * Move.Y + View.GetUnitAxis(EAxis::Y) * Move.X;
		Move = FVector2D(World.X, World.Y);
	}

	const bool bJumpDown = Controller->IsInputKeyDown(JumpKey) || Controller->IsInputKeyDown(JumpButton);
	const bool bDashDown = Controller->IsInputKeyDown(DashKey) || Controller->IsInputKeyDown(DashButton);

	const FMomentumFrameInput Input(Move, bJumpDown && !bPreviousJumpDown, bJumpDown, bDashDown && !bPreviousDashDown);

	bPreviousJumpDown = bJumpDown;
	bPreviousDashDown = bDashDown;

	return Input;
}

void UMomentumComponent::BroadcastPendingEvents()
{
	const int32 Count = Machine.GetPendingEventCount();

	for (int32 Index = 0; Index < Count; Index++)
	{
		const FMomentumEvent& Event = Machine.GetPendingEvent(Index);

		switch (Event.Type)
		{
		case EMomentumEventType::StateChanged:
			OnMotorStateChanged.Broadcast(Event.OldState, Event.NewState);
			break;

		case EMomentumEventType::Jumped:
			(Event.IntA == 1 ? OnAirJumped : OnJumped).Broadcast();
			break;

		case EMomentumEventType::Landed:
			OnLanded.Broadcast(Event.ValueA);
			break;

		case EMomentumEventType::WallJumped:
			OnWallJumped.Broadcast(Event.IntA);
			break;

		case EMomentumEventType::DashStarted:
			OnDashStarted.Broadcast(FVector2D(Event.ValueA, Event.ValueB));
			break;

		case EMomentumEventType::Forgiveness:
			OnForgivenessTriggered.Broadcast(Event.Reason);
			break;

		case EMomentumEventType::DashEnded:
			OnDashEnded.Broadcast(Event.ValueA);
			break;

		default:
			break;
		}
	}

	Machine.ClearEvents();
}

void UMomentumComponent::SetExternalInput(const FMomentumFrameInput& NewInput)
{
	ExternalInput = NewInput;
}

float UMomentumComponent::GetUnitsPerMeter() const
{
	return FMath::Max(1.0f, Params.UnitsPerMeter);
}

void UMomentumComponent::ResetMotor(const FVector& InVelocityCm)
{
	if (!Machine.IsInitialised())
	{
		return;
	}

	Machine.ResetTo(Surface.GetPositionMetres(), EMomentumState::Grounded);
	Machine.SetVelocityMetres(InVelocityCm / GetUnitsPerMeter());
}

void UMomentumComponent::RespawnAt(const FVector& Location)
{
	Machine.ResetTo(Location / GetUnitsPerMeter(), EMomentumState::Grounded);
	Machine.ClearEvents();
}

void UMomentumComponent::ApplyConfig(UMomentumConfig* NewConfig)
{
	Config = NewConfig;

	if (!Machine.IsInitialised())
	{
		return;
	}

	OwnedConfig = NewConfig ? DuplicateObject<UMomentumConfig>(NewConfig, this) : NewObject<UMomentumConfig>(this);
	OwnedConfig->ReadParams(Params);
	Machine.UpdateParams(Params);
}

#if ENABLE_DRAW_DEBUG
namespace
{
	// State colours from spec 14.
	FColor ColorGrounded(0x2F, 0xBF, 0x71);
	FColor ColorRising(0x4F, 0xC3, 0xF7);
	FColor ColorApex(0xF5, 0xC5, 0x18);
	FColor ColorFall(0xFF, 0x6B, 0x5A);
	FColor ColorWallSlide(0x9B, 0x5D, 0xE5);
	FColor ColorDash(0xFF, 0x4D, 0x8D);

	FColor StateColor(const FMomentumStateSnapshot& Snapshot)
	{
		switch (Snapshot.State)
		{
		case EMomentumState::Grounded: return ColorGrounded;
		case EMomentumState::WallSlide: return ColorWallSlide;
		case EMomentumState::Dash: return ColorDash;
		default:
			if (Snapshot.bIsAtJumpApex) return ColorApex;
			return Snapshot.VerticalVelocity > 0.0f ? ColorRising : ColorFall;
		}
	}
}

void UMomentumComponent::DrawDebugPass(float DeltaTime)
{
	UWorld* World = GetWorld();
	const FVector Location = Surface.GetCapsuleCenterCm();

	if (World == nullptr || Location.ContainsNaN())
	{
		return;
	}

	const FMomentumStateSnapshot& Snapshot = LastSnapshot;
	const FColor Color = StateColor(Snapshot);
	const float Units = GetUnitsPerMeter();

	const FVector VelocityCm = Machine.GetVelocityMetres() * Units;
	DrawDebugDirectionalArrow(World, Location, Location + VelocityCm * 0.1f, 24.0f, Color, false, 0.0f, 0, 3.0f);

	const FVector Bottom = Location - FVector(0.0f, 0.0f, Surface.GetCapsuleHalfHeightCm());
	DrawDebugLine(World, Bottom, Bottom - FVector(0.0f, 0.0f, Surface.GetGroundProbeDistanceCm()),
		Snapshot.bIsGrounded ? ColorGrounded : FColor(0x60, 0x60, 0x60), false, 0.0f, 0, 2.0f);

	if (Snapshot.WallNormalX != 0)
	{
		const FVector WallEnd = Location + FVector(static_cast<float>(Snapshot.WallNormalX) * 60.0f, 0.0f, 0.0f);
		DrawDebugLine(World, Location, WallEnd, ColorWallSlide, false, 0.0f, 0, 3.0f);
	}

	if (Snapshot.bIsAtJumpApex)
	{
		DrawDebugBox(World, Location, FVector(60.0f, 60.0f, 90.0f), ColorApex, false, 0.0f, 0, 2.0f);
	}

	// Formatting allocates, so limit it to 20 Hz.
	DebugLabelCountdown -= DeltaTime;
	if (DebugLabelCountdown <= 0.0f)
	{
		DebugLabelCountdown = 0.05f;

		const FString Label = FString::Printf(TEXT("Momentum Kit %s\n|v| %.2f m/s  vy %.2f\ncoyote %.3f  buffer %.3f  dash x%d  dropped %d/%d"),
			*UEnum::GetValueAsString(Snapshot.State),
			Snapshot.Speed,
			Snapshot.VerticalVelocity,
			Snapshot.RemainingCoyoteTime,
			Snapshot.RemainingJumpBufferTime,
			Snapshot.AirDashesRemaining,
			Snapshot.DroppedTicks,
			Snapshot.DroppedEventCount);

		DrawDebugString(World, Location + FVector(0.0f, 0.0f, 110.0f), Label, nullptr, Color, 0.1f, false, 1.1f);
	}
}
#endif // ENABLE_DRAW_DEBUG
