using System;
using System.Collections.Generic;

namespace SecondCatch.Solo
{
    public sealed class FishBarrel
    {
        public string FishId { get; private set; }
        public int Capacity => 100;
        public int Count { get; private set; }

        internal int Add(string fishId, int requested)
        {
            int accepted = Math.Min(requested, Capacity - Count);
            if (accepted == 0) return 0;
            FishId = fishId;
            Count += accepted;
            return accepted;
        }

        internal void Remove(int count)
        {
            Count -= count;
            if (Count == 0) FishId = null;
        }
    }

    public sealed class FishCargo
    {
        public const string AzureFish = "fish.greybox";
        public const string AmberFish = "fish.amber";
        // Третий вид (ГД 2026-12-09, #26): хищная зубатка с дальних маршрутных косяков.
        public const string PredatorFish = "fish.predator";
        public const int SpeciesCount = 3;

        // Старт с одной бочкой (ГД 2026-12-08): вторая и третья покупаются в верфи.
        public FishBarrel First { get; } = new();
        public FishBarrel Second { get; private set; }
        public FishBarrel Extra { get; private set; }
        public bool HasSecondBarrel => Second != null;
        public bool HasExtraBarrel => Extra != null;
        public int Capacity => First.Capacity + (Second?.Capacity ?? 0) + (Extra?.Capacity ?? 0);
        public int Count => First.Count + (Second?.Count ?? 0) + (Extra?.Count ?? 0);
        public bool IsFull => Count == Capacity;

        public IEnumerable<FishBarrel> Barrels
        {
            get
            {
                yield return First;
                if (Second != null) yield return Second;
                if (Extra != null) yield return Extra;
            }
        }

        public FishBarrel GetBarrel(int index) => index switch { 0 => First, 1 => Second, 2 => Extra, _ => null };

        public static int SpeciesIndex(string fishId) => fishId switch
        {
            AzureFish => 0,
            AmberFish => 1,
            PredatorFish => 2,
            _ => -1
        };

        public static string SpeciesId(int index) => index switch
        {
            0 => AzureFish,
            1 => AmberFish,
            2 => PredatorFish,
            _ => null
        };

        public static string SpeciesName(string fishId) => fishId switch
        {
            AzureFish => "Лазурная",
            AmberFish => "Янтарная",
            PredatorFish => "Зубатка",
            _ => "пусто"
        };

        public FishBarrel FindBarrel(string fishId)
        {
            if (fishId == null) return null;
            if (First.FishId == fishId) return First;
            if (Second != null && Second.FishId == fishId) return Second;
            return Extra != null && Extra.FishId == fishId ? Extra : null;
        }

        internal int Add(string fishId, int requested, out int barrelIndex)
        {
            barrelIndex = -1;
            if (SpeciesIndex(fishId) < 0 || requested <= 0) return 0;
            int emptyIndex = -1;
            for (int index = 0; index <= 2; index++)
            {
                FishBarrel barrel = GetBarrel(index);
                if (barrel == null) continue;
                if (barrel.FishId == fishId && barrel.Count < barrel.Capacity)
                {
                    barrelIndex = index;
                    return barrel.Add(fishId, requested);
                }
                if (emptyIndex < 0 && barrel.Count == 0) emptyIndex = index;
            }
            if (emptyIndex < 0) return 0;
            barrelIndex = emptyIndex;
            return GetBarrel(emptyIndex).Add(fishId, requested);
        }

        internal bool AddSecondBarrel()
        {
            if (Second != null) return false;
            Second = new FishBarrel();
            return true;
        }

        internal bool AddExtraBarrel()
        {
            if (Extra != null) return false;
            Extra = new FishBarrel();
            return true;
        }

        internal void Clear()
        {
            First.Remove(First.Count);
            Second?.Remove(Second.Count);
            Extra?.Remove(Extra.Count);
        }

        internal void LoseHalf()
        {
            int totalLoss = (Count + 1) / 2;
            int firstLoss = Math.Min(totalLoss, (First.Count + 1) / 2);
            First.Remove(firstLoss);
            int remaining = totalLoss - firstLoss;
            if (Second != null)
            {
                int secondLoss = Math.Min(remaining, Second.Count);
                Second.Remove(secondLoss);
                remaining -= secondLoss;
            }
            if (remaining > 0 && Extra != null) Extra.Remove(Math.Min(remaining, Extra.Count));
        }
    }
}
