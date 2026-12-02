using NUnit.Framework;
using SecondCatch.Stations;
using SecondCatch.UI;
using UnityEngine.UI;
using UnityEngine;

namespace SecondCatch.Tests
{
    public sealed class SailStationTests : BoatTestFixture
    {
        [TestCase(133f, "A — поверните парус влево")]
        [TestCase(-133f, "D — поверните парус вправо")]
        public void SailHintIdentifiesTheControlThatRestoresForwardThrust(float angle, string expected)
        {
            var hint = Create("Hint").AddComponent<InteractionHintView>();
            var label = Create("HintText").AddComponent<Text>();
            Set(hint, "_label", label);
            Assert.IsTrue(Sail.TryEnter(Player));
            Deploy(SailPosition.Full);
            Set(Boat, "_minimumSailEfficiency", 0f);
            Boat.SetSailAngle(angle);
            Assert.That(Boat.SailForwardThrust, Is.Zero);
            hint.Render(Player);
            StringAssert.Contains(expected, label.text);
            Boat.SetSailAngle(0f);
            hint.Render(Player);
            Assert.Greater(Boat.SailForwardThrust, 0f);
            StringAssert.Contains("Ветер наполняет парус", label.text);
            Set(Wind, "_direction", Vector3.back);
            hint.Render(Player);
            StringAssert.Contains("Измените курс", label.text);
            Set(Wind, "_speed", 0f);
            hint.Render(Player);
            StringAssert.Contains("для гребли", label.text);
        }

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
        public void RotationAcceleratesThenDecaysAndAnglePersistsAfterExit()
        {
            Assert.IsTrue(Sail.TryEnter(Player));
            Sail.HandleInput(Vector2.right);
            Call(Sail, "Advance", 0.1f);
            float early = Sail.AngularVelocity;
            Call(Sail, "Advance", 0.1f);
            Assert.Greater(Sail.AngularVelocity, early);
            Player.ExitStation();
            float angle = Sail.Angle;
            float speed = Sail.AngularVelocity;
            Call(Sail, "Advance", 0.02f);
            Assert.That(Sail.AngularVelocity, Is.InRange(0.001f, speed - 0.001f));
            Assert.Greater(Sail.Angle, angle);
            for (int i = 0; i < 100; i++) Call(Sail, "Advance", 0.02f);
            angle = Sail.Angle;
            Call(Sail, "Advance", 1f);
            Assert.Greater(angle, 0f);
            Assert.AreEqual(angle, Sail.Angle);
        }
    }
}
