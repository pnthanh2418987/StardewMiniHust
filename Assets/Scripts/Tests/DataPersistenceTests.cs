using System.IO;
using NUnit.Framework;
using StardewMini.Core.Domain;
using StardewMini.Data;

namespace StardewMini.Tests.EditMode
{
    public sealed class DataPersistenceTests
    {
        private string _tempDir;

        [SetUp]
        public void SetUp()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "StardewMini_Tests_" + Path.GetRandomFileName());
            Directory.CreateDirectory(_tempDir);
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_tempDir))
            {
                Directory.Delete(_tempDir, recursive: true);
            }
        }

        [Test]
        public void JsonSaveStorage_SaveAndLoad_RoundTripPreservesData()
        {
            var storage = new JsonSaveStorage(_tempDir);
            var save = new GameSaveDto
            {
                seasonIndex = 1,
                day = 3,
                currentTimeMinutes = 540,
                weatherType = 0,
                playerX = 2,
                playerY = 1,
                stamina = 80,
                gold = 450
            };
            save.inventory.Add(new InventoryItemDto { itemId = "turnip", quantity = 4 });

            storage.Save(1, save);
            GameSaveDto loaded = storage.Load(1);

            Assert.AreEqual(1, loaded.seasonIndex);
            Assert.AreEqual(3, loaded.day);
            Assert.AreEqual(450, loaded.gold);
            Assert.AreEqual(4, loaded.inventory[0].quantity);
        }

        [Test]
        public void JsonSaveStorage_Deserialize_ThrowsSaveCorruptedException_OnInvalidJson()
        {
            Assert.Throws<SaveCorruptedException>(() => JsonSaveStorage.Deserialize("{ invalid json !!!"));
        }
    }
}