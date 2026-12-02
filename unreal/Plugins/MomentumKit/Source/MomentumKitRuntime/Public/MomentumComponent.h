// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"
#include "Components/ActorComponent.h"
#include "MomentumCharacterSurface.h"
#include "MomentumConfig.h"
#include "MomentumStateMachine.h"
#include "MomentumComponent.generated.h"


DECLARE_DYNAMIC_MULTICAST_DELEGATE(FOnMomentumJumped);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnMomentumLanded, float, ImpactSpeed);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnMomentumWallJumped, int32, WallNormalX);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnMomentumDashEnded, float, SpeedKept);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnMomentumDashStarted, const FVector2D&, Direction);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_TwoParams(FOnMomentumStateChanged, EMomentumState, OldState, EMomentumState, NewState);
DECLARE_DYNAMIC_MULTICAST_DELEGATE_OneParam(FOnMomentumForgiveness, EMomentumForgivenessReason, Reason);

/** Add to an ACharacter. Takes over movement from CharacterMovementComponent and runs the platformer simulation. */
UCLASS(ClassGroup = (Movement), meta = (BlueprintSpawnableComponent), hidecategories = (Object, Activation, "Component Tick"))
class MOMENTUMKITRUNTIME_API UMomentumComponent : public UActorComponent
{
	GENERATED_BODY()

public:
	UMomentumComponent();

	virtual void BeginPlay() override;
	virtual void EndPlay(const EEndPlayReason::Type EndPlayReason) override;
	virtual void TickComponent(float DeltaTime, ELevelTick TickType, FActorComponentTickFunction* ThisTickFunction) override;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit", meta = (AllowPrivateAccess = "false"))
	UMomentumConfig* Config = nullptr;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Debug")
	bool bDrawDebug = false;

	/** Ignore the player controller and use SetExternalInput instead. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input")
	bool bUseExternalInput = false;

	/** Axis names bound in the pawn's SetupPlayerInputComponent. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	FName MoveXAxisName = TEXT("MoveRight");

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	FName MoveYAxisName = TEXT("MoveForward");

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	FKey JumpKey = EKeys::SpaceBar;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	FKey DashKey = EKeys::LeftShift;

	/** Read WASD, the arrow keys and the gamepad when the axes above are not bound. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	bool bUseBuiltInKeys = true;

	/** Movement follows the control rotation instead of the world axes. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	bool bCameraRelativeInput = false;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	FKey JumpButton = EKeys::Gamepad_FaceButton_Bottom;

	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Input", meta = (EditCondition = "!bUseExternalInput"))
	FKey DashButton = EKeys::Gamepad_FaceButton_Left;

	/** Turn the actor toward its velocity. Clear bUseControllerRotationYaw on the character when using this. */
	UPROPERTY(EditAnywhere, BlueprintReadWrite, Category = "Momentum Kit|Motion")
	bool bFaceMovementDirection = true;

	// Events, broadcast after the tick that caused them.

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumJumped OnJumped;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumJumped OnAirJumped;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumLanded OnLanded;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumWallJumped OnWallJumped;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumDashStarted OnDashStarted;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumDashEnded OnDashEnded;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumStateChanged OnMotorStateChanged;

	UPROPERTY(BlueprintAssignable, Category = "Momentum Kit|Events")
	FOnMomentumForgiveness OnForgivenessTriggered;

	/** Only read when bUseExternalInput is true. Press flags are consumed by the next frame. */
	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void SetExternalInput(const FMomentumFrameInput& NewInput);

	/** Metres per second. */
	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	FMomentumStateSnapshot GetSnapshot() const { return Machine.GetSnapshot(); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	EMomentumState GetMotorState() const { return Machine.GetState(); }

	/** Centimetres per second. */
	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	FVector GetVelocityCm() const { return Machine.GetVelocityMetres() * GetUnitsPerMeter(); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	float GetVerticalSpeedCm() const { return Machine.GetSnapshot().VerticalVelocity * GetUnitsPerMeter(); }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	bool IsMotorGrounded() const { return Machine.GetSnapshot().bIsGrounded; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	bool IsAtJumpApex() const { return Machine.GetSnapshot().bIsAtJumpApex; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	int32 GetAirDashesRemaining() const { return Machine.GetSnapshot().AirDashesRemaining; }

	UFUNCTION(BlueprintPure, Category = "Momentum Kit")
	float GetUnitsPerMeter() const;

	/** Respawn at the current location. Velocity in cm/s. */
	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void ResetMotor(const FVector& InVelocityCm = FVector::ZeroVector);

	/** Move to a location in world units and start over there. Fires no events. */
	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void RespawnAt(const FVector& Location);

	/** Switch to another config without resetting velocity, timers or state. */
	UFUNCTION(BlueprintCallable, Category = "Momentum Kit")
	void ApplyConfig(UMomentumConfig* NewConfig);

	const FMomentumParams& GetParams() const { return Params; }

	FMomentumStateMachine& GetStateMachine() { return Machine; }

private:
	FMomentumFrameInput BuildTickInput();
	void BroadcastPendingEvents();
	void FaceMovementDirection();
	void DrawDebugPass(float DeltaTime);

	FMomentumStateMachine Machine;
	FMomentumCharacterSurface Surface;
	FMomentumParams Params;

	UPROPERTY(Transient)
	UMomentumConfig* OwnedConfig = nullptr;

	FMomentumFrameInput ExternalInput = FMomentumFrameInput::Neutral();
	bool bPreviousJumpDown = false;
	bool bPreviousDashDown = false;

	float DebugLabelCountdown = 0.0f;

	UPROPERTY(BlueprintReadOnly, Category = "Momentum Kit|Internal", meta = (AllowPrivateAccess = "true"))
	FMomentumStateSnapshot LastSnapshot;
};
