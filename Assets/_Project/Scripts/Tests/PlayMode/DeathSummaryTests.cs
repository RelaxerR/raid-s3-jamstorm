using System.Collections;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Solo;
using SecondCatch.Player;
using SecondCatch.Stations;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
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
            var berth = SceneComponent<BoatController>().transform.position;
            var session = App.Session;
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var voyage = SceneComponent<HomeShallowsController>();

            for (int i = 0; i < 20; i++) Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            Assert.AreEqual(20, session.Cargo.Count);
            Assert.IsFalse(voyage.IsDestroyed);

            PlaceBoat(boat, berth + Vector3.right * 50f);
            boat.Health.TakeDamage(1000f);
            yield return WaitFor(() => voyage.IsDestroyed, "Boat did not register destruction");
            Assert.IsTrue(boat.IsRespawning, "Voyage input must be blocked while destroyed");
            Assert.AreEqual(10, voyage.LastCargoLost);
            Assert.IsFalse(session.AtSea);

            Assert.IsFalse(App.Depart());
            Assert.IsFalse(session.CanSell);
            var summary = GameObject.Find("DeathSummary");
            Assert.NotNull(summary, "Death summary screen must be created");
            Assert.IsTrue(summary.activeInHierarchy, "Death summary must be visible");

            Assert.IsTrue(App.OpenMenu());
            yield return WaitForScene(GameScenes.MENU);
            Assert.IsTrue(App.ContinueGame());
            yield return WaitForScene(GameScenes.SEA);
            voyage = SceneComponent<HomeShallowsController>();
            boat = SceneComponent<BoatController>();
            Assert.IsTrue(voyage.IsDestroyed);
            Assert.AreEqual(10, voyage.LastCargoLost);
            Assert.NotNull(GameObject.Find("DeathSummary"));
            PlaceBoat(boat, berth + Vector3.right * 50f);

            var button = GameObject.Find("ReturnToPortButton").GetComponent<Button>();
            button.onClick.Invoke();
            yield return WaitForPort();

            Assert.IsFalse(session.AtSea);
            Assert.AreEqual(18, session.Boat.Hp, "Boat returns with 30% HP");
            Assert.AreEqual(10, session.Cargo.Count, "Half the cargo is lost once");

            long revision = session.Revision;
            Assert.IsFalse(App.ReturnToPort(), "Repeated return must not reload or penalize again");
            Assert.AreEqual(revision, session.Revision);
            Assert.AreEqual(10, session.Cargo.Count);
            Assert.AreEqual(18, session.Boat.Hp);
            Assert.IsFalse(voyage.IsDestroyed);
            Assert.AreEqual(berth, boat.transform.position);
            Assert.IsTrue(App.Depart());
            Assert.IsFalse(boat.IsRespawning);
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard,
                    new KeyboardState(Key.W));
                yield return WaitFor(() => boat.RowingInput > 0f && boat.LongitudinalSpeed > 0.05f,
                    "The helm must propel the recovered boat");
                Assert.Greater(Vector3.Dot(boat.transform.position - berth, boat.HullDirection), 0f);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        [UnityTest]
        public IEnumerator DockingStopsHullAndStowsNetWhilePortServiceIsOpen()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<PlayerController>();
            var net = SceneComponent<NetStation>();
            Vector3 berth = boat.transform.position;
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            yield return SetNetState(net, NetState.Deployed);
            boat.SetSailRaised(true);
            yield return WaitFor(() => boat.CurrentSpeed > 0.1f, "The boat must be moving before docking");
            var zone = SceneComponent<PortZone>();
            PlaceBoat(boat, boat.transform.position + Vector3.right * 15f);
            yield return WaitFor(() => zone.ReadyToDock && boat.CurrentSpeed > 0f, "Dock must be armed");
            boat.transform.rotation = Quaternion.Euler(0f, 145f, 0f);
            PlaceBoat(boat, berth + Vector3.forward * 3f);
            yield return WaitFor(() => zone.CanDock, "Return the moving boat to the berth");
            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                Assert.AreSame(net, player.ActiveStation, "Pressing E must not leave the net before docking");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return WaitFor(() => player.ActiveStation == null, "A short tap must still leave the station");
                Assert.IsTrue(App.Session.AtSea);
                PlacePlayer(player, boat.Helm);
                Assert.IsTrue(boat.Helm.TryEnter(player));
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                Assert.AreSame(boat.Helm, player.ActiveStation, "Holding E must retain the helm until docking");
                yield return WaitFor(() => SceneComponent<HomeShallowsController>().Docking, "Hold E to start the approach");
                Assert.IsFalse(App.PortMode);
                Assert.IsFalse(App.Depart());
                var approachStart = boat.transform.position;
                yield return WaitFor(() => Vector3.Distance(boat.transform.position, approachStart) > 0.1f,
                    "The hull should move along the approach");
                Assert.Greater(Vector3.Distance(boat.transform.position, berth), 0.05f);
                yield return WaitFor(() => App.PortMode, "Wait for the boat to settle between the piers");
                Assert.Less(Vector3.Distance(boat.transform.position, berth), 0.05f);
                Assert.Greater(Vector3.Dot(boat.HullDirection, Vector3.forward), 0.999f);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
            Assert.IsFalse(zone.ReadyToDock, "Docking resets readiness before another physics tick");
            var position = boat.transform.position;
            var rotation = boat.transform.rotation;
            SceneComponent<PortTradePanel>().Open();
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(position, boat.transform.position);
            Assert.AreEqual(rotation, boat.transform.rotation);
            Assert.AreEqual(0f, boat.CurrentSpeed);
            Assert.AreEqual(NetState.Stowed, net.State);
            Assert.IsNull(player.ActiveStation);
            Assert.IsTrue(App.Depart());
            Assert.AreEqual(NetState.Stowed, net.State);
        }
    }
}
