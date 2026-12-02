class_name MomentumThirdPersonMotor3D
extends CharacterBody3D
## Third-person run and jump with a simple orbit camera. Needs a CapsuleShape3D child and a Camera3D that is
## not a child of the body.

enum MovementBasis { CAMERA_RELATIVE, WORLD_RELATIVE }
enum FacingMode { FACE_MOVEMENT, FACE_TARGET, FIXED }

## Pixels per second of mouse movement that a fully tilted stick stands for.
const STICK_LOOK_SPEED := 900.0

@export_group("Speeds (metres per second)")
@export var walk_speed: float = 3.2
@export var run_speed: float = 6.0

@export_group("Responsiveness")
@export var acceleration: float = 12.0
@export var deceleration: float = 14.0
@export var turn_acceleration: float = 20.0
@export_range(0.0, 0.5) var input_deadzone: float = 0.05

@export_group("Body rotation")
## 400 to 700 looks athletic; below 200 the body lags its feet.
@export var turn_degrees_per_second: float = 540.0
@export var facing_mode: FacingMode = FacingMode.FACE_MOVEMENT
## Used by FACE_TARGET.
@export var aim_target: Node3D = null

@export_group("Jump and fall")
@export var gravity: float = 24.0
@export_range(0.1, 5.0) var jump_height: float = 1.5
@export var max_fall_speed: float = 40.0
## Time after walking off a ledge during which a jump still works.
@export_range(0.0, 0.5) var coyote_time: float = 0.12

@export_group("Camera")
## Leave empty to use the viewport camera.
@export var view_camera: Camera3D = null
## Ignored when movement is world relative.
@export var movement_basis: MovementBasis = MovementBasis.CAMERA_RELATIVE
## Camera position relative to the pivot. +Z is behind the body.
@export var follow_offset: Vector3 = Vector3(0.0, 1.9, 4.2)
## Pivot position relative to the body.
@export var pivot_offset: Vector3 = Vector3(0.0, 1.2, 0.0)
@export var orbit_degrees_per_pixel: float = 0.15
## Positive looks up.
@export var pitch_limit: Vector2 = Vector2(-60.0, 35.0)
## Turn off to move the camera yourself.
@export var drive_camera: bool = true

@export_group("Input")
@export var use_builtin_input: bool = true
@export var move_left_action: StringName = &"move_left"
@export var move_right_action: StringName = &"move_right"
@export var move_up_action: StringName = &"move_up"
@export var move_down_action: StringName = &"move_down"
@export var jump_action: StringName = &"jump"
@export var look_left_action: StringName = &"look_left"
@export var look_right_action: StringName = &"look_right"
@export var look_up_action: StringName = &"look_up"
@export var look_down_action: StringName = &"look_down"
@export var run_action: StringName = &"sprint"

signal jumped()
signal landed(impact_speed: float)

## World XZ, metres per second.
var planar_velocity: Vector2 = Vector2.ZERO
var vertical_velocity: float = 0.0
## Body yaw in degrees: 0 is -Z, positive turns left.
var angle_degrees: float = 0.0
var orbit_yaw_degrees: float = 0.0
var orbit_pitch_degrees: float = 0.0
## Seconds of coyote time left.
var grounded_for: float = 0.0

var _camera: Camera3D = null
var _grounded: bool = false
var _pending_look: Vector2 = Vector2.ZERO

var _external_move: Vector2 = Vector2.ZERO
var _external_look: Vector2 = Vector2.ZERO
var _external_jump: bool = false
var _external_run: bool = false
var _external_pending: bool = false


func _ready() -> void:
	_camera = view_camera if view_camera != null else get_viewport().get_camera_3d()
	angle_degrees = rad_to_deg(rotation.y)
	_reseed_orbit()


func _unhandled_input(event: InputEvent) -> void:
	if use_builtin_input and event is InputEventMouseMotion:
		_pending_look += event.relative


func _physics_process(delta: float) -> void:
	var move := Vector2.ZERO
	var look := Vector2.ZERO
	var want_jump := false
	var want_run := false

	if use_builtin_input and not _external_pending:
		move = Input.get_vector(move_left_action, move_right_action, move_up_action, move_down_action)
		look = _pending_look + _stick_look(delta)
		want_jump = jump_action != &"" and Input.is_action_just_pressed(jump_action)
		want_run = run_action != &"" and Input.is_action_pressed(run_action)
		_pending_look = Vector2.ZERO
	else:
		move = _external_move
		look = _external_look
		want_jump = _external_jump
		want_run = _external_run
		_external_look = Vector2.ZERO
		_external_pending = false
		_external_jump = false

	simulate(delta, move, look, want_jump, want_run, _grounded)
	_orbit_camera()
	move_and_slide()
	if is_on_floor() and not _grounded and vertical_velocity < -1.0:
		landed.emit(-vertical_velocity)
	_grounded = is_on_floor()
	if is_on_ceiling() and vertical_velocity > 0.0:
		vertical_velocity = 0.0


func _stick_look(delta: float) -> Vector2:
	for action: StringName in [look_left_action, look_right_action, look_up_action, look_down_action]:
		if not InputMap.has_action(action):
			return Vector2.ZERO
	return Input.get_vector(look_left_action, look_right_action, look_up_action, look_down_action) \
		* STICK_LOOK_SPEED * delta


