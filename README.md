# Momentum Kit

Character movement for Unity 6, Unreal Engine 5 and Godot 4: platformer, first person, third
person and top-down. Add a motor to a body, press Play, then change the numbers until it feels
right for your game.

Try the 2D platformer in the browser: <https://sleepye5.github.io/momentum-kit/>

![license](https://img.shields.io/badge/license-MIT-2ea44f)
![godot tests](https://github.com/SleepyE5/momentum-kit/actions/workflows/test-godot.yml/badge.svg)
![unreal check](https://github.com/SleepyE5/momentum-kit/actions/workflows/check-unreal-plugin.yml/badge.svg)

| | Unity 6 | Unreal 5 | Godot 4 |
|---|---|---|---|
| Platformer 2D | `PlatformerMotor2D` | - | `MomentumBody2D` |
| Platformer 3D | `PlatformerMotor3D` | `UMomentumComponent` | `MomentumBody3D` |
| First person | `FirstPersonMotor3D` | `UMomentumFirstPersonComponent` | `MomentumFirstPersonMotor3D` |
| Third person | `ThirdPersonMotor3D` | `UMomentumThirdPersonComponent` | `MomentumThirdPersonMotor3D` |
| Top-down 2D | `TopDownMotor2D` | - | `MomentumTopDownMotor2D` |
| Top-down 3D | `TopDownMotor3D` | `UMomentumTopDownComponent` | `MomentumTopDownMotor3D` |
| Respawn and checkpoints | `Respawner` | `UMomentumRespawnComponent` | `MomentumRespawner` |
| Flow meter | `FlowMeter` | - | `MomentumFlowMeter` |
| Speed gate | `FlowGate` | - | - |
| Follow camera | `FollowCamera` | Spring Arm | `MomentumFollowCamera3D` |
| Samples | 6 scenes | 4 game modes | 6 scenes |

The platformer motors have coyote time, jump buffering, variable jump height, apex hang,
optional air jumps, corner correction, wall slide and wall jump, and a dash. They run the same
fixed-step simulation in all three engines, so a jump tuned in one behaves the same in the
others. The other motors are simpler and share one small maths file per engine.

Add a flow meter to a platformer to reward keeping your speed up. It fills while you run fast and
chain jumps, wall jumps and dashes, drains when you slow down, and at full flow jumps 12 % higher
and dashes 35 % more often. Read it for a HUD, or put a `FlowGate` in front of a door that only
opens at speed. See [docs/flow-meter.md](docs/flow-meter.md).

All of them take keyboard, mouse and gamepad, and can be driven from code instead. The platformers
walk slopes and ride moving platforms, and the 2D ones have one-way platforms. Jumps, landings,
wall jumps, dashes and state changes are events you can hook sound and animation to.

There are no third-party dependencies and no art files.

## Quick start

### Unity

To try it, clone this repository and open `unity/DemoProject` in Unity 6000.0 or newer. Open
`Assets/Scenes/Bare2D.unity` and press Play. There is one scene per motor in that folder.

To use it in your own project:

1. **Window > Package Manager > + > Install package from git URL** and paste
   ```
   https://github.com/SleepyE5/momentum-kit.git?path=/unity/Packages/com.sleepye5.momentumkit
   ```
2. Add **Momentum Kit > Platformer Motor 2D** to a sprite. The collider and Rigidbody2D it needs
   are added with it. Put a floor with a `BoxCollider2D` under it.
3. Press Play. A/D or the arrows move, Space jumps, Left Shift dashes.

The other motors are set up the same way. The 3D ones use a `CharacterController`; set its Center Y
to half its height. The first-person motor needs its camera as a child.

The motors work with the old Input Manager and with the Input System package. To drive one from
your own code instead, switch off its built-in input and call `SetExternalInput`.

More: [Unity package README](unity/Packages/com.sleepye5.momentumkit/README.md) and
[demo project README](unity/DemoProject/README.md).

### Godot

To try it, open the `godot` folder as a project in Godot 4.3 or newer and press F5. It starts
in `bare_platformer_2d.tscn`; the other five scenes are next to it.

To use it in your own project:

1. Copy `godot/addons/momentum_kit` into your project's `addons` folder.
2. Add the input actions `move_left`, `move_right`, `move_up`, `move_down`, `jump` and `dash`
   (plus `sprint` and `crouch` for the other motors). You can copy the `[input]` block from
   `godot/project.godot`.
3. Add a **MomentumBody2D** node, give it a CollisionShape2D child with a shape, and put a
   StaticBody2D floor under it.
4. Press F5. The body has no art, so add a sprite or turn on **Debug > Visible Collision Shapes**.

More: [Godot addon README](godot/addons/momentum_kit/README.md).

### Unreal

You need a C++ project on UE 5.4 or newer. Copy `unreal/Plugins/MomentumKit` into its `Plugins`
folder, regenerate project files and build. The plugin is on by default.

To try it, make an empty level, set **World Settings > GameMode Override** to
**MomentumPlatformerSample** (or the FirstPerson, ThirdPerson or TopDown one) and press Play. The
game mode builds a small level and spawns the player.

To use it in your own project:

1. Create a Blueprint based on **Character** and add the **Momentum** component (or another of
   the motors). Turn off **Use Controller Rotation Yaw** on the character.
2. Give it a camera. For first person, turn on **Use Pawn Control Rotation** on the camera; for
   third person, on a spring arm that holds it.
3. Make it the **Default Pawn Class** of your game mode, or place it in a level with collision and
   possess it. WASD or the arrows move, Space jumps, Left Shift dashes.

To use Enhanced Input instead, tick **Use External Input** on the component and call **Set
External Input** every frame. The platformer moves along the world axes unless **Camera Relative
Input** is on.

More: [Unreal plugin README](unreal/Plugins/MomentumKit/README.md).

## Tuning

Platformer values live in one config: a `MotorConfig` asset in Unity
(**Create > Momentum Kit > Movement Config**), a `MomentumConfig` resource in Godot and a
`UMomentumConfig` data asset in Unreal. Leave the slot empty to use the defaults. The names
below are the Unity and Unreal ones; Godot uses `snake_case`.

| If you want | Change |
|---|---|
| Higher or lower jumps | `JumpHeight` (metres) |
| A snappier or floatier jump | `TimeToJumpApex`: lower is snappier. Gravity follows from this and the height. |
| A faster fall | `FallGravityMultiplier` |
| Shorter hops on a quick tap | `JumpCutGravityMultiplier`: higher cuts harder |
| More hang at the top | `ApexGravityMultiplier` (lower) and `ApexVelocityThreshold` (higher) |
| A faster run | `MaxSpeed` |
| Less slippery ground | `GroundAcceleration`, `GroundDeceleration`, `GroundTurnAcceleration` |
| More air control | `AirAcceleration`, `AirTurnAcceleration` |
| More forgiving jumps | `CoyoteTime` (after leaving a ledge) and `JumpBufferTime` (before landing) |
| A double jump | `MaxAirJumps`: 1 |
| A longer dash | `DashSpeed` and `DashDuration`; `MaxAirDashes` for more of them |
| Stickier walls | `WallSlideMaxSpeed` (lower) and `WallStickTime` (higher) |
| A dash with no direction held to go the way you face | `dashUsesFacingOnEmptyInput` on the 2D body (on by default) |
| A bigger reward for speed | the flow meter's `maxJumpHeightBonus` and `maxDashCooldownCut` |

The first-person, third-person and top-down motors keep their values on the component. Start
with the speeds, then `acceleration`, `deceleration` and `turnAcceleration`.

You can tune while playing. In Unity, edit the config in the Inspector. In Godot, use the
**Remote** scene tree. In Unreal, call `ApplyConfig` after changing the asset.

Every default is listed in [section 3 of the spec](docs/movement-math-spec.md#3-configuration-parameters)
and in [docs/locomotion-templates.md](docs/locomotion-templates.md).

## How it is put together

Each platformer motor has two halves:

- **The simulation** decides velocity and state. It knows nothing about the engine's physics.
  It has four states: Grounded, Airborne, WallSlide and Dash.
- **The body** reads input, moves the character, and reports what it hit: grounded, which side
  a wall is on, and whether the last move was blocked.

| | Unity | Godot | Unreal |
|---|---|---|---|
| Simulation | `Runtime/StateMachine/` | `core/motor_state_machine.gd` | `MomentumStateMachine` |
| Config | `Runtime/Core/MotorConfig.cs` | `core/motor_config.gd` | `MomentumConfig` |
| Body | `Runtime/Motors/PlatformerMotor*.cs` | `nodes/momentum_body_*.gd` | `MomentumComponent`, `MomentumCharacterSurface` |
| Shared maths for the other motors | `Runtime/Core/LocomotionMath.cs` | `core/locomotion_math.gd` | `MomentumLocomotionMath` |

The other motors are a single file each, around 200 to 400 lines. In Unreal they share a base
component and are shorter.

## Adding your own

### A platformer state

As an example, say you want a ledge grab.

1. **Id.** Add it at the end of the state list: `MotorStateId` in Unity, the state constants at
   the top of `motor_state_machine.gd`, or `EMomentumState` in Unreal.
2. **Behaviour.** A state has an enter, a tick that sets velocity, and an exit.
   - Unity: copy `States/AirborneState.cs`, then create it in the `MotorStateMachine` constructor.
   - Godot: add a case to `_state_enter`, `_state_tick` and `_state_exit`.
   - Unreal: add `Enter`, `Tick` and `Exit` functions and a row in `StateHandlers`.
3. **Transitions.** Put things the world forces (landing, losing a wall) in
   `EvaluateWorldTransitions` and things the player asks for (a button) in
   `EvaluateActionTransitions`. Godot has the same two functions in `snake_case`.
4. **Values.** Add any new numbers to the config in all the places the existing ones appear:
   the field, the default, and the reset function (plus `ReadParams` and `WriteParams` in Unreal).
5. **Test.** Add one next to the existing ones. `MotorAcceptanceTests.cs` is the place in Unity.

If the state needs new information from the world, add it to `IMovementSurface` (Unity),
`IMomentumSurface` (Unreal) or the contact object (Godot).

### A motor

Copy the motor closest to what you want. `TopDownMotor3D` is the smallest. In Unreal, derive from
`UMomentumLocomotionComponent` and override `Simulate`. Keep the
`useBuiltInInput` switch and `SetExternalInput` so it can be driven by tests and AI, and use
`LocomotionMath.Drive` for acceleration so the numbers mean the same thing as in the others.

### A different physics backend

Implement `IMovementSurface` in Unity or `IMomentumSurface` in Unreal and pass it to the state
machine. In Godot, call `MomentumStateMachine.tick` with your own grounded, wall and contact
values.

## Known limits

- The Unreal plugin has no 2D motors and no flow meter.
- `FlowGate` is Unity only for now. In Godot, check `current_flow()` from your own area.
- With the old Input Manager, Unity reads gamepad sticks for movement but not for looking around.
- Nothing here is networked.
- Not tested: a physical gamepad, Unreal 5.4 and Unity versions other than the one below.
- In Godot, keep physics at 60 ticks per second, or set `time_step` to match.

## Tests

| Engine | Version | Result | How to run |
|---|---|---|---|
| Unity | 6000.0.80f1 | 102 pass | Test Runner > PlayMode in `unity/DemoProject` |
| Godot | 4.7.2 | 209 checks pass, 6 scenes start | `godot --headless --path godot --script res://addons/momentum_kit/tests/test_momentum_kit.gd` |
| Unreal | 5.7.4 and 5.8 | 28 pass | `Automation RunTests MomentumKit` |

GitHub Actions runs the Godot suite on 4.3 and 4.7.2 after a push, and checks the structure of the
Unreal plugin. The other rows are run by hand, on Windows.

## Documentation

- [docs/movement-math-spec.md](docs/movement-math-spec.md): the platformer rules and test numbers
- [docs/locomotion-templates.md](docs/locomotion-templates.md): the first-person, third-person and top-down rules
- [docs/flow-meter.md](docs/flow-meter.md): the flow meter's rules, boosts and defaults
- [Unity package](unity/Packages/com.sleepye5.momentumkit/README.md), [changelog](unity/Packages/com.sleepye5.momentumkit/CHANGELOG.md) and [demo project](unity/DemoProject/README.md)
- [Godot addon](godot/addons/momentum_kit/README.md)
- [Unreal plugin](unreal/Plugins/MomentumKit/README.md)

## Browser demo

`demo/` is a WebGL build of the `Bare2D` scene, served at
<https://sleepye5.github.io/momentum-kit/>. To rebuild it, see the
[demo project README](unity/DemoProject/README.md#webgl-build).

## License

MIT. See [LICENSE.md](LICENSE.md).
Copyright © 2026 Enrico Sgiarovello ([SleepyE5](https://github.com/SleepyE5)).
