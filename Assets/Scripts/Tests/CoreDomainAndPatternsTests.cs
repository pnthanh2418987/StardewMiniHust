using NUnit.Framework;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;

namespace StardewMini.Tests.EditMode
{
    public sealed class CoreDomainAndPatternsTests
    {
        private CropSpec _singleSpec;
        private CropSpec _regrowSpec;
        private ICropFactory _factory;

        [SetUp]
        public void SetUp()
        {
            _singleSpec = new CropSpec("turnip", "Củ cải trắng", 20, 45, 3, 0, false);
            _regrowSpec = new CropSpec("strawberry", "Dâu tây", 100, 120, 8, 4, true);
            _factory = new JsonCropFactory(new[] { _singleSpec, _regrowSpec });
        }

        [Test]
        public void Till_Water_Plant_AdvanceDays_And_Harvest_SingleCrop_Works()
        {
            var grid = new FarmGrid(5, 5);
            var farmer = new Farmer("Tester", 100, 200, new GridCoord(0, 0));
            var coord = new GridCoord(1, 1);

            farmer.EquippedTool = new HoeToolStrategy(2);
            Assert.IsTrue(farmer.UseEquippedTool(grid, coord, null, _factory));
            Assert.AreEqual(SoilState.Tilled, grid.GetTile(1, 1).SoilState);
            Assert.AreEqual(98, farmer.Stamina);

            farmer.EquippedTool = new WateringCanStrategy(1);
            Assert.IsTrue(farmer.UseEquippedTool(grid, coord, null, _factory));
            Assert.AreEqual(SoilState.Watered, grid.GetTile(1, 1).SoilState);

            farmer.Inventory.AddItem("turnip", 1);
            farmer.EquippedTool = new SeedPlanterStrategy(_factory);
            Assert.IsTrue(farmer.UseEquippedTool(grid, coord, "turnip", _factory));
            Assert.IsTrue(grid.GetTile(1, 1).HasCrop);
            Assert.AreEqual(0, farmer.Inventory.GetCount("turnip"));

            for (int day = 0; day < 3; day++)
            {
                grid.GetTile(1, 1).Water();
                grid.GetTile(1, 1).AdvanceDay(isRainy: false);
            }

            Assert.IsTrue(grid.GetTile(1, 1).Crop.IsMature);

            farmer.EquippedTool = new ScytheHarvestStrategy(1);
            Assert.IsTrue(farmer.UseEquippedTool(grid, coord, null, _factory));
            // Đã sửa: bản Final Build không cộng vàng trực tiếp khi thu hoạch
            Assert.AreEqual(200, farmer.Gold);
            Assert.IsFalse(grid.GetTile(1, 1).HasCrop);
            Assert.AreEqual(SoilState.Tilled, grid.GetTile(1, 1).SoilState);
        }

        [Test]
        public void RegrowableCrop_ResetsAgeToRegrowWindow_AfterHarvest()
        {
            var tile = new FarmTile(new GridCoord(2, 2), SoilState.Tilled);
            CropBase crop = _factory.CreateCrop("strawberry");
            for (int day = 0; day < _regrowSpec.DaysToGrow; day++)
            {
                crop.IsWateredToday = true;
                crop.AdvanceDay();
            }

            tile.Plant(crop);
            int gold = tile.Harvest();

            Assert.AreEqual(120, gold);
            Assert.IsTrue(tile.HasCrop);
            Assert.AreEqual(4, tile.Crop.CurrentAgeDays);
            Assert.IsFalse(tile.Crop.IsMature);
        }

        [Test]
        public void ConsumeStamina_ThrowsOutOfStaminaException_WhenInsufficient()
        {
            var farmer = new Farmer("Tester", 5, 100, new GridCoord(0, 0));
            Assert.Throws<OutOfStaminaException>(() => farmer.ConsumeStamina(6));
        }

        [Test]
        public void Factory_ThrowsInvalidCropDataException_ForUnknownCropId()
        {
            Assert.Throws<InvalidCropDataException>(() => _factory.CreateCrop("unknown_seed"));
        }
    }
}