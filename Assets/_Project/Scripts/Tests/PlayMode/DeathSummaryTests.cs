using System.Collections;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Solo;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    /// <summary>#46: итог гибели блокирует рейс и возвращает в порт по подтверждению; штраф один раз.</summary>
    public sealed class DeathSummaryTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator DeathShowsSummaryBlocksVoyageAndReturnsToPortOnConfirm()
        {
            yield return StartNewGame();
            var session = App.Session;
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var voyage = SceneComponent<HomeShallowsController>();

            for (int i = 0; i < 20; i++) Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            Assert.AreEqual(20, session.Cargo.Count);
            Assert.IsFalse(voyage.IsDestroyed);

            boat.Health.TakeDamage(1000f);
            yield return WaitFor(() => voyage.IsDestroyed, "Boat did not register destruction");
            Assert.IsTrue(boat.IsRespawning, "Voyage input must be blocked while destroyed");
            Assert.AreEqual(10, voyage.LastCargoLost);
            Assert.IsFalse(session.AtSea);

            var summary = GameObject.Find("DeathSummary");
            Assert.NotNull(summary, "Death summary screen must be created");
            Assert.IsTrue(summary.activeInHierarchy, "Death summary must be visible");

            var button = GameObject.Find("ReturnToPortButton").GetComponent<Button>();
            button.onClick.Invoke();
            yield return WaitForScene(GameScenes.PORT);

            Assert.IsFalse(session.AtSea);
            Assert.AreEqual(18, session.Boat.Hp, "Boat returns with 30% HP");
            Assert.AreEqual(10, session.Cargo.Count, "Half the cargo is lost once");

            long revision = session.Revision;
            Assert.IsFalse(App.ReturnToPort(), "Repeated return must not reload or penalize again");
            Assert.AreEqual(revision, session.Revision);
            Assert.AreEqual(10, session.Cargo.Count);
            Assert.AreEqual(18, session.Boat.Hp);
        }
    }
}
