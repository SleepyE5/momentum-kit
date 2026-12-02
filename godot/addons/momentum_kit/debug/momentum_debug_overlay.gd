class_name MomentumDebugOverlay
extends Node2D
## Debug drawing for a MomentumBody2D. F1 toggles it, F2 toggles slow motion.

@export var target: MomentumBody2D = null
@export var probe_color: Color = Color(0.9, 0.9, 0.9, 0.6)
@export var arrow_px_per_ms: float = 4.0
@export var bar_width: float = 90.0
@export var bar_height: float = 8.0

var _status_label: Label = null
var _throttle: float = 0.0
var _slow_motion: bool = false
var _last_scale: float = 1.0

const COLOR_GROUNDED := Color(0.184, 0.749, 0.443)   # Emerald   #2FBF71
const COLOR_RISING := Color(0.310, 0.765, 0.969)     # Sky Blue  #4FC3F7
const COLOR_APEX := Color(0.961, 0.773, 0.094)       # Gold      #F5C518
const COLOR_FALL := Color(1.0, 0.420, 0.353)         # Coral Red #FF6B5A
const COLOR_WALL := Color(0.608, 0.365, 0.898)       # Violet    #9B5DE5
const COLOR_DASH := Color(1.0, 0.302, 0.553)         # Pink      #FF4D8D
const COLOR_BAR_BG := Color(0.0, 0.0, 0.0, 0.5)


func _ready() -> void:
	_status_label = Label.new()
	_status_label.add_theme_font_size_override("font_size", 12)
	_status_label.position = Vector2(24.0, -150.0)
	_status_label.z_index = 100
	add_child(_status_label)
	set_process(true)


func _input(event: InputEvent) -> void:
	if event is InputEventKey and event.pressed and not event.echo:
		if event.physical_keycode == KEY_F1:
			visible = not visible
			queue_redraw()
		elif event.physical_keycode == KEY_F2:
			_toggle_slow_motion()


func _toggle_slow_motion() -> void:
	_slow_motion = not _slow_motion
	if _slow_motion:
		_last_scale = Engine.time_scale
		Engine.time_scale = 0.15
	else:
		Engine.time_scale = _last_scale


func _process(delta: float) -> void:
	if not visible:
		return
	if target == null or target.machine == null:
		return
	global_position = target.global_position
	_throttle -= delta
	if _throttle <= 0.0:
		_throttle = 1.0 / 20.0
		_refresh_label()
		queue_redraw()


func _state_color(snapshot: MomentumStateSnapshot) -> Color:
	match snapshot.state:
		MomentumStateMachine.GROUNDED:
			return COLOR_GROUNDED
		MomentumStateMachine.WALL_SLIDE:
			return COLOR_WALL
		MomentumStateMachine.DASH:
			return COLOR_DASH
		_:
			if snapshot.is_at_jump_apex:
				return COLOR_APEX
			elif snapshot.vertical_velocity > 0.0:
				return COLOR_RISING
			return COLOR_FALL


func _refresh_label() -> void:
	var snapshot: MomentumStateSnapshot = target.machine.snapshot
	var cfg: MomentumConfig = target.config
	var line := "%s   |v| %.1f   vert %+.1f   planar %.1f\ncoyote %.2fs  buffer %.2fs  dash %.2fs\nwall %d   apex %s   drops %d" % [
		MomentumStateMachine.state_name(snapshot.state),
		snapshot.speed,
		snapshot.vertical_velocity,
		snapshot.planar_velocity.length(),
		snapshot.remaining_coyote_time,
		snapshot.remaining_jump_buffer_time,
		snapshot.remaining_dash_cooldown,
		snapshot.wall_normal_x,
		"YES" if snapshot.is_at_jump_apex else "no",
		snapshot.dropped_ticks,
	]
	if cfg != null:
		line += "\napex-gravity %.2f  cut-gravity %.2f" % [cfg.apex_gravity(), cfg.cut_gravity()]
	_status_label.text = line


func _draw() -> void:
	if target == null or target.machine == null:
		return
	var snapshot: MomentumStateSnapshot = target.machine.snapshot
	var cfg: MomentumConfig = target.config
	var upm: float = target.units_per_meter
	var color := _state_color(snapshot)

	var arrow := Vector2(snapshot.planar_velocity.x, -snapshot.vertical_velocity) * (arrow_px_per_ms)
	draw_line(Vector2.ZERO, arrow, color, 3.0)
	draw_circle(arrow, 3.0, color)

	draw_line(Vector2(0, 0), Vector2(0, 0.4 * upm), probe_color, 2.0)

	if snapshot.wall_normal_x != 0:
		var dir := float(snapshot.wall_normal_x)
		draw_line(Vector2(0, 0), Vector2(dir * 0.6 * upm, 0), COLOR_WALL, 2.0)

	if cfg != null and snapshot.state == MomentumStateMachine.AIRBORNE and snapshot.vertical_velocity > 0.0:
		var nudge := cfg.corner_correction_distance * upm
		draw_rect(Rect2(-0.2 * upm, -nudge, 0.4 * upm, nudge), Color(1.0, 0.8, 0.2, 0.25), false, 1.5)

	_draw_meters(snapshot, cfg)


func _draw_meters(snapshot: MomentumStateSnapshot, cfg: MomentumConfig) -> void:
	var top := Vector2(0.5 * target.units_per_meter, -1.2 * target.units_per_meter)
	var coyote_max: float = cfg.coyote_time if cfg != null else 0.12
	var buffer_max: float = cfg.jump_buffer_time if cfg != null else 0.14
	var dash_max: float = cfg.dash_cooldown if cfg != null else 0.25
	_draw_bar(top, snapshot.remaining_coyote_time, coyote_max, COLOR_GROUNDED, "coyote")
	_draw_bar(top + Vector2(0, bar_height + 4.0), snapshot.remaining_jump_buffer_time, buffer_max, COLOR_APEX, "buffer")
	_draw_bar(top + Vector2(0, (bar_height + 4.0) * 2.0), snapshot.remaining_dash_cooldown, dash_max, COLOR_DASH, "dash")


func _draw_bar(origin: Vector2, value: float, maximum: float, color: Color, label_text: String) -> void:
	var bg := Rect2(origin, Vector2(bar_width, bar_height))
	draw_rect(bg, COLOR_BAR_BG, true)
	var ratio: float = 0.0
	if maximum > 0.0:
		ratio = clampf(value / maximum, 0.0, 1.0)
	draw_rect(Rect2(origin, Vector2(bar_width * ratio, bar_height)), color, true)
	var font := ThemeDB.fallback_font
	if font != null:
		draw_string(font, origin + Vector2(bar_width + 6.0, bar_height), label_text, HORIZONTAL_ALIGNMENT_LEFT, -1.0, 10, color)
