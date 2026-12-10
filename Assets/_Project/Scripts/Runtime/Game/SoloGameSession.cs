using System;
using System.Collections.Generic;

namespace SecondCatch.Solo
{
    public enum VoyagePhase { InPort, AtSea, AwaitingReturn }

    public enum DeckFishStoreResult { Unavailable, Stored, Full, Incompatible }

    internal sealed class LooseFish
    {
        public readonly string FishId;
        public readonly float RaisedAt;
        public bool OnDeck { get; private set; } = true;

        public LooseFish(string fishId, float raisedAt)
        {
            FishId = fishId;
            RaisedAt = raisedAt;
        }

        public void Remove() => OnDeck = false;
    }

    /// <summary>Единственный источник состояния текущей одиночной игры, без зависимости от сцен.</summary>
    public sealed class SoloGameSession
    {
        private readonly Dictionary<int, float> _collectedSchools = new();
        private readonly Dictionary<int, int> _schoolCatch = new();

        private readonly int[] _netFish = new int[FishCargo.SpeciesCount];
        private readonly List<LooseFish> _deckFish = new();
        internal IReadOnlyList<LooseFish> DeckFish => _deckFish;
        public int VoyageLayoutSeed { get; private set; }

        // Independent streams keep school availability stable when another spot is added.
        internal uint FishingSpotRoll(int spotId)
        {
            unchecked
            {
                uint value = (uint)VoyageLayoutSeed + (uint)spotId * 2654435761u;
                value ^= value >> 16;
                value *= 2246822519u;
                value ^= value >> 13;
                value *= 3266489917u;
                return value ^ (value >> 16);
            }
        }

        internal int OptionalSchoolPercent => Cargo.HasExtraBarrel ? 90 : Cargo.HasSecondBarrel ? 78 : 60;
        internal int OptionalCrimsonPercent => HarpoonOwned ? 65 + LineLevel * 8 : 48;

        internal float VoyageSeconds { get; private set; }

        public int NetFishCount
        {
            get
            {
                int count = 0;
                for (int species = 0; species < _netFish.Length; species++) count += _netFish[species];
                return count;
            }
        }
        public int DeckFishCount => _deckFish.Count;

        public int DeckCount(string fishId)
        {
            int count = 0;
            foreach (LooseFish fish in _deckFish)
                if (fish.FishId == fishId) count++;
            return count;
        }

        public FishContract Contract { get; } = new();
        public BoatState Boat { get; } = new BoatState();
        public FishCargo Cargo { get; } = new FishCargo();
        public int UniqueFishCount { get; private set; }
        public int UniqueFishCapacity => Boat.UniqueFishCapacity;
        public bool UniqueFishFull => UniqueFishCount >= UniqueFishCapacity;
        public bool UniqueFishCaughtThisVoyage { get; private set; }
        public VoyagePhase Phase { get; private set; }
        public bool AtSea => Phase == VoyagePhase.AtSea;
        public bool InPort => Phase == VoyagePhase.InPort;
        public int LastCargoLost { get; private set; }
        public long Coins { get; private set; }
        public int Wood { get; private set; }
        public int WoodPrice { get; }
        private readonly StationAssignment _crewStations = new();
        private readonly Dictionary<string, long> _crewExpiresAt = new();
        private readonly Func<long> _utcNow;
        public const int CrewHireSeconds = 45 * 60;
        private const long StoryCrew = 0;
        public const int HELMSMAN_PRICE = 100;
        public const string HELMSMAN_ID = "crew.ivan";
        public const string HELM_ID = "helm.1";
        public const string NET_ID = "net.1";
        public const string SAIL_ID = "sail.1";
        public const string HARPOON_ID = "harpoon.1";
        public const string REPAIR_ID = "repair.1";
        public const int SAILOR_PRICE = 120;
        public const string SAILOR_ID = "crew.mira";
        public const string BARREL_ID = "barrel.1";

        public int ContractsDelivered { get; private set; }

        public bool IsHired(string crewId) =>
            crewId != null && _crewExpiresAt.TryGetValue(crewId, out long expiry)
            && (!InPort || expiry == StoryCrew || expiry > _utcNow());

        public string CrewAt(string stationId)
        {
            string member = _crewStations.OperatorAt(stationId);
            return IsHired(member) ? member : null;
        }

