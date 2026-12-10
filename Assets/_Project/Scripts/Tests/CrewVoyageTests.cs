using NUnit.Framework;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    /// <summary>Этап C: найм на рейс по всем станциям, разблокировки контрактами и возврат в пул таверны.</summary>
    public sealed class CrewVoyageTests
    {
        [Test]
        public void AllSixStationsTakeTheirOwnCrewForOneVoyage()
        {
            var session = new SoloGameSession();
            DeliverContracts(session, 7);
            Earn(session, 900);
            session.CheatUnlockHarpoon();
            long before = session.Coins;
            int total = 0;
            foreach (CrewMember member in CrewRoster.All)
            {
                Assert.IsTrue(session.CanHireCrew(member.Id), member.Id);
                Assert.IsTrue(session.HireCrew(member.Id), member.Id);
                Assert.IsTrue(session.AssignCrew(member.Id, member.StationId), member.Id);
                Assert.AreEqual(member.Id, session.CrewAt(member.StationId));
                total += member.Price;
            }
            Assert.AreEqual(before - total, session.Coins);
            Assert.IsTrue(session.Depart());
            foreach (CrewMember member in CrewRoster.All)
                Assert.AreEqual(member.Id, session.CrewAt(member.StationId));
            Assert.IsTrue(session.Dock());
            foreach (CrewMember member in CrewRoster.All)
            {
                Assert.IsFalse(session.IsHired(member.Id), member.Id);
                Assert.IsNull(session.CrewAt(member.StationId), member.Id);
            }
        }

        [Test]
        public void CrewUnlocksFollowDeliveredContracts()
        {
            var session = new SoloGameSession();
            Earn(session, 900);
            Assert.IsFalse(session.CanHireCrew(SoloGameSession.HELMSMAN_ID), "Иван открывается вторым контрактом");
            foreach (CrewMember member in CrewRoster.All)
                if (member.UnlockContracts > 0)
                    Assert.IsFalse(session.CanHireCrew(member.Id), member.Id);

            for (int delivered = 1; delivered <= 7; delivered++)
            {
                DeliverOne(session);
                Assert.AreEqual(delivered, session.ContractsDelivered);
                foreach (CrewMember member in CrewRoster.All)
                    Assert.AreEqual(delivered >= member.UnlockContracts, session.IsUnlocked(member), member.Id);
            }
        }

        [Test]
        public void HireIsPortOnlyAndAssignmentIsBoundToTheMemberStation()
        {
            var session = new SoloGameSession();
            DeliverContracts(session, 2);
            Earn(session, 300);
            Assert.IsTrue(session.HireCrew(SoloGameSession.HELMSMAN_ID));
            Assert.IsFalse(session.AssignCrew(SoloGameSession.HELMSMAN_ID, SoloGameSession.NET_ID));
            Assert.IsNull(session.CrewAt(SoloGameSession.NET_ID));
            Assert.IsTrue(session.AssignCrew(SoloGameSession.HELMSMAN_ID, SoloGameSession.HELM_ID));
            session.Depart();
            Assert.IsFalse(session.CanHireCrew(SoloGameSession.HELMSMAN_ID));
            Assert.IsFalse(session.HireCrew(SoloGameSession.SAILOR_ID));
            Assert.IsFalse(session.AssignCrew(SoloGameSession.HELMSMAN_ID, SoloGameSession.HELM_ID));
            Assert.IsTrue(session.HelmsmanAssigned, "В рейсе назначение сохраняется");
        }

        [Test]
        public void SavedSessionRestoresTheFullTavernPool()
        {
            var session = new SoloGameSession();
            DeliverContracts(session, 2);
            Earn(session, 300);
            Assert.IsTrue(session.HireCrew(SoloGameSession.HELMSMAN_ID));
            Assert.IsTrue(session.AssignCrew(SoloGameSession.HELMSMAN_ID, SoloGameSession.HELM_ID));
            SessionSave save = session.ToSave();
            var restored = new SoloGameSession();
            restored.ApplySave(save);
            Assert.IsFalse(restored.HasHelmsman);
            Assert.IsFalse(restored.HelmsmanAssigned);
            Assert.AreEqual(session.Coins, restored.Coins);
            Assert.IsTrue(restored.CanHireCrew(SoloGameSession.HELMSMAN_ID));
        }

        private static void DeliverOne(SoloGameSession session)
        {
            Assert.IsTrue(session.AcceptContract());
            FishContract contract = session.Contract;
            session.Depart();
            if (contract.Kind == ContractKind.Unique) Assert.IsTrue(session.TryStowUniqueFish());
            else for (int i = 0; i < contract.TargetCount; i++) session.CatchFish(contract.FishId);
            session.Dock();
            Assert.IsTrue(session.DeliverContract());
        }

        private static void DeliverContracts(SoloGameSession session, int count)
        {
            for (int i = 0; i < count; i++) DeliverOne(session);
        }

        private static void Earn(SoloGameSession session, long target)
        {
            int school = 1;
            while (session.Coins < target)
            {
                session.Depart();
                session.CatchSchool(school++, 100);
                session.Dock();
                Assert.IsTrue(session.Sell());
            }
        }
    }
}
