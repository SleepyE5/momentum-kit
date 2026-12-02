class_name MomentumStateMachine
extends RefCounted
## The platformer simulation. Runs the tick order in spec section 4; the body nodes handle position and
## collision.

# State ids (same order in every port, so append new ones at the end)
const GROUNDED := 0
const AIRBORNE := 1
const WALL_SLIDE := 2
const DASH := 3

# Forgiveness reasons
const FORGIVE_COYOTE := 0
const FORGIVE_BUFFER := 1
const FORGIVE_CORNER := 2
const FORGIVE_WALL_STICK := 3
const FORGIVE_APEX := 4
const FORGIVE_DASH_MOMENTUM := 5

# Event types
const EV_STATE_CHANGED := 1
const EV_JUMPED := 2
const EV_LANDED := 3
const EV_WALL_JUMPED := 4
const EV_DASH_STARTED := 5
const EV_DASH_ENDED := 6
const EV_FORGIVENESS := 7
const EVENT_CAPACITY := 16

# Emitted after the tick that caused them.
signal state_changed(old_state: int, new_state: int)
signal jumped()
signal air_jumped()
signal landed(impact_speed: float)
signal wall_jumped(wall_normal_x: int)
signal dash_started(direction: Vector2)
signal dash_ended(keep: float)
signal forgiveness_triggered(reason: int)

var config: MomentumConfig = null
var snapshot: MomentumStateSnapshot = MomentumStateSnapshot.new()
## True for the X/Y plane, false for X/Z with Y up.
var space_2d: bool = true

# Metres per second, +Y up.
var planar_velocity: Vector2 = Vector2.ZERO
var vertical_velocity: float = 0.0

var coyote_timer: float = 0.0
var jump_buffer_timer: float = 0.0
var dash_timer: float = 0.0
var dash_cooldown_timer: float = 0.0
var wall_stick_timer: float = 0.0
var wall_jump_lockout_timer: float = 0.0

var air_dashes_remaining: int = 0
var air_jumps_remaining: int = 0
var apex_window_allowed: bool = false
var jump_held_at_takeoff: bool = false
var last_jump_used_coyote: bool = false
var last_jump_used_buffer: bool = false
var corner_correction_reported: bool = false
var apex_hang_reported: bool = false
var dash_direction: Vector2 = Vector2.ZERO

# Set by the body node before each update.
var grounded: bool = false
var wall_normal_x: int = 0
var touching_wall: bool = false
## Unit direction from the body into the wall: (x, z) in 3D, (x, 0) in 2D.
var wall_direction: Vector2 = Vector2.ZERO
## Set by a 3D body before each update. Left at zero, the direction comes from `wall_normal_x`.
var surface_wall_direction: Vector2 = Vector2.ZERO
var surface_contact: MomentumContact = MomentumContact.new()

var delta_time: float = 0.0
var time: float = 0.0
var time_in_state: float = 0.0
var tick_count: int = 0
var dropped_ticks: int = 0
var current_state: int = GROUNDED
var accumulator: float = 0.0
var _jump_press_pending: bool = false
var _dash_press_pending: bool = false

var _current_input: MomentumFrameInput = MomentumFrameInput.new()
var _contact: MomentumContact = surface_contact
# Values at the moment of the impulse, before the same tick's drive and gravity. Read by the tests.
var last_dash_exit_speed: float = 0.0
var last_wall_jump_impulse: Vector2 = Vector2.ZERO
var _event_head: int = 0
var _event_count: int = 0
var _dropped_event_count: int = 0
var _ev_type: Array[int] = []
var _ev_old: Array[int] = []
var _ev_new: Array[int] = []
var _ev_reason: Array[int] = []
var _ev_a: Array[float] = []
var _ev_b: Array[float] = []
var _ev_int: Array[int] = []


func _init() -> void:
	_init_event_ring()


func _init_event_ring() -> void:
	if _ev_type.size() == EVENT_CAPACITY:
		return
	for i in EVENT_CAPACITY:
		_ev_type.append(0)
		_ev_old.append(0)
		_ev_new.append(0)
		_ev_reason.append(0)
		_ev_a.append(0.0)
		_ev_b.append(0.0)
		_ev_int.append(0)


