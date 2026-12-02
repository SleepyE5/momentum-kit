// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "Misc/AutomationTest.h"

#include "MomentumFirstPersonComponent.h"
#include "MomentumLocomotionMath.h"
#include "MomentumRespawnComponent.h"
#include "MomentumSampleCharacters.h"
#include "MomentumSampleGameModes.h"
#include "MomentumTestScene.h"
#include "MomentumThirdPersonComponent.h"
#include "MomentumTopDownComponent.h"

#if WITH_AUTOMATION_TESTS

namespace
{
	constexpr float FrameTime = FMomentumTestScene::Step;

	void Floor(FMomentumTestScene& Scene)
	{
		Scene.AddBox(FVector(0.0, 0.0, -50.0), FVector(5000.0, 5000.0, 50.0));
	}

	FMomentumLocomotionInput Move(double X, double Y)
	{
		FMomentumLocomotionInput Input;
		Input.Move = FVector2D(X, Y);
		return Input;
	}

	void Run(UMomentumLocomotionComponent& Motor, int32 Frames, const FMomentumLocomotionInput& Input = FMomentumLocomotionInput())
	{
		for (int32 Frame = 0; Frame < Frames; Frame++)
		{
			FMomentumLocomotionInput Now = Input;
			Now.bJumpPressed = Input.bJumpPressed && Frame == 0;
			Motor.SetExternalInput(Now);
			Motor.TickComponent(FrameTime, LEVELTICK_All, nullptr);
		}
	}
}

#define MOMENTUM_TEST(Class, Name) \
	IMPLEMENT_SIMPLE_AUTOMATION_TEST(Class, Name, EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter) \
	bool Class::RunTest(const FString& Parameters)

MOMENTUM_TEST(FMomentumWorldAnySideTest, "MomentumKit.World.WallsOnAnySide")
{
	for (const double Yaw : { 0.0, 45.0, 90.0, 160.0, 270.0 })
	{
		FMomentumTestScene Scene;
		const FVector Into = FRotator(0.0, Yaw, 0.0).Vector();
		const FVector2D Planar(Into.X, Into.Y);
		Scene.AddBox(Into * 100.0, FVector(50.0, 1500.0, 5000.0), FRotator(0.0, Yaw, 0.0));
		Scene.AddPlatformer(Into * 10.0);

		Scene.Run(30, Planar);
		TestEqual(FString::Printf(TEXT("slides at yaw %.0f"), Yaw), (int32)Scene.Motor->GetMotorState(), (int32)EMomentumState::WallSlide);

		Scene.Run(1, FVector2D::ZeroVector, true, true);
		const FVector Velocity = Scene.Motor->GetSnapshot().Velocity;
		TestEqual(TEXT("launches away"), FVector2D::DotProduct(FVector2D(Velocity), Planar), -12.5, 0.1);
	}

	return true;
}

MOMENTUM_TEST(FMomentumWorldSlopeTest, "MomentumKit.World.Slopes")
{
	FMomentumTestScene Scene;
	Scene.AddBox(FVector::ZeroVector, FVector(3000.0, 1000.0, 50.0), FRotator(25.0, 0.0, 0.0));
	Scene.AddPlatformer(FVector(0.0, 0.0, 200.0));
	Scene.Run(60, FVector2D::ZeroVector);

	for (const double Direction : { 1.0, -1.0 })
	{
		const FVector Start = Scene.Character->GetActorLocation();
		int32 Grounded = 0;
		for (int32 Frame = 0; Frame < 40; Frame++)
		{
			Scene.Run(1, FVector2D(Direction, 0.0));
			Grounded += Scene.Motor->GetMotorState() == EMomentumState::Grounded ? 1 : 0;
		}

		const FVector Moved = Scene.Character->GetActorLocation() - Start;
		TestEqual(TEXT("stays grounded"), Grounded, 40);
		TestTrue(TEXT("gets somewhere"), Moved.X * Direction > 200.0);
		TestEqual(TEXT("follows the slope"), Moved.Z, Moved.X * FMath::Tan(FMath::DegreesToRadians(25.0)), 10.0);
		Scene.Run(30, FVector2D::ZeroVector);
	}

	return true;
}

