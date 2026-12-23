using System;
using System.Collections.Generic;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;

namespace StardewMini.Core.Systems
{
    public sealed class MarketSystem
    {
        private readonly Dictionary<string, float> _todayMult = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _tomorrowMult = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _dayAfterMult = new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Random _rng;

        public MarketSystem(Random rng = null)
        {
            _rng = rng ?? new Random();
        }

        public float GetMultiplier(string cropId)
            => _todayMult.TryGetValue(cropId, out float v) ? v : 1.0f;

        public float GetForecastMultiplier(string cropId)
            => _tomorrowMult.TryGetValue(cropId, out float v) ? v : 1.0f;

        public float GetDayAfterMultiplier(string cropId)
            => _dayAfterMult.TryGetValue(cropId, out float v) ? v : 1.0f;

        public MarketTrend GetTrend(float multiplier)
        {
            if (multiplier < 0.80f) return MarketTrend.Crash;
            if (multiplier < 1.20f) return MarketTrend.Normal;
            if (multiplier < 1.60f) return MarketTrend.Rising;
            return MarketTrend.Boom;
        }

        public void RollForNewSeason(IEnumerable<string> cropIds)
        {
            _todayMult.Clear();
            _tomorrowMult.Clear();
            _dayAfterMult.Clear();

            foreach (string id in cropIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                _todayMult[id] = RollMultiplier();
                _tomorrowMult[id] = RollMultiplier();
                _dayAfterMult[id] = RollMultiplier();
            }
        }

        public void AdvanceDay(IEnumerable<string> cropIds)
        {
            foreach (string id in cropIds)
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                _todayMult[id] = _tomorrowMult.TryGetValue(id, out float t1) ? t1 : RollMultiplier();
                _tomorrowMult[id] = _dayAfterMult.TryGetValue(id, out float t2) ? t2 : RollMultiplier();
                _dayAfterMult[id] = RollMultiplier();
            }
        }

        public void RestoreState(string cropId, float today, float tomorrow, float dayAfter)
        {
            _todayMult[cropId] = today;
            _tomorrowMult[cropId] = tomorrow;
            _dayAfterMult[cropId] = dayAfter;
        }

        private float RollMultiplier()
        {
            double r = _rng.NextDouble();
            if (r < 0.15) return 0.65f; // Crash
            if (r < 0.62) return 1.00f; // Normal
            if (r < 0.88) return 1.35f; // Rising
            return 1.75f;               // Boom
        }
    }

    public sealed class RhythmQualityTracker
    {
        private readonly Dictionary<string, int> _tileQualityPoints = new Dictionary<string, int>();
        private readonly Dictionary<string, int> _tileSamples = new Dictionary<string, int>();

        public int ComboCount { get; private set; }
        public float LastActionTime { get; private set; }
        public float ComboWindowSeconds { get; set; } = 1.6f;

        private static string Key(GridCoord c) => $"{c.X},{c.Y}";

        public int RegisterRhythmHit(QteRating rating, float currentTime)
        {
            if (rating == QteRating.Miss)
            {
                ComboCount = 0;
                LastActionTime = currentTime;
                return 0;
            }

            if (currentTime - LastActionTime <= ComboWindowSeconds)
                ComboCount = Math.Min(8, ComboCount + 1);
            else
                ComboCount = 1;

            LastActionTime = currentTime;
            return ComboCount;
        }

        public void RecordTileQte(GridCoord coord, QteRating rating)
        {
            string k = Key(coord);
            int delta = rating == QteRating.Perfect ? 3 : (rating == QteRating.Good ? 1 : -2);

            _tileQualityPoints[k] = (_tileQualityPoints.TryGetValue(k, out int p) ? p : 0) + delta;
            _tileSamples[k] = (_tileSamples.TryGetValue(k, out int s) ? s : 0) + 1;
        }

        public CropQuality ResolveHarvestQuality(GridCoord coord, int fertilizerLevel, bool isRainy)
        {
            string k = Key(coord);
            int samples = _tileSamples.TryGetValue(k, out int s) ? s : 0;
            int points = _tileQualityPoints.TryGetValue(k, out int p) ? p : 0;

            if (isRainy) points += 1; // Synergy ngày mưa

            float avg = samples > 0 ? (float)points / samples : 0f;
            int tier;
            if (avg < -0.5f) tier = 0;       // Poor
            else if (avg < 0.9f) tier = 1;   // Normal
            else if (avg < 1.8f) tier = 2;   // Silver
            else if (avg < 2.6f) tier = 3;   // Gold
            else tier = 4;                   // Iridium

            // Áp sàn phân bón (chống dập nát quá mức)
            tier = Math.Max(tier, Math.Clamp(fertilizerLevel, 0, 2));

            _tileQualityPoints.Remove(k);
            _tileSamples.Remove(k);
            return (CropQuality)tier;
        }
    }
}