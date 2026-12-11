using NUnit.Framework;

namespace SleepyE5.MomentumKit.Tests
{
    /// <summary>FlowModel against the numbers in docs/flow-meter.md.</summary>
    [TestFixture]
    public sealed class FlowModelTests
    {
        const float DT = 1f / 60f;
        const float TOL = 1e-4f;

        static void Run(FlowModel model, int ticks, float speedRatio, bool holding = false)
        {
            for (int i = 0; i < ticks; i++)
            {
                model.Tick(DT, speedRatio, holding);
            }
        }

        [Test]
        public void BuildsAtSpeedAndFillsInTwoSeconds()
        {
            FlowModel model = new FlowModel();

            Run(model, 60, 1f);
            Assert.AreEqual(0.5f, model.Value, TOL);

            Run(model, 90, 1f);
            Assert.AreEqual(1f, model.Value, TOL, "capped at 1");
        }

        [Test]
        public void DoesNotBuildBelowTheSpeedRatio()
        {
            FlowModel model = new FlowModel();

            Run(model, 120, FlowModel.DefaultBuildSpeedRatio - 0.01f);
            Assert.AreEqual(0f, model.Value, TOL);
        }

        [Test]
        public void WaitsForTheDecayDelayThenDrains()
        {
            FlowModel model = new FlowModel();
            model.Add(1f);

            // 23 ticks is just under the 0.4 s delay.
            Run(model, 23, 0f);
            Assert.AreEqual(1f, model.Value, TOL);

            Run(model, 60, 0f);
            Assert.Less(model.Value, 1f);

            Run(model, 120, 0f);
            Assert.AreEqual(0f, model.Value, TOL, "floored at 0");
        }

        [Test]
        public void HoldingNeitherBuildsNorDrains()
        {
            FlowModel model = new FlowModel();
            model.Add(0.5f);

            Run(model, 120, 0f, true);
            Assert.AreEqual(0.5f, model.Value, TOL);

            Run(model, 120, 1f, true);
            Assert.AreEqual(0.5f, model.Value, TOL);
        }

        [Test]
        public void HoldingRestartsTheDecayDelay()
        {
            FlowModel model = new FlowModel();
            model.Add(1f);

            Run(model, 20, 0f);
            Run(model, 1, 0f, true);
            Run(model, 20, 0f);
            Assert.AreEqual(1f, model.Value, TOL);
        }

        [Test]
        public void OnlyAJumpSoonAfterLandingCountsAsAChain()
        {
            FlowModel model = new FlowModel();

            model.OnJumped(false);
            Assert.AreEqual(0f, model.Value, TOL, "never landed");

            model.OnLanded();
            Run(model, 8, 0f);
            model.OnJumped(false);
            Assert.AreEqual(FlowModel.DefaultChainJumpBonus, model.Value, TOL, "0.13 s after landing");

            model.OnLanded();
            Run(model, 10, 0f);
            model.OnJumped(false);
            Assert.AreEqual(FlowModel.DefaultChainJumpBonus, model.Value, TOL, "0.17 s is too late for a chain");
        }

        [Test]
        public void MovesAddTheirBonuses()
        {
            FlowModel model = new FlowModel();

            model.OnJumped(true);
            model.OnWallJumped();
            model.OnDashStarted();

            float expected = FlowModel.DefaultAirJumpBonus + FlowModel.DefaultWallJumpBonus + FlowModel.DefaultDashBonus;
            Assert.AreEqual(expected, model.Value, TOL);
        }

        [Test]
        public void ADashIntoAWallCostsFlow()
        {
            FlowModel model = new FlowModel();
            model.Add(0.5f);

            model.OnDashEnded(false);
            Assert.AreEqual(0.5f, model.Value, TOL);

            model.OnDashEnded(true);
            Assert.AreEqual(0.5f - FlowModel.DefaultWallBonkPenalty, model.Value, TOL);
        }

        [Test]
        public void ResetEmptiesTheMeterAndForgetsTheLanding()
        {
            FlowModel model = new FlowModel();
            model.Add(0.8f);
            model.OnLanded();

            model.Reset();
            model.OnJumped(false);

            Assert.AreEqual(0f, model.Value, TOL);
        }
    }
}
