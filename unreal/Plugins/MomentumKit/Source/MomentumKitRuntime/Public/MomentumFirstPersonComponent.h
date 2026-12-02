// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "MomentumLocomotionComponent.h"
#include "MomentumFirstPersonComponent.generated.h"

class UCameraComponent;

/** Walk, run, crouch, jump and mouse look. Use with a camera that has Use Pawn Control Rotation on. */
UCLASS(ClassGroup = (Movement), meta = (BlueprintSpawnableComponent))
class MOMENTUMKITRUNTIME_API UMomentumFirstPersonComponent : public UMomentumLocomotionComponent
{
	GENERATED_BODY()

public:
	virtual void BeginPlay() override;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float WalkSpeed = 2.4f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float RunSpeed = 5.2f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float CrouchSpeed = 1.3f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Vertical")
	float JumpHeight = 1.25f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Crouch")
	float StandHeight = 1.8f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Crouch")
	float CrouchHeight = 1.0f;

	/** Metres per second the capsule grows or shrinks. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Crouch")
	float HeightChangeSpeed = 6.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Look")
	float DegreesPerPixel = 0.12f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Look")
	FVector2D PitchLimit = FVector2D(-85.0, 85.0);

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	bool IsCrouching() const { return bCrouching; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	FRotator GetViewRotation() const { return FRotator(PitchDegrees, YawDegrees, 0.0); }

protected:
	virtual void Simulate(float DeltaTime, const FMomentumLocomotionInput& Input) override;

private:
	void Look(const FVector2D& Delta);
	void Crouch(bool bWanted, float DeltaTime);

	UPROPERTY(Transient)
	TObjectPtr<UCameraComponent> Camera;

	float CameraStandZ = 0.0f;
	float YawDegrees = 0.0f;
	float PitchDegrees = 0.0f;
	bool bCrouching = false;
};
