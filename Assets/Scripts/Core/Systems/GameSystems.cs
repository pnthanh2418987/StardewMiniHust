using System;
using System.Collections.Generic;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;

namespace StardewMini.Core.Systems
{
    public sealed record SeasonConfig(
        int SeasonIndex,
        string SeasonName,
        int GoalGold,
        int MaxDays,
        double RainProbability
    );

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

    public sealed class ShopSystem
    {
        private readonly ICropFactory _cropFactory;

        public ShopSystem(ICropFactory cropFactory)
        {
            _cropFactory = cropFactory ?? throw new ArgumentNullException(nameof(cropFactory));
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

            farmer.Inventory.AddItem(spec.CropId, quantity);
            return true;
        }

        public bool SellCrop(Farmer farmer, string cropId, int quantity = 1)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (!TryGetValidSpec(cropId, quantity, out CropSpec spec)) return false;

            long totalGoldLong = (long)spec.SellPrice * quantity;
            if (totalGoldLong > int.MaxValue) return false;

            if (!farmer.Inventory.RemoveItem(spec.CropId, quantity)) return false;

            farmer.AddGold((int)totalGoldLong);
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
            ICropFactory cropFactory = null)
        {
            if (farmer == null) throw new ArgumentNullException(nameof(farmer));
            if (timeWeather == null) throw new ArgumentNullException(nameof(timeWeather));
            if (config == null) throw new ArgumentNullException(nameof(config));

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
                if (entry.Value > 0 && cropFactory.HasCrop(entry.Key))
                    return true;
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
        public GameState State { get; private set; }
        public SeasonConfig CurrentSeason { get; private set; }

        public event Action<GameState> OnGameStateChanged;
        public event Action<SeasonConfig> OnSeasonStarted;
        public event Action OnFainted;

        public GameSession(ICropFactory cropFactory, RuleEngine ruleEngine = null)
        {
            CropFactory = cropFactory ?? throw new ArgumentNullException(nameof(cropFactory));
            Rules = ruleEngine ?? new RuleEngine();
            Shop = new ShopSystem(CropFactory);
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
            : this(cropFactory, ruleEngine)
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

            EvaluateAndUpdateState();
            return true;
        }

        public bool UseToolAt(int x, int y, string seedId = null)
        {
            return UseToolAt(new GridCoord(x, y), seedId);
        }

        public bool UseToolAt(GridCoord coord, string seedId = null)
        {
            if (State != GameState.Playing || Farmer == null || Grid == null)
                return false;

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

            bool sold = Shop.SellCrop(Farmer, cropId, quantity);
            EvaluateAndUpdateState();
            return sold;
        }

        private void HandleFaint()
        {
            Rules.ApplyFaintPenalty(Farmer, TimeWeather, Grid);
            OnFainted?.Invoke();
        }

        private void EvaluateAndUpdateState()
        {
            if (State != GameState.Playing) return;

            GameState evaluated = Rules.EvaluateState(Farmer, TimeWeather, CurrentSeason, Grid, CropFactory);
            SetState(evaluated);
        }

        private void SetState(GameState newState)
        {
            if (State == newState) return;
            State = newState;
            OnGameStateChanged?.Invoke(State);
        }
    }
}