        /// <summary>Paid crew only. After expiry at sea the station stays staffed until the next docking.</summary>
        public bool TryGetCrewHireStatus(string crewId, out int remainingSeconds, out bool worksUntilDock)
        {
            remainingSeconds = 0;
            worksUntilDock = false;
            if (crewId == null || !_crewExpiresAt.TryGetValue(crewId, out long expiry) || expiry == StoryCrew)
                return false;
            remainingSeconds = (int)Math.Clamp(expiry - _utcNow(), 0L, (long)int.MaxValue);
            worksUntilDock = !InPort && remainingSeconds == 0;
            return remainingSeconds > 0 || worksUntilDock;
        }

        public bool IsUnlocked(CrewMember member) => member != null && ContractsDelivered >= member.UnlockContracts;

        public bool CanHireCrew(string crewId)
        {
            CrewMember member = CrewRoster.Member(crewId);
            // Фома не наймается без купленного гарпуна: иначе 200 монет уходят на бесполезного матроса (ГД 2026-12-09).
            return InPort && member != null && IsUnlocked(member) && !IsHired(crewId) && Coins >= member.Price
                && (member.StationId != HARPOON_ID || HarpoonOwned);
        }

        public bool CanAssignCrew(string crewId, string stationId)
        {
            CrewMember member = CrewRoster.Member(crewId);
            return InPort && member != null && IsHired(crewId) && member.StationId == stationId
                && CrewAt(stationId) == null;
        }

        public bool HireCrew(string crewId)
        {
            if (!CanHireCrew(crewId)) return false;
            ReleaseFinishedCrew(includeExpired: true);
            Coins -= CrewRoster.Member(crewId).Price;
            _crewExpiresAt[crewId] = _utcNow() + CrewHireSeconds;
            Revision++;
            return true;
        }

        public bool AssignCrew(string crewId, string stationId)
        {
            if (!CanAssignCrew(crewId, stationId) || !_crewStations.Assign(crewId, stationId)) return false;
            Revision++;
            OnStationAssigned?.Invoke(crewId, stationId);
            return true;
        }

        private bool ReleaseFinishedCrew(bool includeExpired)
        {
            if (_crewExpiresAt.Count == 0) return false;
            bool changed = false;
            long now = _utcNow();
            foreach (CrewMember member in CrewRoster.All)
            {
                if (!_crewExpiresAt.TryGetValue(member.Id, out long expiry)) continue;
                if (expiry != StoryCrew && (!includeExpired || expiry > now)) continue;
                _crewStations.Release(member.Id);
                _crewExpiresAt.Remove(member.Id);
                changed = true;
            }
            return changed;
        }

        internal bool RefreshPortCrew()
        {
            if (!InPort || !ReleaseFinishedCrew(includeExpired: true)) return false;
            Revision++;
            return true;
        }

        public bool HasHelmsman => IsHired(HELMSMAN_ID);
        public bool HelmsmanAssigned => CrewAt(HELM_ID) == HELMSMAN_ID;
        public bool CanHireHelmsman => CanHireCrew(HELMSMAN_ID);
        public bool CanAssignHelmsman => CanAssignCrew(HELMSMAN_ID, HELM_ID);
        public bool HasSailor => IsHired(SAILOR_ID);
        public bool SailorAssigned => CrewAt(BARREL_ID) == SAILOR_ID;
        public bool CanHireSailor => CanHireCrew(SAILOR_ID);
        public bool CanAssignSailor => CanAssignCrew(SAILOR_ID, BARREL_ID);

        public long Revision { get; private set; }
        public const int AZURE_FISH_PRICE = 3;
        public const int AMBER_FISH_PRICE = 5;
        public const int PREDATOR_FISH_PRICE = 12;
        public const string UNIQUE_FISH_ID = "fish.crimson";
        public const int UNIQUE_FISH_PRICE = 100;
        public const int DEFAULT_WOOD_PRICE = 15;
        public const int EXTRA_BARREL_PRICE = 150;
        public const int HARPOON_LINE_FIN_COST = 1;
        public static readonly int[] SpeedUpgradePrices = { 50, 100, 150 };
        public static readonly int[] HullUpgradePrices = { 150, 300, 500 };
        public static readonly int[] ShipTierPrices = { 0, 600, 1800 };
        // Тиры за монеты + плавники + чешую (ГД 2026-12-08); числа — заглушки до баланса.
        public static readonly int[] ShipTierFins = { 0, 2, 5 };
        public static readonly int[] ShipTierScales = { 0, 5, 15 };
        // Баркас открывается финальным контрактом пула; Шхуна и улучшения тиров — RoadMap (ГД 2026-12-09).
        public bool TierUnlocked(int tier) => tier == 1 && ContractsDelivered >= FishContract.StageCount;
        public bool CanBuyShipTier => InPort && Boat.ShipTier < BoatState.MaxShipTier
            && TierUnlocked(Boat.ShipTier + 1)
            && Coins >= ShipTierPrices[Boat.ShipTier + 1]
            && CrimsonFins >= ShipTierFins[Boat.ShipTier + 1]
            && Scales >= ShipTierScales[Boat.ShipTier + 1];
        public bool BuyShipTier()
        {
            if (!CanBuyShipTier) return false;
            int next = Boat.ShipTier + 1;
            Coins -= ShipTierPrices[next];
            CrimsonFins -= ShipTierFins[next];
            Scales -= ShipTierScales[next];
            Boat.ShipTier++;
            Revision++;
            return true;
        }

