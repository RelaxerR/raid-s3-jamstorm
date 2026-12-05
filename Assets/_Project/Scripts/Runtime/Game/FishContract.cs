using System;

namespace SecondCatch.Solo
{
    public enum FishContractState { Available, Active, Closed }

    /// <summary>Цепочка предложений портового мастера: сначала лазурная, затем янтарная.</summary>
    public sealed class FishContract
    {
        public const int PremiumPercent = 20;
        public const int Target = 10;
        public const int StageCount = 2;

        public int Stage { get; internal set; }
        public FishContractState State { get; internal set; }
        public string FishId => Stage == 0 ? FishCargo.AzureFish : FishCargo.AmberFish;
        public int Reward => (Target * SoloGameSession.PriceOf(FishId) * (100 + PremiumPercent) + 99) / 100;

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
