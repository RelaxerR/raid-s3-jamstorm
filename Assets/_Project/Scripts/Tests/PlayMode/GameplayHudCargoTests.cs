using System.Collections;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.Fishing;
using SecondCatch.Player;
using SecondCatch.Solo;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.TestTools;
using UnityEngine.UI;

namespace SecondCatch.Tests
{
    public sealed class GameplayHudCargoTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator BoatStatusShowsCrewTimersAndSurvivesCollapse()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var panel = SceneComponent<BoatStatusPanel>();
            var status = panel.transform.Find("StatusText").GetComponent<Text>();
            long now = 1_700_000_000;
            var session = new SoloGameSession(() => now);
            session.CheatSetContracts(2);
            session.CheatCoins(400);
            Assert.IsTrue(session.HireHelmsman());
            now += 600;
            Assert.IsTrue(session.HireCrew("crew.anna"));
            Assert.IsTrue(session.Depart());
            now += SoloGameSession.CrewHireSeconds - 600;
            panel.Render(SceneComponent<BoatController>(), session);
            Canvas.ForceUpdateCanvases();
            Assert.Greater(status.rectTransform.rect.width, 0f);
            Assert.GreaterOrEqual(status.rectTransform.rect.height + 1f, status.preferredHeight);
            StringAssert.Contains("Иван · до конца рейса", status.text);
            StringAssert.Contains("Анна · 10:00", status.text);
            Click(panel.GetComponent<Button>());
            panel.Render(SceneComponent<BoatController>(), session);
            Assert.IsFalse(status.gameObject.activeSelf);
            Click(panel.GetComponent<Button>());
            panel.Render(SceneComponent<BoatController>(), session);
            Assert.IsTrue(status.gameObject.activeSelf);
        }

        [UnityTest]
        public IEnumerator HudShowsInitialCapacityAndRefreshesAfterCollection()
        {
            yield return StartNewGame();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var cargo = CargoLabel();
            Assert.IsTrue(cargo.gameObject.activeInHierarchy);
            Assert.AreEqual("Улов · Бочка 1 0/100 · пусто\nТуша 0/1\nКонтракт: Лазурная ×10 — примите в порту", cargo.text);
            var school = Schools()[0];
            yield return LandSchoolAndStoreFish(SceneComponent<BoatController>(), school, 10);
            yield return WaitFor(() => cargo.text.Contains("Бочка 1 10/100 · Лазурная"), "The cargo indicator did not refresh");
            Assert.AreEqual(10, App.Session.Cargo.Count);
        }

        [UnityTest]
        public IEnumerator FullBarrelsCarcassAndWoodFitWithoutOverlap()
        {
            yield return StartNewGame();

            var session = App.Session;
            session.CheatAddSecondBarrel();
            Assert.IsTrue(session.Depart());
            for (int i = 0; i < 5; i++) Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            Assert.IsTrue(session.Dock());
            Assert.IsTrue(session.Sell());
            Assert.IsTrue(session.BuyWood());

            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            for (int i = 0; i < session.Cargo.First.Capacity; i++)
            {
                Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
                Assert.IsTrue(session.CatchFish(FishCargo.AmberFish));
            }
            Assert.IsTrue(session.TryStowUniqueFish());
            yield return null;

            Text cargo = CargoLabel();
            Text wood = GameObject.Find("WoodIndicator").GetComponentInChildren<Text>();
            Assert.AreEqual("Улов · Бочка 1 100/100 · Лазурная\nБочка 2 100/100 · Янтарная\nТуша 1/1\nКонтракт: Лазурная ×10 — примите в порту", cargo.text);
            Assert.AreEqual("Древесина: 1", wood.text);
            Text scales = GameObject.Find("ScalesPlate").GetComponent<Text>();
            Assert.AreEqual("Чешуя: 0", scales.text);

            Canvas.ForceUpdateCanvases();
            Assert.That(cargo.preferredHeight, Is.LessThanOrEqualTo(cargo.rectTransform.rect.height));
            Assert.That(wood.preferredHeight, Is.LessThanOrEqualTo(wood.rectTransform.rect.height));
            var parent = cargo.transform.parent.parent;
            Bounds cargoBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, cargo.transform.parent);
            Bounds woodBounds = RectTransformUtility.CalculateRelativeRectTransformBounds(parent, wood.transform.parent);
            Assert.Less(woodBounds.max.y, cargoBounds.min.y);

            float originalHeight = wood.rectTransform.rect.height;
            wood.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Horizontal, 85f);
            yield return WaitFor(() => wood.rectTransform.rect.height > originalHeight,
                "The resource row did not grow after its width changed");
            Assert.LessOrEqual(wood.preferredHeight, wood.rectTransform.rect.height);
        }

        [UnityTest]
        public IEnumerator VoyageHudShowsCompletedContractsAndCurrentDockingCommand()
        {
            yield return StartNewGame();
            App.Session.ApplySave(new SessionSave
            {
                saveVersion = 1,
                contractsDelivered = FishContract.StageCount,
                contractStage = FishContract.StageCount - 1,
                contractState = (int)FishContractState.Closed,
            });
            Assert.IsTrue(App.Depart());

            var map = (RectTransform)SceneComponent<MinimapView>().transform;
            var hud = (RectTransform)map.Find("VoyageHudPanels");
            var actual = RectTransformUtility.CalculateRelativeRectTransformBounds(map, hud);
            Assert.Less(actual.max.y, map.rect.yMin, "The route panel must stay below the minimap at every resolution");
            Assert.AreEqual(map.rect.xMax, actual.max.x, 0.1f);
            var contract = hud.Find("Contract").GetComponent<Text>();
            var hints = hud.Find("Hints").GetComponent<Text>();
            var boat = SceneComponent<BoatController>();
            var zone = SceneComponent<PortZone>();
            Vector3 berth = boat.transform.position;

            yield return WaitFor(() => zone.CanDock && hints.text == "Удержание E — пришвартоваться",
                "Expected the docking command without first leaving the berth");
            StringAssert.StartsWith("Все контракты выполнены", contract.text);
            Assert.LessOrEqual(contract.preferredHeight, contract.rectTransform.rect.height);
            Assert.LessOrEqual(hints.preferredHeight, hints.rectTransform.rect.height);

            PlaceBoat(boat, berth + zone.SeaDirection * 12f);
            yield return WaitFor(() => !zone.CanDock && hints.text == "Подойдите к главному пирсу со стороны моря",
                "Expected the current approach hint after leaving the berth");
        }

        [UnityTest]
        public IEnumerator MapDrawsTheMovingBoatAboveSchoolsAndSizesTheCurrentHint()
        {
            yield return StartNewGame();
            var departureSign = SceneComponent<PortDepartureLabel>();
            Assert.IsTrue(departureSign.GetComponent<Collider>().enabled);
            Assert.IsTrue(App.Depart());
            Assert.IsFalse(departureSign.gameObject.activeInHierarchy);
            yield return WaitForScene(GameScenes.SEA);
            var marker = (RectTransform)GameObject.Find("BoatMarker").transform;
            var arrow = marker.Find("Arrow").GetComponent<Image>();
            Assert.IsTrue(arrow.isActiveAndEnabled && arrow.sprite != null);
            var dots = marker.parent.Find("SchoolMarkers");
            Assert.Less(dots.GetSiblingIndex(), marker.GetSiblingIndex());
            var boat = SceneComponent<BoatController>();
            Vector2 start = marker.anchoredPosition;
            boat.transform.rotation = Quaternion.Euler(0, 90, 0);
            PlaceBoat(boat, boat.transform.position + Vector3.right * 10f);
            yield return WaitFor(() => marker.anchoredPosition.x > start.x, "Map did not track the boat");
            Assert.Less(Mathf.Abs(Mathf.DeltaAngle(marker.localEulerAngles.z, -boat.transform.eulerAngles.y)), 1f);

            var panel = SceneComponent<InteractionHintView>();
            var label = panel.GetComponentInChildren<Text>();
            panel.Render(null);
            Assert.AreEqual(label.preferredHeight + 16f, ((RectTransform)panel.transform).rect.height, 0.1f);
            var player = SceneComponent<PlayerController>();
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            panel.Render(player);
            StringAssert.Contains("A/D — руль", label.text);
            var panelRect = (RectTransform)panel.transform;
            Assert.AreEqual(panelRect.rect.width - 16f, label.rectTransform.rect.width, 0.1f);
            Assert.GreaterOrEqual(label.rectTransform.rect.height + 0.1f, label.preferredHeight);
            var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(panelRect, label.rectTransform);
            Assert.IsTrue(panelRect.rect.Contains(bounds.min) && panelRect.rect.Contains(bounds.max));
            Assert.AreEqual(label.preferredHeight + 16f, ((RectTransform)panel.transform).rect.height, 0.1f);
            Assert.IsTrue(App.ReturnToPort());
            yield return WaitForPort();
            Assert.IsTrue(departureSign.gameObject.activeInHierarchy);
        }

        [UnityTest]
        public IEnumerator HoldingENearBarrelReleasesOnlyThatBarrel()
        {
            yield return StartNewGame();
            App.Session.CheatAddSecondBarrel();
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var session = App.Session;
            Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            Assert.IsTrue(session.CatchFish(FishCargo.AmberFish));
            var player = SceneComponent<PlayerController>();
            var first = player.Boat.transform.Find("Barrel1").GetComponent<CargoHold>();
            var position = first.transform.localPosition;
            position.y = player.transform.localPosition.y;
            player.transform.localPosition = position;
            Vector3 berth = player.Boat.transform.position;
            var zone = SceneComponent<PortZone>();
            yield return WaitFor(() => zone.InBerth, "Expected to depart inside the berth");
            Assert.IsNull(player.GetAvailableBarrel(), "Cargo is protected even before docking is armed");
            PlaceBoat(player.Boat, berth + Vector3.forward * 12f);
            yield return WaitFor(() => zone.ReadyToDock, "Boat must leave the berth");
            Assert.AreSame(first, player.GetAvailableBarrel());

            using var input = new GameViewInputScope();
            var keyboard = InputSystem.AddDevice<Keyboard>();
            try
            {
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return null;
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.AreEqual(1, session.Cargo.First.Count, "A tap should not release the barrel");

                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return WaitFor(() => session.Cargo.First.Count == 0, "Hold E did not empty the first barrel");
                Assert.IsNull(session.Cargo.First.FishId);
                Assert.AreEqual(1, session.Cargo.Second.Count);
                yield return WaitFor(() => CargoLabel().text.Contains("Бочка 2 1/100 · Янтарная"),
                    "HUD did not retain the second barrel after release");
                InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                yield return null;
                Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
                PlaceBoat(player.Boat, berth);
                yield return WaitFor(() => zone.CanDock, "Expected a return to the armed berth");
                Assert.IsNull(player.GetAvailableBarrel());
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.E));
                yield return WaitFor(() => App.PortMode, "Holding E at a loaded barrel must dock");
                Assert.AreEqual(1, session.Cargo.First.Count);
                Assert.AreEqual(1, session.Cargo.Second.Count);
            }
            finally { InputSystem.RemoveDevice(keyboard); }
        }

        [UnityTest]
        public IEnumerator SeaSceneOpensWithoutSessionAndHidesCargo()
        {
            if (App != null)
            {
                Object.Destroy(App.gameObject);
                yield return null;
            }
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.SEA));
            yield return null;
            Assert.IsNull(App);
            Assert.IsNull(SceneComponent<HomeShallowsController>().Session);
            Assert.IsFalse(CargoLabel().gameObject.activeInHierarchy);
        }
    }
}