        public static int PriceOf(string fishId) => fishId switch
        {
            FishCargo.AzureFish => AZURE_FISH_PRICE,
            FishCargo.AmberFish => AMBER_FISH_PRICE,
            FishCargo.PredatorFish => PREDATOR_FISH_PRICE,
            UNIQUE_FISH_ID => UNIQUE_FISH_PRICE,
            _ => 0
        };

        public int CrimsonFins { get; private set; }
        public int Scales { get; private set; }
        public void AddScales(int amount) { if (amount <= 0) return; Scales += amount; Revision++; }
        public bool HarpoonOwned { get; private set; }
        public int LineLevel { get; private set; }
        public bool HarpoonLineUpgraded => LineLevel > 0;
        // Сопротивление натяжению (ГД 2026-12-08): 3 тира, меньше множитель = крепче леска.
        public static readonly float[] LineResistance = { 1f, 0.7f, 0.45f, 0.25f };
        public static readonly int[] LineUpgradePrices = { 1, 2, 3 };
        public const int HARPOON_PRICE = 200;
        public const int SECOND_BARREL_PRICE = 100;
        // Порционное открытие функционала контрактами (ГД 2026-12-08).
        public bool HarpoonUnlocked => ContractsDelivered >= 3;
        public bool CanBuyHarpoon => InPort && HarpoonUnlocked && !HarpoonOwned && Coins >= HARPOON_PRICE;
        public bool CanBuySecondBarrel => InPort && Boat.MaxBarrels >= 2 && ContractsDelivered >= 4 && !Cargo.HasSecondBarrel && Coins >= SECOND_BARREL_PRICE;
        // Леска улучшается только при купленном гарпуне (ГД 2026-12-08).
        public bool CanBuyHarpoonLineUpgrade => InPort && HarpoonOwned && ContractsDelivered >= 4 && LineLevel < 3 && CrimsonFins >= LineUpgradePrices[LineLevel];
        public bool CanBuyExtraBarrel => InPort && ContractsDelivered >= 4 && Boat.MaxBarrels >= 3 && Cargo.HasSecondBarrel && !Cargo.HasExtraBarrel && Coins >= EXTRA_BARREL_PRICE;
        public bool CanBuyHullUpgrade => InPort && Boat.HullLevel < BoatState.MaxHullLevel
            && Coins >= HullUpgradePrices[Boat.HullLevel];

        public SoloGameSession(int woodPrice = DEFAULT_WOOD_PRICE)
            : this(() => DateTimeOffset.UtcNow.ToUnixTimeSeconds(), woodPrice) { }

        internal SoloGameSession(Func<long> utcNow, int woodPrice = DEFAULT_WOOD_PRICE)
        {
            _utcNow = utcNow;
            WoodPrice = Math.Max(1, woodPrice);
        }

        public bool Depart()
        {
            if (!InPort) return false;
            ReleaseFinishedCrew(includeExpired: true);
            VoyageLayoutSeed = VoyageLayoutSeed == 0 ? Guid.NewGuid().GetHashCode() | 1
                : unchecked(VoyageLayoutSeed * 1664525 + 1013904223);
            _collectedSchools.Clear();
            _schoolCatch.Clear();
            VoyageSeconds = 0f;
            UniqueFishCaughtThisVoyage = false;
            Phase = VoyagePhase.AtSea; Revision++; return true;
        }
        public bool Dock()
        {
            if (InPort) return false;
            ClearLooseFish();
            ReleaseFinishedCrew(includeExpired: true);
            Phase = VoyagePhase.InPort; Revision++; return true;
        }

