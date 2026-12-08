using System.Collections;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Boat;
using SecondCatch.UI;
using UnityEngine;
using UnityEngine.InputSystem.UI;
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
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            session.Sell();
            yield return null;
            Click(crew);
            Assert.AreEqual(50, session.Coins);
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
            Assert.IsTrue(HasText(panel, "Нанять · 100 монет"), "После рейса Иван возвращается в пул таверны");
            Assert.IsFalse(ButtonIn(panel, "CrewAction").interactable, "50 монет не хватает на повторный найм");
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
            Assert.IsFalse(ButtonIn(panel, "BuyUpgrade").interactable);
            Assert.IsTrue(HasText(panel, "Улов 0/200"));
            Assert.IsTrue(HasText(panel, "Монеты: 0"));
            Assert.IsTrue(HasText(panel, $"тяга ×{1f:0.00}"));
            string firstOffer = $"Купить · {SoloGameSession.SpeedUpgradePrices[0]} монет";
            Assert.AreEqual(firstOffer, ButtonIn(panel, "BuyUpgrade").GetComponentInChildren<Text>().text);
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
            Assert.IsTrue(HasText(panel, "Улов 10/200"));
            Assert.IsTrue(ButtonIn(panel, "SellFish").interactable);
            Assert.IsFalse(ButtonIn(panel, "BuyUpgrade").interactable);
            long revision = session.Revision;
            Click(ButtonIn(panel, "SellFish"));
            Assert.AreEqual(revision + 1, session.Revision);
            Assert.AreEqual(30, session.Coins);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.IsTrue(HasText(panel, "Монеты: 30"));
            Assert.IsFalse(ButtonIn(panel, "SellAll").interactable);
            Assert.IsFalse(ButtonIn(panel, "SellFish").interactable);
            Assert.IsFalse(ButtonIn(panel, "BuyUpgrade").interactable, "30 монет не хватает на первую ступень за 50");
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
            Assert.AreEqual(60, session.Coins);
            var upgradeButton = ButtonIn(panel, "BuyUpgrade");
            Assert.IsTrue(upgradeButton.interactable);
            Assert.AreEqual(firstOffer, upgradeButton.GetComponentInChildren<Text>().text);
            Click(upgradeButton);
            Assert.AreEqual(10, session.Coins);
            Assert.AreEqual(1, session.Boat.SpeedLevel);
            Assert.AreEqual($"Купить · {SoloGameSession.SpeedUpgradePrices[1]} монет",
                upgradeButton.GetComponentInChildren<Text>().text);
            Assert.IsTrue(HasText(panel, "Скорость 1/3"));
            Assert.IsFalse(upgradeButton.interactable);
            Assert.IsFalse(SceneComponent<HomePortController>().BuyUpgrade());
            Assert.IsTrue(App.Depart());

            yield return WaitForScene(GameScenes.SEA);
            Assert.AreSame(session, App.Session);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.That(session.Boat.SpeedMultiplier, Is.EqualTo(1.12f));
            Assert.IsTrue(Schools()[0].gameObject.activeSelf);
            Assert.IsTrue(CargoLabel().gameObject.activeInHierarchy);
            Assert.AreEqual("Улов · Бочка 1 0/100 · пусто\nБочка 2 0/100 · пусто\nТуша 0/1", CargoLabel().text);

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
            Assert.AreEqual(40, session.Coins);
            Assert.IsTrue(HasText(panel, "Скорость 1/3"));
            Assert.IsFalse(ButtonIn(panel, "BuyUpgrade").interactable);
            Assert.IsFalse(ButtonIn(panel, "SellAll").interactable);
        }

        [UnityTest]
        public IEnumerator PortBuysExtraBarrelAndHarpoonLineWithCoinsAndFins()
        {
            yield return StartNewGame();
            var session = App.Session;
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(150, session.Coins);

            var panel = SceneComponent<PortTradePanel>();
            panel.Open();
            yield return null;
            var barrel = ButtonIn(panel, "BuyBarrel");
            Assert.IsTrue(barrel.interactable);
            Assert.IsTrue(HasText(panel, $"Купить бочку · {SoloGameSession.EXTRA_BARREL_PRICE} монет"));
            Click(barrel);
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(300, session.Cargo.Capacity);
            Assert.IsTrue(HasText(panel, "Бочка куплена"));
            Assert.IsFalse(barrel.interactable);
            Assert.IsTrue(HasText(panel, "Улов 0/300"));

            session.Depart();
            Assert.IsTrue(session.TryStowUniqueFish());
            session.Dock();
            Assert.IsTrue(session.SellFish(SoloGameSession.UNIQUE_FISH_ID));
            Assert.AreEqual(100, session.Coins);
            Assert.AreEqual(1, session.CrimsonFins);
            yield return null;
            Assert.IsTrue(HasText(panel, "Плавники: 1"));
            var line = ButtonIn(panel, "BuyHarpoonLine");
            Assert.IsTrue(line.interactable);
            Click(line);
            Assert.AreEqual(0, session.CrimsonFins);
            Assert.IsTrue(session.HarpoonLineUpgraded);
            Assert.IsTrue(HasText(panel, "Леска удлинена"));
            Assert.IsFalse(line.interactable);
        }
    }
}
