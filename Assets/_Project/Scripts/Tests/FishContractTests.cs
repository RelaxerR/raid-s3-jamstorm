using NUnit.Framework;
using SecondCatch.Application;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    public sealed class FishContractTests
    {
        [Test]
        public void DeliveryUsesOnlyTheTargetSpeciesAndPaysOnce()
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            var contract = session.Contract;
            Assert.IsFalse(session.DeliverContract());
            Assert.IsTrue(session.AcceptContract());
            Assert.IsFalse(session.AcceptContract());
            session.Depart();
            session.CatchFish(FishCargo.AmberFish);
            for (int i = 0; i < FishContract.Target + 1; i++)
                session.CatchFish(contract.FishId);
            Assert.AreEqual(FishContract.Target, session.ContractProgress);
            Assert.IsFalse(session.DeliverContract());
            session.Dock();

            long revision = session.Revision;
            Assert.IsTrue(session.DeliverContract());
            Assert.IsFalse(session.DeliverContract());
            Assert.AreEqual(revision + 1, session.Revision);
            Assert.AreEqual(1, session.Cargo.FindBarrel(FishCargo.AzureFish).Count);
            Assert.AreEqual(1, session.Cargo.FindBarrel(FishCargo.AmberFish).Count);
            Assert.AreEqual(36, session.Coins);
            Assert.AreEqual(FishContractState.Available, session.Contract.State, "Первый контракт открывает второй");
            Assert.AreEqual(1, session.Contract.Stage);
            Assert.AreEqual(FishCargo.AmberFish, session.Contract.FishId);
            Assert.AreEqual(FishContractState.Available, new SoloGameSession().Contract.State);
        }

        [Test]
        public void SecondContractPaysAmberPremiumAndOpensTheLargeBatch()
        {
            var session = new SoloGameSession();
            session.AcceptContract();
            session.Depart();
            for (int i = 0; i < FishContract.Target; i++) session.CatchFish(FishCargo.AzureFish);
            session.Dock();
            Assert.IsTrue(session.DeliverContract());
            Assert.AreEqual(36, session.Coins);

            Assert.IsTrue(session.CanAcceptContract);
            Assert.IsTrue(session.AcceptContract());
            Assert.AreEqual(60, session.Contract.Reward);
            session.Depart();
            for (int i = 0; i < FishContract.Target; i++) session.CatchFish(FishCargo.AmberFish);
            session.Dock();
            Assert.IsTrue(session.DeliverContract());
            Assert.AreEqual(96, session.Coins);
            Assert.AreEqual(FishContractState.Available, session.Contract.State, "Цепочка продолжается крупной партией");
            Assert.AreEqual(2, session.Contract.Stage);
            Assert.AreEqual(25, session.Contract.TargetCount);
            Assert.AreEqual(90, session.Contract.Reward);
        }

        [Test]
        public void FullChainEndsOnCrimsonTrophyAndPaysOneFin()
        {
            var session = new SoloGameSession();
            for (int stage = 0; stage < FishContract.StageCount; stage++)
            {
                Assert.IsTrue(session.AcceptContract());
                var contract = session.Contract;
                session.Depart();
                if (contract.Kind == ContractKind.Unique) Assert.IsTrue(session.TryStowUniqueFish());
                else for (int i = 0; i < contract.TargetCount; i++) session.CatchFish(contract.FishId);
                session.Dock();
                Assert.IsTrue(session.DeliverContract(), $"Сдача этапа {stage}");
            }
            Assert.AreEqual(FishContractState.Closed, session.Contract.State);
            Assert.IsFalse(session.CanAcceptContract);
            Assert.IsFalse(session.AcceptContract());
            Assert.AreEqual(10, session.ContractsDelivered);
            Assert.AreEqual(36 + 60 + 90 + 150 + 120 + 216 + 144 + 240 + 432 + 120, session.Coins);
            Assert.AreEqual(2, session.CrimsonFins);
            Assert.AreEqual(0, session.UniqueFishCount);
            Assert.AreEqual(0, session.Cargo.Count);
        }

        [TestCase(0)]
        [TestCase(FishContract.Target - 1)]
        public void WrongSpeciesAndInsufficientCatchLeaveEverythingUntouched(int targetFish)
        {
            var session = new SoloGameSession();
            session.CheatAddSecondBarrel();
            session.Depart();
            Assert.IsFalse(session.AcceptContract());
            for (int i = 0; i < FishContract.Target; i++)
                session.CatchFish(FishCargo.AmberFish);
            session.TryStowUniqueFish();
            for (int i = 0; i < targetFish; i++)
                session.CatchFish(session.Contract.FishId);
            session.Dock();
            Assert.IsTrue(session.AcceptContract());
            long revision = session.Revision;
            Assert.AreEqual(targetFish, session.ContractProgress);
            Assert.IsFalse(session.DeliverContract());
            Assert.AreEqual(revision, session.Revision);
            Assert.AreEqual(targetFish + FishContract.Target, session.Cargo.Count);
            Assert.AreEqual(1, session.UniqueFishCount);
            Assert.AreEqual(0, session.Coins);
            Assert.AreEqual(FishContractState.Active, session.Contract.State);
        }

        [Test]
        public void OldSaveMigratesSecondBarrelCatchAndOpensNextContract()
        {
            // Старый формат: вторая бочка была у всех (поля secondBarrel нет), цепочка из 5 контрактов завершена.
            var old = new SessionSave
            {
                coins = 100,
                b0id = FishCargo.AzureFish, b0 = 5,
                b1id = FishCargo.AmberFish, b1 = 7,
                contractStage = 4, contractState = (int)FishContractState.Closed, contractsDelivered = 5,
            };
            var session = new SoloGameSession();
            session.ApplySave(old);
            Assert.IsTrue(session.Cargo.HasSecondBarrel, "Вторая бочка старого сохранения восстановлена по улову");
            Assert.AreEqual(5, session.Cargo.FindBarrel(FishCargo.AzureFish).Count);
            Assert.AreEqual(7, session.Cargo.FindBarrel(FishCargo.AmberFish).Count, "Янтарная рыба не потеряна при миграции");
            Assert.AreEqual(5, session.ContractsDelivered);
            Assert.AreEqual(FishContractState.Available, session.Contract.State, "Завершённая старая цепочка открывает шестой контракт");
            Assert.AreEqual(5, session.Contract.Stage);
        }

        [Test]
        public void OldActiveFinalOrderMigratesToNewFinalAndUnlocksBarkas()
        {
            // v0.3.2: семь сдач, активный финальный заказ на багряный трофей (старая стадия 7).
            var old = new SessionSave
            {
                contractStage = 7, contractState = (int)FishContractState.Active, contractsDelivered = 7,
                uniqueFish = 1,
            };
            var session = new SoloGameSession();
            session.ApplySave(old);
            Assert.AreEqual(9, session.Contract.Stage);
            Assert.AreEqual(FishContractState.Active, session.Contract.State);
            Assert.AreEqual(9, session.ContractsDelivered);
            Assert.AreEqual(SoloGameSession.UNIQUE_FISH_ID, session.Contract.FishId);

            Assert.IsTrue(session.DeliverContract(), "Перенесённый финал сдаётся один раз");
            Assert.AreEqual(10, session.ContractsDelivered);
            Assert.AreEqual(FishContractState.Closed, session.Contract.State);
            Assert.IsTrue(session.TierUnlocked(1), "Перенесённый финал открывает Баркас");

            var reloaded = new SoloGameSession();
            reloaded.ApplySave(SaveSystem.Deserialize(UnityEngine.JsonUtility.ToJson(session.ToSave())));
            Assert.AreEqual(FishContractState.Closed, reloaded.Contract.State);
            Assert.AreEqual(10, reloaded.ContractsDelivered);
            Assert.IsTrue(reloaded.TierUnlocked(1));
        }

        [Test]
        public void OldCompletedEightStageChainDoesNotResellTheFinalTrophy()
        {
            // v0.3.2: цепочка из 8 контрактов завершена, финал уже оплачен.
            var old = new SessionSave
            {
                contractStage = 7, contractState = (int)FishContractState.Closed, contractsDelivered = 8,
            };
            var session = new SoloGameSession();
            session.ApplySave(old);
            Assert.AreEqual(9, session.Contract.Stage);
            Assert.AreEqual(FishContractState.Closed, session.Contract.State);
            Assert.IsTrue(session.TierUnlocked(1), "Перенесённый финал открывает Баркас");
            Assert.AreEqual(10, session.ContractsDelivered, "Завершённая старая цепочка засчитывает всю новую");
            Assert.IsFalse(session.CanAcceptContract);

            var reloaded = new SoloGameSession();
            reloaded.ApplySave(SaveSystem.Deserialize(UnityEngine.JsonUtility.ToJson(session.ToSave())));
            Assert.AreEqual(FishContractState.Closed, reloaded.Contract.State);
            Assert.AreEqual(10, reloaded.ContractsDelivered);
            Assert.IsTrue(reloaded.TierUnlocked(1));
            Assert.IsFalse(reloaded.CanAcceptContract);
        }

        [TestCase(5, 6, FishCargo.AzureFish)]
        [TestCase(6, 7, FishCargo.AmberFish)]
        public void OldActiveLargeOrderKeepsItsCatch(int oldStage, int stage, string fishId)
        {
            var old = new SessionSave
            {
                contractStage = oldStage, contractState = (int)FishContractState.Active,
                contractsDelivered = oldStage, b0id = fishId, b0 = 40,
            };
            var session = new SoloGameSession();
            session.ApplySave(old);
            var reloaded = new SoloGameSession();
            reloaded.ApplySave(SaveSystem.Deserialize(UnityEngine.JsonUtility.ToJson(session.ToSave())));
            Assert.AreEqual(stage, reloaded.Contract.Stage);
            Assert.AreEqual(fishId, reloaded.Contract.FishId);
            Assert.AreEqual(40, reloaded.ContractProgress);
            Assert.IsTrue(reloaded.DeliverContract());
            Assert.AreEqual(stage + 1, reloaded.ContractsDelivered);
        }

        [TestCase(0, 3)]
        [TestCase(4, 2)]
        public void PredatorSchoolKeepsItsSpeciesFromNetToDelivery(int azureCount, int leak)
        {
            const int capacity = 22;
            var session = new SoloGameSession();
            session.ApplySave(new SessionSave
            {
                saveVersion = 1, contractStage = 5, contractsDelivered = 5, secondBarrel = true,
            });
            Assert.IsTrue(session.AcceptContract());
            session.Depart();
            if (azureCount > 0)
                Assert.AreEqual(azureCount, session.TakeSchoolIntoNet(1, azureCount, capacity, FishCargo.AzureFish));
            Assert.AreEqual(capacity - azureCount, session.TakeSchoolIntoNet(2, 30, capacity, FishCargo.PredatorFish));
            Assert.AreEqual(capacity, session.NetFishCount);
            Assert.AreEqual(0, session.TakeSchoolIntoNet(3, 5, capacity, FishCargo.AmberFish));
            session.SpillNetFish(leak);
            Assert.AreEqual(capacity - leak, session.NetFishCount);
            session.LandNetCatch();
            Assert.AreEqual(0, session.NetFishCount);
            Assert.AreEqual(capacity - leak - azureCount, session.DeckCount(FishCargo.PredatorFish));
            Assert.AreEqual(azureCount, session.DeckCount(FishCargo.AzureFish));
            Assert.AreEqual(0, session.DeckCount(FishCargo.AmberFish));
            while (session.DeckCount(FishCargo.PredatorFish) > 0)
                Assert.AreEqual(DeckFishStoreResult.Stored, session.StoreDeckFish(FishCargo.PredatorFish));
            session.Dock();
            Assert.AreEqual(15, session.ContractProgress);
            Assert.IsTrue(session.DeliverContract());
            Assert.AreEqual(capacity - leak - azureCount - 15, session.Cargo.Count);
        }

        [TestCase(4, 2)]
        [TestCase(6, 4)]
        [TestCase(9, 7)]
        public void SellAllKeepsTheActiveOrderAcrossBarrelsAndPaysOnlyForTheSurplus(int first, int second)
        {
            var session = new SoloGameSession();
            session.ApplySave(new SessionSave
            {
                saveVersion = 1, contractState = (int)FishContractState.Active,
                b0id = FishCargo.AzureFish, b0 = first, b1id = FishCargo.AzureFish, b1 = second,
                bxid = FishCargo.PredatorFish, bx = 2, uniqueFish = 1,
            });
            Assert.AreEqual(first, session.Cargo.First.Count);
            Assert.AreEqual(second, session.Cargo.Second.Count);
            int reserved = System.Math.Min(FishContract.Target, first + second);
            long expected = 2L * SoloGameSession.PREDATOR_FISH_PRICE + SoloGameSession.UNIQUE_FISH_PRICE
                + (first + second - reserved) * SoloGameSession.AZURE_FISH_PRICE;
            Assert.AreEqual(expected, session.SaleValue);
            Assert.IsTrue(session.Sell());
            Assert.AreEqual(expected, session.Coins);
            Assert.AreEqual(1, session.CrimsonFins);
            Assert.AreEqual(reserved, session.ContractProgress);
            Assert.AreEqual(reserved, session.Cargo.Count);
            Assert.IsFalse(session.CanSell);
            Assert.IsFalse(session.Sell());
            Assert.AreEqual(reserved == FishContract.Target, session.DeliverContract());
        }

        [TestCase(1)]
        [TestCase(2)]
        public void SellAllReservesOneCrimsonTrophyAndItsFinForDelivery(int trophies)
        {
            var session = new SoloGameSession();
            session.ApplySave(new SessionSave
            {
                saveVersion = 1, contractStage = 4, contractState = (int)FishContractState.Active,
                contractsDelivered = 4, shipTier = 1, uniqueFish = trophies,
            });
            long extraValue = (trophies - 1) * SoloGameSession.UNIQUE_FISH_PRICE;
            Assert.AreEqual(extraValue, session.SaleValue);
            Assert.AreEqual(trophies > 1, session.Sell());
            Assert.AreEqual(extraValue, session.Coins);
            Assert.AreEqual(trophies - 1, session.CrimsonFins);
            Assert.AreEqual(1, session.UniqueFishCount);
            Assert.IsFalse(session.CanSell);
            Assert.IsTrue(session.DeliverContract());
            Assert.AreEqual(extraValue + 120, session.Coins);
            Assert.AreEqual(trophies, session.CrimsonFins);
        }

        [Test]
        public void SellingRequiredFishRemovesProgress()
        {
            var session = new SoloGameSession();
            session.AcceptContract();
            session.Depart();
            for (int i = 0; i < FishContract.Target; i++)
                session.CatchFish(session.Contract.FishId);
            session.Dock();
            Assert.IsTrue(session.CanDeliverContract);
            Assert.IsTrue(session.SellFish(session.Contract.FishId));
            Assert.AreEqual(0, session.ContractProgress);
            Assert.IsFalse(session.DeliverContract());
        }
    }
}
