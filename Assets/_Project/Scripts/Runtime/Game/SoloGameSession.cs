using System;
using System.Collections.Generic;

namespace SecondCatch.Solo
{
    public enum DeckFishStoreResult { Unavailable, Stored, Full, Incompatible }

    /// <summary>Единственный источник состояния текущей одиночной игры, без зависимости от сцен.</summary>
    public sealed class SoloGameSession
    {
        private readonly HashSet<int> _collectedSchools = new();
        private readonly Dictionary<int, int> _schoolCatch = new();

        private readonly int[] _netFish = new int[FishCargo.SpeciesCount];
        private readonly int[] _deckFish = new int[FishCargo.SpeciesCount];

        public int NetFishCount => _netFish[0] + _netFish[1];
        public int DeckFishCount => _deckFish[0] + _deckFish[1];

        public int DeckCount(string fishId)
        {
            int species = FishCargo.SpeciesIndex(fishId);
            return species < 0 ? 0 : _deckFish[species];
        }

        public FishContract Contract { get; } = new();
        public BoatState Boat { get; } = new BoatState();
        public FishCargo Cargo { get; } = new FishCargo();
        public int UniqueFishCount { get; private set; }
        public int UniqueFishCapacity => Boat.UniqueFishCapacity;
        public bool UniqueFishFull => UniqueFishCount >= UniqueFishCapacity;
        public bool UniqueFishCaughtThisVoyage { get; private set; }
        public bool AtSea { get; private set; }
        public long Coins { get; private set; }
        public int Wood { get; private set; }
        public int WoodPrice { get; }
        private readonly StationAssignment _crewStations = new();
        public const int HELMSMAN_PRICE = 100;
        public const string HELMSMAN_ID = "crew.ivan";
        public const string HELM_ID = "helm.1";
        public bool HasHelmsman { get; private set; }
        public bool HelmsmanAssigned => _crewStations.OperatorAt(HELM_ID) == HELMSMAN_ID;
        public bool CanHireHelmsman => !AtSea && !HasHelmsman && Coins >= HELMSMAN_PRICE;
        public bool CanAssignHelmsman => !AtSea && HasHelmsman && !HelmsmanAssigned;

        public long Revision { get; private set; }
        public const int AZURE_FISH_PRICE = 3;
        public const int AMBER_FISH_PRICE = 5;
        public const string UNIQUE_FISH_ID = "fish.crimson";
        public const int UNIQUE_FISH_PRICE = 100;
        public const int DEFAULT_WOOD_PRICE = 15;
        public const int EXTRA_BARREL_PRICE = 150;
        public const int HARPOON_LINE_FIN_COST = 1;
        public static readonly int[] SpeedUpgradePrices = { 50, 100, 150 };
        public static readonly int[] HullUpgradePrices = { 150, 300, 500 };

        public static int PriceOf(string fishId) => fishId switch
        {
            FishCargo.AzureFish => AZURE_FISH_PRICE,
            FishCargo.AmberFish => AMBER_FISH_PRICE,
            UNIQUE_FISH_ID => UNIQUE_FISH_PRICE,
            _ => 0
        };

        public int CrimsonFins { get; private set; }
        public bool HarpoonLineUpgraded { get; private set; }
        public bool CanBuyHarpoonLineUpgrade => !AtSea && !HarpoonLineUpgraded && CrimsonFins >= HARPOON_LINE_FIN_COST;
        public bool CanBuyExtraBarrel => !AtSea && !Cargo.HasExtraBarrel && Coins >= EXTRA_BARREL_PRICE;
        public bool CanBuyHullUpgrade => !AtSea && Boat.HullLevel < BoatState.MaxHullLevel
            && Coins >= HullUpgradePrices[Boat.HullLevel];

        public SoloGameSession(int woodPrice = DEFAULT_WOOD_PRICE)
        {
            WoodPrice = Math.Max(1, woodPrice);
        }

        public bool Depart()
        {
            if (AtSea) return false;
            _collectedSchools.Clear();
            _schoolCatch.Clear();
            UniqueFishCaughtThisVoyage = false;
            AtSea = true; Revision++; return true;
        }
        public bool Dock()
        {
            if (!AtSea) return false;
            ClearLooseFish();
            AtSea = false; Revision++; return true;
        }
        public bool CatchFish(string fishId) => CatchFish(fishId, 1) == 1;

        private int CatchFish(string fishId, int requested)
        {
            if (!AtSea) return 0;
            int accepted = Cargo.Add(fishId, requested);
            if (accepted > 0) Revision++;
            return accepted;
        }

        public bool WasSchoolCollected(int schoolId) => _collectedSchools.Contains(schoolId);

        public int CatchSchool(int schoolId, int requested)
        {
            if (schoolId <= 0 || WasSchoolCollected(schoolId)) return 0;
            int accepted = CatchFish(FishCargo.AzureFish, requested);
            if (accepted > 0) _collectedSchools.Add(schoolId);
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
            if (taken == portion) _collectedSchools.Add(schoolId);
            _netFish[species] += accepted;
            Revision++;
            return accepted;
        }

        public void SpillNetFish(int count)
        {
            int lost = Math.Min(count, NetFishCount);
            if (!AtSea || lost <= 0) return;
            // Keep the same total spill and distribute it according to the catch in the net.
            int azureLost = (int)(((long)lost * _netFish[0] + NetFishCount / 2) / NetFishCount);
            _netFish[0] -= azureLost;
            _netFish[1] -= lost - azureLost;
            Revision++;
        }

