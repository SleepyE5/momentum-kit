// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "GameFramework/Character.h"
#include "MomentumSampleCharacters.generated.h"

class UMomentumComponent;
class UMomentumFirstPersonComponent;
class UMomentumRespawnComponent;
class UMomentumThirdPersonComponent;
class UMomentumTopDownComponent;

/** A visible body with a respawner. */
UCLASS(Abstract)
class MOMENTUMKITSAMPLES_API AMomentumSampleCharacter : public ACharacter
{
	GENERATED_BODY()

public:
	AMomentumSampleCharacter();

protected:
	void AddOrbitCamera(float ArmLength, bool bFollowControlRotation, const FRotator& FixedRotation = FRotator::ZeroRotator);

	UPROPERTY(VisibleAnywhere, Category = "Sample")
	TObjectPtr<UStaticMeshComponent> Body;

	UPROPERTY(VisibleAnywhere, Category = "Sample")
	TObjectPtr<UMomentumRespawnComponent> Respawner;
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumSamplePlatformer : public AMomentumSampleCharacter
{
	GENERATED_BODY()

public:
	AMomentumSamplePlatformer();

	UPROPERTY(VisibleAnywhere, Category = "Sample")
	TObjectPtr<UMomentumComponent> Motor;
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumSampleFirstPerson : public AMomentumSampleCharacter
{
	GENERATED_BODY()

public:
	AMomentumSampleFirstPerson();

	UPROPERTY(VisibleAnywhere, Category = "Sample")
	TObjectPtr<UMomentumFirstPersonComponent> Motor;
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumSampleThirdPerson : public AMomentumSampleCharacter
{
	GENERATED_BODY()

public:
	AMomentumSampleThirdPerson();

	UPROPERTY(VisibleAnywhere, Category = "Sample")
	TObjectPtr<UMomentumThirdPersonComponent> Motor;
};

UCLASS()
class MOMENTUMKITSAMPLES_API AMomentumSampleTopDown : public AMomentumSampleCharacter
{
	GENERATED_BODY()

public:
	AMomentumSampleTopDown();

	UPROPERTY(VisibleAnywhere, Category = "Sample")
	TObjectPtr<UMomentumTopDownComponent> Motor;
};
