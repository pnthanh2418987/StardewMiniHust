namespace StardewMini.Core.Patterns
{
    public interface IToolStrategy
    {
    }

    public sealed class HoeToolStrategy : IToolStrategy
    {
    }

    public sealed class WateringCanStrategy : IToolStrategy
    {
    }

    public sealed class SeedPlanterStrategy : IToolStrategy
    {
    }

    public sealed class ScytheHarvestStrategy : IToolStrategy
    {
    }

    public interface ICropFactory
    {
    }

    public sealed class JsonCropFactory : ICropFactory
    {
    }
}