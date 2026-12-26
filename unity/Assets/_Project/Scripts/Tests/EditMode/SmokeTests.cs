using NUnit.Framework;
using InkBlade.Core;

namespace InkBlade.Tests.EditMode
{
    [TestFixture]
    public class SmokeTests
    {
        [Test]
        public void CombatClock_UsesFixed60HzStep()
        {
            Assert.AreEqual(60, GameBootstrapMarker.CombatLogicHz);
            Assert.AreEqual(1f / 60f, GameBootstrapMarker.CombatFixedDeltaTime, 1e-6f);
        }

        [Test]
        public void BootstrapMarker_ExposesExpectedStage0Constants()
        {
            Assert.AreEqual("InkBlade", GameBootstrapMarker.ProjectName);
            Assert.AreEqual(9, GameBootstrapMarker.InputBufferFrames);
            Assert.AreEqual(12, GameBootstrapMarker.IaiHoldThresholdFrames);
            Assert.AreEqual(10, GameBootstrapMarker.DeflectWindowFrames);
        }
    }
}
