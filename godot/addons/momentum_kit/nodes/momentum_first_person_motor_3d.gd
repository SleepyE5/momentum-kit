class_name MomentumFirstPersonMotor3D
extends CharacterBody3D
## First-person walk, run, crouch, jump and mouse look. Needs a CapsuleShape3D child and a Camera3D child.

## Pixels per second of mouse movement that a fully tilted stick stands for.
const STICK_LOOK_SPEED := 900.0

@export_group("Speeds (metres per second)")
@export var walk_speed: float = 2.4
@export var run_speed: float = 5.2
@export var crouch_speed: float = 1.3

@export_group("Responsiveness")
@export var acceleration: float = 14.0
@export var deceleration: float = 16.0
## Used when the input points behind the body.
@export var turn_acceleration: float = 22.0
@export_range(0.0, 0.5) var input_deadzone: float = 0.05

@export_group("Jump and fall")
@export var gravity: float = 24.0
@export_range(0.1, 5.0) var jump_height: float = 1.25
@export var max_fall_speed: float = 40.0

@export_group("Crouch")
@export var stand_height: float = 1.8
@export var crouch_height: float = 1.0
@export var height_change_speed: float = 6.0

@export_group("Look")
## Leave empty to use the viewport camera.
@export var view_camera: Camera3D = null
@export var yaw_degrees_per_pixel: float = 0.12
@export var pitch_degrees_per_pixel: float = 0.12
@export var pitch_limit: Vector2 = Vector2(-85.0, 85.0)
@export var capture_mouse: bool = true

@export_group("Input")
## Turn off to drive the motor with `set_external_input`.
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
@export var crouch_action: StringName = &"crouch"

signal jumped()
signal landed(impact_speed: float)

## World XZ, metres per second.
var planar_velocity: Vector2 = Vector2.ZERO
var vertical_velocity: float = 0.0
## Body yaw in degrees, and view pitch with up positive.
var angle_degrees: float = 0.0
var pitch_degrees: float = 0.0
var crouching: bool = false

var _capsule: CollisionShape3D = null
var _camera: Camera3D = null
var _camera_stand_y: float = 0.0
var _current_height: float = 1.8
var _grounded: bool = false
var _pending_look: Vector2 = Vector2.ZERO

var _external_move: Vector2 = Vector2.ZERO
var _external_look: Vector2 = Vector2.ZERO
var _external_jump: bool = false
var _external_run: bool = false
var _external_crouch: bool = false
var _external_pending: bool = false


func _ready() -> void:
	_camera = view_camera if view_camera != null else get_viewport().get_camera_3d()
	_capsule = _find_capsule()
	if _capsule != null:
		# Copy the shape so crouching does not edit the scene's resource.
		_capsule.shape = _capsule.shape.duplicate()
	_current_height = _capsule_height()
	angle_degrees = rad_to_deg(rotation.y)
	if _camera != null:
		_camera_stand_y = _camera.position.y
		pitch_degrees = clampf(_unwrap(rad_to_deg(_camera.rotation.x)), pitch_limit.x, pitch_limit.y)
	if capture_mouse:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _unhandled_input(event: InputEvent) -> void:
	if use_builtin_input and event is InputEventMouseMotion:
		_pending_look += event.relative
	if capture_mouse and event.is_action_pressed(&"ui_cancel"):
		Input.mouse_mode = Input.MOUSE_MODE_VISIBLE
	elif capture_mouse and event is InputEventMouseButton and event.pressed:
		Input.mouse_mode = Input.MOUSE_MODE_CAPTURED


func _physics_process(delta: float) -> void:
	var move := Vector2.ZERO
	var look := Vector2.ZERO
	var want_jump := false
	var want_run := false
	var want_crouch := false

	if use_builtin_input and not _external_pending:
		move = Input.get_vector(move_left_action, move_right_action, move_up_action, move_down_action)
		look = _pending_look + _stick_look(delta)
		want_jump = jump_action != &"" and Input.is_action_just_pressed(jump_action)
		want_run = run_action != &"" and Input.is_action_pressed(run_action)
		want_crouch = crouch_action != &"" and Input.is_action_pressed(crouch_action)
		_pending_look = Vector2.ZERO
	else:
		move = _external_move
		look = _external_look
		want_jump = _external_jump
		want_run = _external_run
		want_crouch = _external_crouch
		_external_look = Vector2.ZERO
		_external_pending = false
		_external_jump = false

	want_crouch = want_crouch or not _has_room_to_stand()
	simulate(delta, move, look, want_jump, want_run, want_crouch, _grounded)
	_write_look()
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


