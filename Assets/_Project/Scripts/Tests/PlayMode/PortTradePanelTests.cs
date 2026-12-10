using System.Collections;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UI;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    public sealed class PortTradePanelTests : VoyageTestFixture
    {
        [UnityTest]
        public IEnumerator PortCrewCardAssignsIvanAndHelmReturnsToHimAtSea()
        {
            yield return StartNewGame();
            var session = App.Session;
            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            Assert.IsFalse(ButtonIn(panel, "CrewAction").gameObject.activeInHierarchy);
            panel.Close();
            panel.ShowCrew();
            var crew = ButtonIn(panel, "CrewAction");
            Assert.IsFalse(crew.interactable);
            Assert.IsTrue(HasText(panel, "Сохраняет угол руля и гребёт вперёд"));
            Assert.IsTrue(session.AcceptContract());
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            Assert.IsTrue(session.DeliverContract());
            session.Sell();
            session.CheatSetContracts(2);
            yield return null;
            Click(crew);
            Assert.AreEqual(56, session.Coins);
            Assert.IsTrue(HasText(panel, "Назначить на руль"));
            Click(crew);
            Assert.IsTrue(HasText(panel, "Иван на руле"));
            Assert.IsFalse(crew.interactable);
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var player = SceneComponent<SecondCatch.Player.PlayerController>();
            Assert.IsTrue(boat.Helm.CrewSteering);
            PlacePlayer(player, boat.Helm);
            Assert.IsTrue(boat.Helm.TryEnter(player));
            Assert.IsFalse(boat.Helm.CrewSteering);
            player.ExitStation();
            var net = SceneComponent<SecondCatch.Stations.NetStation>();
            PlacePlayer(player, net);
            Assert.IsTrue(net.TryEnter(player));
            Assert.IsTrue(boat.Helm.CrewSteering);
            Assert.IsTrue(App.ReturnToPort());
            yield return WaitForPort();
            panel = SceneComponent<PortTradePanel>();
            panel.ShowCrew();
            Assert.IsTrue(HasText(panel, "Иван на руле"));
            Assert.IsFalse(ButtonIn(panel, "CrewAction").interactable);
            Assert.AreEqual(56, session.Coins);
        }

        [UnityTest]
        public IEnumerator ContinueMigratesPaidV2CrewAndStoresTheirDeadlineOnFirstLoad()
        {
            yield return StartNewGame();
            var legacy = new SessionSave
            {
                saveVersion = 2, contractsDelivered = 2, coins = 17,
                portCrew = new[] { new CrewReservation { id = SoloGameSession.HELMSMAN_ID, assigned = true } },
            };
            System.IO.File.WriteAllText(SaveSystem.SavePath, JsonUtility.ToJson(legacy));
            long before = System.DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            Assert.IsTrue(App.ContinueSaved());
            yield return WaitForPort();
            Assert.IsTrue(App.Session.HelmsmanAssigned);
            var migrated = SaveSystem.Load();
            Assert.AreEqual(3, migrated.saveVersion);
            Assert.AreEqual(17, migrated.coins);
            long expiry = migrated.portCrew.Single().expiresAtUtc;
            Assert.That(expiry, Is.InRange(before + SoloGameSession.CrewHireSeconds,
                System.DateTimeOffset.UtcNow.ToUnixTimeSeconds() + SoloGameSession.CrewHireSeconds));
            Assert.IsTrue(App.ContinueSaved());
            yield return WaitForPort();
            Assert.AreEqual(expiry, App.Session.ToSave().portCrew.Single().expiresAtUtc);
        }

        [UnityTest]
        public IEnumerator TavernRowsStayInsideTheListAndTheLastHireIsClickableAfterScrolling()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.CheatMaxUpgrades();
            session.CheatCoins(1000);
            var panel = SceneComponent<PortTradePanel>();
            panel.ShowCrew();
            yield return null;
            var scroll = panel.GetComponentInChildren<ScrollRect>();
            Canvas.ForceUpdateCanvases();
            foreach (var member in CrewRoster.All.Where(member => member.Id != SoloGameSession.HELMSMAN_ID))
            {
                var button = ButtonIn(panel, "Hire_" + member.Id);
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.content, button.transform);
                Assert.GreaterOrEqual(bounds.min.y, scroll.content.rect.yMin - 0.1f, member.Name);
                Assert.LessOrEqual(bounds.max.y, scroll.content.rect.yMax + 0.1f, member.Name);
            }

            scroll.verticalNormalizedPosition = 0f;
            yield return null;
            var boatswain = ButtonIn(panel, "Hire_crew.luka");
            var visible = RectTransformUtility.CalculateRelativeRectTransformBounds(scroll.viewport, boatswain.transform);
            Assert.GreaterOrEqual(visible.min.y, scroll.viewport.rect.yMin - 0.1f);
            Assert.LessOrEqual(visible.max.y, scroll.viewport.rect.yMax + 0.1f);
            Click(boatswain);
            Assert.IsTrue(session.IsHired("crew.luka"));
            Click(boatswain);
            Assert.AreEqual("crew.luka", session.CrewAt(SoloGameSession.REPAIR_ID));
        }

        [UnityTest]
        public IEnumerator SellingPredatorKeepsTheActiveContractsFish()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.ApplySave(new SessionSave
            {
                saveVersion = 1, contractState = (int)FishContractState.Active,
                b0id = FishCargo.AzureFish, b0 = FishContract.Target,
                b1id = FishCargo.PredatorFish, b1 = 3,
            });
            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            var predator = ButtonIn(panel, "SellPredator");
            Assert.AreEqual("Зубатка", predator.GetComponentInChildren<Text>().text);
            Assert.IsTrue(session.CanDeliverContract);
            Click(predator);

            Assert.AreEqual(3 * SoloGameSession.PREDATOR_FISH_PRICE, session.Coins);
            Assert.IsNull(session.Cargo.FindBarrel(FishCargo.PredatorFish));
            Assert.AreEqual(FishContract.Target, session.ContractProgress);
            Assert.IsTrue(session.CanDeliverContract);
            Assert.IsFalse(predator.interactable);
            Assert.IsTrue(ButtonIn(panel, "SellFish").interactable);
        }

        [UnityTest]
        public IEnumerator BulkSaleAndContractDeliveryPersistBeforeLeavingThePort()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.ApplySave(new SessionSave
            {
                saveVersion = 1, b0id = FishCargo.AzureFish, b0 = 12,
                b1id = FishCargo.PredatorFish, b1 = 2,
            });
            var port = SceneComponent<HomePortController>();
            Assert.IsTrue(port.AcceptContract());
            Assert.AreEqual((int)FishContractState.Active, SaveSystem.Load().contractState);
            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Click(ButtonIn(panel, "SellAll"));
            Assert.IsFalse(ButtonIn(panel, "SellAll").interactable);
            var savedSale = SaveSystem.Load();
            Assert.AreEqual(FishContract.Target, savedSale.b0);
            Assert.AreEqual(0, savedSale.b1);
            Assert.AreEqual(30, savedSale.coins);
            Assert.IsTrue(port.DeliverContract());
            var savedDelivery = SaveSystem.Load();
            Assert.AreEqual(66, savedDelivery.coins);
            Assert.AreEqual(0, savedDelivery.b0);
            Assert.AreEqual(1, savedDelivery.contractsDelivered);
            Assert.AreEqual((int)FishContractState.Available, savedDelivery.contractState);
        }

        [UnityTest]
        public IEnumerator AnnaShowsTheContractLockThenHiresOnceAndAssignsAlongsideIvan()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.CheatCoins(230);
            var panel = SceneComponent<PortTradePanel>();
            panel.ShowCrew();
            yield return null;
            var anna = ButtonIn(panel, "Hire_crew.anna");
            var label = anna.GetComponentInChildren<Text>();
            Assert.IsFalse(anna.interactable);
            StringAssert.Contains("Нужен контракт 1", label.text);
            ExecuteEvents.Execute(anna.gameObject, new PointerEventData(EventSystem.current), ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(230, session.Coins);
            session.CheatSetContracts(2);
            yield return null;
            var ivan = ButtonIn(panel, "CrewAction");
            Click(ivan);
            Click(ivan);
            StringAssert.Contains("нанять · 130 монет", label.text);
            Click(anna);
            StringAssert.Contains("назначить", label.text);
            var restored = new SoloGameSession();
            restored.ApplySave(SaveSystem.Load());
            Assert.AreEqual(0, restored.Coins);
            Assert.IsTrue(restored.HelmsmanAssigned);
            Assert.IsTrue(restored.CanAssignCrew("crew.anna", SoloGameSession.SAIL_ID));
            Click(anna);
            StringAssert.Contains("в экипаже", label.text);
            Assert.IsFalse(anna.interactable);
            restored.ApplySave(SaveSystem.Load());
            Assert.AreEqual("crew.anna", restored.CrewAt(SoloGameSession.SAIL_ID));
            Assert.AreEqual(0, restored.Coins);
        }

        [UnityTest]
        public IEnumerator AllFiveSaleButtonsAndTheirLabelsFitInsideTheShop()
        {
            yield return StartNewGame();
            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Canvas.ForceUpdateCanvases();

            var body = (RectTransform)ButtonIn(panel, "SellFish").transform.parent;
            var resources = RectTransformUtility.CalculateRelativeRectTransformBounds(body, body.Find("Wood"));
            float previousRight = body.rect.xMin;
            var labels = new[] { "Лазурная", "Янтарная", "Зубатка", "Багряная", "Продать всё" };
            var buttons = new[] { "SellFish", "SellAmber", "SellPredator", "SellUnique", "SellAll" };
            for (int i = 0; i < buttons.Length; i++)
            {
                var button = ButtonIn(panel, buttons[i]);
                Assert.IsTrue(button.gameObject.activeInHierarchy, button.name);
                var bounds = RectTransformUtility.CalculateRelativeRectTransformBounds(body, button.transform);
                Assert.GreaterOrEqual(bounds.min.x, previousRight, button.name);
                Assert.LessOrEqual(bounds.max.x, body.rect.xMax, button.name);
                Assert.Less(bounds.max.y, resources.min.y, button.name);
                previousRight = bounds.max.x;

                var label = button.GetComponentInChildren<Text>();
                Assert.AreEqual(labels[i], label.text);
                Assert.LessOrEqual(label.preferredWidth, label.rectTransform.rect.width, button.name);
                Assert.LessOrEqual(label.preferredHeight, label.rectTransform.rect.height, button.name);
            }
            var predator = ButtonIn(panel, "SellPredator");
            var icon = predator.transform.Find("SellAmberIcon").GetComponent<Image>();
            Assert.NotNull(icon.sprite);
            Assert.AreEqual("icon_fish_predator", icon.sprite.name);
        }

        [UnityTest]
        public IEnumerator PortButtonsReflectSessionAcrossSalePurchaseAndNewVoyage()
        {
            yield return StartNewGame();
            var session = App.Session;
            var port = SceneComponent<HomePortController>();
            Assert.AreSame(session, port.Session);
            var eventSystem = SceneComponent<InputSystemUIInputModule>();
            Assert.IsTrue(eventSystem.enabled);
            Assert.NotNull(eventSystem.leftClick.action);
            Assert.NotNull(eventSystem.point.action);

            var panel = SceneComponent<PortTradePanel>();
            var open = ButtonIn(panel, "OpenTrade");
            var close = ButtonIn(panel, "CloseTrade");
            open.name = "Renamed Open Button";
            close.name = "Renamed Close Button";
            Assert.IsFalse(close.gameObject.activeInHierarchy);
            panel.Open();
            yield return null;
            Assert.IsTrue(close.gameObject.activeInHierarchy);
            Assert.IsFalse(ButtonIn(panel, "SellFish").interactable);
            Assert.IsFalse(ButtonIn(panel, "SellAll").interactable);
            Assert.IsTrue(HasText(panel, "Улов 0/100"));
            Assert.IsTrue(HasText(panel, "Монеты: 0"));
            // Лавка не дублирует верфь: покупки улучшений скрыты.
            Assert.IsFalse(ButtonIn(panel, "BuyUpgrade").gameObject.activeInHierarchy);
            Assert.IsFalse(ButtonIn(panel, "BuyBarrel").gameObject.activeInHierarchy);
            Click(close);
            yield return null;
            Assert.IsFalse(close.gameObject.activeInHierarchy);
            panel.Open();
            yield return null;
            Assert.IsTrue(close.gameObject.activeInHierarchy);
            Assert.IsTrue(App.Depart());

            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            var departure = boat.transform.position;
            var school = Schools()[0];
            yield return LandSchoolAndStoreFish(boat, school, 10);
            Assert.AreEqual(10, session.Cargo.Count);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "The boat has not cleared the port");
            PlaceBoat(boat, departure);
            yield return WaitForPort();

            panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Assert.IsTrue(HasText(panel, "Улов 10/100"));
            Assert.IsTrue(ButtonIn(panel, "SellFish").interactable);
            long revision = session.Revision;
            Click(ButtonIn(panel, "SellFish"));
            Assert.AreEqual(revision + 1, session.Revision);
            Assert.AreEqual(30, session.Coins);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.IsTrue(HasText(panel, "Монеты: 30"));
            Assert.IsFalse(ButtonIn(panel, "SellAll").interactable);
            Assert.IsFalse(ButtonIn(panel, "SellFish").interactable);
            Assert.IsTrue(ButtonIn(panel, "BuyWood").interactable);
            Click(ButtonIn(panel, "BuyWood"));
            Assert.AreEqual(15, session.Coins);
            Assert.AreEqual(1, session.Wood);
            var savedPurchase = SaveSystem.Load();
            Assert.AreEqual(15, savedPurchase.coins);
            Assert.AreEqual(1, savedPurchase.wood);
            Assert.AreEqual(0, savedPurchase.b0);
            Assert.IsTrue(HasText(panel, "Древесина: 1"));
            Assert.IsTrue(App.Depart());

            yield return WaitForScene(GameScenes.SEA);
            boat = SceneComponent<BoatController>();
            departure = boat.transform.position;
            yield return LandSchoolAndStoreFish(boat, Schools()[0], 10);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "The boat has not cleared the port");
            PlaceBoat(boat, departure);
            yield return WaitForPort();

            panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Click(ButtonIn(panel, "SellFish"));
            Assert.AreEqual(45, session.Coins);
            Assert.IsTrue(App.Depart());

            yield return WaitForScene(GameScenes.SEA);
            Assert.AreSame(session, App.Session);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.IsTrue(Schools()[0].gameObject.activeSelf);
            Assert.IsTrue(CargoLabel().gameObject.activeInHierarchy);
            Assert.AreEqual("Улов · Бочка 1 0/100 · пусто\nТуша 0/1\nКонтракт: Лазурная ×10 — примите в порту", CargoLabel().text);

            boat = SceneComponent<BoatController>();
            departure = boat.transform.position;
            school = Schools()[0];
            yield return LandSchoolAndStoreFish(boat, school, 10);
            Assert.AreEqual(10, session.Cargo.Count);
            yield return WaitFor(() => SceneComponent<PortZone>().ReadyToDock, "The boat has not cleared the port");
            PlaceBoat(boat, departure);
            yield return WaitForPort();

            panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            Click(ButtonIn(panel, "SellAll"));
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(75, session.Coins);
            Assert.IsFalse(ButtonIn(panel, "SellAll").interactable);
        }

        [UnityTest]
        public IEnumerator ShipyardPurchasesAffectTheBoatAfterLoadingTheSavedGame()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.CheatSetContracts(4);
            int speedPrice = SoloGameSession.SpeedUpgradePrices[0];
            int hullPrice = SoloGameSession.HullUpgradePrices[0];
            session.CheatCoins(speedPrice + hullPrice + SoloGameSession.SECOND_BARREL_PRICE);
            var yard = SceneComponent<ShipyardPanel>();
            yard.Open();
            yield return null;
            Click(ShipyardButton(yard, "Speed"));
            Assert.AreEqual(hullPrice + SoloGameSession.SECOND_BARREL_PRICE, session.Coins);
            Click(ShipyardButton(yard, "Hull"));
            Assert.AreEqual(SoloGameSession.SECOND_BARREL_PRICE, session.Coins);
            Click(ShipyardButton(yard, "Barrel"));
            Assert.AreEqual(0, session.Coins);
            Assert.IsFalse(ShipyardButton(yard, "Speed").interactable);
            Assert.IsFalse(session.BuySpeedUpgrade());
            Assert.AreEqual(0, session.Coins);
            yard.Close();

            // Simulate a fresh process without triggering the save on OpenMenu.
            Object.Destroy(App.gameObject);
            yield return null;
            yield return SceneManager.LoadSceneAsync(GameScenes.Path(GameScenes.BOOT));
            yield return WaitForScene(GameScenes.MENU);
            SceneComponent<MainMenuController>().ContinueGame();
            yield return WaitForPort();
            Assert.AreNotSame(session, App.Session);
            Assert.IsTrue(App.Depart());
            yield return WaitForScene(GameScenes.SEA);
            var boat = SceneComponent<BoatController>();
            Assert.AreEqual(BoatState.BaseHp + BoatState.HullHpPerLevel, boat.MaxHitPoints);
            Assert.AreEqual(200, App.Session.Cargo.Capacity);
            Assert.AreEqual(BoatState.SpeedStepMultiplier, boat.PropulsionMultiplier, 0.0001f);
            Assert.AreEqual(1.4f / 1.2f, boat.RowingUpgradeScale, 0.0001f);
        }

        [UnityTest]
        public IEnumerator TraderResourceRowFitsZeroAndNonzeroFinBalances()
        {
            yield return StartNewGame();
            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            var row = panel.GetComponentsInChildren<Text>().Single(t => t.name == "Wood");
            foreach (int fins in new[] { 0, 123 })
            {
                App.Session.CheatFins(fins);
                yield return null;
                Canvas.ForceUpdateCanvases();
                StringAssert.Contains($"Плавники: {fins}", row.text);
                Assert.LessOrEqual(row.preferredHeight, row.rectTransform.rect.height);
                var text = row.cachedTextGenerator;
                Assert.GreaterOrEqual(text.characterCountVisible, row.text.Length);
            }
        }

        [UnityTest]
        public IEnumerator PortBuysExtraBarrelAndHarpoonLineWithCoinsAndFins()
        {
            yield return StartNewGame();
            var session = App.Session;
            // Бочки и леска теперь в верфи; третья бочка требует тир 1 и вторую бочку, леска — купленный гарпун.
            session.CheatSetShipTier(1);
            session.CheatAddSecondBarrel();
            session.CheatUnlockHarpoon();
            session.CheatSetContracts(4);
            session.CheatCoins(150);
            session.CheatFins(1);

            var shipyard = SceneComponent<ShipyardPanel>();
            shipyard.Open();
            yield return null;
            var barrel = ShipyardButton(shipyard, "Barrel");
            Assert.IsTrue(barrel.interactable);
            StringAssert.Contains($"третья · {SoloGameSession.EXTRA_BARREL_PRICE} монет", barrel.GetComponentInChildren<Text>().text);
            Click(barrel);
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(300, session.Cargo.Capacity);
            StringAssert.Contains("третья куплена", barrel.GetComponentInChildren<Text>().text);
            Assert.IsFalse(barrel.interactable);

            var line = ShipyardButton(shipyard, "Line");
            Assert.IsTrue(line.interactable);
            Click(line);
            Assert.AreEqual(0, session.CrimsonFins);
            Assert.IsTrue(session.HarpoonLineUpgraded);
            Assert.IsFalse(line.interactable);
            shipyard.Close();
        }

        [UnityTest]
        public IEnumerator ShipyardShowsEveryTierCostBeforeThePlayerCanBuy()
        {
            yield return StartNewGame();
            var shipyard = SceneComponent<ShipyardPanel>();
            shipyard.Open();
            var session = App.Session;
            var popup = shipyard.GetComponentsInChildren<Text>(true).Single(label => label.transform.parent.name == "TierPopup");
            // Баркас открывается финальным контрактом пула; Шхуна и улучшения тиров — RoadMap (ГД 2026-12-09).
            var tier1 = ShipyardButton(shipyard, "Tier1");
            var price1 = tier1.transform.Find("Price").GetComponent<Text>();
            Assert.IsFalse(tier1.interactable);
            StringAssert.Contains($"После контракта {FishContract.StageCount}", price1.text);
            StringAssert.Contains($"Монеты: {SoloGameSession.ShipTierPrices[1]}", price1.text);
            session.CheatSetContracts(FishContract.StageCount);
            session.CheatCoins(SoloGameSession.ShipTierPrices[1]);
            session.CheatFins(SoloGameSession.ShipTierFins[1]);
            session.CheatScales(SoloGameSession.ShipTierScales[1]);
            yield return null;
            Assert.IsTrue(tier1.interactable);
            Canvas.ForceUpdateCanvases();
            Assert.LessOrEqual(price1.preferredWidth, price1.rectTransform.rect.width);
            Assert.LessOrEqual(price1.preferredHeight, price1.rectTransform.rect.height);
            var rect1 = (RectTransform)tier1.transform;
            var pointer1 = PointerOver(tier1, rect1.rect.center);
            ExecuteEvents.Execute(tier1.gameObject, pointer1, ExecuteEvents.pointerEnterHandler);
            Assert.IsTrue(popup.gameObject.activeInHierarchy);
            StringAssert.Contains($"Монеты: {SoloGameSession.ShipTierPrices[1]} · Плавники: {SoloGameSession.ShipTierFins[1]} · Чешуя: {SoloGameSession.ShipTierScales[1]}", popup.text);
            Assert.LessOrEqual(popup.preferredHeight, popup.rectTransform.rect.height);
            ExecuteEvents.Execute(tier1.gameObject, pointer1, ExecuteEvents.pointerClickHandler);
            Assert.AreEqual(1, session.Boat.ShipTier);
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual("Куплено", price1.text);
            ExecuteEvents.Execute(tier1.gameObject, pointer1, ExecuteEvents.pointerExitHandler);
            Assert.IsFalse(popup.gameObject.activeInHierarchy);

            var tier2 = ShipyardButton(shipyard, "Tier2");
            var price2 = tier2.transform.Find("Price").GetComponent<Text>();
            session.CheatCoins(SoloGameSession.ShipTierPrices[2]);
            session.CheatFins(SoloGameSession.ShipTierFins[2]);
            session.CheatScales(SoloGameSession.ShipTierScales[2]);
            yield return null;
            Assert.IsFalse(tier2.interactable, "Шхуна — RoadMap");
            Assert.AreEqual("Шхуна · RoadMap", price2.text);
        }

        [UnityTest]
        public IEnumerator ShipyardControlsHaveSeparateHitAreasAndTheBottomOfLineBuysTheUpgrade()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.CheatUnlockHarpoon();
            session.CheatSetContracts(4);
            session.CheatFins(1);
            var shipyard = SceneComponent<ShipyardPanel>();
            shipyard.Open();
            yield return null;
            var tier = ShipyardButton(shipyard, "Tier1");
            ExecuteEvents.Execute(tier.gameObject, PointerOver(tier, Vector2.zero), ExecuteEvents.pointerEnterHandler);
            Canvas.ForceUpdateCanvases();
            var body = (RectTransform)tier.transform.parent;
            var sections = body.Cast<RectTransform>().Where(child => child.gameObject.activeSelf).ToArray();
            Assert.IsTrue(sections.Any(child => child.name == "TierPopup"));
            var bounds = sections.Select(child => RectTransformUtility.CalculateRelativeRectTransformBounds(body, child)).ToArray();
            for (int i = 0; i < sections.Length; i++)
            {
                Assert.IsTrue(body.rect.Contains(bounds[i].min) && body.rect.Contains(bounds[i].max), sections[i].name);
                for (int j = 0; j < i; j++)
                    Assert.IsFalse(bounds[i].Intersects(bounds[j]), $"{sections[i].name} overlaps {sections[j].name}");
            }

            foreach (string name in new[] { "Speed", "Hull", "Barrel", "Harpoon", "Line", "CloseShipyard" })
            {
                var button = ShipyardButton(shipyard, name);
                var rect = ((RectTransform)button.transform).rect;
                PointerOver(button, new Vector2(rect.center.x, rect.yMax - 1f));
                var bottom = PointerOver(button, new Vector2(rect.center.x, rect.yMin + 1f));
                if (name != "Line") continue;
                ExecuteEvents.Execute(button.gameObject, bottom, ExecuteEvents.pointerClickHandler);
                Assert.AreEqual(1, session.LineLevel);
                Assert.IsTrue(shipyard.IsOpen);
            }
        }

        private static PointerEventData PointerOver(Button button, Vector2 localPosition)
        {
            var pointer = new PointerEventData(EventSystem.current)
            {
                position = RectTransformUtility.WorldToScreenPoint(null, button.transform.TransformPoint(localPosition))
            };
            var hits = new List<RaycastResult>();
            EventSystem.current.RaycastAll(pointer, hits);
            Assert.IsNotEmpty(hits, button.name);
            Assert.AreSame(button.gameObject, hits[0].gameObject, $"{button.name} at {localPosition}");
            return pointer;
        }

        private static Button ShipyardButton(ShipyardPanel panel, string name) =>
            panel.GetComponentsInChildren<Button>(true).Single(button => button.name == name);
    }
}
