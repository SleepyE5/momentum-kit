# Momentum Kit: platformer specification

Version 2.0.0 · Enrico Sgiarovello ([SleepyE5](https://github.com/SleepyE5))

The rules of the platformer simulation. The Unity, Unreal and Godot ports all implement this
document; where one disagrees with it, the port is wrong. The other motors are described in
[locomotion-templates.md](locomotion-templates.md).

The simulation makes no engine physics calls, so it can be tested without a scene.

---

## 1. Conventions

| Item | Value |
|---|---|
| Length unit | 1 unit = 1 metre |
| Axes | `+X` right, `+Y` up, `+Z` forward (3D). 2D uses the `X/Y` plane. |
| 2D plane | The 2D motor always simulates on `X/Y`. The 3D motor simulates on `X/Z` for planar input and `Y` for vertical, and reports vertical velocity separately. |
| Wall side | `wallNormalX` is `+1` for a wall on the player's right, `-1` for the left and `0` for none. It points from the player into the wall, so it is the negative of the contact normal's x. |
| Wall direction | In 3D, the horizontal unit vector from the player into the wall, or zero for none. In 2D it is `(wallNormalX, 0)`. In 3D `wallNormalX` is the sign of its x, or 0 for a wall that mostly faces z. |
| Wall jump | Launches **away** from the wall, at `WallJumpVelocity.x` along the wall direction (§8). A wall on the right gives `-12.5`, to the left. |
| Slide exit | "Moving away from the wall" is `dot(move, wallDirection) < -InputDeadzone`. |
| Timestep | Fixed, `TimeStep = 1/60 s`. A frame runs at most `MaxSubSteps = 4` ticks (§11). |
| Gravity sign | The config stores magnitudes. The simulation applies them as negative `Y`. |
| Precision | Parameters and timers are single precision in Unity and Unreal. Godot scripts use doubles, and Unreal's `FVector` is double. The tolerances in §12 cover the difference. |

### 1.1 UnitsPerMeter

The simulation is always in metres. The body converts to engine units:

| Engine / space | UnitsPerMeter |
|---|---|
| Unity 2D and 3D | `1.0` |
| Godot 3D | `1.0` |
| Godot 2D | `100.0` (px per m) |
| Unreal (cm) | `100.0` |

The state machine never reads `UnitsPerMeter`. In Godot the value on the body node is the one used.

---

## 2. Data model

### 2.1 `MotorFrameInput`

| Field | Type | Meaning |
|---|---|---|
| `Move` | vector2 | Planar input, magnitude at most 1. In 2D `x` drives the body and `y` (up positive) only aims a dash. |
| `JumpPressed` | bool | `true` only on the tick the key transitioned to down. |
| `JumpHeld` | bool | `true` while the key is down. |
| `DashPressed` | bool | `true` only on the tick the key transitioned to down. |

The body works out `*Pressed` as `down && !previousDown`. A press on a frame that runs no tick is kept
until the next tick.

### 2.2 `MotorStateId`

Four states, in this order:

```
Grounded = 0, Airborne = 1, WallSlide = 2, Dash = 3
```

### 2.3 `MotorStateSnapshot`

Read-only state, written once per tick and on reset.

| Field | Notes |
|---|---|
| `State` | current state |
| `PlanarVelocity`, `VerticalVelocity` | metres per second. Unreal has one `Velocity` with Z up, plus `VerticalVelocity`. |
| `Speed` | planar speed plus absolute vertical speed |
| `RemainingCoyoteTime`, `RemainingJumpBufferTime`, `RemainingDashCooldown`, `RemainingWallStickTime`, `RemainingWallJumpLockout` | seconds |
| `AirDashesRemaining`, `AirJumpsRemaining` | `0..MaxAirDashes`, `0..MaxAirJumps` |
| `IsAtJumpApex` | the apex hang applies (§5.3) |
| `IsGrounded`, `WallNormalX` | what the body reported |
| `LastJumpUsedCoyote`, `LastJumpUsedBuffer` | set by a jump, cleared by the next |
| `TimeInState`, `Time`, `TickCount` | since entering the state, and since reset |
| `DroppedTicks`, `DroppedEventCount` | §11 |

### 2.4 Events

Sent after the tick, in the order they happened.

| Event | Payload | Fires when |
|---|---|---|
| `OnStateChanged` | `(oldState, newState)` | the state changes |
| `OnJumped` | none | a jump impulse is applied (ground, coyote or buffered) |
| `OnAirJumped` | none | an air jump (§7.2). In Unity, `Jumped` with `IntA = 1`. |
| `OnForgivenessTriggered` | `(reason)` | a forgiveness mechanic helped the player |
| `OnWallJumped` | `(wallNormalX)` | a wall jump impulse is applied |
| `OnDashStarted` | `(dashDirection)` | a dash enters the `Dash` state |
| `OnLanded` | `(impactSpeed)` | the body lands with a downward speed of at least `LandEventThreshold` |
| `OnDashEnded` | `(keep)` | a dash ends, with the fraction of speed kept |

Forgiveness reasons: `Coyote`, `Buffer`, `CornerCorrection`, `WallStick`, `ApexHang`, `DashMomentum`.

Unity sends these as `MotorEventType` values through one subscription; Godot as `motor_*` signals.

---

## 3. Configuration parameters

These are the fields of `MotorConfig` (Unity), `UMomentumConfig` (Unreal) and `MomentumConfig`
(Godot, in `snake_case`). Derived values are computed when read.

### 3.1 Run

| Parameter | Default |
|---|---|
| `MaxSpeed` | `11.0` |
| `GroundAcceleration` | `95.0` |
| `GroundDeceleration` | `110.0` |
| `GroundTurnAcceleration` | `150.0` |
| `AirAcceleration` | `65.0` |
| `AirDeceleration` | `45.0` |
| `AirTurnAcceleration` | `85.0` |

### 3.2 Jump & gravity

| Parameter | Default |
|---|---|
| `JumpHeight` | `3.6` |
| `TimeToJumpApex` | `0.36` |
| `FallGravityMultiplier` | `1.65` |
| `JumpCutGravityMultiplier` | `2.8` |
| `MaxFallSpeed` | `24.0` |
| `MaxAirJumps` | `0` |

Derived (base defaults shown):

```
BaseGravityMagnitude = (2 * JumpHeight) / (TimeToJumpApex * TimeToJumpApex)   = 55.555556
InitialJumpVelocity  = BaseGravityMagnitude * TimeToJumpApex                  = 20.000000
JumpApexHeight       = JumpHeight                                             = 3.6        (pure ballistic, no apex hang)
TimeToFallFromApex   = TimeToJumpApex / sqrt(FallGravityMultiplier)           = 0.280260
```

The formulas follow from constant acceleration: a launch at `v` under gravity `g` peaks at
`v² / 2g` after `v / g` seconds.

### 3.3 Apex hang window

| Parameter | Default |
|---|---|
| `ApexVelocityThreshold` | `2.2` |
| `ApexGravityMultiplier` | `0.45` |
| `ApexSpeedBonus` | `1.15` |

### 3.4 Forgiveness & corner polish

| Parameter | Default |
|---|---|
| `CoyoteTime` | `0.12` |
| `JumpBufferTime` | `0.14` |
| `CornerCorrectionDistance` | `0.28` |
| `WallStickTime` | `0.10` |
| `LandEventThreshold` | `1.0` |

### 3.5 Wall slide & wall jump

Unreal prefixes the booleans here and in 3.6 with `b`.

| Parameter | Default |
|---|---|
| `EnableWallMechanics` | `true` |
| `WallSlideMaxSpeed` | `3.2` |
| `WallSlideAcceleration` | `25.0` |
| `WallJumpVelocity` | `(12.5, 15.5)` |
| `WallJumpControlLockTime` | `0.14` |

### 3.6 Dash

| Parameter | Default |
|---|---|
| `EnableDash` | `true` |
| `AllowDiagonalDash` | `true` |
| `DashSpeed` | `24.0` |
| `DashDuration` | `0.16` |
| `DashCooldown` | `0.25` |
| `MaxAirDashes` | `1` |
| `DashEndMomentumMultiplier` | `0.55` |

### 3.7 Structural

`TimeStep = 1/60`, `MaxSubSteps = 4`, `UnitsPerMeter = 1` (100 in Unreal, §1.1),
`SkinWidth = 0.01` and `MaxDepenetrationDepth = 0.2` (collision only), `InputDeadzone = 0.01`.

---

## 4. Per-tick execution order

The order matters: the numbers in §12 depend on it.

1. **Clamp dt.** `dt = min(deltaTime, TimeStep * MaxSubSteps)`; if `dt <= 0`, return unchanged.
2. **Advance clocks.** `Time += dt`, `TimeInState += dt`.
3. **Tick timers down** by `dt`, clamped at 0: jump buffer, coyote, dash, dash cooldown, wall stick, wall-jump lockout.
4. **Read the surface and input.** An airborne body that is still rising counts as not grounded. During the wall-stick grace the last wall side is kept (§8). If `JumpPressed`, set `JumpBufferTimer = JumpBufferTime`.
5. **Refresh coyote.** If grounded, `CoyoteTimer = CoyoteTime`. A jump later in the tick sets it back to 0.
6. **World transitions:** landing, leaving the ground, entering or losing a wall, a dash ending.
7. **Player transitions:** dash, then jump or wall jump. They see the state from step 6, so a landing and its buffered jump share a tick.
8. **Compute horizontal drive** (§5.1) and apply gravity (§5.2) to velocity.
9. **Integrate.** Semi-implicit Euler, velocity first: `v += g*dt` then `p += v*dt`.
10. **Move and collide**, then corner correction (§9). If the move was blocked upward, set an upward `v.y` to 0.
11. **Clamp fall speed** `v.y = max(v.y, -MaxFallSpeed)`.
12. **Write snapshot**, append queued events.

---

## 5. Grounded, Airborne, gravity

### 5.1 Horizontal drive

```
direction   = normalise(Move.xz or Move.x)          // 2D uses Move.x only
isTurning   = dot(velocityXY, direction) < 0 && |velocityXY| > 0
hasInput    = |Move| > InputDeadzone (0.01)

accel = Grounded ? (isTurning ? GroundTurnAcceleration : GroundAcceleration)
                 : (isTurning ? AirTurnAcceleration   : AirAcceleration)

maxSpeed = MaxSpeed
if (IsAtJumpApex) maxSpeed *= ApexSpeedBonus          // §5.3, only while airborne from a jump
if (WallJumpLockout > 0) accel *= 0                   // §8; velocity is preserved, not damped

if (hasInput)  velocityXY = approach(velocityXY, direction * maxSpeed, accel * dt)
else           velocityXY = approach(velocityXY, 0, (Grounded ? GroundDeceleration : AirDeceleration) * dt)
```

`approach` (§11.4) works on each planar axis separately. In 2D only `x` is driven.

During `WallJumpLockout` the horizontal velocity is frozen: no acceleration and no deceleration.
A dash overrides this section.

### 5.2 Gravity precedence

Airborne only. The first match wins:

```
1. state == Dash                          -> gravityScale = 0
2. ascending (v.y > 0) && !JumpHeld       -> gravityScale = JumpCutGravityMultiplier
3. |v.y| <= ApexVelocityThreshold
      && apexWindowAllowed                -> gravityScale = ApexGravityMultiplier
4. descending (v.y < 0)                   -> gravityScale = FallGravityMultiplier
5. otherwise                              -> gravityScale = 1
```

`apexWindowAllowed` becomes true on a jump or wall jump and false on landing or when a dash ends, so
walking off a ledge has no hang. The gravity is `BaseGravityMagnitude * gravityScale`, downward.
All conditions use the velocity at the start of the tick.

### 5.3 Apex hang effect

The hang adds time at the top of the jump more than height:

| Quantity | Value | Source |
|---|---|---|
| `JumpHeight` (continuous ballistic) | `3.600 m` | §3.2 formula |
| Measured full-hold apex, no hang window | `3.435 m` at tick 21 | §12.2 derivation |
| Measured full-hold apex, hang enabled | `3.458 m` at tick 23 | §12.2 |
| Apex height gained by the hang window | `+0.023 m` | difference |
| Dwell above `y = 3.4259 m` | `0.1167 s` (7 ticks) with hang vs `0.0500 s` (3 ticks) without | §12.2 |

Two effects are combined here. Updating velocity before position puts the discrete apex about 0.16 m
below `JumpHeight`; that is the same in all ports, so do not raise `JumpHeight` to compensate. The
hang then adds a little height and more than doubles the time near the top.

`ApexSpeedBonus` raises the horizontal speed cap while the window is open.

---

## 6. Coyote time & jump buffering

### 6.1 Coyote

- Leaving `Grounded` **without jumping** sets `CoyoteTimer = CoyoteTime` (§4 step 5 already holds it there while grounded).
- While `Airborne` and `CoyoteTimer > 0`, a jump press is honoured: apply §7.1, set `LastJumpUsedCoyote = true`, fire `OnForgivenessTriggered(Coyote)` + `OnJumped`, and zero `CoyoteTimer`.
- A wall jump also sets `CoyoteTimer` to 0.
- Touching the ground refills it.

### 6.2 Buffer

- Every jump press sets `JumpBufferTimer = JumpBufferTime`; a jump sets it back to 0.
- If the body becomes grounded while `JumpBufferTimer > 0`, it lands and jumps (§7.1) on that tick.
- If the press came on an earlier tick, set `LastJumpUsedBuffer = true` and fire `OnForgivenessTriggered(Buffer)`. A press on the jump tick itself is not a buffered one.
- Buffer survives a dash; a landing during `Dash` defers the buffered jump until the dash ends.

### 6.3 Timing table (`TimeStep = 1/60 = 0.016667 s`)

| Quantity | Ticks | Seconds |
|---|---|---|
| `CoyoteTime = 0.12` | 7.2, so a press up to and including **tick 7** after leaving ground still jumps | 0.116667 |
| coyote expired | tick 8 | 0.133333 |
| `JumpBufferTime = 0.14` | 8.4, so a press **8 ticks or fewer** before landing fires | 0.133333 |
| buffer expired | tick 9 early | 0.150000 |

`CoyoteTimeInTicks` and `JumpBufferTimeInTicks` round down: 7 and 8.

---

## 7. Jump

### 7.1 Jump application (shared by ground, coyote, buffer)

```
v.y = InitialJumpVelocity
CoyoteTimer = 0
JumpBufferTimer = 0
apexWindowAllowed = true
state = Airborne
```

Horizontal velocity is untouched.

### 7.2 Air jumps

A jump press while `Airborne` that is not a coyote or wall jump, with `AirJumpsRemaining > 0` and
`WallJumpLockout <= 0`, uses one and applies §7.1. A buffered press never does, so holding a press for
the landing does not waste one. Fires `OnAirJumped`. `AirJumpsRemaining` is refilled to `MaxAirJumps`
while grounded.

---

## 8. Wall slide & wall jump

Enter `WallSlide` when **all** hold:

- `EnableWallMechanics`
- `Airborne` (never from `Grounded` or `Dash`)
- the wall direction is not zero
- `v.y < 0` (no sliding *up* a wall)
- `WallJumpLockout <= 0`

```
on entering:   v.y = max(v.y, -WallSlideMaxSpeed)                              // -20 becomes -3.2 at once
each tick:     v.y = approach(v.y, -WallSlideMaxSpeed, WallSlideAcceleration * dt)
```

The first line catches a fast fall. The second speeds a slower body up to the cap, 0.4166667 m/s per
tick by default. Gravity does not apply. Horizontal drive does.

`WallStickTimer` is refilled while a wall is touched. When the wall is lost the state is kept, with
`WallNormalX` unchanged, until the timer runs out or the body moves up. Pushing away from the wall
sets the timer to 0, so the body leaves as soon as the wall is lost.

**Wall jump**: a jump press or buffered jump while in `WallSlide`, including the stick grace, or airborne
with `WallStickTimer > 0` and a wall touched. Refused while `WallJumpLockout > 0`.

```
v.xz = (part of v.xz along the wall) - wallDirection * WallJumpVelocity.x
v.y  = WallJumpVelocity.y
WallJumpLockout = WallJumpControlLockTime
state = Airborne
LastJumpUsedBuffer = the press came on an earlier tick
fire OnWallJumped(wallNormalX); if buffered, also OnForgivenessTriggered(Buffer);
during the stick grace, also OnForgivenessTriggered(WallStick)
```

`WallJumpVelocity.y` is lower than `InitialJumpVelocity` so that wall jumps gain less height than jumps.

---

## 9. Corner correction

When a horizontal move is blocked while airborne and rising, the body may have clipped the corner of a
ledge. If there is room above it and the move would succeed from higher up, lift the body just enough
(at most `CornerCorrectionDistance`) and finish the move. Nothing happens if the lift would not clear
the obstacle.

Fires `OnForgivenessTriggered(CornerCorrection)` once per airborne episode. There is no downward
version, because it would break one-way platforms.

---

## 10. Dash

Enter `Dash` when: `EnableDash`, `DashPressed`, `DashCooldown <= 0`, `WallJumpLockout <= 0`,
and (grounded **or** `AirDashesRemaining > 0`).

```
direction = AllowDiagonalDash ? normalise(Move) : (sign of Move.x, 0)
            // zero input: (1, 0) in 2D; in 3D the direction of travel, or (1, 0) at rest
if (grounded)  v = direction * DashSpeed
else           v = direction * DashSpeed ; AirDashesRemaining -= 1
DashTimer = DashDuration
state = Dash
fire OnDashStarted(direction)
```

During the dash the velocity is locked to `direction * DashSpeed`. Input, gravity and landing are
ignored. In 2D the direction may have a vertical part; in 3D it is horizontal. With diagonal dashes
off, the direction is the sign of `Move.x` in 2D and the larger axis in 3D.

The dash ends on the first tick whose decremented `DashTimer` is 0. 0.16 s is 9.6 ticks, so it lasts 10
whole ticks: ticks 1-10 move at `DashSpeed` and tick 11 is the first one after. It also ends on the
tick after a planar move is blocked, keeping no momentum.

On dash end:

```
v = direction * DashSpeed * DashEndMomentumMultiplier      // 24 * 0.55 = 13.2; 0 if blocked
DashCooldownTimer = DashCooldown
state = Grounded if grounded else Airborne
apexWindowAllowed = false
fire OnForgivenessTriggered(DashMomentum) if airborne and not blocked
```

The post-dash speed (13.2) is above `MaxSpeed` (11.0) on purpose. It is not clamped; drive brings it
down at `GroundDeceleration` or `AirDeceleration` with no input.

Ground dashes are limited only by the cooldown. `AirDashesRemaining` is refilled to `MaxAirDashes` on
landing.

---

## 11. Fixed step and allocations

### 11.1 Fixed step

The simulation runs in whole `TimeStep` ticks. Frame time goes into an accumulator.

- A frame runs `floor(accumulator / TimeStep)` ticks and carries the rest over.
- A frame runs at most `MaxSubSteps` ticks. The excess is dropped and reported as `DroppedTicks`.
- A press counts on one tick only, the first one that runs.

### 11.2 Allocation rules

A tick must not allocate: states are created once, the snapshot is a value type or a reused object, and
events go into a fixed ring. Debug drawing may allocate, outside the tick.

### 11.3 Event queue

A ring of 16 events. When full it drops the oldest and increments `DroppedEventCount`.

### 11.4 Approach

```
approach(current, target, maxDelta):
    delta = target - current
    if (abs(delta) <= maxDelta) return target
    return current + sign(delta) * maxDelta
```

---

## 12. Golden test vectors

The numbers every port is tested against. `TimeStep = 1/60`, default config, flat ground, starting from rest at `y = 0`, `JumpHeld` for the whole rise unless stated.
Tolerance: **±0.02 m/s on velocity, ±0.02 m on height** (float32 over ~35 accumulated adds).

### 12.1 Derived constants (assert exactly, ±1e-4)

```
BaseGravityMagnitude = 55.555556
InitialJumpVelocity  = 20.000000
TimeToFallFromApex   =  0.280260
DashEndVelocity      = 13.200000      // 24 * 0.55
```

### 12.2 Full-hold jump, base config

Gravity per step: rise 55.5556 (`Δv 0.9259259`), hang 25.0 (`Δv 0.4166667`),
fall 91.6667 (`Δv 1.5277778`), cut 155.5556 (`Δv 2.5925926`).

| Tick | `v.y` | `y` | phase |
|---:|---:|---:|---|
| 1 | 19.074074 | 0.317901 | rise |
| 2 | 18.148148 | 0.620370 | rise |
| 4 | 16.296296 | 1.179012 | rise |
| 5 | 15.370370 | 1.435185 | rise |
| 10 | 10.740741 | 2.484568 | rise |
| 15 | 6.111111 | 3.148148 | rise |
| 19 | 2.407407 | 3.401235 | rise (`v > 2.2`, so still branch 5) |
| 20 | 1.481481 | 3.425926 | **last rise step**, hangs from here |
| 21 | 1.064815 | 3.443673 | hang |
| 23 | 0.231481 | **3.458333** | **apex** |
| 24 | -0.185185 | 3.455247 | hang |
| 29 | -2.268519 | 3.335461 | hang (branch 4 outranked) |
| 30 | -3.796296 | 3.272189 | **fall begins** |
| 32 | -6.851852 | 3.069257 | fall |

Acceptance: apex `3.4583 ± 0.05 m` at tick `23 ± 2`, with hang gravity from tick 21 to tick 29.

With `ApexGravityMultiplier = 1.0` the apex is `3.435 m` at tick 21. The hang must be worth more than 0
(`+0.023 m` and `+2 ticks`).

### 12.3 Short hop: `JumpHeld` released at the start of tick 5, base config

Cut gravity (155.5556) engages from tick 5 onward while ascending:

| Tick | `v.y` | `y` | phase |
|---:|---:|---:|---|
| 4 | 16.296296 | 1.179012 | rise (still held) |
| 5 | 13.703704 | 1.407407 | **cut begins** |
| 8 | 5.925926 | 1.833333 | cut |
| 10 | 0.740741 | **1.901235** | **apex** |
| 11 | -1.851852 | 1.870370 | cut crosses zero; hang now eligible |
| 12 | -2.268519 | 1.832562 | hang (1 tick) |
| 13 | -3.796296 | 1.769290 | fall |

Acceptance for every port:

```
1.65 <= apex(short hop) <= 2.05          // vs 3.458 full hold -> ~45% height removed
apex(short hop) < apex(full hold) - 1.2
apex(short hop) > 0.45 * JumpHeight      // a tap is still a hop, never a stub
peak tick(short hop) <= peak tick(full hold) - 10
```

Cut gravity crosses the ±2.2 band in one step (Δv = 2.59), so a released jump gets almost no hang.

### 12.3b Release-timing sweep (the variable-height contract)

| `JumpHeld` false from tick | Apex |
|---:|---:|
| 2 | 1.333 m |
| 5 | 1.901 m |
| 10 | 2.651 m |
| 15 | 3.151 m |
| never | 3.458 m |

Tests assert that the apex rises with the hold, plus the rows for 5 and never.

### 12.4 Event/timer vectors

| Case | Expected |
|---|---|
| Walk off a ledge, jump on tick 7 after leaving ground | jump fires, `LastJumpUsedCoyote = true`, `OnForgivenessTriggered(Coyote)` |
| Same, press on tick 8 | no jump; state stays `Airborne` |
| Press jump 8 ticks before landing | jump fires on the landing tick, `LastJumpUsedBuffer = true` |
| Press jump 9 ticks before landing | no buffered jump |
| Dash from rest on the ground | tick 1 latches `DashTimer = 0.16`; ticks 1-10 move at `DashSpeed` (`x` advances `24/60 = 0.4` m per dash tick, so **4.0 m**); tick 11 is the first non-dash tick (0.16 s cannot end mid-tick) |
| Post-dash velocity on tick 11 | hand-off `13.2` m/s. §4 step 8 runs the new state's drive in the same tick, so the *published* tick-11 value is `13.2` less one §3.1 step: `GroundAcceleration * dt` with input held toward the dash, `GroundDeceleration * dt` coasting. Above `MaxSpeed` either way (§10). |
| Dash with `Move = 0` | direction `(1, 0)` |
| Second air dash without landing | refused, `AirDashesRemaining` stays 0 |
| Enter wall slide descending at `-20` m/s | `v.y = -3.2` **on the entry tick** (clamp), and still `-3.2` on every following tick |
| Re-touch wall while descending at `-2.0` m/s | reaches `-3.2` on tick 3 (`2 × 0.4166667 < 1.2 ≤ 3 × 0.4166667`) |
| Wall jump from a wall at `WallNormalX = -1` (wall on the player's **left**, §1) | `v.x = +12.5`, `v.y = 15.5`, `WallJumpLockout = 0.14` |
| Stick-grace cancel while sliding on a wall at `WallNormalX = +1` (wall on the **right**) | `Move.x = -1` (away) zeroes `WallStickTimer` on that tick; `Move.x = +1` (into the wall) does not |
| Horizontal input held during `WallJumpLockout` | velocity frozen; drive resumes on the tick the lockout reaches 0 |
| Wall jump press during `WallJumpLockout` | refused until the lockout reaches 0 |
| Dash into a wall | ends on the tick after the blocked move, with no momentum |
| Jump press during the stick grace | wall jump away from the last wall, `OnForgivenessTriggered(WallStick)` |
| Jump press on a frame that runs no tick | the jump happens on the next tick |

### 12.5 The jump envelope

`JumpHeight` and `TimeToJumpApex` alone set the gravity (55.555556) and the launch speed (20.0). No
other parameter changes them.

---

## 13. Profile

There is one profile, the defaults in section 3. Every port has a function that restores it:
`ResetToDefaults` in Unity and Unreal, `reset_to_defaults` in Godot.

---

## 14. State colours

Used by the debug drawing. Unity's overlay uses a subset.

| State | Name | Hex |
|---|---|---|
| Grounded | Emerald | `#2FBF71` |
| Rising | Sky Blue | `#4FC3F7` |
| Apex Hang | Gold | `#F5C518` |
| Fall | Coral Red | `#FF6B5A` |
| WallSlide | Violet | `#9B5DE5` |
| Dash | Pink | `#FF4D8D` |

---

## 15. Port checklist

### 15.1 Tests run without a scene

§12.1 to §12.4 pass as automated tests with no level and no input device.

### 15.2 The tick does not allocate

Unity checks this with `GC.GetAllocatedBytesForCurrentThread`. Unreal watches process memory, which only
catches steady growth. Godot has no counter to check with.

### 15.3 The simulation uses no engine services

No physics, input, audio or rendering in the state machine.

### 15.4 A new scene works with the defaults

A body on a floor walks, jumps, slides and dashes with nothing configured beyond input actions.

### 15.5 The config can be edited while playing

A change reaches the simulation without a reload and keeps velocity, timers and state.
