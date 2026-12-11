# Flow meter

Flow is a number from 0 to 1 that rewards keeping your speed up. It fills while the body runs near
top speed and chains moves together, and drains when the body slows down. At full flow the body
jumps a little higher and dashes a little more often.

It sits on top of the platformer simulation and changes nothing in it, so the rules in
[movement-math-spec.md](movement-math-spec.md) hold with or without a meter.

| | Unity | Godot | Unreal |
|---|---|---|---|
| Rules | `FlowModel` | `MomentumFlowModel` | - |
| Component | `FlowMeter`, next to a platformer motor | `MomentumFlowMeter`, as a child of a platformer body | - |
| Speed gate | `FlowGate` | - | - |

## 1. Rules

Each tick, with `speedRatio = |planar velocity| / MaxSpeed`:

```
if WallSlide or Dash:        hold. Flow does not change and the decay delay starts again.
else if speedRatio >= BuildSpeedRatio:
                             flow = min(1, flow + BuildRate * dt)
else:                        after DecayDelay seconds below speed,
                             flow = max(0, flow - DecayRate * dt)
```

Moves add or remove flow at once, clamped to 0 to 1:

| Move | Change |
|---|---|
| Ground jump within `ChainWindow` of landing | `+ChainJumpBonus` |
| Air jump | `+AirJumpBonus` |
| Wall jump | `+WallJumpBonus` |
| Dash starts | `+DashBonus` |
| Dash ends against a wall | `-WallBonkPenalty` |
| Respawn | flow = 0 |

A dash ends against a wall when it keeps no speed although `DashEndMomentumMultiplier` is above 0.

## 2. Boosts

With boosts on, the meter writes two values into the motor's config:

```
JumpHeight   = base JumpHeight   * (1 + MaxJumpHeightBonus * flow)    // only while Grounded
DashCooldown = base DashCooldown * (1 - MaxDashCooldownCut * flow)
```

Gravity follows from `JumpHeight`, so the jump height only changes on the ground. A jump keeps the
gravity it took off with.

In Unity the meter writes to the motor's runtime copy of the config, so the asset never changes.
In Godot it gives the body its own copy of the config the first time it writes, so a resource shared
by several bodies never changes. While boosts are on, set the base values on the meter
(`BaseJumpHeight`, `base_jump_height`) rather than on the config, or the meter overwrites them.

Turn boosts off to use the meter only for a HUD or for gates.

## 3. Defaults

| Value | Default | Meaning |
|---|---|---|
| `BuildSpeedRatio` | 0.7 | builds at 70 % of `MaxSpeed` (7.7 m/s with the default config) |
| `BuildRate` | 0.5 /s | empty to full in 2 s at speed |
| `DecayDelay` | 0.4 s | grace below speed before draining |
| `DecayRate` | 0.6 /s | full to empty in about 1.7 s |
| `ChainWindow` | 0.15 s | about 9 ticks; a buffered jump on landing always counts |
| `ChainJumpBonus` | 0.1 | |
| `AirJumpBonus` | 0.05 | |
| `WallJumpBonus` | 0.15 | |
| `DashBonus` | 0.1 | |
| `WallBonkPenalty` | 0.35 | |
| `MaxJumpHeightBonus` | 0.12 | 3.6 m becomes 4.03 m at full flow |
| `MaxDashCooldownCut` | 0.35 | 0.25 s becomes 0.1625 s at full flow |

Godot uses the same names in `snake_case`.

## 4. Speed gates (Unity)

`FlowGate` switches off its blocking colliders when a `FlowMeter` within `openRadius` has at least
`requiredFlow`. It stays open by default. With `stayOpen` off it closes `closeDelay` seconds after
flow drops below the threshold, and only once the body is outside `openRadius`, so it never closes
on top of the player. `opened` and `closed` are UnityEvents for animation and sound.

## 5. Tests

| Engine | File | Covers |
|---|---|---|
| Unity | `FlowModelTests` | every rule and default above |
| Unity | `PlatformerMotorTests` | a meter on `PlatformerMotor2D` fills, boosts and drains |
| Godot | `test_momentum_kit.gd` (`flow:` and `flow meter:` checks) | the same, plus a shared config staying unchanged |
