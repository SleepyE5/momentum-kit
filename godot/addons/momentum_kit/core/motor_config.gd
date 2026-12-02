@tool
class_name MomentumConfig
extends Resource
## Every tunable of the platformer simulation. Defaults come from docs/movement-math-spec.md section 3.

# Defaults
const D_MAX_SPEED := 11.0
const D_GROUND_ACCELERATION := 95.0
const D_GROUND_DECELERATION := 110.0
const D_GROUND_TURN_ACCELERATION := 150.0
const D_AIR_ACCELERATION := 65.0
const D_AIR_DECELERATION := 45.0
const D_AIR_TURN_ACCELERATION := 85.0

const D_JUMP_HEIGHT := 3.6
const D_TIME_TO_JUMP_APEX := 0.36
const D_FALL_GRAVITY_MULTIPLIER := 1.65
const D_JUMP_CUT_GRAVITY_MULTIPLIER := 2.8
const D_MAX_FALL_SPEED := 24.0
const D_MAX_AIR_JUMPS := 0

const D_APEX_VELOCITY_THRESHOLD := 2.2
const D_APEX_GRAVITY_MULTIPLIER := 0.45
const D_APEX_SPEED_BONUS := 1.15

const D_COYOTE_TIME := 0.12
const D_JUMP_BUFFER_TIME := 0.14
const D_CORNER_CORRECTION_DISTANCE := 0.28
const D_WALL_STICK_TIME := 0.10
const D_LAND_EVENT_THRESHOLD := 1.0

const D_ENABLE_WALL_MECHANICS := true
const D_WALL_SLIDE_MAX_SPEED := 3.2
const D_WALL_SLIDE_ACCELERATION := 25.0
const D_WALL_JUMP_VELOCITY := Vector2(12.5, 15.5)
const D_WALL_JUMP_CONTROL_LOCK_TIME := 0.14

const D_ENABLE_DASH := true
const D_ALLOW_DIAGONAL_DASH := true
const D_DASH_SPEED := 24.0
const D_DASH_DURATION := 0.16
const D_DASH_COOLDOWN := 0.25
const D_MAX_AIR_DASHES := 1
const D_DASH_END_MOMENTUM_MULTIPLIER := 0.55

const D_TIME_STEP := 1.0 / 60.0
const D_MAX_SUB_STEPS := 4
const D_UNITS_PER_METER := 1.0
const D_SKIN_WIDTH := 0.01
const D_MAX_DEPENETRATION_DEPTH := 0.2
const D_INPUT_DEADZONE := 0.01

@export_group("Run")
@export var max_speed: float = D_MAX_SPEED
@export var ground_acceleration: float = D_GROUND_ACCELERATION
@export var ground_deceleration: float = D_GROUND_DECELERATION
@export var ground_turn_acceleration: float = D_GROUND_TURN_ACCELERATION
@export var air_acceleration: float = D_AIR_ACCELERATION
@export var air_deceleration: float = D_AIR_DECELERATION
@export var air_turn_acceleration: float = D_AIR_TURN_ACCELERATION

@export_group("Jump & Gravity")
@export_range(0.05, 12.0) var jump_height: float = D_JUMP_HEIGHT
@export_range(0.05, 2.0) var time_to_jump_apex: float = D_TIME_TO_JUMP_APEX
@export_range(0.5, 4.0) var fall_gravity_multiplier: float = D_FALL_GRAVITY_MULTIPLIER
@export_range(1.0, 6.0) var jump_cut_gravity_multiplier: float = D_JUMP_CUT_GRAVITY_MULTIPLIER
@export_range(1.0, 100.0) var max_fall_speed: float = D_MAX_FALL_SPEED
## Extra jumps before landing. 1 is a double jump.
@export_range(0, 4) var max_air_jumps: int = D_MAX_AIR_JUMPS

