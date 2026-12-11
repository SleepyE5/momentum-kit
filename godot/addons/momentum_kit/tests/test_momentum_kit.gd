extends SceneTree
## Headless test suite. Prints PASS and FAIL totals and exits 1 on any failure. Run with: godot --headless
## --path . --script res://addons/momentum_kit/tests/test_momentum_kit.gd

# Preloaded so the suite does not depend on the editor's class cache.
const SM := preload("res://addons/momentum_kit/core/motor_state_machine.gd")
const CFG := preload("res://addons/momentum_kit/core/motor_config.gd")
const INP := preload("res://addons/momentum_kit/core/motor_frame_input.gd")
const CON := preload("res://addons/momentum_kit/core/motor_contact.gd")
const LCM := preload("res://addons/momentum_kit/core/locomotion_math.gd")
const TD2 := preload("res://addons/momentum_kit/nodes/momentum_top_down_motor_2d.gd")
const TD3 := preload("res://addons/momentum_kit/nodes/momentum_top_down_motor_3d.gd")
const FP3 := preload("res://addons/momentum_kit/nodes/momentum_first_person_motor_3d.gd")
const TP3 := preload("res://addons/momentum_kit/nodes/momentum_third_person_motor_3d.gd")
const PB2 := preload("res://addons/momentum_kit/nodes/momentum_body_2d.gd")
const PB3 := preload("res://addons/momentum_kit/nodes/momentum_body_3d.gd")
const FLM := preload("res://addons/momentum_kit/core/flow_model.gd")
const FLOW := preload("res://addons/momentum_kit/helpers/momentum_flow_meter.gd")

const VEL_TOL := 0.02      # spec 12 velocity tolerance
const HEIGHT_TOL := 0.02   # spec 12 height tolerance
const DERIVED_TOL := 0.0001  # spec 12.1 derived-constant tolerance
const TINY := 0.0001       # locomotion maths: same arithmetic, same answer
const COARSE := 0.05       # after a bounded turn that had time to arrive

var _passed := 0
var _failed := 0
var _dt := 1.0 / 60.0
var _nodes: Array[Node] = []
var _started := false


class ForgivenessProbe extends RefCounted:
	var count := 0
	var last_reason := -1
	func on(reason: int) -> void:
		count += 1
		last_reason = reason


func _initialize() -> void:
	print("== Momentum Kit ==")
	_test_derived_constants()
	_test_full_hold()
	_test_hang_counterfactual()
	_test_short_hop()
	_test_release_sweep()
	_test_coyote()
	_test_buffer()
	_test_dash_ground()
	_test_air_dash_budget()
	_test_wall_slide()
	_test_wall_jump()
	_test_wall_stick_grace()
	_test_dash_into_wall()
	_test_press_between_ticks()
	_test_air_jump()
	_test_shipped_profile()
	_test_locomotion_math()
	_test_flow_model()
	# Nodes need a tree, so the rest runs from the first _process.


func _process(_delta: float) -> bool:
	if not _started:
		_started = true
		_run_node_tests()
	return false


func _run_node_tests() -> void:
	_test_top_down_2d()
	_test_top_down_3d()
	_test_first_person_3d()
	_test_third_person_3d()
	await _test_platformer_body_2d()
	await _test_platformer_body_3d()
	await _test_top_down_2d_slides()
	await _test_walls_on_any_side()
	await _test_slope_and_one_way()
	await _test_respawn_and_landing()
	await _test_dash_follows_facing()
	await _test_flow_meter()
	for node in _nodes:
		node.free()
	_nodes.clear()
	print("")
	print("PASS: %d" % _passed)
	print("FAIL: %d" % _failed)
	quit(0 if _failed == 0 else 1)


func _spawn(motor: Node) -> Node:
	root.add_child(motor)
	_nodes.append(motor)
	return motor


## Freed at the end of the run.
func _owned(motor: Node) -> Node:
	_nodes.append(motor)
	return motor


func _check(condition: bool, label: String) -> void:
	if condition:
		_passed += 1
		print("PASS: " + label)
	else:
		_failed += 1
		print("FAIL: " + label)


func _near(a: float, b: float, tol: float) -> bool:
	return absf(a - b) <= tol


func _fresh_machine() -> MomentumStateMachine:
	var cfg: MomentumConfig = CFG.create_default()
	var sm: MomentumStateMachine = SM.new()
	sm.setup(cfg, true)
	return sm


# spec 12.1
func _test_derived_constants() -> void:
	var cfg: MomentumConfig = CFG.create_default()
	_check(_near(cfg.base_gravity_magnitude(), 55.555556, DERIVED_TOL),
		"12.1 base_gravity_magnitude = 55.555556 (got %.6f)" % cfg.base_gravity_magnitude())
	_check(_near(cfg.initial_jump_velocity(), 20.000000, DERIVED_TOL),
		"12.1 initial_jump_velocity = 20.0")
	_check(_near(cfg.time_to_fall_from_apex(), 0.280260, DERIVED_TOL),
		"12.1 time_to_fall_from_apex = 0.280260 (got %.6f)" % cfg.time_to_fall_from_apex())
	_check(_near(cfg.dash_end_velocity(), 13.200000, DERIVED_TOL),
		"12.1 dash_end_velocity = 13.2")


# spec 12.2 full-hold jump tick table
## Takes off on tick 1 and integrates height. Jump is held until `release_tick`.
func _simulate_jump(release_tick: int, apex_override: float, steps: int) -> Dictionary:
	var cfg: MomentumConfig = CFG.create_default()
	if apex_override > 0.0:
		cfg.apex_gravity_multiplier = apex_override
	var sm: MomentumStateMachine = SM.new()
	sm.setup(cfg, true)
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = cfg.time_step
	var y := 0.0
	var rows := {}
	var peak := -1.0e9
	var peak_tick := 0
	for t in range(1, steps + 1):
		var held: bool = t < release_tick
		input.set_state(Vector2.ZERO, t == 1, held, false)
		var grounded: bool = (t == 1)
		sm.tick(dt, input, grounded, 0, contact)
		var vy: float = sm.vertical_velocity
		y += vy * dt
		rows[t] = [vy, y]
		if y > peak:
			peak = y
			peak_tick = t
	return {"rows": rows, "peak": peak, "peak_tick": peak_tick}


func _check_row(rows: Dictionary, tick: int, exp_v: float, exp_y: float) -> void:
	var pair: Array = rows[tick]
	var ok_v: bool = _near(pair[0], exp_v, VEL_TOL)
	var ok_y: bool = _near(pair[1], exp_y, HEIGHT_TOL)
	_check(ok_v and ok_y,
		"12.2 tick %d vy=%.3f y=%.3f (exp %.3f/%.3f)" % [tick, pair[0], pair[1], exp_v, exp_y])


func _test_full_hold() -> void:
	var r := _simulate_jump(1000, 0.0, 40)
	var rows: Dictionary = r["rows"]
	_check_row(rows, 1, 19.074074, 0.317901)
	_check_row(rows, 2, 18.148148, 0.620370)
	_check_row(rows, 4, 16.296296, 1.179012)
	_check_row(rows, 5, 15.370370, 1.435185)
	_check_row(rows, 10, 10.740741, 2.484568)
	_check_row(rows, 15, 6.111111, 3.148148)
	_check_row(rows, 19, 2.407407, 3.401235)
	_check_row(rows, 20, 1.481481, 3.425926)
	_check_row(rows, 21, 1.064815, 3.443673)
	_check_row(rows, 23, 0.231481, 3.458333)
	_check_row(rows, 24, -0.185185, 3.455247)
	_check_row(rows, 29, -2.268519, 3.335461)
	_check_row(rows, 30, -3.796296, 3.272189)
	_check_row(rows, 32, -6.851852, 3.069257)
	var apex_ok: bool = _near(r["peak"], 3.458333, 0.05)
	var tick_ok: bool = absi(r["peak_tick"] - 23) <= 2
	_check(apex_ok and tick_ok,
		"12.2 apex %.4f m at tick %d (exp 3.4583 +- 0.05 @ tick 23 +- 2)" % [r["peak"], r["peak_tick"]])
	# Hang window must be entered at tick 21 and left at tick 30.
	_check(rows[20][0] <= 2.2 + 1e-4, "12.2 hang enters at tick 21 (v_20 <= 2.2)")
	_check(rows[30][0] < -2.2, "12.2 hang leaves at tick 30 (v < -2.2, branch 4)")


