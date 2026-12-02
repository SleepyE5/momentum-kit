class_name MomentumBody3D
extends CharacterBody3D
## 3D platformer body: feeds input and collisions to a MomentumStateMachine and moves by its velocity.
##
## Input is world-aligned unless `input_camera` is set.

const CORNER_STEPS := 4
const WALL_PROBE_METRES := 0.05
const WALL_PROBES := 8

@export var config: MomentumConfig = null
## 1.0 in 3D: metres are engine units.
@export var units_per_meter: float = 1.0
## Movement follows this camera's yaw. Leave empty for world axes.
@export var input_camera: Camera3D = null
## Where `reset_action` puts the body. Zero means wherever the scene placed it.
@export var spawn_position: Vector3 = Vector3.ZERO

@export_group("Input Actions")
@export var move_left_action: StringName = &"move_left"
@export var move_right_action: StringName = &"move_right"
@export var move_up_action: StringName = &"move_up"
@export var move_down_action: StringName = &"move_down"
@export var jump_action: StringName = &"jump"
@export var dash_action: StringName = &"dash"
@export var reset_action: StringName = &"reset"

signal motor_state_changed(old_state: int, new_state: int)
signal motor_jumped()
signal motor_air_jumped()
signal motor_landed(impact_speed: float)
signal motor_wall_jumped(wall_normal_x: int)
signal motor_dash_started(direction: Vector2)
signal motor_dash_ended(keep: float)
signal motor_forgiveness_triggered(reason: int)

var machine: MomentumStateMachine = MomentumStateMachine.new()
var _input: MomentumFrameInput = MomentumFrameInput.new()
var _prev_jump_held: bool = false
var _prev_dash_held: bool = false
var _wall_hit: KinematicCollision3D = KinematicCollision3D.new()


func _ready() -> void:
	if config == null:
		config = MomentumConfig.create_default()
	machine.setup(config, false)
	_connect_machine_signals()
	if spawn_position == Vector3.ZERO:
		spawn_position = global_position
	floor_max_angle = deg_to_rad(50.0)
	velocity = Vector3.ZERO
	move_and_slide()


func _connect_machine_signals() -> void:
	machine.state_changed.connect(motor_state_changed.emit)
	machine.jumped.connect(motor_jumped.emit)
	machine.air_jumped.connect(motor_air_jumped.emit)
	machine.landed.connect(motor_landed.emit)
	machine.wall_jumped.connect(motor_wall_jumped.emit)
	machine.dash_started.connect(motor_dash_started.emit)
	machine.dash_ended.connect(motor_dash_ended.emit)
	machine.forgiveness_triggered.connect(motor_forgiveness_triggered.emit)


func _physics_process(delta: float) -> void:
	_sample_input()
	machine.grounded = is_on_floor()
	_probe_walls()
	machine.update_fixed(delta, _input)

	var planar := Vector3(machine.planar_velocity.x, 0.0, machine.planar_velocity.y) * units_per_meter
	velocity = planar + Vector3.UP * (machine.vertical_velocity * units_per_meter)
	move_and_slide()
	_read_collisions(planar * delta)

	if InputMap.has_action(reset_action) and Input.is_action_just_pressed(reset_action):
		reset(spawn_position)


func _sample_input() -> void:
	var move := Input.get_vector(move_left_action, move_right_action, move_up_action, move_down_action)
	if input_camera != null:
		var axes := input_camera.global_transform.basis
		move = MomentumLocomotionMath.basis_move(-axes.z, axes.x, Vector2(move.x, -move.y))
	var jump_held := Input.is_action_pressed(jump_action)
	var dash_held := Input.is_action_pressed(dash_action)
	_input.set_state(move, jump_held and not _prev_jump_held, jump_held, dash_held and not _prev_dash_held)
	_input.deadzone(config.input_deadzone)
	_prev_jump_held = jump_held
	_prev_dash_held = dash_held


func _probe_walls() -> void:
	var best := INF
	machine.surface_wall_direction = Vector2.ZERO
	machine.wall_normal_x = 0
	for i in WALL_PROBES:
		var direction := Vector3.RIGHT.rotated(Vector3.UP, TAU * i / WALL_PROBES)
		if not test_move(global_transform, direction * WALL_PROBE_METRES * units_per_meter, _wall_hit):
			continue
		var normal := _wall_hit.get_normal()
		var distance := _wall_hit.get_travel().length()
		if normal.dot(direction) < -0.7 and distance < best:
			best = distance
			machine.surface_wall_direction = Vector2(-normal.x, -normal.z).normalized()
	if absf(machine.surface_wall_direction.x) > 0.5:
		machine.wall_normal_x = int(signf(machine.surface_wall_direction.x))


func _read_collisions(planar_motion: Vector3) -> void:
	var contact := machine.surface_contact
	contact.reset()
	contact.blocked_down = is_on_floor()
	for i in get_slide_collision_count():
		var normal := get_slide_collision(i).get_normal()
		if normal.y > 0.5:
			contact.blocked_down = true
		elif normal.y < -0.5:
			contact.blocked_up = true
		else:
			contact.blocked_planar = true
			contact.planar_block_sign = 1 if normal.x < 0.0 else -1
	var moved := get_position_delta() / units_per_meter
	contact.planar_distance_travelled = Vector2(moved.x, moved.z).length()
	contact.vertical_distance_travelled = moved.y

	if contact.blocked_planar:
		_try_corner_correction(planar_motion)
	if contact.blocked_up and machine.vertical_velocity > 0.0:
		machine.vertical_velocity = 0.0


## Lifts the body over a ledge lip it clipped on the way up, by the smallest step that clears it.
func _try_corner_correction(planar_motion: Vector3) -> void:
	if machine.current_state != MomentumStateMachine.AIRBORNE or machine.vertical_velocity <= 0.0:
		return
	var max_lift := config.corner_correction_distance * units_per_meter
	for step in range(1, CORNER_STEPS + 1):
		var lift := Vector3.UP * (max_lift * step / CORNER_STEPS)
		if test_move(global_transform, lift):
			return
		if not test_move(global_transform.translated(lift), planar_motion):
			global_position += lift
			move_and_collide(planar_motion)
			machine.report_corner_corrected()
			return


## Respawn. Emits no movement signals.
func reset(position_3d: Vector3) -> void:
	global_position = position_3d
	velocity = Vector3.ZERO
	machine.reset(MomentumStateMachine.GROUNDED)


func respawn(to: Vector3) -> void:
	reset(to)
