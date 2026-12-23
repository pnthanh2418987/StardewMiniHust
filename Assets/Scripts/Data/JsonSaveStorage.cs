using System;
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
    }
}