func _test_hang_counterfactual() -> void:
	var no_hang := _simulate_jump(1000, 1.0, 40)
	var with_hang := _simulate_jump(1000, 0.0, 40)
	_check(_near(no_hang["peak"], 3.435, 0.05),
		"12.2 counterfactual no-hang apex %.4f m (exp 3.435)" % no_hang["peak"])
	_check(no_hang["peak_tick"] <= 22,
		"12.2 counterfactual no-hang apex tick %d (exp 21 +- 1)" % no_hang["peak_tick"])
	var delta_height: float = with_hang["peak"] - no_hang["peak"]
	var delta_ticks: int = with_hang["peak_tick"] - no_hang["peak_tick"]
	_check(delta_height > 0.0 and delta_ticks > 0,
		"12.2 hang lift positive (+%.4f m, +%d ticks)" % [delta_height, delta_ticks])


# spec 12.3 short hop
func _test_short_hop() -> void:
	var r := _simulate_jump(5, 0.0, 40)
	var rows: Dictionary = r["rows"]
	_check_row(rows, 4, 16.296296, 1.179012)
	_check_row(rows, 5, 13.703704, 1.407407)
	_check_row(rows, 8, 5.925926, 1.833333)
	_check_row(rows, 10, 0.740741, 1.901235)
	_check_row(rows, 11, -1.851852, 1.870370)
	_check_row(rows, 12, -2.268519, 1.832562)
	_check_row(rows, 13, -3.796296, 1.769290)
	var apex: float = r["peak"]
	var full := _simulate_jump(1000, 0.0, 40)
	var cfg: MomentumConfig = CFG.create_default()
	_check(apex >= 1.65 and apex <= 2.05, "12.3 short-hop apex %.3f in [1.65, 2.05]" % apex)
	_check(apex < full["peak"] - 1.2, "12.3 short-hop < full-hold - 1.2")
	_check(apex > 0.45 * cfg.jump_height, "12.3 short-hop > 0.45 * jump_height (tap is still a hop)")
	_check(r["peak_tick"] <= full["peak_tick"] - 10, "12.3 short-hop peak tick <= full - 10")


func _test_release_sweep() -> void:
	var apexes: Array[float] = []
	for release in [2, 5, 10, 15, 1000]:
		var r := _simulate_jump(release, 0.0, 40)
		apexes.append(r["peak"])
	var monotonic := true
	for i in range(1, apexes.size()):
		if apexes[i] <= apexes[i - 1]:
			monotonic = false
	_check(monotonic, "12.3b apex monotonically increases across release sweep (tick2/5/10/15/full)")
	_check(_near(apexes[1], 1.901235, HEIGHT_TOL), "12.3b release tick 5 apex = 1.901 m")
	_check(_near(apexes[4], 3.458333, 0.05), "12.3b full hold apex = 3.458 m")


# spec 12.4 coyote
## Walks off a ledge and presses jump `press_after` ticks later.
func _simulate_coyote(press_after: int) -> Dictionary:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = sm.config.time_step
	var idle := 3
	var steps := idle + 12
	var probe := ForgivenessProbe.new()
	sm.forgiveness_triggered.connect(probe.on)
	var jumped := false
	var used_coyote := false
	for t in range(1, steps + 1):
		var grounded: bool = t <= idle
		var left_index: int = t - idle
		var pressed: bool = (left_index == press_after)
		input.set_state(Vector2.ZERO, pressed, pressed, false)
		sm.tick(dt, input, grounded, 0, contact)
		if pressed:
			jumped = sm.snapshot.last_jump_used_coyote
			used_coyote = sm.snapshot.last_jump_used_coyote
	return {"jumped": jumped, "used_coyote": used_coyote, "state": sm.snapshot.state, "probe": probe}


func _test_coyote() -> void:
	var on7 := _simulate_coyote(7)
	_check(on7["jumped"], "12.4 walk-off coyote press tick 7 fires jump")
	_check(on7["used_coyote"], "12.4 coyote press tick 7 sets LastJumpUsedCoyote")
	_check(on7["probe"].last_reason == SM.FORGIVE_COYOTE, "12.4 coyote fires OnForgivenessTriggered(Coyote)")
	var on8 := _simulate_coyote(8)
	_check(not on8["jumped"], "12.4 coyote press tick 8 does NOT jump")
	_check(on8["state"] == SM.AIRBORNE, "12.4 coyote tick 8 state stays Airborne")


# spec 12.4 buffer
## Falls until `land_tick`, pressing jump `press_before` ticks earlier.
func _simulate_buffer(press_before: int) -> Dictionary:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = sm.config.time_step
	var land_tick := 16
	var pressed_at := land_tick - press_before
	var used_buffer := false
	var jumped_on_land := false
	for t in range(1, land_tick + 1):
		var grounded: bool = (t == land_tick)
		var pressed: bool = (t == pressed_at)
		# Keep the synthetic body descending so it stays airborne until the landing tick.
		sm.vertical_velocity = -6.0
		input.set_state(Vector2.ZERO, pressed, pressed, false)
		sm.tick(dt, input, grounded, 0, contact)
		if t == land_tick:
			used_buffer = sm.snapshot.last_jump_used_buffer
			jumped_on_land = (sm.snapshot.state == SM.AIRBORNE and sm.vertical_velocity > 10.0)
	return {"used_buffer": used_buffer, "jumped": jumped_on_land}


func _test_buffer() -> void:
	var on8 := _simulate_buffer(8)
	_check(on8["jumped"], "12.4 buffer press 8 ticks before landing fires on landing tick")
	_check(on8["used_buffer"], "12.4 buffered jump sets LastJumpUsedBuffer")
	var on9 := _simulate_buffer(9)
	_check(not on9["jumped"], "12.4 buffer press 9 ticks before landing does NOT fire")


# spec 12.4 ground dash
func _test_dash_ground() -> void:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = sm.config.time_step
	var x := 0.0
	var x_at_10 := 0.0
	var exit_speed_11 := 0.0
	for t in range(1, 12):
		input.set_state(Vector2(1.0, 0.0), false, false, t == 1)
		sm.tick(dt, input, true, 0, contact)
		x += sm.planar_velocity.x * dt
		if t == 10:
			x_at_10 = x
			_check(sm.snapshot.state == SM.DASH, "12.4 tick 10 still dashing")
		if t == 11:
			exit_speed_11 = sm.last_dash_exit_speed
	_check(_near(x_at_10, 4.0, VEL_TOL), "12.4 dash distance over ticks 1-10 = 4.0 m (got %.3f)" % x_at_10)
	_check(_near(exit_speed_11, 13.2, DERIVED_TOL), "12.4 post-dash hand-off speed on tick 11 = 13.2 m/s")
	_check(sm.snapshot.state != SM.DASH, "12.4 tick 11 is the first non-dash tick")
	_check(sm.last_dash_exit_speed > sm.config.max_speed, "12.4 momentum 13.2 exceeds MaxSpeed 11.0")


# spec 12.4 air-dash budget
func _test_air_dash_budget() -> void:
	var sm := _fresh_machine()
	sm.config.dash_cooldown = 0.0  # isolate the budget from the cooldown gate
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = sm.config.time_step
	for t in range(1, 12):
		input.set_state(Vector2(1.0, 0.0), false, false, t == 1)
		sm.tick(dt, input, false, 0, contact)  # never grounded -> air dash
	_check(sm.snapshot.air_dashes_remaining == 0, "12.4 air dash consumes one air dash")
	# Second air dash without landing is refused (state never becomes Dash again).
	var became_dash_again := false
	for t in range(12, 20):
		input.set_state(Vector2(1.0, 0.0), false, false, t == 12)
		sm.tick(dt, input, false, 0, contact)
		if sm.snapshot.state == SM.DASH:
			became_dash_again = true
	_check(not became_dash_again, "12.4 second air dash without landing refused")
	_check(sm.snapshot.air_dashes_remaining == 0, "12.4 AirDashesRemaining stays 0 after refusal")


