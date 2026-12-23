using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using StardewMini.Core.Domain;
using UnityEngine;

namespace StardewMini.Data
{
    public sealed class JsonSaveStorage
    {
        public string SaveDirectory { get; }

        public JsonSaveStorage(string saveDirectory)
        {
            if (string.IsNullOrWhiteSpace(saveDirectory))
                throw new ArgumentException("Save directory cannot be empty.", nameof(saveDirectory));

            SaveDirectory = saveDirectory;
        }

        public string GetSlotPath(int slotIndex) =>
            Path.Combine(SaveDirectory, $"save_slot_{slotIndex}.json");

        public string GetMarketUpgradeSlotPath(int slotIndex) =>
            Path.Combine(SaveDirectory, $"market_upgrades_slot_{slotIndex}.json");

        public string GetWorldSlotPath(int slotIndex) =>
            Path.Combine(SaveDirectory, $"world_slot_{slotIndex}.json");

        public bool Exists(int slotIndex) => File.Exists(GetSlotPath(slotIndex));

        public void Save(int slotIndex, GameSaveDto saveData)
        {
            if (saveData == null)
                throw new ArgumentNullException(nameof(saveData));

            if (!Directory.Exists(SaveDirectory))
                Directory.CreateDirectory(SaveDirectory);

            string json = JsonUtility.ToJson(saveData, prettyPrint: true);
            File.WriteAllText(GetSlotPath(slotIndex), json);
        }

        public void SaveMarketAndUpgrades(int slotIndex, object session)
        {
            if (session == null) return;

            if (!Directory.Exists(SaveDirectory))
                Directory.CreateDirectory(SaveDirectory);

            var payload = new MarketUpgradePayload
            {
                cropId = "turnip",
                todayMult = 1.0f,
                tomorrowMult = 1.0f,
                dayAfterMult = 1.0f
            };

            object market = GetPropOrField(session, "Market", "market");
            if (market != null)
            {
                payload.todayMult = ReadFloatMethod(market, "GetMultiplier", "turnip", payload.todayMult);
                payload.tomorrowMult = ReadFloatMethod(market, "GetForecastMultiplier", "turnip", payload.tomorrowMult);
                payload.dayAfterMult = ReadFloatMethod(market, "GetDayAfterMultiplier", "turnip", payload.dayAfterMult);
            }

            object upgrades = GetPropOrField(session, "Upgrades", "upgrades");
            if (upgrades != null)
            {
                payload.staminaLevel = ReadInt(upgrades, "StaminaLevel", "staminaLevel", 0);
                payload.fertilizerLevel = ReadInt(upgrades, "FertilizerLevel", "fertilizerLevel", 0);
                payload.forecastUnlocked = ReadBool(upgrades, "ForecastUnlocked", "forecastUnlocked", false);
            }

            string json = JsonUtility.ToJson(payload, prettyPrint: true);
            File.WriteAllText(GetMarketUpgradeSlotPath(slotIndex), json);
        }

