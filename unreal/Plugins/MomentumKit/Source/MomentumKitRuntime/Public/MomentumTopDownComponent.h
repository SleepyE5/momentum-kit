// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "MomentumLocomotionComponent.h"
#include "MomentumTopDownComponent.generated.h"

/** Movement under a fixed camera, with optional gravity and direction snapping. */
UCLASS(ClassGroup = (Movement), meta = (BlueprintSpawnableComponent))
class MOMENTUMKITRUNTIME_API UMomentumTopDownComponent : public UMomentumLocomotionComponent
{
	GENERATED_BODY()

public:
	UMomentumTopDownComponent();

	virtual void BeginPlay() override;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float MoveSpeed = 4.2f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Speed")
	float SprintMultiplier = 1.5f;

	/** Round the heading to the nearest 45 degrees. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Direction")
	bool bSnapToEightDirections = false;

	/** With the option above, round to 90 degrees instead. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Direction")
	bool bSnapToFourDirections = false;

	/** Yaw of the camera. Stick forward points this way. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Direction")
	float ViewYaw = 0.0f;

	/** Zero freezes the facing; a very large value snaps it. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Rotation")
	float TurnDegreesPerSecond = 540.0f;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Rotation")
	bool bFaceMovement = true;

	/** Face this actor while moving freely. Empty faces the direction of travel. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Rotation")
	TObjectPtr<AActor> AimTarget;

	/** Turn off for a body that never leaves the floor. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Vertical")
	bool bUseGravity = true;

protected:
	virtual void Simulate(float DeltaTime, const FMomentumLocomotionInput& Input) override;

private:
	FVector2D Snap(const FVector2D& Direction) const;
	void Face(const FVector2D& Desired, float DeltaTime);

	float BodyYaw = 0.0f;
};
