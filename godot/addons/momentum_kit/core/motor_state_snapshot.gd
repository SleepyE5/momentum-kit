class_name MomentumStateSnapshot
extends RefCounted
## State of the simulation after a tick. One instance is reused, so read it and do not keep it.

var state: int = 0  # MomentumStateMachine.GROUNDED
var planar_velocity: Vector2 = Vector2.ZERO
var vertical_velocity: float = 0.0
## Planar speed plus absolute vertical speed.
var speed: float = 0.0

var remaining_coyote_time: float = 0.0
var remaining_jump_buffer_time: float = 0.0
var remaining_dash_cooldown: float = 0.0
var remaining_wall_stick_time: float = 0.0
var remaining_wall_jump_lockout: float = 0.0
var air_dashes_remaining: int = 0
var air_jumps_remaining: int = 0

var is_at_jump_apex: bool = false
var is_grounded: bool = false
var wall_normal_x: int = 0

## Set by the last jump, cleared by the next.
var last_jump_used_coyote: bool = false
## Set by the last jump, cleared by the next.
var last_jump_used_buffer: bool = false

var time_in_state: float = 0.0
var time: float = 0.0
var tick_count: int = 0

## Ticks skipped because the frame was longer than `max_sub_steps`.
var dropped_ticks: int = 0
var dropped_event_count: int = 0

func vertical_speed() -> float:
	return vertical_velocity

func planar_speed() -> float:
	return planar_velocity.length()
