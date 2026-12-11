class_name MomentumFlowMeter
extends Node
## Add as a child of a MomentumBody2D or MomentumBody3D. Fills while the body keeps its speed and chains
## moves, drains when it slows down. Full flow gives a slightly higher jump and a shorter dash cooldown.
## Rules in docs/flow-meter.md.

signal filled()
signal emptied()

@export_group("Build")
## Flow builds at or above this fraction of max_speed.
@export_range(0.0, 1.5) var build_speed_ratio: float = MomentumFlowModel.D_BUILD_SPEED_RATIO
## Flow gained per second at speed. 0.5 fills the meter in two seconds.
@export_range(0.0, 10.0) var build_rate: float = MomentumFlowModel.D_BUILD_RATE

@export_group("Decay")
## Seconds below speed before flow starts to drain.
@export_range(0.0, 5.0) var decay_delay: float = MomentumFlowModel.D_DECAY_DELAY
@export_range(0.0, 10.0) var decay_rate: float = MomentumFlowModel.D_DECAY_RATE

@export_group("Chains")
## A jump this soon after landing counts as a chain.
@export_range(0.0, 1.0) var chain_window: float = MomentumFlowModel.D_CHAIN_WINDOW
@export_range(0.0, 1.0) var chain_jump_bonus: float = MomentumFlowModel.D_CHAIN_JUMP_BONUS
@export_range(0.0, 1.0) var air_jump_bonus: float = MomentumFlowModel.D_AIR_JUMP_BONUS
@export_range(0.0, 1.0) var wall_jump_bonus: float = MomentumFlowModel.D_WALL_JUMP_BONUS
@export_range(0.0, 1.0) var dash_bonus: float = MomentumFlowModel.D_DASH_BONUS
## Lost when a dash ends against a wall.
@export_range(0.0, 1.0) var wall_bonk_penalty: float = MomentumFlowModel.D_WALL_BONK_PENALTY

@export_group("Boosts")
## Writes the boosts into the body's config, after giving the body its own copy. Off makes the meter
## read-only.
@export var apply_boosts: bool = true
## Extra jump height at full flow, as a fraction. 0.12 is 12 percent higher.
@export_range(0.0, 0.5) var max_jump_height_bonus: float = 0.12
## Dash cooldown cut at full flow, as a fraction.
@export_range(0.0, 0.9) var max_dash_cooldown_cut: float = 0.35

var model: MomentumFlowModel = MomentumFlowModel.new()
## Jump height before the boost. Set this instead of config.jump_height while boosting.
var base_jump_height: float = 0.0
## Dash cooldown before the boost.
var base_dash_cooldown: float = 0.0

var _body: Node = null
var _boosted: MomentumConfig = null
var _boosts_written: bool = false


func _ready() -> void:
	var parent := get_parent()
	if not (parent is MomentumBody2D or parent is MomentumBody3D):
		push_error("MomentumFlowMeter has to be a child of a MomentumBody2D or MomentumBody3D.")
		set_physics_process(false)
		return
	# Children are ready before their parent, and the body sets up its machine in _ready.
	if not parent.is_node_ready():
		await parent.ready
	_body = parent
	_body.motor_state_changed.connect(_on_state_changed)
	_body.motor_jumped.connect(model.on_jumped.bind(false))
	_body.motor_air_jumped.connect(model.on_jumped.bind(true))
	_body.motor_wall_jumped.connect(_on_wall_jumped)
	_body.motor_dash_started.connect(_on_dash_started)
	_body.motor_dash_ended.connect(_on_dash_ended)
	for sibling in _body.get_children():
		if sibling is MomentumRespawner:
			sibling.respawned.connect(reset_flow)


func _physics_process(delta: float) -> void:
	if _body != null:
		tick(delta)


## 0 to 1.
func current_flow() -> float:
	return model.value


func is_full() -> bool:
	return model.value >= 1.0


func jump_height_multiplier() -> float:
	return 1.0 + max_jump_height_bonus * model.value


func dash_cooldown_multiplier() -> float:
	return 1.0 - max_dash_cooldown_cut * model.value


## Advances the meter. The body moves first, because a parent runs its physics before its children.
func tick(delta: float) -> void:
	if _body == null:
		return
	_push_settings()
	var machine: MomentumStateMachine = _body.machine
	var before := model.value
	var state := machine.current_state
	var holding := state == MomentumStateMachine.WALL_SLIDE or state == MomentumStateMachine.DASH
	var speed_ratio := machine.planar_velocity.length() / maxf(0.01, machine.config.max_speed)
	model.tick(delta, speed_ratio, holding)

	if apply_boosts:
		_write_boosts()
	elif _boosts_written:
		_restore_base_values()

	if before < 1.0 and model.value >= 1.0:
		filled.emit()
	elif before > 0.0 and model.value <= 0.0:
		emptied.emit()


func add_flow(amount: float) -> void:
	model.add(amount)


## Empties the meter. A MomentumRespawner on the same body calls this for you.
func reset_flow() -> void:
	model.reset()
	if apply_boosts and _boosted != null:
		_write_boosts()


func _on_state_changed(_old_state: int, new_state: int) -> void:
	if new_state == MomentumStateMachine.GROUNDED:
		model.on_landed()


func _on_wall_jumped(_wall_normal_x: int) -> void:
	model.on_wall_jumped()


func _on_dash_started(_direction: Vector2) -> void:
	model.on_dash_started()


func _on_dash_ended(keep: float) -> void:
	# A dash that keeps nothing by design is not a bonk.
	model.on_dash_ended(keep <= 0.0 and _body.machine.config.dash_end_momentum_multiplier > 0.0)


func _write_boosts() -> void:
	var machine: MomentumStateMachine = _body.machine
	# The body gets its own copy, so a config resource shared with other bodies is never changed.
	if _boosted == null or machine.config != _boosted:
		_boosted = machine.config.duplicate_config()
		base_jump_height = _boosted.jump_height
		base_dash_cooldown = _boosted.dash_cooldown
		_body.config = _boosted
		machine.config = _boosted
	# Jump height also sets gravity, so it only changes on the ground, never mid-jump.
	if machine.current_state == MomentumStateMachine.GROUNDED:
		_boosted.jump_height = base_jump_height * jump_height_multiplier()
	_boosted.dash_cooldown = base_dash_cooldown * dash_cooldown_multiplier()
	_boosts_written = true


func _restore_base_values() -> void:
	if _boosted == null:
		return
	_boosted.jump_height = base_jump_height
	_boosted.dash_cooldown = base_dash_cooldown
	_boosts_written = false


func _push_settings() -> void:
	model.build_speed_ratio = build_speed_ratio
	model.build_rate = build_rate
	model.decay_delay = decay_delay
	model.decay_rate = decay_rate
	model.chain_window = chain_window
	model.chain_jump_bonus = chain_jump_bonus
	model.air_jump_bonus = air_jump_bonus
	model.wall_jump_bonus = wall_jump_bonus
	model.dash_bonus = dash_bonus
	model.wall_bonk_penalty = wall_bonk_penalty
