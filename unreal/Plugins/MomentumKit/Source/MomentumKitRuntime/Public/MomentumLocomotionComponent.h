// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "MomentumCharacterSurface.h"
#include "MomentumLocomotionComponent.generated.h"

class APlayerController;

/** One frame of input for the first-person, third-person and top-down components. */
USTRUCT(BlueprintType)
struct MOMENTUMKITRUNTIME_API FMomentumLocomotionInput
{
	GENERATED_BODY()

	/** X right, Y forward. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FVector2D Move = FVector2D::ZeroVector;

	/** Mouse pixels, right and up positive. Used once. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FVector2D Look = FVector2D::ZeroVector;

	/** True only on the frame the key went down. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bJumpPressed = false;

	/** Run or sprint. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bRunHeld = false;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bCrouchHeld = false;
};

DECLARE_DYNAMIC_MULTICAST_DELEGATE(FOnMomentumLocomotionJumped);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnMomentumLocomotionLanded, float, ImpactSpeed);

/**
 * Base of the first-person, third-person and top-down components. Add one of those to an ACharacter; it
 * takes over movement from CharacterMovementComponent. Values are in metres. To make your own, override
 * Simulate.
 */
UCLASS(Abstract, hidecategories = (Object, Activation, "Component Tick"))
class MOMENTUMKITRUNTIME_API UMomentumLocomotionComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UMomentumLocomotionComponent();

	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;
	virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Response")
	float Acceleration = 14.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Response")
	float Deceleration = 16.0f;

	/** Used when the input points behind the body. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Response")
	float TurnAcceleration = 22.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Response", meta = (ClampMin = "0.0", ClampMax = "0.5"))
	float InputDeadzone = 0.05f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Vertical")
	float Gravity = 24.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Vertical")
	float MaxFallSpeed = 40.0f;

	/** Ignore the player controller and use SetExternalInput instead. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bUseExternalInput = false;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FKey JumpKey = EKeys::SpaceBar;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FKey RunKey = EKeys::LeftShift;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FKey CrouchKey = EKeys::LeftControl;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FKey JumpButton = EKeys::Gamepad_FaceButton_Bottom;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FKey RunButton = EKeys::Gamepad_FaceButton_Left;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	FKey CrouchButton = EKeys::Gamepad_FaceButton_Right;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumLocomotionJumped OnJumped;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumLocomotionLanded OnLanded;

	/** Call every frame when bUseExternalInput is true. */
	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void SetExternalInput(const FMomentumLocomotionInput& NewInput) { ExternalInput = NewInput; }

	/** Move to a location in world units and stop. */
	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	virtual void RespawnAt(const FVector& Location);

	/** Metres per second. */
	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	FVector GetVelocityMetres() const { return FVector(PlanarVelocity.X, PlanarVelocity.Y, VerticalVelocity); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	float GetHorizontalSpeed() const { return PlanarVelocity.Size(); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	bool IsOnGround() const { return Surface.GetIsGrounded(); }

protected:
	virtual void Simulate(float DeltaTime, const FMomentumLocomotionInput& Input) {}

	/** Accelerates toward a velocity on the ground plane. */
	void Drive(const FVector2D& Desired, float DeltaTime);

	void ApplyGravity(float DeltaTime);
	void Jump(float Height);

	/** Moves the capsule by the current velocity and reports landings. */
	void MoveBody(float DeltaTime);

	void SetYaw(float YawDegrees) const;
	APlayerController* GetPlayerController() const;

	FMomentumCharacterSurface Surface;
	FVector2D PlanarVelocity = FVector2D::ZeroVector;
	float VerticalVelocity = 0.0f;

private:
	FMomentumLocomotionInput SampleInput(float DeltaTime);

	FMomentumParams Params;
	FMomentumLocomotionInput ExternalInput;
	bool bPreviousJumpDown = false;
};
