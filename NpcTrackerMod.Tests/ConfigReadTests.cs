using System.Collections.Generic;
using Newtonsoft.Json;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Терпимое чтение config.json: неверные типы и null не отменяют остальные настройки.</summary>
    public class ConfigReadTests
    {
        private sealed class SampleConfig
        {
            public int Count { get; set; } = 7;
            public string Name { get; set; } = "default";
            public bool Flag { get; set; }
            public List<string> Items { get; set; } = new List<string> { "keep" };
            public Dictionary<string, int> Minutes { get; set; } = new Dictionary<string, int>();
            public int OnlyGetter => 5;
        }

        [Fact]
        public void TryDeserialize_WrongType_KeepsDefaultAndAppliesOtherFields()
        {
            const string json = "{ \"Count\": \"many\", \"Name\": \"hi\", \"Flag\": true }";

            // Прежний путь мода (JsonConvert/ReadConfig) на этом файле падал и мод не загружался.
            Assert.ThrowsAny<JsonException>(() =>
                JsonConvert.DeserializeObject<SampleConfig>(json));

            Assert.True(ConfigRead.TryDeserialize(json, out SampleConfig config, out int skipped));
            Assert.Equal(7, config.Count);
            Assert.Equal("hi", config.Name);
            Assert.True(config.Flag);
            Assert.Equal(1, skipped);
        }

        [Fact]
        public void TryDeserialize_MissingAndNullFields_KeepDefaults()
        {
            const string json = "{ \"Name\": null, \"Items\": null, \"Minutes\": null }";

            Assert.True(ConfigRead.TryDeserialize(json, out SampleConfig config, out int skipped));
            Assert.Equal(0, skipped);
            Assert.Equal(7, config.Count);
            Assert.Equal("default", config.Name);
            Assert.Equal(new List<string> { "keep" }, config.Items);
            Assert.NotNull(config.Minutes);
        }

        [Fact]
        public void TryDeserialize_UnknownFields_AreIgnored()
        {
            Assert.True(ConfigRead.TryDeserialize("{ \"Nope\": 1, \"Name\": \"ok\" }",
                out SampleConfig config, out int skipped));

            Assert.Equal(0, skipped);
            Assert.Equal("ok", config.Name);
            Assert.Equal(7, config.Count);
        }

        [Fact]
        public void TryDeserialize_OutOfRangeNumber_IsSkipped()
        {
            Assert.True(ConfigRead.TryDeserialize("{ \"Count\": 99999999999999999999 }",
                out SampleConfig config, out int skipped));

            Assert.Equal(7, config.Count);
            Assert.Equal(1, skipped);
        }

        [Fact]
        public void TryDeserialize_BomIsStripped_AndNamesAreCaseInsensitive()
        {
            Assert.True(ConfigRead.TryDeserialize("\uFEFF{ \"name\": \"bom\" }",
                out SampleConfig config, out int skipped));

            Assert.Equal("bom", config.Name);
            Assert.Equal(0, skipped);
        }

        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("null")]
        [InlineData("[]")]
        [InlineData("{ broken")]
        public void TryDeserialize_NotAnObject_ReturnsFalse(string json)
        {
            Assert.False(ConfigRead.TryDeserialize(json, out SampleConfig config, out _));
            Assert.Null(config);
        }

        [Fact]
        public void TryDeserialize_EmptyObject_GivesPureDefaults()
        {
            Assert.True(ConfigRead.TryDeserialize("{}", out SampleConfig config, out int skipped));

            Assert.Equal(0, skipped);
            Assert.Equal(7, config.Count);
            Assert.Equal("default", config.Name);
            Assert.False(config.Flag);
        }
    }
}
