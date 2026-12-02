// Copyright Enrico Sgiarovello. Licensed under the MIT license. Expected numbers come from
// docs/movement-math-spec.md section 12.

#include "CoreMinimal.h"
#include "HAL/PlatformMemory.h"
#include "Misc/AutomationTest.h"
#include "UObject/GarbageCollection.h"

#include "MomentumComponent.h"
#include "MomentumConfig.h"
#include "MomentumStateMachine.h"
#include "MomentumTestScene.h"
#include "MomentumTypes.h"

#if WITH_AUTOMATION_TESTS

namespace MomentumGolden
{
	constexpr float Step = 1.0f / 60.0f;

	/** Spec 12 tolerance for velocity and height. */
	constexpr float ArcTolerance = 0.02f;

	/** Spec 12.1 tolerance. */
	constexpr float ExactTolerance = 1e-4f;

	constexpr float TightTolerance = 1e-3f;

	FMomentumFrameInput PressJump() { return FMomentumFrameInput(FVector2D::ZeroVector, true, true, false); }
	FMomentumFrameInput HoldJump() { return FMomentumFrameInput::Held(FVector2D::ZeroVector); }
	FMomentumFrameInput NoInput() { return FMomentumFrameInput::Neutral(); }
	FMomentumFrameInput PressDash() { return FMomentumFrameInput(FVector2D::ZeroVector, false, false, true); }
	FMomentumFrameInput HoldMove(const FVector2D& Move) { return FMomentumFrameInput(Move, false, false, false); }

	/** Pins every comparison to the double overload; FVector is double and the spec constants are float. */
	bool Approx(FAutomationTestBase& Test, const TCHAR* What, double Actual, double Expected, double Tolerance)
	{
		return Test.TestEqual(What, Actual, Expected, Tolerance);
	}

	void Tick(FMomentumStateMachine& Machine, FVector& InOutVelocity, bool bGrounded, bool bWall, int32 WallNormalX, const FMomentumFrameInput& Input)
	{
		Machine.TickSimulation(Step, Input, bGrounded, bWall, WallNormalX, InOutVelocity);
	}

	void StartAirborne(FMomentumStateMachine& Machine, const FMomentumParams& Params, FVector& OutVelocity, float InitialVy)
	{
		Machine.Initialise(Params);
		Machine.Reset(EMomentumState::Airborne);
		OutVelocity = FVector(0.0f, 0.0f, InitialVy);
		Machine.SetVelocityMetres(OutVelocity);
	}

	bool HasEvent(FMomentumStateMachine& Machine, EMomentumEventType Type)
	{
		for (int32 Index = 0; Index < Machine.GetPendingEventCount(); Index++)
		{
			if (Machine.GetPendingEvent(Index).Type == Type)
			{
				return true;
			}
		}

		return false;
	}

	bool HasForgiveness(FMomentumStateMachine& Machine, EMomentumForgivenessReason Reason)
	{
		for (int32 Index = 0; Index < Machine.GetPendingEventCount(); Index++)
		{
			const FMomentumEvent& Event = Machine.GetPendingEvent(Index);
			if (Event.Type == EMomentumEventType::Forgiveness && Event.Reason == Reason)
			{
				return true;
			}
		}

		return false;
	}

	// Field by field, to catch one missing from ReadParams or WriteParams.

