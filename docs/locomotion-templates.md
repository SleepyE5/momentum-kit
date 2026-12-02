# Momentum Kit: first-person, third-person and top-down motors

The rules these four motors follow in every port, and their default values. The platformer has its
own document, [movement-math-spec.md](movement-math-spec.md).

The platformer runs on a fixed tick because its timing windows have to be exact. These motors have
no such windows, so they run once per frame with that frame's delta time.

## 1. Shared rules

The code is `LocomotionMath` in Unity and `MomentumLocomotionMath` in Godot and Unreal.

### 1.1 Drive

```
drive(current, desired, acceleration, deceleration, turnAcceleration, dt):
    delta = desired - current
    if |delta| is ~0: return current

    if dot(current, desired) < 0:   rate = turnAcceleration
    else if |desired| < |current|:  rate = deceleration
    else:                           rate = acceleration

    return current + normalize(delta) * min(|delta|, rate * dt)
```

It never overshoots. In a straight line it matches the platformer's drive. On a diagonal it differs
slightly: the platformer approaches each axis separately.

### 1.2 Input

Sticks go through a radial deadzone that rescales the rest of the range, so full tilt is still 1:

```
withDeadzone(raw, deadzone):
    if |raw| <= deadzone: return 0
    return normalize(raw) * clamp01((|raw| - deadzone) / (1 - deadzone))
```

### 1.3 Basis

```
basisMove(forward, right, stick):
    drop the vertical part of forward and right
    use the world axes if either has no horizontal part
    dir = normalize(forward) * stick.y + normalize(right) * stick.x
    return clampLength((dir.x, dir.z), 1)
```

Dropping the vertical part keeps the speed the same when the camera looks at the floor.

| Motor | Default basis |
|---|---|
| First person | camera |
| Third person | camera |
| Top-down 2D and 3D | world |

### 1.4 Turning

`turnToward(current, target, degreesPerSecond, dt)` takes the short way round. A rate of zero freezes
the angle and a very large one snaps it.

### 1.5 Jump and gravity

```
launch speed = sqrt(2 * gravity * jumpHeight)
velocity     = max(velocity - gravity * dt, -maxFallSpeed)     # then move by velocity * dt
```

Jump height is the input, so changing gravity does not change it. On the ground the vertical speed
is held at -0.5 m/s to keep contact. Hitting a ceiling sets an upward speed to zero.

## 2. First person

Walks, runs, crouches and jumps relative to the camera. Mouse look turns the body for yaw and the
camera for pitch. The camera should be a child of the body.

Crouching shrinks the capsule with its bottom fixed, and lowers the camera by the same amount. The
body stays crouched while there is no room to stand.

`lookDelta` is in mouse pixels. A right stick adds to it: 900 pixels per second at full tilt.

| Setting | Default |
|---|---|
| `walkSpeed` / `runSpeed` / `crouchSpeed` | 2.4 / 5.2 / 1.3 |
| `acceleration` / `deceleration` / `turnAcceleration` | 14 / 16 / 22 |
| `inputDeadzone` | 0.05 |
| `gravity` / `jumpHeight` / `maxFallSpeed` | 24 / 1.25 / 40 |
| `standHeight` / `crouchHeight` / `heightChangeSpeed` | 1.8 / 1.0 / 6 |
| `yawDegreesPerPixel` / `pitchDegreesPerPixel` | 0.12 / 0.12 |
| `pitchLimit` | (-85, 85) |

## 3. Third person

Runs and jumps with a coyote window, turns the body toward its movement, and orbits a camera around
it. Set `driveCamera` to false to use your own camera.

Facing modes: face movement, face `aimTarget` (strafing), or fixed.

| Setting | Default |
|---|---|
| `walkSpeed` / `runSpeed` | 3.2 / 6.0 |
| `acceleration` / `deceleration` / `turnAcceleration` | 12 / 14 / 20 |
| `inputDeadzone` | 0.05 |
| `turnDegreesPerSecond` | 540 |
| `gravity` / `jumpHeight` / `maxFallSpeed` / `coyoteTime` | 24 / 1.5 / 40 / 0.12 |
| `followOffset` | (0, 1.9, -4.2) |
| `pivotOffset` | (0, 1.2, 0) |
| `orbitDegreesPerPixel` | 0.15 |
| `pitchLimit` | (-35, 60) |

## 4. Top-down 2D

No gravity. The body slides along walls, and a blocked direction loses its speed. Unity uses one box
cast per axis at the body's current angle; Godot uses `move_and_slide` in floating mode.

Facing modes: none, face movement, or face `aimTarget`.

| Setting | Default |
|---|---|
| `moveSpeed` / `sprintMultiplier` | 4.5 / 1.55 |
| `acceleration` / `deceleration` / `turnAcceleration` | 16 / 18 / 26 |
| `inputDeadzone` | 0.05 |
| `turnDegreesPerSecond` | 720 |
| `artForwardOffset` | 90 in Unity, 0 in Godot |
| `basisSkew` | 0 |

## 5. Top-down 3D

Movement on the ground plane with optional gravity. `snapToEightDirections` rounds the heading to
45 degrees, and adding `snapToFourDirections` makes it 90. Snapping keeps the magnitude, so a
half-tilted stick still walks.

| Setting | Default |
|---|---|
| `moveSpeed` / `sprintMultiplier` | 4.2 / 1.5 |
| `acceleration` / `deceleration` / `turnAcceleration` | 18 / 20 / 30 |
| `inputDeadzone` | 0.05 |
| `turnDegreesPerSecond` | 540 |
| `artForwardOffset` | 0 |
| `useGravity` / `gravity` / `maxFallSpeed` | true / 24 / 40 |

## 6. Driving a motor from code

Turn off `useBuiltInInput` (`use_builtin_input` in Godot) and call once per frame:

```
first person:  SetExternalInput(move, lookDelta, jumpPressed, runHeld, crouchHeld)
third person:  SetExternalInput(move, lookDelta, jumpPressed, runHeld)
top-down:      SetExternalInput(move, sprintHeld)
```

`lookDelta` and `jumpPressed` are used once. The rest holds until the next call.

## 7. Engine differences

| | Unity | Godot | Unreal |
|---|---|---|---|
| Forward | +Z | -Z | +X |
| Positive yaw | right | left | right |
| Stick up | +Y | -Y, flipped where input is read | +Y |
| Third-person camera | `followOffset` (0, 1.9, -4.2) | `follow_offset` (0, 1.9, 4.2) | a spring arm |
| Third-person `pitchLimit` | (-35, 60) | (-60, 35) | (-60, 35) |
| Movement basis option | `basis` | `movement_basis` | `bCameraRelative` in third person, `ViewYaw` in top-down |
| Look sensitivity, first person | yaw and pitch | yaw and pitch | one `DegreesPerPixel` |
| Top-down 2D | yes | yes | no |

Unreal settings use the names above in PascalCase, in metres.
