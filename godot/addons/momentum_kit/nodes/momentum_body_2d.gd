class_name MomentumBody2D
extends CharacterBody2D
## 2D platformer body: feeds input and collisions to a MomentumStateMachine and moves by its velocity.
##
## The simulation is in metres with +Y up. This node converts to pixels with +Y down.

const CORNER_STEPS := 4
const WALL_PROBE_METRES := 0.05

@export var config: MomentumConfig = null
## Pixels per metre.
@export var units_per_meter: float = 100.0
## Where `reset_action` puts the body. Zero means wherever the scene placed it.
@export var spawn_position: Vector2 = Vector2.ZERO
## A dash with no direction held goes the way the body faces instead of to the right.
@export var dash_uses_facing_on_empty_input: bool = true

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
## +1 or -1, for flipping a sprite.
var facing: int = 1
var _input: MomentumFrameInput = MomentumFrameInput.new()
var _prev_jump_held: bool = false
var _prev_dash_held: bool = false
var _wall_hit: KinematicCollision2D = KinematicCollision2D.new()
var _floor_hit: KinematicCollision2D = KinematicCollision2D.new()


func _ready() -> void:
	if config == null:
		config = MomentumConfig.create_default()
	machine.setup(config, true)
	_connect_machine_signals()
	if spawn_position == Vector2.ZERO:
		spawn_position = global_position
	floor_max_angle = deg_to_rad(50.0)
	velocity = Vector2.ZERO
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
	if _input.jump_pressed and _input.move.y < -0.5 and drop_through():
		_input.jump_pressed = false
	machine.grounded = is_on_floor()
	machine.wall_normal_x = _probe_wall()
	machine.update_fixed(delta, _input)
	_update_facing()

	var planar_motion := Vector2(machine.planar_velocity.x * units_per_meter * delta, 0.0)
	velocity = Vector2(machine.planar_velocity.x, -machine.vertical_velocity) * units_per_meter
	move_and_slide()
	_read_collisions(planar_motion)

	if InputMap.has_action(reset_action) and Input.is_action_just_pressed(reset_action):
		reset(spawn_position)


func _sample_input() -> void:
	var move := Input.get_vector(move_left_action, move_right_action, move_up_action, move_down_action)
	# get_vector reports up as -Y; the simulation's aim is +Y up.
	move.y = -move.y
	var jump_held := Input.is_action_pressed(jump_action)
	var dash_held := Input.is_action_pressed(dash_action)
	_input.set_state(move, jump_held and not _prev_jump_held, jump_held, dash_held and not _prev_dash_held)
	_input.deadzone(config.input_deadzone)
	if dash_uses_facing_on_empty_input and _input.dash_pressed and _input.move == Vector2.ZERO:
		_input.move.x = float(facing)
	_prev_jump_held = jump_held
	_prev_dash_held = dash_held


func _update_facing() -> void:
	if absf(machine.planar_velocity.x) > 0.05:
		facing = 1 if machine.planar_velocity.x > 0.0 else -1


## Lets the body fall through the one-way platform it is standing on.
func drop_through() -> bool:
	if not is_on_floor() or not test_move(global_transform, Vector2.DOWN * 2.0, _floor_hit):
		return false
	var shape := _floor_hit.get_collider_shape() as CollisionShape2D
	if shape == null or not shape.one_way_collision:
		return false
	global_position.y += 2.0
	return true


## +1 for a wall on the right, -1 on the left, 0 for none.
func _probe_wall() -> int:
	for side: int in [1, -1]:
		var motion := Vector2(side * WALL_PROBE_METRES * units_per_meter, 0.0)
		if test_move(global_transform, motion, _wall_hit) and _wall_hit.get_normal().x * side < -0.5:
			return side
	return 0


func _read_collisions(planar_motion: Vector2) -> void:
	var contact := machine.surface_contact
	contact.reset()
	contact.blocked_down = is_on_floor()
	for i in get_slide_collision_count():
		var normal := get_slide_collision(i).get_normal()
		if normal.y > 0.5:
			contact.blocked_up = true
		elif normal.y < -0.5:
			contact.blocked_down = true
		else:
			contact.blocked_planar = true
			contact.planar_block_sign = 1 if normal.x < 0.0 else -1
	var moved := get_position_delta() / units_per_meter
	contact.planar_distance_travelled = absf(moved.x)
	contact.vertical_distance_travelled = -moved.y

	if contact.blocked_planar:
		_try_corner_correction(planar_motion)
	if contact.blocked_up and machine.vertical_velocity > 0.0:
		machine.vertical_velocity = 0.0


## Lifts the body over a ledge lip it clipped on the way up, by the smallest step that clears it.
func _try_corner_correction(planar_motion: Vector2) -> void:
	if machine.current_state != MomentumStateMachine.AIRBORNE or machine.vertical_velocity <= 0.0:
		return
	var max_lift := config.corner_correction_distance * units_per_meter
	for step in range(1, CORNER_STEPS + 1):
		var lift := Vector2.UP * (max_lift * step / CORNER_STEPS)
		if test_move(global_transform, lift):
			return
		if not test_move(global_transform.translated(lift), planar_motion):
			global_position += lift
			move_and_collide(planar_motion)
			machine.report_corner_corrected()
			return


## Respawn. Emits no movement signals.
func reset(position_2d: Vector2) -> void:
	global_position = position_2d
	velocity = Vector2.ZERO
	facing = 1
	machine.reset(MomentumStateMachine.GROUNDED)


func respawn(to: Vector2) -> void:
	reset(to)
