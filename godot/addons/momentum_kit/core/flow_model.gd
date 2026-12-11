class_name MomentumFlowModel
extends RefCounted
## The flow rules from docs/flow-meter.md, with no engine code in them. MomentumFlowMeter feeds it from a
## platformer body; tests and your own code can drive it directly.

const D_BUILD_SPEED_RATIO := 0.7
const D_BUILD_RATE := 0.5
const D_DECAY_DELAY := 0.4
const D_DECAY_RATE := 0.6
const D_CHAIN_WINDOW := 0.15
const D_CHAIN_JUMP_BONUS := 0.1
const D_AIR_JUMP_BONUS := 0.05
const D_WALL_JUMP_BONUS := 0.15
const D_DASH_BONUS := 0.1
const D_WALL_BONK_PENALTY := 0.35

var build_speed_ratio: float = D_BUILD_SPEED_RATIO
var build_rate: float = D_BUILD_RATE
var decay_delay: float = D_DECAY_DELAY
var decay_rate: float = D_DECAY_RATE
var chain_window: float = D_CHAIN_WINDOW
var chain_jump_bonus: float = D_CHAIN_JUMP_BONUS
var air_jump_bonus: float = D_AIR_JUMP_BONUS
var wall_jump_bonus: float = D_WALL_JUMP_BONUS
var dash_bonus: float = D_DASH_BONUS
var wall_bonk_penalty: float = D_WALL_BONK_PENALTY

## 0 to 1.
var value: float = 0.0

var _slow_timer: float = 0.0
var _since_landing: float = INF


## speed_ratio is planar speed over max_speed. While holding (wall slide, dash) flow neither builds nor
## decays.
func tick(dt: float, speed_ratio: float, holding: bool) -> void:
	if dt <= 0.0:
		return
	_since_landing += dt
	if holding:
		_slow_timer = 0.0
		return
	if speed_ratio >= build_speed_ratio:
		_slow_timer = 0.0
		value = minf(1.0, value + build_rate * dt)
		return
	_slow_timer += dt
	if _slow_timer > decay_delay:
		value = maxf(0.0, value - decay_rate * dt)


func on_landed() -> void:
	_since_landing = 0.0


func on_jumped(air_jump: bool) -> void:
	if air_jump:
		add(air_jump_bonus)
	elif _since_landing <= chain_window:
		add(chain_jump_bonus)


func on_wall_jumped() -> void:
	add(wall_jump_bonus)


func on_dash_started() -> void:
	add(dash_bonus)


func on_dash_ended(blocked_by_wall: bool) -> void:
	if blocked_by_wall:
		add(-wall_bonk_penalty)


func add(amount: float) -> void:
	value = clampf(value + amount, 0.0, 1.0)


func reset() -> void:
	value = 0.0
	_slow_timer = 0.0
	_since_landing = INF
