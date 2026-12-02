// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "MomentumRespawnComponent.generated.h"

DECLARE_DYNAMIC_MULTICAST_DELEGATE(FOnMomentumRespawned);

/** Puts a character with a Momentum component back on its last checkpoint when it falls too far. */
UCLASS(ClassGroup = (Movement), meta = (BlueprintSpawnableComponent))
class MOMENTUMKITRUNTIME_API UMomentumRespawnComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UMomentumRespawnComponent();

	virtual void BeginPlay() override;
	virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

	/** Metres below the checkpoint. Zero turns it off. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit")
	float FallDistance = 10.0f;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit")
	FOnMomentumRespawned OnRespawned;

	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void SetCheckpoint(const FVector& Location) { Checkpoint = Location; }

	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void Respawn();

private:
	FVector Checkpoint = FVector::ZeroVector;
};
