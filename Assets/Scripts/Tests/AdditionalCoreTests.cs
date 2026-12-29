using NUnit.Framework;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;

namespace StardewMini.Tests.EditMode
{
    public sealed class AdditionalCoreTests
    {
        private CropSpec _singleSpec;
        private ICropFactory _factory;

        [SetUp]
        public void SetUp()
        {
            _singleSpec = new CropSpec("turnip", "Củ cải trắng", 20, 45, 3, 0, false);
            _factory = new JsonCropFactory(new[] { _singleSpec });
        }

        [Test]
        public void TC_Add1_PlantOnGrass_Fails_And_DoesNotConsumeSeed()
        {
            var grid = new FarmGrid(5, 5);
            var farmer = new Farmer("Tester", 100, 200, new GridCoord(0, 0));
            var coord = new GridCoord(1, 1); // Mặc định là Grass (chưa cuốc)

            farmer.Inventory.AddItem("turnip", 1);
            farmer.EquippedTool = new SeedPlanterStrategy(_factory);

            bool planted = farmer.UseEquippedTool(grid, coord, "turnip", _factory);

            Assert.IsFalse(planted);
            Assert.IsFalse(grid.GetTile(1, 1).HasCrop);
            Assert.AreEqual(1, farmer.Inventory.GetCount("turnip"));
        }

        [Test]
        public void TC_Add2_Crop_DoesNotGrow_WhenNotWatered()
        {
            var tile = new FarmTile(new GridCoord(1, 1), SoilState.Tilled);
            CropBase crop = _factory.CreateCrop("turnip");
            tile.Plant(crop);

            // Qua ngày nhưng không tưới và trời không mưa
            tile.AdvanceDay(isRainy: false);

            Assert.AreEqual(0, tile.Crop.CurrentAgeDays);
            Assert.IsFalse(tile.Crop.IsMature);
        }

        [Test]
        public void TC_Add3_RainyDay_AdvancesCropGrowth_WithoutManualWatering()
        {
            var tile = new FarmTile(new GridCoord(2, 2), SoilState.Tilled);
            CropBase crop = _factory.CreateCrop("turnip");
            tile.Plant(crop);

            // Trời mưa: cây tự được tưới và lớn lên
            tile.AdvanceDay(isRainy: true);

            Assert.AreEqual(1, tile.Crop.CurrentAgeDays);
        }

        [Test]
        public void TC_Add4_HoeStrategy_Fails_WhenTileAlreadyTilled()
        {
            var grid = new FarmGrid(5, 5);
            var farmer = new Farmer("Tester", 100, 200, new GridCoord(0, 0));
            var coord = new GridCoord(1, 1);

            farmer.EquippedTool = new HoeToolStrategy(2);
            Assert.IsTrue(farmer.UseEquippedTool(grid, coord, null, _factory));
            Assert.AreEqual(98, farmer.Stamina);

            // Cuốc lại ô đã Tilled thì không được phép
            bool secondTill = farmer.UseEquippedTool(grid, coord, null, _factory);
            Assert.IsFalse(secondTill);
            Assert.AreEqual(SoilState.Tilled, grid.GetTile(1, 1).SoilState);
        }

        [Test]
        public void TC_Add5_Inventory_AddMultipleItems_TracksExactCount()
        {
            var farmer = new Farmer("Tester", 100, 200, new GridCoord(0, 0));

            farmer.Inventory.AddItem("turnip", 3);
            farmer.Inventory.AddItem("turnip", 2);

            Assert.AreEqual(5, farmer.Inventory.GetCount("turnip"));
        }
    }
}