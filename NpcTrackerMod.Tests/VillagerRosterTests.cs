using System.Collections.Generic;
using NpcTrackerMod.Tracking;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class VillagerRosterTests
    {
        private static string Display(string name) =>
            name == "MarlonFay" ? "Marlon" : name;

        // Дубли одного персонажа (Marlon и MarlonFay) печатаются одним именем и одной строкой.
        [Fact]
        public void Build_DedupesByDisplayName_PrefersRoutedEntry()
        {
            var names = new List<string> { "Marlon", "MarlonFay", "Abigail" };

            var villagers = VillagerRoster.Build(
                names, Display,
                name => name == "MarlonFay" ? 2 : 0,
                out var canonical);

            Assert.Equal(new[] { "Abigail", "MarlonFay" }, Names(villagers));
            Assert.Equal("Marlon", villagers.Find(v => v.Name == "MarlonFay").DisplayName);
            Assert.Equal("MarlonFay", canonical["Marlon"]);
            Assert.Equal("MarlonFay", canonical["MarlonFay"]);
        }

        // При равном ранге побеждает ordinal-меньшее имя, чтобы список не зависел от порядка входа.
        [Fact]
        public void Build_EqualRank_PicksOrdinalName()
        {
            var names = new List<string> { "MarlonFay", "Marlon" };

            var villagers = VillagerRoster.Build(names, Display, _ => 0, out var canonical);

            Assert.Single(villagers);
            Assert.Equal("Marlon", villagers[0].Name);
            Assert.Equal("Marlon", canonical["MarlonFay"]);
        }

        // Пустые имена не попадают в список и не создают пустую строку.
        [Fact]
        public void Build_SkipsEmptyNames()
        {
            var names = new List<string> { "", "  ", null, "Abigail" };

            var villagers = VillagerRoster.Build(names, Display, _ => 0, out var canonical);

            Assert.Single(villagers);
            Assert.Equal("Abigail", villagers[0].DisplayName);
            Assert.False(canonical.ContainsKey(""));
        }

        // Ванильный «Гюнтер» и модовый «Gunther» — один житель: их имена делят признак «gunther» и спрайт.
        [Fact]
        public void Build_SharedIdentityToken_MergesTranslatedAndModCopy()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian" };

            var villagers = VillagerRoster.Build(
                names,
                name => name == "Gunther" ? "Гюнтер" : "Gunther",
                name => name == "GuntherSilvian" ? 2 : 0,
                out var canonical,
                Sprite);

            Assert.Single(villagers);
            Assert.Equal("GuntherSilvian", villagers[0].Name);
            Assert.Equal("GuntherSilvian", canonical["Gunther"]);
        }

        // Признак не зависит от расписания: две копии сводятся к одной записи и при равном ранге.
        [Fact]
        public void Build_SharedIdentityToken_MergesWithoutRanks()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian" };

            var villagers = VillagerRoster.Build(
                names,
                name => name == "Gunther" ? "Гюнтер" : "Gunther",
                _ => 0,
                out var canonical,
                Sprite);

            Assert.Single(villagers);
            Assert.Equal("Gunther", villagers[0].Name);
            Assert.Equal("Гюнтер", villagers[0].DisplayName);
            Assert.Equal("Gunther", canonical["GuntherSilvian"]);
        }

        // Разные имена и разные спрайты остаются разными жителями.
        [Fact]
        public void Build_DifferentTokens_KeepBoth()
        {
            var names = new List<string> { "Abigail", "Caroline" };

            var villagers = VillagerRoster.Build(names, name => name, _ => 2, out _);

            Assert.Equal(2, villagers.Count);
        }

        private static string Sprite(string name) =>
            name == "Gunther" || name == "GuntherSilvian" ? "Characters/Gunther" : null;

        // Модовая копия с маршрутом остаётся каноном, но строка показывает переведённое имя ванильной копии.
        [Fact]
        public void Build_MergedDuplicate_KeepsTranslatedDisplayName()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian" };

            var villagers = VillagerRoster.Build(
                names,
                name => name == "Gunther" ? "Гюнтер" : "Gunther",
                name => name == "GuntherSilvian" ? 2 : 0,
                out _, Sprite);

            Assert.Single(villagers);
            Assert.Equal("GuntherSilvian", villagers[0].Name);
            Assert.Equal("Гюнтер", villagers[0].DisplayName);
        }

        // Отображаемое имя одного жителя совпало с внутренним именем другого: разные спрайты не склеиваются.
        [Fact]
        public void Build_DisplayNameMatchesOtherInternalName_KeepsBoth()
        {
            var names = new List<string> { "Abigail", "Caroline" };

            var villagers = VillagerRoster.Build(
                names,
                name => name == "Abigail" ? "Caroline" : "Кэролайн",
                _ => 2,
                out var canonical,
                name => "Characters/" + name);

            Assert.Equal(2, villagers.Count);
            Assert.Equal("Caroline", villagers.Find(v => v.Name == "Abigail").DisplayName);
            Assert.Equal("Abigail", canonical["Abigail"]);
            Assert.Equal("Caroline", canonical["Caroline"]);
        }

        // Без спрайта подтверждения нет: совпадение отображаемого имени с чужим внутренним не склеивает.
        [Fact]
        public void Build_CrossToken_WithoutSprites_KeepsBoth()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian" };

            var villagers = VillagerRoster.Build(
                names,
                name => name == "Gunther" ? "Гюнтер" : "Gunther",
                _ => 0,
                out _);

            Assert.Equal(2, villagers.Count);
        }

        // SVE-Гюнтер и ванильный Gunther делят спрайт: запись без расписания — дубль.
        [Fact]
        public void Build_SameSprite_DropsEntryWithoutSchedule()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian", "Abigail" };

            var villagers = VillagerRoster.Build(
                names,
                name => name == "GuntherSilvian" ? "Гюнтер" : name,
                name => name == "GuntherSilvian" ? 2 : 0,
                out var canonical,
                Sprite);

            Assert.Equal(new[] { "Abigail", "GuntherSilvian" }, Names(villagers));
            Assert.Equal("Гюнтер", villagers.Find(v => v.Name == "GuntherSilvian").DisplayName);
            Assert.Equal("GuntherSilvian", canonical["Gunther"]);
            Assert.Equal("GuntherSilvian", canonical["GuntherSilvian"]);
        }

        // Если расписание есть у обеих записей, это могут быть разные жители: не склеиваем.
        [Fact]
        public void Build_SameSprite_BothScheduled_KeepBoth()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian" };

            var villagers = VillagerRoster.Build(
                names, name => name, _ => 1, out var canonical, Sprite);

            Assert.Equal(2, villagers.Count);
            Assert.Equal("Gunther", canonical["Gunther"]);
            Assert.Equal("GuntherSilvian", canonical["GuntherSilvian"]);
        }

        // Без расписания у обеих записей нет признака, какая из них настоящая: оставляем обе.
        [Fact]
        public void Build_SameSprite_BothWithoutSchedule_KeepBoth()
        {
            var names = new List<string> { "Gunther", "GuntherSilvian" };

            var villagers = VillagerRoster.Build(
                names, name => name, _ => 0, out _, Sprite);

            Assert.Equal(2, villagers.Count);
        }

        private static string[] Names(List<VillagerEntry> villagers) =>
            villagers.ConvertAll(v => v.Name).ToArray();
    }
}
