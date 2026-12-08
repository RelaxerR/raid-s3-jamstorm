using NUnit.Framework;
using SecondCatch.Stations;
using SecondCatch.UI;
using UnityEngine.UI;
using UnityEngine;

namespace SecondCatch.Tests
{
    public sealed class SailStationTests : BoatTestFixture
    {
        [TestCase(SailPosition.Folded, 0f)]
        [TestCase(SailPosition.Partial, 0.5f)]
        [TestCase(SailPosition.Full, 1f)]
        public void ThreePositionsControlDeployment(SailPosition position, float deployment)
        {
            Deploy(position);
            Assert.AreEqual(position, Sail.Position);
            Assert.AreEqual(deployment, Sail.Deployment, 0.001f);
        }

        [Test]
        public void AutoTrimRotatesSailToCatchQuarteringWind()
        {
            Assert.IsTrue(Sail.TryEnter(Player));
            Deploy(SailPosition.Full);
            Set(Boat, "_minimumSailEfficiency", 0f);
            Set(Wind, "_direction", Quaternion.AngleAxis(108f, Vector3.up) * Vector3.forward);
            for (int i = 0; i < 200; i++) Call(Sail, "Advance", 0.05f);
            Assert.Greater(Boat.SailForwardThrust, 0f);
        }

        [Test]
        public void HeadwindHasNoTrimAndHintSaysChangeCourse()
        {
            var hint = Create("Hint").AddComponent<InteractionHintView>();
            var label = Create("HintText").AddComponent<Text>();
            Set(hint, "_label", label);
            Assert.IsTrue(Sail.TryEnter(Player));
            Deploy(SailPosition.Full);
            Set(Wind, "_direction", Vector3.back);
            for (int i = 0; i < 60; i++) Call(Sail, "Advance", 0.05f);
            hint.Render(Player);
            StringAssert.Contains("Измените курс", label.text);
        }

        [Test]
        public void ManualRotationRemovedAndAutoTrimHoldsAngle()
        {
            Assert.IsTrue(Sail.TryEnter(Player));
            Deploy(SailPosition.Full);
            Set(Wind, "_direction", Quaternion.AngleAxis(60f, Vector3.up) * Vector3.forward);
            for (int i = 0; i < 200; i++) Call(Sail, "Advance", 0.05f);
            float angle = Sail.Angle;
            Sail.HandleInput(Vector2.right);
            Call(Sail, "Advance", 0.05f);
            Assert.AreEqual(angle, Sail.Angle, 0.5f);
        }
    }
}
