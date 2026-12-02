class_name MomentumFollowCamera3D
extends Camera3D
## Keeps the camera at an offset from its target. In 2D, use a Camera2D under the body.

@export var target: Node3D = null
@export var offset: Vector3 = Vector3(0.0, 4.5, 10.0)
## Higher catches up faster. Zero follows exactly.
@export var smoothing: float = 6.0
@export var look_at_target: bool = false
@export var look_offset: Vector3 = Vector3.ZERO


func _ready() -> void:
	if target != null:
		global_position = target.global_position + offset


func _process(delta: float) -> void:
	if target == null:
		return
	var blend := 1.0 - exp(-smoothing * delta) if smoothing > 0.0 else 1.0
	global_position = global_position.lerp(target.global_position + offset, blend)
	if look_at_target:
		look_at(target.global_position + look_offset)
