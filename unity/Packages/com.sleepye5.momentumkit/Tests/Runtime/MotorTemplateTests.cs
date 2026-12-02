using System.Collections;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>
    /// The first-person, third-person and top-down motors in PlayMode. captureFramerate pins
    /// deltaTime to 1/60, because a batch-mode editor runs frames far faster than real time.
    /// </summary>
    [TestFixture]
    public sealed class MotorTemplateTests
    {
        const int FramesPerSecond = 60;

        GameObject floor;
        GameObject wall;
        GameObject body;
        GameObject cameraGo;

        [SetUp]
        public void SetUp()
        {
            Time.captureFramerate = FramesPerSecond;
        }

        [TearDown]
        public void TearDown()
        {
            Time.captureFramerate = 0;

            GameObject[] created = { floor, wall, body, cameraGo };
            for (int i = 0; i < created.Length; i++)
            {
                if (created[i] != null)
                {
                    Object.DestroyImmediate(created[i]);
                }
            }

            floor = null;
            wall = null;
            body = null;
            cameraGo = null;
        }

        #region rig

        static GameObject Block(string name, Vector3 centre, Vector3 size)
        {
            GameObject go = new GameObject(name);
            go.transform.position = centre;
            go.transform.localScale = size;
            go.AddComponent<BoxCollider>().size = Vector3.one;

            // Queries read the last synced transform, and the test creates its world mid-frame.
            Physics.SyncTransforms();
            return go;
        }

        static GameObject Block2D(string name, Vector2 centre, Vector2 size)
        {
            GameObject go = new GameObject(name);
            go.transform.position = new Vector3(centre.x, centre.y, 0f);
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.AddComponent<BoxCollider2D>().size = Vector2.one;
            Physics2D.SyncTransforms();
            return go;
        }

        static GameObject Floor()
        {
            return Block("Floor", new Vector3(0f, -0.5f, 0f), new Vector3(40f, 1f, 40f));
        }

        static Camera BuildCamera(Vector3 position, Vector3 eulerAngles)
        {
            GameObject go = new GameObject("Test Camera");
            go.tag = "MainCamera";
            go.transform.SetPositionAndRotation(position, Quaternion.Euler(eulerAngles));
            go.AddComponent<Camera>();
            return go.GetComponent<Camera>();
        }

        static CharacterController AddController(GameObject go, float radius, float height)
        {
            CharacterController controller = go.AddComponent<CharacterController>();
            controller.radius = radius;
            controller.height = height;
            controller.center = new Vector3(0f, height * 0.5f, 0f);
            controller.stepOffset = 0f;
            controller.slopeLimit = 60f;

            // The default 0.08 would lift the capsule when its shape is rebuilt.
            controller.skinWidth = 0.01f;
            return controller;
        }

        /// <summary>Feeds input for a number of seconds.</summary>
        static IEnumerator DriveFor(float seconds, System.Action perFrame)
        {
            int frames = Mathf.CeilToInt(seconds * FramesPerSecond);
            for (int i = 0; i < frames; i++)
            {
                perFrame();
                yield return null;
            }
        }

        #endregion

        #region third person

        [UnityTest]
        public IEnumerator ThirdPerson_MovesWithTheInputAndFacesIt()
        {
            floor = Floor();
            cameraGo = BuildCamera(new Vector3(0f, 3f, -6f), new Vector3(20f, 0f, 0f)).gameObject;

            body = new GameObject("Body");
            body.transform.position = Vector3.zero;
            AddController(body, 0.3f, 1.6f);

            ThirdPersonMotor3D motor = body.AddComponent<ThirdPersonMotor3D>();
            motor.runSpeed = 6f;
            motor.turnDegreesPerSecond = 720f;
            motor.driveCamera = false;

            yield return DriveFor(1.5f, () => motor.SetExternalInput(Vector2.up, Vector2.zero, false, true));

            Assert.Greater(body.transform.position.z, 2.5f, "six m/s held for a second and a half");
            Assert.AreEqual(0f, body.transform.position.x, 0.2f, "no strafe was asked for");
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, motor.YawDegrees), 8f, "north input, north body");
            Assert.Greater(motor.SpeedFraction, 0.8f);
        }

        [UnityTest]
        public IEnumerator ThirdPerson_WorldBasisIgnoresTheCamera()
        {
            floor = Floor();

            // On the camera basis this input would run east.
            cameraGo = BuildCamera(new Vector3(0f, 3f, 0f), new Vector3(20f, 90f, 0f)).gameObject;

            body = new GameObject("Body");
            body.transform.position = Vector3.zero;
            AddController(body, 0.3f, 1.6f);

            ThirdPersonMotor3D motor = body.AddComponent<ThirdPersonMotor3D>();
            motor.basis = ThirdPersonMotor3D.MovementBasis.WorldRelative;
            motor.facingMode = ThirdPersonMotor3D.FacingMode.Fixed;
            motor.runSpeed = 6f;
            motor.driveCamera = false;

            yield return DriveFor(1.0f, () => motor.SetExternalInput(Vector2.up, Vector2.zero, false, true));

            Assert.Greater(body.transform.position.z, 3f, "stick up means world north here");
            Assert.AreEqual(0f, body.transform.position.x, 0.2f);
            Assert.AreEqual(0f, Mathf.DeltaAngle(0f, body.transform.eulerAngles.y), 1f, "Fixed facing holds still");
        }

        [UnityTest]
        public IEnumerator ThirdPerson_StopsAtAWallAndStaysOut()
        {
            floor = Floor();
            wall = Block("Wall", new Vector3(0f, 2f, 3f), new Vector3(12f, 4f, 0.5f));
            cameraGo = BuildCamera(new Vector3(0f, 3f, -6f), new Vector3(20f, 0f, 0f)).gameObject;

            body = new GameObject("Body");
            body.transform.position = Vector3.zero;
            AddController(body, 0.3f, 1.6f);

            ThirdPersonMotor3D motor = body.AddComponent<ThirdPersonMotor3D>();
            motor.runSpeed = 6f;
            motor.driveCamera = false;

            yield return DriveFor(1.5f, () => motor.SetExternalInput(Vector2.up, Vector2.zero, false, true));

            Assert.Less(body.transform.position.z, 2.6f, "the near face of the wall is at 2.75");
            Assert.Greater(body.transform.position.z, 1.5f, "and it still walked up to it");
        }

        #endregion

        #region first person

        [UnityTest]
        public IEnumerator FirstPerson_CrouchLowersTheCapsuleWithoutLiftingTheFeet()
        {
            floor = Floor();
            cameraGo = BuildCamera(new Vector3(0f, 1.6f, 0f), Vector3.zero).gameObject;

            body = new GameObject("Body");
            body.transform.position = Vector3.zero;
            CharacterController controller = AddController(body, 0.3f, 1.8f);

            FirstPersonMotor3D motor = body.AddComponent<FirstPersonMotor3D>();
            motor.standHeight = 1.8f;
            motor.crouchHeight = 1.0f;
            motor.heightChangeSpeed = 100f;

            // Let the controller settle onto its skin width first.
            yield return DriveFor(0.2f,
                () => motor.SetExternalInput(Vector2.zero, Vector2.zero, false, false, false));

            float feetBeforeCrouch = body.transform.position.y;
            Assert.That(feetBeforeCrouch, Is.EqualTo(0f).Within(0.15f), "standing on the floor, not through it");

            yield return DriveFor(0.4f,
                () => motor.SetExternalInput(Vector2.zero, Vector2.zero, false, false, true));

            Assert.AreEqual(1.0f, controller.height, 0.05f, "crouched well inside half a second");
            Assert.AreEqual(feetBeforeCrouch, body.transform.position.y, 0.02f,
                "the feet stay put while the capsule shrinks");

            yield return DriveFor(0.4f,
                () => motor.SetExternalInput(Vector2.zero, Vector2.zero, false, false, false));

            Assert.AreEqual(1.8f, controller.height, 0.05f, "letting go stands back up");
            Assert.AreEqual(feetBeforeCrouch, body.transform.position.y, 0.02f,
                "and standing up does not push the feet into the floor");
        }

        [UnityTest]
        public IEnumerator FirstPerson_LookIsImmediateAndFullSpeedSurvivesLookingAtTheFloor()
        {
            floor = Floor();
            cameraGo = BuildCamera(new Vector3(0f, 1.6f, 0f), Vector3.zero).gameObject;
            Camera view = cameraGo.GetComponent<Camera>();

            body = new GameObject("Body");
            body.transform.position = Vector3.zero;
            AddController(body, 0.3f, 1.8f);

            FirstPersonMotor3D motor = body.AddComponent<FirstPersonMotor3D>();
            motor.viewCamera = view;
            motor.yawDegreesPerPixel = 0.5f;
            motor.pitchDegreesPerPixel = 0.5f;

            // One frame of a 20-pixel mouse move.
            motor.SetExternalInput(Vector2.zero, new Vector2(20f, 0f), false, false, false);
            yield return null;
            Assert.AreEqual(10f, motor.YawDegrees, 0.6f);

            // A large move stops at the pitch limit.
            motor.SetExternalInput(Vector2.zero, new Vector2(0f, -400f), false, false, false);
            yield return null;
            Assert.AreEqual(85f, motor.PitchDegrees, 0.6f, "not past the limit");

            float before = body.transform.position.z;
            yield return DriveFor(1.0f,
                () => motor.SetExternalInput(Vector2.up, Vector2.zero, false, false, false));

            Assert.Greater(body.transform.position.z - before, 1.5f, "full stride while aimed at the floor");
        }

        #endregion

        [UnityTest]
        public IEnumerator FirstPerson_ReportsJumpsAndLandingsAndRespawns()
        {
            floor = Floor();
            cameraGo = BuildCamera(new Vector3(0f, 1.6f, 0f), Vector3.zero).gameObject;

            body = new GameObject("Body");
            body.transform.position = new Vector3(0f, 1f, 0f);
            AddController(body, 0.3f, 1.8f);

            FirstPersonMotor3D motor = body.AddComponent<FirstPersonMotor3D>();
            int jumps = 0;
            int landings = 0;
            motor.Jumped += () => jumps++;
            motor.Landed += speed => landings++;

            yield return DriveFor(1f, () => motor.SetExternalInput(Vector2.zero, Vector2.zero, false));
            Assert.AreEqual(1, landings);

            motor.SetExternalInput(Vector2.zero, Vector2.zero, true);
            yield return null;
            yield return DriveFor(1f, () => motor.SetExternalInput(Vector2.zero, Vector2.zero, false));
            Assert.AreEqual(1, jumps);
            Assert.AreEqual(2, landings);

            motor.Respawn(new Vector3(5f, 3f, 5f));
            Assert.AreEqual(5f, body.transform.position.x, 0.01f);
            Assert.AreEqual(0f, motor.Velocity.magnitude, 0.01f);
        }

        #region top-down 2D

        [UnityTest]
        public IEnumerator TopDown2D_MovesDespiteSharingTheWallLayer()
        {
            // The wall layer includes the body's own layer.
            wall = Block2D("Wall", new Vector2(3f, 0f), new Vector2(0.5f, 12f));

            body = new GameObject("Body");
            body.AddComponent<Rigidbody2D>();
            body.AddComponent<BoxCollider2D>().size = new Vector2(0.7f, 0.7f);

            TopDownMotor2D motor = body.AddComponent<TopDownMotor2D>();
            motor.wallLayer = ~0;
            motor.moveSpeed = 4.5f;

            yield return DriveFor(2.0f, () => motor.SetExternalInput(Vector2.right, false));

            Assert.Greater(body.transform.position.x, 1.5f, "moved toward the wall");
            Assert.Less(body.transform.position.x, 2.6f, "stopped short of the face at 2.75");
            Assert.AreEqual(0f, body.transform.position.y, 0.05f, "nothing to fall through in this paradigm");
            Assert.AreEqual(0f, motor.Velocity.x, 1e-3f, "the blocked axis is zeroed, not pushed");
        }

        [UnityTest]
        public IEnumerator TopDown2D_SlidesAlongAWallInsteadOfSticking()
        {
            wall = Block2D("Wall", new Vector2(3f, 0f), new Vector2(0.5f, 12f));

            body = new GameObject("Body");
            body.AddComponent<Rigidbody2D>();
            body.AddComponent<BoxCollider2D>().size = new Vector2(0.7f, 0.7f);

            TopDownMotor2D motor = body.AddComponent<TopDownMotor2D>();
            motor.wallLayer = ~0;
            motor.moveSpeed = 4.5f;
            motor.facingMode = TopDownMotor2D.FacingMode.None;

            yield return DriveFor(1.2f, () => motor.SetExternalInput(Vector2.right, false));
            float yAtWall = body.transform.position.y;

            // Into the wall and north: only the blocked axis stops.
            yield return DriveFor(1.0f, () => motor.SetExternalInput(new Vector2(0.4f, 1f), false));

            Assert.Greater(body.transform.position.y, yAtWall + 1.5f, "slid north while pressed into the wall");
            Assert.Less(body.transform.position.x, 2.6f, "never inside the wall");
        }

        [UnityTest]
        public IEnumerator TopDown2D_CastsTheFootprintTheBodyActuallyHas()
        {
            wall = Block2D("Wall", new Vector2(3f, 0f), new Vector2(0.5f, 12f));

            // The collider turns with the body, so the cast has to as well.
            body = new GameObject("Body");
            body.AddComponent<Rigidbody2D>();
            body.AddComponent<BoxCollider2D>().size = new Vector2(0.5f, 0.9f);

            TopDownMotor2D motor = body.AddComponent<TopDownMotor2D>();
            motor.wallLayer = ~0;
            motor.moveSpeed = 4.5f;
            motor.turnDegreesPerSecond = 1440f;

            yield return DriveFor(1.5f, () => motor.SetExternalInput(Vector2.right, false));

            // Facing east, the half-width toward the wall is 0.45 instead of 0.25.
            Assert.Greater(body.transform.position.x, 1.5f, "still walked up to it");
            Assert.Less(body.transform.position.x, 2.35f,
                "the turned collider is what stops it, not the upright one");
        }

        #endregion

        #region top-down 3D

        [UnityTest]
        public IEnumerator TopDown3D_FallsToTheFloorThenRunsOnInput()
        {
            floor = Floor();
            cameraGo = BuildCamera(new Vector3(0f, 12f, -8f), new Vector3(55f, 0f, 0f)).gameObject;

            body = new GameObject("Body");
            body.transform.position = new Vector3(0f, 3f, 0f);
            AddController(body, 0.35f, 1.5f);

            TopDownMotor3D motor = body.AddComponent<TopDownMotor3D>();
            motor.moveSpeed = 4.2f;
            motor.basis = TopDownMotor3D.MovementBasis.World;
            motor.facingMode = TopDownMotor3D.FacingMode.None;

            yield return DriveFor(0.6f, () => motor.SetExternalInput(Vector2.zero, false));
            Assert.True(motor.IsGrounded, "gravity is on, so it should have landed");
            Assert.Less(body.transform.position.y, 1f);

            yield return DriveFor(1.0f, () => motor.SetExternalInput(Vector2.right, true));
            Assert.Greater(body.transform.position.x, 3f, "sprint is faster than the base gait");
            Assert.AreEqual(0f, body.transform.position.z, 0.2f);
        }

        [UnityTest]
        public IEnumerator TopDown3D_EightWaySnapTurnsADiagonalIntoAnAxis()
        {
            floor = Floor();
            cameraGo = BuildCamera(new Vector3(0f, 12f, -8f), new Vector3(55f, 0f, 0f)).gameObject;

            body = new GameObject("Body");
            body.transform.position = new Vector3(0f, 1f, 0f);
            AddController(body, 0.35f, 1.5f);

            TopDownMotor3D motor = body.AddComponent<TopDownMotor3D>();
            motor.snapToEightDirections = true;
            motor.facingMode = TopDownMotor3D.FacingMode.None;
            motor.basis = TopDownMotor3D.MovementBasis.World;

            // Twenty degrees off north rounds to north.
            Vector2 nearNorth = new Vector2(Mathf.Sin(20f * Mathf.Deg2Rad), Mathf.Cos(20f * Mathf.Deg2Rad));
            yield return DriveFor(1.0f, () => motor.SetExternalInput(nearNorth, false));

            Assert.Greater(body.transform.position.z, 2.5f);
            Assert.AreEqual(0f, body.transform.position.x, 0.05f, "snapped to an axis, not pushed diagonally");
        }

        #endregion
    }
}
