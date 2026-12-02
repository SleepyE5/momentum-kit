// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "Components/BoxComponent.h"
#include "Components/CapsuleComponent.h"
#include "CoreMinimal.h"
#include "Engine/Engine.h"
#include "Engine/World.h"
#include "GameFramework/Character.h"
#include "MomentumComponent.h"

/** A throwaway game world with box blockers and one character. Centimetres. */
struct FMomentumTestScene
{
	static constexpr float Step = 1.0f / 60.0f;

	UWorld* World = nullptr;
	ACharacter* Character = nullptr;
	UMomentumComponent* Motor = nullptr;

	FMomentumTestScene()
	{
		World = UWorld::CreateWorld(EWorldType::Game, false);
		GEngine->CreateNewWorldContext(EWorldType::Game).SetCurrentWorld(World);
		World->InitializeActorsForPlay(FURL());
		World->BeginPlay();
	}

	~FMomentumTestScene()
	{
		GEngine->DestroyWorldContext(World);
		World->DestroyWorld(false);
	}

	AActor* AddBox(const FVector& Center, const FVector& HalfExtent, const FRotator& Rotation = FRotator::ZeroRotator)
	{
		AActor* Actor = World->SpawnActor<AActor>();
		UBoxComponent* Box = NewObject<UBoxComponent>(Actor);
		Box->SetBoxExtent(HalfExtent);
		Box->SetCollisionProfileName(TEXT("BlockAll"));
		Actor->SetRootComponent(Box);
		Box->SetWorldLocationAndRotation(Center, Rotation);
		Box->RegisterComponent();
		return Actor;
	}

	template <typename T>
	T* AddCharacter(const FVector& Location)
	{
		Character = World->SpawnActor<ACharacter>(Location, FRotator::ZeroRotator);
		T* Component = NewObject<T>(Character);
		Component->bUseExternalInput = true;
		Component->RegisterComponent();
		Character->DispatchBeginPlay();
		return Component;
	}

	void AddPlatformer(const FVector& Location)
	{
		Motor = AddCharacter<UMomentumComponent>(Location);
	}

	void Run(int32 Frames, const FVector2D& Move, bool bJump = false, bool bHeld = false)
	{
		for (int32 Frame = 0; Frame < Frames; Frame++)
		{
			Motor->SetExternalInput(FMomentumFrameInput(Move, bJump && Frame == 0, bHeld, false));
			Motor->TickComponent(Step, LEVELTICK_All, nullptr);
		}
	}

	double Height() const { return Character->GetActorLocation().Z; }
};