        public void LandNetCatch()
        {
            if (!AtSea || NetFishCount == 0) return;
            for (int species = 0; species < _netFish.Length; species++)
            {
                _deckFish[species] += _netFish[species];
                _netFish[species] = 0;
            }
            Revision++;
        }

        public DeckFishStoreResult StoreDeckFish(string fishId)
        {
            if (!AtSea || DeckFishCount == 0) return DeckFishStoreResult.Unavailable;
            int species = FishCargo.SpeciesIndex(fishId);
            if (species < 0) return DeckFishStoreResult.Incompatible;
            if (_deckFish[species] == 0) return DeckFishStoreResult.Unavailable;
            if (!CatchFish(fishId)) return DeckFishStoreResult.Full;
            _deckFish[species]--;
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

        public bool TryLoseDeckFish(string fishId)
        {
            int species = FishCargo.SpeciesIndex(fishId);
            if (!AtSea || species < 0 || _deckFish[species] == 0) return false;
            _deckFish[species]--;
            Revision++;
            return true;
        }

        private void ClearLooseFish()
        {
            Array.Clear(_netFish, 0, _netFish.Length);
            Array.Clear(_deckFish, 0, _deckFish.Length);
        }

        public bool TryStowUniqueFish(bool replace = false)
        {
            if (!AtSea || (!replace && (UniqueFishCaughtThisVoyage || UniqueFishFull))) return false;
            if (!UniqueFishFull) UniqueFishCount++;
            UniqueFishCaughtThisVoyage = true;
            Revision++;
            return true;
        }

        public int ContractProgress
        {
            get
            {
                int count = 0;
                foreach (FishBarrel barrel in Cargo.Barrels)
                    if (barrel.FishId == Contract.FishId) count += barrel.Count;
                return Math.Min(FishContract.Target, count);
            }
        }
        public bool CanAcceptContract => !AtSea && Contract.State == FishContractState.Available;
        public bool CanDeliverContract => !AtSea && Contract.State == FishContractState.Active
            && ContractProgress == FishContract.Target && Coins <= long.MaxValue - Contract.Reward;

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
            int left = FishContract.Target;
            foreach (FishBarrel barrel in Cargo.Barrels)
            {
                if (left == 0) break;
                if (barrel.FishId != Contract.FishId) continue;
                int take = Math.Min(left, barrel.Count);
                barrel.Remove(take);
                left -= take;
            }
            Coins += Contract.Reward;
            Contract.State = FishContractState.Closed;
            Contract.Advance();
            Revision++;
            return true;
        }

        public bool CanSell => !AtSea && SaleValue > 0 && Coins <= long.MaxValue - SaleValue;
        public long SaleValue
        {
            get
            {
                long value = UniqueSaleValue;
                foreach (FishBarrel barrel in Cargo.Barrels) value += (long)barrel.Count * PriceOf(barrel.FishId);
                return value;
            }
        }
        private long UniqueSaleValue => (long)UniqueFishCount * UNIQUE_FISH_PRICE;
        public bool CanBuySpeedUpgrade => !AtSea && Boat.SpeedLevel < BoatState.MaxSpeedLevel
            && Coins >= SpeedUpgradePrices[Boat.SpeedLevel];
        public bool CanBuyWood => !AtSea && Coins >= WoodPrice && Wood < int.MaxValue;

        public bool Sell()
        {
            if (!CanSell) return false;
            Coins += SaleValue;
            CrimsonFins += UniqueFishCount;
            Cargo.Clear();
            UniqueFishCount = 0;
            Revision++;
            return true;
        }

        public bool CanSellFish(string fishId) => fishId == UNIQUE_FISH_ID
            ? CanSellUnique
            : CanSellSpecies(fishId);

        private bool CanSellUnique => !AtSea && UniqueFishCount > 0 && Coins <= long.MaxValue - UniqueSaleValue;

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
            !AtSea && SpeciesValue(fishId) > 0 && Coins <= long.MaxValue - SpeciesValue(fishId);

        public bool HireHelmsman()
        {
            if (!CanHireHelmsman) return false;
            Coins -= HELMSMAN_PRICE;
            HasHelmsman = true;
            Revision++;
            return true;
        }

        public bool AssignHelmsman()
        {
            if (!CanAssignHelmsman || !_crewStations.Assign(HELMSMAN_ID, HELM_ID)) return false;
            Revision++;
            OnStationAssigned?.Invoke(HELMSMAN_ID, HELM_ID);
            return true;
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
            CrimsonFins -= HARPOON_LINE_FIN_COST;
            HarpoonLineUpgraded = true;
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

        public bool TrySpendWood()
        {
            if (Wood == 0) return false;
            Wood--;
            Revision++;
            return true;
        }

        /// <summary>Возвращает true при гибели. Портовую сцену загружает контроллер рейса.</summary>
        public bool Damage(int amount, BoatZone? zone = null)
        {
            if (!AtSea || amount <= 0 || (zone.HasValue && !BoatState.IsZone(zone.Value))) return false;
            if (Boat.Damage(amount, zone) == 0) return false;
            bool sunk = Boat.Hp == 0;
            if (sunk)
            {
                Boat.Respawn();
                Cargo.LoseHalf();
                UniqueFishCount /= 2;
                ClearLooseFish();
                AtSea = false;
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
