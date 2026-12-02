// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/GameModeBase.h"
#include "MomentumSampleGameModes.generated.h"

/**
 * Builds a small level and spawns a sample character in it. Pick one of the modes below as the GameMode
 * Override of an empty level and press Play.
 */
UCLASS(Abstract)
class MOMENTUMKITSAMPLES_API AMomentumSampleGameMode : public AGameModeBase
{
	GENERATED_BODY()

public:
	virtual void StartPlay() override;
	virtual APawn* SpawnDefaultPawnAtTransform_Implementation(AController* NewPlayer, const FTransform& SpawnTransform) override;

protected:
	virtual void BuildLevel();

	/** Centre and size in metres. */
	AActor* AddBox(const FVector& Center, const FVector& Size, const FRotator& Rotation = FRotator::ZeroRotator);

private:
	void AddLights();
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumPlatformerSample : public AMomentumSampleGameMode
{
	GENERATED_BODY()

public:
	AMomentumPlatformerSample();
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumFirstPersonSample : public AMomentumSampleGameMode
{
	GENERATED_BODY()

public:
	AMomentumFirstPersonSample();
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumThirdPersonSample : public AMomentumSampleGameMode
{
	GENERATED_BODY()

public:
	AMomentumThirdPersonSample();
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumTopDownSample : public AMomentumSampleGameMode
{
	GENERATED_BODY()

public:
	AMomentumTopDownSample();
};
