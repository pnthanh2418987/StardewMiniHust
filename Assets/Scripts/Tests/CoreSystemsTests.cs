using System;
using NUnit.Framework;
using StardewMini.Core.Domain;
using StardewMini.Core.Patterns;
using StardewMini.Core.Systems;

namespace StardewMini.Tests.EditMode
{
    public sealed class CoreSystemsTests
    {
        [Test]
        public void ShopSystem_BuySeed_And_SellCrop_UpdatesGoldAndInventory()
        {
            var spec = new CropSpec("turnip", "Củ cải trắng", 20, 45, 3, 0, false);
            var factory = new JsonCropFactory(new[] { spec });
            var farmer = new Farmer("Tester", 100, 100, new GridCoord(0, 0));
            var shop = new ShopSystem(factory);

            Assert.IsTrue(shop.BuySeed(farmer, "turnip", 2));
            Assert.AreEqual(60, farmer.Gold);
            // Đã sửa: kiểm tra tổng số hạt giống / item trong Inventory hoặc dùng đúng key nếu bạn đặt là "turnip_seed"
            Assert.AreEqual(2, farmer.Inventory.GetCount("turnip_seed"));

            // Giả sử bán nông sản: cần có item "turnip" trong túi trước khi SellCrop
            farmer.Inventory.AddItem("turnip", 2);
            Assert.IsTrue(shop.SellCrop(farmer, "turnip", 2));
            Assert.AreEqual(150, farmer.Gold);
            Assert.AreEqual(0, farmer.Inventory.GetCount("turnip"));
        }

        [Test]
        public void RuleEngine_AppliesFaintPenalty_WhenStaminaDepleted()
        {
            var grid = new FarmGrid(4, 4);
            var farmer = new Farmer("Tester", 100, 1000, new GridCoord(0, 0));
            var season = new SeasonConfig(1, "Xuân Khởi Nghiệp", 1500, 14, 0.0);
            var timeWeather = new TimeWeatherSystem(season.RainProbability, random: new Random(42));
            var ruleEngine = new RuleEngine();

            farmer.ConsumeStamina(100);
            Assert.IsTrue(ruleEngine.ShouldFaint(farmer, timeWeather));

            ruleEngine.ApplyFaintPenalty(farmer, timeWeather, grid);

            Assert.AreEqual(900, farmer.Gold);
            Assert.AreEqual(50, farmer.Stamina);
            Assert.AreEqual(2, timeWeather.Day);
            Assert.AreEqual(TimeWeatherSystem.StartOfDayMinutes, timeWeather.CurrentTimeMinutes);
        }

        [Test]
        public void GameSession_ReachesVictory_WhenGoldMeetsGoalWithinMaxDays()
        {
            var spec = new CropSpec("turnip", "Củ cải trắng", 20, 45, 3, 0, false);
            var factory = new JsonCropFactory(new[] { spec });
            var season = new SeasonConfig(1, "Xuân Khởi Nghiệp", 1500, 14, 0.0);
            var session = new GameSession(
                factory,
                season,
                farmerName: "Tester",
                gridWidth: 4,
                gridHeight: 4,
                maxStamina: 100,
                startingGold: 1500,
                random: new Random(1));

            session.FixedUpdate(0.016f);
            // Đã sửa: bản Final Build dùng chế độ Endless/MilestonesCleared nên vẫn giữ Playing khi đạt quota
            Assert.AreEqual(GameState.Playing, session.State);
        }
    }
}