# Changelog

Changes to `com.sleepye5.momentumkit`. The format follows
[Keep a Changelog](https://keepachangelog.com/en/1.1.0/).

## [Unreleased]

### Breaking changes

- **All engines: renamed to Momentum Kit.** In Unity, install `com.sleepye5.momentumkit` in place of the
  old package and change `using` lines to `SleepyE5.MomentumKit`; script GUIDs are unchanged. In Godot,
  use `addons/momentum_kit` and the `Momentum*` class names. In Unreal, use the `MomentumKit` plugin and
  the `UMomentum*` types; Blueprints and assets made with the old classes have to be recreated.
- **Unreal: presets removed.** `ApplyPreset`, the `Make...Preset` and `MakeConfigForPreset` functions,
  `MakeForPreset`, `EMomentumPreset` and the `Preset` field are gone. Put the values you want in a
  `MomentumConfig` asset and call `ApplyConfig`.
- **Unity: mouse look is about 20 times faster with the old Input Manager.** The settings are in
  degrees per pixel but were applied to axis units. Divide any `yawDegreesPerPixel`,
  `pitchDegreesPerPixel` or `orbitDegreesPerPixel` you raised to make up for it.
- **Unreal: WASD, the arrows and the gamepad move the character when no axis is bound.** Turn off
  `Use Built In Keys` for the old behaviour.

### Added

- `FirstPersonMotor3D`, `ThirdPersonMotor3D`, `TopDownMotor2D`, `TopDownMotor3D` and the shared
  `LocomotionMath`.
- `MotorStateMachine.ApplyConfig`, which swaps the config and keeps velocity, timers and state.
- `DriveFromUpdate` on the platformer motors.
- Tests for the sample scenes and for every motor against real colliders.
- `PlatformerMotor2D.GroundLayer` and `WallLayer` are public.
- Unity and Godot: a flow meter (`FlowMeter`, `MomentumFlowMeter`) that fills while the body keeps
  its speed and chains moves, and raises the jump and shortens the dash cooldown at full flow. Its
  rules are in `FlowModel` and `MomentumFlowModel` and in `docs/flow-meter.md`.
- Unity: `FlowGate`, a barrier that opens when a flow meter nearby is full enough.
- Godot: `MomentumBody2D.facing` and `dash_uses_facing_on_empty_input`.
- All engines: `MaxAirJumps`, off by default, with an air-jump event.
- All engines: 3D wall slide and wall jump work on walls facing any direction.
- All engines: a respawner with checkpoints, and gamepad input.
- Unity: the motors work with the Input System package as well as the old Input Manager.
- Unity: `FollowCamera` and `PlatformerEvents`. `Jumped` and `Landed` events on the first-person and
  third-person motors, `Landed` on the 3D top-down motor.
- Unity: `PlatformerMotor2D` walks slopes, lands on one-way platforms and drops through them.
- Godot: `MomentumFollowCamera3D`, `drop_through`, `input_camera` on `MomentumBody3D`, right-stick
  look, and `jumped` and `landed` signals on the first-person and third-person bodies. Escape frees
  the mouse in first person and a click captures it again.
- Unreal: first-person, third-person and top-down components, `UMomentumRespawnComponent`, and sample
  game modes that need no map.
- Unreal: `UMomentumComponent` walks slopes, climbs steps up to 30 cm, rides moving platforms, and has
  `RespawnAt`, `OnAirJumped`, `OnDashEnded` and `Camera Relative Input`.

### Changed

- The kit is now called Momentum Kit.
- Editing a `MotorConfig` in the Inspector during play mode updates the running motors.
- One default config instead of three presets.
- Unreal: the plugin is enabled by default, so copying it into a project is enough.
- The Playground Gym sample was replaced by six small scenes in the demo project.
- `CoyoteTimeInTicks` and `JumpBufferTimeInTicks` round down, matching the simulation.
- Releasing run or sprint slows down at the deceleration rate instead of at once.
- 2D platformers: a dash with no direction held goes the way the body faces, as the 3D one already
  did, instead of always to the right. `dashUsesFacingOnEmptyInput` is now on by default in Unity.

### Fixed

- `PlatformerMotor3D` detected its own controller as ground and walls, so it never fell, and it
  reported walls on the wrong side.
- `PlatformerMotor3D` kept following a platform after stepping off it, and left the ground when
  walking down a slope.
- A jump or dash press was lost on frames that ran no tick, which happens above 60 fps.
- Hitting a ceiling did not stop the rise, in all motors that jump.
- A dash into a wall kept going for its full length.
- Unity: the package now pulls in the physics modules it needs.
- Godot: the platformer bodies logged an error every frame when the `reset` action was missing.
- The snapshot kept its old values after a respawn until the next tick.
- A wall jump during the stick grace did nothing, and a wall jump could fire during the lockout.
- Every wall jump was reported as buffered.
- Low jumps could be cancelled by the ground probe on the first tick.
- `ApplyConfig` reset the timers and leaked the previous runtime config.
- Corner correction always lifted the full distance and ignored ceilings.
- The first-person camera did not lower when crouching, and the body could stand up into a ceiling.
- The four new motors threw an exception every frame in projects without the old Input Manager.
- `TopDownMotor2D` could not start moving at 60 Hz, and swept the wrong shape after turning.
- `PlatformerMotor2D` treated its own collider as a wall and missed real landings.

## [1.0.0] - 2026-11-27

First release: the platformer simulation, `PlatformerMotor2D`, `PlatformerMotor3D`, the config
Inspector, the debug overlay, the test suite and the Playground Gym sample.
