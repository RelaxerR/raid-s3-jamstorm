using System.Collections;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Solo;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;

namespace SecondCatch.Tests
{
    public sealed class PortContractPanelTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator RenamingPortBuildingsPreservesContractAndDepartureClicks()
        {
            yield return StartNewGame();
            var panel = SceneComponent<PortTradePanel>();
            var buildings = Object.FindObjectsByType<PortBuilding>();
            var contracts = buildings.Single(building => building.Service == PortService.Contracts);
            // Отплытие только кликом по подписи «В рейс» (ГД 2026-12-09).
            var label = Object.FindAnyObjectByType<PortDepartureLabel>();
            Assert.IsNotNull(label, "Подпись «В рейс» должна быть кликабельной");
            contracts.name = "Renamed contract building";
            label.name = "Renamed departure label";

            using var input = new GameViewInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return ClickBuilding(contracts, mouse);
                Assert.IsTrue(panel.IsContractOpen);
                Click(ButtonIn(panel, "CloseContract"));
                Assert.IsFalse(panel.IsAnyServiceOpen);
                yield return new WaitForSeconds(0.5f);
                yield return ClickDepartureLabel(mouse);
                Assert.IsTrue(App.Session.AtSea);
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        [UnityTest]
        public IEnumerator CrewBuildingOpensTheCardWithoutSpendingCoins()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            session.Sell();
            long balance = session.Coins;
            var panel = SceneComponent<PortTradePanel>();
            var hall = Object.FindObjectsByType<PortBuilding>().Single(b => b.Service == PortService.Crew);
            using var input = new GameViewInputScope();
            var mouse = InputSystem.AddDevice<Mouse>();
            try
            {
                yield return ClickBuilding(hall, mouse);
                Assert.IsTrue(panel.IsCrewOpen);
                Assert.IsFalse(session.HasHelmsman);
                Assert.AreEqual(balance, session.Coins);
                Click(ButtonIn(panel, "CloseCrew"));
                Assert.IsFalse(panel.IsAnyServiceOpen);
            }
            finally { InputSystem.RemoveDevice(mouse); }
        }

        private static IEnumerator ClickBuilding(PortBuilding building, Mouse mouse)
        {
            Physics.SyncTransforms();
            var camera = SceneComponent<UnityEngine.Camera>();
            foreach (var collider in building.GetComponentsInChildren<Collider>())
            {
                Vector3 target = camera.WorldToScreenPoint(collider.bounds.center);
                if (target.z <= 0f || !camera.pixelRect.Contains(target)) continue;
                Ray ray = camera.ScreenPointToRay(target);
                if (!Physics.Raycast(ray, out var hit, 300f, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore)
                    || hit.collider.GetComponentInParent<PortBuilding>() != building) continue;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target });
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target }.WithButton(MouseButton.Left));
                yield return null;
                InputSystem.QueueStateEvent(mouse, new MouseState { position = target });
                yield return null;
                yield break;
            }
            Assert.Fail($"{building.Service} lacks a visible clickable collider");
        }

        private static IEnumerator ClickDepartureLabel(Mouse mouse)
        {
            Physics.SyncTransforms();
            var camera = SceneComponent<UnityEngine.Camera>();
            var label = Object.FindAnyObjectByType<PortDepartureLabel>();
            var collider = label.GetComponent<Collider>();
            Assert.IsNotNull(collider, "Departure label needs a collider");
            Vector3 target = camera.WorldToScreenPoint(collider.bounds.center);
            Assert.IsTrue(target.z > 0f && camera.pixelRect.Contains(target), "Departure label is off screen");
            InputSystem.QueueStateEvent(mouse, new MouseState { position = target });
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = target }.WithButton(MouseButton.Left));
            yield return null;
            InputSystem.QueueStateEvent(mouse, new MouseState { position = target });
            yield return null;
        }

        [UnityTest]
        public IEnumerator PortMasterAcceptsStoredNetCatchAfterReturningToPort()
        {
            yield return StartNewGame();
            var session = App.Session;
            var panel = SceneComponent<PortTradePanel>();
            panel.ShowContract();
            yield return null;
            var action = ButtonIn(panel, "ContractAction");
            var contractIcon = panel.GetComponentsInChildren<Image>().Single(image => image.name == "ContractFishIcon");
            Assert.AreEqual("icon_fish_azure", contractIcon.sprite.name);
            Assert.IsTrue(HasText(panel, $"{session.Contract.Reward} монет"));
            Click(action);
            Assert.IsTrue(HasText(panel, $"0/{FishContract.Target}"));
            Assert.IsFalse(action.interactable);

            Click(ButtonIn(panel, "CloseContract"));
            Assert.IsFalse(panel.IsAnyServiceOpen);
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var departure = boat.transform.position;
            yield return LandSchoolAndStoreFish(boat, Schools()[0], 10);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "Boat must clear the port");
            PlaceBoat(boat, departure);
            yield return WaitForPort();
            Assert.IsFalse(SceneComponent<PortZone>().ReadyToDock);

            panel = SceneComponent<PortTradePanel>();
            panel.ShowContract();
            yield return null;
            Assert.IsTrue(HasText(panel, $"{FishContract.Target}/{FishContract.Target}"));
            action = ButtonIn(panel, "ContractAction");
            Click(action);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(36, session.Coins);
            Assert.IsTrue(HasText(panel, "Янтарная рыба · 10 шт. · награда 60 монет"),
                "Сдача первого контракта открывает второй");
            Assert.IsTrue(HasText(panel, "Принять контракт"));
            Assert.IsTrue(action.interactable);
            Click(action);
            Click(ButtonIn(panel, "CloseContract"));
            Assert.IsTrue(App.Depart());
            yield return LandSchoolAndStoreFish(boat, Schools().Single(school => school.SchoolId == 102), 12);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "Second voyage must clear the port");
            PlaceBoat(boat, departure);
            yield return WaitForPort();
            panel.ShowContract();
            yield return null;
            Click(action);
            Assert.AreEqual(FishContractState.Available, session.Contract.State, "Второй контракт открывает крупную партию");
            Assert.AreEqual(2, session.Contract.Stage);
            Assert.AreEqual(96, session.Coins);
            // Порция янтаря 12 при контракте 10: запасные 2 рыбы остаются в бочке (ГД 2026-12-09).
            Assert.AreEqual(2, session.Cargo.Count);
        }
    }
}
