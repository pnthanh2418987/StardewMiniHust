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
    }

    public sealed class ShopSystem
    {
    }

    public sealed class RuleEngine
    {
    }

    public sealed class GameSession
    {
    }
}