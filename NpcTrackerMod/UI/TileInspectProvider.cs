using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Scheduling;
using NpcTrackerMod.Tracking;
using StardewValley;

namespace NpcTrackerMod.UI
{
    /// <summary>Собирает данные карточек инспектора без отрисовки и обработки кликов.</summary>
    internal static class TileInspectProvider
    {
        public static List<NpcCardData> Build(
            NpcRegistry registry,
            ModState state,
            IEnumerable<(string NpcName, string TimeInfo)> owners,
            IReadOnlyList<NPC> gameNpcs,
            IEnumerable<string> selectedNpcs = null,
            string pinnedNpc = null)
        {
            var result = new List<NpcCardData>();
            if (registry == null || owners == null) return result;

            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var (npcName, timeInfo) in owners)
            {
                if (string.IsNullOrEmpty(npcName) || !seen.Add(npcName)) continue;

                var npc = gameNpcs?.FirstOrDefault(n => n?.Name == npcName)
                          ?? Game1.getCharacterFromName(npcName);

                registry.NpcModSource.TryGetValue(npcName, out string source);

                result.Add(new NpcCardData
                {
                    Name     = npcName,
                    DisplayName = registry.DisplayNameOf(npcName),
                    TimeInfo = timeInfo,
                    Source   = source ?? "—",
                    Npc      = npc,
                    RouteKey = ActiveRouteKey(registry, npcName),
                    Issue = registry.GetIssues(npcName),
                    ScheduleLoaded = registry.HasScheduleData(npcName),
                    BuildError = registry.BuildStatus.LastErrorNpc == npcName
                        ? registry.BuildStatus.LastError : null,
                    Schedule = BuildSchedule(registry, state, npc, npcName),
                    RouteSteps = ResolveRouteSteps(registry.Store, npcName, state?.SelectedVariantKey),
                    Portrait = npc?.Portrait
                });
            }

            // Выбранные NPC видны в инспекторе, даже если их маршрут не проходит через этот тайл.
            if (state != null && state.SwitchTargetNPC && selectedNpcs != null)
            {
                foreach (string npcName in selectedNpcs)
                {
                    if (string.IsNullOrEmpty(npcName) || !seen.Add(npcName)) continue;
                    result.Add(BuildCard(registry, state, npcName, null, gameNpcs));
                }
            }

            // NPC, через которого открыли инспектор, остаётся первым: список не пустеет после снятия выбора.
            if (!string.IsNullOrEmpty(pinnedNpc) && seen.Add(pinnedNpc))
                result.Insert(0, BuildCard(registry, state, pinnedNpc, null, gameNpcs));

            return result;
        }

        private static NpcCardData BuildCard(
            NpcRegistry registry,
            ModState state,
            string npcName,
            string timeInfo,
            IReadOnlyList<NPC> gameNpcs)
        {
            var npc = gameNpcs?.FirstOrDefault(n => n?.Name == npcName)
                      ?? Game1.getCharacterFromName(npcName);

            registry.NpcModSource.TryGetValue(npcName, out string source);

            return new NpcCardData
            {
                Name     = npcName,
                DisplayName = registry.DisplayNameOf(npcName),
                TimeInfo = timeInfo,
                Source   = source ?? "—",
                Npc      = npc,
                RouteKey = ActiveRouteKey(registry, npcName),
                Issue = registry.GetIssues(npcName),
                ScheduleLoaded = registry.HasScheduleData(npcName),
                BuildError = registry.BuildStatus.LastErrorNpc == npcName
                    ? registry.BuildStatus.LastError : null,
                Schedule = BuildSchedule(registry, state, npc, npcName),
                RouteSteps = ResolveRouteSteps(registry.Store, npcName, state?.SelectedVariantKey),
                Portrait = npc?.Portrait
            };
        }

        private static string ActiveRouteKey(NpcRegistry registry, string npcName) =>
            registry.Store.ActiveScheduleKeys.TryGetValue(npcName, out string key)
                ? key
                : null;

        /// <summary>Сырые цели варианта, иначе игровое расписание, иначе тайминговый fallback.</summary>
        internal static List<ScheduleSpan> BuildSchedule(
            NpcRegistry registry,
            ModState state,
            NPC npc,
            string npcName,
            bool preferSelectedVariant = true) =>
            // До первой записи житель стоит дома: без этого отрезка режимы расходятся утром.
            ScheduleSpanGrouper.WithHomeStart(
                BuildSpans(registry, state, npc, npcName, preferSelectedVariant), npc?.DefaultMap);

