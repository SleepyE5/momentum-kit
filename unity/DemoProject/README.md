# Momentum Kit demo project

A Unity project with one sample scene per motor, and the package's tests.

## Open it

1. Install Unity **6000.0.80f1** or another 6000.0 release.
2. In Unity Hub, choose **Add** and select this folder.
3. Open a scene in `Assets/Scenes` and press Play.

| Scene | Motor | Script |
|---|---|---|
| `Bare2D` | `PlatformerMotor2D` | `BareSample2D.cs` |
| `Bare3D` | `PlatformerMotor3D` | `BareSample3D.cs` |
| `BareFirstPerson` | `FirstPersonMotor3D` | `BareSampleFirstPerson.cs` |
| `BareThirdPerson` | `ThirdPersonMotor3D` | `BareSampleThirdPerson.cs` |
| `BareTopDown2D` | `TopDownMotor2D` | `BareSampleTopDown2D.cs` |
| `BareTopDown3D` | `TopDownMotor3D` | `BareSampleTopDown3D.cs` |

Each scene holds one GameObject with one script in `Assets/Samples`, which builds the level from
boxes and adds the player. The `AddPlayer` method (or `Start` in the third-person sample) is the
part to copy into your own project.

## Controls

| Keys | Gamepad | Action |
|---|---|---|
| WASD or arrows | left stick | move |
| Space | A / Cross | jump: platformers, first person, third person |
| Left Shift | X / Square | dash in the platformers, run or sprint in the others |
| Left Control | B / Circle | crouch in first person |
| Mouse | right stick, with the Input System | look in first person, orbit in third person |
| Escape | | free the mouse in first person |

The 2D platformer only moves left and right. Holding up or down aims a dash, and down with jump drops
through the thin platform.

## Tests

**Window > General > Test Runner > PlayMode > Run All**, or:

```
Unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults results.xml
```

## WebGL build

Needs the WebGL module. From this folder:

```
Unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod MomentumKit.Demo.EditorWebGLBuilder.Build -buildOutput momentum-kit-webgl-build
```

This builds `Bare2D` with the page in `Assets/WebGLTemplates/MomentumKit`. Unity names the files after
the output folder. Copy the result over the repository's `demo` folder to update the published demo.

Unity writes the full path of a package outside the project into the build. Before building for
publication, copy the package into `Packages` in a copy of this project and remove its line from the
manifest.
