using NUnit.Framework;
using UnityEngine;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>Golden vectors from spec sections 12.1 to 12.4, run without a scene or physics.</summary>
    [TestFixture]
    public sealed class MotorAcceptanceTests
    {
        const float VEL = 2e-3f;
        const float POS = 3e-3f;
        const float TIME = 1e-4f;

        // Keeps the body inside the wall probe's reach.
        const float WALL_OFFSET = 0.02f;

        MotorTestHarness harness;
        MotorConfig config;

        [SetUp]
        public void SetUp()
        {
            harness = new MotorTestHarness();
            config = MotorTestHarness.CreateConfig();
            harness.Initialise(config);
        }

        [TearDown]
        public void TearDown()
        {
            MotorTestHarness.DestroyConfig(harness != null ? harness.Config : null);
            MotorTestHarness.DestroyConfig(config);
            harness = null;
            config = null;
        }

        #region 12.1 derived constants

        [Test]
        public void Spec12_1_DerivedConstantsMatchTheNormativeValues()
        {
            Assert.AreEqual(55.555556f, config.BaseGravityMagnitude, 1e-4f, "2*JumpHeight/T^2");
            Assert.AreEqual(20.000000f, config.InitialJumpVelocity, 1e-4f, "BaseGravity*TimeToJumpApex");
            Assert.AreEqual(0.280260f, config.TimeToFallFromApex, 1e-5f, "T/sqrt(FallGravityMultiplier)");
            Assert.AreEqual(13.200000f, config.DashEndVelocity, 1e-4f, "DashSpeed*DashEndMomentumMultiplier");
        }

        [Test]
        public void Spec5_3_HangBuysSevenTicksOfDwellAgainstThreeWithoutIt()
        {
            harness.TickJump(28);
            Assert.AreEqual(7, CountTicksAbove(3.4259f), "0.1167 s of dwell above the apex threshold");

            MotorConfig noHang = MotorTestHarness.CreateConfig("{\"apexGravityMultiplier\":1.0}");
            var plain = new MotorTestHarness();
            plain.Initialise(noHang);
            plain.TickJump(28);
            Assert.AreEqual(3, CountTicksAbove(3.4259f, plain), "0.0500 s without the hang multiplier");

            MotorTestHarness.DestroyConfig(plain.Config);
            MotorTestHarness.DestroyConfig(noHang);
        }

        int CountTicksAbove(float height, MotorTestHarness target = null)
        {
            MotorTestHarness h = target ?? harness;
            int counted = 0;
            for (int t = 1; t <= h.LoggedTicks; t++)
            {
                if (h.HeightAtTick(t) >= height)
                {
                    counted++;
                }
            }

            return counted;
        }

        [Test]
        public void Spec5_2_GravityInsideTheWindowIsTheApexMultiplier()
        {
            harness.TickJump(24);

            // Spec 12.2 quotes the hang step as dv = 0.4166667 per tick = BaseGravity * 0.45 * TimeStep.
            float perTick = (harness.VelocityYAtTick(21) - harness.VelocityYAtTick(23)) / 2f;
            Assert.AreEqual(config.BaseGravityMagnitude * config.ApexGravityMultiplier * config.TimeStep,
                perTick, VEL, "reduced gravity inside the hang window");

            float riseStep = harness.VelocityYAtTick(1) - harness.VelocityYAtTick(2);
            Assert.AreEqual(config.BaseGravityMagnitude * config.TimeStep, riseStep, VEL,
                "branch 5 gravity while well above the threshold");
        }

        #endregion

        #region 12.2 full-hold jump

        [Test]
        public void Spec12_2_FullHoldJumpReproducesTheGoldenArc()
        {
            harness.TickJump(32);

            AssertRows(harness, new[]
            {
                new Row(1, 19.074074f, 0.317901f),
                new Row(2, 18.148148f, 0.620370f),
                new Row(4, 16.296296f, 1.179012f),
                new Row(5, 15.370370f, 1.435185f),
                new Row(10, 10.740741f, 2.484568f),
                new Row(15, 6.111111f, 3.148148f),
                new Row(19, 2.407407f, 3.401235f),
                new Row(20, 1.481481f, 3.425926f),
                new Row(21, 1.064815f, 3.443673f),
                new Row(23, 0.231481f, 3.458333f),
                new Row(24, -0.185185f, 3.455247f),
                new Row(29, -2.268519f, 3.335461f),
                new Row(30, -3.796296f, 3.272189f),
                new Row(32, -6.851852f, 3.069257f)
            });
        }

        [Test]
        public void Spec12_2_HangWindowIsEnteredAtTickTwentyOneAndLeftAtThirty()
        {
            harness.TickJump(32);

            float riseStep = config.BaseGravityMagnitude * config.TimeStep;
            float hangStep = riseStep * config.ApexGravityMultiplier;
            float fallStep = riseStep * config.FallGravityMultiplier;

            // Gravity is picked from the velocity at the start of the tick (spec 5.2).
            Assert.AreEqual(riseStep, Step(harness, 19, 20), VEL, "tick 20 still uses rise gravity");
            Assert.AreEqual(hangStep, Step(harness, 20, 21), VEL, "hang gravity is entered at tick 21");
            Assert.AreEqual(hangStep, Step(harness, 28, 29), VEL, "the window still holds at tick 29");
            Assert.AreEqual(fallStep, Step(harness, 29, 30), VEL, "and is left at tick 30");
        }

        static float Step(MotorTestHarness h, int from, int to)
        {
            return h.VelocityYAtTick(from) - h.VelocityYAtTick(to);
        }

        [Test]
        public void Spec12_2_PeakIsThreePointFourFiveEightMetresAtTickTwentyThree()
        {
            harness.Reset();
            ApexMeasurement apex = harness.MeasureApex();

            Assert.AreEqual(3.458333f, apex.Height, 5e-3f, "peak height");
            Assert.AreEqual(23, apex.Tick, "peak tick");
        }

        [Test]
        public void Spec12_2_CounterfactualWithoutTheHangIsLowerAndEarlier()
        {
            MotorConfig noHang = MotorTestHarness.CreateConfig("{\"apexGravityMultiplier\":1.0}");
            var plain = new MotorTestHarness();
            plain.Initialise(noHang);
            ApexMeasurement without = plain.MeasureApex();

            harness.Reset();
            ApexMeasurement with = harness.MeasureApex();

            // Spec 12.2: "with ApexGravityMultiplier = 1.0 the apex must be 3.435 m at tick 21".
            Assert.AreEqual(3.435185f, without.Height, 5e-3f, "counterfactual peak");
            Assert.AreEqual(21, without.Tick, "counterfactual peak tick");
            Assert.AreEqual(0.023f, with.Height - without.Height, 1e-3f, "hang lift, and it must be positive");
            Assert.AreEqual(2, with.Tick - without.Tick, "hang delays the turn-over by two ticks");

            MotorTestHarness.DestroyConfig(plain.Config);
            MotorTestHarness.DestroyConfig(noHang);
        }

        #endregion

        #region 12.3 variable jump height

        [Test]
        public void Spec12_3_ShortHopReleasedAtTickFiveReproducesTheGoldenArc()
        {
            harness.TickJump(14, releaseTick: 5);

            AssertRows(harness, new[]
            {
                new Row(4, 16.296296f, 1.179012f),
                new Row(5, 13.703704f, 1.407407f),
                new Row(8, 5.925926f, 1.833333f),
                new Row(10, 0.740741f, 1.901235f),
                new Row(11, -1.851852f, 1.870370f),
                new Row(12, -2.268519f, 1.832562f),
                new Row(13, -3.796296f, 1.769290f)
            });
        }

        [Test]
        public void Spec12_3_AllFourShortHopAcceptanceAssertionsHold()
        {
            harness.Reset();
            ApexMeasurement shortHop = harness.MeasureApex(releaseTick: 5);
            harness.Reset();
            ApexMeasurement full = harness.MeasureApex();

            Assert.GreaterOrEqual(shortHop.Height, 1.65f, "apex(short hop) >= 1.65");
            Assert.LessOrEqual(shortHop.Height, 2.05f, "apex(short hop) <= 2.05");
            Assert.Less(shortHop.Height, full.Height - 1.2f, "apex(short) < apex(full) - 1.2");
            Assert.Greater(shortHop.Height, 0.45f * config.JumpHeight, "a tap is still a hop, never a stub");
            Assert.LessOrEqual(shortHop.Tick, full.Tick - 10, "peak tick(short) <= peak tick(full) - 10");
        }

        [Test]
        public void Spec12_3b_ApexRisesMonotonicallyWithHoldLength()
        {
            float previous = float.MinValue;
            float last = 0f;
            for (int release = 2; release <= 24; release++)
            {
                harness.Reset();
                last = harness.MeasureApex(releaseTick: release).Height;
                Assert.GreaterOrEqual(last, previous - 1e-4f,
                    "the apex dropped when the hold was extended to tick " + release);
                previous = last;
            }

            Assert.AreEqual(3.458333f, last, 5e-3f, "the longest hold reaches the full-hold apex");
        }

        [Test]
        public void Spec12_3_CutJumpGetsAlmostNoDwell()
        {
            // A cut jump crosses the apex band in one step (spec 12.3).
            harness.TickJump(14, releaseTick: 5);
            Assert.AreEqual(1, CountHangSteps(harness), "one hang-gravity step after a cut");

            harness.Reset();
            harness.TickJump(32);
            Assert.AreEqual(9, CountHangSteps(harness), "a held jump dwells for the whole window");
        }

        int CountHangSteps(MotorTestHarness h)
        {
            float hangStep = h.Config.BaseGravityMagnitude
                * h.Config.ApexGravityMultiplier * h.Config.TimeStep;
            int counted = 0;
            for (int t = 1; t < h.LoggedTicks; t++)
            {
                if (Mathf.Abs(Step(h, t, t + 1) - hangStep) <= VEL)
                {
                    counted++;
                }
            }

            return counted;
        }

        #endregion

        #region 12.4 coyote and buffer

        [Test]
        public void Spec12_4_CoyoteRescuesTickSevenButNotTickEight()
        {
            harness.Tick(1);                                  // a grounded tick arms coyote
            harness.Hover = true;                             // step off the ledge
            harness.Tick(6);
            harness.Tick(1, new MotorFrameInput(Vector2.zero, true, true, false));

            Assert.AreEqual(1, harness.JumpCount, "a press on tick 7 after leaving ground jumps");
            Assert.AreEqual(1, harness.CoyoteForgivenessCount);
            Assert.IsTrue(harness.Snapshot.LastJumpUsedCoyote);
            Assert.AreEqual(ForgivenessReason.Coyote, harness.LastForgivenessReason);
            Assert.AreEqual(MotorStateId.Airborne, harness.StateId);

            harness.Reset();
            harness.Tick(1);
            harness.Hover = true;
            harness.Tick(7);
            harness.Tick(1, new MotorFrameInput(Vector2.zero, true, true, false));

            Assert.AreEqual(0, harness.JumpCount, "tick 8 is past the 0.12 s window");
            Assert.AreEqual(0, harness.CoyoteForgivenessCount);
            Assert.AreEqual(MotorStateId.Airborne, harness.StateId);
        }

        [Test]
        public void Spec12_4_BufferRescuesEightTicksBeforeLandingButNotNine()
        {
            AssertBufferRescue(8, true);
            AssertBufferRescue(9, false);
        }

        void AssertBufferRescue(int ticksBeforeLanding, bool expectJump)
        {
            harness.Reset();
            harness.Hover = true;                             // never grounded: coyote cannot satisfy the press

            harness.Tick(1, new MotorFrameInput(Vector2.zero, true, true, false));
            Assert.AreEqual(0, harness.JumpCount, "an airborne press only buffers");

            harness.Tick(ticksBeforeLanding - 1);
            harness.Hover = false;                            // the landing tick
            harness.Tick(1);

            Assert.AreEqual(expectJump ? 1 : 0, harness.JumpCount,
                "press " + ticksBeforeLanding + " ticks before landing");
            Assert.AreEqual(expectJump ? 1 : 0, harness.BufferForgivenessCount);
            Assert.AreEqual(expectJump, harness.Snapshot.LastJumpUsedBuffer);
        }

        #endregion

        #region 12.4 dash

        [Test]
        public void Spec12_4_GroundDashLastsTenTicksAndCoversFourMetres()
        {
            var move = new Vector2(1f, 0f);
            int dashTicks = 0;
            int firstNonDashTick = -1;
            float xAtTen = 0f;

            for (int t = 1; t <= 24; t++)
            {
                harness.Tick(1, new MotorFrameInput(move, false, false, t == 1));

                if (harness.StateId == MotorStateId.Dash)
                {
                    Assert.Less(firstNonDashTick, 0, "the machine returned to Dash at tick " + t);
                    dashTicks++;
                    Assert.AreEqual(0.4f * t, harness.TravelledX, POS, "x advances 24/60 per dash tick");
                }
                else if (firstNonDashTick < 0 && t > 1)
                {
                    firstNonDashTick = t;
                }

                if (t == 10)
                {
                    xAtTen = harness.TravelledX;
                }
            }

            Assert.AreEqual(10, dashTicks, "0.16 s cannot end mid-tick: ten whole ticks");
            Assert.AreEqual(11, firstNonDashTick, "tick 11 is the first non-dash tick");
            Assert.AreEqual(4.0f, xAtTen, POS, "spec 12.4 headline distance");
            Assert.AreEqual(1, harness.DashStartCount);
            Assert.AreEqual(1, harness.DashEndCount, "a dash that never ends is the spec 4 step 3 regression");
        }

        [Test]
        public void Spec12_4_PostDashHandOffStaysAboveMaxSpeed()
        {
            var move = new Vector2(1f, 0f);
            for (int t = 1; t <= 10; t++)
            {
                harness.Tick(1, new MotorFrameInput(move, false, false, t == 1));
                Assert.AreEqual(24.0f, harness.PlanarVelocity.x, VEL, "velocity is locked to DashSpeed");
            }

            harness.Tick(1, new MotorFrameInput(move, false, false, false));       // tick 11

            // The dash hands off 13.2 and the new state's drive runs in the same tick.
            Assert.AreEqual(13.2f, config.DashEndVelocity, 1e-4f, "the hand-off value itself");
            Assert.Greater(harness.PlanarVelocity.x, config.MaxSpeed, "deliberate overshoot");

            float expected = config.DashEndVelocity - config.GroundAcceleration * config.TimeStep;
            Assert.AreEqual(expected, harness.PlanarVelocity.x, VEL, "hand-off less one drive step");

            Assert.AreEqual(config.DashCooldown, harness.Snapshot.RemainingDashCooldown, TIME,
                "the exit armed the cooldown");
        }

        [Test]
        public void Spec10_PostDashCoastWithNoInputBrakesAtGroundDeceleration()
        {
            var move = new Vector2(1f, 0f);
            for (int t = 1; t <= 10; t++)
            {
                harness.Tick(1, new MotorFrameInput(move, false, false, t == 1));
            }

            harness.Tick(1, MotorFrameInput.Neutral);

            Assert.AreEqual(MotorStateId.Grounded, harness.StateId, "tick 11 hands back to Grounded");
            float expected = config.DashEndVelocity - config.GroundDeceleration * config.TimeStep;
            Assert.AreEqual(expected, harness.PlanarVelocity.x, VEL, "hand-off less one brake step");
            Assert.Greater(harness.PlanarVelocity.x, config.MaxSpeed, "one brake step does not reach MaxSpeed");
            Assert.AreEqual(1, harness.DashEndCount);
            Assert.AreEqual(0, harness.DashMomentumCount, "grounded momentum is not a forgiveness event");
        }

        [Test]
        public void Spec12_4_DashWithNoInputGoesRightAndSuppressesGravity()
        {
            for (int t = 1; t <= 3; t++)
            {
                harness.Tick(1, new MotorFrameInput(Vector2.zero, false, false, t == 1));
            }

            Assert.AreEqual(MotorStateId.Dash, harness.StateId);
            Assert.AreEqual(24.0f, harness.PlanarVelocity.x, VEL, "zero input latches direction (1, 0)");
            Assert.AreEqual(0.0f, harness.VerticalVelocity, VEL, "gravity scale 0 for the whole dash (spec 5.2)");
            Assert.Greater(harness.TravelledX, 0f);
        }

        [Test]
        public void Spec12_4_SecondAirDashWithoutLandingIsRefused()
        {
            MotorConfig noCooldown = MotorConfig.Create();
            noCooldown.DashCooldown = 0f;                     // isolate the budget from the cooldown gate
            var h = new MotorTestHarness();
            h.Initialise(noCooldown);
            h.Tick(1);
            h.Hover = true;                                   // airborne for the rest of the rig

            h.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, true));   // tick 1: entry
            Assert.AreEqual(1, h.DashStartCount);
            Assert.AreEqual(0, h.Snapshot.AirDashesRemaining, "spec 10 decrements on an air dash");

            // Ticks 2-11: still dashing.
            h.Tick(10, new MotorFrameInput(new Vector2(1f, 0f), false, false, true));
            Assert.AreEqual(MotorStateId.Airborne, h.StateId, "tick 11 hands back to Airborne");
            Assert.AreEqual(1, h.DashStartCount);

            // Ticks 12-23: no cooldown, so only the air-dash budget can refuse.
            for (int t = 12; t <= 23; t++)
            {
                h.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, true));
                Assert.AreEqual(MotorStateId.Airborne, h.StateId, "a second air dash fired at tick " + t);
            }

            Assert.AreEqual(1, h.DashStartCount);
            Assert.AreEqual(0, h.Snapshot.AirDashesRemaining);

            MotorTestHarness.DestroyConfig(h.Config);
            MotorTestHarness.DestroyConfig(noCooldown);
        }

        [Test]
        public void Spec12_4_LandingIsTheOnlyThingThatRefillsTheAirDashBudget()
        {
            harness.Tick(1);
            harness.Hover = true;
            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, true));
            harness.Tick(12);
            Assert.AreEqual(0, harness.Snapshot.AirDashesRemaining);

            harness.Hover = false;                            // back onto the plane
            harness.Tick(1);

            Assert.AreEqual(MotorStateId.Grounded, harness.StateId);
            Assert.AreEqual(config.MaxAirDashes, harness.Snapshot.AirDashesRemaining);
        }

        [Test]
        public void Spec10_DashIntoAWallKeepsNoMomentum()
        {
            harness.RightWallX = harness.Position.x + 1.0f;
            var move = new Vector2(1f, 0f);

            // The wall is 1 m away at 0.4 m per tick, so tick 3 is the first blocked one.
            for (int t = 1; t <= 3; t++)
            {
                harness.Tick(1, new MotorFrameInput(move, false, false, t == 1));
                Assert.AreEqual(24.0f, harness.PlanarVelocity.x, VEL, "full speed up to the wall");
            }

            Assert.AreEqual(MotorStateId.Dash, harness.StateId);
            harness.Tick(1, MotorFrameInput.Neutral);

            Assert.AreNotEqual(MotorStateId.Dash, harness.StateId, "the dash still ends against a wall");
            Assert.AreEqual(1, harness.DashEndCount);
            Assert.AreEqual(0f, harness.PlanarVelocity.x, VEL,
                "spec 10: momentum into a wall is dropped entirely, so no speed is banked");
            Assert.AreEqual(0, harness.DashMomentumCount, "and the momentum forgiveness must not fire");
        }

        #endregion

        #region 12.4 wall slide and wall jump

        [Test]
        public void Spec12_4_WallSlideBringsTwentyDownToThreePointTwoOnTheEntryTick()
        {
            StartAirborneAtWall(1);
            harness.SetVerticalVelocity(-20f);

            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));

            Assert.AreEqual(1, harness.WallNormalX, "spec 1: a wall on the body's right is +1");
            Assert.AreEqual(MotorStateId.WallSlide, harness.StateId);
            Assert.AreEqual(-config.WallSlideMaxSpeed, harness.VerticalVelocity, VEL,
                "the entry clamp is a catch, not a target: -20 to -3.2 in one tick");

            for (int t = 0; t < 6; t++)
            {
                harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));
                Assert.AreEqual(-config.WallSlideMaxSpeed, harness.VerticalVelocity, VEL,
                    "and stays clamped on every following tick");
            }
        }

        [Test]
        public void Spec12_4_ReTouchAtTwoMetresPerSecondReachesTheCapOnTickThree()
        {
            StartAirborneAtWall(1);
            harness.SetVerticalVelocity(-2.0f);
            var into = new MotorFrameInput(new Vector2(1f, 0f), false, false, false);

            // 25 m/s^2 is 0.4166667 per tick, so 1.2 m/s takes three.
            harness.Tick(1, into);
            Assert.AreEqual(MotorStateId.WallSlide, harness.StateId);
            Assert.AreEqual(-2.0f - 25f / 60f, harness.VerticalVelocity, VEL, "one recovery step");
            harness.Tick(1, into);
            Assert.Greater(harness.VerticalVelocity, -config.WallSlideMaxSpeed, "two steps are not enough");
            harness.Tick(1, into);
            Assert.AreEqual(-config.WallSlideMaxSpeed, harness.VerticalVelocity, VEL, "three steps hit the cap");
        }

        [Test]
        public void Spec12_4_WallJumpLaunchesAwayFromTheWallAndArmsTheLockout()
        {
            StartAirborneAtWall(-1);
            harness.SetVerticalVelocity(-8f);
            var into = new MotorFrameInput(new Vector2(-1f, 0f), false, false, false);

            harness.Tick(1, into);
            Assert.AreEqual(MotorStateId.WallSlide, harness.StateId);
            Assert.AreEqual(-1, harness.WallNormalX, "spec 1: a wall on the body's left is -1");

            harness.Tick(1, new MotorFrameInput(new Vector2(-1f, 0f), true, true, false));

            Assert.AreEqual(1, harness.WallJumpCount);
            Assert.AreEqual(-1, harness.LastWallJumpNormal, "OnWallJumped carries the wall side");
            Assert.AreEqual(MotorStateId.Airborne, harness.StateId);
            Assert.AreEqual(config.WallJumpVelocity.x, harness.PlanarVelocity.x, VEL,
                "v.x = -WallNormalX * 12.5 = +12.5, i.e. out of the wall and rightward");
            Assert.Greater(harness.PlanarVelocity.x, 0f);

            Assert.AreEqual(config.WallJumpVelocity.y - config.BaseGravityMagnitude * config.TimeStep,
                harness.VerticalVelocity, VEL, "v.y launched at 15.5 less one rise step");
            Assert.AreEqual(config.WallJumpControlLockTime, harness.Snapshot.RemainingWallJumpLockout, TIME,
                "armed by ApplyWallJump after step 3 ran, so this tick did not decrement it");
        }

        [Test]
        public void Spec8_WallJumpDuringTheStickGraceLaunchesAwayFromTheLastWall()
        {
            StartAirborneAtWall(1);
            harness.SetVerticalVelocity(-8f);
            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));

            harness.RightWallX = float.MaxValue;
            harness.Tick(1);
            Assert.AreEqual(MotorStateId.WallSlide, harness.StateId);
            Assert.AreEqual(1, harness.Snapshot.WallNormalX, "the wall side is frozen during the grace");

            harness.Tick(1, new MotorFrameInput(Vector2.zero, true, true, false));
            Assert.AreEqual(1, harness.WallJumpCount);
            Assert.AreEqual(-config.WallJumpVelocity.x, harness.PlanarVelocity.x, VEL);
            Assert.AreEqual(ForgivenessReason.WallStick, harness.LastForgivenessReason);
        }

        [Test]
        public void Spec7_2_AirJumpsAreCountedAndRefilledOnLanding()
        {
            config.MaxAirJumps = 1;
            harness.Initialise(config);
            MotorFrameInput press = new MotorFrameInput(Vector2.zero, true, true, false);

            harness.TickJump(10);
            harness.Tick(1, press);
            Assert.AreEqual(2, harness.JumpCount);
            Assert.AreEqual(0, harness.Snapshot.AirJumpsRemaining);
            Assert.AreEqual(config.InitialJumpVelocity - config.BaseGravityMagnitude * config.TimeStep,
                harness.VerticalVelocity, VEL);

            harness.Tick(10, MotorFrameInput.Held(Vector2.zero));
            harness.Tick(1, press);
            Assert.AreEqual(2, harness.JumpCount, "only one air jump");

            harness.Tick(120);
            Assert.AreEqual(MotorStateId.Grounded, harness.StateId);
            Assert.AreEqual(1, harness.Snapshot.AirJumpsRemaining);
        }

        [Test]
        public void Spec7_2_AirJumpsAreOffByDefault()
        {
            harness.TickJump(10);
            harness.Tick(1, new MotorFrameInput(Vector2.zero, true, true, false));
            Assert.AreEqual(1, harness.JumpCount);
        }

        [Test]
        public void Spec12_4_WallJumpVelocityIsLowerThanAGroundJumpByDesign()
        {
            Assert.Less(config.WallJumpVelocity.y, config.InitialJumpVelocity,
                "spec 8: walls cannot be chained into unlimited altitude");
        }

        [Test]
        public void Spec12_4_StickGraceCancelsOnlyWhenMovingAwayFromTheWall()
        {
            StartAirborneAtWall(1);
            harness.SetVerticalVelocity(-8f);

            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));
            Assert.AreEqual(MotorStateId.WallSlide, harness.StateId);
            Assert.AreEqual(config.WallStickTime, harness.Snapshot.RemainingWallStickTime, TIME,
                "entry arms the grace");

            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));
            Assert.AreEqual(config.WallStickTime, harness.Snapshot.RemainingWallStickTime, TIME,
                "holding into the wall re-arms the grace every tick");

            harness.Tick(1, new MotorFrameInput(new Vector2(-1f, 0f), false, false, false));
            Assert.AreEqual(0f, harness.Snapshot.RemainingWallStickTime, TIME,
                "moving away zeroes it on that same tick (spec 5.1 exit rule)");
        }

        [Test]
        public void Spec12_4_PlanarVelocityIsFrozenThroughoutTheWallJumpLockout()
        {
            StartAirborneAtWall(-1);
            harness.SetVerticalVelocity(-8f);
            var into = new MotorFrameInput(new Vector2(-1f, 0f), false, false, false);

            harness.Tick(1, into);
            harness.Tick(1, new MotorFrameInput(new Vector2(-1f, 0f), true, true, false));

            float launched = harness.PlanarVelocity.x;
            Assert.Greater(launched, 0f);

            int lockoutTicks = Mathf.CeilToInt(config.WallJumpControlLockTime / config.TimeStep);
            for (int t = 0; t < lockoutTicks - 1; t++)
            {
                // Acceleration is 0 during the lockout.
                harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));
                Assert.AreEqual(launched, harness.PlanarVelocity.x, VEL,
                    "lockout tick " + (t + 1) + " must leave planar velocity untouched");
            }
        }

        [Test]
        public void Spec12_4_SlideReEntryIsRefusedUntilTheLockoutReachesZero()
        {
            StartAirborneAtWall(-1);
            harness.SetVerticalVelocity(-8f);
            var into = new MotorFrameInput(new Vector2(-1f, 0f), false, false, false);

            harness.Tick(1, into);
            harness.Tick(1, new MotorFrameInput(new Vector2(-1f, 0f), true, true, false));
            Assert.AreEqual(1, harness.WallJumpCount);

            // Held against the wall and falling, so only the lockout can refuse the slide.
            int lockoutTicks = Mathf.CeilToInt(config.WallJumpControlLockTime / config.TimeStep);
            for (int t = 0; t < lockoutTicks - 1; t++)
            {
                HoldAgainstWall(-1);
                harness.SetVerticalVelocity(-8f);
                harness.Tick(1, into);
                Assert.AreEqual(MotorStateId.Airborne, harness.StateId,
                    "no slide re-entry on lockout tick " + (t + 1));
                Assert.Greater(harness.Snapshot.RemainingWallJumpLockout, 0f, "the gate is still counting");
            }

            HoldAgainstWall(-1);
            harness.SetVerticalVelocity(-8f);
            harness.Tick(1, into);
            Assert.AreEqual(0f, harness.Snapshot.RemainingWallJumpLockout, TIME, "the lockout has expired");
            Assert.AreEqual(MotorStateId.WallSlide, harness.StateId, "drive resumes the tick after lockout");
        }

        /// <summary>Airborne next to a wall, so the first tick can enter WallSlide.</summary>
        void StartAirborneAtWall(int side)
        {
            harness.Hover = true;
            harness.Reset(initial: MotorStateId.Airborne);
            HoldAgainstWall(side);
        }

        void HoldAgainstWall(int side)
        {
            Vector3 at = harness.Position;
            harness.Place(new Vector3(0f, at.y, 0f));

            if (side > 0)
            {
                harness.RightWallX = WALL_OFFSET;
            }
            else
            {
                harness.LeftWallX = -WALL_OFFSET;
            }
        }

        #endregion

        #region 9 corner correction

        [Test]
        public void Spec9_RisingIntoALedgeNudgesUpwardOnlyAndReportsOnce()
        {
            LedgeRig(1.05f);

            harness.SetPlanarVelocityX(6f);
            harness.SetVerticalVelocity(1f);
            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, true, false));

            Assert.GreaterOrEqual(harness.NudgeCallCount, 1, "spec 9 must ask the surface");
            Assert.AreEqual(1, harness.NudgeSuccessCount, "the shifted cast is clear, so lift");
            Assert.AreEqual(1, harness.CornerCorrectionCount, "one forgiveness event per airborne episode");
            Assert.AreEqual(ForgivenessReason.CornerCorrection, harness.LastForgivenessReason);
            Assert.GreaterOrEqual(harness.Height, 1.05f, "the nudge is upward only");
            Assert.LessOrEqual(harness.LastNudgeAmount, config.CornerCorrectionDistance,
                "clamped so the body never ends up inside geometry");
            // The nudge only moves Y; the second move carries the body over.
            Assert.AreEqual(0.8f + harness.PlanarVelocity.x * config.TimeStep, harness.Position.x, POS,
                "the nudge let the body through the corner on the ordinary drive step");

            // Same corner again: nudged, but not reported twice.
            harness.Place(new Vector3(0.7f, 1.0f, 0f));
            harness.SetPlanarVelocityX(6f);
            harness.SetVerticalVelocity(1f);
            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, true, false));

            Assert.AreEqual(2, harness.NudgeSuccessCount, "the surface would lift it again");
            Assert.AreEqual(1, harness.CornerCorrectionCount, "but the event is once per airborne episode");
        }

        void LedgeRig(float ledgeTopY)
        {
            harness.GroundEnabled = false;
            harness.Reset(initial: MotorStateId.Airborne);
            harness.HalfWidth = 0.2f;
            harness.LedgeBlockMinX = 1.0f;
            harness.LedgeBlockTopY = ledgeTopY;
            harness.RightWallX = float.MaxValue;
            harness.Place(new Vector3(0.7f, 1.0f, 0f));
        }

        [Test]
        public void Spec9_LedgeAboveTheBudgetIsNotCorrected()
        {
            LedgeRig(3.0f);                                    // 2 m above the body, far past 0.28 m

            harness.SetPlanarVelocityX(6f);
            harness.SetVerticalVelocity(5f);
            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, true, false));

            Assert.GreaterOrEqual(harness.NudgeCallCount, 1, "the surface is still asked");
            Assert.AreEqual(0, harness.NudgeSuccessCount, "and the answer is no");
            Assert.AreEqual(0, harness.CornerCorrectionCount);
        }

        [Test]
        public void Spec9_DescentNeverGetsACornerCorrection()
        {
            LedgeRig(1.05f);

            harness.SetPlanarVelocityX(6f);
            harness.SetVerticalVelocity(-5f);                   // falling into the same corner
            harness.Tick(1, new MotorFrameInput(new Vector2(1f, 0f), false, false, false));

            Assert.AreEqual(0, harness.NudgeCallCount,
                "spec 9: downward correction is deliberately absent - it breaks one-way platforms");
            Assert.AreEqual(0, harness.CornerCorrectionCount);
        }

        #endregion

        struct Row
        {
            public Row(int tick, float velocity, float height)
            {
                Tick = tick;
                Velocity = velocity;
                Height = height;
            }

            public int Tick;
            public float Velocity;
            public float Height;
        }

        static void AssertRows(MotorTestHarness h, Row[] rows)
        {
            foreach (Row row in rows)
            {
                Assert.AreEqual(row.Velocity, h.VelocityYAtTick(row.Tick), VEL,
                    "spec 12 v.y at tick " + row.Tick);
                Assert.AreEqual(row.Height, h.HeightAtTick(row.Tick), POS,
                    "spec 12 height at tick " + row.Tick);
            }
        }
    }
}
