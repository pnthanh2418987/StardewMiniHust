using System;

namespace StardewMini.Core.Domain
{
    public enum SoilState
    {
        Grass = 0,
        Tilled = 1,
        Watered = 2
    }

    public enum GameState
    {
        Playing = 0,
        Paused = 1,
        Victory = 2,
        GameOver = 3
    }

    public enum WeatherType
    {
        Sunny = 0,
        Rainy = 1
    }

    public readonly struct GridCoord : IEquatable<GridCoord>
    {
        public int X { get; }
        public int Y { get; }

        public GridCoord(int x, int y)
        {
            X = x;
            Y = y;
        }

        public bool Equals(GridCoord other) => X == other.X && Y == other.Y;
        public override bool Equals(object obj) => obj is GridCoord other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(X, Y);
        public override string ToString() => $"({X}, {Y})";
    }

    public sealed class CropSpec
    {
        public string CropId { get; }
        public string Name { get; }
        public int SeedCost { get; }
        public int SellPrice { get; }
        public int DaysToGrow { get; }
        public int RegrowDays { get; }
        public bool IsRegrowable { get; }

        public CropSpec(
            string cropId,
            string name,
            int seedCost,
            int sellPrice,
            int daysToGrow,
            int regrowDays,
            bool isRegrowable)
        {
            CropId = cropId ?? throw new ArgumentNullException(nameof(cropId));
            Name = name ?? throw new ArgumentNullException(nameof(name));
            SeedCost = Math.Max(0, seedCost);
            SellPrice = Math.Max(0, sellPrice);
            DaysToGrow = Math.Max(1, daysToGrow);
            RegrowDays = Math.Max(0, regrowDays);
            IsRegrowable = isRegrowable;
        }
    }

    public class StardewDomainException : Exception
    {
        public StardewDomainException(string message) : base(message) { }
        public StardewDomainException(string message, Exception innerException) : base(message, innerException) { }
    }

    public sealed class OutOfStaminaException : StardewDomainException
    {
        public OutOfStaminaException(string message) : base(message) { }
    }

    public sealed class InvalidCropDataException : StardewDomainException
    {
        public InvalidCropDataException(string message) : base(message) { }
    }

    public sealed class SaveCorruptedException : StardewDomainException
    {
        public SaveCorruptedException(string message) : base(message) { }
        public SaveCorruptedException(string message, Exception innerException) : base(message, innerException) { }
    }
}