        /// <summary>Обучение: спасённый моряк встаёт на станцию без найма в порту.</summary>
        public bool GrantCrew(string crewId, string stationId)
        {
            CrewMember member = CrewRoster.Member(crewId);
            if (member == null || !AtSea || member.StationId != stationId) return false;
            if (!_crewStations.Assign(crewId, stationId)) return false;
            _crewExpiresAt.TryAdd(crewId, StoryCrew);
            Revision++;
            OnStationAssigned?.Invoke(crewId, stationId);
            return true;
        }

        /// <summary>Обучение: после гибели респавн на чекпоинте, а не возврат в порт.</summary>
        public bool ResumeTutorialVoyage()
        {
            if (Phase != VoyagePhase.AwaitingReturn) return false;
            Phase = VoyagePhase.AtSea;
            Revision++;
            return true;
        }
        public bool CatchFish(string fishId) => CatchFish(fishId, 1, out _) == 1;

        private int CatchFish(string fishId, int requested, out int barrelIndex)
        {
            barrelIndex = -1;
            if (!AtSea) return 0;
            int accepted = Cargo.Add(fishId, requested, out barrelIndex);
            if (accepted > 0) Revision++;
            return accepted;
        }

        public bool WasSchoolCollected(int schoolId) => _collectedSchools.ContainsKey(schoolId);

        internal void AdvanceVoyageTime(float seconds)
        {
            if (AtSea && seconds > 0f) VoyageSeconds += seconds;
        }

        internal bool TryRepopulateSchool(int schoolId, float delay)
        {
            if (!AtSea || !_collectedSchools.TryGetValue(schoolId, out float collectedAt)
                || VoyageSeconds - collectedAt < delay) return false;
            _collectedSchools.Remove(schoolId);
            _schoolCatch.Remove(schoolId);
            Revision++;
            return true;
        }

        public int CatchSchool(int schoolId, int requested)
        {
            if (schoolId <= 0 || WasSchoolCollected(schoolId)) return 0;
            int accepted = CatchFish(FishCargo.AzureFish, requested, out _);
            if (accepted > 0) _collectedSchools[schoolId] = VoyageSeconds;
            return accepted;
        }

        public int TakeSchoolIntoNet(int schoolId, int portion, int netCapacity, string fishId = FishCargo.AzureFish)
        {
            int species = FishCargo.SpeciesIndex(fishId);
            if (!AtSea || species < 0 || schoolId <= 0 || WasSchoolCollected(schoolId)) return 0;
            _schoolCatch.TryGetValue(schoolId, out int taken);
            int accepted = Math.Min(portion - taken, netCapacity - NetFishCount);
            if (accepted <= 0) return 0;

            taken += accepted;
            _schoolCatch[schoolId] = taken;
            if (taken == portion) _collectedSchools[schoolId] = VoyageSeconds;
            _netFish[species] += accepted;
            Revision++;
            return accepted;
        }

        public void SpillNetFish(int count)
        {
            int lost = Math.Min(count, NetFishCount);
            if (!AtSea || lost <= 0) return;
            // Keep the same total spill and distribute it according to the catch in the net.
            int total = NetFishCount;
            int remaining = lost;
            for (int species = 0; species < _netFish.Length; species++)
            {
                int share = (int)(((long)lost * _netFish[species] + total / 2) / total);
                share = Math.Min(share, Math.Min(_netFish[species], remaining));
                _netFish[species] -= share;
                remaining -= share;
            }
            // Остаток от округления добираем с непустых ячеек, чтобы суммарная утечка была точной.
            for (int species = 0; species < _netFish.Length && remaining > 0; species++)
            {
                int take = Math.Min(_netFish[species], remaining);
                _netFish[species] -= take;
                remaining -= take;
            }
            Revision++;
        }

        public void LandNetCatch() => LandNetCatch(VoyageSeconds);

        internal void LandNetCatch(float raisedAt)
        {
            if (!AtSea || NetFishCount == 0) return;
            for (int species = 0; species < _netFish.Length; species++)
            {
                string fishId = FishCargo.SpeciesId(species);
                for (int i = 0; i < _netFish[species]; i++)
                    _deckFish.Add(new LooseFish(fishId, raisedAt));
                _netFish[species] = 0;
            }
            Revision++;
        }

        public DeckFishStoreResult StoreDeckFish(string fishId) => StoreDeckFish(fishId, out _);

        public DeckFishStoreResult StoreDeckFish(string fishId, out int barrelIndex)
            => StoreDeckFish(fishId, null, out barrelIndex);