## Uses `cfg` directly rather than a copy, so edits made while playing apply at once.
func setup(cfg: MomentumConfig, is_2d: bool = true) -> void:
	_init_event_ring()
	cfg.clamp_fields()
	config = cfg
	space_2d = is_2d
	if snapshot == null:
		snapshot = MomentumStateSnapshot.new()
	if surface_contact == null:
		surface_contact = MomentumContact.new()
	_contact = surface_contact
	reset(GROUNDED)


## Respawn path. Emits no signals.
func reset(initial: int = GROUNDED) -> void:
	planar_velocity = Vector2.ZERO
	vertical_velocity = 0.0
	dash_direction = Vector2.ZERO
	coyote_timer = 0.0
	jump_buffer_timer = 0.0
	dash_timer = 0.0
	dash_cooldown_timer = 0.0
	wall_stick_timer = 0.0
	wall_jump_lockout_timer = 0.0
	air_dashes_remaining = config.max_air_dashes if config != null else 0
	air_jumps_remaining = config.max_air_jumps if config != null else 0
	apex_window_allowed = false
	jump_held_at_takeoff = false
	last_jump_used_coyote = false
	last_jump_used_buffer = false
	corner_correction_reported = false
	apex_hang_reported = false
	time = 0.0
	time_in_state = 0.0
	tick_count = 0
	dropped_ticks = 0
	if surface_contact != null:
		surface_contact.reset()
	_contact = surface_contact if surface_contact != null else MomentumContact.new()
	grounded = false
	wall_normal_x = 0
	wall_direction = Vector2.ZERO
	surface_wall_direction = Vector2.ZERO
	touching_wall = false
	accumulator = 0.0
	_jump_press_pending = false
	_dash_press_pending = false
	_clear_events()
	current_state = initial
	_state_enter(initial)
	_publish_snapshot()


## Runs one fixed step. Gameplay goes through `update_fixed`; tests call this directly.
func tick(dt: float, input: MomentumFrameInput, p_grounded: bool, p_wall_normal_x: int, contact: MomentumContact,
		p_wall_direction: Vector2 = Vector2.ZERO) -> void:
	if config == null:
		return
	if dt <= 0.0:
		return
	var time_step: float = config.time_step
	dt = min(dt, time_step * float(config.max_sub_steps))

	# Step 2
	delta_time = dt
	time += dt
	time_in_state += dt
	tick_count += 1

	# Step 3. Before input is read, so a press on the expiry tick still counts.
	jump_buffer_timer = max(0.0, jump_buffer_timer - dt)
	coyote_timer = max(0.0, coyote_timer - dt)
	dash_timer = max(0.0, dash_timer - dt)
	dash_cooldown_timer = max(0.0, dash_cooldown_timer - dt)
	wall_stick_timer = max(0.0, wall_stick_timer - dt)
	wall_jump_lockout_timer = max(0.0, wall_jump_lockout_timer - dt)

	# Step 4
	_read_surface(p_grounded, p_wall_normal_x, p_wall_direction)
	_contact = contact if contact != null else surface_contact
	_current_input = input if input != null else _current_input
	if _current_input.jump_pressed:
		jump_buffer_timer = config.jump_buffer_time

	# Step 5. `_apply_jump` zeroes it again if a jump follows this tick.
	if grounded:
		coyote_timer = config.coyote_time

	# Steps 6 and 7. World transitions first, so a landing and its buffered jump share a tick.
	_evaluate_world_transitions()
	_evaluate_action_transitions()

	# Step 8. The body node integrates and collides.
	_state_tick(current_state, dt)

	# Step 11
	vertical_velocity = max(vertical_velocity, -config.max_fall_speed)

	# Step 12
	_publish_snapshot()
	_drain_events()


func _read_surface(surface_grounded: bool, wall_side: int, direction: Vector2) -> void:
	# The ground probe can still reach the floor on the first ticks of a low jump.
	var rising := current_state == AIRBORNE and vertical_velocity > 0.0
	grounded = surface_grounded and not rising

	if direction == Vector2.ZERO:
		direction = Vector2(wall_side, 0.0)
	touching_wall = direction != Vector2.ZERO
	# During the stick grace the last wall side is kept, so a wall jump still knows which way to go.
	var in_stick_grace := current_state == WALL_SLIDE and wall_stick_timer > 0.0
	if touching_wall or not in_stick_grace:
		wall_normal_x = wall_side
		wall_direction = direction


