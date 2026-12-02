class_name MomentumLocomotionMath
extends RefCounted
## Movement maths shared by the first-person, third-person and top-down motors.

## Moves `current` toward `target` by at most `max_delta` without overshooting.
static func approach(current: float, target: float, max_delta: float) -> float:
	return move_toward(current, target, max_delta)


## Accelerates toward a desired velocity, with separate rates for speeding up, slowing down and turning
## around.
static func drive(current: Vector2, desired: Vector2, acceleration: float, deceleration: float,
		turn_acceleration: float, delta: float) -> Vector2:
	var diff := desired - current
	if diff.length_squared() < 1e-12:
		return current

	var rate: float
	var opposing := current.dot(desired) < 0.0
	if desired.length_squared() < current.length_squared():
		rate = turn_acceleration if opposing else deceleration
	else:
		rate = turn_acceleration if opposing else acceleration

	return current + diff.normalized() * minf(diff.length(), rate * delta)


static func clamp_to_circle(velocity: Vector2, max_speed: float) -> Vector2:
	return velocity.limit_length(max_speed)


## One gravity step, capped at `max_fall_speed`. Apply the result to position afterwards.
static func apply_gravity(vertical_velocity: float, gravity_magnitude: float, delta: float,
		max_fall_speed: float) -> float:
	return maxf(vertical_velocity - gravity_magnitude * delta, -absf(max_fall_speed))


## Maps stick input onto the ground plane. The basis is flattened so looking at the floor does not slow you
## down. Returns (world X, world Z).
static func basis_move(forward: Vector3, right: Vector3, input: Vector2) -> Vector2:
	var flat_forward := Vector3(forward.x, 0.0, forward.z)
	var flat_right := Vector3(right.x, 0.0, right.z)

	if flat_forward.length_squared() < 1e-6:
		flat_forward = Vector3(0.0, 0.0, -1.0)
	if flat_right.length_squared() < 1e-6:
		flat_right = Vector3(1.0, 0.0, 0.0)

	var direction := flat_forward.normalized() * input.y + flat_right.normalized() * input.x
	return Vector2(direction.x, direction.z).limit_length(1.0)


## Turns toward an angle the short way round. A rate of zero freezes the angle.
static func turn_toward(current_degrees: float, target_degrees: float, max_degrees_per_second: float,
		delta: float) -> float:
	var difference := fposmod(target_degrees - current_degrees, 360.0)
	if difference > 180.0:
		difference -= 360.0
	var step := clampf(difference, -max_degrees_per_second * delta, max_degrees_per_second * delta)
	return wrapf(current_degrees + step, -180.0, 180.0)


## Radial deadzone, rescaled so full tilt still reads as 1.
static func with_deadzone(raw: Vector2, deadzone: float) -> Vector2:
	var magnitude := raw.length()
	if magnitude <= deadzone:
		return Vector2.ZERO

	return raw / magnitude * clampf((magnitude - deadzone) / maxf(1e-6, 1.0 - deadzone), 0.0, 1.0)


static func has_intent(input: Vector2, deadzone: float) -> bool:
	return input.length_squared() > deadzone * deadzone
