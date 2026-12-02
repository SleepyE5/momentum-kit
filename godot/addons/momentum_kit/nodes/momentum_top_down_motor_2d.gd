class_name MomentumTopDownMotor2D
extends CharacterBody2D
## 2D top-down movement with `move_and_slide`. Needs a CollisionShape2D child. Speeds are in metres, scaled by
## `units_per_meter`.

enum MovementBasis { WORLD, CAMERA_RELATIVE }
enum FacingMode { NONE, FACE_MOVEMENT, FACE_TARGET }

## Pixels per metre.
@export var units_per_meter: float = 100.0

@export_group("Speeds (metres per second)")
@export var move_speed: float = 4.5
@export var sprint_multiplier: float = 1.55

@export_group("Responsiveness")
@export var acceleration: float = 16.0
@export var deceleration: float = 18.0
## Used when the input points behind the body.
@export var turn_acceleration: float = 26.0
@export_range(0.0, 0.5) var input_deadzone: float = 0.05

@export_group("Rotation")
@export var facing_mode: FacingMode = FacingMode.FACE_MOVEMENT
## Zero freezes the facing; a very large value snaps it.
@export var turn_degrees_per_second: float = 720.0
## Used by FACE_TARGET.
@export var aim_target: Node2D = null
## 0 for art drawn facing right, -90 for art drawn facing up.
@export var art_forward_offset: float = 0.0

@export_group("Input")
## Turn off to drive the motor with `set_external_input`.
@export var use_builtin_input: bool = true
@export var move_left_action: StringName = &"move_left"
@export var move_right_action: StringName = &"move_right"
@export var move_up_action: StringName = &"move_up"
@export var move_down_action: StringName = &"move_down"
@export var sprint_action: StringName = &"sprint"
@export var movement_basis: MovementBasis = MovementBasis.WORLD
## Rotates the movement axes, in degrees clockwise. For isometric views.
@export_range(-180.0, 180.0) var basis_skew: float = 0.0

## Metres per second, Y down.
var planar_velocity: Vector2 = Vector2.ZERO
var angle_degrees: float = 0.0

var _external_move: Vector2 = Vector2.ZERO
var _external_sprint: bool = false
var _external_pending: bool = false


func _ready() -> void:
	# No floor or ceiling in a top-down view: every surface is a wall to slide along.
	motion_mode = CharacterBody2D.MOTION_MODE_FLOATING
	wall_min_slide_angle = 0.0
	angle_degrees = rotation_degrees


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

	simulate(delta, move, sprint)
	move_and_slide()
	_trim_blocked_velocity()
	if facing_mode != FacingMode.NONE:
		rotation_degrees = angle_degrees


## Advances velocity and facing without touching physics. Tests call this directly.
func simulate(delta: float, raw_move: Vector2, sprint: bool) -> void:
	var input := MomentumLocomotionMath.with_deadzone(raw_move, input_deadzone)
	var desired := _desired_direction(input) * (move_speed * (sprint_multiplier if sprint else 1.0))

	planar_velocity = MomentumLocomotionMath.drive(
		planar_velocity, desired, acceleration, deceleration, turn_acceleration, delta)
	_rotate(desired, delta)

	velocity = planar_velocity * units_per_meter


func teleport(to: Vector2) -> void:
	global_position = to
	velocity = Vector2.ZERO
	planar_velocity = Vector2.ZERO


## Drive one frame from your own input code.
func set_external_input(move: Vector2, sprint_held: bool = false) -> void:
	_external_move = move
	_external_sprint = sprint_held
	_external_pending = true


func speed() -> float:
	return planar_velocity.length()


func is_moving() -> bool:
	return MomentumLocomotionMath.has_intent(planar_velocity, 0.02)


## Speed as a fraction of the sprint speed, for a blend tree.
func speed_fraction() -> float:
	var top := move_speed * sprint_multiplier
	return clampf(planar_velocity.length() / top, 0.0, 1.0) if top > 1e-5 else 0.0


func _desired_direction(input: Vector2) -> Vector2:
	var shaped := input
	if movement_basis == MovementBasis.CAMERA_RELATIVE:
		var camera := get_viewport().get_camera_2d()
		if camera != null:
			var cam_xform: Transform2D = camera.global_transform
			shaped = cam_xform.basis_xform(shaped)
	if basis_skew != 0.0:
		shaped = shaped.rotated(deg_to_rad(basis_skew))
	return MomentumLocomotionMath.clamp_to_circle(shaped, 1.0)


func _rotate(desired: Vector2, delta: float) -> void:
	if facing_mode == FacingMode.NONE:
		return

	var target := angle_degrees
	if facing_mode == FacingMode.FACE_TARGET and aim_target != null:
		var to_target := aim_target.global_position - global_position
		if to_target.length_squared() > 1e-8:
			target = rad_to_deg(to_target.angle())
	elif desired.length_squared() > 1e-4:
		target = rad_to_deg(desired.angle())
	else:
		# No input: keep the current facing.
		return

	angle_degrees = MomentumLocomotionMath.turn_toward(angle_degrees, target - art_forward_offset,
		turn_degrees_per_second, delta)


## Removes the part of the velocity that points into a wall.
func _trim_blocked_velocity() -> void:
	var trimmed := planar_velocity
	for i in get_slide_collision_count():
		var normal := get_slide_collision(i).get_normal()
		var into_wall := trimmed.dot(normal)
		if into_wall < 0.0:
			trimmed -= normal * into_wall
	planar_velocity = trimmed
	velocity = planar_velocity * units_per_meter


func respawn(to: Vector2) -> void:
	teleport(to)