## Advances velocity, facing and capsule height without touching physics. Tests call this directly.
func simulate(delta: float, raw_move: Vector2, look_delta: Vector2, want_jump: bool,
		want_run: bool, want_crouch: bool, grounded: bool) -> void:
	_look(look_delta)
	_crouch(want_crouch, delta)

	var input := MomentumLocomotionMath.with_deadzone(raw_move, input_deadzone)
	var speed := crouch_speed if crouching else (run_speed if want_run else walk_speed)

	var axes: Basis = _camera.global_transform.basis if _camera != null else transform.basis
	# Stick up arrives as -Y; `basis_move` wants forward positive.
	var planar_input := MomentumLocomotionMath.basis_move(-axes.z, axes.x, Vector2(input.x, -input.y))

	var desired := planar_input * speed
	planar_velocity = MomentumLocomotionMath.drive(planar_velocity, desired, acceleration, deceleration,
		turn_acceleration, delta)

	vertical_velocity = MomentumLocomotionMath.apply_gravity(vertical_velocity, gravity, delta, max_fall_speed)
	if grounded and vertical_velocity < 0.0:
		# Keep a small downward push instead of saving up fall speed.
		vertical_velocity = -0.5

	if want_jump and grounded:
		vertical_velocity = sqrt(2.0 * gravity * jump_height)
		jumped.emit()

	velocity = Vector3(planar_velocity.x, vertical_velocity, planar_velocity.y)


func teleport(to: Vector3) -> void:
	global_position = to
	velocity = Vector3.ZERO
	planar_velocity = Vector2.ZERO
	vertical_velocity = 0.0


## Drive one frame from your own input code. `look_delta` is in pixels, right and down positive.
func set_external_input(move: Vector2, look_delta: Vector2, jump_pressed: bool,
		run_held: bool = false, crouch_held: bool = false) -> void:
	_external_move = move
	_external_look = look_delta
	_external_jump = jump_pressed
	_external_run = run_held
	_external_crouch = crouch_held
	_external_pending = true


func current_height() -> float:
	return _current_height


func current_velocity() -> Vector3:
	return Vector3(planar_velocity.x, vertical_velocity, planar_velocity.y)


func _look(look: Vector2) -> void:
	# Mouse right and down are positive, yaw left and pitch up are positive.
	if look.length_squared() > 0.0:
		angle_degrees -= look.x * yaw_degrees_per_pixel
		pitch_degrees = clampf(pitch_degrees - look.y * pitch_degrees_per_pixel,
			pitch_limit.x, pitch_limit.y)


func _write_look() -> void:
	rotation.y = deg_to_rad(wrapf(angle_degrees, -180.0, 180.0))
	if _camera == null:
		return
	# A child camera already inherits the body's yaw.
	if is_ancestor_of(_camera):
		_camera.rotation = Vector3(deg_to_rad(pitch_degrees), 0.0, 0.0)
		_camera.position.y = _camera_stand_y - maxf(0.0, stand_height - _current_height)
	else:
		_camera.global_rotation = Vector3(deg_to_rad(pitch_degrees), deg_to_rad(angle_degrees), 0.0)


func _crouch(want_crouch: bool, delta: float) -> void:
	crouching = want_crouch
	var target := crouch_height if want_crouch else stand_height

	# Keep the bottom of the capsule at the origin so the feet stay put.
	var next := move_toward(_current_height, target, height_change_speed * delta)
	_current_height = next
	_apply_capsule_height(next)


func _has_room_to_stand() -> bool:
	var missing := stand_height - _current_height
	return missing <= 0.0 or not test_move(global_transform, Vector3.UP * missing)


func _apply_capsule_height(next: float) -> void:
	if _capsule == null:
		return
	var shape := _capsule.shape
	if shape is CapsuleShape3D:
		shape.height = next
		shape.radius = minf(shape.radius, next * 0.5)
	_capsule.position = Vector3(_capsule.position.x, next * 0.5, _capsule.position.z)


func _find_capsule() -> CollisionShape3D:
	for child in get_children():
		if child is CollisionShape3D and (child as CollisionShape3D).shape is CapsuleShape3D:
			return child as CollisionShape3D
	return null


func _capsule_height() -> float:
	if _capsule == null or not (_capsule.shape is CapsuleShape3D):
		return stand_height
	return (_capsule.shape as CapsuleShape3D).height


static func _unwrap(degrees: float) -> float:
	return degrees - 360.0 if degrees > 180.0 else degrees


func respawn(to: Vector3) -> void:
	teleport(to)
