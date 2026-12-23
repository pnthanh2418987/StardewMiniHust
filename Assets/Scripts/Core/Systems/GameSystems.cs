using System;
using System.Collections.Generic;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;

namespace StardewMini.Core.Systems
{
    public sealed class SeasonConfig
    {
        public int SeasonIndex { get; }
        public string SeasonName { get; }
        public int GoalGold { get; }
        public int MaxDays { get; }
        public double RainProbability { get; }

        public SeasonConfig(
            int seasonIndex,
            string seasonName,
            int goalGold,
            int maxDays,
            double rainProbability)
        {
            SeasonIndex = seasonIndex;
            SeasonName = seasonName;
            GoalGold = goalGold;
            MaxDays = maxDays;
            RainProbability = rainProbability;
        }
    }

    public sealed class TimeWeatherSystem
    {
        public const float StartOfDayMinutes = 6f * 60f;
        public const float EndOfDayMinutes = 24f * 60f;
        public const float DefaultMinutesPerSecond = 10f;

        private readonly Random _random;

        public int Day { get; private set; }
        public float CurrentTimeMinutes { get; private set; }
        public WeatherType CurrentWeather { get; private set; }
        public double RainProbability { get; private set; }
        public float MinutesPerSecond { get; }

        public int CurrentHour => (int)(CurrentTimeMinutes / 60f);
        public int CurrentMinute => (int)(CurrentTimeMinutes % 60f);
        public string FormattedTime => $"{CurrentHour:00}:{CurrentMinute:00}";
        public bool IsDayOver => CurrentTimeMinutes >= EndOfDayMinutes;

        public event Action<int, WeatherType> OnDayStarted;
        public event Action<float> OnTimeChanged;

        public TimeWeatherSystem(
            double rainProbability = 0.25,
            float minutesPerSecond = DefaultMinutesPerSecond,
            Random random = null)
        {
            if (minutesPerSecond <= 0f)
                throw new ArgumentOutOfRangeException(nameof(minutesPerSecond), "MinutesPerSecond must be positive.");

            _random = random ?? new Random();
            MinutesPerSecond = minutesPerSecond;
            ResetForSeason(rainProbability);
        }

        public void SetRainProbability(double rainProbability)
        {
            RainProbability = ClampProbability(rainProbability);
        }

        public void ResetForSeason(double rainProbability, int startDay = 1)
        {
            if (startDay < 1)
                throw new ArgumentOutOfRangeException(nameof(startDay), "Start day must be at least 1.");

            RainProbability = ClampProbability(rainProbability);
            Day = startDay;
            CurrentTimeMinutes = StartOfDayMinutes;
            CurrentWeather = RollWeather();

            OnDayStarted?.Invoke(Day, CurrentWeather);
            OnTimeChanged?.Invoke(CurrentTimeMinutes);
        }

        public void AdvanceTime(float deltaSeconds)
        {
            if (deltaSeconds <= 0f || IsDayOver) return;

            CurrentTimeMinutes = Math.Min(EndOfDayMinutes, CurrentTimeMinutes + deltaSeconds * MinutesPerSecond);
            OnTimeChanged?.Invoke(CurrentTimeMinutes);
        }

        public void AdvanceToNextDay()
        {
            Day++;
            CurrentTimeMinutes = StartOfDayMinutes;
            CurrentWeather = RollWeather();

            OnDayStarted?.Invoke(Day, CurrentWeather);
            OnTimeChanged?.Invoke(CurrentTimeMinutes);
        }

        public void RestoreState(int day, float currentTimeMinutes, WeatherType weather)
        {
            Day = Math.Max(1, day);
            CurrentTimeMinutes = Math.Clamp(currentTimeMinutes, StartOfDayMinutes, EndOfDayMinutes);
            CurrentWeather = weather;

            OnDayStarted?.Invoke(Day, CurrentWeather);
            OnTimeChanged?.Invoke(CurrentTimeMinutes);
        }

        private WeatherType RollWeather()
        {
            return _random.NextDouble() < RainProbability ? WeatherType.Rainy : WeatherType.Sunny;
        }

        private static double ClampProbability(double probability)
        {
            if (double.IsNaN(probability) || probability <= 0.0) return 0.0;
            if (probability >= 1.0) return 1.0;
            return probability;
        }
    }

