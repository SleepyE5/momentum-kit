class_name MomentumContact
extends RefCounted
## What collided during one move. Reused every tick.

var blocked_planar: bool = false
var blocked_up: bool = false
var blocked_down: bool = false
var planar_block_sign: int = 0
var planar_distance_travelled: float = 0.0
var vertical_distance_travelled: float = 0.0

func reset() -> void:
	blocked_planar = false
	blocked_up = false
	blocked_down = false
	planar_block_sign = 0
	planar_distance_travelled = 0.0
	vertical_distance_travelled = 0.0