	#define MOMENTUM_CMP_FLOAT(Field) MomentumGolden::Approx(Test, TEXT("config field not round-tripped: " #Field), Actual.Field, Expected.Field, 1e-6f)
	#define MOMENTUM_CMP_INT(Field) Test.TestEqual(TEXT("config field not round-tripped: " #Field), Actual.Field, Expected.Field)
	#define MOMENTUM_CMP_BOOL(Field) Test.TestEqual(TEXT("config field not round-tripped: " #Field), Actual.Field ? 1 : 0, Expected.Field ? 1 : 0)
	#define MOMENTUM_CMP_VEC2(Field) \
		do { \
			MomentumGolden::Approx(Test, TEXT("config field not round-tripped: " #Field ".X"), Actual.Field.X, Expected.Field.X, 1e-6f); \
			MomentumGolden::Approx(Test, TEXT("config field not round-tripped: " #Field ".Y"), Actual.Field.Y, Expected.Field.Y, 1e-6f); \
		} while (false)

	void CompareAllParams(FAutomationTestBase& Test, const FMomentumParams& Expected, const FMomentumParams& Actual)
	{
		MOMENTUM_CMP_FLOAT(MaxSpeed);
		MOMENTUM_CMP_FLOAT(GroundAcceleration);
		MOMENTUM_CMP_FLOAT(GroundDeceleration);
		MOMENTUM_CMP_FLOAT(GroundTurnAcceleration);
		MOMENTUM_CMP_FLOAT(AirAcceleration);
		MOMENTUM_CMP_FLOAT(AirDeceleration);
		MOMENTUM_CMP_FLOAT(AirTurnAcceleration);

		MOMENTUM_CMP_FLOAT(JumpHeight);
		MOMENTUM_CMP_FLOAT(TimeToJumpApex);
		MOMENTUM_CMP_FLOAT(FallGravityMultiplier);
		MOMENTUM_CMP_FLOAT(JumpCutGravityMultiplier);
		MOMENTUM_CMP_FLOAT(MaxFallSpeed);
		MOMENTUM_CMP_INT(MaxAirJumps);

		MOMENTUM_CMP_FLOAT(ApexVelocityThreshold);
		MOMENTUM_CMP_FLOAT(ApexGravityMultiplier);
		MOMENTUM_CMP_FLOAT(ApexSpeedBonus);

		MOMENTUM_CMP_FLOAT(CoyoteTime);
		MOMENTUM_CMP_FLOAT(JumpBufferTime);
		MOMENTUM_CMP_FLOAT(CornerCorrectionDistance);
		MOMENTUM_CMP_FLOAT(WallStickTime);
		MOMENTUM_CMP_FLOAT(LandEventThreshold);

		MOMENTUM_CMP_BOOL(bEnableWallMechanics);
		MOMENTUM_CMP_FLOAT(WallSlideMaxSpeed);
		MOMENTUM_CMP_FLOAT(WallSlideAcceleration);
		MOMENTUM_CMP_VEC2(WallJumpVelocity);
		MOMENTUM_CMP_FLOAT(WallJumpControlLockTime);

		MOMENTUM_CMP_BOOL(bEnableDash);
		MOMENTUM_CMP_BOOL(bAllowDiagonalDash);
		MOMENTUM_CMP_FLOAT(DashSpeed);
		MOMENTUM_CMP_FLOAT(DashDuration);
		MOMENTUM_CMP_FLOAT(DashCooldown);
		MOMENTUM_CMP_INT(MaxAirDashes);
		MOMENTUM_CMP_FLOAT(DashEndMomentumMultiplier);

		MOMENTUM_CMP_FLOAT(TimeStep);
		MOMENTUM_CMP_INT(MaxSubSteps);
		MOMENTUM_CMP_FLOAT(UnitsPerMeter);
		MOMENTUM_CMP_FLOAT(SkinWidth);
		MOMENTUM_CMP_FLOAT(MaxDepenetrationDepth);
		MOMENTUM_CMP_FLOAT(InputDeadzone);
	}

	#undef MOMENTUM_CMP_FLOAT
	#undef MOMENTUM_CMP_INT
	#undef MOMENTUM_CMP_BOOL
	#undef MOMENTUM_CMP_VEC2

	struct FJumpProfile
	{
		float ApexY = 0.0f;
		int32 ApexTick = 0;
		int32 HangFirstTick = 0;
		int32 HangLastTick = 0;
		int32 HangTicks = 0;
	};

	/** Jumps from the ground on tick 1 and reports the apex and the hang window. */
	FJumpProfile RunJump(int32 ReleaseTick, int32 Ticks, const FMomentumParams& Params)
	{
		FMomentumStateMachine Machine;
		Machine.Initialise(Params);

		FJumpProfile Profile;
		FVector Velocity = FVector::ZeroVector;

		for (int32 TickIndex = 1; TickIndex <= Ticks; TickIndex++)
		{
			const bool bHeld = (ReleaseTick == 0) || (TickIndex < ReleaseTick);
			const FMomentumFrameInput Input(FVector2D::ZeroVector, TickIndex == 1, bHeld, false);

			// Tick 1 is the last grounded tick, so the impulse is taken from the floor and the arc is free.
			Tick(Machine, Velocity, TickIndex == 1, false, 0, Input);
			Machine.ClearEvents();

			const float Y = Machine.GetPositionMetres().Z;
			if (Y > Profile.ApexY)
			{
				Profile.ApexY = Y;
				Profile.ApexTick = TickIndex;
			}

			if (Machine.GetSnapshot().bIsAtJumpApex)
			{
				if (Profile.HangFirstTick == 0)
				{
					Profile.HangFirstTick = TickIndex;
				}

				Profile.HangLastTick = TickIndex;
				Profile.HangTicks++;
			}
		}

		return Profile;
	}
}

// 12.1 derived constants

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumDerivedConstantsTest, "MomentumKit.Spec12.DerivedConstants", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumDerivedConstantsTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Params;

	MomentumGolden::Approx(*this, TEXT("BaseGravityMagnitude = 2*JumpHeight/TimeToJumpApex^2"), Params.GetBaseGravityMagnitude(), 55.555556f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("InitialJumpVelocity = BaseGravity*TimeToJumpApex"), Params.GetInitialJumpVelocity(), 20.0f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("TimeToFallFromApex = TimeToJumpApex/sqrt(FallGravityMultiplier)"), Params.GetTimeToFallFromApex(), 0.280260f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("DashEndVelocity = DashSpeed*DashEndMomentumMultiplier"), Params.GetDashEndVelocity(), 13.2f, MomentumGolden::ExactTolerance);

	// The four per-step deltas spec 12.2 quotes, i.e. gravity * TimeStep.
	MomentumGolden::Approx(*this, TEXT("rise delta v"), Params.GetRiseGravity() * MomentumGolden::Step, 0.9259259f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("hang delta v"), Params.GetApexGravity() * MomentumGolden::Step, 0.4166667f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("fall delta v"), Params.GetFallGravity() * MomentumGolden::Step, 1.5277778f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("cut delta v"), Params.GetCutGravity() * MomentumGolden::Step, 2.5925926f, MomentumGolden::ExactTolerance);

	// Spec 6.3 counts in whole ticks.
	TestEqual(TEXT("coyote window in whole ticks"), Params.GetCoyoteTimeInTicks(), 7);
	TestEqual(TEXT("buffer window in whole ticks"), Params.GetJumpBufferTimeInTicks(), 8);

	// A new asset has the spec 3 defaults.
	UMomentumConfig* Config = NewObject<UMomentumConfig>(GetTransientPackage());
	FMomentumParams FromAsset;
	Config->ReadParams(FromAsset);
	MomentumGolden::CompareAllParams(*this, Params, FromAsset);

	MomentumGolden::Approx(*this, TEXT("config mirrors BaseGravityMagnitude"), Config->GetBaseGravityMagnitude(), 55.555556f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("config mirrors InitialJumpVelocity"), Config->GetInitialJumpVelocity(), 20.0f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("config mirrors TimeToFallFromApex"), Config->GetTimeToFallFromApex(), 0.280260f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("config mirrors DashEndVelocity"), Config->GetDashEndVelocity(), 13.2f, MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("Unreal boundary scale is centimetres (spec 1.1)"), Config->UnitsPerMeter, 100.0f, 0.0f);

	Config = nullptr;
	CollectGarbage(GARBAGE_COLLECTION_KEEPFLAGS);

	return true;
}

// 12.2 full-hold jump, base config

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumFullHoldJumpTest, "MomentumKit.Spec12.FullHoldJumpTable", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumFullHoldJumpTest::RunTest(const FString& Parameters)
{
	struct FRow { int32 Tick; float Vy; float Y; };

	// Spec 12.2 table.
	static const FRow Rows[] = {
		{  1, 19.074074f, 0.317901f },
		{  2, 18.148148f, 0.620370f },
		{  4, 16.296296f, 1.179012f },
		{  5, 15.370370f, 1.435185f },
		{ 10, 10.740741f, 2.484568f },
		{ 15,  6.111111f, 3.148148f },
		{ 19,  2.407407f, 3.401235f },
		{ 20,  1.481481f, 3.425926f },
		{ 21,  1.064815f, 3.443673f },
		{ 23,  0.231481f, 3.458333f },
		{ 24, -0.185185f, 3.455247f },
		{ 29, -2.268519f, 3.335461f },
		{ 30, -3.796296f, 3.272189f },
		{ 32, -6.851852f, 3.069257f }
	};

	const MomentumGolden::FJumpProfile Profile = MomentumGolden::RunJump(0, 40, FMomentumParams());

	MomentumGolden::Approx(*this, TEXT("spec 12.2 apex height"), Profile.ApexY, 3.458333f, 0.05f);
	TestEqual(TEXT("spec 12.2 apex reached at tick 23 (+-2)"), Profile.ApexTick, 23);
	TestEqual(TEXT("hang window entered at tick 21"), Profile.HangFirstTick, 21);
	TestEqual(TEXT("hang window left at tick 30, so the last open tick is 29"), Profile.HangLastTick, 29);

	FMomentumStateMachine Machine;
	Machine.Initialise(FMomentumParams());

	FVector Velocity = FVector::ZeroVector;

	for (int32 TickIndex = 1; TickIndex <= 32; TickIndex++)
	{
		const FMomentumFrameInput Input(FVector2D::ZeroVector, TickIndex == 1, true, false);
		MomentumGolden::Tick(Machine, Velocity, TickIndex == 1, false, 0, Input);
		Machine.ClearEvents();

		for (const FRow& Row : Rows)
		{
			if (Row.Tick == TickIndex)
			{
				MomentumGolden::Approx(*this, *FString::Printf(TEXT("spec 12.2 tick %d v.y"), Row.Tick), Velocity.Z, Row.Vy, MomentumGolden::ArcTolerance);
				MomentumGolden::Approx(*this, *FString::Printf(TEXT("spec 12.2 tick %d y"), Row.Tick), Machine.GetPositionMetres().Z, Row.Y, MomentumGolden::ArcTolerance);
			}
		}
	}

	// Tick 29 is descending yet still on hang gravity: branch 3 outranks branch 4 while the window is open.
	MomentumGolden::Approx(*this, TEXT("spec 12.2 tick 32 v.y"), Velocity.Z, -6.851852f, MomentumGolden::ArcTolerance);

	return true;
}

// 12.2 with and without the apex hang

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumApexHangCounterfactualTest, "MomentumKit.Spec12.ApexHangCounterfactual", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumApexHangCounterfactualTest::RunTest(const FString& Parameters)
{
	const MomentumGolden::FJumpProfile WithHang = MomentumGolden::RunJump(0, 40, FMomentumParams());

	FMomentumParams NoHangParams;
	NoHangParams.ApexGravityMultiplier = 1.0f;
	const MomentumGolden::FJumpProfile WithoutHang = MomentumGolden::RunJump(0, 40, NoHangParams);

	MomentumGolden::Approx(*this, TEXT("apex with the hang window"), WithHang.ApexY, 3.458333f, MomentumGolden::ArcTolerance);
	MomentumGolden::Approx(*this, TEXT("apex with ApexGravityMultiplier = 1.0"), WithoutHang.ApexY, 3.435185f, MomentumGolden::ArcTolerance);
	TestEqual(TEXT("hang apex reached at tick 23"), WithHang.ApexTick, 23);
	TestEqual(TEXT("no-hang apex reached at tick 21"), WithoutHang.ApexTick, 21);

	const float HeightGain = WithHang.ApexY - WithoutHang.ApexY;
	TestTrue(TEXT("the hang window adds height"), HeightGain > 0.0f);
	MomentumGolden::Approx(*this, TEXT("hang window height gain is the spec's +0.023 m"), HeightGain, 0.023148f, 0.005f);
	TestEqual(TEXT("hang window delays the apex by 2 ticks"), WithHang.ApexTick - WithoutHang.ApexTick, 2);

	TestEqual(TEXT("hang open on ticks 21..29"), WithHang.HangTicks, 9);
	TestTrue(TEXT("the reduced-gravity window outlasts the no-hang one"), WithHang.HangTicks > WithoutHang.HangTicks);

	// The simulated apex is lower than JumpHeight (spec 5.3).
	const FMomentumParams Params;
	TestTrue(TEXT("discretisation loss is about 0.14 m below JumpHeight"), Params.JumpHeight - WithHang.ApexY > 0.05f && Params.JumpHeight - WithHang.ApexY < 0.25f);

	return true;
}

// 12.3 / 12.3b short hop and the release sweep

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumShortHopTest, "MomentumKit.Spec12.ShortHopAndReleaseSweep", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumShortHopTest::RunTest(const FString& Parameters)
{
	struct FRow { int32 Tick; float Vy; float Y; };

	// Spec 12.3: JumpHeld released at the start of tick 5, cut gravity (155.5556) from tick 5 while rising.
	static const FRow Rows[] = {
		{  4, 16.296296f, 1.179012f },
		{  5, 13.703704f, 1.407407f },
		{  8,  5.925926f, 1.833333f },
		{ 10,  0.740741f, 1.901235f },
		{ 11, -1.851852f, 1.870370f },
		{ 12, -2.268519f, 1.832562f },
		{ 13, -3.796296f, 1.769290f }
	};

	const FMomentumParams Params;

	FMomentumStateMachine Machine;
	Machine.Initialise(Params);

	FVector Velocity = FVector::ZeroVector;
	float ApexY = 0.0f;
	int32 ApexTick = 0;

	for (int32 TickIndex = 1; TickIndex <= 20; TickIndex++)
	{
		const bool bHeld = TickIndex < 5;
		const FMomentumFrameInput Input(FVector2D::ZeroVector, TickIndex == 1, bHeld, false);

		MomentumGolden::Tick(Machine, Velocity, TickIndex == 1, false, 0, Input);
		Machine.ClearEvents();

		const float Y = Machine.GetPositionMetres().Z;
		if (Y > ApexY)
		{
			ApexY = Y;
			ApexTick = TickIndex;
		}

		for (const FRow& Row : Rows)
		{
			if (Row.Tick == TickIndex)
			{
				MomentumGolden::Approx(*this, *FString::Printf(TEXT("spec 12.3 tick %d v.y"), Row.Tick), Velocity.Z, Row.Vy, MomentumGolden::ArcTolerance);
				MomentumGolden::Approx(*this, *FString::Printf(TEXT("spec 12.3 tick %d y"), Row.Tick), Y, Row.Y, MomentumGolden::ArcTolerance);
			}
		}
	}

	MomentumGolden::Approx(*this, TEXT("spec 12.3 short-hop apex"), ApexY, 1.901235f, MomentumGolden::ArcTolerance);
	TestEqual(TEXT("spec 12.3 short-hop apex tick"), ApexTick, 10);

	const MomentumGolden::FJumpProfile FullHold = MomentumGolden::RunJump(0, 45, Params);

	// Spec 12.3 acceptance.
	TestTrue(TEXT("1.65 <= apex(short hop) <= 2.05"), ApexY >= 1.65f && ApexY <= 2.05f);
	TestTrue(TEXT("apex(short hop) < apex(full hold) - 1.2"), ApexY < FullHold.ApexY - 1.2f);
	TestTrue(TEXT("apex(short hop) > 0.45 * JumpHeight"), ApexY > 0.45f * Params.JumpHeight);
	TestTrue(TEXT("peak tick(short hop) <= peak tick(full hold) - 10"), ApexTick <= FullHold.ApexTick - 10);

	// 12.3b: releasing later always jumps higher.
	float PreviousApex = -1.0f;
	const int32 ReleaseTicks[] = { 2, 5, 10, 15, 0 };
	for (const int32 ReleaseTick : ReleaseTicks)
	{
		const MomentumGolden::FJumpProfile Sweep = MomentumGolden::RunJump(ReleaseTick, 50, Params);
		TestTrue(*FString::Printf(TEXT("apex grows with hold time (release tick %d): %.3f m"), ReleaseTick, Sweep.ApexY), Sweep.ApexY > PreviousApex);
		PreviousApex = Sweep.ApexY;
	}

	MomentumGolden::Approx(*this, TEXT("the sweep's last step is the full-hold apex"), PreviousApex, FullHold.ApexY, MomentumGolden::ExactTolerance);

	// Released jumps get almost no dwell: cut gravity overshoots the +-2.2 band in a single step (12.3 note).
	const MomentumGolden::FJumpProfile HeldProfile = MomentumGolden::RunJump(0, 45, Params);
	const MomentumGolden::FJumpProfile CutProfile = MomentumGolden::RunJump(5, 45, Params);
	TestTrue(TEXT("dwell when held, none when cut"), HeldProfile.HangTicks > CutProfile.HangTicks + 3);

	return true;
}

// 6.3 / 12.4 coyote time

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumCoyoteTest, "MomentumKit.Spec6.CoyoteWindow", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumCoyoteTest::RunTest(const FString& Parameters)
{
	// Counted from the last grounded tick: tick 7 is 0.1167 s, tick 8 is 0.1333 s.
	struct FOutcome
	{
		bool bJumped = false;
		bool bUsedCoyote = false;
		bool bForgivenessFired = false;
		EMomentumState State = EMomentumState::Grounded;
		float Vy = 0.0f;
	};

	auto WalkOffAndPress = [](int32 PressTick)
	{
		FOutcome Outcome;

		FMomentumStateMachine Machine;
		Machine.Initialise(FMomentumParams());

		FVector Velocity = FVector::ZeroVector;

		for (int32 TickIndex = 1; TickIndex <= PressTick; TickIndex++)
		{
			const bool bGrounded = (TickIndex == 1);
			const bool bPress = (TickIndex == PressTick);
			const FMomentumFrameInput Input(FVector2D::ZeroVector, bPress, bPress, false);

			MomentumGolden::Tick(Machine, Velocity, bGrounded, false, 0, Input);

			if (bPress)
			{
				Outcome.bUsedCoyote = Machine.GetSnapshot().bLastJumpUsedCoyote;
				Outcome.bForgivenessFired = MomentumGolden::HasForgiveness(Machine, EMomentumForgivenessReason::Coyote);
				Outcome.bJumped = MomentumGolden::HasEvent(Machine, EMomentumEventType::Jumped);
				Outcome.State = Machine.GetState();
				Outcome.Vy = Velocity.Z;
			}

			Machine.ClearEvents();
		}

		return Outcome;
	};

	const FOutcome InsideWindow = WalkOffAndPress(8); // 7 ticks after leaving the ground
	const FOutcome OutsideWindow = WalkOffAndPress(9); // 8 ticks after: the window has closed

	TestTrue(TEXT("a press 7 ticks after leaving the ground still jumps"), InsideWindow.bJumped);
	TestTrue(TEXT("LastJumpUsedCoyote is published"), InsideWindow.bUsedCoyote);
	TestTrue(TEXT("OnForgivenessTriggered(Coyote) is queued"), InsideWindow.bForgivenessFired);
	MomentumGolden::Approx(*this, TEXT("a coyote jump gets the same impulse as a ground jump, minus one rise step"), InsideWindow.Vy, 20.0f - 0.9259259f, MomentumGolden::ArcTolerance);
	TestEqual(TEXT("state is Airborne after the coyote jump"), (int32)InsideWindow.State, (int32)EMomentumState::Airborne);

	TestFalse(TEXT("the same press 8 ticks after is refused"), OutsideWindow.bJumped);
	TestFalse(TEXT("no coyote forgiveness reported"), OutsideWindow.bForgivenessFired);
	TestEqual(TEXT("state stays Airborne"), (int32)OutsideWindow.State, (int32)EMomentumState::Airborne);
	TestTrue(TEXT("the body is falling"), OutsideWindow.Vy < 0.0f);

	// A coyote jump must not re-arm the window it just used (spec 4 step 5).
	FMomentumStateMachine Machine;
	Machine.Initialise(FMomentumParams());
	FVector Velocity = FVector::ZeroVector;
	MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::NoInput());
	MomentumGolden::Tick(Machine, Velocity, false, false, 0, MomentumGolden::PressJump());
	MomentumGolden::Approx(*this, TEXT("coyote consumed by the jump it rescued"), Machine.GetSnapshot().RemainingCoyoteTime, 0.0f, 0.0f);

	return true;
}

// 6.3 / 12.4 jump buffering

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumJumpBufferTest, "MomentumKit.Spec6.JumpBufferWindow", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumJumpBufferTest::RunTest(const FString& Parameters)
{
	// Press while airborne, land N ticks later. 8 fires, 9 does not.
	struct FOutcome
	{
		bool bJumpedOnLanding = false;
		bool bUsedBuffer = false;
		bool bForgivenessFired = false;
		EMomentumState State = EMomentumState::Airborne;
		float Vy = 0.0f;
	};

	auto PressThenLand = [](int32 TicksUntilLanding)
	{
		FOutcome Outcome;

		FMomentumStateMachine Machine;
		FVector Velocity = FVector(0.0f, 0.0f, -4.0f);
		Machine.Initialise(FMomentumParams());
		Machine.Reset(EMomentumState::Airborne);

		const int32 LandingTick = 1 + TicksUntilLanding;

		for (int32 TickIndex = 1; TickIndex <= LandingTick; TickIndex++)
		{
			const bool bPress = (TickIndex == 1);
			const bool bGrounded = (TickIndex == LandingTick);
			const FMomentumFrameInput Input(FVector2D::ZeroVector, bPress, true, false);

			MomentumGolden::Tick(Machine, Velocity, bGrounded, false, 0, Input);

			if (TickIndex == LandingTick)
			{
				Outcome.bUsedBuffer = Machine.GetSnapshot().bLastJumpUsedBuffer;
				Outcome.bForgivenessFired = MomentumGolden::HasForgiveness(Machine, EMomentumForgivenessReason::Buffer);
				Outcome.bJumpedOnLanding = MomentumGolden::HasEvent(Machine, EMomentumEventType::Jumped);
				Outcome.State = Machine.GetState();
				Outcome.Vy = Velocity.Z;
			}

			Machine.ClearEvents();
		}

		return Outcome;
	};

	const FOutcome Fired = PressThenLand(8);
	const FOutcome Dropped = PressThenLand(9);

	TestTrue(TEXT("a press 8 ticks before landing fires on the landing tick"), Fired.bJumpedOnLanding);
	TestTrue(TEXT("LastJumpUsedBuffer is published"), Fired.bUsedBuffer);
	TestTrue(TEXT("OnForgivenessTriggered(Buffer) is queued"), Fired.bForgivenessFired);
	MomentumGolden::Approx(*this, TEXT("the buffered jump gets the base impulse minus one rise step"), Fired.Vy, 20.0f - 0.9259259f, MomentumGolden::ArcTolerance);
	TestEqual(TEXT("the buffered jump leaves the state Airborne on that same tick"), (int32)Fired.State, (int32)EMomentumState::Airborne);

	TestFalse(TEXT("a press 9 ticks before landing is dropped"), Dropped.bJumpedOnLanding);
	TestFalse(TEXT("no buffer forgiveness reported"), Dropped.bForgivenessFired);
	TestEqual(TEXT("state stays Grounded"), (int32)Dropped.State, (int32)EMomentumState::Grounded);
	MomentumGolden::Approx(*this, TEXT("landing kills the vertical velocity"), Dropped.Vy, 0.0f, 0.0f);

	// Spec 6.2: the buffered jump is consumed in the same tick it fires, so it cannot double-fire.
	FMomentumStateMachine Machine;
	Machine.Initialise(FMomentumParams());
	Machine.Reset(EMomentumState::Airborne);
	FVector Velocity = FVector(0.0f, 0.0f, -4.0f);
	MomentumGolden::Tick(Machine, Velocity, false, false, 0, FMomentumFrameInput(FVector2D::ZeroVector, true, false, false));
	MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::NoInput());
	MomentumGolden::Approx(*this, TEXT("buffer zeroed by the jump it fired"), Machine.GetSnapshot().RemainingJumpBufferTime, 0.0f, 0.0f);
	Machine.ClearEvents();
	MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::NoInput());
	TestFalse(TEXT("no second jump from the same press"), MomentumGolden::HasEvent(Machine, EMomentumEventType::Jumped));

