using System;
using System.Collections.Generic;
using System.IO;
using StardewMini.Core.Domain;
using StardewMini.Core.Systems;
using UnityEngine;

namespace StardewMini.Data
{
    public static class JsonConfigLoader
    {
        public static List<CropSpec> LoadCropsFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new InvalidCropDataException($"Crop config file not found: {filePath}");

            string json = File.ReadAllText(filePath);
            return ParseCrops(json);
        }

        public static List<CropSpec> ParseCrops(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new InvalidCropDataException("Crop config JSON is empty.");

            CropCatalogDto dto;
            try
            {
                dto = JsonUtility.FromJson<CropCatalogDto>(json);
            }
            catch (Exception ex)
            {
                throw new InvalidCropDataException($"Failed to parse crop config JSON: {ex.Message}");
            }

            if (dto == null || dto.crops == null || dto.crops.Count == 0)
                throw new InvalidCropDataException("Crop catalog is empty or invalid.");

            var result = new List<CropSpec>(dto.crops.Count);
            foreach (var c in dto.crops)
            {
                if (string.IsNullOrWhiteSpace(c.cropId) || c.daysToGrow <= 0)
                    throw new InvalidCropDataException($"Invalid crop entry: '{c.cropId}'.");

                result.Add(new CropSpec(
                    c.cropId,
                    c.name,
                    c.seedCost,
                    c.sellPrice,
                    c.daysToGrow,
                    c.regrowDays,
                    c.isRegrowable));
            }

            return result;
        }

        public static List<SeasonConfig> LoadSeasonsFromFile(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath) || !File.Exists(filePath))
                throw new SaveCorruptedException($"Season config file not found: {filePath}");

            string json = File.ReadAllText(filePath);
            return ParseSeasons(json);
        }

        public static List<SeasonConfig> ParseSeasons(string json)
        {
            if (string.IsNullOrWhiteSpace(json))
                throw new SaveCorruptedException("Season config JSON is empty.");

            SeasonCatalogDto dto;
            try
            {
                dto = JsonUtility.FromJson<SeasonCatalogDto>(json);
            }
            catch (Exception ex)
            {
                throw new SaveCorruptedException("Failed to parse season config JSON.", ex);
            }

            if (dto == null || dto.seasons == null || dto.seasons.Count == 0)
                throw new SaveCorruptedException("Season catalog is empty or invalid.");

            var result = new List<SeasonConfig>(dto.seasons.Count);
            foreach (var s in dto.seasons)
            {
                result.Add(new SeasonConfig(
                    s.seasonIndex,
                    s.seasonName,
                    s.goalGold,
                    s.maxDays,
                    s.rainProbability));
            }

            return result;
        }
    }
}