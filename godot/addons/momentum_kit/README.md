# Momentum Kit for Godot

Six character bodies for Godot 4.3 and newer. Add one to a scene, press F5, then change the
numbers. The repository README has a [tuning guide](../../../README.md#tuning) and steps for
[adding your own state or motor](../../../README.md#adding-your-own).

## Install

1. Copy `addons/momentum_kit` into your project's `addons` folder.
2. Add the input actions below to your project, or rename them on the node.

Every script has a `class_name`, so the nodes appear in the Create Node dialog without enabling the
plugin.

The repository's `godot` folder is a project that runs as it is, with six sample scenes.

## Nodes

| Node | Needs | What it does |
|---|---|---|
| `MomentumBody2D` | `CollisionShape2D` | coyote time, jump buffer, variable jump, air jumps, apex hang, corner correction, wall slide and jump, dash, one-way platforms |
| `MomentumBody3D` | `CollisionShape3D` | the same simulation in 3D |
| `MomentumFirstPersonMotor3D` | capsule shape, `Camera3D` as a child | walk, run, crouch, jump, mouse look |
| `MomentumThirdPersonMotor3D` | capsule shape, `Camera3D` that is not a child | run, jump with coyote time, body facing, orbit camera |
| `MomentumTopDownMotor2D` | `CollisionShape2D` | move, sprint, facing |
| `MomentumTopDownMotor3D` | `CollisionShape3D` | move, sprint, facing, 4 or 8-way snap, optional gravity |

For the first-person body, put the capsule's centre at half its height so the feet are at the body's
origin.

## Input

| Action | Key in the sample project | Gamepad | Used by |
|---|---|---|---|
| `move_left`, `move_right`, `move_up`, `move_down` | A, D, W, S | left stick | all |
| `look_left`, `look_right`, `look_up`, `look_down` | mouse | right stick | first and third person |
| `jump` | Space, J | A | platformer, first and third person |
| `dash` | K, L | X | platformer |
| `sprint` | Shift | X | all except the platformer |
| `crouch` | Ctrl | B | first person |
| `reset` | R | Start | platformer |

`reset` and the `look_` actions can be left out. The `look_` actions are only for the stick.

Holding `move_down` and pressing `jump` drops `MomentumBody2D` through a one-way platform.
Set `input_camera` on `MomentumBody3D` to move relative to a camera.

The four non-platformer motors can be driven from code. Turn off `use_builtin_input` and call this
every physics frame:

```gdscript
first_person.set_external_input(move, look_delta, jump_pressed, run_held, crouch_held)
third_person.set_external_input(move, look_delta, jump_pressed, run_held)
top_down.set_external_input(move, sprint_held)
```

For the platformer, drive `MomentumStateMachine` yourself; see below.

## Extending a body

Call `super()` in `_ready`, or the simulation is never set up:

```gdscript
extends MomentumBody2D

func _ready() -> void:
	super()
	motor_landed.connect(_on_landed)

func _on_landed(impact_speed: float) -> void:
	print("landed at ", impact_speed, " m/s")
```

Signals on the platformer bodies: `motor_state_changed`, `motor_jumped`, `motor_air_jumped`,
`motor_landed`, `motor_wall_jumped`, `motor_dash_started`, `motor_dash_ended` and
`motor_forgiveness_triggered`. The first-person and third-person bodies have `jumped` and `landed`,
and the 3D top-down body has `landed`.

`machine.snapshot` holds the current state; it is reused every tick, so read it and do not keep it.

## Config

`MomentumConfig` is a resource. Leave `config` empty to use the defaults. Edits made while the game
runs apply at once. `reset_to_defaults()` restores every value.

The other four motors keep their values on the node.

`units_per_meter` on the 2D bodies is the pixel scale, 100 by default.

## Helpers

- `MomentumRespawner`: add it as a child of any body. Falling `fall_distance` below the last checkpoint
  respawns the body there. Call `set_checkpoint` and `respawn` from your own areas. Under a 2D body, set
  `units_per_meter` to 100.
- `MomentumFollowCamera3D`: keeps a camera at an offset from a target.
- `MomentumFlowMeter`: add it as a child of a platformer body. `current_flow()` goes from 0 to 1 as
  the body keeps its speed and chains moves, and at full flow the body jumps higher and dashes more
  often. It gives the body its own copy of the config the first time it changes a value, so a shared
  config is never changed. Turn off `apply_boosts` to use it only for a HUD. `filled` and `emptied`
  are signals. See [docs/flow-meter.md](../../../docs/flow-meter.md).

`MomentumBody2D.facing` is +1 or -1, for flipping a sprite. With no direction held, the body dashes
the way it faces. Turn off `dash_uses_facing_on_empty_input` to always dash right instead.

## Differences from Unity

| | Unity | Godot |
|---|---|---|
| Forward | +Z | -Z |
| Positive yaw | right | left |
| Stick up | +Y | -Y (flipped where input is read) |
| 2D vertical | up | down the screen |
| `pitchLimit` in third person | (-35, 60) | (-60, 35) |
| `artForwardOffset` default in 2D | 90 | 0 |
| Movement basis option | `basis` | `movement_basis`, because Node3D already has `basis` |

## Driving the simulation yourself

```gdscript
var machine := MomentumStateMachine.new()
machine.setup(MomentumConfig.create_default(), true)   # true for 2D
var input := MomentumFrameInput.new()
var contact := MomentumContact.new()

input.set_state(Vector2(1.0, 0.0), jump_pressed, jump_held, dash_pressed)
machine.tick(1.0 / 60.0, input, grounded, wall_side, contact)
```

`wall_side` is +1 for a wall on the right, -1 for the left and 0 for none. In 3D, pass the direction
into the wall as a sixth argument.

## Debug overlay

Add a `MomentumDebugOverlay` and set its `target` to a `MomentumBody2D`. F1 toggles it and F2
toggles slow motion.

## Tests

From the `godot` folder:

```sh
godot --headless --path . --import
godot --headless --path . --script res://addons/momentum_kit/tests/test_momentum_kit.gd
```

It prints pass and fail totals and exits with 1 if anything failed. Last run on 4.7.2: 209 pass.
GitHub Actions also runs it on 4.3 after a push.

## License

MIT, see [LICENSE.md](LICENSE.md).