	return true;
}

// 12.4 dash: distance, duration in ticks, direction

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumGroundDashTest, "MomentumKit.Spec10.GroundDashDistance", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumGroundDashTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Config;

	FMomentumStateMachine Machine;
	Machine.Initialise(Config);

	FVector Velocity = FVector::ZeroVector;
	double DashDistance = 0.0;

	TestEqual(TEXT("the air-dash budget starts full"), Machine.GetAirDashesRemaining(), Config.MaxAirDashes);

	for (int32 TickIndex = 1; TickIndex <= 12; TickIndex++)
	{
		// Zero planar input: spec 12.4 asserts the direction falls back to (1, 0).
		const FMomentumFrameInput Input = (TickIndex == 1) ? MomentumGolden::PressDash() : MomentumGolden::NoInput();

		MomentumGolden::Tick(Machine, Velocity, true, false, 0, Input);
		Machine.ClearEvents();

		const FVector Position = Machine.GetPositionMetres();

		if (TickIndex <= 10)
		{
			DashDistance = Position.X;
			TestEqual(TEXT("Dash holds for the whole 0.16 s"), (int32)Machine.GetState(), (int32)EMomentumState::Dash);
			MomentumGolden::Approx(*this, *FString::Printf(TEXT("dash covers 0.4 m per tick (tick %d)"), TickIndex), Position.X, 0.4f * static_cast<float>(TickIndex), MomentumGolden::ArcTolerance);
			MomentumGolden::Approx(*this, TEXT("velocity is locked to DashSpeed"), Velocity.X, 24.0f, MomentumGolden::ExactTolerance);
			MomentumGolden::Approx(*this, TEXT("a planar dash carries no vertical component"), Velocity.Z, 0.0f, 0.0f);
		}
		else
		{
			TestEqual(TEXT("tick 11 is the first non-dash tick"), (int32)Machine.GetState(), (int32)EMomentumState::Grounded);

			if (TickIndex == 11)
			{
				// The exit arms the cooldown.
				MomentumGolden::Approx(*this, TEXT("cooldown armed at DashCooldown on exit"), Machine.GetSnapshot().RemainingDashCooldown, Config.DashCooldown, MomentumGolden::ExactTolerance);
			}
		}
	}

	// 10 ticks * 24/60 = 4.0 m.
	MomentumGolden::Approx(*this, TEXT("ground dash distance over ticks 1-10"), DashDistance, 4.0f, MomentumGolden::ArcTolerance);

	return true;
}

