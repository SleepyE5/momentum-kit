class_name MomentumTopDownMotor3D
extends CharacterBody3D
## 3D top-down movement with `move_and_slide`, optional gravity and direction snapping.

enum MovementBasis { WORLD, CAMERA_RELATIVE }
enum FacingMode { NONE, FACE_MOVEMENT, FACE_TARGET }

@export_group("Speeds (metres per second)")
@export var move_speed: float = 4.2
@export var sprint_multiplier: float = 1.5

@export_group("Responsiveness")
@export var acceleration: float = 18.0
@export var deceleration: float = 20.0
@export var turn_acceleration: float = 30.0
@export_range(0.0, 0.5) var input_deadzone: float = 0.05

@export_group("Direction")
@export var movement_basis: MovementBasis = MovementBasis.WORLD
## Round the heading to the nearest 45 degrees.
@export var snap_to_eight_directions: bool = false
## With the option above, round to 90 degrees instead.
@export var snap_to_four_directions: bool = false

@export_group("Rotation")
@export var facing_mode: FacingMode = FacingMode.FACE_MOVEMENT
## Zero freezes the facing; a very large value snaps it.
@export var turn_degrees_per_second: float = 540.0
@export var aim_target: Node3D = null
## 0 for a model that faces -Z.
@export var art_forward_offset: float = 0.0

@export_group("Vertical")
## Turn off for a body that never leaves the floor.
@export var use_gravity: bool = true
@export var gravity: float = 24.0
@export var max_fall_speed: float = 40.0

@export_group("Input")
@export var use_builtin_input: bool = true
@export var move_left_action: StringName = &"move_left"
@export var move_right_action: StringName = &"move_right"
@export var move_up_action: StringName = &"move_up"
@export var move_down_action: StringName = &"move_down"
@export var sprint_action: StringName = &"sprint"

signal landed(impact_speed: float)

## World XZ, metres per second.
var planar_velocity: Vector2 = Vector2.ZERO
var vertical_velocity: float = 0.0
## 0 is -Z, positive turns left.
var angle_degrees: float = 0.0

var _grounded: bool = false
var _external_move: Vector2 = Vector2.ZERO
var _external_sprint: bool = false
var _external_pending: bool = false


func _ready() -> void:
	angle_degrees = rad_to_deg(rotation.y)


func _physics_process(delta: float) -> void:
	var move: Vector2
	var sprint: bool

	if use_builtin_input and not _external_pending:
		move = Input.get_vector(move_left_action, move_right_action, move_up_action, move_down_action)
		sprint = sprint_action != &"" and Input.is_action_pressed(sprint_action)
	else:
		move = _external_move
		sprint = _external_sprint
		_external_pending = false

	simulate(delta, move, sprint, _grounded)
	move_and_slide()
	if is_on_floor() and not _grounded and vertical_velocity < -1.0:
		landed.emit(-vertical_velocity)
	_grounded = is_on_floor()
	if facing_mode != FacingMode.NONE:
		rotation.y = deg_to_rad(angle_degrees)


## Advances velocity and facing without touching physics. Tests call this directly.
func simulate(delta: float, raw_move: Vector2, sprint: bool, grounded: bool) -> void:
	var input := MomentumLocomotionMath.with_deadzone(raw_move, input_deadzone)
	var desired := _desired_direction(input) * (move_speed * (sprint_multiplier if sprint else 1.0))

	planar_velocity = MomentumLocomotionMath.drive(planar_velocity, desired, acceleration, deceleration,
		turn_acceleration, delta)

	_rotate(desired, delta)
	_apply_vertical(delta, grounded)

	velocity = Vector3(planar_velocity.x, vertical_velocity, planar_velocity.y)


func teleport(to: Vector3) -> void:
	global_position = to
	velocity = Vector3.ZERO
	planar_velocity = Vector2.ZERO
	vertical_velocity = 0.0


func set_external_input(move: Vector2, sprint_held: bool = false) -> void:
	_external_move = move
	_external_sprint = sprint_held
	_external_pending = true


func horizontal_speed() -> float:
	return planar_velocity.length()


func grounded() -> bool:
	return _grounded


func is_moving() -> bool:
	return MomentumLocomotionMath.has_intent(planar_velocity, 0.02)


## Speed as a fraction of the sprint speed, for a blend tree.
func speed_fraction() -> float:
	var top := move_speed * sprint_multiplier
	return clampf(planar_velocity.length() / top, 0.0, 1.0) if top > 1e-5 else 0.0


func _apply_vertical(delta: float, grounded: bool) -> void:
	if use_gravity:
		vertical_velocity = MomentumLocomotionMath.apply_gravity(vertical_velocity, gravity, delta, max_fall_speed)
		if grounded and vertical_velocity < 0.0:
			# Keep a small downward push instead of saving up fall speed.
			vertical_velocity = -0.5
	else:
		# Still press into the floor, or is_on_floor never reads true.
		vertical_velocity = -0.5 if grounded else 0.0


func _desired_direction(input: Vector2) -> Vector2:
	var direction := input
	if movement_basis == MovementBasis.CAMERA_RELATIVE:
		var camera := get_viewport().get_camera_3d()
		if camera != null:
			# Stick up arrives as -Y; `basis_move` wants forward positive.
			var axes: Basis = camera.global_transform.basis
			direction = MomentumLocomotionMath.basis_move(-axes.z, axes.x, Vector2(input.x, -input.y))

	if snap_to_eight_directions and direction.length_squared() > 1e-6:
		# Snap the heading but keep the magnitude, so a half-tilted stick still walks.
		var step := 90.0 if snap_to_four_directions else 45.0
		var angle := rad_to_deg(atan2(direction.x, -direction.y))
		var snapped := roundf(angle / step) * step
		var unit := Vector2(sin(deg_to_rad(snapped)), -cos(deg_to_rad(snapped)))
		direction = unit * minf(1.0, direction.length())

	return direction


func _rotate(desired: Vector2, delta: float) -> void:
	if facing_mode == FacingMode.NONE:
		return

	var target := angle_degrees
	if facing_mode == FacingMode.FACE_TARGET and aim_target != null:
		var to_target := aim_target.global_position - global_position
		if Vector2(to_target.x, to_target.z).length_squared() > 1e-8:
			target = rad_to_deg(atan2(-to_target.x, -to_target.z))
	elif desired.length_squared() > 1e-4:
		target = rad_to_deg(atan2(-desired.x, -desired.y))
	else:
		return

	angle_degrees = MomentumLocomotionMath.turn_toward(angle_degrees, target - art_forward_offset,
		turn_degrees_per_second, delta)


func respawn(to: Vector3) -> void:
	teleport(to)
