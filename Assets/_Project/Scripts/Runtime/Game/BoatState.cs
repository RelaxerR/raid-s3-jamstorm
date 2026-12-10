using System;

namespace SecondCatch.Solo
{
    public enum BoatZone { FrontLeft, FrontRight, RearLeft, RearRight, Mast }

    /// <summary>Прочность и купленное усиление одиночной лодки.</summary>
    public sealed class BoatState
    {
        private static readonly (int MaxHp, int DamageThreshold)[] ZoneSpecs =
        {
            (25, 5), // FrontLeft
            (25, 5), // FrontRight
            (25, 5), // RearLeft
            (25, 5), // RearRight
            (25, 5)  // Mast
        };
        private readonly int[] _zoneHp = Array.ConvertAll(ZoneSpecs, spec => spec.MaxHp);

        public int MaxHp => BaseHp + HullLevel * HullHpPerLevel;
        public const int BaseHp = 60;
        public const int MaxHullLevel = 3;
        public const int HullHpPerLevel = 30;
        public int HullLevel { get; internal set; }
        // Тиры (ГД 2026-12-08): Баркас/Шхуна расширяют вместимость уникальной рыбы, станции и охоту на духа.
        public int UniqueFishCapacity => 1 + ShipTier;
        public int MaxBarrels => ShipTier >= 1 ? 3 : 2;
        public int MaxHarpoons => ShipTier >= 1 ? 2 : 1;
        public bool SpiritHuntUnlocked => ShipTier >= 2;
        public int Hp { get; private set; } = BaseHp;
        public const int MaxSpeedLevel = 3;
        public const float SpeedStepMultiplier = 1.12f;
        public int SpeedLevel { get; internal set; }
        public float SpeedMultiplier => (float)Math.Pow(SpeedStepMultiplier, SpeedLevel);
        public const int MaxShipTier = 2;
        public int ShipTier { get; internal set; }
        public static readonly string[] TierNames = { "Шлюпка", "Баркас", "Шхуна" };
        public float TierSpeedBonus => 1f + ShipTier * 0.25f;
        public int TierCapacityBonus => ShipTier * 50;

        internal void UpgradeHull()
        {
            if (HullLevel >= MaxHullLevel) return;
            for (int i = 0; i < _zoneHp.Length; i++)
                _zoneHp[i] += HullHpPerLevel / _zoneHp.Length;
            HullLevel++;
            Hp += HullHpPerLevel;
        }

        internal void RestoreLevels(int speed, int hull, int tier)
        {
            SpeedLevel = Math.Clamp(speed, 0, MaxSpeedLevel);
            HullLevel = Math.Clamp(hull, 0, MaxHullLevel);
            ShipTier = Math.Clamp(tier, 0, MaxShipTier);
            for (int i = 0; i < _zoneHp.Length; i++) _zoneHp[i] = GetZoneMaxHp((BoatZone)i);
            Hp = MaxHp;
        }

        public int GetZoneMaxHp(BoatZone zone) => IsZone(zone)
            ? ZoneSpecs[(int)zone].MaxHp + HullLevel * (HullHpPerLevel / _zoneHp.Length) : 0;
        public int GetZoneHp(BoatZone zone) => IsZone(zone) ? _zoneHp[(int)zone] : 0;
        public int GetZoneDamage(BoatZone zone) => GetZoneMaxHp(zone) - GetZoneHp(zone);
        public bool IsZoneDamaged(BoatZone zone) =>
            IsZone(zone) && GetZoneDamage(zone) >= ZoneSpecs[(int)zone].DamageThreshold;

        internal static bool IsZone(BoatZone zone) => (uint)zone < ZoneSpecs.Length;

        internal int Damage(int amount, BoatZone? zone)
        {
            if (zone.HasValue) return DamageZone(amount, (int)zone.Value);

            // General hull damage keeps its full strength and starts at the mast.
            int applied = DamageZone(amount, (int)BoatZone.Mast);
            for (int i = 0; i < (int)BoatZone.Mast && applied < amount && Hp > 0; i++)
                applied += DamageZone(amount - applied, i);
            return applied;
        }

        private int DamageZone(int amount, int zoneIndex)
        {
            int applied = Math.Min(amount, Math.Min(Hp, _zoneHp[zoneIndex]));
            _zoneHp[zoneIndex] -= applied;
            Hp -= applied;
            return applied;
        }

        internal void Repair(BoatZone zone)
        {
            Hp += GetZoneDamage(zone);
            _zoneHp[(int)zone] = GetZoneMaxHp(zone);
        }

        internal void Respawn()
        {
            Hp = (int)Math.Ceiling(MaxHp * 0.3);
            int missing = MaxHp - Hp;
            int count = _zoneHp.Length;
            for (int i = 0; i < count; i++)
                _zoneHp[i] = GetZoneMaxHp((BoatZone)i) - missing / count - (i < missing % count ? 1 : 0);
        }
    }
}