## Advances velocity, yaw and the orbit without touching physics. Tests call this directly.
func simulate(delta: float, raw_move: Vector2, look_delta: Vector2, want_jump: bool,
		want_run: bool, grounded: bool) -> void:
	_orbit(look_delta)

	var input := MomentumLocomotionMath.with_deadzone(raw_move, input_deadzone)
	var speed := run_speed if want_run else walk_speed
	var desired := _desired_direction(input) * speed

	planar_velocity = MomentumLocomotionMath.drive(planar_velocity, desired, acceleration, deceleration,
		turn_acceleration, delta)

	_face(desired, delta)

	grounded_for = coyote_time if grounded else maxf(0.0, grounded_for - delta)

	vertical_velocity = MomentumLocomotionMath.apply_gravity(vertical_velocity, gravity, delta, max_fall_speed)
	if grounded and vertical_velocity < 0.0:
		# Keep a small downward push instead of saving up fall speed.
		vertical_velocity = -0.5

	if want_jump:
		jump()

	velocity = Vector3(planar_velocity.x, vertical_velocity, planar_velocity.y)


## Jumps if grounded or inside the coyote window.
func jump() -> void:
	if grounded_for <= 0.0:
		return
	grounded_for = 0.0
	vertical_velocity = sqrt(2.0 * gravity * jump_height)
	jumped.emit()


func teleport(to: Vector3) -> void:
	global_position = to
	velocity = Vector3.ZERO
	planar_velocity = Vector2.ZERO
	vertical_velocity = 0.0
	grounded_for = 0.0


## Drive one frame from your own input code. `look_delta` is in pixels, right and down positive.
func set_external_input(move: Vector2, look_delta: Vector2, jump_pressed: bool,
		run_held: bool = false) -> void:
	_external_move = move
	_external_look = look_delta
	_external_jump = jump_pressed
	_external_run = run_held
	_external_pending = true


func horizontal_speed() -> float:
	return planar_velocity.length()


func is_moving() -> bool:
	return MomentumLocomotionMath.has_intent(planar_velocity, 0.02)


func grounded() -> bool:
	return _grounded


## Speed as a fraction of `run_speed`, for a blend tree.
func speed_fraction() -> float:
	return clampf(planar_velocity.length() / run_speed, 0.0, 1.0) if run_speed > 1e-5 else 0.0


## Start the orbit from the camera's current rotation.
func _reseed_orbit() -> void:
	if _camera == null:
		orbit_yaw_degrees = angle_degrees
		orbit_pitch_degrees = 0.0
		return
	orbit_yaw_degrees = rad_to_deg(_camera.global_rotation.y)
	orbit_pitch_degrees = clampf(rad_to_deg(_camera.global_rotation.x), pitch_limit.x, pitch_limit.y)


func _orbit(look: Vector2) -> void:
	if look.length_squared() > 0.0:
		# Mouse right and down are positive, yaw left and pitch up are positive.
		orbit_yaw_degrees -= look.x * orbit_degrees_per_pixel
		orbit_pitch_degrees = clampf(orbit_pitch_degrees - look.y * orbit_degrees_per_pixel,
			pitch_limit.x, pitch_limit.y)


func _orbit_camera() -> void:
	if not drive_camera or _camera == null:
		return
	var pivot := global_position + pivot_offset
	# YXZ: yaw around the world up axis first, then pitch.
	var arm := Basis.from_euler(
			Vector3(deg_to_rad(orbit_pitch_degrees), deg_to_rad(orbit_yaw_degrees), 0.0),
			EulerOrder.EULER_ORDER_YXZ)
	# No smoothing: a lagging orbit makes precise movement hard.
	_camera.global_transform = Transform3D(arm, pivot + arm * follow_offset)
	_camera.look_at(pivot, Vector3.UP)


func _desired_direction(input: Vector2) -> Vector2:
	if movement_basis == MovementBasis.WORLD_RELATIVE:
		# Stick up is -Y and north is -Z, so no sign change.
		return MomentumLocomotionMath.clamp_to_circle(input, 1.0)

	var axes: Basis = _camera.global_transform.basis if _camera != null else transform.basis
	# Stick up arrives as -Y; `basis_move` wants forward positive.
	return MomentumLocomotionMath.basis_move(-axes.z, axes.x, Vector2(input.x, -input.y))


func _face(desired: Vector2, delta: float) -> void:
	if facing_mode == FacingMode.FIXED:
		return

	var target := angle_degrees
	if facing_mode == FacingMode.FACE_TARGET and aim_target != null:
		var to_target := aim_target.global_position - global_position
		if Vector2(to_target.x, to_target.z).length_squared() > 1e-8:
			target = rad_to_deg(atan2(-to_target.x, -to_target.z))
	elif desired.length_squared() > 1e-4:
		target = rad_to_deg(atan2(-desired.x, -desired.y))
	else:
		# No input: keep the current facing.
		return

	angle_degrees = MomentumLocomotionMath.turn_toward(angle_degrees, target, turn_degrees_per_second, delta)
	rotation.y = deg_to_rad(angle_degrees)


func respawn(to: Vector3) -> void:
	teleport(to)