        internal DeckFishStoreResult StoreDeckFish(string fishId, LooseFish selected, out int barrelIndex)
        {
            barrelIndex = -1;
            if (!AtSea || DeckFishCount == 0) return DeckFishStoreResult.Unavailable;
            int species = FishCargo.SpeciesIndex(fishId);
            if (species < 0) return DeckFishStoreResult.Incompatible;
            int index = FindDeckFish(fishId, selected);
            if (index < 0) return DeckFishStoreResult.Unavailable;
            if (CatchFish(fishId, 1, out barrelIndex) == 0)
                return Cargo.IsFull ? DeckFishStoreResult.Full : DeckFishStoreResult.Incompatible;
            RemoveDeckFish(index);
            return DeckFishStoreResult.Stored;
        }

        public bool ReleaseBarrel(int index)
        {
            FishBarrel barrel = Cargo.GetBarrel(index);
            if (!AtSea || barrel == null || barrel.Count == 0) return false;
            barrel.Remove(barrel.Count);
            Revision++;
            return true;
        }

        public bool TryLoseDeckFish(string fishId) => TryLoseDeckFish(fishId, null);

        internal bool TryLoseDeckFish(string fishId, LooseFish selected)
        {
            int index = FindDeckFish(fishId, selected);
            if (!AtSea || index < 0) return false;
            RemoveDeckFish(index);
            Revision++;
            return true;
        }

        private int FindDeckFish(string fishId, LooseFish selected)
        {
            for (int i = 0; i < _deckFish.Count; i++)
                if (_deckFish[i].FishId == fishId && (selected == null || selected == _deckFish[i])) return i;
            return -1;
        }

        private void RemoveDeckFish(int index)
        {
            _deckFish[index].Remove();
            _deckFish.RemoveAt(index);
        }

        private void ClearLooseFish()
        {
            Array.Clear(_netFish, 0, _netFish.Length);
            foreach (LooseFish fish in _deckFish) fish.Remove();
            _deckFish.Clear();
        }

        public bool TryStowUniqueFish(bool replace = false)
        {
            if (!AtSea || (UniqueFishFull && !replace)) return false;
            if (!UniqueFishFull) UniqueFishCount++;
            UniqueFishCaughtThisVoyage = true;
            Revision++;
            return true;
        }

        public int ContractProgress
        {
            get
            {
                if (Contract.Kind == ContractKind.Unique)
                    return Math.Min(Contract.TargetCount, UniqueFishCount);
                int count = 0;
                foreach (FishBarrel barrel in Cargo.Barrels)
                    if (barrel.FishId == Contract.FishId) count += barrel.Count;
                return Math.Min(Contract.TargetCount, count);
            }
        }
        public bool CanAcceptContract => InPort && Contract.State == FishContractState.Available;
        public bool CanDeliverContract => InPort && Contract.State == FishContractState.Active
            && ContractProgress == Contract.TargetCount && Coins <= long.MaxValue - Contract.Reward;

        public bool AcceptContract()
        {
            if (!CanAcceptContract) return false;
            Contract.State = FishContractState.Active;
            Revision++;
            return true;
        }

        public bool DeliverContract()
        {
            if (!CanDeliverContract) return false;
            if (Contract.Kind == ContractKind.Unique)
            {
                UniqueFishCount -= Contract.TargetCount;
                CrimsonFins += Contract.TargetCount;
            }
            else
            {
                int left = Contract.TargetCount;
                foreach (FishBarrel barrel in Cargo.Barrels)
                {
                    if (left == 0) break;
                    if (barrel.FishId != Contract.FishId) continue;
                    int take = Math.Min(left, barrel.Count);
                    barrel.Remove(take);
                    left -= take;
                }
            }
            Coins += Contract.Reward;
            Contract.State = FishContractState.Closed;
            Contract.Advance();
            ContractsDelivered++;
            Revision++;
            return true;
        }

        public bool CanSell => InPort && SaleValue > 0 && Coins <= long.MaxValue - SaleValue;
        public long SaleValue
        {
            get
            {
                long value = UniqueSaleValue;
                foreach (FishBarrel barrel in Cargo.Barrels) value += (long)barrel.Count * PriceOf(barrel.FishId);
                return value - (long)ReservedForBulkSale * PriceOf(Contract.FishId);
            }
        }
        private int ReservedForBulkSale => Contract.State == FishContractState.Active ? ContractProgress : 0;
        private long UniqueSaleValue => (long)UniqueFishCount * UNIQUE_FISH_PRICE;
        public bool CanBuySpeedUpgrade => InPort && Boat.SpeedLevel < BoatState.MaxSpeedLevel
            && Coins >= SpeedUpgradePrices[Boat.SpeedLevel];
        public bool CanBuyWood => InPort && Coins >= WoodPrice && Wood < int.MaxValue;

