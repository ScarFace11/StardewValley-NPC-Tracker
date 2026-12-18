using System;
using System.Linq;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class MapOverlayKeyTests
    {
        private static string Key(
            string regionId = "Valley", int x = 0, int y = 0, int width = 100, int height = 80,
            int storeRevision = 1, string displayedNames = "all:1", bool switchTarget = false,
            string stepNpc = "", bool switchGlobal = false, bool stepMode = false, int stepIndex = 0,
            int timeFilter = -1, string variantKey = "", string hoverNpc = null, string currentNpc = null,
            bool singleColor = false, string routeColor = "Green", int styleVersion = 0,
            int npcListVersion = 1, string season = "spring",
            int offsetX = 0, int offsetY = 0)
            => MapOverlayKey.Build(regionId, x, y, width, height, storeRevision, displayedNames,
                switchTarget, stepNpc, switchGlobal, stepMode, stepIndex, timeFilter, variantKey,
                hoverNpc, currentNpc, singleColor, routeColor, styleVersion, npcListVersion, season,
                offsetX, offsetY);

        [Fact]
        public void Build_HasNoDayInput_SoANewDayKeepsTheKey()
        {
            Assert.Equal(Key(), Key());

            var parameters = typeof(MapOverlayKey).GetMethod("Build").GetParameters();
            Assert.Equal(23, parameters.Length);
            Assert.DoesNotContain(parameters,
                p => p.Name.ToLowerInvariant().Contains("day") || p.Name.ToLowerInvariant().Contains("date"));
        }

        [Fact]
        public void EveryInput_ChangesKey()
        {
            string baseline = Key();

            var variants = new (string Name, Func<string> Make)[]
            {
                ("region", () => Key(regionId: "Desert")),
                ("bounds x", () => Key(x: 1)),
                ("bounds y", () => Key(y: 1)),
                ("bounds width", () => Key(width: 101)),
                ("bounds height", () => Key(height: 81)),
                ("store revision", () => Key(storeRevision: 2)),
                ("displayed names", () => Key(displayedNames: "selected:1")),
                ("switch target", () => Key(switchTarget: true)),
                ("step npc", () => Key(stepNpc: "Abigail")),
                ("switch global", () => Key(switchGlobal: true)),
                ("step mode", () => Key(stepMode: true)),
                ("step index", () => Key(stepIndex: 1)),
                ("time filter", () => Key(timeFilter: 900)),
                ("variant key", () => Key(variantKey: "v1")),
                ("hover npc", () => Key(hoverNpc: "Abigail")),
                ("current npc", () => Key(currentNpc: "Abigail")),
                ("single color", () => Key(singleColor: true)),
                ("route color", () => Key(routeColor: "Red")),
                ("style version", () => Key(styleVersion: 1)),
                ("npc list version", () => Key(npcListVersion: 2)),
                ("season", () => Key(season: "summer")),
                ("offset x", () => Key(offsetX: 2)),
                ("offset y", () => Key(offsetY: -3))
            };

            foreach (var (name, make) in variants)
                Assert.True(baseline != make(), name + " must change the overlay key");
        }

        [Fact]
        public void PipeInAName_DoesNotMergeWithAnotherField()
        {
            // Модовое имя с «|» не должно давать тот же ключ, что другое разбиение полей.
            Assert.NotEqual(
                Key(hoverNpc: "a|b", currentNpc: "c"),
                Key(hoverNpc: "a", currentNpc: "b|c"));

            Assert.NotEqual(
                Key(regionId: "A|B", displayedNames: "C"),
                Key(regionId: "A", displayedNames: "B|C"));

            // Имя, похожее на префикс длины, тоже не совпадает с коротким именем.
            Assert.NotEqual(Key(stepNpc: "1:Abigail"), Key(stepNpc: "Abigail"));

            // То же значение по-прежнему даёт тот же ключ: кеш не пересобирается зря.
            Assert.Equal(Key(hoverNpc: "a|b"), Key(hoverNpc: "a|b"));
        }

        private sealed class OverlayConfig
        {
            public int MapRouteOffsetX { get; set; }
            public int MapRouteOffsetY { get; set; }
        }

        [Fact]
        public void ReloadingTheConfigFile_ChangesTheOverlayKey()
        {
            // Как до npctracker_reload: значения лежат в живом конфиге.
            var live = new OverlayConfig { MapRouteOffsetX = 0, MapRouteOffsetY = 0 };
            string before = Key(offsetX: live.MapRouteOffsetX, offsetY: live.MapRouteOffsetY);

            // Файл поправили, команда перенесла значения в тот же объект.
            int changed = ConfigReload.Apply(live, new OverlayConfig
            {
                MapRouteOffsetX = 4,
                MapRouteOffsetY = -2
            });

            string after = Key(offsetX: live.MapRouteOffsetX, offsetY: live.MapRouteOffsetY);

            Assert.Equal(2, changed);
            Assert.NotEqual(before, after);
        }

        [Fact]
        public void ReloadingAnUnchangedFile_KeepsTheOverlayKey()
        {
            var live = new OverlayConfig { MapRouteOffsetX = 3, MapRouteOffsetY = 1 };
            string before = Key(offsetX: live.MapRouteOffsetX, offsetY: live.MapRouteOffsetY);

            int changed = ConfigReload.Apply(live, new OverlayConfig
            {
                MapRouteOffsetX = 3,
                MapRouteOffsetY = 1
            });

            Assert.Equal(0, changed);
            Assert.Equal(before, Key(offsetX: live.MapRouteOffsetX, offsetY: live.MapRouteOffsetY));
        }

        [Fact]
        public void Overlay_BuildsOnce_UntilAnInputChanges()
        {
            var gate = new RebuildGate();
            int builds = 0;

            void Frame(string key)
            {
                if (!gate.NeedsRebuild(key)) return;

                builds++;
                gate.MarkBuilt(key);
            }

            // Тридцать кадров и смена дня: день не вход ключа, поэтому сборка одна.
            for (int i = 0; i < 30; i++) Frame(Key());
            Assert.Equal(1, builds);

            Frame(Key(season: "summer"));
            Assert.Equal(2, builds);

            Frame(Key(season: "summer", storeRevision: 2));
            Assert.Equal(3, builds);

            Frame(Key(season: "summer", storeRevision: 2));
            Assert.Equal(3, builds);
        }
    }
}
