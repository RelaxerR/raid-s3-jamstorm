using System;

namespace SecondCatch.Solo
{
    public enum FishContractState { Available, Active, Closed }

    public enum ContractKind { Species, Unique }

    /// <summary>Цепочка портового мастера: обычная рыба, крупные партии и багряный трофей.</summary>
    public sealed class FishContract
    {
        public const int PremiumPercent = 20;
        public const int Target = 10;
        public const int StageCount = 10;

        // Расширенная цепочка (ГД 2026-12-08): контракты порционно открывают функционал.
        // Зубатка на высоких тирах финансирует финальные улучшения (ГД 2026-12-09, #26).
        private static readonly (string FishId, int Count, ContractKind Kind)[] Stages =
        {
            (FishCargo.AzureFish, 10, ContractKind.Species),
            (FishCargo.AmberFish, 10, ContractKind.Species),
            (FishCargo.AzureFish, 25, ContractKind.Species),
            (FishCargo.AmberFish, 25, ContractKind.Species),
            (SoloGameSession.UNIQUE_FISH_ID, 1, ContractKind.Unique),
            (FishCargo.PredatorFish, 15, ContractKind.Species),
            (FishCargo.AzureFish, 40, ContractKind.Species),
            (FishCargo.AmberFish, 40, ContractKind.Species),
            (FishCargo.PredatorFish, 30, ContractKind.Species),
            (SoloGameSession.UNIQUE_FISH_ID, 1, ContractKind.Unique),
        };

        public int Stage { get; internal set; }
        public FishContractState State { get; internal set; }
        public string FishId => Stages[Stage].FishId;
        public int TargetCount => Stages[Stage].Count;
        public ContractKind Kind => Stages[Stage].Kind;
        public string DisplayName => Kind == ContractKind.Unique ? "Багряная" : FishCargo.SpeciesName(FishId);
        public int Reward => (TargetCount * SoloGameSession.PriceOf(FishId) * (100 + PremiumPercent) + 99) / 100;

        internal bool Advance()
        {
            if (Stage + 1 >= StageCount) return false;
            Stage++;
            State = FishContractState.Available;
            return true;
        }

        internal void Restore(int stage, FishContractState state)
        {
            Stage = Math.Clamp(stage, 0, StageCount - 1);
            State = state;
        }
    }
}
