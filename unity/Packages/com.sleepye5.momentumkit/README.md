# Momentum Kit for Unity

Six character motors for Unity 6000.0 and newer. Add one to a GameObject, press Play, then change
the numbers. The repository README has a [tuning guide](../../../README.md#tuning) and steps for
[adding your own state or motor](../../../README.md#adding-your-own).

## Install

**Window > Package Manager > + > Install package from git URL**:

```
https://github.com/SleepyE5/momentum-kit.git?path=/unity/Packages/com.sleepye5.momentumkit
```

From a local checkout, use **Install package from disk** and pick this folder's `package.json`.
Or open `unity/DemoProject`, which already has the package and one scene per motor.

## Motors

| Motor | Needs | What it does |
|---|---|---|
| `PlatformerMotor2D` | `Rigidbody2D`, `BoxCollider2D` | coyote time, jump buffer, variable jump, air jumps, apex hang, corner correction, wall slide and jump, dash, slopes, one-way platforms |
| `PlatformerMotor3D` | `CharacterController` | the same simulation in 3D |
| `FirstPersonMotor3D` | `CharacterController`, a camera as a child | walk, run, crouch, jump, mouse look |
| `ThirdPersonMotor3D` | `CharacterController`, a camera that is not a child | run, jump with coyote time, body facing, orbit camera |
| `TopDownMotor2D` | `Rigidbody2D` | move, sprint, facing, box-cast collision |
| `TopDownMotor3D` | `CharacterController` | move, sprint, facing, 4 or 8-way snap, optional gravity |

Missing colliders are added for you. The motors with a `CharacterController` expect its feet at the
transform, so set the controller's Center Y to half its height.

Adding a motor from code:

```csharp
using SleepyE5.MomentumKit;

PlatformerMotor2D motor = gameObject.AddComponent<PlatformerMotor2D>();
motor.Subscribe(e =>
{
    if (e.Type == MotorEventType.Landed) Debug.Log("landed at " + e.ValueA + " m/s");
});

FirstPersonMotor3D fp = player.AddComponent<FirstPersonMotor3D>();
fp.runSpeed = 6.2f;
```

To use your own `MotorConfig`, assign `motor.config` before `Awake` (add the component to an
inactive GameObject) or call `motor.ApplyConfig(config)` later.

## Input

Every motor reads the keyboard, the mouse and a gamepad by default, through the old Input Manager if
it is on and the Input System package if not. The keys and buttons are in the Inspector. The sticks
move and look; looking with a stick needs the Input System.

For your own actions, AI or a replay, turn off the built-in input and call `SetExternalInput` once
per frame:

```csharp
platformer.SetExternalInput(move, jumpPressed, jumpHeld, dashPressed);
firstPerson.SetExternalInput(move, lookDelta, jumpPressed, runHeld, crouchHeld);
thirdPerson.SetExternalInput(move, lookDelta, jumpPressed, runHeld);
topDown.SetExternalInput(move, sprintHeld);
```

`jumpPressed` and `dashPressed` should be true only on the frame the button went down.

## Config

Create one with **Create > Momentum Kit > Movement Config**. The Inspector shows the gravity and
launch speed that follow from the numbers. Motors run on a copy, so playing never changes the asset;
edits made in the Inspector during play mode are passed on to the running motors. From code, change
`motor.Config` directly or call `ApplyConfig`. Both keep velocity, timers and state.

The other four motors keep their values on the component.

## Reading state

```csharp
MotorStateSnapshot s = motor.Snapshot;
bool atApex = s.IsAtJumpApex;
int dashes = s.AirDashesRemaining;

float blend = thirdPerson.SpeedFraction;   // 0..1, for a blend tree
```

Events come through `Subscribe`:

| Event | Payload |
|---|---|
| `StateChanged` | `OldState`, `NewState` |
| `Jumped` | `IntA`: 1 for an air jump, 0 otherwise |
| `Landed` | `ValueA`: impact speed |
| `WallJumped` | `IntA`: wall side, +1 right or -1 left. `ValueA`, `ValueB`: direction into the wall |
| `DashStarted` | `ValueA`, `ValueB`: direction |
| `DashEnded` | `ValueA`: fraction of speed kept |
| `Forgiveness` | `Reason`: which mechanic helped |

`FirstPersonMotor3D` and `ThirdPersonMotor3D` have C# events `Jumped` and `Landed`, and
`TopDownMotor3D` has `Landed`.

**Window > Momentum Kit > Debug Overlay** draws the selected platformer motor's probes, velocity and
timers in the Scene view.

## Helpers

- `Respawner`: put it next to any motor. Falling `fallDistance` below the last checkpoint respawns
  the motor there. Call `SetCheckpoint` and `Respawn` from your own triggers.
- `FollowCamera`: keeps a camera at an offset from a target.
- `PlatformerEvents`: the platformer events as UnityEvents, for sound and animation.
- `FlowMeter`: put it next to a platformer motor. `CurrentFlow` goes from 0 to 1 as the body keeps
  its speed and chains moves, and at full flow the motor jumps higher and dashes more often. Turn off
  `applyBoosts` to use it only for a HUD. `filled` and `emptied` are UnityEvents. While boosts are on,
  set `BaseJumpHeight` and `BaseDashCooldown` on the meter rather than on the config. See
  [docs/flow-meter.md](../../../docs/flow-meter.md).
- `FlowGate`: switches off its colliders when a `FlowMeter` nearby has at least `requiredFlow`, for
  doors and barriers that only open at speed.

With no direction held, `PlatformerMotor2D` dashes the way it faces. Turn off
`dashUsesFacingOnEmptyInput` to always dash right instead.

One-way platforms are ordinary `PlatformEffector2D` colliders. Hold down and jump to drop through
one, or call `DropThrough()`.

## Driving the simulation yourself

Turn off `DriveFromUpdate` and call `motor.Step(deltaTime, input)`. To go without a motor, give
`MotorStateMachine` your own `IMovementSurface`:

```csharp
var machine = new MotorStateMachine();
machine.Initialise(config, mySurface);
machine.Tick(1f / 60f, input);
```

## Files

| Path | Contents |
|---|---|
| `Runtime/Core/` | config, input, snapshot, events, `IMovementSurface`, `LocomotionMath`, `MotorInput`, `FlowModel` |
| `Runtime/StateMachine/` | the platformer simulation and its four states |
| `Runtime/Motors/` | the six motors |
| `Runtime/Helpers/` | respawner, follow camera, UnityEvents, flow meter and gate |
| `Editor/` | config Inspector and debug overlay |
| `Tests/Runtime/` | PlayMode tests |

## Tests

Add `"testables": ["com.sleepye5.momentumkit"]` to your project's `Packages/manifest.json`, then run
**Window > General > Test Runner > PlayMode**. The demo project has this set already.

| File | Tests | Covers |
|---|---|---|
| `MotorAcceptanceTests` | 33 | spec section 12 |
| `MotorContractTests` | 13 | defaults, fixed step, allocations |
| `PlatformerMotorTests` | 17 | the platformer motors and the helpers against real colliders |
| `FlowModelTests` | 9 | the flow meter's rules |
| `MotorTemplateTests` | 11 | the other four motors against real colliders |
| `LocomotionMathTests` | 23 | the shared maths |
| `BareSceneTests` | 7 | the sample scenes load and build their player (demo project only) |

## License

MIT, see [LICENSE.md](LICENSE.md).