# spec 12.4 wall slide
func _test_wall_slide() -> void:
	# Start airborne: one transition per tick, so a grounded start would enter the slide a tick late.
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = sm.config.time_step
	input.set_state(Vector2.ZERO, false, false, false)
	# Entry brake: a fast fall is caught to -WallSlideMaxSpeed on the entry tick.
	sm.reset(SM.AIRBORNE)
	sm.vertical_velocity = -20.0
	sm.tick(dt, input, false, -1, contact)
	_check(sm.snapshot.state == SM.WALL_SLIDE, "12.4 descending into wall enters WallSlide")
	_check(_near(sm.vertical_velocity, -3.2, DERIVED_TOL), "12.4 entry brake -20 -> -3.2 on entry tick")
	sm.tick(dt, input, false, -1, contact)
	_check(_near(sm.vertical_velocity, -3.2, DERIVED_TOL), "12.4 still -3.2 on following tick (cap not a target)")

	# Recovery: re-touching a wall already slower than the cap accelerates down over ~3 ticks.
	var sm2 := _fresh_machine()
	sm2.reset(SM.AIRBORNE)
	sm2.vertical_velocity = -2.0
	var reached := false
	for t in range(1, 5):
		sm2.tick(dt, input, false, -1, contact)
		if _near(sm2.vertical_velocity, -3.2, DERIVED_TOL) and not reached:
			reached = true
			_check(t <= 3, "12.4 recovery -2.0 reaches -3.2 by tick 3 (got tick %d)" % t)
	_check(reached, "12.4 recovery reaches -3.2 within the window")


# spec 12.4 wall jump
func _test_wall_jump() -> void:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	var dt: float = sm.config.time_step
	sm.reset(SM.AIRBORNE)
	sm.vertical_velocity = -8.0
	input.set_state(Vector2.ZERO, false, true, false)
	sm.tick(dt, input, false, -1, contact)  # enter WallSlide against a wall at WallNormalX = -1
	_check(sm.snapshot.state == SM.WALL_SLIDE, "12.4 pre: in WallSlide")
	input.set_state(Vector2.ZERO, true, true, false)
	sm.tick(dt, input, false, -1, contact)  # jump press -> wall jump
	var impulse: Vector2 = sm.last_wall_jump_impulse
	_check(_near(impulse.x, 12.5, DERIVED_TOL), "12.4 wall jump from wall -1 -> v.x = +12.5")
	_check(_near(impulse.y, 15.5, DERIVED_TOL), "12.4 wall jump -> v.y = 15.5")
	_check(_near(sm.snapshot.remaining_wall_jump_lockout, 0.14, DERIVED_TOL),
		"12.4 wall jump sets WallJumpLockout = 0.14")
	_check(sm.snapshot.state == SM.AIRBORNE, "12.4 wall jump transitions to Airborne")
	# During lockout the horizontal velocity is frozen (drive returns early).
	var frozen_before: float = sm.planar_velocity.x
	input.set_state(Vector2(-1.0, 0.0), false, true, false)  # hold input opposite the launch
	sm.tick(dt, input, false, -1, contact)
	_check(_near(sm.planar_velocity.x, frozen_before, DERIVED_TOL),
		"12.4 velocity frozen during WallJumpLockout despite opposing input")


func _test_wall_stick_grace() -> void:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	sm.reset(SM.AIRBORNE)
	sm.vertical_velocity = -8.0
	sm.tick(_dt, input, false, 1, contact)
	sm.tick(_dt, input, false, 0, contact)
	_check(sm.snapshot.state == SM.WALL_SLIDE and sm.snapshot.wall_normal_x == 1,
		"8 the wall side is kept during the stick grace")
	input.set_state(Vector2.ZERO, true, true, false)
	sm.tick(_dt, input, false, 0, contact)
	_check(_near(sm.planar_velocity.x, -12.5, DERIVED_TOL), "8 a wall jump during the grace still launches away")
	_check(not sm.snapshot.last_jump_used_buffer, "8 a direct press is not reported as buffered")


func _test_dash_into_wall() -> void:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	var contact: MomentumContact = CON.new()
	input.set_state(Vector2.RIGHT, false, false, true)
	sm.tick(_dt, input, true, 0, contact)
	contact.blocked_planar = true
	input.set_state(Vector2.ZERO, false, false, false)
	sm.tick(_dt, input, true, 1, contact)
	_check(sm.snapshot.state == SM.GROUNDED, "10 a dash ends on the tick after it hits a wall")
	_check(_near(sm.planar_velocity.x, 0.0, DERIVED_TOL), "10 a dash into a wall keeps no momentum")


func _test_air_jump() -> void:
	for allowed: int in [0, 1]:
		var sm := _fresh_machine()
		sm.config.max_air_jumps = allowed
		sm.reset(SM.GROUNDED)
		var input: MomentumFrameInput = INP.new()
		var contact: MomentumContact = CON.new()
		var counts := [0, 0]
		sm.jumped.connect(func() -> void: counts[0] += 1)
		sm.air_jumped.connect(func() -> void: counts[1] += 1)
		input.set_state(Vector2.ZERO, true, true, false)
		sm.tick(_dt, input, true, 0, contact)
		for press in 2:
			input.set_state(Vector2.ZERO, false, true, false)
			for i in 10:
				sm.tick(_dt, input, false, 0, contact)
			input.set_state(Vector2.ZERO, true, true, false)
			sm.tick(_dt, input, false, 0, contact)
		_check(counts == [1, allowed], "7.2 %d air jumps allowed (got %s)" % [allowed, counts])
		_check(sm.snapshot.air_jumps_remaining == 0, "7.2 air jumps are used up")


func _test_press_between_ticks() -> void:
	var sm := _fresh_machine()
	var input: MomentumFrameInput = INP.new()
	sm.grounded = true
	input.set_state(Vector2.ZERO, true, true, false)
	sm.update_fixed(0.004, input)
	_check(sm.tick_count == 0, "11.1 a short frame runs no tick")
	input.set_state(Vector2.ZERO, false, true, false)
	for i in 4:
		sm.grounded = true
		sm.update_fixed(0.004, input)
	_check(sm.vertical_velocity > 10.0, "11.1 a press on a frame with no tick still jumps")


# spec 3: the one profile the kit ships
func _test_shipped_profile() -> void:
	var cfg: MomentumConfig = CFG.create_default()
	_check(_near(cfg.max_speed, 11.0, DERIVED_TOL), "3 MaxSpeed 11.0")
	_check(_near(cfg.ground_acceleration, 95.0, DERIVED_TOL), "3 GroundAccel 95.0")
	_check(_near(cfg.ground_deceleration, 110.0, DERIVED_TOL), "3 GroundDecel 110.0")
	_check(_near(cfg.ground_turn_acceleration, 150.0, DERIVED_TOL), "3 GroundTurn 150.0")
	_check(_near(cfg.coyote_time, 0.12, DERIVED_TOL), "3 Coyote 0.12")
	_check(_near(cfg.jump_buffer_time, 0.14, DERIVED_TOL), "3 Buffer 0.14")
	_check(_near(cfg.jump_cut_gravity_multiplier, 2.8, DERIVED_TOL), "3 CutGM 2.8")
	_check(_near(cfg.fall_gravity_multiplier, 1.65, DERIVED_TOL), "3 FallGM 1.65")
	_check(_near(cfg.apex_gravity_multiplier, 0.45, DERIVED_TOL), "3 ApexGM 0.45")
	_check(_near(cfg.apex_speed_bonus, 1.15, DERIVED_TOL), "3 ApexBonus 1.15")
	_check(_near(cfg.wall_jump_velocity.x, 12.5, DERIVED_TOL), "3 WallJump x 12.5")
	_check(_near(cfg.wall_jump_velocity.y, 15.5, DERIVED_TOL), "3 WallJump y 15.5")
	_check(_near(cfg.dash_speed, 24.0, DERIVED_TOL), "3 DashSpeed 24.0")
	_check(_near(cfg.dash_duration, 0.16, DERIVED_TOL), "3 DashDuration 0.16")
	_check(_near(cfg.dash_cooldown, 0.25, DERIVED_TOL), "3 DashCooldown 0.25")
	# 12.5: the jump envelope is fixed, whatever else is edited.
	_check(_near(cfg.base_gravity_magnitude(), 55.555556, DERIVED_TOL), "12.5 base gravity 55.555556 from the profile")
	_check(_near(cfg.initial_jump_velocity(), 20.0, DERIVED_TOL), "12.5 initial jump velocity 20.0 from the profile")

	# Two independently created configs are the same config: the profile is the class, not an asset.
	_check(_changed_fields(CFG.create_default(), CFG.create_default()).is_empty(),
		"3 two fresh configs agree field for field")

	# A hand edit is exactly that, and reset_to_defaults is the whole undo.
	var edited: MomentumConfig = CFG.create_default()
	edited.max_speed = 42.0
	edited.coyote_time = 0.5
	edited.wall_jump_velocity = Vector2(3.0, 4.0)
	_check(_changed_fields(CFG.create_default(), edited).size() == 3,
		"3 three hand edits read as three changed fields")
	edited.reset_to_defaults()
	var left := _changed_fields(CFG.create_default(), edited)
	_check(left.is_empty(), "3 reset_to_defaults undoes every hand edit (left: %s)" % ", ".join(left))

	# Script writes bypass @export_range, so setup() has to clamp.
	var wild: MomentumConfig = CFG.create_default()
	wild.time_to_jump_apex = 0.0
	wild.units_per_meter = 0.0
	wild.clamp_fields()
	_check(wild.time_to_jump_apex >= 0.05 and wild.units_per_meter >= 1.0,
		"3.2 clamp_fields keeps a script write inside the formulas")
	var through_setup: MomentumStateMachine = SM.new()
	var wild_cfg: MomentumConfig = CFG.create_default()
	wild_cfg.time_to_jump_apex = 0.0
	through_setup.setup(wild_cfg, true)
	_check(through_setup.config.time_to_jump_apex >= 0.05,
		"3.2 setup() funnels every config through the clamp")