        public bool Sell()
        {
            if (!CanSell) return false;
            Coins += SaleValue;
            int reserved = ReservedForBulkSale;
            int reservedTrophies = Contract.Kind == ContractKind.Unique ? reserved : 0;
            CrimsonFins += UniqueFishCount - reservedTrophies;
            UniqueFishCount = reservedTrophies;
            foreach (FishBarrel barrel in Cargo.Barrels)
            {
                int keep = barrel.FishId == Contract.FishId ? Math.Min(barrel.Count, reserved) : 0;
                barrel.Remove(barrel.Count - keep);
                reserved -= keep;
            }
            Revision++;
            return true;
        }

        public bool CanSellFish(string fishId) => fishId == UNIQUE_FISH_ID
            ? CanSellUnique
            : CanSellSpecies(fishId);

        private bool CanSellUnique => InPort && UniqueFishCount > 0 && Coins <= long.MaxValue - UniqueSaleValue;

        public bool SellFish(string fishId)
        {
            if (fishId == UNIQUE_FISH_ID)
            {
                if (!CanSellUnique) return false;
                Coins += UniqueSaleValue;
                CrimsonFins += UniqueFishCount;
                UniqueFishCount = 0;
                Revision++;
                return true;
            }

            if (!CanSellSpecies(fishId)) return false;
            Coins += SpeciesValue(fishId);
            foreach (FishBarrel barrel in Cargo.Barrels)
                if (barrel.FishId == fishId) barrel.Remove(barrel.Count);
            Revision++;
            return true;
        }

        private long SpeciesValue(string fishId)
        {
            long value = 0;
            foreach (FishBarrel barrel in Cargo.Barrels)
                if (barrel.FishId == fishId) value += (long)barrel.Count * PriceOf(fishId);
            return value;
        }

        private bool CanSellSpecies(string fishId) =>
            InPort && SpeciesValue(fishId) > 0 && Coins <= long.MaxValue - SpeciesValue(fishId);

        public bool HireHelmsman() => HireCrew(HELMSMAN_ID);
        public bool AssignHelmsman() => AssignCrew(HELMSMAN_ID, HELM_ID);
        public bool HireSailor() => HireCrew(SAILOR_ID);
        public bool AssignSailor() => AssignCrew(SAILOR_ID, BARREL_ID);

        public SessionSave ToSave() => new SessionSave
        {
            saveVersion = SessionSave.CurrentVersion,
            portCrew = SavePortCrew(), voyageLayoutSeed = VoyageLayoutSeed,
            coins = Coins, wood = Wood, speedLevel = Boat.SpeedLevel, hullLevel = Boat.HullLevel,
            shipTier = Boat.ShipTier, uniqueFish = UniqueFishCount, crimsonFins = CrimsonFins, scales = Scales,
            extraBarrel = Cargo.HasExtraBarrel, lineUpgraded = HarpoonLineUpgraded, lineLevel = LineLevel,
            harpoonOwned = HarpoonOwned, secondBarrel = Cargo.HasSecondBarrel,
            b0id = Cargo.First.FishId, b0 = Cargo.First.Count,
            b1id = Cargo.Second?.FishId, b1 = Cargo.Second?.Count ?? 0,
            bxid = Cargo.Extra?.FishId, bx = Cargo.Extra?.Count ?? 0,
            contractStage = Contract.Stage, contractState = (int)Contract.State,
            contractsDelivered = ContractsDelivered
        };

        private CrewReservation[] SavePortCrew()
        {
            if (_crewExpiresAt.Count == 0) return null;
            var reservations = new List<CrewReservation>(_crewExpiresAt.Count);
            foreach (CrewMember member in CrewRoster.All)
                if (_crewExpiresAt.TryGetValue(member.Id, out long expiry) && expiry != StoryCrew)
                    reservations.Add(new CrewReservation
                    {
                        id = member.Id, assigned = _crewStations.OperatorAt(member.StationId) == member.Id,
                        expiresAtUtc = expiry
                    });
            return reservations.ToArray();
        }