## Splits a frame into fixed ticks. Time beyond `max_sub_steps` is dropped, so a hitch slows the game instead
## of teleporting the body.
func update_fixed(frame_delta: float, input: MomentumFrameInput) -> void:
	if config == null:
		return
	var time_step: float = config.time_step
	var budget: float = time_step * float(config.max_sub_steps)
	if frame_delta > budget:
		dropped_ticks = int(floor((frame_delta - budget) / time_step))
		frame_delta = budget
	else:
		dropped_ticks = 0
	accumulator += frame_delta

	# A frame shorter than one tick runs nothing, so presses are held until a tick consumes them.
	_jump_press_pending = _jump_press_pending or input.jump_pressed
	_dash_press_pending = _dash_press_pending or input.dash_pressed

	var surface_grounded := grounded
	var wall_side := wall_normal_x
	var direction := surface_wall_direction
	var ticked := 0
	while accumulator >= time_step and ticked < config.max_sub_steps:
		input.jump_pressed = _jump_press_pending
		input.dash_pressed = _dash_press_pending
		_jump_press_pending = false
		_dash_press_pending = false
		tick(time_step, input, surface_grounded, wall_side, surface_contact, direction)
		accumulator -= time_step
		ticked += 1


## Called by the body node after a corner nudge. Reported once per airborne episode.
func report_corner_corrected() -> void:
	if not corner_correction_reported:
		corner_correction_reported = true
		_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_CORNER)


func _evaluate_world_transitions() -> void:
	match current_state:
		GROUNDED:
			if not grounded:
				_set_state(AIRBORNE)
		AIRBORNE:
			if grounded:
				_report_landing()
				_set_state(GROUNDED)
			elif _can_enter_wall_slide():
				_set_state(WALL_SLIDE)
		WALL_SLIDE:
			if grounded:
				_report_landing()
				_set_state(GROUNDED)
			elif touching_wall:
				wall_stick_timer = config.wall_stick_time
			elif vertical_velocity > 0.0 or wall_stick_timer <= 0.0:
				wall_normal_x = 0
				wall_direction = Vector2.ZERO
				_set_state(AIRBORNE)
		DASH:
			if dash_timer <= 0.0 or _contact.blocked_planar:
				_set_state(GROUNDED if grounded else AIRBORNE)


func _evaluate_action_transitions() -> void:
	if current_state == DASH:
		return

	if _can_start_dash():
		dash_direction = _resolve_dash_direction()
		if not grounded and air_dashes_remaining > 0:
			air_dashes_remaining -= 1
		_set_state(DASH)
		_enqueue(EV_DASH_STARTED, 0, 0, 0, dash_direction.x, dash_direction.y)
		return

	var jump_wanted: bool = _current_input.jump_pressed or jump_buffer_timer > 0.0
	if not jump_wanted:
		return

	if current_state == GROUNDED:
		var rescued_by_buffer: bool = not _current_input.jump_pressed
		_apply_jump()
		last_jump_used_buffer = rescued_by_buffer
		if rescued_by_buffer:
			_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_BUFFER)
		_enqueue(EV_JUMPED)
		_set_state(AIRBORNE)
		return

	if _can_wall_jump():
		var rescued_by_buffer_wj: bool = not _current_input.jump_pressed
		_apply_wall_jump()
		last_jump_used_buffer = rescued_by_buffer_wj
		if rescued_by_buffer_wj:
			_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_BUFFER)
		if not touching_wall:
			_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_WALL_STICK)
		_enqueue(EV_WALL_JUMPED, 0, 0, 0, wall_direction.x, wall_direction.y, wall_normal_x)
		_set_state(AIRBORNE)
		return

	if coyote_timer > 0.0:
		_apply_jump()
		last_jump_used_coyote = true
		_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_COYOTE)
		_enqueue(EV_JUMPED)
		_set_state(AIRBORNE)
		return

	# Only a fresh press: a buffered one is waiting for the ground.
	if _current_input.jump_pressed and air_jumps_remaining > 0:
		air_jumps_remaining -= 1
		_apply_jump()
		_enqueue(EV_JUMPED, 0, 0, 0, 0.0, 0.0, 1)
		_set_state(AIRBORNE)