        public void LoadAndRestoreMarketAndUpgrades(int slotIndex, object session)
        {
            if (session == null) return;

            string path = GetMarketUpgradeSlotPath(slotIndex);
            if (!File.Exists(path)) return;

            string json = File.ReadAllText(path);
            if (string.IsNullOrWhiteSpace(json)) return;

            MarketUpgradePayload payload;
            try
            {
                payload = JsonUtility.FromJson<MarketUpgradePayload>(json);
            }
            catch
            {
                return;
            }

            if (payload == null) return;

            object market = GetPropOrField(session, "Market", "market");
            if (market != null)
            {
                MethodInfo restoreMarket = market.GetType().GetMethod(
                    "RestoreState",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (restoreMarket != null && restoreMarket.GetParameters().Length == 4)
                {
                    ParameterInfo[] ps = restoreMarket.GetParameters();
                    object p1 = ConvertArg(payload.todayMult, ps[1].ParameterType);
                    object p2 = ConvertArg(payload.tomorrowMult, ps[2].ParameterType);
                    object p3 = ConvertArg(payload.dayAfterMult, ps[3].ParameterType);

                    restoreMarket.Invoke(market, new object[]
                    {
                        string.IsNullOrWhiteSpace(payload.cropId) ? "turnip" : payload.cropId,
                        p1,
                        p2,
                        p3
                    });
                }
            }

            object upgrades = GetPropOrField(session, "Upgrades", "upgrades");
            if (upgrades != null)
            {
                MethodInfo restoreUpgrades = upgrades.GetType().GetMethod(
                    "Restore",
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);

                if (restoreUpgrades != null && restoreUpgrades.GetParameters().Length == 3)
                {
                    restoreUpgrades.Invoke(upgrades, new object[]
                    {
                        payload.staminaLevel,
                        payload.fertilizerLevel,
                        payload.forecastUnlocked
                    });
                }
            }

            object rhythm = GetPropOrField(session, "Rhythm", "rhythm")
                         ?? GetPropOrField(session, "QualityTracker", "qualityTracker");
            rhythm?.GetType()
                .GetMethod("Clear", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic)
                ?.Invoke(rhythm, null);
        }

        public void SaveWorldState(int slotIndex, object session)
        {
            if (session == null) return;

            object gridObj = GetPropOrField(session, "Grid", "grid");
            object farmerObj = GetPropOrField(session, "Farmer", "farmer");
            if (gridObj == null && farmerObj == null) return;

            var payload = new WorldStatePayload();

            if (gridObj is FarmGrid grid)
            {
                payload.gridWidth = grid.Width;
                payload.gridHeight = grid.Height;

                for (int y = 0; y < grid.Height; y++)
                {
                    for (int x = 0; x < grid.Width; x++)
                    {
                        FarmTile tile = grid.GetTile(x, y);
                        if (tile == null) continue;

                        CropBase crop = tile.Crop;
                        bool hasCrop = crop != null;
                        if (tile.SoilState == SoilState.Grass && !hasCrop) continue;

                        bool isHarvested = false;
                        if (crop is SingleHarvestCrop)
                            isHarvested = ReadBool(crop, "IsHarvested", "_isHarvested", false);

                        payload.tiles.Add(new TileSaveEntry
                        {
                            x = x,
                            y = y,
                            soilState = tile.SoilState.ToString(),
                            isTilled = tile.SoilState != SoilState.Grass,
                            isWatered = tile.SoilState == SoilState.Watered,
                            isWateredToday = hasCrop && crop.IsWateredToday,
                            isHarvested = isHarvested,
                            cropId = hasCrop ? crop.CropId : null,
                            growthDays = hasCrop ? crop.CurrentAgeDays : 0,
                            quality = hasCrop
                                ? GetPropOrField(crop, "Quality", "quality")?.ToString()
                                : null
                        });
                    }
                }
            }

            object inv = farmerObj != null ? GetPropOrField(farmerObj, "Inventory", "inventory") : null;
            if (inv != null)
            {
                foreach (var (itemId, count) in EnumerateInventoryItems(inv))
                {
                    if (!string.IsNullOrEmpty(itemId) && count > 0)
                        payload.inventory.Add(new InventoryEntry { itemId = itemId, count = count });
                }
            }

            if (!Directory.Exists(SaveDirectory))
                Directory.CreateDirectory(SaveDirectory);

            File.WriteAllText(GetWorldSlotPath(slotIndex), JsonUtility.ToJson(payload, prettyPrint: true));
        }

        public bool LoadAndRestoreWorldState(int slotIndex, object session)
        {
            if (session == null) return false;

            string path = GetWorldSlotPath(slotIndex);
            if (!File.Exists(path)) return false;

            WorldStatePayload payload;
            try
            {
                payload = JsonUtility.FromJson<WorldStatePayload>(File.ReadAllText(path));
            }
            catch
            {
                return false;
            }

            if (payload == null) return false;

            object gridObj = GetPropOrField(session, "Grid", "grid");
            object cropFactory = GetPropOrField(session, "CropFactory", "cropFactory");
            if (gridObj is FarmGrid grid)
            {
                grid.Reset();

                if (payload.tiles != null)
                {
                    foreach (TileSaveEntry t in payload.tiles)
                    {
                        if (!grid.InBounds(t.x, t.y)) continue;
                        FarmTile tile = grid.GetTile(t.x, t.y);
                        if (tile == null) continue;

                        tile.SoilState = ResolveSoilState(t);

                        if (!string.IsNullOrEmpty(t.cropId) && cropFactory != null)
                        {
                            MethodInfo createCrop = cropFactory.GetType().GetMethod("CreateCrop", new[] { typeof(string) });
                            object cropObj = createCrop?.Invoke(cropFactory, new object[] { t.cropId });
                            if (cropObj is CropBase crop)
                            {
                                RestoreCropAge(crop, Math.Max(0, t.growthDays));
                                crop.IsWateredToday = t.isWateredToday || tile.SoilState == SoilState.Watered;

                                if (crop is SingleHarvestCrop && t.isHarvested)
                                    SetPrivateField(crop, "_isHarvested", true);

                                if (!string.IsNullOrEmpty(t.quality))
                                {
                                    object parsedQuality = TryParseEnum(crop.GetType(), t.quality);
                                    if (parsedQuality != null)
                                        SetPropOrField(crop, "Quality", "quality", parsedQuality);
                                }

                                tile.Crop = crop;
                            }
                        }
                    }
                }
            }

            object farmerObj = GetPropOrField(session, "Farmer", "farmer");
            if (farmerObj is Farmer farmer && payload.inventory != null)
            {
                var itemMap = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
                foreach (InventoryEntry item in payload.inventory)
                {
                    if (!string.IsNullOrEmpty(item.itemId) && item.count > 0)
                        itemMap[item.itemId] = item.count;
                }

                farmer.Inventory.Clear();
                foreach (var pair in itemMap)
                    farmer.Inventory.AddItem(pair.Key, pair.Value);
            }

            return true;
        }

        public void RestoreFarmerState(object session, int stamina, int gold)
        {
            object farmerObj = GetPropOrField(session, "Farmer", "farmer");
            if (farmerObj is not Farmer farmer) return;

            var items = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var pair in farmer.Inventory.Items)
                items[pair.Key] = pair.Value;

            farmer.RestoreState(stamina, gold, farmer.Position, items);
        }