func _flow_run(model: MomentumFlowModel, ticks: int, speed_ratio: float, holding: bool = false) -> void:
	for i in ticks:
		model.tick(_dt, speed_ratio, holding)


# docs/flow-meter.md
func _test_flow_model() -> void:
	var model: MomentumFlowModel = FLM.new()
	_flow_run(model, 60, 1.0)
	_check(_near(model.value, 0.5, TINY), "flow: half full after one second at speed")
	_flow_run(model, 90, 1.0)
	_check(_near(model.value, 1.0, TINY), "flow: capped at 1")

	model = FLM.new()
	_flow_run(model, 120, FLM.D_BUILD_SPEED_RATIO - 0.01)
	_check(model.value == 0.0, "flow: no build below the speed ratio")

	model = FLM.new()
	model.add(1.0)
	_flow_run(model, 23, 0.0)
	_check(_near(model.value, 1.0, TINY), "flow: no drain inside the decay delay")
	_flow_run(model, 60, 0.0)
	_check(model.value < 1.0, "flow: drains after the decay delay")
	_flow_run(model, 120, 0.0)
	_check(model.value == 0.0, "flow: floored at 0")

	model = FLM.new()
	model.add(0.5)
	_flow_run(model, 120, 0.0, true)
	_flow_run(model, 120, 1.0, true)
	_check(_near(model.value, 0.5, TINY), "flow: holding neither builds nor drains")

	model = FLM.new()
	model.add(1.0)
	_flow_run(model, 20, 0.0)
	_flow_run(model, 1, 0.0, true)
	_flow_run(model, 20, 0.0)
	_check(_near(model.value, 1.0, TINY), "flow: holding restarts the decay delay")

	model = FLM.new()
	model.on_jumped(false)
	_check(model.value == 0.0, "flow: a jump with no landing is not a chain")
	model.on_landed()
	_flow_run(model, 8, 0.0)
	model.on_jumped(false)
	_check(_near(model.value, FLM.D_CHAIN_JUMP_BONUS, TINY), "flow: a jump 0.13 s after landing is a chain")
	model.on_landed()
	_flow_run(model, 10, 0.0)
	model.on_jumped(false)
	_check(_near(model.value, FLM.D_CHAIN_JUMP_BONUS, TINY), "flow: a jump 0.17 s after landing is not")

	model = FLM.new()
	model.on_jumped(true)
	model.on_wall_jumped()
	model.on_dash_started()
	var expected: float = FLM.D_AIR_JUMP_BONUS + FLM.D_WALL_JUMP_BONUS + FLM.D_DASH_BONUS
	_check(_near(model.value, expected, TINY), "flow: air jump, wall jump and dash add their bonuses")

	model = FLM.new()
	model.add(0.5)
	model.on_dash_ended(false)
	_check(_near(model.value, 0.5, TINY), "flow: a clean dash end costs nothing")
	model.on_dash_ended(true)
	_check(_near(model.value, 0.5 - FLM.D_WALL_BONK_PENALTY, TINY), "flow: a dash into a wall costs flow")

	model.on_landed()
	model.reset()
	model.on_jumped(false)
	_check(model.value == 0.0, "flow: reset empties the meter and forgets the landing")


func _changed_fields(a: MomentumConfig, b: MomentumConfig) -> Array[String]:
	var out: Array[String] = []
	for prop in a.get_property_list():
		if prop.usage & PROPERTY_USAGE_SCRIPT_VARIABLE and a.get(prop.name) != b.get(prop.name):
			out.append(prop.name)
	return out


