// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumRespawnComponent.h"

#include "GameFramework/Actor.h"
#include "MomentumComponent.h"
#include "MomentumLocomotionComponent.h"

UMomentumRespawnComponent::UMomentumRespawnComponent()
{
	PrimaryComponentTick.bCanEverTick = true;
}

void UMomentumRespawnComponent::BeginPlay()
{
	Super::BeginPlay();
	Checkpoint = GetOwner()->GetActorLocation();
}

void UMomentumRespawnComponent::TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction)
{
	Super::TickComponent(DeltaTime, TickType, ThisTickFunction);

	if (FallDistance > 0.0f && GetOwner()->GetActorLocation().Z < Checkpoint.Z - FallDistance * 100.0f)
	{
		Respawn();
	}
}

void UMomentumRespawnComponent::Respawn()
{
	if (UMomentumComponent* Platformer = GetOwner()->FindComponentByClass<UMomentumComponent>())
	{
		Platformer->RespawnAt(Checkpoint);
	}
	else if (UMomentumLocomotionComponent* Locomotion = GetOwner()->FindComponentByClass<UMomentumLocomotionComponent>())
	{
		Locomotion->RespawnAt(Checkpoint);
	}

	OnRespawned.Broadcast();
}