        public bool TryLoad(int slotIndex, out GameSaveDto dto)
        {
            dto = null;
            if (!Exists(slotIndex)) return false;

            try
            {
                dto = Load(slotIndex);
                return dto != null;
            }
            catch
            {
                return false;
            }
        }

        public GameSaveDto Load(int slotIndex)
        {
            string path = GetSlotPath(slotIndex);
            if (!File.Exists(path))
                throw new SaveCorruptedException($"Save file not found: {path}");

            string json = File.ReadAllText(path);
            return Deserialize(json);
        }

        public static GameSaveDto Deserialize(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new SaveCorruptedException("Save JSON is empty.");

            GameSaveDto dto;
            try
            {
                dto = JsonUtility.FromJson<GameSaveDto>(json);
            }
            catch (Exception ex)
            {
                throw new SaveCorruptedException("Save file JSON is corrupted or malformed.", ex);
            }

            if (dto == null || dto.day < 1 || dto.seasonIndex < 1)
                throw new SaveCorruptedException("Save file is missing valid day/season fields.");

            return dto;
        }

        private static void RestoreCropAge(CropBase crop, int ageDays)
        {
            if (crop == null) return;

            PropertyInfo prop = typeof(CropBase).GetProperty(
                "CurrentAgeDays",
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (prop != null && prop.CanWrite)
            {
                prop.SetValue(crop, ageDays);
                return;
            }

            // Auto-property backing field <CurrentAgeDays>k__BackingField
            FieldInfo backing = typeof(CropBase).GetField(
                "<CurrentAgeDays>k__BackingField",
                BindingFlags.Instance | BindingFlags.NonPublic);
            backing?.SetValue(crop, ageDays);
        }

        private static void SetPrivateField(object obj, string fieldName, object value)
        {
            if (obj == null) return;
            Type t = obj.GetType();
            while (t != null)
            {
                FieldInfo f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
                if (f != null)
                {
                    f.SetValue(obj, value);
                    return;
                }
                t = t.BaseType;
            }
        }

        private static SoilState ResolveSoilState(TileSaveEntry entry)
        {
            if (!string.IsNullOrWhiteSpace(entry.soilState) &&
                Enum.TryParse(entry.soilState, ignoreCase: true, out SoilState parsed))
            {
                return parsed;
            }

            if (entry.isWatered) return SoilState.Watered;
            if (entry.isTilled) return SoilState.Tilled;
            return SoilState.Grass;
        }

        private static IEnumerable<(string itemId, int count)> EnumerateInventoryItems(object inv)
        {
            if (inv is Inventory typedInv)
            {
                foreach (var pair in typedInv.Items)
                    yield return (pair.Key, pair.Value);
                yield break;
            }

            object itemsObj = GetPropOrField(inv, "Items", "_items") ?? inv;
            if (itemsObj is not IEnumerable enumerable) yield break;

            foreach (object entry in enumerable)
            {
                if (entry == null) continue;
                Type t = entry.GetType();
                if (t.IsGenericType && t.GetGenericTypeDefinition() == typeof(KeyValuePair<,>))
                {
                    object key = t.GetProperty("Key")?.GetValue(entry);
                    object val = t.GetProperty("Value")?.GetValue(entry);
                    if (key is string k && val is int c)
                        yield return (k, c);
                }
                else if (entry is DictionaryEntry de && de.Key is string k && de.Value is int c)
                {
                    yield return (k, c);
                }
            }
        }

        private static object TryParseEnum(Type ownerType, string rawValue)
        {
            PropertyInfo qp = ownerType.GetProperty("Quality", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            Type enumType = qp?.PropertyType;
            if (enumType == null || !enumType.IsEnum) return null;
            try { return Enum.Parse(enumType, rawValue, ignoreCase: true); }
            catch { return null; }
        }

        private static float ReadFloatMethod(object market, string methodName, string cropId, float fallback)
        {
            MethodInfo m = market.GetType().GetMethod(
                methodName,
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic,
                null,
                new[] { typeof(string) },
                null);

            if (m == null) return fallback;

            object val = m.Invoke(market, new object[] { cropId });
            if (val is float f) return f;
            if (val is double d) return (float)d;
            return val != null ? Convert.ToSingle(val) : fallback;
        }

        private static object ConvertArg(float value, Type targetType)
        {
            if (targetType == typeof(double)) return (double)value;
            return value;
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

        private static int ReadInt(object obj, string propName, string fieldName, int fallback)
        {
            object val = GetPropOrField(obj, propName, fieldName);
            return val is int i ? i : (val != null ? Convert.ToInt32(val) : fallback);
        }

        private static bool ReadBool(object obj, string propName, string fieldName, bool fallback)
        {
            object val = GetPropOrField(obj, propName, fieldName);
            return val is bool b ? b : (val != null ? Convert.ToBoolean(val) : fallback);
        }

        [Serializable]
        private sealed class MarketUpgradePayload
        {
            public string cropId = "turnip";
            public float todayMult = 1.0f;
            public float tomorrowMult = 1.0f;
            public float dayAfterMult = 1.0f;
            public int staminaLevel;
            public int fertilizerLevel;
            public bool forecastUnlocked;
        }

        [Serializable]
        private sealed class WorldStatePayload
        {
            public int gridWidth;
            public int gridHeight;
            public List<TileSaveEntry> tiles = new List<TileSaveEntry>();
            public List<InventoryEntry> inventory = new List<InventoryEntry>();
        }

        [Serializable]
        private sealed class TileSaveEntry
        {
            public int x;
            public int y;
            public string soilState;
            public bool isTilled;
            public bool isWatered;
            public bool isWateredToday;
            public bool isHarvested;
            public string cropId;
            public int growthDays;
            public string quality;
        }

        [Serializable]
        private sealed class InventoryEntry
        {
            public string itemId;
            public int count;
        }
    }
}