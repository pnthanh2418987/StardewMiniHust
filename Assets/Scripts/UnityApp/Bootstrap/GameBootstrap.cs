using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;
using StardewMini.Core.Systems;
using StardewMini.Data;
using UnityEngine;

namespace StardewMini.UnityApp
{
    public sealed class GameBootstrap : MonoBehaviour
    {
        [Header("Scene References")]
        [SerializeField] private FarmGridView farmGridView;
        [SerializeField] private FarmerController farmerController;
        [SerializeField] private GameHudView gameHudView;
        [SerializeField] private DayTransitionOverlay dayTransitionOverlay;

        [Header("New Game Defaults")]
        [SerializeField] private string farmerName = "Farmer";
        [SerializeField] private int gridWidth = 8;
        [SerializeField] private int gridHeight = 8;
        [SerializeField] private int maxStamina = 10;
        [SerializeField] private int startingGold = 90;
        [SerializeField] private float minutesPerSecond = TimeWeatherSystem.DefaultMinutesPerSecond;
        [SerializeField] private int saveSlotIndex = 1;

        [Header("Endless Rules")]
        [SerializeField] private bool endlessMode = true;
        [SerializeField] private int baseQuotaGold = 350;
        [SerializeField] private int quotaStepPerCycle = 250;
        [SerializeField] private int cycleLengthDays = 7;

        public GameSession Session { get; private set; }
        public JsonSaveStorage SaveStorage { get; private set; }

        private SeasonConfig[] _seasons;
        private int _currentSeasonIndex;

        private string DataFolderPath => Path.Combine(Application.streamingAssetsPath, "Data");
        private string SaveDirectoryPath => Path.Combine(Application.persistentDataPath, "Saves");

        private void Awake()
        {
            InitializeSession();
            EnsureDayOverlay();
        }

        private void FixedUpdate()
        {
            if (Session == null) return;

            int prevDay = Session.TimeWeather?.Day ?? 1;
            int prevGold = Session.Farmer?.Gold ?? 0;
            int prevStamina = Session.Farmer?.Stamina ?? 0;
            GameState prevState = Session.State;

            if (prevStamina <= 0 && Session.State == GameState.Playing)
                dayTransitionOverlay?.NotifyPassOut();

            Session.FixedUpdate(Time.fixedDeltaTime);
            gameHudView?.Refresh(Session);

            int curDay = Session.TimeWeather?.Day ?? prevDay;
            if (curDay > prevDay)
            {
                bool autoPassedOut = prevStamina <= 0 || prevState == GameState.GameOver || Session.State == GameState.GameOver;
                farmerController?.SyncFromSession();
                farmGridView?.RefreshAll(Session.Grid);
                EnsureDayOverlay();

                if (autoPassedOut)
                    dayTransitionOverlay?.ShowPassOutSummary(prevDay, prevGold, prevStamina, Session);
                else
                    dayTransitionOverlay?.ShowSleepSummary(prevDay, prevGold, prevStamina, Session);
            }
        }

        public void InitializeSession()
        {
            string cropsPath = Path.Combine(DataFolderPath, "crops_config.json");
            string seasonsPath = Path.Combine(DataFolderPath, "seasons_config.json");

            CropSpec[] cropSpecs = LoadCrops(cropsPath);
            _seasons = LoadSeasons(seasonsPath);

            ICropFactory cropFactory = new JsonCropFactory(cropSpecs);
            SaveStorage = new JsonSaveStorage(SaveDirectoryPath);

            SeasonConfig initialSeason = (_seasons != null && _seasons.Length > 0)
                ? _seasons[0]
                : new SeasonConfig(1, "Spring", baseQuotaGold, 9999, 0.25);

            _currentSeasonIndex = 0;

            Session = new GameSession(
                cropFactory,
                initialSeason,
                farmerName,
                gridWidth,
                gridHeight,
                maxStamina,
                startingGold,
                minutesPerSecond);

            ApplyEndlessRules();
            BindViews();
        }

        public void StartNewGame()
        {
            AbortActiveQte();
            dayTransitionOverlay?.HideImmediate();

            if (Session == null || _seasons == null || _seasons.Length == 0)
            {
                InitializeSession();
                return;
            }

            _currentSeasonIndex = 0;
            Session.StartNewSeason(
                _seasons[_currentSeasonIndex],
                farmerName,
                gridWidth,
                gridHeight,
                maxStamina,
                startingGold,
                minutesPerSecond);

            ApplyEndlessRules();
            BindViews();
        }