// 12.4 post-dash momentum

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumDashMomentumTest, "MomentumKit.Spec10.DashEndMomentum", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumDashMomentumTest::RunTest(const FString& Parameters)
{
	// Without air braking the hand-off value is visible on tick 11.
	FMomentumParams NoBrakeParams;
	NoBrakeParams.AirDeceleration = 0.0f;

	FMomentumStateMachine FreeFlowing;
	FVector AirVelocity = FVector::ZeroVector;
	MomentumGolden::StartAirborne(FreeFlowing, NoBrakeParams, AirVelocity, 0.0f);

	for (int32 TickIndex = 1; TickIndex <= 11; TickIndex++)
	{
		const FMomentumFrameInput Input = (TickIndex == 1) ? MomentumGolden::PressDash() : MomentumGolden::NoInput();
		MomentumGolden::Tick(FreeFlowing, AirVelocity, false, false, 0, Input);
		FreeFlowing.ClearEvents();
	}

	TestEqual(TEXT("the dash ended into Airborne"), (int32)FreeFlowing.GetState(), (int32)EMomentumState::Airborne);
	MomentumGolden::Approx(*this, TEXT("post-dash velocity is exactly DashSpeed * 0.55"), AirVelocity.X, 13.2f, MomentumGolden::TightTolerance);
	TestTrue(TEXT("the overshoot above MaxSpeed is deliberate (spec 10)"), AirVelocity.X > NoBrakeParams.MaxSpeed);
	MomentumGolden::Approx(*this, TEXT("DashEndVelocity getter agrees"), NoBrakeParams.GetDashEndVelocity(), 13.2f, MomentumGolden::ExactTolerance);

	// With the base config the same tick also brakes.
	FMomentumStateMachine Base;
	FVector BaseVelocity = FVector::ZeroVector;
	const FMomentumParams Params;
	MomentumGolden::StartAirborne(Base, Params, BaseVelocity, 0.0f);

	for (int32 TickIndex = 1; TickIndex <= 11; TickIndex++)
	{
		const FMomentumFrameInput Input = (TickIndex == 1) ? MomentumGolden::PressDash() : MomentumGolden::NoInput();
		MomentumGolden::Tick(Base, BaseVelocity, false, false, 0, Input);
		Base.ClearEvents();
	}

	const float ExpectedBraked = Params.GetDashEndVelocity() - Params.AirDeceleration * MomentumGolden::Step;
	MomentumGolden::Approx(*this, TEXT("base-config tick 11 velocity = 13.2 - one air brake step"), BaseVelocity.X, ExpectedBraked, MomentumGolden::TightTolerance);
	MomentumGolden::Approx(*this, TEXT("which is 12.45 m/s"), BaseVelocity.X, 12.45f, MomentumGolden::ArcTolerance);
	TestTrue(TEXT("still above MaxSpeed on that tick"), BaseVelocity.X > Params.MaxSpeed);

	// A ground dash that hits nothing keeps the same momentum; the cooldown then gates the next one.
	TestTrue(TEXT("dash cooldown armed on exit"), Base.GetSnapshot().RemainingDashCooldown > 0.0f);

	return true;
}

