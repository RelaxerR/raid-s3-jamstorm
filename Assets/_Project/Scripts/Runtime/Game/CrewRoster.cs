namespace SecondCatch.Solo
{
    /// <summary>Член пула таверны: станция, цена найма на рейс и разблокировка контрактами.</summary>
    public sealed class CrewMember
    {
        public string Id { get; }
        public string Name { get; }
        public string StationId { get; }
        public string StationLabel { get; }
        public string Description { get; }
        public int Price { get; }
        public int UnlockContracts { get; }

        public CrewMember(string id, string name, string stationId, string stationLabel,
            string description, int price, int unlockContracts)
        {
            Id = id;
            Name = name;
            StationId = stationId;
            StationLabel = stationLabel;
            Description = description;
            Price = price;
            UnlockContracts = unlockContracts;
        }
    }

    /// <summary>Пул найма на рейс. После возвращения в порт или гибели судна нанятые возвращаются сюда.</summary>
    public static class CrewRoster
    {
        // Порядок открытия (ГД 2026-12-08): гарпун раньше сети, парус раньше бочки, ремонт последним.
        // Иван открывается первым контрактом (ГД 2026-12-09).
        public static readonly CrewMember[] All =
        {
            new CrewMember(SoloGameSession.HELMSMAN_ID, "Иван", SoloGameSession.HELM_ID, "Руль",
                "Сохраняет угол руля и гребёт вперёд", SoloGameSession.HELMSMAN_PRICE, 1),
            new CrewMember("crew.foma", "Фома", SoloGameSession.HARPOON_ID, "Гарпун",
                "Бьёт багряную рыбу и вываживает сам", 200, 1),
            new CrewMember("crew.anna", "Анна", SoloGameSession.SAIL_ID, "Парус",
                "Колесо мыши меняет положение паруса", 130, 2),
            new CrewMember(SoloGameSession.SAILOR_ID, "Мира", SoloGameSession.BARREL_ID, "Бочка",
                "Собирает рыбу с палубы в бочку", SoloGameSession.SAILOR_PRICE, 3),
            new CrewMember("crew.petr", "Пётр", SoloGameSession.NET_ID, "Сеть",
                "Держит сеть в воде и поднимает улов", 140, 4),
            new CrewMember("crew.luka", "Боцман", SoloGameSession.REPAIR_ID, "Ремонт",
                "Чинит пробоины древесиной", 160, 5),
        };

        public static CrewMember Member(string id)
        {
            if (id == null) return null;
            foreach (CrewMember member in All)
                if (member.Id == id) return member;
            return null;
        }
    }
}
