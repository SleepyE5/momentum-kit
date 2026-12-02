// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumSampleCharacters.h"

#include "Camera/CameraComponent.h"
#include "Components/CapsuleComponent.h"
#include "Components/StaticMeshComponent.h"
#include "Engine/StaticMesh.h"
#include "GameFramework/SpringArmComponent.h"
#include "MomentumComponent.h"
#include "MomentumFirstPersonComponent.h"
#include "MomentumRespawnComponent.h"
#include "MomentumThirdPersonComponent.h"
#include "MomentumTopDownComponent.h"
#include "UObject/ConstructorHelpers.h"

AMomentumSampleCharacter::AMomentumSampleCharacter()
{
	static ConstructorHelpers::FObjectFinder<UStaticMesh> Cylinder(TEXT("/Engine/BasicShapes/Cylinder.Cylinder"));

	GetCapsuleComponent()->InitCapsuleSize(34.0f, 90.0f);

	Body = CreateDefaultSubobject<UStaticMeshComponent>(TEXT("Body"));
	Body->SetupAttachment(GetCapsuleComponent());
	Body->SetStaticMesh(Cylinder.Object);
	Body->SetRelativeScale3D(FVector(0.6, 0.6, 1.8));
	Body->SetCollisionEnabled(ECollisionEnabled::NoCollision);

	Respawner = CreateDefaultSubobject<UMomentumRespawnComponent>(TEXT("Respawner"));
	bUseControllerRotationYaw = false;
}

void AMomentumSampleCharacter::AddOrbitCamera(float ArmLength, bool bFollowControlRotation, const FRotator& FixedRotation)
{
	USpringArmComponent* Arm = CreateDefaultSubobject<USpringArmComponent>(TEXT("Arm"));
	Arm->SetupAttachment(GetCapsuleComponent());
	Arm->TargetArmLength = ArmLength;
	Arm->bUsePawnControlRotation = bFollowControlRotation;
	Arm->SetUsingAbsoluteRotation(!bFollowControlRotation);
	Arm->bDoCollisionTest = bFollowControlRotation;
	Arm->SetRelativeRotation(FixedRotation);

	CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"))->SetupAttachment(Arm);
}

AMomentumSamplePlatformer::AMomentumSamplePlatformer()
{
	Motor = CreateDefaultSubobject<UMomentumComponent>(TEXT("Motor"));
	Motor->bCameraRelativeInput = true;
	AddOrbitCamera(900.0f, false, FRotator(-20.0, 0.0, 0.0));
}

AMomentumSampleFirstPerson::AMomentumSampleFirstPerson()
{
	Motor = CreateDefaultSubobject<UMomentumFirstPersonComponent>(TEXT("Motor"));
	Body->SetOwnerNoSee(true);

	UCameraComponent* Camera = CreateDefaultSubobject<UCameraComponent>(TEXT("Camera"));
	Camera->SetupAttachment(GetCapsuleComponent());
	Camera->SetRelativeLocation(FVector(0.0, 0.0, 70.0));
	Camera->bUsePawnControlRotation = true;
}

AMomentumSampleThirdPerson::AMomentumSampleThirdPerson()
{
	Motor = CreateDefaultSubobject<UMomentumThirdPersonComponent>(TEXT("Motor"));
	AddOrbitCamera(460.0f, true);
}

AMomentumSampleTopDown::AMomentumSampleTopDown()
{
	Motor = CreateDefaultSubobject<UMomentumTopDownComponent>(TEXT("Motor"));
	AddOrbitCamera(1600.0f, false, FRotator(-55.0, 0.0, 0.0));
}