MOMENTUM_TEST(FMomentumWorldStepTest, "MomentumKit.World.Steps")
{
	for (const double StepHeight : { 25.0, 60.0 })
	{
		for (const double Stick : { 0.2, 1.0 })
		{
			FMomentumTestScene Scene;
			Floor(Scene);
			Scene.AddBox(FVector(4200.0, 0.0, StepHeight * 0.5), FVector(4000.0, 500.0, StepHeight * 0.5));
			Scene.AddPlatformer(FVector(0.0, 0.0, 100.0));
			Scene.Run(30, FVector2D::ZeroVector);
			const double Start = Scene.Height();

			Scene.Run(150, FVector2D(Stick, 0.0));
			const FString What = FString::Printf(TEXT("%.0f cm step, stick at %.1f"), StepHeight, Stick);
			TestEqual(What, Scene.Height() > Start + 15.0, StepHeight < 30.0);
		}
	}

	return true;
}

MOMENTUM_TEST(FMomentumWorldPlatformTest, "MomentumKit.World.MovingPlatform")
{
	FMomentumTestScene Scene;
	AActor* Platform = Scene.AddBox(FVector(0.0, 0.0, -50.0), FVector(300.0, 300.0, 50.0));
	Scene.AddPlatformer(FVector(0.0, 0.0, 100.0));
	Scene.Run(30, FVector2D::ZeroVector);
	const FVector Start = Scene.Character->GetActorLocation();

	for (int32 Frame = 0; Frame < 60; Frame++)
	{
		Platform->AddActorWorldOffset(FVector(0.0, 3.0, 1.0));
		Scene.Run(1, FVector2D::ZeroVector);
	}

	const FVector Moved = Scene.Character->GetActorLocation() - Start;
	TestEqual(TEXT("rides sideways"), Moved.Y, 180.0, 5.0);
	TestEqual(TEXT("rides up"), Moved.Z, 60.0, 5.0);
	TestEqual(TEXT("grounded"), (int32)Scene.Motor->GetMotorState(), (int32)EMomentumState::Grounded);
	return true;
}

MOMENTUM_TEST(FMomentumLocomotionMathTest, "MomentumKit.Locomotion.Maths")
{
	using namespace MomentumLocomotionMath;

	TestEqual(TEXT("accelerates"), Drive(FVector2D::ZeroVector, FVector2D(5.0, 0.0), 10.0f, 20.0f, 30.0f, 0.1f).X, 1.0, 1e-4);
	TestEqual(TEXT("brakes"), Drive(FVector2D(5.0, 0.0), FVector2D::ZeroVector, 10.0f, 20.0f, 30.0f, 0.1f).X, 3.0, 1e-4);
	TestEqual(TEXT("turns"), Drive(FVector2D(5.0, 0.0), FVector2D(-5.0, 0.0), 10.0f, 20.0f, 30.0f, 0.1f).X, 2.0, 1e-4);
	TestEqual(TEXT("does not overshoot"), Drive(FVector2D(4.9, 0.0), FVector2D(5.0, 0.0), 10.0f, 20.0f, 30.0f, 0.1f).X, 5.0, 1e-4);

	TestEqual(TEXT("gravity"), ApplyGravity(0.0f, 24.0f, 0.5f, 40.0f), -12.0f, 1e-4f);
	TestEqual(TEXT("fall cap"), ApplyGravity(-39.0f, 24.0f, 0.5f, 40.0f), -40.0f, 1e-4f);

	TestEqual(TEXT("forward at yaw 90"), BasisMove(90.0f, FVector2D(0.0, 1.0)).Y, 1.0, 1e-4);
	TestEqual(TEXT("right at yaw 0"), BasisMove(0.0f, FVector2D(1.0, 0.0)).Y, 1.0, 1e-4);
	TestEqual(TEXT("diagonals are clamped"), BasisMove(30.0f, FVector2D(1.0, 1.0)).Size(), 1.0, 1e-4);

	TestEqual(TEXT("turns the short way"), FMath::Abs(TurnToward(170.0f, -170.0f, 100.0f, 0.1f)), 180.0f, 1e-3f);
	TestEqual(TEXT("zero freezes"), TurnToward(10.0f, 90.0f, 0.0f, 1.0f), 10.0f, 1e-3f);

	TestEqual(TEXT("inside the deadzone"), WithDeadzone(FVector2D(0.04, 0.0), 0.05f).Size(), 0.0, 1e-4);
	TestEqual(TEXT("full tilt"), WithDeadzone(FVector2D(0.0, 1.0), 0.05f).Size(), 1.0, 1e-4);
	return true;
}

