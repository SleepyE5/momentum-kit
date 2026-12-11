using System.Collections;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>The two platformer motors running against real colliders.</summary>
    [TestFixture]
    public sealed class PlatformerMotorTests
    {
        readonly List<GameObject> created = new List<GameObject>();

        [SetUp]
        public void SetUp()
        {
            Time.captureFramerate = 60;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;

            foreach (GameObject go in created)
            {
                Object.DestroyImmediate(go);
            }

            created.Clear();
        }

        #region 2D

        [UnityTest]
        public IEnumerator Motor2D_LandsAndJumpsToTheGoldenApex()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(40f, 1f));
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 1.5f));

            yield return Run(motor, 60, Vector2.zero);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId);

            yield return MeasureJump(motor, 3.458f);
        }

        [UnityTest]
        public IEnumerator Motor2D_SlidesAndWallJumpsAwayFromEitherWall()
        {
            foreach (int side in new[] { 1, -1 })
            {
                GameObject wall = Block2D(new Vector2(side * 1f, 0f), new Vector2(1f, 60f));
                PlatformerMotor2D motor = Body2D(new Vector2(side * 0.15f, 0f));

                yield return WallJump(motor, side);

                Object.DestroyImmediate(motor.gameObject);
                Object.DestroyImmediate(wall);
            }
        }

        [UnityTest]
        public IEnumerator Motor2D_HeadBumpEndsTheRise()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(40f, 1f));
            Block2D(new Vector2(0f, 2.5f), new Vector2(40f, 1f));
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 0.8f));

            yield return HeadBump(motor);
        }

        [UnityTest]
        public IEnumerator Motor2D_CornerNudgeLiftsOnlyAsFarAsTheLip()
        {
            Block2D(new Vector2(5f, 0f), new Vector2(8f, 2f));
            PlatformerMotor2D motor = Body2D(new Vector2(0.6f, 1.55f));
            motor.StateMachine.ResetTo(motor.transform.position, MotorStateId.Airborne);
            motor.StateMachine.Context.VerticalVelocity = 1f;
            motor.StateMachine.Context.PlanarVelocity = new Vector2(8f, 0f);

            for (int i = 0; i < 6; i++)
            {
                motor.Step(1f / 60f, new MotorFrameInput(Vector2.right, false, true, false));
            }

            Assert.Greater(motor.WorldPosition.x, 0.8f, "the body got past the lip");
            Assert.Less(motor.WorldPosition.y, 1.8f, "and was not popped the whole 0.28 m");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Motor2D_WalksUpAndDownASlope()
        {
            GameObject ramp = Block2D(Vector2.zero, new Vector2(60f, 1f));
            ramp.transform.rotation = Quaternion.Euler(0f, 0f, 25f);
            Physics2D.SyncTransforms();
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 2.5f));
            yield return Run(motor, 60, Vector2.zero);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId);

            Vector3 start = motor.WorldPosition;
            yield return RunGrounded(motor, 40, Vector2.right);
            Assert.AreEqual((motor.WorldPosition.x - start.x) * Mathf.Tan(25f * Mathf.Deg2Rad),
                motor.WorldPosition.y - start.y, 0.1f);
            Assert.Greater(motor.WorldPosition.x, start.x + 3f);

            start = motor.WorldPosition;
            yield return RunGrounded(motor, 40, Vector2.left);
            Assert.Less(motor.WorldPosition.x, start.x - 2f);
        }

        [UnityTest]
        public IEnumerator Motor2D_StepsFromFlatGroundOntoASlope()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(40f, 1f));
            GameObject ramp = Block2D(new Vector2(8f, 0f), new Vector2(12f, 1f));
            ramp.transform.rotation = Quaternion.Euler(0f, 0f, 20f);
            Physics2D.SyncTransforms();
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 1f));
            yield return Run(motor, 40, Vector2.zero);

            yield return RunGrounded(motor, 60, Vector2.right);
            Assert.Greater(motor.WorldPosition.x, 8f);
            Assert.Greater(motor.WorldPosition.y, 1.2f);
        }

        [UnityTest]
        public IEnumerator Motor2D_OneWayPlatformStopsOnlyFromAbove()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(40f, 1f));
            GameObject platform = Block2D(new Vector2(0f, 2f), new Vector2(6f, 0.2f));
            platform.GetComponent<BoxCollider2D>().usedByEffector = true;
            platform.AddComponent<PlatformEffector2D>().useOneWay = true;
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 0.8f));
            yield return Run(motor, 20, Vector2.zero);

            yield return Run(motor, 60, Vector2.zero, true, true);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId);
            Assert.AreEqual(2.8f, motor.WorldPosition.y, 0.05f, "standing on the platform");

            Assert.True(motor.DropThrough());
            yield return Run(motor, 60, Vector2.zero);
            Assert.AreEqual(0.7f, motor.WorldPosition.y, 0.05f, "back on the floor");
            Assert.False(motor.DropThrough(), "the floor is solid");
        }

        [UnityTest]
        public IEnumerator Motor2D_DashWithNoInputGoesTheWayItFaces()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(40f, 1f));
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 0.8f));
            motor.DriveFromUpdate = true;

            for (int i = 0; i < 30; i++)
            {
                motor.SetExternalInput(Vector2.left, false, false, false);
                yield return null;
            }

            Assert.AreEqual(-1, motor.Facing);

            motor.SetExternalInput(Vector2.zero, false, false, true);
            yield return null;
            yield return null;

            Assert.AreEqual(MotorStateId.Dash, motor.StateId);
            Assert.AreEqual(-1f, motor.StateMachine.Context.DashDirection.x, 1e-4f);
        }

        [UnityTest]
        public IEnumerator FlowMeter_FillsAtSpeedRaisesTheJumpAndDrains()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(400f, 1f));
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 0.8f));
            FlowMeter meter = motor.gameObject.AddComponent<FlowMeter>();
            meter.DriveFromUpdate = false;
            yield return null;

            float baseHeight = motor.Config.JumpHeight;
            float baseCooldown = motor.Config.DashCooldown;

            // Up to speed in well under a second, then two seconds to fill.
            yield return RunWithMeter(motor, meter, 180, Vector2.right);
            Assert.AreEqual(1f, meter.CurrentFlow, 1e-4f);
            Assert.AreEqual(baseHeight * 1.12f, motor.Config.JumpHeight, 1e-3f);
            Assert.AreEqual(baseCooldown * 0.65f, motor.Config.DashCooldown, 1e-3f);

            // Stops at once, waits 0.4 s, then drains in about 1.7 s.
            yield return RunWithMeter(motor, meter, 180, Vector2.zero);
            Assert.AreEqual(0f, meter.CurrentFlow, 1e-4f);
            Assert.AreEqual(baseHeight, motor.Config.JumpHeight, 1e-3f);
            Assert.AreEqual(baseCooldown, motor.Config.DashCooldown, 1e-3f);
        }

        static IEnumerator RunWithMeter(IPlatformerMotor motor, FlowMeter meter, int frames, Vector2 move)
        {
            for (int i = 0; i < frames; i++)
            {
                motor.Step(1f / 60f, new MotorFrameInput(move, false, false, false));
                meter.Tick(1f / 60f);
                yield return null;
            }
        }

        #endregion

        #region 3D

        [UnityTest]
        public IEnumerator Motor3D_WallJumpsAwayFromAWallOnAnySide()
        {
            foreach (float yaw in new[] { 0f, 45f, 90f, 160f, 270f })
            {
                Vector3 toWall = Quaternion.Euler(0f, yaw, 0f) * Vector3.forward;
                GameObject wall = Block3D(toWall * 1f, new Vector3(30f, 60f, 1f));
                wall.transform.rotation = Quaternion.Euler(0f, yaw, 0f);
                Physics.SyncTransforms();
                PlatformerMotor3D motor = Body3D(toWall * 0.1f);

                Vector2 into = new Vector2(toWall.x, toWall.z);
                yield return Run(motor, 30, into);
                Assert.AreEqual(MotorStateId.WallSlide, motor.StateId, "yaw " + yaw);
                Assert.Greater(Vector2.Dot(into, motor.WallDirection), 0.99f, "yaw " + yaw);

                yield return Run(motor, 1, Vector2.zero, true, true);
                Assert.AreEqual(-motor.Config.WallJumpVelocity.x, Vector2.Dot(into, motor.PlanarVelocity), 0.1f);

                Object.DestroyImmediate(motor.gameObject);
                Object.DestroyImmediate(wall);
            }
        }

        [UnityTest]
        public IEnumerator Motor3D_FallsLandsAndJumpsToTheGoldenApex()
        {
            Block3D(new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f));
            PlatformerMotor3D motor = Body3D(new Vector3(0f, 2f, 0f));

            yield return Run(motor, 3, Vector2.zero);
            Assert.AreEqual(MotorStateId.Airborne, motor.StateId, "nothing within reach below the body");

            yield return Run(motor, 60, Vector2.zero);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId);
            Assert.AreEqual(0, motor.WallNormalX, "the floor is not a wall");

            yield return MeasureJump(motor, 3.458f);
        }

        [UnityTest]
        public IEnumerator Motor3D_SlidesAndWallJumpsAwayFromEitherWall()
        {
            foreach (int side in new[] { 1, -1 })
            {
                GameObject wall = Block3D(new Vector3(side * 1f, 0f, 0f), new Vector3(1f, 60f, 10f));
                PlatformerMotor3D motor = Body3D(new Vector3(side * 0.1f, 0f, 0f));

                yield return WallJump(motor, side);

                Object.DestroyImmediate(motor.gameObject);
                Object.DestroyImmediate(wall);
            }
        }

        [UnityTest]
        public IEnumerator Motor3D_HeadBumpEndsTheRise()
        {
            Block3D(new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f));
            Block3D(new Vector3(0f, 3f, 0f), new Vector3(40f, 1f, 40f));
            PlatformerMotor3D motor = Body3D(new Vector3(0f, 0.1f, 0f));

            yield return HeadBump(motor);
        }

        [UnityTest]
        public IEnumerator Motor3D_StaysGroundedWalkingDownARamp()
        {
            GameObject ramp = Block3D(Vector3.zero, new Vector3(40f, 1f, 10f));
            ramp.transform.rotation = Quaternion.Euler(0f, 0f, -14f);
            Physics.SyncTransforms();
            PlatformerMotor3D motor = Body3D(new Vector3(-8f, 3.5f, 0f));

            yield return Run(motor, 60, Vector2.zero);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId);

            float startX = motor.WorldPosition.x;
            for (int i = 0; i < 40; i++)
            {
                yield return Run(motor, 1, Vector2.right);
                Assert.AreEqual(MotorStateId.Grounded, motor.StateId, "left the ramp on frame " + i);
            }

            Assert.Greater(motor.WorldPosition.x, startX + 4f);
        }

        #endregion

        #region Both

        [UnityTest]
        public IEnumerator ApplyConfigKeepsVelocityAndTimers()
        {
            PlatformerMotor2D motor = Body2D(Vector2.zero);
            yield return Run(motor, 10, Vector2.right);

            MotorContext context = motor.StateMachine.Context;
            context.DashCooldownTimer = 0.2f;
            Vector2 planar = context.PlanarVelocity;
            float vertical = context.VerticalVelocity;

            MotorConfig faster = MotorConfig.Create();
            faster.MaxSpeed = 20f;
            Assert.True(motor.ApplyConfig(faster));

            Assert.AreEqual(20f, motor.Config.MaxSpeed);
            Assert.AreEqual(planar, context.PlanarVelocity);
            Assert.AreEqual(vertical, context.VerticalVelocity);
            Assert.AreEqual(0.2f, context.DashCooldownTimer);
            Assert.AreEqual(MotorStateId.Airborne, motor.StateId);

            Object.Destroy(faster);
        }

        #endregion

        [UnityTest]
        public IEnumerator RespawnerReturnsToTheCheckpoint()
        {
            PlatformerMotor2D motor = Body2D(Vector2.zero);
            Respawner respawner = motor.gameObject.AddComponent<Respawner>();
            respawner.SetCheckpoint(new Vector3(3f, 5f, 0f));
            int respawned = 0;
            respawner.Respawned += () => respawned++;

            motor.WorldPosition = new Vector3(0f, -20f, 0f);
            yield return null;

            Assert.AreEqual(1, respawned);
            Assert.AreEqual(3f, motor.WorldPosition.x, 0.01f);
            Assert.AreEqual(5f, motor.WorldPosition.y, 0.01f);
        }

        [UnityTest]
        public IEnumerator PlatformerEventsForwardsMotorEvents()
        {
            Block2D(new Vector2(0f, -0.5f), new Vector2(40f, 1f));
            PlatformerMotor2D motor = Body2D(new Vector2(0f, 2f));
            PlatformerEvents events = motor.gameObject.AddComponent<PlatformerEvents>();
            float impact = 0f;
            int jumps = 0;
            int left = 0;
            events.landed.AddListener(speed => impact = speed);
            events.jumped.AddListener(() => jumps++);
            events.leftGround.AddListener(() => left++);
            yield return null;

            yield return Run(motor, 40, Vector2.zero);
            Assert.Greater(impact, 5f);

            left = 0;
            yield return Run(motor, 5, Vector2.zero, true, true);
            Assert.AreEqual(1, jumps);
            Assert.AreEqual(1, left);
        }

        static IEnumerator RunGrounded(IPlatformerMotor motor, int frames, Vector2 move)
        {
            for (int i = 0; i < frames; i++)
            {
                yield return Run(motor, 1, move);
                Assert.AreEqual(MotorStateId.Grounded, motor.StateId, "left the ground on frame " + i);
            }
        }

        static IEnumerator Run(IPlatformerMotor motor, int frames, Vector2 move, bool jump = false, bool held = false)
        {
            for (int i = 0; i < frames; i++)
            {
                motor.Step(1f / 60f, new MotorFrameInput(move, jump && i == 0, held, false));
                yield return null;
            }
        }

        static IEnumerator MeasureJump(IPlatformerMotor motor, float expected)
        {
            float start = motor.WorldPosition.y;
            float peak = start;

            for (int i = 0; i < 40; i++)
            {
                yield return Run(motor, 1, Vector2.zero, i == 0, true);
                peak = Mathf.Max(peak, motor.WorldPosition.y);
            }

            Assert.AreEqual(expected, peak - start, 0.02f);

            yield return Run(motor, 60, Vector2.zero);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId, "and comes back down");
        }

        static IEnumerator WallJump(IPlatformerMotor motor, int side)
        {
            yield return Run(motor, 30, new Vector2(side, 0f));
            Assert.AreEqual(MotorStateId.WallSlide, motor.StateId);
            Assert.AreEqual(side, motor.WallNormalX);
            Assert.AreEqual(-motor.Config.WallSlideMaxSpeed, motor.VerticalVelocity, 0.01f);

            yield return Run(motor, 1, Vector2.zero, true, true);
            Assert.AreEqual(-side * motor.Config.WallJumpVelocity.x, motor.PlanarVelocity.x, 0.01f);
            Assert.False(motor.Snapshot.LastJumpUsedBuffer, "a direct press is not a buffered one");
        }

        static IEnumerator HeadBump(IPlatformerMotor motor)
        {
            yield return Run(motor, 20, Vector2.zero);
            Assert.AreEqual(MotorStateId.Grounded, motor.StateId);

            // The ceiling is close enough to be reached in a few ticks; the full rise takes 22.
            yield return Run(motor, 8, Vector2.zero, true, true);
            Assert.LessOrEqual(motor.VerticalVelocity, 0f);
        }

        GameObject Block2D(Vector2 centre, Vector2 size)
        {
            GameObject go = Create("Block", centre);
            go.AddComponent<BoxCollider2D>().size = size;
            Physics2D.SyncTransforms();
            return go;
        }

        GameObject Block3D(Vector3 centre, Vector3 size)
        {
            GameObject go = Create("Block", centre);
            go.AddComponent<BoxCollider>().size = size;
            Physics.SyncTransforms();
            return go;
        }

        PlatformerMotor2D Body2D(Vector2 at)
        {
            GameObject go = Create("Body", at);
            go.SetActive(false);
            go.AddComponent<Rigidbody2D>();
            go.AddComponent<BoxCollider2D>().size = new Vector2(0.6f, 1.4f);
            PlatformerMotor2D motor = go.AddComponent<PlatformerMotor2D>();
            motor.DriveFromUpdate = false;
            go.SetActive(true);
            return motor;
        }

        PlatformerMotor3D Body3D(Vector3 at)
        {
            GameObject go = Create("Body", at);
            go.SetActive(false);
            CharacterController controller = go.AddComponent<CharacterController>();
            controller.radius = 0.3f;
            controller.height = 1.6f;
            controller.center = new Vector3(0f, 0.8f, 0f);
            PlatformerMotor3D motor = go.AddComponent<PlatformerMotor3D>();
            motor.DriveFromUpdate = false;
            go.SetActive(true);
            return motor;
        }

        GameObject Create(string name, Vector3 at)
        {
            GameObject go = new GameObject(name);
            go.transform.position = at;
            created.Add(go);
            return go;
        }
    }
}
