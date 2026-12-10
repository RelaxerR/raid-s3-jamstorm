using System.IO;
using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    public sealed class SoloGameSessionTests
    {
        [Test]
        public void FishingLayoutIsStableThroughSaveAndChangesOnTheNextDeparture()
        {
            var session = new SoloGameSession();
            Assert.IsTrue(session.Depart());
            int first = session.VoyageLayoutSeed;
            uint firstRoll = session.FishingSpotRoll(11);
            var restored = new SoloGameSession();
            restored.ApplySave(session.ToSave());
            Assert.AreEqual(firstRoll, restored.FishingSpotRoll(11));
            Assert.IsTrue(restored.Depart());
            Assert.AreNotEqual(first, restored.VoyageLayoutSeed);
            Assert.AreNotEqual(firstRoll, restored.FishingSpotRoll(11));
            int initialSchoolRate = restored.OptionalSchoolPercent;
            int initialCrimsonRate = restored.OptionalCrimsonPercent;
            restored.CheatAddSecondBarrel();
            restored.CheatUnlockHarpoon();
            Assert.Greater(restored.OptionalSchoolPercent, initialSchoolRate);
            Assert.Greater(restored.OptionalCrimsonPercent, initialCrimsonRate);
        }

        [Test]
        public void InterruptedPortWriteKeepsTheLastCommittedSnapshotAndAllowsTheNextSave()
        {
            SaveSystem.BeginTestProfile();
            try
            {
                var session = new SoloGameSession();
                session.CheatCoins(30);
                SaveSystem.Save(session);
                string pending = SaveSystem.SavePath + ".tmp";
                File.WriteAllText(pending, "{");
                Assert.AreEqual(30, SaveSystem.Load().coins);
                Assert.IsTrue(session.BuyWood());
                SaveSystem.Save(session);
                var committed = SaveSystem.Load();
                Assert.AreEqual(1, committed.wood);
                Assert.AreEqual(15, committed.coins);
                Assert.IsFalse(File.Exists(pending));
            }
            finally { SaveSystem.EndTestProfile(); }
        }

        [TestCase("{", SaveStatus.Corrupt)]
        [TestCase("{}", SaveStatus.Corrupt)]
        [TestCase("{\"unknown\":true}", SaveStatus.Corrupt)]
        [TestCase("{\"coins\":\"oops\"}", SaveStatus.Corrupt)]
        [TestCase("{\"saveVersion\":4,\"coins\":13}", SaveStatus.Unsupported)]
        public void InvalidCampaignSurvivesContinueAndAutosaveUntilExplicitNewGame(string original, SaveStatus expected)
        {
            SaveSystem.BeginTestProfile();
            try
            {
                File.WriteAllText(SaveSystem.SavePath + ".bak", "{\"coins\":21}");
                File.WriteAllText(SaveSystem.SavePath, original);
                Assert.AreEqual(expected, SaveSystem.TryLoad(out var load));
                Assert.IsNull(load);
                SaveSystem.Save(new SoloGameSession());
                Assert.AreEqual(original, File.ReadAllText(SaveSystem.SavePath));
                Assert.IsTrue(SaveSystem.PrepareNewGame());
                SaveSystem.Save(new SoloGameSession());
                Assert.AreEqual(SaveStatus.Ready, SaveSystem.TryLoad(out var fresh));
                Assert.AreEqual(0, fresh.coins);
                string[] copies = Directory.GetFiles(Path.GetDirectoryName(SaveSystem.SavePath), "*.original");
                Assert.AreEqual(1, copies.Length);
                Assert.AreEqual(original, File.ReadAllText(copies[0]));
                string[] backups = Directory.GetFiles(Path.GetDirectoryName(SaveSystem.SavePath), "*.original.bak");
                Assert.AreEqual(1, backups.Length);
                Assert.AreEqual("{\"coins\":21}", File.ReadAllText(backups[0]));
                Assert.IsFalse(SaveSystem.HasRecoveryCopy);
            }
            finally { SaveSystem.EndTestProfile(); }
        }

        [Test]
        public void UnreadablePathCanReportAnErrorAndCannotBeReplacedByNewGame()
        {
            SaveSystem.BeginTestProfile();
            try
            {
                Directory.CreateDirectory(SaveSystem.SavePath);
                Assert.IsTrue(SaveSystem.HasSave);
                Assert.AreEqual(SaveStatus.Unreadable, SaveSystem.TryLoad(out _));
                Assert.IsFalse(SaveSystem.PrepareNewGame());
                Assert.IsTrue(Directory.Exists(SaveSystem.SavePath));
            }
            finally { SaveSystem.EndTestProfile(); }
        }

        [Test]
        public void RestoreUsesPriorCommittedSaveAndKeepsDamagedOriginal()
        {
            SaveSystem.BeginTestProfile();
            try
            {
                var session = new SoloGameSession();
                session.CheatCoins(21);
                SaveSystem.Save(session);
                session.CheatCoins(13);
                SaveSystem.Save(session);
                session.CheatCoins(7);
                SaveSystem.Save(session);
                File.WriteAllText(SaveSystem.SavePath, "{");
                Assert.IsTrue(SaveSystem.HasRecoveryCopy);
                Assert.IsTrue(SaveSystem.TryRecover());
                Assert.AreEqual(34, SaveSystem.Load().coins);
                Assert.IsFalse(SaveSystem.TryRecover());
                var archived = Directory.GetFiles(Path.GetDirectoryName(SaveSystem.SavePath), "*.original");
                Assert.AreEqual("{", File.ReadAllText(archived[0]));
            }
            finally { SaveSystem.EndTestProfile(); }
        }

        [TestCase("{\"lineUpgraded\":false}", false, 0)]
        [TestCase("{\"lineUpgraded\":true}", true, 1)]
        [TestCase("{\"lineUpgraded\":true,\"harpoonOwned\":false}", false, 1)]
        [TestCase("{\"lineLevel\":3,\"harpoonOwned\":true}", true, 3)]
        public void SavedHarpoonOwnershipFallsBackToTheLegacyUpgradeOnlyWhenAbsent(string json, bool owned, int level)
        {
            var session = new SoloGameSession();
            session.ApplySave(SaveSystem.Deserialize(json));
            Assert.AreEqual(owned, session.HarpoonOwned);
            Assert.AreEqual(level, session.LineLevel);

            var roundTrip = SaveSystem.Deserialize(UnityEngine.JsonUtility.ToJson(session.ToSave()));
            Assert.AreEqual(owned, roundTrip.harpoonOwned);
            Assert.AreEqual(level, roundTrip.lineLevel);
        }

        [Test]
        public void NewSessionStartsInPortAndRejectedCommandsPreserveRevision()
        {
            var session = new SoloGameSession();
            Assert.IsFalse(session.AtSea);
            Assert.AreEqual(60, session.Boat.Hp);
            Assert.AreEqual(60, session.Boat.MaxHp);
            Assert.AreEqual(1f, session.Boat.SpeedMultiplier);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(0, session.Revision);
            Assert.IsFalse(session.Dock());
            Assert.IsFalse(session.Sell());
            Assert.IsFalse(session.BuySpeedUpgrade());
            Assert.AreEqual(0, session.Revision);
        }

        [Test]
        public void DockAndDepartPreserveCargoHealthAndModelIdentity()
        {
            var session = new SoloGameSession();
            var boat = session.Boat;
            var cargo = session.Cargo;
            session.Depart();
            session.CatchFish(FishCargo.AzureFish);
            Assert.IsFalse(session.Damage(7));
            Assert.AreEqual(53, boat.Hp);
            long revision = session.Revision;
            Assert.IsTrue(session.Dock());
            Assert.IsTrue(session.Depart());
            Assert.AreEqual(revision + 2, session.Revision);
            Assert.AreSame(boat, session.Boat);
            Assert.AreSame(cargo, session.Cargo);
            Assert.AreEqual(53, session.Boat.Hp);
            Assert.AreEqual(1, session.Cargo.Count);
        }

        [Test]
        public void TwoVoyagesPreserveUpgradeAndResetSoldBarrelsAndCollectedSchools()
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            Assert.IsFalse(session.CatchFish(FishCargo.AzureFish));
            Assert.IsTrue(session.Depart());
            Assert.IsFalse(session.Depart());
            Assert.AreEqual(10, session.TakeSchoolIntoNet(1, 10, 100, FishCargo.AzureFish));
            Assert.AreEqual(6, session.TakeSchoolIntoNet(2, 6, 100, FishCargo.AmberFish));
            session.LandNetCatch();
            for (int i = 0; i < 10; i++)
                Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AzureFish));
            for (int i = 0; i < 6; i++)
                Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AmberFish));
            Assert.AreEqual(0, session.DeckFishCount);
            Assert.IsFalse(session.Sell());
            Assert.IsTrue(session.Dock());

            Assert.IsTrue(session.SellFish(FishCargo.AzureFish));
            Assert.AreEqual(30, session.Coins);
            Assert.AreEqual(6, session.Cargo.Second.Count);
            Assert.AreEqual(FishCargo.AmberFish, session.Cargo.Second.FishId);
            Assert.IsFalse(session.SellFish(FishCargo.AzureFish));
            Assert.IsTrue(session.Sell());
            Assert.IsFalse(session.Sell());
            Assert.AreEqual(60, session.Coins);
            Assert.IsTrue(session.BuySpeedUpgrade());
            Assert.IsFalse(session.BuySpeedUpgrade());

            Assert.IsTrue(session.Depart());
            Assert.AreEqual(10, session.Coins);
            Assert.AreEqual(1.12f, session.Boat.SpeedMultiplier);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.IsNull(session.Cargo.First.FishId);
            Assert.IsNull(session.Cargo.Second.FishId);
            Assert.AreEqual(6, session.TakeSchoolIntoNet(2, 6, 100, FishCargo.AmberFish));
            session.LandNetCatch();
            Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AmberFish));
            Assert.AreEqual(FishCargo.AmberFish, session.Cargo.First.FishId);
        }

        [Test]
        public void BarrelOverflowUsesEmptyBarrelAndRejectsUnknownSpecies()
        {
            var session = new SoloGameSession(); session.CheatAddSecondBarrel(); session.Depart();
            Assert.IsFalse(session.CatchFish("other"));
            for (int i = 0; i < 100; i++) Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            Assert.AreEqual(100, session.Cargo.First.Count);
            Assert.IsNull(session.Cargo.Second.FishId);
            Assert.IsTrue(session.CatchFish(FishCargo.AzureFish), "Переполнение занимает пустую бочку");
            Assert.AreEqual(1, session.Cargo.Second.Count);
            for (int i = 0; i < 99; i++) Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            Assert.IsTrue(session.Cargo.IsFull);
            Assert.IsFalse(session.CatchFish(FishCargo.AzureFish));
            Assert.AreEqual(200, session.Cargo.Count);
        }
        [Test]
        public void SaleByTypeRejectsWrongTypeAndUpdatesCargoCoinsAndRevisionTogether()
        {
            var session = new SoloGameSession();
            var fishId = FishCargo.AzureFish;
            Assert.IsTrue(session.Depart());
            Assert.AreEqual(10, session.CatchSchool(1, 10));
            Assert.IsFalse(session.SellFish(fishId));
            Assert.IsTrue(session.Dock());
            long revision = session.Revision;

            Assert.IsFalse(session.SellFish("fish.unknown"));
            Assert.AreEqual(revision, session.Revision);
            Assert.AreEqual(10, session.Cargo.Count);
            Assert.AreEqual(0, session.Coins);
            Assert.IsTrue(session.SellFish(fishId));
            Assert.AreEqual(revision + 1, session.Revision);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(30, session.Coins);
            Assert.IsFalse(session.SellFish(fishId));
            Assert.IsFalse(session.Sell());
            Assert.AreEqual(revision + 1, session.Revision);
        }

        [Test]
        public void MixedNetKeepsSpeciesThroughSpillReleaseAndTrade()
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            Assert.IsTrue(session.Depart());
            Assert.AreEqual(3, session.TakeSchoolIntoNet(1, 3, 100, FishCargo.AmberFish));
            Assert.AreEqual(5, session.TakeSchoolIntoNet(2, 5, 100, FishCargo.AzureFish));
            session.SpillNetFish(2);
            session.LandNetCatch();
            Assert.AreEqual(2, session.DeckCount(FishCargo.AmberFish));
            Assert.AreEqual(4, session.DeckCount(FishCargo.AzureFish));

            Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AmberFish));
            Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AzureFish));
            Assert.AreEqual(FishCargo.AmberFish, session.Cargo.First.FishId);
            Assert.AreEqual(FishCargo.AzureFish, session.Cargo.Second.FishId);
            Assert.IsTrue(session.ReleaseBarrel(0));
            Assert.IsNull(session.Cargo.First.FishId);
            Assert.IsFalse(session.ReleaseBarrel(0));
            Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AzureFish));
            Assert.IsNull(session.Cargo.First.FishId, "Same species keeps using its existing barrel");
            Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AmberFish));
            Assert.IsTrue(session.Dock());

            Assert.IsTrue(session.SellFish(FishCargo.AmberFish));
            Assert.IsFalse(session.SellFish(FishCargo.AmberFish));
            Assert.AreEqual(5, session.Coins);
            Assert.AreEqual(2, session.Cargo.Count);
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(11, session.Coins);
        }

        [Test]
        public void LosingAmberFromTheDeckPreservesAzureForTransfer()
        {
            var session = new SoloGameSession();
            Assert.IsTrue(session.Depart());
            Assert.AreEqual(1, session.TakeSchoolIntoNet(1, 1, 100, FishCargo.AmberFish));
            Assert.AreEqual(1, session.TakeSchoolIntoNet(2, 1, 100, FishCargo.AzureFish));
            session.LandNetCatch();

            long revision = session.Revision;
            Assert.IsTrue(session.TryLoseDeckFish(FishCargo.AmberFish));
            Assert.IsFalse(session.TryLoseDeckFish(FishCargo.AmberFish));
            Assert.AreEqual(revision + 1, session.Revision);
            Assert.AreEqual(0, session.DeckCount(FishCargo.AmberFish));
            Assert.AreEqual(1, session.DeckCount(FishCargo.AzureFish));
            Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.AzureFish));
            Assert.AreEqual(DeckFishStoreResult.Unavailable, session.StoreDeckFish(FishCargo.AzureFish));
            Assert.AreEqual(FishCargo.AzureFish, session.Cargo.First.FishId);
        }

        [Test]
        public void SellingAllIncludesTheSeparateCarcassOnlyOnce()
        {
            var session = new SoloGameSession();
            Assert.IsFalse(session.TryStowUniqueFish());
            Assert.IsTrue(session.Depart());
            Assert.IsTrue(session.CatchFish(FishCargo.AmberFish));
            Assert.IsTrue(session.TryStowUniqueFish());
            Assert.IsFalse(session.TryStowUniqueFish());
            Assert.AreEqual(1, session.Cargo.Count);
            Assert.AreEqual(1, session.UniqueFishCount);
            Assert.IsFalse(session.CanSell);
            Assert.IsTrue(session.Dock());
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(SoloGameSession.AMBER_FISH_PRICE + SoloGameSession.UNIQUE_FISH_PRICE, session.Coins);
            Assert.AreEqual(1, session.CrimsonFins);
            Assert.AreEqual(0, session.Cargo.Count);
            Assert.AreEqual(0, session.UniqueFishCount);
            Assert.IsFalse(session.Sell());
        }

        [Test]
        public void SinkingLosesHalfOnceAndReturnsAtThirtyPercentHp()
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            Assert.IsTrue(session.Depart());
            for (int i = 0; i < 5; i++) Assert.IsTrue(session.CatchFish(FishCargo.AzureFish));
            for (int i = 0; i < 4; i++) Assert.IsTrue(session.CatchFish(FishCargo.AmberFish));
            Assert.IsFalse(session.Damage(-1));
            Assert.IsTrue(session.Damage(100));
            Assert.IsFalse(session.AtSea);
            Assert.AreEqual(18, session.Boat.Hp);
            Assert.AreEqual(5, session.LastCargoLost);
            Assert.AreEqual(4, session.Cargo.Count);
            Assert.IsFalse(session.Damage(100));
            Assert.IsFalse(session.Depart());
            Assert.IsFalse(session.Sell());
            Assert.IsTrue(session.Dock());
            Assert.IsTrue(session.Depart());
            Assert.AreEqual(18, session.Boat.Hp);
            Assert.AreEqual(FishCargo.AzureFish, session.Cargo.First.FishId);
            Assert.AreEqual(2, session.Cargo.First.Count);
            Assert.AreEqual(FishCargo.AmberFish, session.Cargo.Second.FishId);
            Assert.AreEqual(2, session.Cargo.Second.Count);
        }
    }
}