        public void SleepNextDay() => SleepNextDay(false);

        public void PassOutNextDay() => SleepNextDay(true);

        public void SleepNextDay(bool passedOut)
        {
            AbortActiveQte();
            if (Session == null) return;

            int prevDay = Session.TimeWeather?.Day ?? 1;
            int prevGold = Session.Farmer?.Gold ?? 0;
            int prevStamina = Session.Farmer?.Stamina ?? 0;
            bool isPassOut = passedOut || prevStamina <= 0 || Session.State == GameState.GameOver;

            EnsureDayOverlay();
            if (isPassOut)
                dayTransitionOverlay?.NotifyPassOut();

            Session.SleepAndAdvanceDay();
            farmerController?.SyncFromSession();
            farmGridView?.RefreshAll(Session.Grid);
            gameHudView?.Refresh(Session);

            if (isPassOut || Session.State == GameState.GameOver)
                dayTransitionOverlay?.ShowPassOutSummary(prevDay, prevGold, prevStamina, Session);
            else
                dayTransitionOverlay?.ShowSleepSummary(prevDay, prevGold, prevStamina, Session);
        }

        public void SaveGame()
        {
            if (Session == null || SaveStorage == null) return;

            var dto = new GameSaveDto
            {
                seasonIndex = _currentSeasonIndex + 1,
                day = Session.TimeWeather.Day,
                gold = Session.Farmer.Gold,
                stamina = Session.Farmer.Stamina
            };

            SaveStorage.Save(saveSlotIndex, dto);
            SaveStorage.SaveMarketAndUpgrades(saveSlotIndex, Session);
            SaveExtraState(saveSlotIndex);
        }

        public void LoadGame()
        {
            AbortActiveQte();
            dayTransitionOverlay?.HideImmediate();
            if (Session == null || SaveStorage == null) return;

            GameSaveDto dto = SaveStorage.Load(saveSlotIndex);
            if (dto == null) return;

            SaveStorage.LoadAndRestoreMarketAndUpgrades(saveSlotIndex, Session);
            TryRestoreDay(Session.TimeWeather, dto.day);

            Session.Farmer.SetStamina(dto.stamina);

            int deltaGold = dto.gold - Session.Farmer.Gold;
            if (deltaGold > 0) Session.Farmer.AddGold(deltaGold);
            else if (deltaGold < 0) Session.Farmer.SpendGold(-deltaGold);

            LoadExtraState(saveSlotIndex);

            // Đưa trạng thái về Playing nếu file save hợp lệ để tránh kẹt GameOver cũ
            SetPropOrField(Session, "State", "_state", GameState.Playing);

            ApplyEndlessRules();
            farmerController?.SyncFromSession();
            farmGridView?.RefreshAll(Session.Grid);
            gameHudView?.Refresh(Session);
        }

        private string GetExtraSavePath(int slot) =>
            Path.Combine(SaveDirectoryPath, $"slot_{slot}_extra.json");