        public void ApplySave(SessionSave s)
        {
            if (s == null) return;
            VoyageLayoutSeed = s.voyageLayoutSeed;
            Coins = s.coins; Wood = s.wood;
            Boat.RestoreLevels(s.speedLevel, s.hullLevel, s.shipTier);
            UniqueFishCount = s.uniqueFish; CrimsonFins = s.crimsonFins; Scales = s.scales;
            LineLevel = s.lineLevel > 0 ? Math.Clamp(s.lineLevel, 0, 3) : (s.lineUpgraded ? 1 : 0);
            HarpoonOwned = s.harpoonOwned;
            // Миграция старых сохранений: вторая/третья бочки были у всех; восстанавливаем по наличию улова.
            if (s.secondBarrel || s.b1 > 0 || !string.IsNullOrEmpty(s.b1id)) Cargo.AddSecondBarrel();
            if (s.extraBarrel || s.bx > 0 || !string.IsNullOrEmpty(s.bxid)) Cargo.AddExtraBarrel();
            Cargo.Clear();
            if (s.b0 > 0 && FishCargo.SpeciesIndex(s.b0id) >= 0) Cargo.First.Add(s.b0id, s.b0);
            if (s.b1 > 0 && FishCargo.SpeciesIndex(s.b1id) >= 0) Cargo.Second.Add(s.b1id, s.b1);
            if (s.bx > 0 && FishCargo.SpeciesIndex(s.bxid) >= 0) Cargo.Extra.Add(s.bxid, s.bx);
            // Миграция цепочки v0.3.2 (8 стадий): зубатка вставлена на 5 и 8 — старый заказ сохраняет идентичность.
            int stage = s.contractStage;
            int delivered = s.contractsDelivered;
            if (s.saveVersion < 1 && stage >= 5)
            {
                stage = stage switch { 5 => 6, 6 => 7, 7 => 9, _ => stage };
                // Вставленные стадии легаси-профиль не пересдаёт: счётчик выравниваем по перенесённой позиции,
                // иначе финал закроет цепочку раньше 10 сдач и Баркас не откроется.
                if ((FishContractState)s.contractState != FishContractState.Closed)
                    delivered = Math.Max(delivered, stage);
                else if (stage == FishContract.StageCount - 1)
                    // Завершённая восьмиэтапная цепочка v0.3.2: финал уже оплачен — засчитываем всю новую цепочку,
                    // иначе игрок повторно сдаёт багряный трофей ради Баркаса.
                    delivered = FishContract.StageCount;
            }
            Contract.Restore(stage, (FishContractState)s.contractState);
            ContractsDelivered = delivered;
            // Миграция: старая завершённая цепочка (5 контрактов) — открываем следующий новый контракт, сохраняя сдачи.
            if (Contract.State == FishContractState.Closed && ContractsDelivered < FishContract.StageCount)
                Contract.Restore(ContractsDelivered, FishContractState.Available);
            foreach (CrewMember member in CrewRoster.All) _crewStations.Release(member.Id);
            _crewExpiresAt.Clear();
            long now = _utcNow();
            if (s.portCrew != null)
                foreach (CrewReservation reservation in s.portCrew)
                {
                    CrewMember member = CrewRoster.Member(reservation?.id);
                    if (member == null) continue;
                    long expiry = s.saveVersion == 2 ? now + CrewHireSeconds : reservation.expiresAtUtc;
                    if (expiry <= now) continue;
                    _crewExpiresAt[member.Id] = expiry;
                    if (reservation.assigned) _crewStations.Assign(member.Id, member.StationId);
                }
            Phase = VoyagePhase.InPort;
            Revision++;
        }

        public void AbandonVoyageCargo()
        {
            Cargo.Clear(); UniqueFishCount = 0; ClearLooseFish(); Revision++;
        }

        public event Action<string, string> OnStationAssigned;

        public bool BuySpeedUpgrade()
        {
            if (!CanBuySpeedUpgrade) return false;
            Coins -= SpeedUpgradePrices[Boat.SpeedLevel];
            Boat.SpeedLevel++;
            Revision++;
            return true;
        }

        public bool BuyHullUpgrade()
        {
            if (!CanBuyHullUpgrade) return false;
            Coins -= HullUpgradePrices[Boat.HullLevel];
            Boat.UpgradeHull();
            Revision++;
            return true;
        }

        public bool BuyHarpoon()
        {
            if (!CanBuyHarpoon) return false;
            Coins -= HARPOON_PRICE;
            HarpoonOwned = true;
            Revision++;
            return true;
        }

        public bool BuySecondBarrel()
        {
            if (!CanBuySecondBarrel) return false;
            Coins -= SECOND_BARREL_PRICE;
            Cargo.AddSecondBarrel();
            Revision++;
            return true;
        }