func _can_start_dash() -> bool:
	if not config.enable_dash or not _current_input.dash_pressed:
		return false
	if dash_cooldown_timer > 0.0 or wall_jump_lockout_timer > 0.0:
		return false
	return grounded or air_dashes_remaining > 0


func _can_wall_jump() -> bool:
	return config.enable_wall_mechanics \
		and wall_direction != Vector2.ZERO \
		and wall_jump_lockout_timer <= 0.0 \
		and (current_state == WALL_SLIDE or wall_stick_timer > 0.0)


func _can_enter_wall_slide() -> bool:
	return config.enable_wall_mechanics \
		and wall_direction != Vector2.ZERO \
		and vertical_velocity < 0.0 \
		and wall_jump_lockout_timer <= 0.0


func _report_landing() -> void:
	var impact: float = -vertical_velocity
	if impact >= config.land_event_threshold:
		_enqueue(EV_LANDED, 0, 0, 0, impact)


func _state_enter(s: int) -> void:
	match s:
		GROUNDED:
			vertical_velocity = 0.0
			apex_window_allowed = false
			apex_hang_reported = false
			corner_correction_reported = false
			wall_stick_timer = 0.0
			air_dashes_remaining = config.max_air_dashes
			air_jumps_remaining = config.max_air_jumps
		AIRBORNE:
			pass
		WALL_SLIDE:
			wall_stick_timer = config.wall_stick_time
			vertical_velocity = max(vertical_velocity, -config.wall_slide_max_speed)
		DASH:
			dash_timer = config.dash_duration
			_apply_locked_velocity(1.0)


func _state_tick(s: int, dt: float) -> void:
	match s:
		GROUNDED:
			_apply_horizontal_drive()
		AIRBORNE:
			_apply_horizontal_drive()
			_apply_gravity()
		WALL_SLIDE:
			_apply_horizontal_drive()
			vertical_velocity = approach(
				vertical_velocity,
				-config.wall_slide_max_speed,
				config.wall_slide_acceleration * dt)
			# Pushing away from the wall ends the stick grace at once.
			if _current_input.move.dot(wall_direction) < -config.input_deadzone:
				wall_stick_timer = 0.0
		DASH:
			_apply_locked_velocity(1.0)


func _state_exit(s: int) -> void:
	if s != DASH:
		return
	var blocked_into_wall: bool = _contact.blocked_planar
	var keep: float = 0.0 if blocked_into_wall else config.dash_end_momentum_multiplier
	_apply_locked_velocity(keep)
	if space_2d:
		last_dash_exit_speed = absf(planar_velocity.x)
	else:
		last_dash_exit_speed = planar_velocity.length()
	dash_timer = 0.0
	dash_cooldown_timer = config.dash_cooldown
	apex_window_allowed = false
	_enqueue(EV_DASH_ENDED, 0, 0, 0, keep)
	if not blocked_into_wall and not grounded and keep > 0.0:
		_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_DASH_MOMENTUM)


func _set_state(next_state: int) -> void:
	var previous: int = current_state
	if previous == next_state:
		return
	_state_exit(previous)
	current_state = next_state
	time_in_state = 0.0
	_enqueue(EV_STATE_CHANGED, previous, next_state)
	_state_enter(next_state)


