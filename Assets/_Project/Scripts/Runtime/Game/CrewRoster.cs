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
        // Лестница автоматизаций (ГД 2026-12-09, вечер): 1 парус, 2 руль/гребля, 3 покупка гарпуна,
        // 4 бочка+автобочка+леска, 5 сеть, 6 гарпун, 7 ремонт; 10 — покупка Баркаса.
        public static readonly CrewMember[] All =
        {
            new CrewMember(SoloGameSession.HELMSMAN_ID, "Иван", SoloGameSession.HELM_ID, "Руль",
                "Сохраняет угол руля и гребёт вперёд", SoloGameSession.HELMSMAN_PRICE, 2),
            new CrewMember("crew.foma", "Фома", SoloGameSession.HARPOON_ID, "Гарпун",
                "Бьёт багряную рыбу и вываживает сам", 200, 6),
            new CrewMember("crew.anna", "Анна", SoloGameSession.SAIL_ID, "Парус",
                "Колесо мыши меняет положение паруса", 130, 1),
            new CrewMember(SoloGameSession.SAILOR_ID, "Мира", SoloGameSession.BARREL_ID, "Бочка",
                "Собирает рыбу с палубы в бочку", SoloGameSession.SAILOR_PRICE, 4),
            new CrewMember("crew.petr", "Пётр", SoloGameSession.NET_ID, "Сеть",
                "Держит сеть в воде и поднимает улов", 140, 5),
            new CrewMember("crew.luka", "Боцман", SoloGameSession.REPAIR_ID, "Ремонт",
                "Чинит пробоины древесиной", 160, 7),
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
