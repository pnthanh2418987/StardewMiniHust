namespace StardewMini.Core.Domain
{
    public enum SoilState
    {
    }

    public enum GameState
    {
    }

    public enum WeatherType
    {
    }

    public sealed record GridCoord(int X, int Y);

    public sealed record CropSpec(
        string CropId,
        string Name,
        int SeedCost,
        int SellPrice,
        int DaysToGrow,
        int RegrowDays,
        bool IsRegrowable
    );

    public class StardewDomainException : System.Exception
    {
        public StardewDomainException(string message) : base(message) { }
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
    }
}