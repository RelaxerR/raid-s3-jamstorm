using NUnit.Framework;
using SecondCatch.Solo;

namespace SecondCatch.Tests
{
    /// <summary>Найм, срок работы, станции и открытие экипажа контрактами.</summary>
    public sealed class CrewVoyageTests
    {
        [Test]
        public void AllSixStationsKeepTheirPaidCrewAcrossShortVoyages()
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
                Assert.IsTrue(session.IsHired(member.Id), member.Id);
                Assert.AreEqual(member.Id, session.CrewAt(member.StationId), member.Id);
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
        public void PreDepartureSaveKeepsPaidCrewAndOnlyTheirChosenAssignments()
        {
            var session = new SoloGameSession();
            session.CheatSetContracts(2);
            session.CheatCoins(230);
            Assert.IsTrue(session.HireHelmsman());
            Assert.IsTrue(session.AssignHelmsman());
            Assert.IsTrue(session.HireCrew("crew.anna"));

            var restored = new SoloGameSession();
            restored.ApplySave(session.ToSave());
            Assert.AreEqual(0, restored.Coins);
            Assert.IsTrue(restored.HelmsmanAssigned);
            Assert.IsTrue(restored.IsHired("crew.anna"));
            Assert.IsTrue(restored.CanAssignCrew("crew.anna", SoloGameSession.SAIL_ID));
            Assert.IsFalse(restored.HireCrew("crew.anna"));
            Assert.IsTrue(restored.AssignCrew("crew.anna", SoloGameSession.SAIL_ID));
            restored.Depart();
            Assert.AreEqual("crew.anna", restored.CrewAt(SoloGameSession.SAIL_ID));
            restored.Dock();
            var afterVoyage = new SoloGameSession();
            afterVoyage.ApplySave(restored.ToSave());
            Assert.IsTrue(afterVoyage.IsHired("crew.anna"));
            Assert.IsTrue(afterVoyage.HelmsmanAssigned);
            Assert.AreEqual("crew.anna", afterVoyage.CrewAt(SoloGameSession.SAIL_ID));
        }

        [Test]
        public void EachPaidMemberFinishesTheCurrentVoyageAndExpiresAtTheirOwnTime()
        {
            long now = 1_700_000_000;
            var session = new SoloGameSession(() => now);
            session.CheatSetContracts(2);
            session.CheatCoins(360);
            Assert.IsTrue(session.HireHelmsman());
            Assert.IsTrue(session.AssignHelmsman());
            now += 600;
            Assert.IsTrue(session.HireCrew("crew.anna"));
            Assert.IsTrue(session.AssignCrew("crew.anna", SoloGameSession.SAIL_ID));
            Assert.IsTrue(session.Depart());
            now += SoloGameSession.CrewHireSeconds - 600;
            Assert.IsTrue(session.TryGetCrewHireStatus(SoloGameSession.HELMSMAN_ID, out int remaining, out bool untilDock));
            Assert.AreEqual(0, remaining);
            Assert.IsTrue(untilDock);
            Assert.IsTrue(session.HelmsmanAssigned);
            Assert.IsTrue(session.TryGetCrewHireStatus("crew.anna", out remaining, out untilDock));
            Assert.AreEqual(600, remaining);
            Assert.IsFalse(untilDock);

            Assert.IsTrue(session.Dock());
            Assert.IsFalse(session.HasHelmsman);
            Assert.AreEqual("crew.anna", session.CrewAt(SoloGameSession.SAIL_ID));
            now += 600;
            Assert.IsFalse(session.IsHired("crew.anna"));
            Assert.IsTrue(session.CanHireCrew("crew.anna"));
            Assert.IsTrue(session.RefreshPortCrew());
            Assert.IsFalse(session.RefreshPortCrew());
            Assert.IsTrue(session.HireCrew("crew.anna"));
            Assert.IsNull(session.CrewAt(SoloGameSession.SAIL_ID));
            Assert.AreEqual(0, session.Coins);
        }

        [Test]
        public void AtSeaSavePreservesAbsoluteDeadlineAndRestartInPortDischargesAnExpiredMember()
        {
            long now = 1_700_000_000;
            var session = new SoloGameSession(() => now);
            session.CheatSetContracts(2);
            session.CheatCoins(100);
            session.HireHelmsman();
            session.AssignHelmsman();
            session.Depart();
            var atSea = session.ToSave();
            long expiry = atSea.portCrew[0].expiresAtUtc;
            now = expiry - 1;
            var restored = new SoloGameSession(() => now);
            restored.ApplySave(atSea);
            Assert.IsTrue(restored.HelmsmanAssigned);
            Assert.IsTrue(restored.TryGetCrewHireStatus(SoloGameSession.HELMSMAN_ID, out int remaining, out bool untilDock));
            Assert.AreEqual(1, remaining);
            Assert.IsFalse(untilDock);
            now = expiry;
            Assert.IsTrue(restored.Depart());
            Assert.IsFalse(restored.HasHelmsman, "Expired in port immediately before departure");
            restored.ApplySave(atSea);
            Assert.IsFalse(restored.HasHelmsman);
            Assert.IsFalse(restored.TryGetCrewHireStatus(SoloGameSession.HELMSMAN_ID, out _, out _));
            Assert.AreEqual(0, restored.Coins);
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