# locomotion-templates 2: the maths every non-platformer template shares
func _test_locomotion_math() -> void:
	# drive(): rate * dt on the way up, and it converges rather than oscillating around the target.
	var v := LCM.drive(Vector2.ZERO, Vector2(10.0, 0.0), 100.0, 50.0, 200.0, _dt)
	_check(_near(v.x, 1.6666667, TINY), "drive: 100 m/s^2 for one 1/60 s step is 1.6666667 (got %.7f)" % v.x)
	_check(_near(v.y, 0.0, TINY), "drive: the axis nobody asked for stays untouched")
	var held := Vector2.ZERO
	for i in 60:
		held = LCM.drive(held, Vector2(10.0, 0.0), 100.0, 50.0, 200.0, _dt)
	_check(_near(held.x, 10.0, TINY), "drive: one second at 100 m/s^2 covers the whole 10 m/s")

	# Same input for the same time gives the same velocity at any frame rate.
	var at60 := Vector2.ZERO
	var at120 := Vector2.ZERO
	for i in 60:
		at60 = LCM.drive(at60, Vector2(0.0, 7.5), 90.0, 90.0, 90.0, 1.0 / 60.0)
	for i in 120:
		at120 = LCM.drive(at120, Vector2(0.0, 7.5), 90.0, 90.0, 90.0, 1.0 / 120.0)
	_check(_near(at60.y, 7.5, TINY) and _near(at60.y, at120.y, TINY),
		"drive: 60 Hz and 120 Hz land on the same velocity (%.6f vs %.6f)" % [at60.y, at120.y])

	var hitch := LCM.drive(Vector2.ZERO, Vector2(5.0, 0.0), 1000.0, 1000.0, 1000.0, 1.0)
	_check(_near(hitch.x, 5.0, TINY), "drive: never overshoots, even at rate * dt = 1000")

	# The three branches: braking, turning, accelerating.
	var braked := LCM.drive(Vector2(10.0, 0.0), Vector2.ZERO, 100.0, 60.0, 240.0, _dt)
	_check(_near(braked.x, 9.0, TINY), "drive: letting go brakes at the deceleration rate (10 - 60/60)")
	var turned := LCM.drive(Vector2(10.0, 0.0), Vector2(-5.0, 0.0), 100.0, 60.0, 240.0, _dt)
	_check(_near(turned.x, 6.0, TINY), "drive: opposing input is a turnaround, not a brake (10 - 240/60)")
	var eased := LCM.drive(Vector2(10.0, 0.0), Vector2(4.0, 0.0), 120.0, 60.0, 240.0, _dt)
	_check(_near(eased.x, 9.0, TINY), "drive: a slower input ahead of the body brakes rather than turns")

	# Opposition is a dot product against the whole vector, so a diagonal across the body turns too.
	var current := Vector2(4.0, -4.0)
	var desired := Vector2(-2.0, 6.0)
	var diagonal := LCM.drive(current, desired, 120.0, 120.0, 10.0, _dt)
	var delta := desired - current
	var expected := current + delta.normalized() * minf(delta.length(), 10.0 * _dt)
	_check(_near(diagonal.x, expected.x, TINY) and _near(diagonal.y, expected.y, TINY),
		"drive: a diagonal behind the body takes the turn rate, branch for branch")
	_check(absf(diagonal.x - current.x) < 0.2, "drive: the slow rate here means the change is small")
	_check(LCM.drive(Vector2(3.0, 4.0), Vector2(3.0, 4.0), 100.0, 100.0, 100.0, _dt) == Vector2(3.0, 4.0),
		"drive: already at the target means no work and no jitter")

	# Gravity: velocity first, terminal on the fall side only, and the cap is a speed either sign.
	_check(_near(LCM.apply_gravity(0.0, 10.0, 0.1, 100.0), -1.0, TINY), "gravity: 0 - 10 * 0.1 in one step")
	_check(_near(LCM.apply_gravity(10.0, 10.0, 1.0, 100.0), 0.0, TINY), "gravity: a rise of 10 m/s spends it all in a second")
	var fall := 0.0
	for i in 600:
		fall = LCM.apply_gravity(fall, 50.0, _dt, 12.0)
	_check(_near(fall, -12.0, TINY), "gravity: a long fall settles on the cap and never past it")
	_check(_near(LCM.apply_gravity(-40.0, 50.0, 1.0, 12.0), -12.0, TINY)
		and _near(LCM.apply_gravity(-40.0, 50.0, 1.0, -12.0), -12.0, TINY),
		"gravity: the cap reads the same whatever sign it was authored with")
	_check(_near(LCM.apply_gravity(20.0, 50.0, 0.1, 5.0), 15.0, TINY),
		"gravity: an upward velocity far past the cap is left alone")

	# A camera looking straight down still moves at full speed.
	var straight_down := LCM.basis_move(Vector3(0.0, -1.0, 0.0), Vector3(1.0, 0.0, 0.0), Vector2(0.0, 1.0))
	_check(_near(straight_down.x, 0.0, TINY) and _near(straight_down.y, -1.0, TINY),
		"basis: a camera looking straight down still walks at full speed, north")
	var diagonal_input := LCM.basis_move(Vector3(0.0, 0.0, -1.0), Vector3(1.0, 0.0, 0.0), Vector2(1.0, 1.0))
	_check(_near(diagonal_input.length(), 1.0, TINY) and _near(diagonal_input.x, 0.7071068, TINY)
		and _near(diagonal_input.y, -0.7071068, TINY),
		"basis: a diagonal stays inside the unit circle, so it cannot outrun a straight line")
	var ordinary := LCM.basis_move(Vector3(0.0, 0.0, -1.0), Vector3(1.0, 0.0, 0.0), Vector2(0.0, 1.0))
	_check(_near(ordinary.y, -1.0, TINY) and _near(ordinary.x, 0.0, TINY),
		"basis: an upright camera's forward is -Z, so stick-forward is a step north rather than a turn")

	# Turn: bounded, short way round, and zero means freeze rather than snap.
	_check(_near(LCM.turn_toward(0.0, 90.0, 60.0, _dt), 1.0, TINY), "turn: 60 degrees per second is one degree a frame")
	_check(_near(LCM.turn_toward(350.0, 10.0, 3600.0, _dt), 10.0, TINY), "turn: 350 to 10 goes the short way through 360")
	_check(_near(LCM.turn_toward(0.0, -170.0, 0.0, _dt), 0.0, TINY), "turn: rate zero freezes the facing")
	_check(_near(LCM.turn_toward(0.0, -170.0, 100000.0, _dt), -170.0, TINY), "turn: a huge rate is the snap")

	# Input shaping: cut the rest position, keep the range, keep the meaning of full tilt.
	_check(LCM.with_deadzone(Vector2(0.04, 0.0), 0.05) == Vector2.ZERO, "deadzone: a 0.04 nudge at 0.05 is nothing")
	_check(_near(LCM.with_deadzone(Vector2(0.5, 0.0), 0.25).x, 0.3333333, TINY),
		"deadzone: a half tilt rescales rather than truncating ((0.5 - 0.25) / 0.75)")
	_check(_near(LCM.with_deadzone(Vector2(0.0, -1.0), 0.25).y, -1.0, TINY), "deadzone: full tilt still reads as full")
	var raw := Vector2(0.31, -0.77)
	var passed := LCM.with_deadzone(raw, 0.0)
	_check(_near(passed.x, raw.x, TINY) and _near(passed.y, raw.y, TINY), "deadzone: 0 is a pass-through")
	_check(not LCM.has_intent(Vector2(0.04, 0.0), 0.05) and LCM.has_intent(Vector2(0.06, 0.0), 0.05),
		"intent: one threshold, read the same way by every motor")
	_check(not LCM.has_intent(Vector2.ZERO, 0.0), "intent: rest is never intent, even with no deadzone")
	var clamped := LCM.clamp_to_circle(Vector2(3.0, 4.0), 2.5)
	_check(_near(clamped.length(), 2.5, TINY) and _near(clamped.x / clamped.length(), 0.6, TINY)
		and _near(clamped.y / clamped.length(), 0.8, TINY),
		"clamp: a vector past the cap is scaled, not rotated")
	_check(_near(LCM.approach(2.0, 9.0, 3.0), 5.0, TINY), "approach: moves by at most the given amount")


## Runs `simulate` for a number of frames and integrates the position.
func _drive_frames(motor: Node, frames: int, args: Array) -> Vector3:
	var moved := Vector3.ZERO
	var dt: float = args[0]
	for i in frames:
		motor.callv("simulate", args)
		var planar: Vector2 = motor.planar_velocity
		if motor is Node2D:
			moved += Vector3(planar.x, planar.y, 0.0) * dt
		else:
			moved += Vector3(planar.x, motor.vertical_velocity, planar.y) * dt
	return moved


# locomotion-templates 3.1: top-down 2D
func _test_top_down_2d() -> void:
	var m: MomentumTopDownMotor2D = _owned(TD2.new())
	var moved := _drive_frames(m, 60, [_dt, Vector2(1.0, 0.0), false])
	_check(_near(m.planar_velocity.x, 4.5, TINY) and _near(m.planar_velocity.y, 0.0, TINY),
		"td2d: one second of input reaches the authored 4.5 m/s and nothing else")
	_check(moved.x > 2.0 and _near(moved.y, 0.0, TINY), "td2d: covers ground on the axis asked for")
	_check(_near(m.speed_fraction(), 1.0 / 1.55, TINY), "td2d: speed_fraction reads against the sprinted gait")

	# Short first steps must still build speed.
	var from_rest: MomentumTopDownMotor2D = _owned(TD2.new())
	from_rest.simulate(_dt, Vector2(1.0, 0.0), false)
	_check(from_rest.planar_velocity.x > 0.2, "td2d: a 1/60 s first step builds speed rather than losing it")

	var nudged: MomentumTopDownMotor2D = _owned(TD2.new())
	nudged.simulate(_dt, Vector2(0.04, 0.0), false)
	_check(nudged.planar_velocity == Vector2.ZERO, "td2d: a stick at rest never moves the body")

	var sprinted: MomentumTopDownMotor2D = _owned(TD2.new())
	for i in 60:
		sprinted.simulate(_dt, Vector2(1.0, 0.0), true)
	_check(_near(sprinted.planar_velocity.length(), 4.5 * 1.55, TINY), "td2d: sprint holds the authored 1.55x")

	# Facing turns at a bounded rate; -90 is for art drawn facing up.
	var turned: MomentumTopDownMotor2D = _owned(TD2.new())
	turned.simulate(_dt, Vector2(0.0, 1.0), false)
	_check(_near(turned.angle_degrees, 12.0, COARSE), "td2d: 720 deg/s turns 12 degrees in one frame")
	var offset: MomentumTopDownMotor2D = _owned(TD2.new())
	offset.art_forward_offset = -90.0
	for i in 60:
		offset.simulate(_dt, Vector2(0.0, -1.0), false)
	_check(_near(offset.angle_degrees, 0.0, TINY),
		"td2d: up-facing art at up input needs no rotation at all (got %.3f)" % offset.angle_degrees)
	var frozen: MomentumTopDownMotor2D = _owned(TD2.new())
	frozen.turn_degrees_per_second = 0.0
	frozen.angle_degrees = 33.0
	for i in 30:
		frozen.simulate(_dt, Vector2(0.0, 1.0), false)
	_check(_near(frozen.angle_degrees, 33.0, TINY), "td2d: turn rate zero freezes the facing")

	var scaled: MomentumTopDownMotor2D = _owned(TD2.new())
	scaled.simulate(_dt, Vector2(1.0, 0.0), false)
	_check(_near(scaled.velocity.x, scaled.planar_velocity.x * 100.0, TINY),
		"td2d: the engine velocity is metres per second times units_per_meter")


