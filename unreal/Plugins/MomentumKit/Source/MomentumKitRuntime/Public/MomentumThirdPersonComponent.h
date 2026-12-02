// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "MomentumLocomotionComponent.h"
#include "MomentumThirdPersonComponent.generated.h"

/** Camera-relative run and jump. Use with a spring arm that has Use Pawn Control Rotation on. */
UCLASS(ClassGroup = (Movement), meta = (BlueprintSpawnableComponent))
class MOMENTUMKITRUNTIME_API UMomentumThirdPersonComponent : public UMomentumLocomotionComponent
{
	GENERATED_BODY()

public:
	UMomentumThirdPersonComponent();

	virtual void BeginPlay() override;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float WalkSpeed = 3.2f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float RunSpeed = 6.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Vertical")
	float JumpHeight = 1.5f;

	/** Seconds after walking off a ledge during which a jump still works. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Vertical")
	float CoyoteTime = 0.12f;

	/** 400 to 700 looks athletic; below 200 the body lags its feet. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Rotation")
	float TurnDegreesPerSecond = 540.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Rotation")
	bool bFaceMovement = true;

	/** Face this actor and strafe. Empty faces the direction of travel. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Rotation")
	TObjectPtr<AActor> AimTarget;

	/** Off uses the world axes. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Camera")
	bool bCameraRelative = true;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Camera")
	float OrbitDegreesPerPixel = 0.15f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Camera")
	FVector2D PitchLimit = FVector2D(-60.0, 35.0);

	/** Speed as a fraction of RunSpeed, for a blend space. */
	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	float GetSpeedFraction() const { return RunSpeed > 0.0f ? FMath::Min(1.0f, GetHorizontalSpeed() / RunSpeed) : 0.0f; }

protected:
	virtual void Simulate(float DeltaTime, const FMomentumLocomotionInput& Input) override;

private:
	void Orbit(const FVector2D& Delta);
	void Face(const FVector2D& Desired, float DeltaTime);

	float CoyoteTimer = 0.0f;
	float BodyYaw = 0.0f;
	float OrbitYaw = 0.0f;
	float OrbitPitch = -15.0f;
};
