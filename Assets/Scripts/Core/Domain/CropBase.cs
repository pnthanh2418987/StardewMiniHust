using System;

namespace StardewMini.Core.Domain
{
    public abstract class CropBase
    {
        public string CropId { get; }
        public string Name { get; }
        public int SeedCost { get; }
        public int SellPrice { get; }
        public int DaysToGrow { get; }
        public int CurrentAgeDays { get; protected set; }
        public bool IsWateredToday { get; set; }

        public bool IsMature => CurrentAgeDays >= DaysToGrow;

        protected CropBase(CropSpec spec, int currentAgeDays = 0, bool isWateredToday = false)
        {
            if (spec == null) throw new ArgumentNullException(nameof(spec));
            if (spec.DaysToGrow <= 0)
                throw new InvalidCropDataException($"DaysToGrow must be positive for crop '{spec.CropId}'.");

            CropId = spec.CropId;
            Name = spec.Name;
            SeedCost = spec.SeedCost;
            SellPrice = spec.SellPrice;
            DaysToGrow = spec.DaysToGrow;
            CurrentAgeDays = Math.Max(0, currentAgeDays);
            IsWateredToday = isWateredToday;
        }

        public virtual void AdvanceDay(bool autoWateredByRain = false)
        {
            if (IsWateredToday || autoWateredByRain)
            {
                CurrentAgeDays++;
            }

            IsWateredToday = autoWateredByRain;
        }

        public abstract bool OnHarvest(out int harvestedGold);
    }

    public sealed class SingleHarvestCrop : CropBase
    {
        private bool _isHarvested;

        public SingleHarvestCrop(CropSpec spec, int currentAgeDays = 0, bool isWateredToday = false)
            : base(spec, currentAgeDays, isWateredToday)
        {
        }

        public override bool OnHarvest(out int harvestedGold)
        {
            if (!IsMature || _isHarvested)
            {
                harvestedGold = 0;
                return false;
            }

            _isHarvested = true;
            harvestedGold = SellPrice;
            return true;
        }
    }

    public sealed class RegrowableCrop : CropBase
    {
        public int RegrowDays { get; }

        public RegrowableCrop(CropSpec spec, int currentAgeDays = 0, bool isWateredToday = false)
            : base(spec, currentAgeDays, isWateredToday)
        {
            RegrowDays = Math.Max(1, spec.RegrowDays);
        }

        public override bool OnHarvest(out int harvestedGold)
        {
            if (!IsMature)
            {
                harvestedGold = 0;
                return false;
            }

            harvestedGold = SellPrice;
            CurrentAgeDays = Math.Max(0, DaysToGrow - RegrowDays);
            return true;
        }
    }
}