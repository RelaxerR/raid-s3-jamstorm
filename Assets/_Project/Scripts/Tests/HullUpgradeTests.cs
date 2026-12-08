using NUnit.Framework;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    /// <summary>#39: ветка улучшения корпуса — рост MaxHp, лестница цен, однократная покупка уровня.</summary>
    public sealed class HullUpgradeTests
    {
        [Test]
        public void HullUpgradeRaisesMaxHpAndChargesTheLadder()
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            session.Depart();
            session.CatchSchool(1, 100);
            session.CatchSchool(2, 100);
            session.Dock();
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(600, session.Coins);
            Assert.AreEqual(60, session.Boat.MaxHp);
            Assert.AreEqual(60, session.Boat.Hp);

            Assert.IsTrue(session.CanBuyHullUpgrade);
            Assert.IsTrue(session.BuyHullUpgrade());
            Assert.AreEqual(450, session.Coins);
            Assert.AreEqual(1, session.Boat.HullLevel);
            Assert.AreEqual(90, session.Boat.MaxHp);
            Assert.AreEqual(90, session.Boat.Hp);

            Assert.IsTrue(session.BuyHullUpgrade());
            Assert.AreEqual(150, session.Coins);
            Assert.AreEqual(2, session.Boat.HullLevel);
            Assert.AreEqual(120, session.Boat.MaxHp);

            Assert.IsFalse(session.CanBuyHullUpgrade, "150 монет не хватает на третий уровень за 500");
            Assert.IsFalse(session.BuyHullUpgrade());
            Assert.AreEqual(2, session.Boat.HullLevel);
        }

        [Test]
        public void HullUpgradeRejectedAtSeaAndStopsAtMaxLevel()
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            session.Depart();
            session.CatchSchool(1, 100);
            session.CatchSchool(2, 100);
            Assert.IsFalse(session.CanBuyHullUpgrade);
            Assert.IsFalse(session.BuyHullUpgrade());
            session.Dock();
            Assert.IsTrue(session.Sell());

            Assert.IsTrue(session.BuyHullUpgrade());
            Assert.IsTrue(session.BuyHullUpgrade());

            session.Depart();
            session.CatchSchool(3, 100);
            session.CatchSchool(4, 100);
            session.Dock();
            Assert.IsTrue(session.Sell());
            Assert.IsTrue(session.BuyHullUpgrade());

            Assert.AreEqual(BoatState.MaxHullLevel, session.Boat.HullLevel);
            Assert.AreEqual(150, session.Boat.MaxHp);
            Assert.IsFalse(session.CanBuyHullUpgrade);
            Assert.IsFalse(session.BuyHullUpgrade());

            Assert.IsTrue(session.Depart());
            Assert.IsTrue(session.Damage(150), "An upgraded hull can take all 150 HP of damage");
            Assert.AreEqual(45, session.Boat.Hp);
            int missing = 0;
            foreach (BoatZone zone in System.Enum.GetValues(typeof(BoatZone)))
            {
                Assert.AreEqual(43, session.Boat.GetZoneMaxHp(zone));
                missing += session.Boat.GetZoneDamage(zone);
            }
            Assert.AreEqual(105, missing);
        }
    }
}