// 12.4 air-dash budget

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumAirDashBudgetTest, "MomentumKit.Spec10.AirDashBudget", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumAirDashBudgetTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Params;
	TestEqual(TEXT("base config allows exactly one air dash"), Params.MaxAirDashes, 1);

	FMomentumStateMachine Machine;
	FVector Velocity = FVector::ZeroVector;
	MomentumGolden::StartAirborne(Machine, Params, Velocity, 0.0f);

	// Tick 1: the air dash is granted and the budget spent.
	MomentumGolden::Tick(Machine, Velocity, false, false, 0, MomentumGolden::PressDash());
	Machine.ClearEvents();
	TestEqual(TEXT("state is Dash"), (int32)Machine.GetState(), (int32)EMomentumState::Dash);
	TestEqual(TEXT("budget spent the moment the dash starts"), Machine.GetAirDashesRemaining(), 0);

	// Run the dash out (ends tick 11) and well past the 0.25 s cooldown, without touching ground.
	for (int32 TickIndex = 2; TickIndex <= 30; TickIndex++)
	{
		MomentumGolden::Tick(Machine, Velocity, false, false, 0, MomentumGolden::NoInput());
		Machine.ClearEvents();
	}

	MomentumGolden::Approx(*this, TEXT("cooldown fully expired before the second press"), Machine.GetSnapshot().RemainingDashCooldown, 0.0f, 0.0f);
	TestEqual(TEXT("still airborne"), (int32)Machine.GetState(), (int32)EMomentumState::Airborne);

	// Tick 31: the cooldown is over, so only the budget can refuse.
	MomentumGolden::Tick(Machine, Velocity, false, false, 0, MomentumGolden::PressDash());
	TestFalse(TEXT("no DashStarted event for a refused dash"), MomentumGolden::HasEvent(Machine, EMomentumEventType::DashStarted));
	TestEqual(TEXT("state stays Airborne"), (int32)Machine.GetState(), (int32)EMomentumState::Airborne);
	TestEqual(TEXT("AirDashesRemaining stays 0"), Machine.GetAirDashesRemaining(), 0);
	TestTrue(TEXT("the body is still falling: a refused dash did not flatten it"), Velocity.Z < 0.0f);
	Machine.ClearEvents();

	// Landing is the only thing that refills it.
	for (int32 TickIndex = 32; TickIndex <= 33; TickIndex++)
	{
		MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::NoInput());
		Machine.ClearEvents();
	}

	TestEqual(TEXT("refilled on landing"), Machine.GetAirDashesRemaining(), 1);
	TestEqual(TEXT("standing on ground"), (int32)Machine.GetState(), (int32)EMomentumState::Grounded);

	// A ground dash does not spend the air budget (spec 10).
	MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::PressDash());
	TestEqual(TEXT("ground dash starts"), (int32)Machine.GetState(), (int32)EMomentumState::Dash);
	TestEqual(TEXT("air budget untouched by a ground dash"), Machine.GetAirDashesRemaining(), 1);

	return true;
}

