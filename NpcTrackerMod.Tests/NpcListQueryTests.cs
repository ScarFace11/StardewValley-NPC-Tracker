using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Tracking;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Проверяет поиск по имени, моду и локации, фильтры и режимы сортировки.</summary>
    public class NpcListQueryTests
    {
        private static NpcRow Row(
            string name,
            string mod = null,
            string raw = null,
            string display = null,
            int rank = 3,
            string sortLocation = null) =>
            new NpcRow(name, mod, raw, display, rank, sortLocation ?? display ?? "~");

        private static List<NpcRow> Sample() => new List<NpcRow>
        {
            Row("Abigail", "Жители деревни", "SeedShop", "Магазин Пьера", 0, "Магазин Пьера"),
            Row("Gunther", "SVE", "ArchaeologyHouse", "Музей", 2, "Музей"),
            Row("Marnie", "Жители деревни", "AnimalShop", "Ранчо Марни", 3, "Ранчо Марни"),
        };

        private static List<string> Names(IEnumerable<NpcRow> rows) =>
            rows.Select(r => r.Name).ToList();

        [Fact]
        public void FilterAndSort_NoFilters_KeepsAllSortedByName()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), null, null, null, 0);

            Assert.Equal(new[] { "Abigail", "Gunther", "Marnie" }, Names(result));
        }

        [Fact]
        public void Matches_ByDisplayName_FindsHiddenInternalName()
        {
            var row = new NpcRow("MarlonFay", null, null, null, 3, "~", "Marlon");

            Assert.True(NpcListQuery.Matches(row, "marlon"));
            Assert.False(NpcListQuery.Matches(row, "abigail"));
        }

        [Fact]
        public void Matches_ByName_IsCaseInsensitive()
        {
            Assert.True(NpcListQuery.Matches(Sample()[0], "abig"));
        }

        [Fact]
        public void MatchesName_UsesNameAndDisplayName()
        {
            Assert.True(NpcListQuery.MatchesName("MarlonFay", "Marlon", "marlon"));
            Assert.True(NpcListQuery.MatchesName("MarlonFay", "Marlon", "fay"));
            Assert.False(NpcListQuery.MatchesName("Abigail", "Абигейл", "магазин"));
        }

        [Fact]
        public void MatchesName_AllWordsMustMatch()
        {
            Assert.True(NpcListQuery.MatchesName("Marnie", "Марни", "мар ни"));
            Assert.False(NpcListQuery.MatchesName("Marnie", "Марни", "мар ган"));
        }

        [Fact]
        public void MatchesName_EmptyQueryKeepsRow()
        {
            Assert.True(NpcListQuery.MatchesName("Abigail", null, null));
        }

        [Fact]
        public void Matches_ByModName()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), "sve", null, null, 0);

            Assert.Equal(new[] { "Gunther" }, Names(result));
        }

        [Fact]
        public void Matches_ByRawLocation()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), "archaeology", null, null, 0);

            Assert.Equal(new[] { "Gunther" }, Names(result));
        }

        [Fact]
        public void Matches_ByDisplayLocation()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), "ранчо", null, null, 0);

            Assert.Equal(new[] { "Marnie" }, Names(result));
        }

        [Fact]
        public void Matches_AllWordsAcrossFields()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), "abigail пьера", null, null, 0);

            Assert.Equal(new[] { "Abigail" }, Names(result));
        }

        [Fact]
        public void Matches_SecondWordMissing_DropsRow()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), "gunther ранчо", null, null, 0);

            Assert.Empty(result);
        }

        [Fact]
        public void Matches_ExtraSpaces_AreIgnored()
        {
            Assert.True(NpcListQuery.Matches(Sample()[0], "  abigail \t пьера  "));
        }

        [Fact]
        public void Matches_WhitespaceOnly_KeepsEveryRow()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), "   ", null, null, 0);

            Assert.Equal(3, result.Count);
        }

        [Fact]
        public void FilterAndSort_ModFilter_KeepsOnlyThatSource()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), null, "Жители деревни", null, 0);

            Assert.Equal(new[] { "Abigail", "Marnie" }, Names(result));
        }

        // Пустая строка в фильтре не должна оставлять только NPC без мода.
        [Theory]
        [InlineData("")]
        [InlineData("   ")]
        public void FilterAndSort_BlankModFilter_KeepsEveryRow(string filter)
        {
            var result = NpcListQuery.FilterAndSort(Sample(), null, filter, null, 0);

            Assert.Equal(3, result.Count);
        }

        [Fact]
        public void FilterAndSort_ModFilterWithUnknownSources_DropsRows()
        {
            var rows = new List<NpcRow> { Row("Abigail") };

            Assert.Empty(NpcListQuery.FilterAndSort(rows, null, "SVE", null, 0));
        }

        [Fact]
        public void FilterAndSort_AvailableLocation_KeepsOnlyNpcsThere()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), null, null, "AnimalShop", 0);

            Assert.Equal(new[] { "Marnie" }, Names(result));
        }

        [Fact]
        public void FilterAndSort_EmptyAvailableLocation_DisablesFilter()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), null, null, "", 0);

            Assert.Equal(3, result.Count);
        }

        [Fact]
        public void FilterAndSort_SortByStatus_PutsAvailableFirst()
        {
            var result = NpcListQuery.FilterAndSort(Sample(), null, null, null, 1);

            Assert.Equal(new[] { "Abigail", "Gunther", "Marnie" }, Names(result));
        }

        [Fact]
        public void FilterAndSort_SortByLocation_UsesOrdinalOrderWithUnknownFirst()
        {
            var rows = new List<NpcRow>
            {
                Row("Zed", sortLocation: "~"),
                Row("Amy", sortLocation: "Магазин Пьера"),
                Row("Bob", sortLocation: "Музей"),
            };

            var result = NpcListQuery.FilterAndSort(rows, null, null, null, 2);

            // «~» в ordinal-порядке идёт раньше кириллицы — так было и до выноса.
            Assert.Equal(new[] { "Zed", "Amy", "Bob" }, Names(result));
        }

        [Fact]
        public void FilterAndSort_SelectedFirst_KeepsSelectedAtTop()
        {
            var selected = new HashSet<string> { "Marnie" };

            var result = NpcListQuery.FilterAndSort(
                Sample(), null, null, null, 0, selected, selectedFirst: true);

            Assert.Equal(new[] { "Marnie", "Abigail", "Gunther" }, Names(result));
        }

        // Строка показывает DisplayName: сортировка по внутреннему имени была бы невидимой игроку.
        [Fact]
        public void FilterAndSort_NoFilters_SortsByDisplayName()
        {
            var rows = new List<NpcRow>
            {
                new NpcRow("Zed", null, null, null, 0, "~", "Aaron"),
                new NpcRow("Amy", null, null, null, 0, "~", "Zoe"),
            };

            var result = NpcListQuery.FilterAndSort(rows, null, null, null, 0);

            Assert.Equal(new[] { "Zed", "Amy" }, Names(result));
        }

        [Fact]
        public void FilterAndSort_SortByStatus_TieBreaksByDisplayName()
        {
            var rows = new List<NpcRow>
            {
                new NpcRow("Zed", null, null, null, 1, "~", "Aaron"),
                new NpcRow("Amy", null, null, null, 1, "~", "Zoe"),
            };

            var result = NpcListQuery.FilterAndSort(rows, null, null, null, 1);

            Assert.Equal(new[] { "Zed", "Amy" }, Names(result));
        }

        // Список NPC на вкладке Routes шёл по ordinal-сравнению подписей: строчные имена падали в конец.
        [Fact]
        public void SortByDisplayName_UsesShownTextAndTieBreaksByName()
        {
            var names = new List<string> { "Lower", "Upper", "Same1", "Same2" };

            NpcListQuery.SortByDisplayName(names, name => name switch
            {
                "Lower" => "apple",   // ordinal поставил бы после «Banana»
                "Upper" => "Banana",
                _ => "Zoe",
            });

            // Равные подписи разводит внутреннее имя: Same1 раньше Same2.
            Assert.Equal(new[] { "Lower", "Upper", "Same1", "Same2" }, names);
        }

        [Fact]
        public void SortByDisplayName_NullLabelAndNullInput_DoNotThrow()
        {
            var names = new List<string> { "b", "A" };

            NpcListQuery.SortByDisplayName(names, null);
            Assert.Equal(new[] { "A", "b" }, names);

            NpcListQuery.SortByDisplayName(null, null);
            NpcListQuery.SortByDisplayName(new List<string> { "only" }, _ => null);
        }

        [Fact]
        public void SortedLabels_UsesShownTextWithoutDuplicates()
        {
            var labels = new List<string>
            {
                "Villagers", "asgard", "Ridgeside Village", "Villagers", null, "  ",
            };

            Assert.Equal(new[] { "asgard", "Ridgeside Village", "Villagers" },
                NpcListQuery.SortedLabels(labels));
            Assert.Empty(NpcListQuery.SortedLabels(null));
        }

        [Fact]
        public void FilterAndSort_NullRows_ReturnsEmpty()
        {
            Assert.Empty(NpcListQuery.FilterAndSort(null, null, null, null, 0));
        }
    }
}
