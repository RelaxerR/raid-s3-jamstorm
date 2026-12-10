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
            for (int i = 0; i < 5; i++) DeliverOne(session);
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
        public IEnumerator AssignedHarpoonCrewCannotShootBeforeTheHarpoonIsPurchased()
        {
            yield return StartNewGame();
            var session = App.Session;
            DeliverOne(session);
            Earn(session, 200);
            Assert.IsFalse(session.HarpoonOwned);
            Assert.IsFalse(session.CanHireCrew("crew.foma"), "Фома не наймается без купленного гарпуна");
            // Назначение в обход гейта читом: станция всё равно не должна стрелять без гарпуна.
            session.CheatHireAll();
            yield return DepartWithFomaNearFish(session);
            var harpoon = SceneComponent<HarpoonStation>();
            Assert.IsFalse(harpoon.CrewActive);
            var trace = harpoon.GetComponent<LineRenderer>();
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                Assert.IsFalse(trace.enabled, "The crew fired an unpurchased harpoon");
                yield return null;
            }
            Assert.AreEqual(0, session.UniqueFishCount);
        }

        [UnityTest]
        public IEnumerator HarpoonCrewHooksAndStowsASecondCrimsonFishInTheSameVoyage()
        {
            yield return StartNewGame();
            var session = App.Session;
            for (int i = 0; i < 6; i++) DeliverOne(session);
            Earn(session, 400);
            Assert.IsTrue(session.BuyHarpoon());
            session.CheatSetShipTier(1);
            yield return DepartWithFomaNearFish(session);
            var harpoon = SceneComponent<HarpoonStation>();
            Assert.IsTrue(harpoon.CrewActive, "Фома не вышел на гарпун");
            Assert.IsTrue(session.TryStowUniqueFish(), "Fill the first slot before the crew lands its catch");

            float deadline = Time.realtimeSinceStartup + 40f;
            while (session.UniqueFishCount < 2)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"Фома не поймал багряную рыбу: {harpoon.Status}");
                yield return null;
            }
            Assert.AreEqual(2, session.UniqueFishCount);
            Assert.IsTrue(session.UniqueFishFull);
            Assert.IsFalse(harpoon.Secured);
        }

        [UnityTest]
        public IEnumerator HarpoonCrewWaitsForClearWaterAndStopsWhenTrophyStorageIsFull()
        {
            yield return StartNewGame();
            var session = App.Session;
            for (int i = 0; i < 6; i++) DeliverOne(session);
            Earn(session, 400);
            Assert.IsTrue(session.BuyHarpoon());
            var harpoon = SceneComponent<HarpoonStation>();
            harpoon.enabled = false;
            yield return DepartWithFomaNearFish(session);

            Vector3 target = harpoon.FishTarget.position;
            Vector3 path = target - harpoon.Muzzle;
            GameObject wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
            wall.transform.SetPositionAndRotation(Vector3.Lerp(harpoon.Muzzle, target, 0.5f),
                Quaternion.LookRotation(path));
            wall.transform.localScale = new Vector3(7f, 8f, 1f);
            Physics.SyncTransforms();
            Assert.IsTrue(wall.GetComponent<Collider>().Raycast(new Ray(harpoon.Muzzle, path), out _, path.magnitude));
            harpoon.enabled = true;
            var trace = harpoon.GetComponent<LineRenderer>();
            float until = Time.time + 1f;
            while (Time.time < until)
            {
                Assert.IsFalse(trace.enabled, "Foma must hold fire with a solid obstacle in the line of sight.");
                yield return null;
            }

            Object.Destroy(wall);
            yield return WaitFor(() => harpoon.TakingLine || harpoon.Fighting, "Foma did not fire once the way was clear.");
            float deadline = Time.realtimeSinceStartup + 40f;
            while (!session.UniqueFishFull)
            {
                Assert.Less(Time.realtimeSinceStartup, deadline, $"Foma did not load the trophy: {harpoon.Status}");
                yield return null;
            }

            until = Time.time + 3f;
            while (Time.time < until)
            {
                Assert.IsFalse(trace.enabled, "Foma must not fire again when the trophy slot is full.");
                yield return null;
            }
        }

        [UnityTest]
        public IEnumerator AssignedHelmsmanUsesTheDeliveredAnimatedCrewModel()
        {
            yield return StartNewGame();
            var session = App.Session;
            DeliverOne(session);
            DeliverOne(session);
            Earn(session, 100);
            Assert.IsTrue(session.HireHelmsman());
            Assert.IsTrue(session.AssignHelmsman());
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);

            var deck = SceneComponent<CrewOnDeck>();
            yield return WaitFor(() => deck.transform.Find(SoloGameSession.HELMSMAN_ID) != null,
                "The assigned helmsman is absent from the deck.");
            var crew = deck.transform.Find(SoloGameSession.HELMSMAN_ID);
            var animator = crew.GetComponentInChildren<Animator>();
            Assert.IsTrue(animator.isHuman);
            Assert.IsNotNull(animator.runtimeAnimatorController);
            Assert.IsNotNull(crew.GetComponentInChildren<SkinnedMeshRenderer>().sharedMaterial.mainTexture);
            Assert.That(crew.localPosition.z, Is.LessThan(-1f));
        }

        private static IEnumerator DepartWithFomaNearFish(SoloGameSession session)
        {
            if (!session.IsHired("crew.foma"))
            {
                Assert.IsTrue(session.HireCrew("crew.foma"));
                Assert.IsTrue(session.AssignCrew("crew.foma", SoloGameSession.HARPOON_ID));
            }
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);

            var boat = SceneComponent<BoatController>();
            var target = GameObject.Find("CrimsonFish");
            boat.transform.rotation = Quaternion.LookRotation(Vector3.back);
            Vector3 position = target.transform.position - boat.transform.forward * 12f;
            position.y = boat.transform.position.y;
            PlaceBoat(boat, position);
            boat.Wind.SetWind(Vector3.forward, 0f, 1f);
            var harpoon = SceneComponent<HarpoonStation>();
            Assert.Less(Vector3.Distance(harpoon.Muzzle, target.transform.position), 20f);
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
