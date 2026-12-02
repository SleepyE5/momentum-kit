// Copyright Enrico Sgiarovello. Licensed under the MIT license.

#pragma once

#include "CoreMinimal.h"

class ACharacter;
class APlayerController;

/** Keyboard, mouse and gamepad input for the motors. */
namespace MomentumPlayerInput
{
	/** Value of a legacy axis, or zero if nothing bound it. */
	MOMENTUMKITRUNTIME_API float BoundAxis(const ACharacter& Character, FName Axis);

	/** X right, Y forward, from WASD, the arrow keys or the left stick. */
	MOMENTUMKITRUNTIME_API FVector2D Move(const APlayerController& Controller);

	/** Mouse pixels this frame, right and up positive, plus the right stick. */
	MOMENTUMKITRUNTIME_API FVector2D Look(const APlayerController& Controller, float DeltaTime);
}