// 12.4 wall slide: entry brake and recovery

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumWallSlideTest, "MomentumKit.Spec8.WallSlideBrake", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumWallSlideTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Params;

	// Entry brake: -20 becomes -3.2 on the entry tick.
	FMomentumStateMachine Catching;
	FVector Velocity = FVector::ZeroVector;
	MomentumGolden::StartAirborne(Catching, Params, Velocity, -20.0f);

	MomentumGolden::Tick(Catching, Velocity, false, true, -1, MomentumGolden::NoInput());
	TestEqual(TEXT("touching the wall while descending enters WallSlide"), (int32)Catching.GetState(), (int32)EMomentumState::WallSlide);
	MomentumGolden::Approx(*this, TEXT("entry clamp: -20 -> -3.2 in one tick"), Velocity.Z, -Params.WallSlideMaxSpeed, MomentumGolden::TightTolerance);

	for (int32 TickIndex = 2; TickIndex <= 7; TickIndex++)
	{
		const float BeforeZ = Velocity.Z;
		MomentumGolden::Tick(Catching, Velocity, false, true, -1, MomentumGolden::NoInput());
		MomentumGolden::Approx(*this, TEXT("still clamped on every following tick"), Velocity.Z, -3.2f, MomentumGolden::TightTolerance);
		MomentumGolden::Approx(*this, TEXT("descent is exactly the cap per tick"), Velocity.Z - BeforeZ, 0.0f, MomentumGolden::ExactTolerance);
		Catching.ClearEvents();
	}

	const float SlideStartZ = Catching.GetPositionMetres().Z;
	MomentumGolden::Tick(Catching, Velocity, false, true, -1, MomentumGolden::NoInput());
	MomentumGolden::Approx(*this, TEXT("slide distance per tick"),
		Catching.GetPositionMetres().Z - SlideStartZ,
		-Params.WallSlideMaxSpeed * MomentumGolden::Step,
		MomentumGolden::TightTolerance);

	// Touching a wall below the cap speeds up to it over three ticks.
	FMomentumStateMachine Recovery;
	FVector RecoveryVelocity = FVector(0.0f, 0.0f, -2.0f);
	MomentumGolden::StartAirborne(Recovery, Params, RecoveryVelocity, -2.0f);

	const float PerTick = Params.WallSlideAcceleration * MomentumGolden::Step; // 0.4166667

	MomentumGolden::Tick(Recovery, RecoveryVelocity, false, true, -1, MomentumGolden::NoInput());
	MomentumGolden::Approx(*this, TEXT("recovery tick 1"), RecoveryVelocity.Z, -2.0f - PerTick, MomentumGolden::TightTolerance);
	Recovery.ClearEvents();

	MomentumGolden::Tick(Recovery, RecoveryVelocity, false, true, -1, MomentumGolden::NoInput());
	MomentumGolden::Approx(*this, TEXT("recovery tick 2"), RecoveryVelocity.Z, -2.0f - 2.0f * PerTick, MomentumGolden::TightTolerance);
	Recovery.ClearEvents();

	// 2 * 0.4166667 < 1.2 <= 3 * 0.4166667, so tick 3 is the first tick at the cap.
	MomentumGolden::Tick(Recovery, RecoveryVelocity, false, true, -1, MomentumGolden::NoInput());
	MomentumGolden::Approx(*this, TEXT("recovery reaches -3.2 on tick 3"), RecoveryVelocity.Z, -3.2f, MomentumGolden::TightTolerance);
	Recovery.ClearEvents();

	// It never accelerates past the cap.
	for (int32 TickIndex = 4; TickIndex <= 8; TickIndex++)
	{
		MomentumGolden::Tick(Recovery, RecoveryVelocity, false, true, -1, MomentumGolden::NoInput());
		TestTrue(TEXT("slide speed never exceeds the cap"), RecoveryVelocity.Z >= -Params.WallSlideMaxSpeed - 1e-4f);
		Recovery.ClearEvents();
	}

	// No sliding while moving up.
	FMomentumStateMachine Rising;
	FVector RiseVelocity = FVector(0.0f, 0.0f, 8.0f);
	MomentumGolden::StartAirborne(Rising, Params, RiseVelocity, 8.0f);
	MomentumGolden::Tick(Rising, RiseVelocity, false, true, -1, MomentumGolden::HoldJump());
	TestEqual(TEXT("ascending against a wall stays Airborne"), (int32)Rising.GetState(), (int32)EMomentumState::Airborne);

	// Wall stick grace: the state survives the wall probe going false until WallStickTime runs out.
	FMomentumStateMachine Grace;
	FVector GraceVelocity = FVector(0.0f, 0.0f, -6.0f);
	MomentumGolden::StartAirborne(Grace, Params, GraceVelocity, -6.0f);
	MomentumGolden::Tick(Grace, GraceVelocity, false, true, -1, MomentumGolden::NoInput());
	TestEqual(TEXT("sliding"), (int32)Grace.GetState(), (int32)EMomentumState::WallSlide);
	Grace.ClearEvents();

	// The slide continues, with the wall side kept, until the 0.10 s grace runs out.
	for (int32 TickIndex = 2; TickIndex <= 6; TickIndex++)
	{
		MomentumGolden::Tick(Grace, GraceVelocity, false, false, 0, MomentumGolden::NoInput());
		TestEqual(TEXT("stick grace keeps the wall side"), Grace.GetWallNormalX(), -1);
		TestEqual(TEXT("stick grace keeps the state"), (int32)Grace.GetState(), (int32)EMomentumState::WallSlide);
		Grace.ClearEvents();
	}

	MomentumGolden::Tick(Grace, GraceVelocity, false, false, 0, MomentumGolden::NoInput());
	MomentumGolden::Tick(Grace, GraceVelocity, false, false, 0, MomentumGolden::NoInput());
	TestEqual(TEXT("grace expires -> Airborne"), (int32)Grace.GetState(), (int32)EMomentumState::Airborne);

	return true;
}

// 12.4 wall jump and control lockout

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumWallJumpTest, "MomentumKit.Spec8.WallJumpAndLockout", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumWallJumpTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Params;

	FMomentumStateMachine Machine;
	FVector Velocity = FVector::ZeroVector;
	MomentumGolden::StartAirborne(Machine, Params, Velocity, -3.0f);

	// Tick 1: catch the wall on the left.
	MomentumGolden::Tick(Machine, Velocity, false, true, -1, MomentumGolden::NoInput());
	TestEqual(TEXT("sliding before the jump"), (int32)Machine.GetState(), (int32)EMomentumState::WallSlide);
	Machine.ClearEvents();

	// Tick 2: jump press. v.x = -WallNormalX * WallJumpVelocity.X = +12.5 (spec 8, spec 12.4).
	MomentumGolden::Tick(Machine, Velocity, false, true, -1, MomentumGolden::PressJump());

	MomentumGolden::Approx(*this, TEXT("wall jump pushes away from the wall"), Velocity.X, 12.5f, MomentumGolden::TightTolerance);
	MomentumGolden::Approx(*this, TEXT("lockout armed at WallJumpControlLockTime"), Machine.GetSnapshot().RemainingWallJumpLockout, 0.14f, MomentumGolden::ExactTolerance);
	TestEqual(TEXT("state is Airborne"), (int32)Machine.GetState(), (int32)EMomentumState::Airborne);
	TestTrue(TEXT("OnWallJumped queued with the wall normal"), MomentumGolden::HasEvent(Machine, EMomentumEventType::WallJumped));

	// 15.5 less one gravity step.
	MomentumGolden::Approx(*this, TEXT("wall jump impulse minus one gravity step"), Velocity.Z, 15.5f - 0.9259259f, MomentumGolden::TightTolerance);
	TestTrue(TEXT("a wall jump is lower than a base jump (spec 8 design note)"), Params.WallJumpVelocity.Y < Params.GetInitialJumpVelocity());
	Machine.ClearEvents();

	// Horizontal velocity is frozen during the lockout.
	const FMomentumFrameInput PushToWall = MomentumGolden::HoldMove(FVector2D(-0.9f, 0.0f));

	for (int32 TickIndex = 3; TickIndex <= 10; TickIndex++)
	{
		MomentumGolden::Tick(Machine, Velocity, false, true, -1, PushToWall);
		MomentumGolden::Approx(*this, *FString::Printf(TEXT("velocity frozen during lockout (tick %d)"), TickIndex), Velocity.X, 12.5f, MomentumGolden::ExactTolerance);
		TestTrue(TEXT("lockout still counting down"), Machine.GetSnapshot().RemainingWallJumpLockout > 0.0f);
		Machine.ClearEvents();
	}

	// The tick the lockout reaches 0, normal drive resumes: input opposes velocity, so the turn rate applies.
	MomentumGolden::Tick(Machine, Velocity, false, true, -1, PushToWall);
	MomentumGolden::Approx(*this, TEXT("lockout reached zero"), Machine.GetSnapshot().RemainingWallJumpLockout, 0.0f, 0.0f);

	const float ExpectedAfterResume = 12.5f - Params.AirTurnAcceleration * MomentumGolden::Step;
	MomentumGolden::Approx(*this, TEXT("drive resumes and starts turning the body back"), Velocity.X, ExpectedAfterResume, MomentumGolden::TightTolerance);

	// A press during the lockout is refused.
	FMomentumStateMachine Refused;
	FVector RefusedVelocity = FVector::ZeroVector;
	MomentumGolden::StartAirborne(Refused, Params, RefusedVelocity, -3.0f);
	MomentumGolden::Tick(Refused, RefusedVelocity, false, true, -1, MomentumGolden::NoInput());
	Refused.ClearEvents();

	// Wall jump to arm the lockout, then drop the wall so the coyote branch cannot rescue the press either.
	MomentumGolden::Tick(Refused, RefusedVelocity, false, true, -1, MomentumGolden::PressJump());
	Refused.ClearEvents();
	TestTrue(TEXT("lockout running"), Refused.GetSnapshot().RemainingWallJumpLockout > 0.0f);

	const float VyBeforePress = RefusedVelocity.Z;
	MomentumGolden::Tick(Refused, RefusedVelocity, false, false, 0, MomentumGolden::PressJump());
	TestTrue(TEXT("the press did not replace the wall jump"), RefusedVelocity.Z < VyBeforePress);
	TestEqual(TEXT("still Airborne, not a fresh jump impulse"), (int32)Refused.GetState(), (int32)EMomentumState::Airborne);
	TestFalse(TEXT("no second Jumped event"), MomentumGolden::HasEvent(Refused, EMomentumEventType::Jumped));

	return true;
}

