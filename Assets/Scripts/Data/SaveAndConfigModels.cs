using System;
using System.Collections.Generic;

namespace StardewMini.Data
{
    [Serializable]
    public sealed class CropSpecDto
    {
        public string cropId;
        public string name;
        public int seedCost;
        public int sellPrice;
        public int daysToGrow;
        public int regrowDays;
        public bool isRegrowable;
    }

    [Serializable]
    public sealed class CropCatalogDto
    {
        public List<CropSpecDto> crops = new List<CropSpecDto>();
    }

    [Serializable]
    public sealed class SeasonConfigDto
    {
        public int seasonIndex;
        public string seasonName;
        public int goalGold;
        public int maxDays;
        public double rainProbability;
    }

    [Serializable]
    public sealed class SeasonCatalogDto
    {
        public List<SeasonConfigDto> seasons = new List<SeasonConfigDto>();
    }

    [Serializable]
    public sealed class InventoryItemDto
    {
        public string itemId;
        public int quantity;
    }

    [Serializable]
    public sealed class TileSaveDto
    {
        public int x;
        public int y;
        public int soilState; // 0 = Grass, 1 = Tilled, 2 = Watered
        public string cropId;
        public int currentAgeDays;
        public bool isWateredToday;
    }

    [Serializable]
    public sealed class GameSaveDto
    {
        public int seasonIndex;
        public int day;
        public int currentTimeMinutes;
        public int weatherType; // 0 = Sunny, 1 = Rainy

        public int playerX;
        public int playerY;
        public int stamina;
        public int gold;

        public List<InventoryItemDto> inventory = new List<InventoryItemDto>();
        public List<TileSaveDto> tiles = new List<TileSaveDto>();
    }
}