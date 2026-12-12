using System.Collections.Generic;
using NpcTrackerMod.Core;
using Newtonsoft.Json;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>
    /// Обратные преобразования List → HashSet используются при приёме снимка
    /// от хоста: ошибка здесь тихо ломает маршруты у фарм-хэнда.
    /// </summary>
    public class RouteSnapshotSerializationTests
    {
        [Fact]
        public void ToSetMap_CollapsesDuplicateTiles()
        {
            var src = new Dictionary<string, List<TilePoint>>
            {
                ["Town"] = new List<TilePoint>
                {
                    new TilePoint(1, 1),
                    new TilePoint(1, 1),
                    new TilePoint(2, 2)
                }
            };

            var result = RouteSnapshot.ToSetMap(src);

            Assert.Equal(2, result["Town"].Count);
        }

        [Fact]
        public void ToSetMap_NullTileList_ProducesEmptySet()
        {
            var src = new Dictionary<string, List<TilePoint>>
            {
                ["Town"] = null
            };

            var result = RouteSnapshot.ToSetMap(src);

            Assert.Empty(result["Town"]);
        }

        [Fact]
        public void ToListMap_NullTileList_ProducesEmptyList()
        {
            var src = new Dictionary<string, HashSet<TilePoint>>
            {
                ["Town"] = null
            };

            var result = RouteSnapshot.ToListMap(src);

            Assert.Empty(result["Town"]);
        }

        [Theory]
        [InlineData("ToSetPaths")]
        [InlineData("ToSetTimed")]
        [InlineData("ToSetTimedPaths")]
        [InlineData("ToSetVariants")]
        [InlineData("ToSetVariantPaths")]
        public void ToSetHelpers_NullInput_ReturnEmptyDictionary(string helper)
        {
            object result = helper switch
            {
                "ToSetPaths" => RouteSnapshot.ToSetPaths(null),
                "ToSetTimed" => RouteSnapshot.ToSetTimed(null),
                "ToSetTimedPaths" => RouteSnapshot.ToSetTimedPaths(null),
                "ToSetVariants" => RouteSnapshot.ToSetVariants(null),
                _ => RouteSnapshot.ToSetVariantPaths(null)
            };

            Assert.NotNull(result);
            Assert.Empty((System.Collections.ICollection)result);
        }

        [Fact]
        public void JsonRoundTrip_IntKeysAndNestedMaps_Survive()
        {
            var timed = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>
            {
                ["Abigail"] = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
                {
                    [600] = new Dictionary<string, HashSet<TilePoint>>
                    {
                        ["Town"] = new HashSet<TilePoint> { new TilePoint(10, 20) }
                    },
                    [1320] = new Dictionary<string, HashSet<TilePoint>>
                    {
                        ["Farm"] = new HashSet<TilePoint> { new TilePoint(64, 15), new TilePoint(65, 15) }
                    }
                }
            };

            var listed = RouteSnapshot.ToListTimedPaths(timed);
            string json = JsonConvert.SerializeObject(listed);

            var parsed = JsonConvert.DeserializeObject<
                Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>(json);
            var restored = RouteSnapshot.ToSetTimedPaths(parsed);

            Assert.Equal(new TilePoint(10, 20), Assert.Single(restored["Abigail"][600]["Town"]));
            Assert.Equal(2, restored["Abigail"][1320]["Farm"].Count);
            Assert.Contains(new TilePoint(64, 15), restored["Abigail"][1320]["Farm"]);
        }

        [Fact]
        public void JsonRoundTrip_VariantPaths_PreserveNesting()
        {
            var variants =
                new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>>
                {
                    ["Penny"] = new Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>
                    {
                        ["rain"] = new Dictionary<int, Dictionary<string, HashSet<TilePoint>>>
                        {
                            [900] = new Dictionary<string, HashSet<TilePoint>>
                            {
                                ["Trailer"] = new HashSet<TilePoint> { new TilePoint(2, 2) }
                            }
                        }
                    }
                };

            var listed = RouteSnapshot.ToListVariantPaths(variants);
            string json = JsonConvert.SerializeObject(listed);
            var parsed = JsonConvert.DeserializeObject<
                Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>>(json);
            var restored = RouteSnapshot.ToSetVariantPaths(parsed);

            Assert.Contains(new TilePoint(2, 2), restored["Penny"]["rain"][900]["Trailer"]);
        }

        [Fact]
        public void JsonRoundTrip_OrderedSteps_PreserveTileOrder()
        {
            var snapshot = new RouteSnapshot();
            snapshot.TimedDaySteps["Abigail"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
            {
                [900] = new Dictionary<string, List<TilePoint>>
                {
                    ["Town"] = new List<TilePoint>
                    {
                        new TilePoint(10, 20),
                        new TilePoint(11, 20),
                        new TilePoint(11, 21)
                    }
                }
            };
            snapshot.VariantTimedSteps["Penny"] =
                new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>
                {
                    ["rain"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
                    {
                        [900] = new Dictionary<string, List<TilePoint>>
                        {
                            ["Trailer"] = new List<TilePoint>
                            {
                                new TilePoint(2, 2),
                                new TilePoint(3, 2)
                            }
                        }
                    }
                };

            string json = JsonConvert.SerializeObject(snapshot);
            var restored = JsonConvert.DeserializeObject<RouteSnapshot>(json);

            Assert.Equal(new[] { new TilePoint(10, 20), new TilePoint(11, 20), new TilePoint(11, 21) },
                restored.TimedDaySteps["Abigail"][900]["Town"]);
            Assert.Equal(new[] { new TilePoint(2, 2), new TilePoint(3, 2) },
                restored.VariantTimedSteps["Penny"]["rain"][900]["Trailer"]);
        }

        [Fact]
        public void CopyVariantStepPaths_PreservesNestedVariantOrder()
        {
            var src = new Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>>
            {
                ["Abigail"] = new Dictionary<string, Dictionary<int, Dictionary<string, List<TilePoint>>>>
                {
                    ["rain"] = new Dictionary<int, Dictionary<string, List<TilePoint>>>
                    {
                        [900] = new Dictionary<string, List<TilePoint>>
                        {
                            ["Town"] = new List<TilePoint>
                            {
                                new TilePoint(1, 1),
                                new TilePoint(2, 1)
                            }
                        }
                    }
                }
            };

            var copy = RouteSnapshot.CopyVariantStepPaths(src);

            Assert.NotSame(src["Abigail"]["rain"], copy["Abigail"]["rain"]);
            Assert.Equal(new[] { new TilePoint(1, 1), new TilePoint(2, 1) },
                copy["Abigail"]["rain"][900]["Town"]);
        }

        [Fact]
        public void JsonRoundTrip_PreservesGlobalPathReplacementFlagAndApproximatePaths()
        {
            var snapshot = new RouteSnapshot
            {
                IncludeGlobalPaths = true,
                ApproximatePaths = new List<string> { "Abigail", "Penny" }
            };

            string json = JsonConvert.SerializeObject(snapshot);
            var restored = JsonConvert.DeserializeObject<RouteSnapshot>(json);

            Assert.True(restored.IncludeGlobalPaths);
            Assert.Equal(new[] { "Abigail", "Penny" }, restored.ApproximatePaths);
        }

        [Fact]
        public void JsonRoundTrip_KeepsDayDestinations()
        {
            var snapshot = new RouteSnapshot();
            snapshot.TimedDayDestinations["Abigail"] = new Dictionary<int, string> { [900] = "Town" };

            string json = JsonConvert.SerializeObject(snapshot);
            var restored = JsonConvert.DeserializeObject<RouteSnapshot>(json);

            Assert.Equal("Town", restored.TimedDayDestinations["Abigail"][900]);
        }

        // Снимок старого формата (v5 без поля) читается и даёт пустую карту: работает запасной путь.
        [Fact]
        public void JsonWithoutDayDestinations_LeavesEmptyMap()
        {
            var restored = JsonConvert.DeserializeObject<RouteSnapshot>(
                "{\"Version\":5,\"TimedDayPaths\":{}}");

            Assert.NotNull(restored.TimedDayDestinations);
            Assert.Empty(restored.TimedDayDestinations);
        }

        [Fact]
        public void Version_DefaultsToCurrentFormat()
        {
            Assert.Equal(RouteSnapshot.CurrentVersion, new RouteSnapshot().Version);
        }

        [Fact]
        public void JsonRoundTrip_KeepsEmptyCollectionsInsteadOfNull()
        {
            string json = JsonConvert.SerializeObject(new RouteSnapshot());
            var restored = JsonConvert.DeserializeObject<RouteSnapshot>(json);

            Assert.NotNull(restored.DayPaths);
            Assert.NotNull(restored.GlobalPaths);
            Assert.NotNull(restored.TimedDayPaths);
            Assert.NotNull(restored.TimedDaySteps);
            Assert.NotNull(restored.TimedDayDestinations);
            Assert.NotNull(restored.VariantTimedPaths);
            Assert.NotNull(restored.VariantTimedSteps);
            Assert.NotNull(restored.VariantRawSchedules);
            Assert.NotNull(restored.ActiveScheduleKeys);
            Assert.NotNull(restored.NpcVariantKeys);
            Assert.NotNull(restored.TotalNpcList);
        }
    }
}
