using NUnit.Framework;
using SecondCatch.Stations;
using SecondCatch.Boat;
using SecondCatch.Solo;
using UnityEngine;
using SecondCatch.UI;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    public sealed class HelmStationTests : BoatTestFixture
    {
        [TestCase(-1f)]
        [TestCase(0f)]
        [TestCase(1f)]
        public void AssignedHelmsmanKeepsThePlayersRudderAndRowsForward(float turn)
        {
            var session = new SoloGameSession();
            Assert.IsTrue(session.AcceptContract());
            session.Depart();
            for (int i = 0; i < 10; i++) session.CatchFish(FishCargo.AzureFish);
            session.Dock();
            Assert.IsTrue(session.DeliverContract());
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            session.Sell();
            session.CheatSetContracts(2);
            Assert.IsTrue(session.HireHelmsman());
            Assert.IsTrue(session.AssignHelmsman());
            session.Depart();
            Helm.BindSession(session);
            Assert.IsTrue(Helm.TryEnter(Player));
            Helm.SetSteering(turn);
            AdvanceSailing(0.35f);
            float angle = Helm.RudderAngle;
            Assert.AreEqual(turn, System.Math.Sign(angle));
            StringAssert.Contains("Иван сохранит угол руля", Helm.ExitHint);
            Player.ExitStation();
            Assert.IsTrue(Helm.CrewSteering);
            var heading = Boat.HullDirection;
            AdvanceSailing(3f);
            Assert.AreEqual(angle, Helm.RudderAngle, 0.0001f);
            Assert.AreEqual(1f, Boat.RowingInput, 0.0001f);
            Assert.Greater(Boat.LongitudinalSpeed, 0.1f);
            Assert.AreEqual(turn, System.Math.Sign(Vector3.SignedAngle(heading, Boat.HullDirection, Vector3.up)));

            Deploy(SailPosition.Full);
            Assert.IsFalse(Boat.RowingAvailable);
            Assert.AreEqual(0f, Boat.RowingThrust);
            Assert.IsTrue(Helm.TryEnter(Player));
            Assert.IsFalse(Helm.CrewSteering);
            AdvanceSailing(2f);
            Assert.AreEqual(0f, Helm.RudderAngle, 0.001f);
            Assert.AreEqual(0f, Helm.RowingInput, 0.001f);
        }

        [TestCase(-40f, 1)]
        [TestCase(40f, -1)]
        public void UnassignedRudderTurnsGraduallyTowardsWavesWithoutPropulsion(float x, int sign)
        {
            var session = new SoloGameSession();
            session.Depart();
            Helm.BindSession(session);
            Boat.transform.position = new Vector3(x, 0f, 0f);
            Set(Boat, "_waves", Create("Waves").AddComponent<WaveController>());
            Assert.IsTrue(Helm.TryEnter(Player));
            Player.ExitStation();
            Call(Helm, "Advance", 0.02f);
            Assert.AreEqual(sign, System.Math.Sign(Helm.RudderAngle));
            Assert.Less(Mathf.Abs(Helm.RudderAngle), 1f);
            AdvanceSailing(5f);
            Assert.Greater(sign * Helm.RudderAngle, 1f);
            Assert.AreEqual(0f, Boat.RowingInput);
        }

        private void AdvanceSailing(float seconds)
        {
            for (int i = 0; i < Mathf.RoundToInt(seconds / 0.02f); i++)
            {
                Call(Helm, "Advance", 0.02f);
                Call(Boat, "AdvanceMotion", 0.02f);
            }
        }

        [Test]
        public void GameplayHudShowsSailBlockingInStatusAndInteractionHint()
        {
            var status = Create("Status").AddComponent<BoatStatusPanel>();
            var statusText = Create("StatusText").AddComponent<Text>();
            Set(status, "_status", statusText);
            var hint = Create("Hint").AddComponent<InteractionHintView>();
            var hintText = Create("HintText").AddComponent<Text>();
            Set(hint, "_label", hintText);
            var hud = Create("Hud").AddComponent<GameplayHud>();
            Set(hud, "_boatStatus", status);
            Set(hud, "_interactionHint", hint);
            Assert.IsTrue(Helm.TryEnter(Player));
            Deploy(SailPosition.Full);
            hud.Bind(Boat, Player);
            StringAssert.Contains("Гребля недоступна: работает парус", statusText.text);
            StringAssert.Contains("Гребля недоступна: работает парус", hintText.text);
            Deploy(SailPosition.Folded);
            hud.Bind(Boat, Player);
            StringAssert.Contains("Гребля доступна", statusText.text);
            StringAssert.Contains("Гребля доступна", hintText.text);
        }

        [Test]
        public void RudderReturnsToCenterAfterInputStops()
        {
            Helm.SetActive(true);
            Helm.SetSteering(1f);
            Call(Helm, "Advance", 0.3f);
            float angle = Helm.RudderAngle;
            Assert.Greater(angle, 0f);
            Helm.SetSteering(0f);
            Call(Helm, "Advance", 0.01f);
            Assert.Less(System.Math.Abs(Helm.RudderAngle - angle), 1f);
            for (int i = 0; i < 200; i++) Call(Helm, "Advance", 0.02f);
            Assert.AreEqual(0f, Helm.RudderAngle, 0.001f);
        }

        [TestCase(1f)]
        [TestCase(-1f)]
        public void RowingSwingsOnlyTheExistingSternPaddle(float input)
        {
            Transform paddle = Create("BoatPaddle", Boat.transform).transform;
            paddle.localRotation = Quaternion.Euler(18f, 0f, 5f);
            Set(Helm, "_rudderVisual", paddle);
            Call(Helm, "Awake");
            Quaternion rest = paddle.localRotation;
            Vector3 restingDirection = Vector3.ProjectOnPlane(rest * Vector3.forward, Vector3.up);
            int children = Boat.transform.childCount;

            Helm.SetActive(true);
            Helm.SetRowing(input);
            float left = 0f;
            float right = 0f;
            for (int i = 0; i < 150; i++)
            {
                Call(Helm, "Advance", 0.02f);
                Vector3 direction = Vector3.ProjectOnPlane(paddle.localRotation * Vector3.forward, Vector3.up);
                float swing = Vector3.SignedAngle(restingDirection, direction, Vector3.up);
                left = Mathf.Min(left, swing);
                right = Mathf.Max(right, swing);
            }

            Assert.Less(left, -15f);
            Assert.Greater(right, 15f);
            Assert.AreEqual(0f, Helm.RudderAngle);
            Assert.AreEqual(children, Boat.transform.childCount);
            Helm.ResetMotion();
            Assert.Less(Quaternion.Angle(rest, paddle.localRotation), 0.1f);
        }

        [Test]
        public void ActiveSailBlocksRowingButAllowsSteering()
        {
            Deploy(SailPosition.Full);
            Helm.SetActive(true);
            Helm.HandleInput(new UnityEngine.Vector2(1f, 1f));
            Call(Helm, "Advance", 1.2f);
            Assert.IsFalse(Helm.RowingAvailable);
            Assert.AreEqual(0f, Boat.RowingThrust);
            Assert.Greater(Helm.RudderAngle, 0f);
            Assert.Greater(Boat.RowingInput, 0f);
        }
    }
}