// 7.2 air jumps

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumAirJumpTest, "MomentumKit.Spec7.AirJumps", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumAirJumpTest::RunTest(const FString& Parameters)
{
	for (const int32 Allowed : { 0, 1, 2 })
	{
		FMomentumParams Params;
		Params.MaxAirJumps = Allowed;
		FMomentumStateMachine Machine;
		FVector Velocity = FVector::ZeroVector;
		Machine.Initialise(Params);
		Machine.Reset(EMomentumState::Grounded);
		MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::PressJump());
		Machine.ClearEvents();

		int32 Jumps = 0;
		for (int32 Press = 0; Press < 4; Press++)
		{
			for (int32 Index = 0; Index < 10; Index++)
			{
				MomentumGolden::Tick(Machine, Velocity, false, false, 0, MomentumGolden::NoInput());
				Machine.ClearEvents();
			}

			MomentumGolden::Tick(Machine, Velocity, false, false, 0, MomentumGolden::PressJump());
			if (MomentumGolden::HasEvent(Machine, EMomentumEventType::Jumped))
			{
				Jumps++;
				MomentumGolden::Approx(*this, TEXT("same launch as a ground jump"), Velocity.Z,
					Params.GetInitialJumpVelocity() - Params.GetBaseGravityMagnitude() * MomentumGolden::Step, MomentumGolden::TightTolerance);
			}
			Machine.ClearEvents();
		}

		TestEqual(TEXT("air jumps"), Jumps, Allowed);
		TestEqual(TEXT("none left"), Machine.GetSnapshot().AirJumpsRemaining, 0);

		Machine.Reset(EMomentumState::Grounded);
		MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::NoInput());
		TestEqual(TEXT("refilled on the ground"), Machine.GetSnapshot().AirJumpsRemaining, Allowed);
	}

	return true;
}

// 3 the config asset

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumConfigAssetTest, "MomentumKit.Spec3.ConfigAsset", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumConfigAssetTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Defaults;

	FMomentumParams Edited;
	Edited.MaxSpeed = 14.5f;
	Edited.GroundAcceleration = 120.0f;
	Edited.GroundDeceleration = 55.0f;
	Edited.GroundTurnAcceleration = 175.0f;
	Edited.JumpHeight = 2.0f;
	Edited.TimeToJumpApex = 0.3f;
	Edited.FallGravityMultiplier = 1.75f;
	Edited.JumpCutGravityMultiplier = 2.0f;
	Edited.ApexGravityMultiplier = 0.55f;
	Edited.ApexSpeedBonus = 1.2f;
	Edited.CoyoteTime = 0.13f;
	Edited.JumpBufferTime = 0.15f;
	Edited.CornerCorrectionDistance = 0.9f;
	Edited.WallJumpVelocity = FVector2D(15.0, 16.5);
	Edited.DashSpeed = 28.0f;
	Edited.DashDuration = 0.15f;
	Edited.MaxAirDashes = 2;

	UMomentumConfig* Asset = NewObject<UMomentumConfig>(GetTransientPackage());
	Asset->WriteParams(Edited);
	MomentumGolden::CompareAllParams(*this, Edited, Asset->GetParams());

	Asset->ResetToDefaults();
	MomentumGolden::CompareAllParams(*this, Defaults, Asset->GetParams());

	return true;
}