        private static List<ScheduleSpan> BuildSpans(
            NpcRegistry registry,
            ModState state,
            NPC npc,
            string npcName,
            bool preferSelectedVariant)
        {
            var store = registry.Store;
            string variant = preferSelectedVariant ? state?.SelectedVariantKey : null;
            if (string.IsNullOrEmpty(variant) && !preferSelectedVariant
                && store.ActiveScheduleKeys.TryGetValue(npcName, out string active))
                variant = active;

            // Для выбранного варианта точную цель знает только его сырая строка.
            if (!string.IsNullOrEmpty(variant)
                && store.VariantRawSchedules.TryGetValue(npcName, out var variantRaw)
                && variantRaw.TryGetValue(variant, out string rawVariant))
                return GroupSchedule(ScheduleTargetParser.Parse(rawVariant, npc?.DefaultMap));

            if (!string.IsNullOrEmpty(variant)
                && store.VariantTimedPaths.TryGetValue(npcName, out var variants)
                && variants.TryGetValue(variant, out var variantTimed))
                return GroupTimed(variantTimed, ResolveRouteSteps(store, npcName, variant));

            // Активное игровое расписание: targetLocationName, а не все локации пути.
            if (npc?.Schedule != null && npc.Schedule.Count > 0)
            {
                var raw = new List<(int Time, string Location)>(npc.Schedule.Count);
                foreach (int t in npc.Schedule.Keys.OrderBy(k => ScheduleClock.Normalize(k)).ThenBy(k => k))
                    raw.Add((t, BedToHome(npc, npc.Schedule[t]?.targetLocationName)));

                return GroupSchedule(raw);
            }

            if (store.TimedDayPaths.TryGetValue(npcName, out var timed))
                return GroupTimed(timed, ResolveRouteSteps(store, npcName, null));

            return new List<ScheduleSpan>();
        }

        /// <summary>`bed` в игровом расписании означает дом NPC, а не отдельную локацию.</summary>
        private static string BedToHome(NPC npc, string location) =>
            string.Equals(location, "bed", StringComparison.OrdinalIgnoreCase)
                ? npc?.DefaultMap ?? location
                : location;

        /// <summary>Fallback по тайминговому пути: из всех локаций шага берём последнюю цель.</summary>
        private static List<ScheduleSpan> GroupTimed(
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timed,
            Dictionary<int, Dictionary<string, List<TilePoint>>> steps = null)
        {
            var raw = new List<(int Time, string Location)>();
            if (timed != null)
            {
                foreach (int t in timed.Keys.OrderBy(k => ScheduleClock.Normalize(k)).ThenBy(k => k))
                {
                    // Упорядоченный шаг знает последнюю локацию; набор тайлов — нет.
                    string target = steps != null && steps.TryGetValue(t, out var ordered)
                        ? ordered.Keys.LastOrDefault()
                        : timed[t].Keys.LastOrDefault();
                    if (!string.IsNullOrEmpty(target)) raw.Add((t, target));
                }
            }

            return GroupSchedule(raw);
        }

        /// <summary>Упорядоченные тайлы выбранного варианта; иначе дневного маршрута.</summary>
        private static Dictionary<int, Dictionary<string, List<TilePoint>>> ResolveRouteSteps(
            NpcPathStore store, string npcName, string variant)
        {
            if (store == null || string.IsNullOrEmpty(npcName)) return null;

            if (!string.IsNullOrEmpty(variant)
                && store.VariantTimedSteps.TryGetValue(npcName, out var variants)
                && variants.TryGetValue(variant, out var variantSteps))
                return variantSteps;

            return store.TimedDaySteps.TryGetValue(npcName, out var daySteps)
                ? daySteps
                : null;
        }

        /// <summary>Склеивает подряд идущие записи одной локации; пустые цели пропускает.</summary>
        private static List<ScheduleSpan> GroupSchedule(
            IEnumerable<(int Time, string Location)> raw) =>
            ScheduleSpanGrouper.Group(raw)
                .Where(span => !string.IsNullOrEmpty(span.Location))
                .ToList();
    }

    /// <summary>Данные одной карточки инспектора.</summary>
    internal sealed class NpcCardData
    {
        public string Name;

        /// <summary>Имя для печати; Name остаётся внутренним ключом.</summary>
        public string DisplayName;

        public string TimeInfo;
        public string Source;

        /// <summary>Ключ активного маршрута на сегодня; null — ключ не определён.</summary>
        public string RouteKey;

        /// <summary>Причины от загрузчика и очереди построения.</summary>
        public NpcScheduleIssue Issue;

        /// <summary>Расписание загружено, даже если маршрут ещё не готов.</summary>
        public bool ScheduleLoaded;

        /// <summary>Последняя ошибка построения именно этого NPC; null — ошибки нет.</summary>
        public string BuildError;

        /// <summary>Ссылка на игрового NPC — «Сейчас» и «следующий пункт» читаются живьём.</summary>
        public NPC Npc;

        /// <summary>Склеенные отрезки расписания; отображаемое имя считается при рисовании.</summary>
        public List<ScheduleSpan> Schedule;

        /// <summary>Упорядоченные тайлы по времени слота для расчёта времени перехода.</summary>
        public Dictionary<int, Dictionary<string, List<TilePoint>>> RouteSteps;

        public Texture2D Portrait;
    }
}