    public sealed class MarketSystem
    {
        private readonly Dictionary<string, float> _todayMult =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _tomorrowMult =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, float> _dayAfterMult =
            new Dictionary<string, float>(StringComparer.OrdinalIgnoreCase);
        private readonly Random _rng;

        public MarketSystem(Random rng = null)
        {
            _rng = rng ?? new Random();
        }

        public float GetMultiplier(string cropId)
            => !string.IsNullOrWhiteSpace(cropId) && _todayMult.TryGetValue(cropId, out float v) ? v : 1.0f;

        public float GetForecastMultiplier(string cropId)
            => !string.IsNullOrWhiteSpace(cropId) && _tomorrowMult.TryGetValue(cropId, out float v) ? v : 1.0f;

        public float GetDayAfterMultiplier(string cropId)
            => !string.IsNullOrWhiteSpace(cropId) && _dayAfterMult.TryGetValue(cropId, out float v) ? v : 1.0f;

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
            if (cropIds == null) return;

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
            if (cropIds == null) return;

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
            if (string.IsNullOrWhiteSpace(cropId)) return;
            _todayMult[cropId] = today;
            _tomorrowMult[idOrFallback(cropId)] = tomorrow;
            _dayAfterMult[cropId] = dayAfter;
        }

        private static string idOrFallback(string cropId) => cropId;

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

        public CropQuality ResolveHarvestQuality(GridCoord coord, int fertilizerLevel, bool isRainy, QteRating harvestRating)
        {
            string k = Key(coord);
            int samples = _tileSamples.TryGetValue(k, out int s) ? s : 0;
            int points = _tileQualityPoints.TryGetValue(k, out int p) ? p : 0;

            if (isRainy) points += 1;

            float avg = samples > 0 ? (float)points / samples : 1f;
            int tier;
            if (avg < -0.5f) tier = 0;       // Poor
            else if (avg < 0.9f) tier = 1;   // Normal
            else if (avg < 1.8f) tier = 2;   // Silver
            else if (avg < 2.6f) tier = 3;   // Gold
            else tier = 4;                   // Iridium

            if (harvestRating == QteRating.Miss && tier > 0) tier--;
            else if (harvestRating == QteRating.Perfect && tier < 4) tier++;

            tier = Math.Max(tier, Math.Clamp(fertilizerLevel, 0, 2));

            _tileQualityPoints.Remove(k);
            _tileSamples.Remove(k);
            return (CropQuality)tier;
        }

