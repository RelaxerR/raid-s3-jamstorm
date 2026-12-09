using NUnit.Framework;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    /// <summary>Экономика среза по решению ГД от 2 декабря 2026: лестница скорости, трофеи, дополнительная бочка.</summary>
    public sealed class EconomyTests
    {
        [Test]
        public void SpeedLadderChargesThreeStepsAndStacksTwelvePercentEach()
        {
            var session = new SoloGameSession();
            session.Depart();
            session.CatchSchool(1, 100);
            session.Dock();
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(300, session.Coins);

            Assert.IsTrue(session.BuySpeedUpgrade());
            Assert.AreEqual(250, session.Coins);
            Assert.AreEqual(1, session.Boat.SpeedLevel);
            Assert.AreEqual(1.12f, session.Boat.SpeedMultiplier);

            Assert.IsTrue(session.BuySpeedUpgrade());
            Assert.AreEqual(150, session.Coins);
            Assert.AreEqual(2, session.Boat.SpeedLevel);
            Assert.AreEqual(1.2544f, session.Boat.SpeedMultiplier);

            Assert.IsTrue(session.BuySpeedUpgrade());
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(3, session.Boat.SpeedLevel);
            Assert.AreEqual(1.404928f, session.Boat.SpeedMultiplier);

            Assert.IsFalse(session.CanBuySpeedUpgrade);
            Assert.IsFalse(session.BuySpeedUpgrade());
        }

        [Test]
        public void SpeedLadderRejectsPurchaseWithoutCoinsAndAtSea()
        {
            var session = new SoloGameSession();
            Assert.IsFalse(session.CanBuySpeedUpgrade);
            Assert.IsFalse(session.BuySpeedUpgrade());
            session.Depart();
            session.CatchSchool(1, 20);
            Assert.IsFalse(session.CanBuySpeedUpgrade);
            Assert.IsFalse(session.BuySpeedUpgrade());
            Assert.AreEqual(0, session.Boat.SpeedLevel);
        }

        [Test]
        public void CrimsonSaleGrantsOneFinAndFinBuysTheLineUpgradeOnce()
        {
            var session = new SoloGameSession();
            Assert.IsFalse(session.CanBuyHarpoonLineUpgrade);
            session.Depart();
            Assert.IsTrue(session.TryStowUniqueFish());
            session.Dock();
            Assert.IsTrue(session.SellFish(SoloGameSession.UNIQUE_FISH_ID));
            Assert.AreEqual(100, session.Coins);
            Assert.AreEqual(1, session.CrimsonFins);

            session.CheatUnlockHarpoon();
            session.CheatSetContracts(4);
            Assert.IsTrue(session.CanBuyHarpoonLineUpgrade);
            Assert.IsTrue(session.BuyHarpoonLineUpgrade());
            Assert.AreEqual(0, session.CrimsonFins);
            Assert.IsTrue(session.HarpoonLineUpgraded);
            Assert.IsFalse(session.CanBuyHarpoonLineUpgrade);
            Assert.IsFalse(session.BuyHarpoonLineUpgrade());
        }

        [Test]
        public void ExtraBarrelAddsHundredCapacityAndIsBoughtOnlyOnce()
        {
            var session = new SoloGameSession();
            session.CheatSetShipTier(1);
            session.CheatAddSecondBarrel();
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(150, session.Coins);
            session.CheatSetContracts(4);

            Assert.IsTrue(session.CanBuyExtraBarrel);
            Assert.IsTrue(session.BuyExtraBarrel());
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(300, session.Cargo.Capacity);
            Assert.IsFalse(session.CanBuyExtraBarrel);
            Assert.IsFalse(session.BuyExtraBarrel());

            session.Depart();
            session.CatchSchool(2, 100);
            session.CatchSchool(3, 100);
            Assert.AreEqual(200, session.Cargo.Count);
            Assert.IsTrue(session.CatchFish(FishCargo.AmberFish));
            Assert.AreEqual(201, session.Cargo.Count);
            Assert.AreEqual(1, session.Cargo.Extra.Count);
            Assert.AreEqual(FishCargo.AmberFish, session.Cargo.Extra.FishId);
            Assert.IsFalse(session.Cargo.IsFull);
        }

        [Test]
        public void ExtraBarrelSurvivesVoyageAndLosesHalfWithTheRest()
        {
            var session = new SoloGameSession();
            session.CheatSetShipTier(1);
            session.CheatAddSecondBarrel();
            session.Depart();
            session.CatchSchool(1, 50);
            session.Dock();
            session.Sell();
            session.CheatSetContracts(4);
            session.BuyExtraBarrel();

            session.Depart();
            session.CatchSchool(2, 100);
            session.CatchSchool(3, 100);
            for (int i = 0; i < 50; i++) session.CatchFish(FishCargo.AmberFish);
            Assert.AreEqual(250, session.Cargo.Count);
            Assert.IsTrue(session.Damage(100));
            Assert.AreEqual(125, session.Cargo.Count);
            Assert.AreEqual(50, session.Cargo.First.Count);
            Assert.AreEqual(25, session.Cargo.Second.Count);
            Assert.AreEqual(50, session.Cargo.Extra.Count);
        }

        [TestCase(0, 1)]
        [TestCase(1, 2)]
        [TestCase(2, 3)]
        public void OneVoyageFillsEveryTrophySlotAndOnlyReplacesWhenFull(int tier, int capacity)
        {
            var session = new SoloGameSession();
            session.CheatSetShipTier(tier);
            Assert.IsTrue(session.Depart());
            for (int count = 1; count <= capacity; count++)
            {
                Assert.IsFalse(session.UniqueFishFull);
                Assert.IsTrue(session.TryStowUniqueFish());
                Assert.AreEqual(count, session.UniqueFishCount);
                Assert.IsTrue(session.UniqueFishCaughtThisVoyage);
            }

            Assert.IsTrue(session.UniqueFishFull);
            Assert.IsFalse(session.TryStowUniqueFish());
            Assert.IsTrue(session.TryStowUniqueFish(replace: true));
            Assert.AreEqual(capacity, session.UniqueFishCount);
            Assert.IsTrue(session.Dock());
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(capacity * SoloGameSession.UNIQUE_FISH_PRICE, session.Coins);
            Assert.AreEqual(capacity, session.CrimsonFins);
        }
    }
}