# locomotion-templates 3.3: top-down 3D
func _test_top_down_3d() -> void:
	var m: MomentumTopDownMotor3D = _owned(TD3.new())
	# Airborne with gravity on: 24 m/s^2 for a second, capped at 40 - so exactly -24.
	for i in 60:
		m.simulate(_dt, Vector2.ZERO, false, false)
	_check(_near(m.vertical_velocity, -24.0, TINY), "td3d: a falling second is gravity integrated, capped by the fall limit")

	# Resting is not falling: the body keeps a small press into the floor rather than saving up speed.
	var resting: MomentumTopDownMotor3D = _owned(TD3.new())
	for i in 60:
		resting.simulate(_dt, Vector2.ZERO, false, true)
	_check(_near(resting.vertical_velocity, -0.5, TINY), "td3d: grounded reads as a press, not an accumulated fall")

	var hovering: MomentumTopDownMotor3D = _owned(TD3.new())
	hovering.use_gravity = false
	hovering.simulate(_dt, Vector2.ZERO, false, true)
	_check(_near(hovering.vertical_velocity, -0.5, TINY), "td3d: gravity off still presses the body into the floor")
	hovering.simulate(_dt, Vector2.ZERO, false, false)
	_check(_near(hovering.vertical_velocity, 0.0, TINY), "td3d: gravity off and airborne means no vertical term at all")

	# Cardinal snap: quantise the heading, keep the magnitude.
	var snapped: MomentumTopDownMotor3D = _owned(TD3.new())
	snapped.snap_to_eight_directions = true
	var near_north := Vector2(sin(deg_to_rad(20.0)), -cos(deg_to_rad(20.0)))
	for i in 60:
		snapped.simulate(_dt, near_north, false, true)
	_check(_near(snapped.planar_velocity.x, 0.0, TINY) and _near(snapped.planar_velocity.y, -4.2, TINY),
		"td3d: 20 degrees off north becomes north, and the drift is gone (%.4f, %.4f)"
		% [snapped.planar_velocity.x, snapped.planar_velocity.y])

	var arcade: MomentumTopDownMotor3D = _owned(TD3.new())
	arcade.snap_to_eight_directions = true
	arcade.snap_to_four_directions = true
	for i in 60:
		arcade.simulate(_dt, Vector2(sin(deg_to_rad(60.0)), -cos(deg_to_rad(60.0))), false, true)
	_check(_near(arcade.planar_velocity.x, 4.2, TINY) and _near(arcade.planar_velocity.y, 0.0, TINY),
		"td3d: the four-axis mode turns 60 degrees into east, not north-east")

	var free: MomentumTopDownMotor3D = _owned(TD3.new())
	for i in 60:
		free.simulate(_dt, Vector2(1.0, -1.0).normalized(), false, true)
	_check(_near(free.planar_velocity.length(), 4.2, TINY) and free.planar_velocity.x > 2.9,
		"td3d: with no snap a diagonal keeps both components inside the gait")

	# A half-tilted stick stays a half-tilted stick after snapping.
	var half: MomentumTopDownMotor3D = _owned(TD3.new())
	half.snap_to_eight_directions = true
	for i in 60:
		half.simulate(_dt, Vector2(0.0, -0.5), false, true)
	var tilted := LCM.with_deadzone(Vector2(0.0, -0.5), half.input_deadzone).length()
	_check(_near(half.planar_velocity.length(), 4.2 * tilted, TINY),
		"td3d: the snap keeps the magnitude, so a half tilt walks at %s of the gait (got %.4f)"
		% [("%.4f" % tilted), half.planar_velocity.length()])

	var turned: MomentumTopDownMotor3D = _owned(TD3.new())
	for i in 60:
		turned.simulate(_dt, Vector2(1.0, 0.0), false, true)
	_check(_near(turned.angle_degrees, -90.0, COARSE),
		"td3d: east input faces -90 degrees of Godot yaw (got %.2f)" % turned.angle_degrees)
	turned.facing_mode = TD3.FacingMode.NONE
	var before := turned.angle_degrees
	for i in 60:
		turned.simulate(_dt, Vector2(0.0, 1.0), false, true)
	_check(_near(turned.angle_degrees, before, TINY), "td3d: FacingMode.NONE leaves the animation in charge")

	var sprinted: MomentumTopDownMotor3D = _owned(TD3.new())
	for i in 60:
		sprinted.simulate(_dt, Vector2(0.0, -1.0), true, true)
	_check(_near(sprinted.planar_velocity.length(), 4.2 * 1.5, TINY), "td3d: sprint holds the authored 1.5x")
	_check(_near(sprinted.speed_fraction(), 1.0, TINY), "td3d: sprinted speed_fraction tops out at 1")


# locomotion-templates 3.2: first person
func _test_first_person_3d() -> void:
	var m: MomentumFirstPersonMotor3D = _owned(FP3.new())
	# A 20-pixel mouse move.
	m.yaw_degrees_per_pixel = 0.5
	m.pitch_degrees_per_pixel = 0.5
	m.simulate(_dt, Vector2.ZERO, Vector2(20.0, 0.0), false, false, false, true)
	_check(_near(m.angle_degrees, -10.0, TINY), "fp3d: 20 pixels right at 0.5 deg/px is ten degrees (got %.3f)" % m.angle_degrees)
	m.simulate(_dt, Vector2.ZERO, Vector2(0.0, 400.0), false, false, false, true)
	_check(_near(m.pitch_degrees, -85.0, TINY), "fp3d: a hard mouse-down parks on the limit, not past it")

	# Looking at the floor must not slow the walk. The camera is yawed 90 degrees to prove it is being read.
	var flat: MomentumFirstPersonMotor3D = FP3.new()
	flat.capture_mouse = false
	var camera := Camera3D.new()
	camera.rotation = Vector3(deg_to_rad(-85.0), deg_to_rad(90.0), 0.0)
	flat.view_camera = camera
	flat.add_child(camera)
	_spawn(flat)
	for i in 60:
		flat.simulate(_dt, Vector2(0.0, -1.0), Vector2.ZERO, false, false, false, true)
	_check(flat.planar_velocity.length() > 2.3
			and flat.planar_velocity.x < -2.3 and absf(flat.planar_velocity.y) < 0.05,
		"fp3d: full walk speed, along the flattened view, while aimed at the ground (got %.3f, %.3f)"
		% [flat.planar_velocity.x, flat.planar_velocity.y])

	# Crouching shrinks the capsule and keeps the feet in place.
	var croucher: MomentumFirstPersonMotor3D = FP3.new()
	croucher.capture_mouse = false
	var shape := CapsuleShape3D.new()
	shape.height = 1.8
	shape.radius = 0.35
	var collider := CollisionShape3D.new()
	collider.shape = shape
	collider.position = Vector3(0.0, 0.9, 0.0)
	croucher.add_child(collider)
	_spawn(croucher)
	_check(collider.shape != shape and _near(shape.height, 1.8, TINY),
		"fp3d: the motor crouches a copy, so the scene file's own capsule is never edited")
	croucher.height_change_speed = 100.0
	for i in 12:
		croucher.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, true, true)
	_check(_near(croucher.current_height(), 1.0, COARSE), "fp3d: crouched well inside a fifth of a second")
	_check(_near(collider.position.y, croucher.current_height() * 0.5, TINY)
			and _near((collider.shape as CapsuleShape3D).height, croucher.current_height(), TINY),
		"fp3d: the capsule centre rides at half the height, which pins the feet")
	for i in 12:
		croucher.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, false, true)
	_check(_near(croucher.current_height(), 1.8, COARSE), "fp3d: letting go stands back up")

	# Launch speed is sqrt(2 * gravity * height).
	var jumper: MomentumFirstPersonMotor3D = _owned(FP3.new())
	jumper.simulate(_dt, Vector2.ZERO, Vector2.ZERO, true, false, false, true)
	_check(_near(jumper.vertical_velocity, sqrt(2.0 * 24.0 * 1.25), TINY),
		"fp3d: grounded jump launches at sqrt(2 * 24 * 1.25) = %.4f" % jumper.vertical_velocity)
	var airborne: MomentumFirstPersonMotor3D = _owned(FP3.new())
	airborne.simulate(_dt, Vector2.ZERO, Vector2.ZERO, true, false, false, false)
	_check(airborne.vertical_velocity < 0.0, "fp3d: no jump from the air - there is no coyote window in this template")

	var runner: MomentumFirstPersonMotor3D = _owned(FP3.new())
	for i in 60:
		runner.simulate(_dt, Vector2(0.0, -1.0), Vector2.ZERO, false, true, false, true)
	_check(_near(runner.planar_velocity.length(), 5.2, TINY), "fp3d: run holds the authored 5.2 m/s")
	var walker: MomentumFirstPersonMotor3D = _owned(FP3.new())
	for i in 60:
		walker.simulate(_dt, Vector2(0.0, -1.0), Vector2.ZERO, false, false, true, true)
	_check(_near(walker.planar_velocity.length(), 1.3, TINY), "fp3d: crouching caps the stride at the crouch gait")