@export_group("Apex Hang")
@export_range(0.0, 10.0) var apex_velocity_threshold: float = D_APEX_VELOCITY_THRESHOLD
@export_range(0.1, 1.0) var apex_gravity_multiplier: float = D_APEX_GRAVITY_MULTIPLIER
@export_range(1.0, 1.5) var apex_speed_bonus: float = D_APEX_SPEED_BONUS

@export_group("Forgiveness")
@export_range(0.0, 0.5) var coyote_time: float = D_COYOTE_TIME
@export_range(0.0, 0.5) var jump_buffer_time: float = D_JUMP_BUFFER_TIME
@export_range(0.0, 1.0) var corner_correction_distance: float = D_CORNER_CORRECTION_DISTANCE
@export_range(0.0, 0.5) var wall_stick_time: float = D_WALL_STICK_TIME
@export_range(0.0, 10.0) var land_event_threshold: float = D_LAND_EVENT_THRESHOLD

@export_group("Wall Slide & Wall Jump")
@export var enable_wall_mechanics: bool = D_ENABLE_WALL_MECHANICS
@export_range(0.1, 20.0) var wall_slide_max_speed: float = D_WALL_SLIDE_MAX_SPEED
@export_range(0.1, 200.0) var wall_slide_acceleration: float = D_WALL_SLIDE_ACCELERATION
@export var wall_jump_velocity: Vector2 = D_WALL_JUMP_VELOCITY
@export_range(0.0, 0.5) var wall_jump_control_lock_time: float = D_WALL_JUMP_CONTROL_LOCK_TIME

@export_group("Dash")
@export var enable_dash: bool = D_ENABLE_DASH
@export var allow_diagonal_dash: bool = D_ALLOW_DIAGONAL_DASH
@export_range(1.0, 100.0) var dash_speed: float = D_DASH_SPEED
@export_range(0.02, 1.0) var dash_duration: float = D_DASH_DURATION
@export_range(0.0, 2.0) var dash_cooldown: float = D_DASH_COOLDOWN
@export_range(0, 4) var max_air_dashes: int = D_MAX_AIR_DASHES
@export_range(0.0, 1.0) var dash_end_momentum_multiplier: float = D_DASH_END_MOMENTUM_MULTIPLIER

@export_group("Simulation")
@export_range(0.00416667, 0.0666667) var time_step: float = D_TIME_STEP
@export_range(1, 8) var max_sub_steps: int = D_MAX_SUB_STEPS
@export_range(1.0, 1000.0) var units_per_meter: float = D_UNITS_PER_METER
@export_range(0.0, 0.1) var skin_width: float = D_SKIN_WIDTH
@export_range(0.0, 1.0) var max_depenetration_depth: float = D_MAX_DEPENETRATION_DEPTH
@export_range(0.0, 0.2) var input_deadzone: float = D_INPUT_DEADZONE

func base_gravity_magnitude() -> float:
	return (2.0 * jump_height) / (time_to_jump_apex * time_to_jump_apex)

func initial_jump_velocity() -> float:
	return base_gravity_magnitude() * time_to_jump_apex

func rise_gravity() -> float:
	return base_gravity_magnitude()

func fall_gravity() -> float:
	return base_gravity_magnitude() * fall_gravity_multiplier

func cut_gravity() -> float:
	return base_gravity_magnitude() * jump_cut_gravity_multiplier

func apex_gravity() -> float:
	return base_gravity_magnitude() * apex_gravity_multiplier

## Height of the continuous arc. The simulated apex is slightly lower (spec 5.3).
func jump_apex_height() -> float:
	return jump_height

func time_to_fall_from_apex() -> float:
	return time_to_jump_apex / sqrt(fall_gravity_multiplier)

func dash_end_velocity() -> float:
	return dash_speed * dash_end_momentum_multiplier

func coyote_time_in_ticks() -> int:
	return int(floor(coyote_time / time_step + 0.0001))

func jump_buffer_time_in_ticks() -> int:
	return int(floor(jump_buffer_time / time_step + 0.0001))

