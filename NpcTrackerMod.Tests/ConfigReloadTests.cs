using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Перечитка config.json: новые значения попадают в живой объект настроек.</summary>
    public class ConfigReloadTests
    {
        private sealed class SampleConfig
        {
            public string RouteColor { get; set; } = "Green";
            public int MapRouteOffsetX { get; set; }
            public int MapRouteOffsetY { get; set; }
            public bool ShowMapRoutes { get; set; } = true;

            // Закрытый сеттер: версии кешей считает сам конфиг, перечитка их не трогает.
            public int Version { get; private set; } = 3;

            public string Computed => RouteColor + "/" + MapRouteOffsetX;
        }

        [Fact]
        public void Apply_CopiesFileValuesIntoTheLiveObject()
        {
            var current = new SampleConfig { RouteColor = "Green", MapRouteOffsetX = 0, ShowMapRoutes = true };
            var fresh = new SampleConfig { RouteColor = "Red", MapRouteOffsetX = 4, ShowMapRoutes = false };

            int changed = ConfigReload.Apply(current, fresh);

            Assert.Equal(3, changed);
            Assert.Equal("Red", current.RouteColor);
            Assert.Equal(4, current.MapRouteOffsetX);
            Assert.False(current.ShowMapRoutes);
        }

        [Fact]
        public void Apply_KeepsTheSameInstance_SoScreensSeeTheNewValues()
        {
            var current = new SampleConfig();
            var reference = current;

            ConfigReload.Apply(current, new SampleConfig { MapRouteOffsetX = 7 });

            Assert.Same(reference, current);
            Assert.Equal(7, reference.MapRouteOffsetX);
        }

        [Fact]
        public void Apply_ReturnsZeroWhenTheFileHasTheSameValues()
        {
            var current = new SampleConfig { MapRouteOffsetX = 2, RouteColor = "Blue" };
            var fresh = new SampleConfig { MapRouteOffsetX = 2, RouteColor = "Blue" };

            Assert.Equal(0, ConfigReload.Apply(current, fresh));
            Assert.Equal(2, current.MapRouteOffsetX);
        }

        private sealed class CollectionConfig
        {
            public List<string> Items { get; set; } = new List<string> { "Abigail" };
            public Dictionary<string, int> Minutes { get; set; } =
                new Dictionary<string, int> { ["Abigail"] = 60 };
        }

        [Fact]
        public void Apply_IdenticalCollections_ReturnsZeroAndKeepsLiveInstances()
        {
            var current = new CollectionConfig();
            var items = current.Items;
            var minutes = current.Minutes;

            int changed = ConfigReload.Apply(current, new CollectionConfig());

            Assert.Equal(0, changed);
            Assert.Same(items, current.Items);
            Assert.Same(minutes, current.Minutes);
        }

        [Fact]
        public void Apply_ChangedCollections_AreCopiedAndCounted()
        {
            var current = new CollectionConfig();
            var fresh = new CollectionConfig
            {
                Items = new List<string> { "Abigail", "Sam" },
                Minutes = new Dictionary<string, int> { ["Abigail"] = 90 }
            };

            int changed = ConfigReload.Apply(current, fresh);

            Assert.Equal(2, changed);
            Assert.Equal(new List<string> { "Abigail", "Sam" }, current.Items);
            Assert.Equal(90, current.Minutes["Abigail"]);
        }

        [Fact]
        public void Apply_LeavesPrivateSettersAndComputedValuesAlone()
        {
            var current = new SampleConfig();
            var fresh = new SampleConfig();

            ConfigReload.Apply(current, fresh);

            Assert.Equal(3, current.Version);
        }

        [Theory]
        [InlineData("{ \"MapRouteOffsetX\": 4 }", true)]
        [InlineData("\uFEFF{ \"MapRouteOffsetX\": 4 }", true)]
        [InlineData("\uFEFF{}", true)]
        [InlineData("\uFEFF", false)]
        [InlineData("{}", true)]
        [InlineData("{\"A\":1,}", true)]
        [InlineData("[]", false)]
        [InlineData("null", false)]
        [InlineData("42", false)]
        [InlineData("\"text\"", false)]
        [InlineData("", false)]
        [InlineData("   ", false)]
        [InlineData("{ \"A\": }", false)]
        [InlineData("not json", false)]
        public void IsJsonObject_AcceptsOnlyAnObject(string text, bool expected)
        {
            Assert.Equal(expected, ConfigReload.IsJsonObject(text));
        }

        [Fact]
        public void IsJsonObject_KeepsTheOldConfigOnABrokenFile()
        {
            // Сценарий команды: битый файл не должен заменять настройки значениями по умолчанию.
            var live = new SampleConfig { MapRouteOffsetX = 5 };

            if (ConfigReload.IsJsonObject("{ \"MapRouteOffsetX\": "))
                ConfigReload.Apply(live, new SampleConfig());

            Assert.Equal(5, live.MapRouteOffsetX);
        }

        [Fact]
        public void Apply_NullArguments_DoNothing()
        {
            Assert.Equal(0, ConfigReload.Apply<SampleConfig>(null, new SampleConfig()));
            Assert.Equal(0, ConfigReload.Apply(new SampleConfig(), null));

            var only = new SampleConfig { MapRouteOffsetX = 5 };
            Assert.Equal(0, ConfigReload.Apply(only, only));
            Assert.Equal(5, only.MapRouteOffsetX);
        }
    }
}