MOMENTUM_TEST(FMomentumFirstPersonTest, "MomentumKit.Locomotion.FirstPerson")
{
	FMomentumTestScene Scene;
	Floor(Scene);
	UMomentumFirstPersonComponent* Motor = Scene.AddCharacter<UMomentumFirstPersonComponent>(FVector(0.0, 0.0, 120.0));
	Run(*Motor, 60);
	TestTrue(TEXT("lands"), Motor->IsOnGround());

	Run(*Motor, 60, Move(0.0, 1.0));
	TestEqual(TEXT("walk speed"), Motor->GetHorizontalSpeed(), Motor->WalkSpeed, 0.01f);

	FMomentumLocomotionInput Sprint = Move(0.0, 1.0);
	Sprint.bRunHeld = true;
	Run(*Motor, 60, Sprint);
	TestEqual(TEXT("run speed"), Motor->GetHorizontalSpeed(), Motor->RunSpeed, 0.01f);

	FMomentumLocomotionInput Look;
	Look.Look = FVector2D(100.0, 2000.0);
	Run(*Motor, 1, Look);
	TestEqual(TEXT("yaw"), Motor->GetViewRotation().Yaw, 12.0, 0.01);
	TestEqual(TEXT("pitch limit"), Motor->GetViewRotation().Pitch, 85.0, 0.01);

	Run(*Motor, 60);
	const double Standing = Scene.Height();
	FMomentumLocomotionInput Jump;
	Jump.bJumpPressed = true;
	double Peak = 0.0;
	for (int32 Frame = 0; Frame < 60; Frame++)
	{
		Run(*Motor, 1, Frame == 0 ? Jump : FMomentumLocomotionInput());
		Peak = FMath::Max(Peak, Scene.Height() - Standing);
	}
	TestEqual(TEXT("jump height"), Peak, 125.0, 8.0);

	UCapsuleComponent* Capsule = Scene.Character->GetCapsuleComponent();
	FMomentumLocomotionInput Crouch;
	Crouch.bCrouchHeld = true;
	Run(*Motor, 60, Crouch);
	TestTrue(TEXT("crouches"), Motor->IsCrouching());
	TestEqual(TEXT("crouch height"), Capsule->GetScaledCapsuleHalfHeight(), 50.0f, 0.1f);

	const FVector Feet = Scene.Character->GetActorLocation();
	AActor* Ceiling = Scene.AddBox(FVector(Feet.X, Feet.Y, 170.0), FVector(200.0, 200.0, 50.0));
	Run(*Motor, 60);
	TestTrue(TEXT("no room to stand"), Motor->IsCrouching());

	Ceiling->Destroy();
	Run(*Motor, 60);
	TestFalse(TEXT("stands"), Motor->IsCrouching());
	TestEqual(TEXT("full height"), Capsule->GetScaledCapsuleHalfHeight(), 90.0f, 0.1f);
	return true;
}

MOMENTUM_TEST(FMomentumThirdPersonTest, "MomentumKit.Locomotion.ThirdPerson")
{
	FMomentumTestScene Scene;
	Scene.AddBox(FVector(0.0, 0.0, -50.0), FVector(300.0, 300.0, 50.0));
	UMomentumThirdPersonComponent* Motor = Scene.AddCharacter<UMomentumThirdPersonComponent>(FVector(0.0, 0.0, 120.0));
	Run(*Motor, 60);

	Run(*Motor, 20, Move(1.0, 0.0));
	TestEqual(TEXT("faces its movement"), Scene.Character->GetActorRotation().Yaw, 90.0, 1.0);

	// Off the edge, then jump inside the coyote window.
	int32 Frame = 0;
	while (Motor->IsOnGround() && Frame++ < 200)
	{
		Run(*Motor, 1, Move(1.0, 0.0));
	}
	TestFalse(TEXT("walks off"), Motor->IsOnGround());

	Run(*Motor, 3, Move(1.0, 0.0));
	FMomentumLocomotionInput Jump = Move(1.0, 0.0);
	Jump.bJumpPressed = true;
	Run(*Motor, 1, Jump);
	TestTrue(TEXT("coyote jump"), Motor->GetVelocityMetres().Z > 5.0);

	Run(*Motor, 10);
	Run(*Motor, 1, Jump);
	TestTrue(TEXT("no second jump"), Motor->GetVelocityMetres().Z < 6.0);

	Motor->RespawnAt(FVector(0.0, 0.0, 95.0));
	Motor->AimTarget = Scene.AddBox(FVector(-1000.0, 0.0, 0.0), FVector(10.0, 10.0, 10.0));
	Run(*Motor, 60, Move(0.0, 1.0));
	TestEqual(TEXT("strafes facing the target"), FMath::Abs(Scene.Character->GetActorRotation().Yaw), 180.0, 2.0);
	return true;
}