        private void SaveExtraState(int slot)
        {
            if (Session?.Grid == null || Session?.Farmer == null) return;

            var extra = new ExtraSaveDto
            {
                width = Session.Grid.Width,
                height = Session.Grid.Height
            };

            for (int y = 0; y < Session.Grid.Height; y++)
            {
                for (int x = 0; x < Session.Grid.Width; x++)
                {
                    var tile = Session.Grid.GetTile(x, y);
                    if (tile == null) continue;

                    bool isTilled = ReadBool(tile, "IsTilled", "isTilled", "Tilled");
                    bool isWatered = ReadBool(tile, "IsWatered", "isWatered", "Watered");
                    object crop = GetPropOrField(tile, "Crop", "crop") ?? GetPropOrField(tile, "PlantedCrop", "plantedCrop");

                    if (!isTilled && !isWatered && crop == null) continue;

                    extra.tiles.Add(new TileSaveDto
                    {
                        x = x,
                        y = y,
                        isTilled = isTilled,
                        isWatered = isWatered,
                        cropId = crop != null
                            ? (GetPropOrField(crop, "CropId", "cropId") as string ?? GetPropOrField(crop, "Id", "id") as string)
                            : null,
                        growthDays = crop != null
                            ? ReadInt(crop, "GrowthDays", "growthDays", "DaysGrown", "AgeDays")
                            : 0,
                        quality = crop != null
                            ? GetPropOrField(crop, "Quality", "quality")?.ToString()
                            : null
                    });
                }
            }

            object inv = Session.Farmer.Inventory;
            if (inv != null)
            {
                object dictObj = GetPropOrField(inv, "Items", "_items") ?? GetPropOrField(inv, "Entries", "_entries");
                if (dictObj is IDictionary dict)
                {
                    foreach (DictionaryEntry entry in dict)
                    {
                        if (entry.Key is string key && entry.Value is int count && count > 0)
                        {
                            extra.inventory.Add(new InventoryItemDto { itemId = key, count = count });
                        }
                    }
                }
            }

            Directory.CreateDirectory(SaveDirectoryPath);
            File.WriteAllText(GetExtraSavePath(slot), JsonUtility.ToJson(extra, true));
        }

        private void LoadExtraState(int slot)
        {
            string path = GetExtraSavePath(slot);
            if (!File.Exists(path) || Session?.Grid == null) return;

            var extra = JsonUtility.FromJson<ExtraSaveDto>(File.ReadAllText(path));
            if (extra == null) return;

            // Reset toàn bộ ô trước khi nạp
            for (int y = 0; y < Session.Grid.Height; y++)
            {
                for (int x = 0; x < Session.Grid.Width; x++)
                {
                    var tile = Session.Grid.GetTile(x, y);
                    if (tile == null) continue;
                    SetPropOrField(tile, "IsTilled", "isTilled", false);
                    SetPropOrField(tile, "IsWatered", "isWatered", false);
                    SetPropOrField(tile, "Crop", "crop", null);
                }
            }

            if (extra.tiles != null)
            {
                foreach (var t in extra.tiles)
                {
                    if (t.x < 0 || t.x >= Session.Grid.Width || t.y < 0 || t.y >= Session.Grid.Height) continue;
                    var tile = Session.Grid.GetTile(t.x, t.y);
                    if (tile == null) continue;

                    SetPropOrField(tile, "IsTilled", "isTilled", t.isTilled);
                    SetPropOrField(tile, "IsWatered", "isWatered", t.isWatered);

                    if (!string.IsNullOrEmpty(t.cropId) && Session.CropFactory != null)
                    {
                        var crop = Session.CropFactory.CreateCrop(t.cropId);
                        if (crop != null)
                        {
                            SetPropOrField(crop, "GrowthDays", "growthDays", t.growthDays);
                            if (!string.IsNullOrEmpty(t.quality) && Enum.TryParse(t.quality, out CropQuality q))
                                SetPropOrField(crop, "Quality", "quality", q);
                            SetPropOrField(tile, "Crop", "crop", crop);
                        }
                    }
                }
            }

            // Khôi phục Inventory nếu tồn tại dữ liệu
            object inv = Session.Farmer?.Inventory;
            if (inv != null && extra.inventory != null && extra.inventory.Count > 0)
            {
                object dictObj = GetPropOrField(inv, "Items", "_items") ?? GetPropOrField(inv, "Entries", "_entries");
                if (dictObj is IDictionary dict)
                {
                    dict.Clear();
                    foreach (var item in extra.inventory)
                    {
                        if (!string.IsNullOrEmpty(item.itemId) && item.count > 0)
                            dict[item.itemId] = item.count;
                    }
                }
            }
        }

        private void ApplyEndlessRules()
        {
            if (Session?.Rules == null) return;
            Session.Rules.EndlessMode = endlessMode;
            Session.Rules.BaseQuotaGold = Math.Max(1, baseQuotaGold);
            Session.Rules.QuotaStepPerCycle = Math.Max(0, quotaStepPerCycle);
            Session.Rules.CycleLengthDays = Math.Max(1, cycleLengthDays);
        }

        private void EnsureDayOverlay()
        {
            if (dayTransitionOverlay != null) return;

            dayTransitionOverlay = FindAnyObjectByType<DayTransitionOverlay>();
            if (dayTransitionOverlay == null)
            {
                dayTransitionOverlay = gameObject.AddComponent<DayTransitionOverlay>();
            }
        }

