using System;
using System.IO;
using System.Reflection;
using StardewMini.Core.Systems;
using UnityEngine;

namespace StardewMini.UnityApp
{
    [Serializable]
    public sealed class EndlessHighScoreData
    {
        public int bestGold;
        public int bestDay;
        public int bestCombo;
        public int milestonesCleared;
        public string lastUpdatedUtc;
    }

    public sealed class EndlessHighScoreTracker : MonoBehaviour
    {
        [Header("Endless Quota Scaling")]
        [SerializeField] private int baseQuotaGold = 350;
        [SerializeField] private int quotaStepPerCycle = 250;
        [SerializeField] private int cycleLengthDays = 7;
        [SerializeField] private bool endlessMode = true;

        [Header("References")]
        [SerializeField] private GameBootstrap bootstrap;

        public EndlessHighScoreData Record { get; private set; } = new EndlessHighScoreData();
        public bool EndlessMode => endlessMode;

        private string FilePath => Path.Combine(Application.persistentDataPath, "Saves", "endless_highscore.json");

        private void Awake()
        {
            LoadRecord();
        }

        private void LateUpdate()
        {
            if (bootstrap == null) bootstrap = FindAnyObjectByType<GameBootstrap>();
            var session = bootstrap?.Session;
            if (session == null) return;

            if (endlessMode)
                EnsureEndlessDayCap(session);

            UpdateHighScores(session);
        }

        public int GetCurrentQuotaGold(int day)
        {
            int safeDay = Math.Max(1, day);
            int cycleIndex = (safeDay - 1) / Math.Max(1, cycleLengthDays);
            return baseQuotaGold + cycleIndex * quotaStepPerCycle;
        }

        public string BuildHudSummary(GameSession session)
        {
            if (session == null) return string.Empty;

            int day = session.TimeWeather?.Day ?? 1;
            int gold = session.Farmer?.Gold ?? 0;
            int quota = GetCurrentQuotaGold(day);
            int combo = ReadCombo(session);

            int nextBestGold = Math.Max(Record.bestGold, gold);
            int nextBestDay = Math.Max(Record.bestDay, day);
            int nextBestCombo = Math.Max(Record.bestCombo, combo);

            string modeTag = endlessMode ? "ENDLESS" : "SEASON";
            return $"[{modeTag}] Quota:{gold}/{quota} | BestG:{nextBestGold} BestD:{nextBestDay} BestC:{nextBestCombo}";
        }

        public void UpdateHighScores(GameSession session)
        {
            if (session?.Farmer == null || session.TimeWeather == null) return;

            int gold = session.Farmer.Gold;
            int day = session.TimeWeather.Day;
            int combo = ReadCombo(session);
            int quota = GetCurrentQuotaGold(day);

            bool changed = false;

            if (gold > Record.bestGold) { Record.bestGold = gold; changed = true; }
            if (day > Record.bestDay) { Record.bestDay = day; changed = true; }
            if (combo > Record.bestCombo) { Record.bestCombo = combo; changed = true; }

            int cleared = gold / Math.Max(1, quota);
            if (cleared > Record.milestonesCleared) { Record.milestonesCleared = cleared; changed = true; }

            if (changed) SaveRecord();
        }

        public void LoadRecord()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    Record = new EndlessHighScoreData();
                    return;
                }

                string json = File.ReadAllText(FilePath);
                var loaded = JsonUtility.FromJson<EndlessHighScoreData>(json);
                if (loaded != null) Record = loaded;
            }
            catch
            {
                Record = new EndlessHighScoreData();
            }
        }

        public void SaveRecord()
        {
            try
            {
                string dir = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
                    Directory.CreateDirectory(dir);

                Record.lastUpdatedUtc = DateTime.UtcNow.ToString("O");
                File.WriteAllText(FilePath, JsonUtility.ToJson(Record, prettyPrint: true));
            }
            catch
            {
                // Tránh gián đoạn Play Mode nếu lỗi I/O
            }
        }

        private static void EnsureEndlessDayCap(GameSession session)
        {
            object tw = session.TimeWeather;
            if (tw == null) return;

            var maxDaysProp = tw.GetType().GetProperty("MaxDays", BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (maxDaysProp != null && maxDaysProp.CanWrite && maxDaysProp.PropertyType == typeof(int))
            {
                int currentCap = (int)maxDaysProp.GetValue(tw);
                int day = session.TimeWeather.Day;
                if (day >= currentCap - 1)
                    maxDaysProp.SetValue(tw, day + 30);
            }
        }

        private static int ReadCombo(GameSession session)
        {
            object rhythm = GetPropOrField(session, "Rhythm", "rhythm")
                         ?? GetPropOrField(session, "QualityTracker", "qualityTracker");
            if (rhythm == null) return 0;

            object val = GetPropOrField(rhythm, "Combo", "combo")
                      ?? GetPropOrField(rhythm, "CurrentCombo", "currentCombo")
                      ?? GetPropOrField(rhythm, "Streak", "streak");
            return val is int i ? i : 0;
        }

        private static object GetPropOrField(object obj, string propName, string fieldName)
        {
            if (obj == null) return null;
            var t = obj.GetType();
            var p = t.GetProperty(propName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            if (p != null) return p.GetValue(obj);
            var f = t.GetField(fieldName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
            return f?.GetValue(obj);
        }
    }
}