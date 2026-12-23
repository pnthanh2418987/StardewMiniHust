using System;
using System.Reflection;

namespace StardewMini.Core.Domain
{
    public enum QteRating
    {
        Miss = 0,
        Good = 1,
        Perfect = 2
    }

    public enum CropQuality
    {
        Poor = 0,
        Normal = 1,
        Silver = 2,
        Gold = 3,
        Iridium = 4
    }

    public enum MarketTrend
    {
        Crash,
        Normal,
        Rising,
        Boom
    }

    public static class CropQualityExtensions
    {
        public static float GetPriceMultiplier(this CropQuality quality)
        {
            switch (quality)
            {
                case CropQuality.Poor: return 0.40f;
                case CropQuality.Normal: return 1.00f;
                case CropQuality.Silver: return 1.25f;
                case CropQuality.Gold: return 1.60f;
                case CropQuality.Iridium: return 2.10f;
                default: return 1.00f;
            }
        }

        public static string ToInventoryKey(this CropQuality quality, string cropId)
        {
            return $"{cropId}__q{(int)quality}";
        }

        public static bool TryParseInventoryKey(string key, out string cropId, out CropQuality quality)
        {
            cropId = null;
            quality = CropQuality.Normal;
            if (string.IsNullOrWhiteSpace(key)) return false;

            int idx = key.LastIndexOf("__q", StringComparison.Ordinal);
            if (idx <= 0) return false;

            string suffix = key.Substring(idx + 3);
            if (!int.TryParse(suffix, out int qInt)) return false;
            if (!Enum.IsDefined(typeof(CropQuality), qInt)) return false;

            cropId = key.Substring(0, idx);
            quality = (CropQuality)qInt;
            return true;
        }
    }

    public static class FarmerUpgradeExtensions
    {
        public static void IncreaseMaxStamina(this Farmer farmer, int amount)
        {
            if (farmer == null || amount <= 0) return;

            var type = farmer.GetType();
            var maxProp = type.GetProperty("MaxStamina");
            if (maxProp != null && maxProp.CanWrite)
            {
                int currentMax = (int)maxProp.GetValue(farmer);
                maxProp.SetValue(farmer, currentMax + amount);
            }
            else
            {
                var maxField = type.GetField("_maxStamina", BindingFlags.Instance | BindingFlags.NonPublic);
                if (maxField != null)
                {
                    int currentMax = (int)maxField.GetValue(farmer);
                    maxField.SetValue(farmer, currentMax + amount);
                }
            }

            int nextStamina = Math.Min(farmer.MaxStamina, farmer.Stamina + amount);
            farmer.SetStamina(nextStamina);
        }
    }

    public sealed class FarmUpgrades
    {
        public int StaminaLevel { get; private set; }     // +15 MaxStamina mỗi cấp
        public int FertilizerLevel { get; private set; }  // Nâng sàn chất lượng hạt/cây
        public bool ForecastUnlocked { get; private set; } // Mở dự báo thị trường 2 ngày

        public int StaminaUpgradeCost => 120 + StaminaLevel * 90;
        public int FertilizerUpgradeCost => 150 + FertilizerLevel * 120;
        public int ForecastUnlockCost => 180;

        public bool TryUpgradeStamina(Farmer farmer)
        {
            if (farmer == null || !farmer.SpendGold(StaminaUpgradeCost)) return false;
            StaminaLevel++;
            farmer.IncreaseMaxStamina(15);
            return true;
        }

        public bool TryUpgradeFertilizer(Farmer farmer)
        {
            if (farmer == null || FertilizerLevel >= 2 || !farmer.SpendGold(FertilizerUpgradeCost)) return false;
            FertilizerLevel++;
            return true;
        }

        public bool TryUnlockForecast(Farmer farmer)
        {
            if (farmer == null || ForecastUnlocked || !farmer.SpendGold(ForecastUnlockCost)) return false;
            ForecastUnlocked = true;
            return true;
        }

        public void Restore(int staminaLevel, int fertilizerLevel, bool forecastUnlocked)
        {
            StaminaLevel = Math.Max(0, staminaLevel);
            FertilizerLevel = Math.Clamp(fertilizerLevel, 0, 2);
            ForecastUnlocked = forecastUnlocked;
        }
    }
}