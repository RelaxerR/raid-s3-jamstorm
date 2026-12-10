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
            Assert.IsTrue(session.TierUnlocked(1), "Баркас открыт после сдачи перенесённого финала");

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
            Assert.AreEqual(10, session.ContractsDelivered, "Завершённая старая цепочка засчитывает всю новую");
            Assert.IsTrue(session.TierUnlocked(1), "Баркас открыт без повторной сдачи финала");
            Assert.IsFalse(session.CanAcceptContract);

            var reloaded = new SoloGameSession();
            reloaded.ApplySave(SaveSystem.Deserialize(UnityEngine.JsonUtility.ToJson(session.ToSave())));
            Assert.AreEqual(FishContractState.Closed, reloaded.Contract.State);
            Assert.AreEqual(10, reloaded.ContractsDelivered);
            Assert.IsFalse(reloaded.CanAcceptContract);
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
