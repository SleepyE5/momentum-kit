using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using SleepyE5.MomentumKit;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>Loads each sample scene and checks the body it builds.</summary>
    [TestFixture]
    public sealed class BareSceneTests
    {
        /// <summary>
        /// Objects that were there before the test, so TearDown removes only what the sample
        /// added.
        /// </summary>
        readonly HashSet<GameObject> preexisting = new HashSet<GameObject>();

        [SetUp]
        public void CaptureSceneContents()
        {
            preexisting.Clear();
            foreach (GameObject root in SceneManager.GetActiveScene().GetRootGameObjects())
            {
                preexisting.Add(root);
            }
        }

        [TearDown]
        public void RemoveSceneContents()
        {
            GameObject[] roots = SceneManager.GetActiveScene().GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                if (roots[i] != null && !preexisting.Contains(roots[i]))
                {
                    Object.DestroyImmediate(roots[i]);
                }
            }

            preexisting.Clear();
        }

        static IEnumerator Open(string file)
        {
            if (!File.Exists(Path.Combine(Application.dataPath, "Scenes", file)))
            {
                Assert.Ignore("Assets/Scenes/" + file + " ships with the demo project, not the package");
            }

            // Samples build in Start, one frame after the load.
            SceneManager.LoadScene("Assets/Scenes/" + file, LoadSceneMode.Single);
            yield return null;
            yield return null;
        }

        static int CountColliders()
        {
            return Object.FindObjectsByType<Collider>(FindObjectsSortMode.None).Length
                 + Object.FindObjectsByType<Collider2D>(FindObjectsSortMode.None).Length;
        }

        [UnityTest]
        public IEnumerator BareFirstPerson_BuildsAMotorAndAChildCamera()
        {
            yield return Open("BareFirstPerson.unity");

            FirstPersonMotor3D motor = Object.FindFirstObjectByType<FirstPersonMotor3D>();
            Assert.NotNull(motor, "the scene lost its sample script");

            CharacterController controller = motor.GetComponent<CharacterController>();
            Assert.NotNull(controller);
            Assert.AreEqual(1.8f, controller.height, 1e-3f, "the sample sized the controller, not Unity");
            Assert.AreEqual(0.9f, controller.center.y, 1e-3f, "the capsule stands on the transform");

            // The view must be a child of the body.
            Camera view = motor.GetComponentInChildren<Camera>();
            Assert.NotNull(view, "no camera under the body, so the view has nothing to tilt");
            Assert.AreSame(motor.transform, view.transform.parent);
            Assert.GreaterOrEqual(CountColliders(), 6, "the room, the walls and the crates are all there");
        }

        [UnityTest]
        public IEnumerator BareThirdPerson_HandsTheMotorItsCamera()
        {
            yield return Open("BareThirdPerson.unity");

            ThirdPersonMotor3D motor = Object.FindFirstObjectByType<ThirdPersonMotor3D>();
            Assert.NotNull(motor, "the scene lost its sample script");

            Assert.NotNull(motor.viewCamera);
            Assert.AreEqual(0.3f, motor.GetComponent<CharacterController>().radius, 1e-3f);
            Assert.GreaterOrEqual(CountColliders(), 4, "ground, ledge, wall and ramp");
        }

        [UnityTest]
        public IEnumerator Bare2D_RespawnsAfterFallingOffTheLevel()
        {
            yield return Open("Bare2D.unity");

            PlatformerMotor2D motor = Object.FindFirstObjectByType<PlatformerMotor2D>();
            motor.StateMachine.Context.PlanarVelocity = new Vector2(11f, 0f);
            motor.StateMachine.Context.VerticalVelocity = -20f;
            motor.WorldPosition = new Vector3(30f, -50f, 0f);
            yield return null;
            yield return null;

            Assert.AreEqual(-2f, motor.WorldPosition.x, 0.01f);
            Assert.AreEqual(1.2f, motor.WorldPosition.y, 0.6f);
            Assert.AreEqual(0f, motor.PlanarVelocity.x, 1e-3f);
            Assert.Greater(motor.VerticalVelocity, -10f);
        }

        [UnityTest]
        public IEnumerator Bare2D_BuildsTheBodyTheMotorWants()
        {
            yield return Open("Bare2D.unity");

            PlatformerMotor2D motor = Object.FindFirstObjectByType<PlatformerMotor2D>();
            Assert.NotNull(motor, "the scene lost its sample script");

            Rigidbody2D body = motor.GetComponent<Rigidbody2D>();
            Assert.NotNull(body);
            Assert.AreEqual(RigidbodyType2D.Kinematic, body.bodyType);
            Assert.AreEqual(0f, body.gravityScale, 1e-4f, "the motor owns gravity, so the engine must not");

            BoxCollider2D authored = motor.GetComponent<BoxCollider2D>();
            Assert.NotNull(authored);
            Assert.AreEqual(0.6f, authored.size.x, 1e-3f, "the swept shape is the authored one");
            Assert.AreEqual(1.4f, authored.size.y, 1e-3f, "on both axes");
            Assert.NotNull(Object.FindFirstObjectByType<Camera>(), "nothing renders without it");
            Assert.GreaterOrEqual(CountColliders(), 5, "floor, ledge and wall, plus the body");
        }

        [UnityTest]
        public IEnumerator Bare3D_BuildsTheBodyTheMotorWants()
        {
            yield return Open("Bare3D.unity");

            PlatformerMotor3D motor = Object.FindFirstObjectByType<PlatformerMotor3D>();
            Assert.NotNull(motor, "the scene lost its sample script");

            CharacterController controller = motor.GetComponent<CharacterController>();
            Assert.NotNull(controller);
            Assert.AreEqual(0.3f, controller.radius, 1e-3f);
            Assert.AreEqual(1.6f, controller.height, 1e-3f);
            Assert.NotNull(Object.FindFirstObjectByType<Camera>(), "nothing renders without it");
            Assert.GreaterOrEqual(CountColliders(), 5, "ground, pit, ledge, wall and ramp");
        }

        [UnityTest]
        public IEnumerator BareTopDown2D_RunsOnTheBodyItAuthored()
        {
            yield return Open("BareTopDown2D.unity");

            TopDownMotor2D motor = Object.FindFirstObjectByType<TopDownMotor2D>();
            Assert.NotNull(motor, "the scene lost its sample script");

            Rigidbody2D body = motor.GetComponent<Rigidbody2D>();
            Assert.NotNull(body);
            Assert.AreEqual(RigidbodyType2D.Kinematic, body.bodyType, "the motor took charge of the body");
            Assert.AreEqual(0f, body.gravityScale, 1e-4f);

            BoxCollider2D box = motor.GetComponent<BoxCollider2D>();
            Assert.NotNull(box);
            Assert.AreEqual(0.7f, box.size.x, 1e-3f, "the drawn shape survived into the swept one");
            Assert.AreEqual(0.7f, box.size.y, 1e-3f, "and on both axes");
            Assert.GreaterOrEqual(CountColliders(), 6, "the room walls and the two pillars");
        }

        [UnityTest]
        public IEnumerator BareTopDown3D_HasABodyAndAFixedCamera()
        {
            yield return Open("BareTopDown3D.unity");

            TopDownMotor3D motor = Object.FindFirstObjectByType<TopDownMotor3D>();
            Assert.NotNull(motor, "the scene lost its sample script");

            CharacterController controller = motor.GetComponent<CharacterController>();
            Assert.NotNull(controller);
            Assert.AreEqual(1.5f, controller.height, 1e-3f);

            Assert.AreEqual(TopDownMotor3D.MovementBasis.World, motor.basis);
            Assert.NotNull(Object.FindFirstObjectByType<Camera>(), "nothing renders without it");
            Assert.GreaterOrEqual(CountColliders(), 6, "ground, three covers, deck and boundary");
        }
    }
}