        public void Clear()
        {
            _tileQualityPoints.Clear();
            _tileSamples.Clear();
            ComboCount = 0;
            LastActionTime = 0f;
        }
    }

    public sealed class ShopSystem
    {
        public const string SeedSuffix = "_seed";

        private readonly ICropFactory _cropFactory;

        public ShopSystem(ICropFactory cropFactory)
        {
            _cropFactory = cropFactory ?? throw new ArgumentNullException(nameof(cropFactory));
        }

        public static string GetSeedItemId(string cropId)
        {
            if (string.IsNullOrWhiteSpace(cropId)) return string.Empty;
            return cropId.EndsWith(SeedSuffix, StringComparison.Ordinal)
                ? cropId
                : cropId + SeedSuffix;
        }

        public IReadOnlyCollection<CropSpec> GetAvailableCrops()
        {
            return _cropFactory.GetAllSpecs();
        }

        public bool CanAffordSeed(Farmer farmer, string cropId, int quantity = 1)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (!TryGetValidSpec(cropId, quantity, out CropSpec spec)) return false;

            long totalCost = (long)spec.SeedCost * quantity;
            return farmer.Gold >= totalCost;
        }

        public bool BuySeed(Farmer farmer, string cropId, int quantity = 1)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (!TryGetValidSpec(cropId, quantity, out CropSpec spec)) return false;

            long totalCostLong = (long)spec.SeedCost * quantity;
            if (totalCostLong > int.MaxValue) return false;

            int totalCost = (int)totalCostLong;
            if (!farmer.SpendGold(totalCost)) return false;

            farmer.Inventory.AddItem(GetSeedItemId(spec.CropId), quantity);
            return true;
        }

        public bool SellCrop(Farmer farmer, string cropId, int quantity = 1)
        {
            return SellCrop(farmer, cropId, 1.0f, quantity);
        }

        public bool SellCrop(Farmer farmer, string cropId, float marketMultiplier, int quantity = 1)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (!TryGetValidSpec(cropId, quantity, out CropSpec spec)) return false;

            if (!farmer.Inventory.RemoveItem(spec.CropId, quantity)) return false;

            float unitPrice = spec.SellPrice * Math.Max(0.25f, marketMultiplier);
            int totalGold = Math.Max(1, (int)Math.Round(unitPrice * quantity));
            farmer.AddGold(totalGold);
            return true;
        }

        public bool SellCropWithQuality(
            Farmer farmer,
            string cropId,
            CropQuality quality,
            float marketMultiplier,
            int quantity = 1)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (!TryGetValidSpec(cropId, quantity, out CropSpec spec)) return false;

            string invKey = quality.ToInventoryKey(spec.CropId);
            if (!farmer.Inventory.RemoveItem(invKey, quantity)) return false;

            float unitPrice = spec.SellPrice * quality.GetPriceMultiplier() * Math.Max(0.25f, marketMultiplier);
            int totalGold = Math.Max(1, (int)Math.Round(unitPrice * quantity));
            farmer.AddGold(totalGold);
            return true;
        }

        private bool TryGetValidSpec(string cropId, int quantity, out CropSpec spec)
        {
            if (string.IsNullOrWhiteSpace(cropId) || quantity <= 0)
            {
                spec = null;
                return false;
            }

            return _cropFactory.TryGetSpec(cropId, out spec);
        }
    }

    public sealed class RuleEngine
    {
        public bool EndlessMode { get; set; } = true;
        public int BaseQuotaGold { get; set; } = 350;
        public int QuotaStepPerCycle { get; set; } = 250;
        public int CycleLengthDays { get; set; } = 7;

        public int GetCurrentQuotaGold(int day, SeasonConfig config = null)
        {
            int safeDay = Math.Max(1, day);
            int baseGoal = BaseQuotaGold > 0 ? BaseQuotaGold : (config?.GoalGold ?? 350);
            int cycleLen = Math.Max(1, CycleLengthDays);
            int cycleIndex = (safeDay - 1) / cycleLen;
            return baseGoal + cycleIndex * Math.Max(0, QuotaStepPerCycle);
        }

        public bool ShouldFaint(Farmer farmer, TimeWeatherSystem timeWeather)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (timeWeather == null) throw new ArgumentNullException(nameof(timeWeather));

            return farmer.Stamina <= 0 || timeWeather.IsDayOver;
        }

        public void ApplyFaintPenalty(Farmer farmer, TimeWeatherSystem timeWeather, FarmGrid grid = null)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (timeWeather == null) throw new ArgumentNullException(nameof(timeWeather));

            int goldPenalty = farmer.Gold / 10;
            if (goldPenalty > 0)
            {
                farmer.SpendGold(goldPenalty);
            }

            int recoveredStamina = Math.Max(1, (int)Math.Ceiling(farmer.MaxStamina * 0.5));
            farmer.SetStamina(recoveredStamina);

            timeWeather.AdvanceToNextDay();
            if (grid != null)
            {
                AdvanceFarmGridDay(grid, timeWeather.CurrentWeather == WeatherType.Rainy);
            }
        }

        public GameState EvaluateState(
                    Farmer farmer,
                    TimeWeatherSystem timeWeather,
                    SeasonConfig config,
                    FarmGrid grid = null,
                    ICropFactory cropFactory = null,
                    int milestonesCleared = 0)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (timeWeather == null) throw new ArgumentNullException(nameof(timeWeather));
            if (config == null) throw new ArgumentNullException(nameof(config));

            if (EndlessMode)
            {
                if (grid != null && cropFactory != null && IsSoftBankrupt(farmer, grid, cropFactory))
                    return GameState.GameOver;

                int cycleLen = Math.Max(1, CycleLengthDays);
                if (timeWeather.Day > cycleLen && (timeWeather.Day - 1) % cycleLen == 0)
                {
                    int expectedMilestone = (timeWeather.Day - 1) / cycleLen;
                    // Chỉ kiểm tra thua nếu mốc này CHƯA từng được pass
                    if (milestonesCleared < expectedMilestone)
                    {
                        int completedCycleDay = timeWeather.Day - 1;
                        int requiredQuota = GetCurrentQuotaGold(completedCycleDay, config);
                        if (farmer.Gold < requiredQuota)
                            return GameState.GameOver;
                    }
                }

                return GameState.Playing;
            }

            if (timeWeather.Day <= config.MaxDays && farmer.Gold >= config.GoalGold)
                return GameState.Victory;

            if (timeWeather.Day > config.MaxDays)
                return farmer.Gold >= config.GoalGold ? GameState.Victory : GameState.GameOver;

            if (grid != null && cropFactory != null && IsSoftBankrupt(farmer, grid, cropFactory))
                return GameState.GameOver;

            return GameState.Playing;
        }
        public bool IsSoftBankrupt(Farmer farmer, FarmGrid grid, ICropFactory cropFactory)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (grid == null) throw new ArgumentNullException(nameof(grid));
            if (cropFactory == null) throw new ArgumentNullException(nameof(cropFactory));

            if (HasAnyPlantedCrop(grid)) return false;
            if (HasAnyUsableInventoryItem(farmer, cropFactory)) return false;

            if (!TryGetMinimumSeedCost(cropFactory, out int minSeedCost))
                return false;

            return farmer.Gold < minSeedCost;
        }

        internal static void AdvanceFarmGridDay(FarmGrid grid, bool isRainy)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    grid.GetTile(x, y).AdvanceDay(isRainy);
                }
            }
        }

        private static bool HasAnyPlantedCrop(FarmGrid grid)
        {
            for (int y = 0; y < grid.Height; y++)
            {
                for (int x = 0; x < grid.Width; x++)
                {
                    if (grid.GetTile(x, y).HasCrop)
                        return true;
                }
            }

            return false;
        }

        private static bool HasAnyUsableInventoryItem(Farmer farmer, ICropFactory cropFactory)
        {
            foreach (KeyValuePair<string, int> entry in farmer.Inventory.Items)
            {
                if (entry.Value <= 0 || string.IsNullOrWhiteSpace(entry.Key)) continue;
                if (cropFactory.HasCrop(entry.Key)) return true;

                if (entry.Key.EndsWith(ShopSystem.SeedSuffix, StringComparison.Ordinal))
                {
                    string cropId = entry.Key.Substring(0, entry.Key.Length - ShopSystem.SeedSuffix.Length);
                    if (cropFactory.HasCrop(cropId)) return true;
                }

                if (CropQualityExtensions.TryParseInventoryKey(entry.Key, out string qualityCropId, out _) &&
                    cropFactory.HasCrop(qualityCropId))
                {
                    return true;
                }
            }

            return false;
        }

        private static bool TryGetMinimumSeedCost(ICropFactory cropFactory, out int minSeedCost)
        {
            IReadOnlyCollection<CropSpec> specs = cropFactory.GetAllSpecs();
            if (specs == null || specs.Count == 0)
            {
                minSeedCost = 0;
                return false;
            }

            int min = int.MaxValue;
            foreach (CropSpec spec in specs)
            {
                if (spec != null && spec.SeedCost < min)
                {
                    min = spec.SeedCost;
                }
            }

            if (min == int.MaxValue)
            {
                minSeedCost = 0;
                return false;
            }

            minSeedCost = min;
            return true;
        }
    }

    public sealed class GameSession
    {
        public FarmGrid Grid { get; private set; }
        public Farmer Farmer { get; private set; }
        public TimeWeatherSystem TimeWeather { get; private set; }
        public ShopSystem Shop { get; }
        public RuleEngine Rules { get; }
        public ICropFactory CropFactory { get; }
        public MarketSystem Market { get; }
        public RhythmQualityTracker Rhythm { get; }
        public FarmUpgrades Upgrades { get; }
        public GameState State { get; private set; }
        public SeasonConfig CurrentSeason { get; private set; }
        public int MilestonesCleared { get; private set; }

        public event Action<GameState> OnGameStateChanged;
        public event Action<SeasonConfig> OnSeasonStarted;
        public event Action OnFainted;
        public event Action<int, int> OnMilestoneReached;

        public GameSession(ICropFactory cropFactory, RuleEngine ruleEngine = null, Random random = null)
        {
            CropFactory = cropFactory ?? throw new ArgumentNullException(nameof(cropFactory));
            Rules = ruleEngine ?? new RuleEngine();
            Shop = new ShopSystem(CropFactory);
            Market = new MarketSystem(random);
            Rhythm = new RhythmQualityTracker();
            Upgrades = new FarmUpgrades();
            State = GameState.Paused;
        }

        public GameSession(
            ICropFactory cropFactory,
            SeasonConfig seasonConfig,
            string farmerName = "Farmer",
            int gridWidth = 8,
            int gridHeight = 8,
            int maxStamina = 100,
            int startingGold = 100,
            float minutesPerSecond = TimeWeatherSystem.DefaultMinutesPerSecond,
            Random random = null,
            RuleEngine ruleEngine = null)
            : this(cropFactory, ruleEngine, random)
        {
            StartNewSeason(
                seasonConfig,
                farmerName,
                gridWidth,
                gridHeight,
                maxStamina,
                startingGold,
                minutesPerSecond,
                random);
        }

        public void StartNewSeason(
            SeasonConfig seasonConfig,
            string farmerName = "Farmer",
            int gridWidth = 8,
            int gridHeight = 8,
            int maxStamina = 100,
            int startingGold = 100,
            float minutesPerSecond = TimeWeatherSystem.DefaultMinutesPerSecond,
            Random random = null)
        {
            if (seasonConfig == null) throw new ArgumentNullException(nameof(seasonConfig));
            if (seasonConfig.MaxDays < 1)
                throw new ArgumentOutOfRangeException(nameof(seasonConfig), "MaxDays must be at least 1.");

            CurrentSeason = seasonConfig;
            Grid = new FarmGrid(gridWidth, gridHeight);
            Farmer = new Farmer(farmerName, maxStamina, startingGold, new GridCoord(0, 0));
            TimeWeather = new TimeWeatherSystem(seasonConfig.RainProbability, minutesPerSecond, random);

            MilestonesCleared = 0;
            Rhythm.Clear();
            Upgrades.Restore(0, 0, false);
            Market.RollForNewSeason(GetCropIds());

            SetState(GameState.Playing);
            OnSeasonStarted?.Invoke(CurrentSeason);
            EvaluateAndUpdateState();
        }

        public void Pause()
        {
            if (State == GameState.Playing)
            {
                SetState(GameState.Paused);
            }
        }

        public void Resume()
        {
            if (State == GameState.Paused && CurrentSeason != null && Farmer != null && TimeWeather != null)
            {
                SetState(GameState.Playing);
                EvaluateAndUpdateState();
            }
        }

        public void FixedUpdate(float dt)
        {
            if (State != GameState.Playing) return;

            if (dt > 0f)
            {
                TimeWeather.AdvanceTime(dt);
            }

            if (Rules.ShouldFaint(Farmer, TimeWeather))
            {
                HandleFaint();
            }

            EvaluateAndUpdateState();
        }

        public bool SleepAndAdvanceDay()
        {
            if (State != GameState.Playing) return false;

            TimeWeather.AdvanceToNextDay();
            Farmer.RestoreStaminaFull();
            RuleEngine.AdvanceFarmGridDay(Grid, TimeWeather.CurrentWeather == WeatherType.Rainy);
            Market.AdvanceDay(GetCropIds());

            EvaluateAndUpdateState();
            return true;
        }

        public bool UseToolAt(int x, int y, string seedId = null)
        {
            return UseToolAt(new GridCoord(x, y), seedId);
        }

        public bool UseToolAt(GridCoord coord, string seedId = null)
        {
            return UseToolAtWithQte(coord, QteRating.Good, 0f, seedId, out _);
        }

        public bool UseToolAtWithQte(
            GridCoord coord,
            QteRating rating,
            float nowSeconds,
            string seedId,
            out CropQuality? harvestedQuality)
        {
            harvestedQuality = null;
            if (State != GameState.Playing || Farmer == null || Grid == null)
                return false;

            string toolName = Farmer.EquippedTool?.ToolName ?? string.Empty;
            bool isScythe = string.Equals(toolName, "Scythe", StringComparison.OrdinalIgnoreCase);

            string preHarvestCropId = null;
            if (isScythe && Grid.InBounds(coord.X, coord.Y))
            {
                FarmTile tile = Grid.GetTile(coord.X, coord.Y);
                if (tile.HasCrop && tile.Crop.IsMature)
                {
                    preHarvestCropId = tile.Crop.CropId;
                }
            }

            bool executed;
            try
            {
                executed = Farmer.UseEquippedTool(Grid, coord, seedId, CropFactory);
            }
            catch (OutOfStaminaException)
            {
                if (Rules.ShouldFaint(Farmer, TimeWeather))
                {
                    HandleFaint();
                }

                EvaluateAndUpdateState();
                return false;
            }

            if (executed)
            {
                Rhythm.RegisterRhythmHit(rating, nowSeconds);
                if (!isScythe)
                {
                    Rhythm.RecordTileQte(coord, rating);
                }

                if (rating == QteRating.Miss && Farmer.Stamina > 0)
                {
                    try { Farmer.ConsumeStamina(1); } catch (OutOfStaminaException) { }
                }
                else if (rating == QteRating.Perfect && Farmer.Stamina < Farmer.MaxStamina)
                {
                    Farmer.SetStamina(Math.Min(Farmer.MaxStamina, Farmer.Stamina + 1));
                }

                if (isScythe && !string.IsNullOrWhiteSpace(preHarvestCropId))
                {
                    bool isRainy = TimeWeather.CurrentWeather == WeatherType.Rainy;
                    CropQuality quality = Rhythm.ResolveHarvestQuality(coord, Upgrades.FertilizerLevel, isRainy, rating);
                    harvestedQuality = quality;

                    Farmer.Inventory.RemoveItem(preHarvestCropId, 1);
                    Farmer.Inventory.AddItem(quality.ToInventoryKey(preHarvestCropId), 1);
                }
            }

            if (Rules.ShouldFaint(Farmer, TimeWeather))
            {
                HandleFaint();
            }

            EvaluateAndUpdateState();
            return executed;
        }

        public bool BuySeed(string cropId, int quantity = 1)
        {
            if (State != GameState.Playing) return false;

            bool bought = Shop.BuySeed(Farmer, cropId, quantity);
            EvaluateAndUpdateState();
            return bought;
        }

        public bool SellCrop(string cropId, int quantity = 1)
        {
            if (State != GameState.Playing) return false;

            float mult = Market.GetMultiplier(cropId);
            bool sold = Shop.SellCrop(Farmer, cropId, mult, quantity);
            EvaluateAndUpdateState();
            return sold;
        }

        public bool SellCropWithQuality(string cropId, CropQuality quality, int quantity = 1)
        {
            if (State != GameState.Playing) return false;

            float mult = Market.GetMultiplier(cropId);
            bool sold = Shop.SellCropWithQuality(Farmer, cropId, quality, mult, quantity);
            EvaluateAndUpdateState();
            return sold;
        }

        private List<string> GetCropIds()
        {
            var ids = new List<string>();
            foreach (CropSpec spec in CropFactory.GetAllSpecs())
            {
                if (spec != null && !string.IsNullOrWhiteSpace(spec.CropId))
                    ids.Add(spec.CropId);
            }
            return ids;
        }

        private void HandleFaint()
        {
            Rules.ApplyFaintPenalty(Farmer, TimeWeather, Grid);
            Market.AdvanceDay(GetCropIds());
            OnFainted?.Invoke();
        }

        private void EvaluateAndUpdateState()
        {
            if (State != GameState.Playing) return;

            CheckMilestoneProgress();

            GameState evaluated = Rules.EvaluateState(
                Farmer,
                TimeWeather,
                CurrentSeason,
                Grid,
                CropFactory,
                MilestonesCleared);
            SetState(evaluated);
        }

        private void CheckMilestoneProgress()
        {
            if (!Rules.EndlessMode || Farmer == null || TimeWeather == null) return;

            int cycleLen = Math.Max(1, Rules.CycleLengthDays);
            int currentMilestone = ((TimeWeather.Day - 1) / cycleLen) + 1;
            int quota = Rules.GetCurrentQuotaGold(TimeWeather.Day, CurrentSeason);
            if (quota <= 0) return;

            if (Farmer.Gold >= quota && MilestonesCleared < currentMilestone)
            {
                MilestonesCleared = currentMilestone;
                OnMilestoneReached?.Invoke(MilestonesCleared, quota);
            }
        }
        private void SetState(GameState newState)
        {
            if (State == newState) return;
            State = newState;
            OnGameStateChanged?.Invoke(State);
        }
    }
}