        public bool BuyExtraBarrel()
        {
            if (!CanBuyExtraBarrel) return false;
            Coins -= EXTRA_BARREL_PRICE;
            Cargo.AddExtraBarrel();
            Revision++;
            return true;
        }

        public bool BuyHarpoonLineUpgrade()
        {
            if (!CanBuyHarpoonLineUpgrade) return false;
            CrimsonFins -= LineUpgradePrices[LineLevel];
            LineLevel++;
            Revision++;
            return true;
        }

        public bool BuyWood()
        {
            if (!CanBuyWood) return false;
            Coins -= WoodPrice;
            Wood++;
            Revision++;
            return true;
        }

        // C2 (ГД 2026-12-08): доски, подтянутые гарпуном, пополняют запас древесины для ремонта.
        public void AddWood(int amount)
        {
            if (amount <= 0) return;
            Wood += amount;
            Revision++;
        }

        // Чит-панель разработчика (ГД 2026-12-08): быстрая проверка механик без гринда.
        public void CheatCoins(long amount) { Coins += amount; Revision++; }
        public void CheatFins(int amount) { CrimsonFins += amount; Revision++; }
        public void CheatScales(int amount) => AddScales(amount);
        public void CheatSetShipTier(int tier) { Boat.RestoreLevels(Boat.SpeedLevel, Boat.HullLevel, Math.Clamp(tier, 0, BoatState.MaxShipTier)); Revision++; }
        public void CheatAddSecondBarrel() { Cargo.AddSecondBarrel(); Revision++; }
        public void CheatUnlockHarpoon() { HarpoonOwned = true; Revision++; }
        public void CheatSetContracts(int count) { ContractsDelivered = Math.Clamp(count, 0, FishContract.StageCount); Revision++; }
        public void CheatMaxUpgrades()
        {
            HarpoonOwned = true; LineLevel = 3; ContractsDelivered = FishContract.StageCount;
            Boat.RestoreLevels(BoatState.MaxSpeedLevel, BoatState.MaxHullLevel, BoatState.MaxShipTier);
            if (!Cargo.HasSecondBarrel) Cargo.AddSecondBarrel();
            if (!Cargo.HasExtraBarrel) Cargo.AddExtraBarrel();
            Revision++;
        }
        public void CheatHireAll()
        {
            foreach (CrewMember member in CrewRoster.All)
            {
                _crewExpiresAt[member.Id] = _utcNow() + CrewHireSeconds;
                _crewStations.Assign(member.Id, member.StationId);
            }
            Revision++;
        }
        public void CheatFillCargo()
        {
            Cargo.Add(FishCargo.AzureFish, 100, out _);
            Cargo.Add(FishCargo.AmberFish, 100, out _);
            Revision++;
        }
        public void CheatCompleteContract()
        {
            if (Contract.Kind == ContractKind.Unique) UniqueFishCount = Contract.TargetCount;
            else foreach (FishBarrel barrel in Cargo.Barrels)
                if (barrel.FishId == Contract.FishId) { barrel.Remove(barrel.Count); }
            if (Contract.Kind == ContractKind.Species) Cargo.Add(Contract.FishId, Contract.TargetCount, out _);
            Contract.State = FishContractState.Active;
            Revision++;
        }

        public bool TrySpendWood()
        {
            if (Wood == 0) return false;
            Wood--;
            Revision++;
            return true;
        }

        /// <summary>Возвращает true при гибели. Штраф применяется до подтверждения возврата.</summary>
        public bool Damage(int amount, BoatZone? zone = null)
        {
            if (!AtSea || amount <= 0 || (zone.HasValue && !BoatState.IsZone(zone.Value))) return false;
            if (Boat.Damage(amount, zone) == 0) return false;
            bool sunk = Boat.Hp == 0;
            if (sunk)
            {
                int cargoBefore = Cargo.Count + UniqueFishCount;
                Boat.Respawn();
                Cargo.LoseHalf();
                UniqueFishCount /= 2;
                ClearLooseFish();
                LastCargoLost = cargoBefore - Cargo.Count - UniqueFishCount;
                ReleaseFinishedCrew(includeExpired: false);
                Phase = VoyagePhase.AwaitingReturn;
            }
            Revision++; return sunk;
        }

        public bool TryRepairZone(BoatZone zone)
        {
            if (!AtSea || !Boat.IsZoneDamaged(zone) || !TrySpendWood()) return false;
            Boat.Repair(zone);
            return true;
        }
    }
}
