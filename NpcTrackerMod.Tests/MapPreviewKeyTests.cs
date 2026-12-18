using System.Collections;
using System.Collections.Generic;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    public class MapPreviewKeyTests
    {
        private const string Location = "Town";
        private const int MapHash          = 1234;
        private const string Season        = "spring";

        private static string Key(string location = Location, int mapHash = MapHash,
            string season = Season, long revision = 0, long counts = 0, long content = 0)
            => MapPreviewKey.Build(location, mapHash, season, revision, counts, content);

        [Fact]
        public void Build_HasNoDayInput_SoANewDayKeepsTheKey()
        {
            // День не приходит в ключ: тот же набор данных даёт тот же ключ в любой день.
            Assert.Equal(Key(), Key());

            var parameters = typeof(MapPreviewKey).GetMethod("Build").GetParameters();
            Assert.Equal(6, parameters.Length);
            Assert.DoesNotContain(parameters,
                p => p.Name.ToLowerInvariant().Contains("day") || p.Name.ToLowerInvariant().Contains("date"));
        }

        // Тик не должен обходить предметы: в ключ входит версия мира, а не список спрайтов.
        [Fact]
        public void Build_TakesNoSpriteList_SoATickDoesNotWalkTheLocation()
        {
            var parameters = typeof(MapPreviewKey).GetMethod("Build").GetParameters();

            Assert.DoesNotContain(parameters, p => typeof(IEnumerable).IsAssignableFrom(p.ParameterType)
                && p.ParameterType != typeof(string));
            Assert.Null(typeof(MapPreviewKey).GetMethod("SpriteRevision"));
        }

        [Fact]
        public void Build_NewSeason_ChangesKey()
        {
            Assert.NotEqual(Key(), Key(season: "summer"));
        }

        [Fact]
        public void Build_NewMapHash_ChangesKey()
        {
            Assert.NotEqual(Key(), Key(mapHash: MapHash + 1));
        }

        [Fact]
        public void Build_NewLocationOrRevision_ChangesKey()
        {
            Assert.NotEqual(Key(), Key(location: "Beach"));
            Assert.NotEqual(Key(), Key(revision: 1));
        }

        // Пустая локация без единого дерева: ключ строится без исключений и не зависит от содержимого.
        [Fact]
        public void Build_EmptyLocationWithNoTrees_StillGivesStableKey()
        {
            string empty = MapPreviewKey.Build(string.Empty, 0, Season, 0, 0, 0);

            Assert.Equal(empty, MapPreviewKey.Build(string.Empty, 0, Season, 0, 0, 0));
            Assert.NotEqual(empty, MapPreviewKey.Build(string.Empty, 0, Season, 1, 0, 0));
            Assert.NotEqual(empty, Key(location: string.Empty));
        }

        [Fact]
        public void Revision_StartsAtZero_AndGrowsOnEveryChange()
        {
            var revision = new MapPreviewRevision();

            Assert.Equal(0, revision.Value);
            revision.MarkChanged();
            Assert.Equal(1, revision.Value);
            revision.MarkChanged();
            Assert.Equal(2, revision.Value);

            var other = new MapPreviewRevision();
            Assert.Equal(0, other.Value);
        }

        // Тридцать тиков без изменений мира: одна сборка и ни одного обхода предметов.
        [Fact]
        public void Preview_UnchangedData_BuildsOnceInALongTickLoop()
        {
            var gate = new RebuildGate();
            var revision = new MapPreviewRevision();
            int builds = 0;

            void Tick()
            {
                string key = MapPreviewKey.Build(Location, MapHash, Season, revision.Value, 0, 0);
                if (!gate.NeedsRebuild(key)) return;

                builds++;
                gate.MarkBuilt(key);
            }

            for (int i = 0; i < 30; i++) Tick();

            Assert.Equal(1, builds);
            Assert.Equal(0, revision.Value);
        }

        [Fact]
        public void Preview_AddedOrRemovedObject_BuildsAgain()
        {
            var gate = new RebuildGate();
            var revision = new MapPreviewRevision();
            int builds = 0;

            void Tick()
            {
                string key = MapPreviewKey.Build(Location, MapHash, Season, revision.Value, 0, 0);
                if (!gate.NeedsRebuild(key)) return;

                builds++;
                gate.MarkBuilt(key);
            }

            Tick();
            revision.MarkChanged(); // предмет поставили
            Tick();
            Tick();

            Assert.Equal(2, builds);

            revision.MarkChanged(); // предмет убрали
            Tick();

            Assert.Equal(3, builds);
        }

        [Fact]
        public void Preview_NewSeasonOrAnotherLocationWithSameContent_BuildsAgain()
        {
            var gate = new RebuildGate();
            var revision = new MapPreviewRevision();
            string season = Season;
            string location = Location;
            int builds = 0;

            void Tick()
            {
                string key = MapPreviewKey.Build(location, MapHash, season, revision.Value, 0, 0);
                if (!gate.NeedsRebuild(key)) return;

                builds++;
                gate.MarkBuilt(key);
            }

            Tick();
            season = "summer";
            Tick();
            // Другая локация с тем же набором предметов: версия не менялась, но ключ другой.
            location = "Beach";
            Tick();
            Tick();

            Assert.Equal(3, builds);
        }

        [Fact]
        public void Preview_SaveLoad_ResetsTheCacheAndBuildsAgain()
        {
            var gate = new RebuildGate();
            var revision = new MapPreviewRevision();
            int builds = 0;

            void Tick()
            {
                string key = MapPreviewKey.Build(Location, MapHash, Season, revision.Value, 0, 0);
                if (!gate.NeedsRebuild(key)) return;

                builds++;
                gate.MarkBuilt(key);
            }

            Tick();
            Tick();
            Assert.Equal(1, builds);

            // ClearCache на загрузке сохранения: сброс кеша и новая версия мира.
            gate.Reset();
            revision.MarkChanged();
            Tick();

            Assert.Equal(2, builds);
        }

        // Прямой счётчик коллекций: добавление без события меняет ключ в том же кадре.
        [Fact]
        public void Counts_AddedOrRemovedItem_ChangesKey()
        {
            Assert.NotEqual(MapPreviewKey.Counts(1, 0, 0), MapPreviewKey.Counts(2, 0, 0));
            Assert.NotEqual(MapPreviewKey.Counts(1, 0, 0), MapPreviewKey.Counts(1, 1, 0));
            Assert.NotEqual(MapPreviewKey.Counts(1, 0, 0), MapPreviewKey.Counts(1, 0, 1));
            Assert.Equal(MapPreviewKey.Counts(0, 0, 0), MapPreviewKey.Counts(0, 0, 0));
        }

        [Fact]
        public void ContentStamp_GrownTreeOrMovedSprite_ChangesStamp()
        {
            long seed = MapPreviewKey.ContentStamp(new List<(int, int, int)> { (1, 1, 0) });

            Assert.NotEqual(seed, MapPreviewKey.ContentStamp(new List<(int, int, int)> { (1, 1, 1) }));
            Assert.NotEqual(seed, MapPreviewKey.ContentStamp(new List<(int, int, int)> { (2, 1, 0) }));
            Assert.Equal(seed, MapPreviewKey.ContentStamp(new List<(int, int, int)> { (1, 1, 0) }));
            Assert.Equal(MapPreviewKey.ContentStamp(null), MapPreviewKey.ContentStamp(null));
            Assert.Equal(MapPreviewKey.ContentStamp(new List<(int, int, int)>()),
                MapPreviewKey.ContentStamp(null));
        }

        [Fact]
        public void Build_NewCountsOrContent_ChangesKey()
        {
            Assert.NotEqual(Key(), Key(counts: MapPreviewKey.Counts(1, 0, 0)));
            Assert.NotEqual(Key(), Key(content: 7));
        }

        // Другой мод пишет в location.objects напрямую: события нет, но превью всё равно пересобирается.
        [Fact]
        public void Preview_DirectMutationWithoutEvents_IsSeenOnTheNextFrame()
        {
            var gate = new RebuildGate();
            var revision = new MapPreviewRevision();
            int objects = 1;
            // actual — что лежит в локации сейчас, content — что попало в ключ при последней проверке.
            long actual = MapPreviewKey.ContentStamp(new List<(int, int, int)> { (1, 1, 0) });
            long content = 0;
            bool verify = true;
            int walks = 0, builds = 0;

            // Тело повторяет LocationMapPreview.Ensure: обход только при входе на портрет.
            void Tick()
            {
                if (verify) { walks++; content = actual; verify = false; }

                string key = MapPreviewKey.Build(Location, MapHash, Season, revision.Value,
                    MapPreviewKey.Counts(objects, 0, 0), content);
                if (!gate.NeedsRebuild(key)) return;

                builds++;
                gate.MarkBuilt(key);
            }

            Tick();
            Tick();
            Assert.Equal(1, builds);
            Assert.Equal(1, walks);

            // Прямое добавление без события SMAPI.
            objects = 2;
            Tick();
            Assert.Equal(2, builds);
            Assert.Equal(1, walks);

            // Замена предмета на той же клетке счётчик не меняет: её ловит отпечаток при входе на портрет.
            actual = MapPreviewKey.ContentStamp(new List<(int, int, int)> { (1, 1, 1) });
            Tick();
            Assert.Equal(2, builds);

            verify = true; // LocationMapPreview.BeginHover()
            Tick();
            Assert.Equal(3, builds);
            Assert.Equal(2, walks);

            // Внутри одного наведения обхода нет.
            for (int i = 0; i < 10; i++) Tick();
            Assert.Equal(3, builds);
            Assert.Equal(2, walks);
        }

        [Fact]
        public void Gate_FailedKey_IsNotRetriedUntilReset()
        {
            var gate = new RebuildGate();

            Assert.True(gate.NeedsRebuild("a"));
            gate.MarkFailed("a");
            Assert.False(gate.NeedsRebuild("a"));

            Assert.True(gate.NeedsRebuild("b"));
            gate.MarkBuilt("b");
            Assert.False(gate.NeedsRebuild("b"));

            gate.Reset();
            Assert.True(gate.NeedsRebuild("b"));
        }
    }
}
