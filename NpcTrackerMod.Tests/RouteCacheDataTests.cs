using System.Collections.Generic;
using Newtonsoft.Json;
using NpcTrackerMod.Core;
using NpcTrackerMod.Scheduling;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Файл кэша маршрутов: старый формат, null, неизвестный NPC и запредельные значения.</summary>
    public class RouteCacheDataTests
    {
        private static readonly HashSet<string> Known =
            new HashSet<string>(new[] { "Abigail" }, System.StringComparer.OrdinalIgnoreCase);

        [Fact]
        public void Deserialize_OldFileWithoutOptionalKeys_UsesDefaults()
        {
            var cache = JsonConvert.DeserializeObject<RouteCacheFile>("{ \"Version\": 1 }");

            Assert.NotNull(cache);
            Assert.Equal(1, cache.Version);
            Assert.Null(cache.Snapshot);
            Assert.Null(cache.SaveId);
            Assert.Equal(0, cache.Date);
            Assert.NotNull(cache.ActiveConditions);
            Assert.Empty(cache.ActiveConditions);
        }

        // Битый файл: исключение при чтении, и TryLoad его ловит — кэш просто не применяется.
        [Theory]
        [InlineData("{ }")]                            // нет обязательного Version
        [InlineData("{ \"Version\": 1, \"Date\": 99999999999999999999 }")]
        [InlineData("{ broken")]
        public void Deserialize_BrokenFile_Throws(string json)
        {
            Assert.ThrowsAny<JsonException>(() =>
                JsonConvert.DeserializeObject<RouteCacheFile>(json));
        }

        [Fact]
        public void Deserialize_TimeKeyBeyondInt_ThrowsAndCacheIsSkipped()
        {
            const string json = "{ \"Version\": 1, \"Snapshot\": { \"Version\": 6, " +
                "\"TimedDayPaths\": { \"Abigail\": { \"99999999999999999999\": {} } } } }";

            Assert.ThrowsAny<JsonException>(() =>
                JsonConvert.DeserializeObject<RouteCacheFile>(json));
        }

        [Fact]
        public void Snapshot_NullCollections_RestoreAsEmpty()
        {
            const string json = "{ \"Version\": 6, \"DayPaths\": null, \"GlobalPaths\": null, " +
                "\"TimedDayPaths\": null, \"VariantTimedPaths\": null, \"TimedDaySteps\": null, " +
                "\"VariantTimedSteps\": null, \"TimedDayDestinations\": null, " +
                "\"VariantRawSchedules\": null, \"Breaks\": null, \"ActiveScheduleKeys\": null, " +
                "\"NpcVariantKeys\": null, \"TotalNpcList\": null, \"ApproximatePaths\": null }";

            var snapshot = JsonConvert.DeserializeObject<RouteSnapshot>(json);

            Assert.NotNull(snapshot);
            Assert.Empty(RouteSnapshot.ToSetPaths(snapshot.DayPaths));
            Assert.Empty(RouteSnapshot.ToSetPaths(snapshot.GlobalPaths));
            Assert.Empty(RouteSnapshot.ToSetTimedPaths(snapshot.TimedDayPaths));
            Assert.Empty(RouteSnapshot.ToSetVariantPaths(snapshot.VariantTimedPaths));
            // Списки имён остаются null: это и есть состояние «коллекции нет в файле».
            Assert.Null(snapshot.TotalNpcList);
            Assert.Null(snapshot.ApproximatePaths);
            Assert.Null(snapshot.Breaks);

            // Sanitize превращает null-коллекции в пустые и не бросает.
            snapshot.Sanitize(Known);
            Assert.Empty(snapshot.TotalNpcList);
            Assert.Empty(snapshot.ApproximatePaths);
            Assert.Empty(snapshot.Breaks);
        }

        [Fact]
        public void Sanitize_NullCollectionAndNullElement_DoNotThrow()
        {
            var snapshot = new RouteSnapshot
            {
                TotalNpcList = new List<string> { null, "", "  ", "Abigail", "Removed" },
                ApproximatePaths = null,
                DayPaths = null,
                TimedDayPaths = null,
            };

            snapshot.Sanitize(Known);

            Assert.Single(snapshot.TotalNpcList);
            Assert.Equal("Abigail", snapshot.TotalNpcList[0]);
            Assert.Empty(snapshot.ApproximatePaths);
            Assert.Empty(snapshot.DayPaths);
            Assert.Empty(snapshot.TimedDayPaths);
        }

        // NPC удалён другим модом или старой версией игры: его маршрут из кэша не должен тянуться.
        [Fact]
        public void Sanitize_RemovedNpc_IsDropped()
        {
            var snapshot = new RouteSnapshot();
            snapshot.TotalNpcList.AddRange(new[] { "Abigail", "Removed" });
            snapshot.DayPaths["Removed"] = new Dictionary<string, List<TilePoint>>
            {
                ["Town"] = new List<TilePoint> { new TilePoint(1, 1) },
            };
            snapshot.DayPaths["Abigail"] = new Dictionary<string, List<TilePoint>>();
            snapshot.TimedDayPaths["Removed"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>();
            snapshot.NpcVariantKeys["Removed"] = new List<string> { "spring_Mon" };

            snapshot.Sanitize(Known);

            Assert.Equal(new[] { "Abigail" }, snapshot.TotalNpcList);
            Assert.True(snapshot.DayPaths.ContainsKey("Abigail"));
            Assert.False(snapshot.DayPaths.ContainsKey("Removed"));
            Assert.False(snapshot.TimedDayPaths.ContainsKey("Removed"));
            Assert.False(snapshot.NpcVariantKeys.ContainsKey("Removed"));
        }

        // Локация удалена другим модом или версией игры: шаг и переход в неё не применяются.
        [Fact]
        public void Sanitize_RemovedLocation_IsDropped()
        {
            var locations = new HashSet<string>(new[] { "Town", "SeedShop" },
                System.StringComparer.OrdinalIgnoreCase);
            var tiles = new List<TilePoint> { new TilePoint(1, 1) };

            var snapshot = new RouteSnapshot();
            snapshot.TotalNpcList.Add("Abigail");
            snapshot.DayPaths["Abigail"] = new Dictionary<string, List<TilePoint>>
            {
                ["Town"] = tiles,
                ["RemovedMap"] = tiles,
            };
            snapshot.TimedDayPaths["Abigail"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
            {
                [900] = new Dictionary<string, List<TilePoint>>
                {
                    ["RemovedMap"] = tiles,
                    ["SeedShop"] = tiles,
                },
            };
            snapshot.TimedDaySteps["Abigail"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
            {
                [900] = new Dictionary<string, List<TilePoint>> { ["RemovedMap"] = tiles },
            };
            snapshot.VariantTimedPaths["Abigail"] = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>
            {
                ["spring_Mon"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
                {
                    [900] = new Dictionary<string, List<TilePoint>> { ["RemovedMap"] = tiles },
                },
            };
            snapshot.TimedDayDestinations["Abigail"] = new Dictionary<int, string>
            {
                [900] = "RemovedMap",
                [1000] = "Town",
            };
            snapshot.Breaks["Abigail"] = new List<RouteBreak>
            {
                new RouteBreak { Location = "Town", Destination = "RemovedMap" },
                new RouteBreak { Location = "Town", Destination = "SeedShop" },
            };

            snapshot.Sanitize(Known, locations);

            Assert.False(snapshot.DayPaths["Abigail"].ContainsKey("RemovedMap"));
            Assert.True(snapshot.DayPaths["Abigail"].ContainsKey("Town"));
            Assert.False(snapshot.TimedDayPaths["Abigail"][900].ContainsKey("RemovedMap"));
            Assert.True(snapshot.TimedDayPaths["Abigail"][900].ContainsKey("SeedShop"));
            Assert.Empty(snapshot.TimedDaySteps["Abigail"][900]);
            Assert.Empty(snapshot.VariantTimedPaths["Abigail"]["spring_Mon"][900]);
            Assert.False(snapshot.TimedDayDestinations["Abigail"].ContainsKey(900));
            Assert.Equal("Town", snapshot.TimedDayDestinations["Abigail"][1000]);
            Assert.Single(snapshot.Breaks["Abigail"]);
            Assert.Equal("SeedShop", snapshot.Breaks["Abigail"][0].Destination);

            // Применение к хранилищу: шаг в снятую карту не попадает, тик и выбор шага идут без исключения.
            var store = new NpcPathStore();
            store.DayPaths["Abigail"] = RouteSnapshot.ToSetMap(snapshot.DayPaths["Abigail"]);
            store.TimedDayPaths["Abigail"] = RouteSnapshot.ToSetTimed(snapshot.TimedDayPaths["Abigail"]);
            Assert.False(store.DayPaths["Abigail"].ContainsKey("RemovedMap"));
            Assert.True(store.HasDayRoute("Abigail"));
            Assert.Equal(new[] { 900 }, store.GetStepKeys("Abigail"));
            Assert.True(store.TimedDayPaths["Abigail"][900].ContainsKey("SeedShop"));
        }

        // Без списка локаций чистка работает по-старому: старый файл читается как раньше.
        [Fact]
        public void Sanitize_WithoutLocationSet_KeepsEveryLocation()
        {
            var snapshot = new RouteSnapshot();
            snapshot.TotalNpcList.Add("Abigail");
            snapshot.DayPaths["Abigail"] = new Dictionary<string, List<TilePoint>>
            {
                ["RemovedMap"] = new List<TilePoint> { new TilePoint(3, 4) },
            };

            snapshot.Sanitize(Known);

            Assert.True(snapshot.DayPaths["Abigail"].ContainsKey("RemovedMap"));
        }

        [Fact]
        public void Sanitize_DuplicateAndCaseVariantNames_Collapse()
        {
            var snapshot = new RouteSnapshot
            {
                TotalNpcList = new List<string> { "Abigail", "abigail", "Abigail" },
            };

            snapshot.Sanitize(Known);

            Assert.Single(snapshot.TotalNpcList);
        }

        [Fact]
        public void Sanitize_NullKnownSet_OnlyDropsEmptyNames()
        {
            var snapshot = new RouteSnapshot
            {
                TotalNpcList = new List<string> { null, "", "Abigail", "Removed" },
            };

            snapshot.Sanitize(null);

            Assert.Equal(new[] { "Abigail", "Removed" }, snapshot.TotalNpcList);
        }

        [Fact]
        public void Sanitize_ExtremeTimeKey_IsKept()
        {
            var snapshot = new RouteSnapshot();
            snapshot.TotalNpcList.Add("Abigail");
            snapshot.TimedDayPaths["Abigail"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
            {
                [int.MaxValue] = new Dictionary<string, List<TilePoint>>(),
                [int.MinValue] = new Dictionary<string, List<TilePoint>>(),
            };

            snapshot.Sanitize(Known);

            Assert.Equal(2, snapshot.TimedDayPaths["Abigail"].Count);

            // Ключи времени сортируются без исключения, даже у граничных значений.
            var store = new NpcPathStore();
            store.TimedDayPaths["Abigail"] = RouteSnapshot.ToSetTimed(snapshot.TimedDayPaths["Abigail"]);
            Assert.Equal(2, store.GetStepKeys("Abigail").Count);
        }

        // Формат сохранений не меняется: те же имена полей файла.
        [Fact]
        public void Serialize_KeepsTheSavedFormat()
        {
            var cache = new RouteCacheFile
            {
                SaveId = "42",
                Date = 7,
                WhenSignature = "when",
                ModSignature = "mods",
                ActiveConditions = new List<string> { "spring_Mon=x" },
                Snapshot = new RouteSnapshot(),
            };

            string json = JsonConvert.SerializeObject(cache);

            Assert.Contains("\"Version\"", json);
            Assert.Contains("\"SaveId\"", json);
            Assert.Contains("\"Date\"", json);
            Assert.Contains("\"WhenSignature\"", json);
            Assert.Contains("\"ModSignature\"", json);
            Assert.Contains("\"ActiveConditions\"", json);
            Assert.Contains("\"Snapshot\"", json);
        }
    }
}