# locomotion-templates 3.4: third person
func _test_third_person_3d() -> void:
	var m: MomentumThirdPersonMotor3D = _owned(TP3.new())
	m.movement_basis = TP3.MovementBasis.WORLD_RELATIVE
	m.facing_mode = TP3.FacingMode.FIXED
	var moved := _drive_frames(m, 60, [_dt, Vector2(0.0, -1.0), Vector2.ZERO, false, true, true])
	_check(_near(m.planar_velocity.length(), 6.0, TINY) and m.planar_velocity.y < -5.9,
		"tp3d: stick-forward on the world basis is north, at the authored 6 m/s")
	_check(moved.z < -3.0 and absf(moved.x) < 0.05, "tp3d: it covers ground on one axis only")
	_check(_near(m.angle_degrees, 0.0, TINY), "tp3d: FacingMode.FIXED holds the yaw it arrived with")

	# The camera is a sibling: as a child it would turn with the body.
	var orbit: MomentumThirdPersonMotor3D = TP3.new()
	var camera := Camera3D.new()
	camera.rotation = Vector3(0.0, deg_to_rad(90.0), 0.0)
	root.add_child(camera)
	_nodes.append(camera)
	orbit.view_camera = camera
	_spawn(orbit)
	for i in 60:
		orbit.simulate(_dt, Vector2(0.0, -1.0), Vector2.ZERO, false, true, true)
	_check(_near(orbit.planar_velocity.x, -6.0, TINY) and _near(orbit.planar_velocity.y, 0.0, TINY),
		"tp3d: a camera turned 90 degrees runs the same input west (got %.3f, %.3f)"
		% [orbit.planar_velocity.x, orbit.planar_velocity.y])

	# Turn rate: 540 deg/s reaches a quarter turn in a fifth of a second, and no further.
	var turner: MomentumThirdPersonMotor3D = _owned(TP3.new())
	turner.movement_basis = TP3.MovementBasis.WORLD_RELATIVE
	for i in 12:
		turner.simulate(_dt, Vector2(1.0, 0.0), Vector2.ZERO, false, false, true)
	_check(_near(turner.angle_degrees, -90.0, COARSE),
		"tp3d: east input faces -90 degrees at 540 deg/s (got %.2f)" % turner.angle_degrees)
	var early: MomentumThirdPersonMotor3D = _owned(TP3.new())
	early.movement_basis = TP3.MovementBasis.WORLD_RELATIVE
	early.simulate(_dt, Vector2(1.0, 0.0), Vector2.ZERO, false, false, true)
	_check(_near(early.angle_degrees, -9.0, COARSE), "tp3d: the turn is bounded, not a snap (got %.2f)" % early.angle_degrees)

	# A jump shortly after leaving a ledge still works.
	var late: MomentumThirdPersonMotor3D = _owned(TP3.new())
	late.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, true)
	for i in 3:
		late.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, false)
	late.simulate(_dt, Vector2.ZERO, Vector2.ZERO, true, false, false)
	_check(late.vertical_velocity > 3.0, "tp3d: a jump three frames after the ledge still fires")

	var too_late: MomentumThirdPersonMotor3D = _owned(TP3.new())
	too_late.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, true)
	for i in 20:
		too_late.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, false)
	too_late.simulate(_dt, Vector2.ZERO, Vector2.ZERO, true, false, false)
	_check(too_late.vertical_velocity < 0.0, "tp3d: past the coyote window the same press does nothing")

	var grounded_speed: MomentumThirdPersonMotor3D = _owned(TP3.new())
	for i in 60:
		grounded_speed.simulate(_dt, Vector2.ZERO, Vector2.ZERO, false, false, true)
	_check(_near(grounded_speed.vertical_velocity, -0.5, TINY),
		"tp3d: resting on the floor saves up no fall speed to spend on the first ledge")
	_check(_near(sqrt(2.0 * grounded_speed.gravity * grounded_speed.jump_height), sqrt(72.0), TINY),
		"tp3d: the authored jump height is what the launch velocity derives from")


# platformer and top-down bodies against real colliders
func _block_2d(centre: Vector2, size: Vector2) -> Node:
	var body := StaticBody2D.new()
	var collider := CollisionShape2D.new()
	var shape := RectangleShape2D.new()
	shape.size = size
	collider.shape = shape
	body.add_child(collider)
	body.position = centre
	root.add_child(body)
	return body


func _block_3d(centre: Vector3, size: Vector3, yaw: float = 0.0) -> Node:
	var body := StaticBody3D.new()
	var collider := CollisionShape3D.new()
	var shape := BoxShape3D.new()
	shape.size = size
	collider.shape = shape
	body.add_child(collider)
	body.position = centre
	body.rotation.y = yaw
	root.add_child(body)
	return body


func _body_2d(script: GDScript, at: Vector2) -> Node:
	var body: CharacterBody2D = script.new()
	var collider := CollisionShape2D.new()
	var shape := RectangleShape2D.new()
	shape.size = Vector2(60.0, 140.0)
	collider.shape = shape
	body.add_child(collider)
	body.position = at
	root.add_child(body)
	return body


func _body_3d(script: GDScript, at: Vector3) -> Node:
	var body: CharacterBody3D = script.new()
	var collider := CollisionShape3D.new()
	var shape := CapsuleShape3D.new()
	shape.radius = 0.3
	shape.height = 1.6
	collider.shape = shape
	collider.position.y = 0.8
	body.add_child(collider)
	body.position = at
	root.add_child(body)
	return body


func _frames(count: int) -> void:
	for i in count:
		await physics_frame


func _release_all() -> void:
	for action in [&"move_left", &"move_right", &"move_up", &"move_down", &"jump", &"dash"]:
		Input.action_release(action)


func _test_platformer_body_2d() -> void:
	var floor_2d := _block_2d(Vector2(0.0, 50.0), Vector2(4000.0, 100.0))
	var body: MomentumBody2D = _body_2d(PB2, Vector2(0.0, -200.0))
	await _frames(60)
	_check(body.machine.current_state == SM.GROUNDED, "body2d: lands on the floor")

	var start := body.position.y
	var peak := start
	Input.action_press(&"jump")
	for i in 40:
		await _frames(1)
		peak = minf(peak, body.position.y)
	_release_all()
	_check(_near((start - peak) / 100.0, 3.458, 0.03), "body2d: full jump reaches 3.458 m (got %.3f)" % ((start - peak) / 100.0))
	await _frames(40)

	Input.action_press(&"move_up")
	Input.action_press(&"dash")
	var before := body.position.y
	await _frames(6)
	_check(body.position.y < before - 100.0, "body2d: dashing with up held goes up")
	_release_all()
	await _frames(60)

	var ceiling := _block_2d(Vector2(0.0, -300.0), Vector2(4000.0, 100.0))
	await _frames(2)
	Input.action_press(&"jump")
	await _frames(12)
	_check(body.machine.vertical_velocity <= 0.0, "body2d: a head bump ends the rise")
	_release_all()
	ceiling.free()
	floor_2d.free()
	body.free()

	for side: int in [1, -1]:
		var wall := _block_2d(Vector2(side * 100.0, 0.0), Vector2(100.0, 6000.0))
		var slider: MomentumBody2D = _body_2d(PB2, Vector2(side * 15.0, 0.0))
		await _frames(30)
		_check(slider.machine.current_state == SM.WALL_SLIDE and slider.machine.wall_normal_x == side,
			"body2d: slides on a wall at side %d without holding into it" % side)
		Input.action_press(&"jump")
		await _frames(2)
		_check(_near(slider.machine.planar_velocity.x, -side * 12.5, VEL_TOL), "body2d: wall jump launches away from side %d" % side)
		_release_all()
		wall.free()
		slider.free()

	var ledge := _block_2d(Vector2(500.0, 0.0), Vector2(800.0, 200.0))
	var clipper: MomentumBody2D = _body_2d(PB2, Vector2(60.0, -155.0))
	clipper.machine.reset(SM.AIRBORNE)
	clipper.machine.vertical_velocity = 4.0
	clipper.machine.planar_velocity = Vector2(8.0, 0.0)
	Input.action_press(&"move_right")
	await _frames(8)
	_release_all()
	_check(clipper.position.x > 80.0, "body2d: corner correction clears a 15 cm lip (x %.1f)" % clipper.position.x)
	ledge.free()
	clipper.free()