        private static void TryRestoreDay(object timeWeather, int targetDay)
        {
            if (timeWeather == null || targetDay < 1) return;

            MethodInfo restoreMethod = timeWeather.GetType().GetMethod(
                "RestoreState",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (restoreMethod != null && restoreMethod.GetParameters().Length == 3)
            {
                object curTime = GetPropOrField(timeWeather, "CurrentTimeMinutes", "currentTimeMinutes") ?? (6f * 60f);
                object curWeather = GetPropOrField(timeWeather, "CurrentWeather", "currentWeather") ?? WeatherType.Sunny;
                restoreMethod.Invoke(timeWeather, new object[] { targetDay, Convert.ToSingle(curTime), curWeather });
                return;
            }

            MethodInfo setDay = timeWeather.GetType().GetMethod(
                "SetDay",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(int) },
                null);
            if (setDay != null)
            {
                setDay.Invoke(timeWeather, new object[] { targetDay });
                return;
            }

            PropertyInfo dayProp = timeWeather.GetType().GetProperty(
                "Day",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (dayProp != null && dayProp.CanWrite)
            {
                dayProp.SetValue(timeWeather, targetDay);
            }
        }

        private static bool ReadBool(object obj, params string[] names)
        {
            foreach (var n in names)
            {
                var v = GetPropOrField(obj, n, n);
                if (v is bool b) return b;
            }
            return false;
        }

        private static int ReadInt(object obj, params string[] names)
        {
            foreach (var n in names)
            {
                var v = GetPropOrField(obj, n, n);
                if (v is int i) return i;
            }
            return 0;
        }

        private static object GetPropOrField(object obj, string propName, string fieldName)
        {
            if (obj == null) return null;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null) return p.GetValue(obj);
            FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f?.GetValue(obj);
        }

        private static void SetPropOrField(object obj, string propName, string fieldName, object value)
        {
            if (obj == null) return;
            Type t = obj.GetType();
            PropertyInfo p = t.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null && p.CanWrite)
            {
                p.SetValue(obj, value);
                return;
            }
            FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            f?.SetValue(obj, value);
        }

        private void AbortActiveQte()
        {
            if (farmerController == null)
            {
                farmerController = FindAnyObjectByType<FarmerController>();
            }
            farmerController?.AbortActiveQte();
        }

        private void BindViews()
        {
            farmGridView?.Bind(Session);
            farmerController?.Bind(Session, farmGridView, gameHudView);
            gameHudView?.Bind(Session, this);
            EnsureDayOverlay();
        }

        private static CropSpec[] LoadCrops(string path)
        {
            if (!File.Exists(path))
                return Array.Empty<CropSpec>();

            if (TryInvokeStaticLoader(
                    new[] { "LoadCropsFromFile", "LoadCropSpecs", "LoadCrops", "LoadCropSpecsFromJson" },
                    path,
                    out List<CropSpec> fromList) &&
                fromList != null &&
                fromList.Count > 0)
            {
                return fromList.ToArray();
            }

            if (TryInvokeStaticLoader(
                    new[] { "LoadCropSpecs", "LoadCrops", "LoadCropSpecsFromFile", "LoadCropSpecsFromJson" },
                    path,
                    out CropSpec[] fromLoader) &&
                fromLoader != null &&
                fromLoader.Length > 0)
            {
                return fromLoader;
            }

            string json = File.ReadAllText(path);
            var wrapper = JsonUtility.FromJson<CropSpecListWrapper>(WrapJsonArrayIfNeeded(json, "crops"));
            if (wrapper?.crops == null || wrapper.crops.Count == 0)
                return Array.Empty<CropSpec>();

            var result = new List<CropSpec>(wrapper.crops.Count);
            foreach (var entry in wrapper.crops)
            {
                if (entry == null || string.IsNullOrWhiteSpace(entry.cropId)) continue;
                result.Add(new CropSpec(
                    entry.cropId,
                    string.IsNullOrWhiteSpace(entry.name) ? entry.cropId : entry.name,
                    entry.seedCost,
                    entry.sellPrice,
                    Math.Max(1, entry.daysToGrow),
                    Math.Max(0, entry.regrowDays),
                    entry.regrowable));
            }
            return result.ToArray();
        }