MOMENTUM_TEST(FMomentumTopDownTest, "MomentumKit.Locomotion.TopDown")
{
	FMomentumTestScene Scene;
	Floor(Scene);
	UMomentumTopDownComponent* Motor = Scene.AddCharacter<UMomentumTopDownComponent>(FVector(0.0, 0.0, 120.0));
	Run(*Motor, 60);
	Run(*Motor, 60, Move(0.0, 1.0));
	TestEqual(TEXT("speed"), Motor->GetHorizontalSpeed(), Motor->MoveSpeed, 0.01f);

	Motor->bSnapToEightDirections = true;
	Run(*Motor, 60, Move(0.5, 0.8));
	const FVector Diagonal = Motor->GetVelocityMetres();
	TestEqual(TEXT("snaps to 45 degrees"), Diagonal.X, Diagonal.Y, 0.05);

	Motor->bSnapToFourDirections = true;
	Run(*Motor, 60, Move(0.5, 0.8));
	TestEqual(TEXT("snaps to 90 degrees"), Motor->GetVelocityMetres().Y, 0.0, 0.05);

	Motor->bUseGravity = false;
	Motor->RespawnAt(FVector(0.0, 0.0, 500.0));
	Run(*Motor, 30, Move(1.0, 0.0));
	TestEqual(TEXT("no gravity"), Scene.Height(), 500.0, 0.1);
	return true;
}

MOMENTUM_TEST(FMomentumRespawnTest, "MomentumKit.Locomotion.Respawn")
{
	FMomentumTestScene Scene;
	UMomentumTopDownComponent* Motor = Scene.AddCharacter<UMomentumTopDownComponent>(FVector(0.0, 0.0, 100.0));
	UMomentumRespawnComponent* Respawner = NewObject<UMomentumRespawnComponent>(Scene.Character);
	Respawner->RegisterComponent();
	Respawner->SetCheckpoint(FVector(200.0, 0.0, 300.0));

	Run(*Motor, 240);
	Respawner->TickComponent(FrameTime, LEVELTICK_All, nullptr);
	TestEqual(TEXT("back at the checkpoint"), Scene.Character->GetActorLocation(), FVector(200.0, 0.0, 300.0), 0.1f);
	TestEqual(TEXT("stopped"), Motor->GetVelocityMetres().Size(), 0.0, 0.01);

	FMomentumTestScene Platformer;
	Platformer.AddPlatformer(FVector(0.0, 0.0, 100.0));
	Platformer.Run(120, FVector2D(1.0, 0.0));
	Platformer.Motor->RespawnAt(FVector(0.0, 0.0, 100.0));
	TestEqual(TEXT("platformer"), Platformer.Character->GetActorLocation(), FVector(0.0, 0.0, 100.0), 0.1f);
	TestEqual(TEXT("platformer stopped"), Platformer.Motor->GetSnapshot().Velocity.Size(), 0.0, 0.01);
	return true;
}

MOMENTUM_TEST(FMomentumSamplesTest, "MomentumKit.Samples.GameModes")
{
	for (UClass* ModeClass : { AMomentumPlatformerSample::StaticClass(), AMomentumFirstPersonSample::StaticClass(),
		AMomentumThirdPersonSample::StaticClass(), AMomentumTopDownSample::StaticClass() })
	{
		FMomentumTestScene Scene;
		AMomentumSampleGameMode* Mode = Scene.World->SpawnActor<AMomentumSampleGameMode>(ModeClass);
		Mode->StartPlay();

		AMomentumSampleCharacter* Character = Cast<AMomentumSampleCharacter>(Mode->SpawnDefaultPawnAtTransform(nullptr, FTransform::Identity));
		if (!TestNotNull(ModeClass->GetName(), Character))
		{
			continue;
		}

		for (int32 Frame = 0; Frame < 120; Frame++)
		{
			for (UActorComponent* Component : Character->GetComponents())
			{
				if (Component->IsA<UMomentumComponent>() || Component->IsA<UMomentumLocomotionComponent>())
				{
					Component->TickComponent(FrameTime, LEVELTICK_All, nullptr);
				}
			}
		}

		TestEqual(TEXT("stands on the sample floor"), Character->GetActorLocation().Z, 90.0, 3.0);
	}

	return true;
}

#undef MOMENTUM_TEST

#endif
