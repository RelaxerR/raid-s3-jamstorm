using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
using SecondCatch.Solo;
using SecondCatch.Stations;
using UnityEngine;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    /// <summary>Этап C: нанятый экипаж работает сам — сеть ловит, бочка собирает, гарпун бьёт.</summary>
    public sealed class CrewAutomationTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator NetAndBarrelCrewLandAndStoreTheCatch()
        {
            yield return StartNewGame();
            var session = App.Session;
            for (int i = 0; i < 4; i++) DeliverOne(session);
            Earn(session, 400);
            Assert.IsTrue(session.HireCrew("crew.petr"));
            Assert.IsTrue(session.AssignCrew("crew.petr", SoloGameSession.NET_ID));
            Assert.IsTrue(session.HireCrew(SoloGameSession.SAILOR_ID));
            Assert.IsTrue(session.AssignCrew(SoloGameSession.SAILOR_ID, SoloGameSession.BARREL_ID));
            yield return null;
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);

            var boat = SceneComponent<BoatController>();
            var net = SceneComponent<NetStation>();
            var player = SceneComponent<PlayerController>();
            yield return WaitFor(() => net.CrewActive, "Пётр не вышел на сеть");
            yield return WaitFor(() => net.State == NetState.Deployed, "Пётр не опустил сеть");

            FishSchool school = Schools().First(s => s.SchoolId == 1);
            PlaceBoat(boat, school.transform.position + Vector3.up);
            float deadline = Time.realtimeSinceStartup + 30f;
            while (session.Cargo.Count == 0)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, "Экипаж не поймал и не собрал улов");
                yield return null;
            }
            Assert.GreaterOrEqual(session.Cargo.Count, 1);
            Assert.IsNull(player.ActiveStation, "Игрок не участвовал в ловле");
        }

        [UnityTest]
        public IEnumerator HarpoonCrewHooksAndStowsTheCrimsonFish()
        {
            yield return StartNewGame();
            var session = App.Session;
            for (int i = 0; i < 3; i++) DeliverOne(session);
            Earn(session, 400);
            Assert.IsTrue(session.HireCrew("crew.foma"));
            Assert.IsTrue(session.AssignCrew("crew.foma", SoloGameSession.HARPOON_ID));
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);

            var boat = SceneComponent<BoatController>();
            var harpoon = SceneComponent<HarpoonStation>();
            var target = GameObject.Find("CrimsonFish");
            boat.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Vector3 position = target.transform.position - boat.transform.forward * 12f;
            position.y = boat.transform.position.y;
            PlaceBoat(boat, position);
            boat.Wind.SetWind(Vector3.forward, 0f, 1f);
            Assert.IsTrue(harpoon.CrewActive, "Фома не вышел на гарпун");

            float deadline = Time.realtimeSinceStartup + 40f;
            while (session.UniqueFishCount == 0)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"Фома не поймал багряную рыбу: {harpoon.Status}");
                yield return null;
            }
            Assert.AreEqual(1, session.UniqueFishCount);
            Assert.IsTrue(session.UniqueFishCaughtThisVoyage);
        }

        private static void DeliverOne(SoloGameSession session)
        {
            Assert.IsTrue(session.AcceptContract());
            FishContract contract = session.Contract;
            session.Depart();
            if (contract.Kind == ContractKind.Unique) Assert.IsTrue(session.TryStowUniqueFish());
            else for (int i = 0; i < contract.TargetCount; i++) session.CatchFish(contract.FishId);
            session.Dock();
            Assert.IsTrue(session.DeliverContract());
        }

        private static void Earn(SoloGameSession session, long target)
        {
            int school = 1;
            while (session.Coins < target)
            {
                session.Depart();
                session.CatchSchool(school++, 100);
                session.Dock();
                Assert.IsTrue(session.Sell());
            }
        }
    }
}
