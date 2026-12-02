class_name MomentumRespawner
extends Node
## Puts the parent body back on its last checkpoint when it falls too far.

signal respawned()

## Metres below the checkpoint. Zero turns it off, for top-down 2D.
@export var fall_distance: float = 10.0
@export var units_per_meter: float = 1.0

var checkpoint: Variant = null


func _ready() -> void:
	set_checkpoint(get_parent().global_position)


func _physics_process(_delta: float) -> void:
	if fall_distance <= 0.0:
		return
	var fallen: float = checkpoint.y - get_parent().global_position.y
	if get_parent() is Node2D:
		fallen = -fallen
	if fallen > fall_distance * units_per_meter:
		respawn()


## Takes a Vector2 under a 2D body and a Vector3 under a 3D one.
func set_checkpoint(to: Variant) -> void:
	checkpoint = to


func respawn() -> void:
	get_parent().respawn(checkpoint)
	respawned.emit()
