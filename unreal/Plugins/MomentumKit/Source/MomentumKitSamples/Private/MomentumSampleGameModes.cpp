// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumSampleGameModes.h"

#include "Components/DirectionalLightComponent.h"
#include "Components/SkyAtmosphereComponent.h"
#include "Components/SkyLightComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/DirectionalLight.h"
#include "Engine/SkyLight.h"
#include "Engine/StaticMesh.h"
#include "Engine/StaticMeshActor.h"
#include "Engine/World.h"
#include "MomentumSampleCharacters.h"

namespace
{
	const FVector Spawn(0.0, 0.0, 150.0);
	constexpr double CmPerMetre = 100.0;
}

void AMomentumSampleGameMode::StartPlay()
{
	BuildLevel();
	AddLights();
	Super::StartPlay();
}

APawn* AMomentumSampleGameMode::SpawnDefaultPawnAtTransform_Implementation(AController* NewPlayer, const FTransform& SpawnTransform)
{
	return Super::SpawnDefaultPawnAtTransform_Implementation(NewPlayer, FTransform(Spawn));
}

void AMomentumSampleGameMode::BuildLevel()
{
	AddBox(FVector(0.0, 0.0, -0.5), FVector(30.0, 30.0, 1.0));
	AddBox(FVector(6.0, 4.0, 0.15), FVector(4.0, 4.0, 0.3));
	AddBox(FVector(8.0, 4.0, 0.9), FVector(3.0, 4.0, 1.8));
	AddBox(FVector(0.0, 9.0, 3.0), FVector(8.0, 0.8, 6.0));
	AddBox(FVector(9.0, -3.0, 3.0), FVector(0.8, 8.0, 6.0));
	AddBox(FVector(-6.0, -4.0, 0.8), FVector(8.0, 4.0, 0.4), FRotator(15.0, 0.0, 0.0));
	AddBox(FVector(19.0, 0.0, -0.5), FVector(4.0, 10.0, 1.0));
}

AActor* AMomentumSampleGameMode::AddBox(const FVector& Center, const FVector& Size, const FRotator& Rotation)
{
	AStaticMeshActor* Box = GetWorld()->SpawnActor<AStaticMeshActor>(Center * CmPerMetre, Rotation);
	UStaticMeshComponent* Mesh = Box->GetStaticMeshComponent();
	Mesh->SetMobility(EComponentMobility::Movable);
	Mesh->SetStaticMesh(LoadObject<UStaticMesh>(nullptr, TEXT("/Engine/BasicShapes/Cube.Cube")));
	Mesh->SetCollisionProfileName(TEXT("BlockAll"));
	Box->SetActorScale3D(Size);
	return Box;
}

void AMomentumSampleGameMode::AddLights()
{
	GetWorld()->SpawnActor<ASkyAtmosphere>();

	ADirectionalLight* Sun = GetWorld()->SpawnActor<ADirectionalLight>();
	Sun->GetLightComponent()->SetMobility(EComponentMobility::Movable);
	Sun->SetActorRotation(FRotator(-40.0, 40.0, 0.0));

	ASkyLight* Sky = GetWorld()->SpawnActor<ASkyLight>();
	Sky->GetLightComponent()->SetMobility(EComponentMobility::Movable);
	Sky->GetLightComponent()->SetRealTimeCaptureEnabled(true);
}

AMomentumPlatformerSample::AMomentumPlatformerSample()
{
	DefaultPawnClass = AMomentumSamplePlatformer::StaticClass();
}

AMomentumFirstPersonSample::AMomentumFirstPersonSample()
{
	DefaultPawnClass = AMomentumSampleFirstPerson::StaticClass();
}

AMomentumThirdPersonSample::AMomentumThirdPersonSample()
{
	DefaultPawnClass = AMomentumSampleThirdPerson::StaticClass();
}

AMomentumTopDownSample::AMomentumTopDownSample()
{
	DefaultPawnClass = AMomentumSampleTopDown::StaticClass();
}
