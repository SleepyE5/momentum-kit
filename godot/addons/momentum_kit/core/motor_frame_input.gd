class_name MomentumFrameInput
extends RefCounted
## One tick of player input. One instance is reused every tick.

## In 3D this is (x, z). In 2D x drives the body and y only aims a dash, +Y up.
var move: Vector2 = Vector2.ZERO
## True only on the tick the key went down.
var jump_pressed: bool = false
var jump_held: bool = false
## True only on the tick the key went down.
var dash_pressed: bool = false

func set_state(p_move: Vector2, p_jump_pressed: bool, p_jump_held: bool, p_dash_pressed: bool) -> void:
	var magnitude: float = p_move.length()
	if magnitude > 1.0:
		p_move = p_move / magnitude
	move = p_move
	jump_pressed = p_jump_pressed
	jump_held = p_jump_held
	dash_pressed = p_dash_pressed

func clear() -> void:
	move = Vector2.ZERO
	jump_pressed = false
	jump_held = false
	dash_pressed = false

func deadzone(deadzone_value: float) -> void:
	if move.length_squared() <= deadzone_value * deadzone_value:
		move = Vector2.ZERO

static func neutral() -> MomentumFrameInput:
	return MomentumFrameInput.new()