func _apply_horizontal_drive() -> void:
	var dt: float = delta_time
	var mv: Vector2 = _current_input.move
	if space_2d:
		mv.y = 0.0
	var dz: float = config.input_deadzone
	var has_input: bool = mv.length_squared() > dz * dz

	# The launch arc is kept during the lockout.
	if wall_jump_lockout_timer > 0.0:
		return

	if not has_input:
		var decel: float = config.ground_deceleration if current_state == GROUNDED else config.air_deceleration
		var brake: float = decel * dt
		planar_velocity = Vector2(approach(planar_velocity.x, 0.0, brake), approach(planar_velocity.y, 0.0, brake))
		return

	var dir: Vector2 = mv.normalized()
	var turning: bool = planar_velocity.dot(dir) < 0.0
	var accel: float
	if current_state == GROUNDED:
		accel = config.ground_turn_acceleration if turning else config.ground_acceleration
	else:
		accel = config.air_turn_acceleration if turning else config.air_acceleration

	var max_speed: float = config.max_speed
	if _is_in_apex_window():
		max_speed *= config.apex_speed_bonus

	var target: Vector2 = dir * max_speed
	var limit: float = accel * dt
	planar_velocity = Vector2(
		approach(planar_velocity.x, target.x, limit),
		approach(planar_velocity.y, target.y, limit))


## Spec 5.2, first match wins. Returns the gravity scale that was used.
func _apply_gravity() -> float:
	var dt: float = delta_time
	if current_state == DASH:
		return 0.0

	var scale: float
	if vertical_velocity > 0.0 and not _current_input.jump_held:
		scale = config.jump_cut_gravity_multiplier
		vertical_velocity -= config.base_gravity_magnitude() * scale * dt
	elif _is_in_apex_window():
		scale = config.apex_gravity_multiplier
		vertical_velocity -= config.base_gravity_magnitude() * scale * dt
		if not apex_hang_reported:
			apex_hang_reported = true
			_enqueue(EV_FORGIVENESS, 0, 0, FORGIVE_APEX)
	elif vertical_velocity < 0.0:
		scale = config.fall_gravity_multiplier
		vertical_velocity -= config.base_gravity_magnitude() * scale * dt
	else:
		scale = 1.0
		vertical_velocity -= config.base_gravity_magnitude() * scale * dt
	return scale


## Spec 7.1. Used by ground, coyote and buffered jumps.
func _apply_jump() -> void:
	vertical_velocity = config.initial_jump_velocity()
	coyote_timer = 0.0
	jump_buffer_timer = 0.0
	jump_held_at_takeoff = _current_input.jump_held
	apex_window_allowed = true
	corner_correction_reported = false
	apex_hang_reported = false
	last_jump_used_coyote = false
	last_jump_used_buffer = false


## Spec 8.
func _apply_wall_jump() -> void:
	var impulse: Vector2 = config.wall_jump_velocity
	var along_wall := planar_velocity - wall_direction * planar_velocity.dot(wall_direction)
	planar_velocity = along_wall - wall_direction * impulse.x
	vertical_velocity = impulse.y
	wall_jump_lockout_timer = config.wall_jump_control_lock_time
	coyote_timer = 0.0
	jump_buffer_timer = 0.0
	apex_window_allowed = true
	last_jump_used_coyote = false
	last_jump_used_buffer = false
	last_wall_jump_impulse = Vector2(planar_velocity.x, vertical_velocity)


func _resolve_dash_direction() -> Vector2:
	var mv: Vector2 = _current_input.move
	var dz: float = config.input_deadzone
	if space_2d:
		if not config.allow_diagonal_dash:
			var x: float = signf(mv.x) if mv.x != 0.0 else 1.0
			return Vector2(x, 0.0)
		if mv.length_squared() <= dz * dz:
			return Vector2(1.0, 0.0)
		return mv.normalized()
	if not config.allow_diagonal_dash:
		if mv.length_squared() <= dz * dz:
			return _fallback_facing()
		if abs(mv.x) >= abs(mv.y):
			return Vector2(signf(mv.x), 0.0)
		return Vector2(0.0, signf(mv.y))
	if mv.length_squared() <= dz * dz:
		return _fallback_facing()
	return mv.normalized()


func _fallback_facing() -> Vector2:
	var dz: float = config.input_deadzone
	if not space_2d and planar_velocity.length_squared() > dz * dz:
		return planar_velocity.normalized()
	return Vector2(1.0, 0.0)


func _apply_locked_velocity(scale: float) -> void:
	var speed: float = config.dash_speed * scale
	var dir: Vector2 = dash_direction
	if space_2d:
		planar_velocity = Vector2(dir.x * speed, 0.0)
		vertical_velocity = dir.y * speed
	else:
		planar_velocity = dir * speed
		vertical_velocity = 0.0


