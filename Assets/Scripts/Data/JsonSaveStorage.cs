using System;
using System.IO;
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

        public void Save(int slotIndex, GameSaveDto saveData)
        {
            if (saveData == null)
                throw new ArgumentNullException(nameof(saveData));

            if (!Directory.Exists(SaveDirectory))
                Directory.CreateDirectory(SaveDirectory);

            string json = JsonUtility.ToJson(saveData, prettyPrint: true);
            File.WriteAllText(GetSlotPath(slotIndex), json);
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
    }
}