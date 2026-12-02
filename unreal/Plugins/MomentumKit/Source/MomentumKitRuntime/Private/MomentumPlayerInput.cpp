// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#include "MomentumPlayerInput.h"

#include "Components/InputComponent.h"
#include "GameFramework/Character.h"
#include "GameFramework/PlayerController.h"
#include "GameFramework/PlayerInput.h"

namespace
{
	// Pixels per second of mouse movement that a fully tilted stick stands for.
	constexpr float StickLookSpeed = 900.0f;
	constexpr float StickDeadzone = 0.2f;

	float KeyAxis(const APlayerController& Controller, const FKey& Positive, const FKey& PositiveAlt, const FKey& Negative, const FKey& NegativeAlt)
	{
		const bool bPositive = Controller.IsInputKeyDown(Positive) || Controller.IsInputKeyDown(PositiveAlt);
		const bool bNegative = Controller.IsInputKeyDown(Negative) || Controller.IsInputKeyDown(NegativeAlt);
		return (bPositive ? 1.0f : 0.0f) - (bNegative ? 1.0f : 0.0f);
	}

	FVector2D Stick(const APlayerController& Controller, const FKey& X, const FKey& Y)
	{
		const FVector2D Value(Controller.GetInputAnalogKeyState(X), Controller.GetInputAnalogKeyState(Y));
		return Value.Size() > StickDeadzone ? Value : FVector2D::ZeroVector;
	}
}

float MomentumPlayerInput::BoundAxis(const ACharacter& Character, FName Axis)
{
	if (Character.InputComponent)
	{
		for (const FInputAxisBinding& Binding : Character.InputComponent->AxisBindings)
		{
			if (Binding.AxisName == Axis)
			{
				return FMath::Clamp(Binding.AxisValue, -1.0f, 1.0f);
			}
		}
	}

	return 0.0f;
}

FVector2D MomentumPlayerInput::Move(const APlayerController& Controller)
{
	const FVector2D Keys(
		KeyAxis(Controller, EKeys::D, EKeys::Right, EKeys::A, EKeys::Left),
		KeyAxis(Controller, EKeys::W, EKeys::Up, EKeys::S, EKeys::Down));

	return Keys.IsZero() ? Stick(Controller, EKeys::Gamepad_LeftX, EKeys::Gamepad_LeftY) : Keys;
}

FVector2D MomentumPlayerInput::Look(const APlayerController& Controller, float DeltaTime)
{
	FVector2D Look = Stick(Controller, EKeys::Gamepad_RightX, EKeys::Gamepad_RightY) * StickLookSpeed * DeltaTime;
	if (Controller.PlayerInput)
	{
		Look.X += Controller.PlayerInput->GetRawKeyValue(EKeys::MouseX);
		Look.Y += Controller.PlayerInput->GetRawKeyValue(EKeys::MouseY);
	}

	return Look;
}