func _is_in_apex_window() -> bool:
	return apex_window_allowed \
		and current_state != GROUNDED \
		and current_state != DASH \
		and abs(vertical_velocity) <= config.apex_velocity_threshold


## Spec 11.4. Never overshoots.
static func approach(current: float, target: float, max_delta: float) -> float:
	var delta: float = target - current
	if abs(delta) <= max_delta:
		return target
	return current + (max_delta if delta > 0.0 else -max_delta)


func _enqueue(ev_type: int, old_state: int = 0, new_state: int = 0, reason: int = 0, value_a: float = 0.0, value_b: float = 0.0, int_a: int = 0) -> void:
	var index: int = (_event_head + _event_count) % EVENT_CAPACITY
	if _event_count == EVENT_CAPACITY:
		_event_head = (_event_head + 1) % EVENT_CAPACITY
		index = (_event_head + EVENT_CAPACITY - 1) % EVENT_CAPACITY
		_dropped_event_count += 1
	else:
		_event_count += 1
	_ev_type[index] = ev_type
	_ev_old[index] = old_state
	_ev_new[index] = new_state
	_ev_reason[index] = reason
	_ev_a[index] = value_a
	_ev_b[index] = value_b
	_ev_int[index] = int_a


func _clear_events() -> void:
	_event_head = 0
	_event_count = 0


func _drain_events() -> void:
	for i in _event_count:
		var index: int = (_event_head + i) % EVENT_CAPACITY
		match _ev_type[index]:
			EV_STATE_CHANGED:
				state_changed.emit(_ev_old[index], _ev_new[index])
			EV_JUMPED:
				if _ev_int[index] == 1:
					air_jumped.emit()
				else:
					jumped.emit()
			EV_LANDED:
				landed.emit(_ev_a[index])
			EV_WALL_JUMPED:
				wall_jumped.emit(_ev_int[index])
			EV_DASH_STARTED:
				dash_started.emit(Vector2(_ev_a[index], _ev_b[index]))
			EV_DASH_ENDED:
				dash_ended.emit(_ev_a[index])
			EV_FORGIVENESS:
				forgiveness_triggered.emit(_ev_reason[index])
	_clear_events()


func _publish_snapshot() -> void:
	var total_speed: float = planar_velocity.length() + abs(vertical_velocity)
	snapshot.state = current_state
	snapshot.planar_velocity = planar_velocity
	snapshot.vertical_velocity = vertical_velocity
	snapshot.speed = total_speed
	snapshot.remaining_coyote_time = coyote_timer
	snapshot.remaining_jump_buffer_time = jump_buffer_timer
	snapshot.remaining_dash_cooldown = dash_cooldown_timer
	snapshot.remaining_wall_stick_time = wall_stick_timer
	snapshot.remaining_wall_jump_lockout = wall_jump_lockout_timer
	snapshot.air_dashes_remaining = air_dashes_remaining
	snapshot.air_jumps_remaining = air_jumps_remaining
	snapshot.is_at_jump_apex = _is_in_apex_window()
	snapshot.is_grounded = grounded
	snapshot.wall_normal_x = wall_normal_x
	snapshot.last_jump_used_coyote = last_jump_used_coyote
	snapshot.last_jump_used_buffer = last_jump_used_buffer
	snapshot.time_in_state = time_in_state
	snapshot.time = time
	snapshot.tick_count = tick_count
	snapshot.dropped_ticks = dropped_ticks
	snapshot.dropped_event_count = _dropped_event_count


static func state_name(s: int) -> String:
	match s:
		GROUNDED: return "Grounded"
		AIRBORNE: return "Airborne"
		WALL_SLIDE: return "WallSlide"
		DASH: return "Dash"
		_: return "?"


static func forgiveness_reason_name(reason: int) -> String:
	match reason:
		FORGIVE_COYOTE: return "Coyote"
		FORGIVE_BUFFER: return "Buffer"
		FORGIVE_CORNER: return "CornerCorrection"
		FORGIVE_WALL_STICK: return "WallStick"
		FORGIVE_APEX: return "ApexHang"
		FORGIVE_DASH_MOMENTUM: return "DashMomentum"
		_: return "None"