func duplicate_config() -> MomentumConfig:
	var copy: MomentumConfig = duplicate() as MomentumConfig
	if copy == null:
		copy = MomentumConfig.new()
		copy.reset_to_defaults()
	return copy

func reset_to_defaults() -> void:
	max_speed = D_MAX_SPEED
	ground_acceleration = D_GROUND_ACCELERATION
	ground_deceleration = D_GROUND_DECELERATION
	ground_turn_acceleration = D_GROUND_TURN_ACCELERATION
	air_acceleration = D_AIR_ACCELERATION
	air_deceleration = D_AIR_DECELERATION
	air_turn_acceleration = D_AIR_TURN_ACCELERATION

	jump_height = D_JUMP_HEIGHT
	time_to_jump_apex = D_TIME_TO_JUMP_APEX
	fall_gravity_multiplier = D_FALL_GRAVITY_MULTIPLIER
	jump_cut_gravity_multiplier = D_JUMP_CUT_GRAVITY_MULTIPLIER
	max_fall_speed = D_MAX_FALL_SPEED
	max_air_jumps = D_MAX_AIR_JUMPS

	apex_velocity_threshold = D_APEX_VELOCITY_THRESHOLD
	apex_gravity_multiplier = D_APEX_GRAVITY_MULTIPLIER
	apex_speed_bonus = D_APEX_SPEED_BONUS

	coyote_time = D_COYOTE_TIME
	jump_buffer_time = D_JUMP_BUFFER_TIME
	corner_correction_distance = D_CORNER_CORRECTION_DISTANCE
	wall_stick_time = D_WALL_STICK_TIME
	land_event_threshold = D_LAND_EVENT_THRESHOLD

	enable_wall_mechanics = D_ENABLE_WALL_MECHANICS
	wall_slide_max_speed = D_WALL_SLIDE_MAX_SPEED
	wall_slide_acceleration = D_WALL_SLIDE_ACCELERATION
	wall_jump_velocity = D_WALL_JUMP_VELOCITY
	wall_jump_control_lock_time = D_WALL_JUMP_CONTROL_LOCK_TIME

	enable_dash = D_ENABLE_DASH
	allow_diagonal_dash = D_ALLOW_DIAGONAL_DASH
	dash_speed = D_DASH_SPEED
	dash_duration = D_DASH_DURATION
	dash_cooldown = D_DASH_COOLDOWN
	max_air_dashes = D_MAX_AIR_DASHES
	dash_end_momentum_multiplier = D_DASH_END_MOMENTUM_MULTIPLIER

	time_step = D_TIME_STEP
	max_sub_steps = D_MAX_SUB_STEPS
	units_per_meter = D_UNITS_PER_METER
	skin_width = D_SKIN_WIDTH
	max_depenetration_depth = D_MAX_DEPENETRATION_DEPTH
	input_deadzone = D_INPUT_DEADZONE

## A config with the default values.
static func create_default() -> MomentumConfig:
	var cfg := MomentumConfig.new()
	cfg.resource_name = "MomentumConfig_Default"
	cfg.reset_to_defaults()
	cfg.clamp_fields()
	return cfg


## Keeps values set from script inside the ranges the formulas need.
func clamp_fields() -> void:
	time_to_jump_apex = max(0.05, time_to_jump_apex)
	jump_height = max(0.05, jump_height)
	time_step = max(1.0 / 240.0, time_step)
	max_sub_steps = max(1, max_sub_steps)
	max_speed = max(0.1, max_speed)
	max_fall_speed = max(1.0, max_fall_speed)
	dash_speed = max(1.0, dash_speed)
	dash_duration = max(0.02, dash_duration)
	max_air_dashes = clampi(max_air_dashes, 0, 4)
	max_air_jumps = clampi(max_air_jumps, 0, 4)
	apex_velocity_threshold = max(0.0, apex_velocity_threshold)
	units_per_meter = max(1.0, units_per_meter)
