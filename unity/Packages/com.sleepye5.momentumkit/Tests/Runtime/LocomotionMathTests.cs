using System;
using NUnit.Framework;
using UnityEngine;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>LocomotionMath against fixed numbers.</summary>
    [TestFixture]
    public sealed class LocomotionMathTests
    {
        const float VEL = 1e-4f;
        const float DT = 1f / 60f;

        #region drive

        [Test]
        public void Drive_AcceleratesAtTheRateTimesStep()
        {
            // From rest toward 10 m/s at 100 m/s^2 for one 1/60 s step: 100/60 = 1.6666667.
            Vector2 next = LocomotionMath.Drive(Vector2.zero, new Vector2(10f, 0f), 100f, 50f, 200f, DT);

            Assert.AreEqual(1.6666667f, next.x, VEL);
            Assert.AreEqual(0f, next.y, VEL);
        }

        [Test]
        public void Drive_ConvergesOnTheDesiredVelocityAndStopsThere()
        {
            Vector2 v = Vector2.zero;
            Vector2 desired = new Vector2(10f, 0f);

            for (int i = 0; i < 60; i++)
            {
                v = LocomotionMath.Drive(v, desired, 100f, 50f, 200f, DT);
            }

            Assert.AreEqual(10f, v.x, VEL, "one second at 100 m/s^2 covers the whole 10 m/s");
        }

        /// <summary>Same input for the same time gives the same velocity at any frame rate.</summary>
        [Test]
        public void Drive_LandsOnTheSameVelocityAtSixtyAndOneTwentyHertz()
        {
            Vector2 desired = new Vector2(0f, 7.5f);
            Vector2 at60 = Vector2.zero;
            Vector2 at120 = Vector2.zero;

            for (int i = 0; i < 60; i++)
            {
                at60 = LocomotionMath.Drive(at60, desired, 90f, 90f, 90f, 1f / 60f);
            }

            for (int i = 0; i < 120; i++)
            {
                at120 = LocomotionMath.Drive(at120, desired, 90f, 90f, 90f, 1f / 120f);
            }

            Assert.AreEqual(7.5f, at60.y, VEL);
            Assert.AreEqual(at60.y, at120.y, VEL);
        }

        [Test]
        public void Drive_NeverOvershootsEvenWithAnAbsurdStep()
        {
            // rate * dt is 1000 m/s here; the result must stop at the target.
            Vector2 next = LocomotionMath.Drive(Vector2.zero, new Vector2(5f, 0f), 1000f, 1000f, 1000f, 1f);

            Assert.AreEqual(5f, next.x, VEL);
        }

        [Test]
        public void Drive_BrakesAtTheDecelerationRate()
        {
            // 10 m/s toward no input, deceleration 60 m/s^2, one step: 10 - 60/60 = 9.
            Vector2 next = LocomotionMath.Drive(new Vector2(10f, 0f), Vector2.zero, 100f, 60f, 240f, DT);

            Assert.AreEqual(9f, next.x, VEL);
        }

        [Test]
        public void Drive_UsesTheTurnRateWhenTheInputOpposesMotion()
        {
            // Opposing input uses the turn rate: 10 - 240/60 = 6.
            Vector2 next = LocomotionMath.Drive(new Vector2(10f, 0f), new Vector2(-5f, 0f), 100f, 60f, 240f, DT);

            Assert.AreEqual(6f, next.x, VEL);
        }

        [Test]
        public void Drive_TurnsOnADiagonalThatCrossesBehindTheBody()
        {
            // Opposition is tested on the whole vector, not per axis.
            Vector2 current = new Vector2(4f, -4f);
            Vector2 desired = new Vector2(-2f, 6f);
            Vector2 next = LocomotionMath.Drive(current, desired, 120f, 120f, 10f, DT);

            Vector2 delta = desired - current;
            Vector2 expected = current + delta.normalized * Mathf.Min(delta.magnitude, 10f * DT);

            Assert.AreEqual(expected.x, next.x, VEL);
            Assert.AreEqual(expected.y, next.y, VEL);
            Assert.Less(Mathf.Abs(next.x - current.x), 0.2f, "the turn rate is the slow one here, so the change is small");
        }

        [Test]
        public void Drive_SlowsWithoutTurningWhenTheInputStaysAheadOfTheBody()
        {
            // A lower speed in the same direction is braking: 10 - 60/60 = 9.
            Vector2 next = LocomotionMath.Drive(new Vector2(10f, 0f), new Vector2(4f, 0f), 120f, 60f, 240f, DT);

            Assert.AreEqual(9f, next.x, VEL);
        }

        [Test]
        public void Drive_ReturnsTheCurrentVelocityUnchangedWhenAlreadyThere()
        {
            Vector2 next = LocomotionMath.Drive(new Vector2(3f, 4f), new Vector2(3f, 4f), 100f, 100f, 100f, DT);

            Assert.AreEqual(3f, next.x, VEL);
            Assert.AreEqual(4f, next.y, VEL);
        }

        #endregion

        #region gravity

        [Test]
        public void ApplyGravity_IntegratesVelocityBeforeTheCallerMoves()
        {
            // 0 - 10 * 0.1 = -1 after one step of a fall.
            Assert.AreEqual(-1f, LocomotionMath.ApplyGravity(0f, 10f, 0.1f, 100f), VEL);

            // A body rising at 10 under gravity 10 has lost all of it after a second.
            Assert.AreEqual(0f, LocomotionMath.ApplyGravity(10f, 10f, 1f, 100f), VEL);
        }

        [Test]
        public void ApplyGravity_ClampsAtTerminalVelocity()
        {
            float v = 0f;
            for (int i = 0; i < 600; i++)
            {
                v = LocomotionMath.ApplyGravity(v, 50f, DT, 12f);
            }

            Assert.AreEqual(-12f, v, VEL, "a long fall settles on the cap and never past it");
        }

        /// <summary>The cap is a speed, so an author who writes it as a negative still gets the same clamp.</summary>
        [Test]
        public void ApplyGravity_ReadsAMaximumFallSpeedOfEitherSign()
        {
            Assert.AreEqual(-12f, LocomotionMath.ApplyGravity(-40f, 50f, 1f, 12f), VEL);
            Assert.AreEqual(-12f, LocomotionMath.ApplyGravity(-40f, 50f, 1f, -12f), VEL);
        }

        /// <summary>Jumping is unaffected by the cap, which is why it applies to the fall side only.</summary>
        [Test]
        public void ApplyGravity_LeavesUpwardVelocityAlone()
        {
            Assert.AreEqual(15f, LocomotionMath.ApplyGravity(20f, 50f, 0.1f, 5f), VEL);
        }

        #endregion

        #region basis and rotation

        [Test]
        public void BasisMove_KeepsFullSpeedWhenTheCameraLooksAtTheFloor()
        {
            // A camera pointed straight down has no flat forward, so it falls back to world forward.
            Vector3 lookingDown = new Vector3(0f, -1f, 0f);
            Vector2 moved = LocomotionMath.BasisMove(lookingDown, Vector3.right, new Vector2(0f, 1f));

            Assert.AreEqual(0f, moved.x, VEL);
            Assert.AreEqual(1f, moved.y, VEL, "world north, not zero");
        }

        [Test]
        public void BasisMove_KeepsADiagonalInsideTheUnitCircle()
        {
            Vector3 forward = new Vector3(0f, 0f, 1f);
            Vector3 right = new Vector3(1f, 0f, 0f);
            Vector2 moved = LocomotionMath.BasisMove(forward, right, new Vector2(1f, 1f));

            Assert.AreEqual(1f, moved.magnitude, VEL, "diagonals must not outrun straight lines");
            Assert.AreEqual(0.7071068f, moved.x, VEL);
            Assert.AreEqual(0.7071068f, moved.y, VEL);
        }

        [Test]
        public void BasisMove_MapsStickForwardOntoWorldNorthForAnOrdinaryCamera()
        {
            Vector2 moved = LocomotionMath.BasisMove(Vector3.forward, Vector3.right, new Vector2(0f, 1f));

            Assert.AreEqual(0f, moved.x, VEL);
            Assert.AreEqual(1f, moved.y, VEL);
        }

        [Test]
        public void TurnToward_BoundsTheRateAndWrapsThroughThreeSixty()
        {
            // 60 degrees of travel per second for one step: 1 degree.
            Assert.AreEqual(1f, LocomotionMath.TurnToward(0f, 90f, 60f, DT), VEL);

            // 350 to 10 is 20 degrees the short way round, and the step allows 60, so it arrives.
            Assert.AreEqual(10f, LocomotionMath.TurnToward(350f, 10f, 3600f, DT), VEL);
        }

        [Test]
        public void TurnToward_ZeroRateFreezesAndALargeRateSnaps()
        {
            Assert.AreEqual(0f, LocomotionMath.TurnToward(0f, -170f, 0f, DT), VEL);
            Assert.AreEqual(-170f, LocomotionMath.TurnToward(0f, -170f, 100000f, DT), VEL);
        }

        #endregion

        #region input shaping

        [Test]
        public void WithDeadzone_CutsTheRestPositionAndRescalesTheRemainder()
        {
            Assert.AreEqual(Vector2.zero, LocomotionMath.WithDeadzone(new Vector2(0.04f, 0f), 0.05f));

            // Half-tilted stick at a 0.25 deadzone: (0.5 - 0.25) / 0.75 = 0.3333333.
            Vector2 half = LocomotionMath.WithDeadzone(new Vector2(0.5f, 0f), 0.25f);
            Assert.AreEqual(0.3333333f, half.x, VEL);

            Vector2 full = LocomotionMath.WithDeadzone(new Vector2(0f, -1f), 0.25f);
            Assert.AreEqual(-1f, full.y, VEL);
        }

        [Test]
        public void WithDeadzone_LeavesAZeroDeadzoneAsAPassThrough()
        {
            Vector2 raw = new Vector2(0.31f, -0.77f);
            Vector2 shaped = LocomotionMath.WithDeadzone(raw, 0f);

            Assert.AreEqual(raw.x, shaped.x, VEL);
            Assert.AreEqual(raw.y, shaped.y, VEL);
        }

        [Test]
        public void HasIntent_UsesTheSameThresholdAsTheDeadzone()
        {
            Assert.False(LocomotionMath.HasIntent(new Vector2(0.04f, 0f), 0.05f));
            Assert.True(LocomotionMath.HasIntent(new Vector2(0.06f, 0f), 0.05f));
            Assert.False(LocomotionMath.HasIntent(new Vector2(0f, 0f), 0f), "rest is never intent, even with no deadzone");
        }

        [Test]
        public void ClampToCircle_ScalesWithoutTurning()
        {
            Vector2 v = LocomotionMath.ClampToCircle(new Vector2(3f, 4f), 2.5f);

            Assert.AreEqual(2.5f, v.magnitude, VEL);
            Assert.AreEqual(0.6f, v.x / v.magnitude, VEL);
            Assert.AreEqual(0.8f, v.y / v.magnitude, VEL);
        }

        #endregion

        #region allocation

        [Test]
        public void TheSharedMathsAllocatesNothing()
        {
            Vector2 v = Vector2.zero;
            Vector3 forward = new Vector3(0.3f, -0.5f, 0.8f);
            Vector3 right = new Vector3(0.9f, 0.1f, -0.2f);

            // Warm the path first: the JIT can allocate on the first execution of a method body.
            for (int i = 0; i < 200; i++)
            {
                Warm(ref v, forward, right);
            }

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int i = 0; i < 5000; i++)
            {
                Warm(ref v, forward, right);
            }

            long after = GC.GetAllocatedBytesForCurrentThread();

            Assert.AreEqual(0L, after - before,
                "10000 driven frames of every shared primitive must allocate nothing");
            Assert.Greater(v.sqrMagnitude, 0f, "the loop must actually have run");
        }

        static void Warm(ref Vector2 v, Vector3 forward, Vector3 right)
        {
            Vector2 input = LocomotionMath.WithDeadzone(new Vector2(0.7f, 0.9f), 0.05f);
            Vector2 desired = LocomotionMath.BasisMove(forward, right, input) * 6f;

            v = LocomotionMath.Drive(v, desired, 12f, 14f, 22f, DT);
            v = LocomotionMath.ClampToCircle(v, 6f);

            float fall = LocomotionMath.ApplyGravity(-3f, 24f, DT, 40f);
            float yaw = LocomotionMath.TurnToward(12f, 260f, 540f, DT);
            float held = LocomotionMath.Approach(fall, yaw, 4f);

            // Keep the results live so nothing above the loop is optimised away.
            if (held > 1e9f)
            {
                Debug.Log(held);
            }
        }

        #endregion
    }
}