func _test_dash_follows_facing() -> void:
	var floor_2d := _block_2d(Vector2(0.0, 50.0), Vector2(4000.0, 100.0))
	var body: MomentumBody2D = _body_2d(PB2, Vector2(0.0, -80.0))
	Input.action_press(&"move_left")
	await _frames(30)
	_release_all()
	_check(body.facing == -1, "body2d: faces left after moving left")
	await _frames(20)
	Input.action_press(&"dash")
	await _frames(2)
	_release_all()
	_check(body.machine.current_state == SM.DASH and body.machine.dash_direction.x < 0.0,
		"body2d: a dash with nothing held goes the way it faces")
	floor_2d.free()
	body.free()


func _test_flow_meter() -> void:
	var floor_2d := _block_2d(Vector2(0.0, 50.0), Vector2(8000.0, 100.0))
	var shared: MomentumConfig = CFG.create_default()
	var body: MomentumBody2D = PB2.new()
	body.config = shared
	var collider := CollisionShape2D.new()
	var shape := RectangleShape2D.new()
	shape.size = Vector2(60.0, 140.0)
	collider.shape = shape
	body.add_child(collider)
	var meter: MomentumFlowMeter = FLOW.new()
	body.add_child(meter)
	body.position = Vector2(-1500.0, -100.0)
	root.add_child(body)
	await _frames(30)

	Input.action_press(&"move_right")
	await _frames(180)
	_check(_near(meter.current_flow(), 1.0, TINY), "flow meter: fills at speed (got %.3f)" % meter.current_flow())
	_check(_near(body.machine.config.jump_height, meter.base_jump_height * 1.12, TINY),
		"flow meter: full flow raises the jump 12 percent")
	_check(_near(body.machine.config.dash_cooldown, meter.base_dash_cooldown * 0.65, TINY),
		"flow meter: full flow cuts the dash cooldown 35 percent")
	_release_all()

	await _frames(180)
	_check(meter.current_flow() == 0.0, "flow meter: drains after stopping (got %.3f)" % meter.current_flow())
	_check(_near(body.machine.config.jump_height, meter.base_jump_height, TINY), "flow meter: jump back to normal")
	_check(shared.jump_height == CFG.D_JUMP_HEIGHT and body.config != shared,
		"flow meter: a shared config resource is never changed")
	floor_2d.free()
	body.free()


func _test_platformer_body_3d() -> void:
	var floor_3d := _block_3d(Vector3(0.0, -0.5, 0.0), Vector3(40.0, 1.0, 40.0))
	var body: MomentumBody3D = _body_3d(PB3, Vector3(0.0, 2.0, 0.0))
	await _frames(60)
	_check(body.machine.current_state == SM.GROUNDED, "body3d: lands on the floor")
	_check(body.machine.wall_normal_x == 0, "body3d: the floor is not a wall")

	var start := body.position.y
	var peak := start
	Input.action_press(&"jump")
	for i in 40:
		await _frames(1)
		peak = maxf(peak, body.position.y)
	_release_all()
	_check(_near(peak - start, 3.458, 0.03), "body3d: full jump reaches 3.458 m (got %.3f)" % (peak - start))
	await _frames(40)
	floor_3d.free()
	body.free()

	for side: int in [1, -1]:
		var wall := _block_3d(Vector3(side * 1.0, 0.0, 0.0), Vector3(1.0, 60.0, 10.0))
		var slider: MomentumBody3D = _body_3d(PB3, Vector3(side * 0.17, 0.0, 0.0))
		await _frames(30)
		_check(slider.machine.current_state == SM.WALL_SLIDE and slider.machine.wall_normal_x == side,
			"body3d: slides on a wall at side %d" % side)
		Input.action_press(&"jump")
		await _frames(2)
		_check(_near(slider.machine.planar_velocity.x, -side * 12.5, VEL_TOL), "body3d: wall jump launches away from side %d" % side)
		_release_all()
		wall.free()
		slider.free()


func _test_top_down_2d_slides() -> void:
	var wall := _block_2d(Vector2(0.0, 300.0), Vector2(4000.0, 100.0))
	var body: MomentumTopDownMotor2D = _body_2d(TD2, Vector2(0.0, 150.0))
	body.facing_mode = TD2.FacingMode.NONE
	body.use_builtin_input = false
	for i in 60:
		body.set_external_input(Vector2(0.4, 1.0))
		await _frames(1)
	_check(body.position.x > 80.0, "td2d: slides along a wall below it (x %.1f)" % body.position.x)
	_check(body.position.y < 181.0, "td2d: and stays out of it (y %.1f)" % body.position.y)
	wall.free()
	body.free()


func _test_walls_on_any_side() -> void:
	for yaw: float in [0.0, 45.0, 90.0, 160.0, 270.0]:
		var into := Vector3.FORWARD.rotated(Vector3.UP, deg_to_rad(yaw))
		var wall := _block_3d(into * 1.0, Vector3(30.0, 60.0, 1.0), deg_to_rad(yaw))
		var body: MomentumBody3D = _body_3d(PB3, into * 0.17)
		await _frames(30)
		var planar := Vector2(into.x, into.z)
		_check(body.machine.current_state == SM.WALL_SLIDE and body.machine.wall_direction.dot(planar) > 0.99,
			"body3d: slides on a wall at yaw %d" % yaw)
		Input.action_press(&"jump")
		await _frames(2)
		_check(_near(body.machine.planar_velocity.dot(planar), -12.5, 0.1), "body3d: wall jump away from yaw %d" % yaw)
		_release_all()
		wall.free()
		body.free()


func _test_slope_and_one_way() -> void:
	var ramp := _block_2d(Vector2.ZERO, Vector2(6000.0, 100.0))
	ramp.rotation = deg_to_rad(-25.0)
	var walker: MomentumBody2D = _body_2d(PB2, Vector2(0.0, -250.0))
	await _frames(60)
	var start := walker.position
	var grounded := 0
	Input.action_press(&"move_right")
	for i in 40:
		await _frames(1)
		grounded += int(walker.machine.current_state == SM.GROUNDED)
	_release_all()
	_check(grounded == 40 and walker.position.y < start.y - 100.0, "body2d: walks up a slope (grounded %d/40)" % grounded)
	ramp.free()
	walker.free()

	var floor_2d := _block_2d(Vector2(0.0, 50.0), Vector2(4000.0, 100.0))
	var platform := _block_2d(Vector2(0.0, -200.0), Vector2(600.0, 20.0))
	(platform.get_child(0) as CollisionShape2D).one_way_collision = true
	var body: MomentumBody2D = _body_2d(PB2, Vector2(0.0, -80.0))
	await _frames(20)
	Input.action_press(&"jump")
	await _frames(60)
	_release_all()
	_check(_near(body.position.y, -280.0, 5.0), "body2d: jumps up through a one-way platform (y %.1f)" % body.position.y)
	await _frames(5)
	Input.action_press(&"move_down")
	Input.action_press(&"jump")
	await _frames(40)
	_release_all()
	_check(_near(body.position.y, -70.0, 5.0), "body2d: down and jump drops through it (y %.1f)" % body.position.y)
	floor_2d.free()
	platform.free()
	body.free()


func _test_respawn_and_landing() -> void:
	var body: MomentumBody2D = _body_2d(PB2, Vector2(30.0, 40.0))
	var respawner := MomentumRespawner.new()
	respawner.units_per_meter = 100.0
	body.add_child(respawner)
	body.position.y = 5000.0
	await _frames(3)
	_check(absf(body.position.y - 40.0) < 50.0, "respawner: back at the checkpoint (y %.1f)" % body.position.y)
	body.free()

	var floor_3d := _block_3d(Vector3(0.0, -0.5, 0.0), Vector3(40.0, 1.0, 40.0))
	var walker: MomentumFirstPersonMotor3D = FP3.new()
	walker.capture_mouse = false
	var collider := CollisionShape3D.new()
	var capsule := CapsuleShape3D.new()
	capsule.radius = 0.3
	capsule.height = 1.8
	collider.shape = capsule
	collider.position.y = 0.9
	walker.add_child(collider)
	walker.position.y = 1.0
	var heard := [0, 0]
	walker.jumped.connect(func() -> void: heard[0] += 1)
	walker.landed.connect(func(_speed: float) -> void: heard[1] += 1)
	root.add_child(walker)
	await _frames(40)
	Input.action_press(&"jump")
	await _frames(60)
	_release_all()
	_check(heard == [1, 2], "fp3d: jumped and landed signals (got %s)" % [heard])
	floor_3d.free()
	walker.free()

	for action: StringName in [&"move_left", &"jump", &"dash", &"look_left"]:
		var pad := false
		for event in InputMap.action_get_events(action):
			pad = pad or event is InputEventJoypadButton or event is InputEventJoypadMotion
		_check(pad, "input: %s has a gamepad binding" % action)