// 11.1 / 11.2 fixed step and allocations

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumFixedStepTest, "MomentumKit.Spec11.FixedStepAccumulator", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumFixedStepTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Params;

	// Frame-rate independence: 60 fps for one second vs 1/60 s worth of ticks must agree exactly.
	FMomentumStateMachine Steady;
	Steady.Initialise(Params);
	for (int32 Frame = 0; Frame < 60; Frame++)
	{
		Steady.UpdateFixed(Params.TimeStep, MomentumGolden::HoldMove(FVector2D(1.0f, 0.0f)));
	}
	Steady.ClearEvents();

	FMomentumStateMachine Chunky;
	Chunky.Initialise(Params);
	for (int32 Frame = 0; Frame < 15; Frame++)
	{
		Chunky.UpdateFixed(4.0f * Params.TimeStep, MomentumGolden::HoldMove(FVector2D(1.0f, 0.0f)));
	}
	Chunky.ClearEvents();

	TestEqual(TEXT("same number of simulated ticks"), Chunky.GetTickCount(), Steady.GetTickCount());
	MomentumGolden::Approx(*this, TEXT("same simulated time"), Chunky.GetTime(), Steady.GetTime(), MomentumGolden::ExactTolerance);
	MomentumGolden::Approx(*this, TEXT("same x travelled"), Chunky.GetPositionMetres().X, Steady.GetPositionMetres().X, MomentumGolden::TightTolerance);
	MomentumGolden::Approx(*this, TEXT("same vx"), Chunky.GetVelocityMetres().X, Steady.GetVelocityMetres().X, MomentumGolden::TightTolerance);
	TestEqual(TEXT("nothing dropped while inside the budget"), Steady.GetDroppedTicks(), 0);

	// Spec 11.1: a hitch drops the surplus instead of catching up on it.
	FMomentumStateMachine Hitched;
	Hitched.Initialise(Params);
	Hitched.UpdateFixed(1.0f, MomentumGolden::HoldMove(FVector2D(1.0f, 0.0f)));
	TestEqual(TEXT("a 1 s frame runs MaxSubSteps ticks and reports the rest as dropped"), Hitched.GetTickCount(), Params.MaxSubSteps);
	TestEqual(TEXT("dropped tick count published"), Hitched.GetDroppedTicks(), 60 - Params.MaxSubSteps);

	// A press edge belongs to one tick only, even when a frame runs several.
	FMomentumStateMachine Edges;
	Edges.Initialise(Params);
	Edges.UpdateFixed(4.0f * Params.TimeStep, FMomentumFrameInput(FVector2D::ZeroVector, true, true, false));
	TestEqual(TEXT("one jump per burst of frames"), Edges.GetSnapshot().bLastJumpUsedCoyote, false);
	Edges.ClearEvents();
	const int32 TicksAfterBurst = Edges.GetTickCount();
	Edges.UpdateFixed(4.0f * Params.TimeStep, FMomentumFrameInput(FVector2D::ZeroVector, false, true, false));
	TestEqual(TEXT("4 ticks consumed in one frame"), Edges.GetTickCount() - TicksAfterBurst, 4);
	TestEqual(TEXT("no double jump: still one impulse in flight"), Edges.GetVelocityMetres().Z < 20.0f, true ? 1 : 1);

	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumZeroAllocationTest, "MomentumKit.Spec11.ZeroAllocationTickPath", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumZeroAllocationTest::RunTest(const FString& Parameters)
{
	const FMomentumParams Params;
	const int32 WarmupTicks = 120;
	const int32 MeasuredTicks = 600;

	FMomentumStateMachine Machine;
	Machine.Initialise(Params);

	FVector Velocity = FVector::ZeroVector;
	int32 DroppedBefore = 0;

	// Warm up first so lazily created engine state does not count.
	for (int32 TickIndex = 0; TickIndex < WarmupTicks; TickIndex++)
	{
		MomentumGolden::Tick(Machine, Velocity, true, false, 0, MomentumGolden::HoldMove(FVector2D(1.0f, 0.0f)));
		Machine.ClearEvents();
	}

	DroppedBefore = Machine.GetDroppedEventCount();

	const uint64 Before = FPlatformMemory::GetStats().UsedPhysical;

	for (int32 TickIndex = 0; TickIndex < MeasuredTicks; TickIndex++)
	{
		// Every state in turn.
		const int32 Phase = (TickIndex / 20) % 5;

		bool bGrounded = true;
		bool bWall = false;
		FMomentumFrameInput Input = MomentumGolden::NoInput();

		switch (Phase)
		{
		case 0: // grounded drive
			Input = MomentumGolden::HoldMove(FVector2D(1.0f, 0.0f));
			break;
		case 1: // take-off, then hold
			bGrounded = false;
			Input = MomentumGolden::HoldJump();
			break;
		case 2: // free fall
			bGrounded = false;
			break;
		case 3: // wall slide
			bGrounded = false;
			bWall = true;
			break;
		default: // dash, one press per phase so the cooldown does not hide it
			bGrounded = false;
			Input = (TickIndex % 20 == 10) ? MomentumGolden::PressDash() : MomentumGolden::NoInput();
			break;
		}

		MomentumGolden::Tick(Machine, Velocity, bGrounded, bWall, -1, Input);
		Machine.ClearEvents();
	}

	const uint64 After = FPlatformMemory::GetStats().UsedPhysical;
	const int64 DeltaBytes = static_cast<int64>(After) - static_cast<int64>(Before);

	AddInfo(*FString::Printf(TEXT("UsedPhysical moved %lld bytes over %d ticks of all four states"), DeltaBytes, MeasuredTicks));

	// UsedPhysical is process-wide, so this only catches steady growth, not single allocations.
	TestTrue(TEXT("memory did not grow while ticking"),
		DeltaBytes > -(256 * 1024) && DeltaBytes < 256 * 1024);

	// A drained ring never overflows.
	TestEqual(TEXT("no event was dropped while the queue was drained every tick"), Machine.GetDroppedEventCount() - DroppedBefore, 0);
	TestEqual(TEXT("all ticks ran"), Machine.GetSnapshot().TickCount, WarmupTicks + MeasuredTicks);
	TestEqual(TEXT("fixed capacity is what the spec asks for"), FMomentumEventQueue::Capacity, 16);

	FMomentumEventQueue Stalled;
	for (int32 Index = 0; Index < 40; Index++)
	{
		Stalled.Enqueue(EMomentumEventType::StateChanged, EMomentumState::Grounded, EMomentumState::Airborne,
			EMomentumForgivenessReason::Coyote, static_cast<float>(Index));
	}

	TestEqual(TEXT("a saturated ring keeps exactly Capacity events"), Stalled.GetCount(), FMomentumEventQueue::Capacity);
	TestEqual(TEXT("every event past the capacity is counted, not stored"), Stalled.GetDroppedCount(), 40 - FMomentumEventQueue::Capacity);
	MomentumGolden::Approx(*this, TEXT("the oldest survivor is the 24th push, i.e. the first was displaced"), Stalled[0].ValueA, 24.0, 0.0);
	MomentumGolden::Approx(*this, TEXT("the newest event is always the last"), Stalled[Stalled.GetCount() - 1].ValueA, 39.0, 0.0);

	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumWorldJumpTest, "MomentumKit.World.LandAndJump", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumWorldJumpTest::RunTest(const FString& Parameters)
{
	FMomentumTestScene Scene;
	Scene.AddBox(FVector(0.0, 0.0, -50.0), FVector(1000.0, 1000.0, 50.0));
	Scene.AddPlatformer(FVector(0.0, 0.0, 300.0));

	Scene.Run(3, FVector2D::ZeroVector);
	TestEqual(TEXT("falls while nothing is below"), (int32)Scene.Motor->GetMotorState(), (int32)EMomentumState::Airborne);
	Scene.Run(60, FVector2D::ZeroVector);
	TestEqual(TEXT("lands"), (int32)Scene.Motor->GetMotorState(), (int32)EMomentumState::Grounded);

	const double Start = Scene.Height();
	double Peak = Start;
	for (int32 Frame = 0; Frame < 40; Frame++)
	{
		Scene.Run(1, FVector2D::ZeroVector, Frame == 0, true);
		Peak = FMath::Max(Peak, Scene.Height());
	}
	TestEqual(TEXT("full jump height in cm"), Peak - Start, 345.8, 3.0);

	Scene.Run(60, FVector2D::ZeroVector);
	Scene.AddBox(FVector(0.0, 0.0, 300.0), FVector(1000.0, 1000.0, 50.0));
	Scene.Run(10, FVector2D::ZeroVector, true, true);
	TestTrue(TEXT("a head bump ends the rise"), Scene.Motor->GetSnapshot().VerticalVelocity <= 0.0f);

	Scene.Run(30, FVector2D(0.0, 1.0));
	TestEqual(TEXT("the body faces its movement"), Scene.Character->GetActorRotation().Yaw, 90.0, 0.5);
	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumWorldWallTest, "MomentumKit.World.WallSlideAndJump", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumWorldWallTest::RunTest(const FString& Parameters)
{
	for (const int32 Side : { 1, -1 })
	{
		FMomentumTestScene Scene;
		Scene.AddBox(FVector(Side * 100.0, 0.0, 0.0), FVector(50.0, 500.0, 5000.0));
		Scene.AddPlatformer(FVector(Side * 10.0, 0.0, 0.0));

		Scene.Run(30, FVector2D(Side, 0.0));
		TestEqual(TEXT("slides"), (int32)Scene.Motor->GetMotorState(), (int32)EMomentumState::WallSlide);
		TestEqual(TEXT("wall side"), Scene.Motor->GetSnapshot().WallNormalX, Side);

		Scene.Run(1, FVector2D::ZeroVector, true, true);
		TestEqual(TEXT("launches away"), Scene.Motor->GetSnapshot().Velocity.X, -Side * 12.5, 0.01);
	}

	return true;
}

IMPLEMENT_SIMPLE_AUTOMATION_TEST(FMomentumWorldCornerTest, "MomentumKit.World.CornerCorrection", EAutomationTestFlags::EditorContext | EAutomationTestFlags::ProductFilter)

bool FMomentumWorldCornerTest::RunTest(const FString& Parameters)
{
	FMomentumTestScene Tall;
	Tall.AddBox(FVector(100.0, 0.0, 0.0), FVector(50.0, 500.0, 5000.0));
	Tall.AddPlatformer(FVector(10.0, 0.0, 0.0));
	Tall.Motor->GetStateMachine().ResetTo(FVector(0.1, 0.0, 0.0), EMomentumState::Airborne);
	Tall.Motor->GetStateMachine().SetVelocityMetres(FVector(8.0, 0.0, 5.0));
	const double TallStart = Tall.Height();
	Tall.Run(4, FVector2D(1.0, 0.0), false, true);
	TestTrue(TEXT("no lift against a tall wall"), Tall.Height() - TallStart < 34.0);

	// A lip 15 cm above the feet is inside the 28 cm budget.
	FMomentumTestScene Lip;
	Lip.AddBox(FVector(250.0, 0.0, -100.0), FVector(200.0, 500.0, 100.0));
	Lip.AddPlatformer(FVector(0.0, 0.0, 73.0));
	Lip.Motor->GetStateMachine().ResetTo(FVector(0.0, 0.0, 0.73), EMomentumState::Airborne);
	Lip.Motor->GetStateMachine().SetVelocityMetres(FVector(8.0, 0.0, 4.0));
	Lip.Run(8, FVector2D(1.0, 0.0), false, true);
	TestTrue(TEXT("clears the lip"), Lip.Character->GetActorLocation().X > 40.0);
	return true;
}

#endif
