# Momentum Kit for Unreal Engine

Movement components for `ACharacter`, on UE 5.4 and newer. The repository README has a
[tuning guide](../../../README.md#tuning) and steps for
[adding your own state or motor](../../../README.md#adding-your-own).

| Component | What it does |
|---|---|
| `UMomentumComponent` | platformer: coyote time, jump buffer, variable jump, air jumps, apex hang, corner correction, wall slide and jump, dash |
| `UMomentumFirstPersonComponent` | walk, run, crouch, jump, mouse look |
| `UMomentumThirdPersonComponent` | run, jump with coyote time, body facing, orbit camera |
| `UMomentumTopDownComponent` | move, sprint, facing, 4 or 8-way snap, optional gravity |
| `UMomentumRespawnComponent` | puts any of them back on a checkpoint after a fall |

The last three motors follow [docs/locomotion-templates.md](../../../docs/locomotion-templates.md).
All of them walk slopes, climb steps up to 30 cm and ride moving platforms.

## Install

1. Copy `MomentumKit` into your project's `Plugins` folder. The project needs C++.
2. Regenerate project files and build.

The plugin is on by default. Turn it off in **Edit > Plugins**.

## Try it

Make an empty level, set **World Settings > GameMode Override** to one of the sample modes and press
Play: **MomentumPlatformerSample**, **MomentumFirstPersonSample**, **MomentumThirdPersonSample** or
**MomentumTopDownSample**. Each builds a level from boxes and spawns the matching character from
`MomentumSampleCharacters.cpp`, which is the code to copy.

## Set up a character

1. Create a Blueprint based on **Character**.
2. Add one of the motors.
3. Turn off **Use Controller Rotation Yaw** on the character. The platformer can also have **Face
   Movement Direction** turned off instead.
4. For first person, add a camera with **Use Pawn Control Rotation** on. For third person, add a
   spring arm with it on and a camera on the arm.
5. Optionally add **Momentum Respawn**. For the platformer, optionally create a data asset of class
   **MomentumConfig** and assign it.

| Action | Keys | Gamepad |
|---|---|---|
| Move | WASD or arrows | left stick |
| Look | mouse | right stick |
| Jump | Space | A |
| Dash, run, sprint | Left Shift | X |
| Crouch | Left Control | B |

The keys and buttons are properties of the component. If the pawn binds the axes `MoveRight` and
`MoveForward`, the platformer reads those instead of WASD.

For Enhanced Input, AI or replays, tick **Use External Input** and call **Set External Input** every
frame.

The platformer moves along the world axes, with `Move.X` as world X. Turn on **Camera Relative Input**
to follow the control rotation.

The motors turn off `CharacterMovementComponent`, which would otherwise apply a second gravity to the
same capsule.

```cpp
#include "MomentumComponent.h"

Motor = CreateDefaultSubobject<UMomentumComponent>(TEXT("Motor"));
Motor->bUseExternalInput = true;

// Every frame:
Motor->SetExternalInput(FMomentumFrameInput(Move, bJumpPressed, bJumpHeld, bDashPressed));
```

`bJumpPressed` and `bDashPressed` should be true only on the frame the button went down.

## Units

The simulation and the config are in metres. `GetVelocityCm` and `GetVerticalSpeedCm` return
centimetres per second; `GetSnapshot` returns metres per second. `ResetMotor` takes cm/s.

## Config

`UMomentumConfig` holds every value. The component works on a copy; call `ApplyConfig` to pick up
changes while playing, which keeps velocity, timers and state.

`ResetToDefaults` restores every value.

## Events

| Delegate | Payload |
|---|---|
| `OnMotorStateChanged` | old state, new state |
| `OnJumped`, `OnAirJumped` | |
| `OnLanded` | impact speed, m/s |
| `OnWallJumped` | wall side, +1 or -1 |
| `OnDashStarted` | direction |
| `OnDashEnded` | fraction of speed kept |
| `OnForgivenessTriggered` | which mechanic helped |

The other motors have `OnJumped` and `OnLanded`.

Tick **Draw Debug** on the platformer to see the probes, state and velocity.

## Files

| File | Contents |
|---|---|
| `MomentumTypes.h` | parameters, defaults, input, snapshot, events, `IMomentumSurface` |
| `MomentumConfig.h` | the data asset |
| `MomentumStateMachine.h` | the simulation |
| `MomentumComponent.h` | the platformer component |
| `MomentumLocomotionComponent.h` | base of the other three motors |
| `MomentumCharacterSurface.h` | collision, used by all of them |
| `MomentumLocomotionMath.h`, `MomentumPlayerInput.h` | shared maths and input |
| `MomentumKitSamples` | the sample game modes and characters |
| `MomentumKitTests` | automation tests, editor only |

## Tests

```
UnrealEditor-Cmd.exe <Project>.uproject -ExecCmds="Automation RunTests MomentumKit; Quit" -unattended -nullrhi -stdout
```

Or run `MomentumKit` from **Tools > Test Automation**. There are 28 tests. Last
run on UE 5.7.4 and 5.8, all passing. 5.4 has not been built.

## Troubleshooting

- **The character does not move.** It is not possessed, or **Use External Input** is on and nothing
  calls **Set External Input**.
- **It falls through the floor.** Something else set a movement mode on
  `CharacterMovementComponent`.
- **Anything else.** Look for `LogMomentumKit` in the log.

## License

MIT, see [LICENSE.md](LICENSE.md).