        private static SeasonConfig[] LoadSeasons(string path)
        {
            if (!File.Exists(path))
                return Array.Empty<SeasonConfig>();

            if (TryInvokeStaticLoader(
                    new[] { "LoadSeasonsFromFile", "LoadSeasonConfigs", "LoadSeasons", "LoadSeasonConfigsFromJson" },
                    path,
                    out List<SeasonConfig> fromList) &&
                fromList != null &&
                fromList.Count > 0)
            {
                return fromList.ToArray();
            }

            if (TryInvokeStaticLoader(
                    new[] { "LoadSeasonConfigs", "LoadSeasons", "LoadSeasonConfigsFromFile", "LoadSeasonConfigsFromJson" },
                    path,
                    out SeasonConfig[] fromLoader) &&
                fromLoader != null &&
                fromLoader.Length > 0)
            {
                return fromLoader;
            }

            string json = File.ReadAllText(path);
            var wrapper = JsonUtility.FromJson<SeasonConfigListWrapper>(WrapJsonArrayIfNeeded(json, "seasons"));
            if (wrapper?.seasons == null || wrapper.seasons.Count == 0)
                return Array.Empty<SeasonConfig>();

            var result = new List<SeasonConfig>(wrapper.seasons.Count);
            foreach (var entry in wrapper.seasons)
            {
                if (entry == null) continue;
                result.Add(new SeasonConfig(
                    entry.seasonId > 0 ? entry.seasonId : 1,
                    string.IsNullOrWhiteSpace(entry.name) ? "Spring" : entry.name,
                    entry.goalGold > 0 ? Math.Min(entry.goalGold, 350) : 350,
                    entry.maxDays > 0 ? Math.Max(entry.maxDays, 9999) : 9999,
                    entry.rainChance));
            }
            return result.ToArray();
        }

        private static bool TryInvokeStaticLoader<T>(string[] methodNames, string path, out T result)
        {
            result = default;
            Type loaderType = typeof(JsonConfigLoader);

            foreach (string name in methodNames)
            {
                MethodInfo method = loaderType.GetMethod(
                    name,
                    BindingFlags.Public | BindingFlags.Static,
                    null,
                    new[] { typeof(string) },
                    null);

                if (method == null) continue;

                try
                {
                    object invoked = method.Invoke(null, new object[] { path });
                    if (invoked is T typed)
                    {
                        result = typed;
                        return true;
                    }
                }
                catch
                {
                    // Thử signature/loader tiếp theo nếu không khớp
                }
            }
            return false;
        }

        private static string WrapJsonArrayIfNeeded(string rawJson, string propertyName)
        {
            if (string.IsNullOrWhiteSpace(rawJson))
                return "{\"" + propertyName + "\":[]}";

            string trimmed = rawJson.TrimStart();
            if (trimmed.StartsWith("["))
                return "{\"" + propertyName + "\":" + trimmed + "}";

            return rawJson;
        }

        [Serializable]
        private sealed class ExtraSaveDto
        {
            public int width;
            public int height;
            public List<TileSaveDto> tiles = new List<TileSaveDto>();
            public List<InventoryItemDto> inventory = new List<InventoryItemDto>();
        }

        [Serializable]
        private sealed class TileSaveDto
        {
            public int x;
            public int y;
            public bool isTilled;
            public bool isWatered;
            public string cropId;
            public int growthDays;
            public string quality;
        }

        [Serializable]
        private sealed class InventoryItemDto
        {
            public string itemId;
            public int count;
        }

        [Serializable]
        private sealed class CropSpecListWrapper
        {
            public List<CropEntry> crops;
        }

        [Serializable]
        private sealed class CropEntry
        {
            public string cropId;
            public string name;
            public int seedCost;
            public int sellPrice;
            public int daysToGrow;
            public int regrowDays;
            public bool regrowable;
        }

        [Serializable]
        private sealed class SeasonConfigListWrapper
        {
            public List<SeasonEntry> seasons;
        }

        [Serializable]
        private sealed class SeasonEntry
        {
            public int seasonId;
            public string name;
            public int goalGold;
            public int maxDays;
            public double rainChance;
        }
    }
}