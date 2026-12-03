using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using NpcTrackerMod.Scheduling;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Monsters;

namespace NpcTrackerMod.Tracking
{
    /// <summary>Хранит общие для всех экранов списки NPC и источники. Не содержит данных о путях и выборе игрока.</summary>
    public class NpcRegistry
    {
        private readonly IMonitor _monitor;
        private readonly NpcPathStore _store;

        /// <summary>Все отслеживаемые NPC (O(1) Contains).</summary>
        public HashSet<string> TotalNpcList { get; } = new HashSet<string>();

        /// <summary>Версия состава всех NPC: кеш карты не перебирает имена каждый кадр.</summary>
        public int TotalNpcListVersion { get; private set; }

        /// <summary>Сообщает, что состав TotalNpcList изменился.</summary>
        public void NotifyTotalNpcListChanged() => TotalNpcListVersion++;

        /// <summary>Все NPC игры (обновляется в начале дня).</summary>
        public List<NPC> GameNpcs { get; private set; }

        /// <summary>Житель с расписанием: питомцы, лошади и монстры в списке NPC не участвуют.</summary>
        public static bool IsVillager(NPC npc) =>
            npc != null && !(npc is Pet || npc is Horse || npc is Monster);

        // Индекс по имени: глобальная очередь не перебирает GameNpcs для каждого NPC.
        private readonly Dictionary<string, NPC> _byName =
            new Dictionary<string, NPC>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Доступ к хранилищу путей (нужен UI для тайминговых данных маршрутов).</summary>
        public NpcPathStore Store => _store;

        /// <summary>Источник каждого NPC: \"Жители деревни\" или название мода.</summary>
        public Dictionary<string, string> NpcModSource { get; } = new Dictionary<string, string>();

        /// <summary>ID мода-источника: ключ для необязательного алиаса source.<mod_id>.</summary>
        public Dictionary<string, string> NpcModIds { get; } = new Dictionary<string, string>();

        /// <summary>Версия состава источников: по ней UI понимает, когда пересобрать группировку.</summary>
        public int ModSourceVersion { get; private set; }

        public void NotifyModSourcesChanged() => ModSourceVersion++;

        /// <summary>Все ключи вариантов расписания для каждого NPC. Заполняется ScheduleProcessor при построении дневного маршрута.</summary>
        public Dictionary<string, List<string>> NpcVariantKeys { get; }
            = new Dictionary<string, List<string>>();

        /// <summary>NPC, чьё расписание зависит от непроверяемых условий: маршрут приблизительный.</summary>
        public HashSet<string> ApproximatePaths { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Общий статус очереди построения маршрутов для Info и строк NPC.</summary>
        public RouteBuildStatus BuildStatus { get; } = new RouteBuildStatus();

        /// <summary>Причины, найденные загрузчиком расписаний модов.</summary>
        public Dictionary<string, NpcScheduleIssue> ScheduleIssues { get; }
            = new Dictionary<string, NpcScheduleIssue>(StringComparer.OrdinalIgnoreCase);

#if DEBUG
        /// <summary>Технические данные выбранного патча для отчёта; заполняются только в Debug.</summary>
        public Dictionary<string, ScheduleDiagnostic> Diagnostics { get; }
            = new Dictionary<string, ScheduleDiagnostic>(StringComparer.OrdinalIgnoreCase);

        public void SetDiagnostic(ScheduleDiagnostic diagnostic)
        {
            if (diagnostic == null || string.IsNullOrEmpty(diagnostic.NpcName)) return;
            Diagnostics[diagnostic.NpcName] = diagnostic;
        }

        public ScheduleDiagnostic GetDiagnostic(string npcName) =>
            !string.IsNullOrEmpty(npcName) && Diagnostics.TryGetValue(npcName, out var diagnostic)
                ? diagnostic
                : null;
#endif

        /// <summary>Сколько NPC загружено частично или с предупреждением.</summary>
        public int PartialScheduleCount
        {
            get
            {
                int count = 0;
                foreach (var issue in ScheduleIssues.Values)
                    if ((issue & (NpcScheduleIssue.ConditionUnverified
                        | NpcScheduleIssue.TokenSkipped
                        | NpcScheduleIssue.NpcNotFound
                        | NpcScheduleIssue.SourceSkipped)) != 0)
                        count++;
                return count;
            }
        }

        /// <summary>Сколько имён расписаний не нашлось среди NPC игры.</summary>
        public int UnknownScheduleCount => ScheduleIssues.Values
            .Count(issue => (issue & NpcScheduleIssue.NpcNotFound) != 0);

        /// <summary>Есть ли у NPC построенный дневной или глобальный маршрут.</summary>
        public bool HasRoute(string npcName) =>
            !string.IsNullOrEmpty(npcName)
            && (_store.DayPaths.ContainsKey(npcName)
                || _store.TimedDayPaths.ContainsKey(npcName)
                || _store.GlobalPaths.ContainsKey(npcName));

        /// <summary>NPC требует внимания: ошибка, неразрешённое условие, токен или отсутствующий маршрут.</summary>
        public bool IsProblem(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return false;

            var issue = GetIssues(npcName);
            if ((issue & (NpcScheduleIssue.BuildError
                | NpcScheduleIssue.ConditionUnverified
                | NpcScheduleIssue.TokenSkipped
                | NpcScheduleIssue.SourceSkipped
                | NpcScheduleIssue.NpcNotFound)) != 0)
                return true;

            // Строящийся маршрут не проблема, но он не должен скрывать ошибку.
            return (issue & NpcScheduleIssue.Building) == 0 && !HasRoute(npcName);
        }

        /// <summary>Сколько NPC имеют точный маршрут без известных предупреждений.</summary>
        public int ExactRouteCount
        {
            get
            {
                int count = 0;
                foreach (string name in TotalNpcList)
                {
                    if (!HasRoute(name) || ApproximatePaths.Contains(name)) continue;
                    if ((GetIssues(name) & (NpcScheduleIssue.ConditionUnverified
                        | NpcScheduleIssue.TokenSkipped
                        | NpcScheduleIssue.BuildError
                        | NpcScheduleIssue.SourceSkipped
                        | NpcScheduleIssue.NpcNotFound)) != 0)
                        continue;
                    count++;
                }
                return count;
            }
        }

        /// <summary>Количество NPC с указанным флагом проблемы.</summary>
        public int CountIssue(NpcScheduleIssue flag)
        {
            if (flag == NpcScheduleIssue.None) return 0;

            int count = 0;
            foreach (string name in TotalNpcList)
                if ((GetIssues(name) & flag) != 0) count++;
            return count;
        }

        /// <summary>Добавляет причину к NPC, не теряя уже найденные причины.</summary>
        public void AddScheduleIssue(string npcName, NpcScheduleIssue issue)
        {
            if (string.IsNullOrEmpty(npcName) || issue == NpcScheduleIssue.None) return;

            ScheduleIssues.TryGetValue(npcName, out NpcScheduleIssue current);
            ScheduleIssues[npcName] = current | issue;
        }

        /// <summary>Есть ли у NPC загруженные данные расписания любого вида.</summary>
        public bool HasScheduleData(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return false;

            var npc = FindNpc(npcName);
            if (npc?.Schedule != null && npc.Schedule.Count > 0) return true;

            // Загрузчик уже нашёл файл расписания этого мода, даже если NPC.Schedule пуст.
            if (NpcModIds.TryGetValue(npcName, out string modId)
                && !string.Equals(modId, "vanilla", StringComparison.OrdinalIgnoreCase)
                && !string.Equals(modId, "unknown", StringComparison.OrdinalIgnoreCase))
                return true;

            return _store.DayPaths.ContainsKey(npcName)
                || _store.TimedDayPaths.ContainsKey(npcName)
                || _store.GlobalPaths.ContainsKey(npcName)
                || _store.VariantRawSchedules.ContainsKey(npcName)
                || _store.VariantTimedPaths.ContainsKey(npcName);
        }

        /// <summary>Причины NPC из загрузчика и очереди построения.</summary>
        public NpcScheduleIssue GetIssues(string npcName)
        {
            NpcScheduleIssue issue = NpcScheduleIssue.None;
            if (!string.IsNullOrEmpty(npcName) && ScheduleIssues.TryGetValue(npcName, out var found))
                issue |= found;
            if (!string.IsNullOrEmpty(npcName) && BuildStatus.Issues.TryGetValue(npcName, out var build))
                issue |= build;
            if (!string.IsNullOrEmpty(npcName) && ApproximatePaths.Contains(npcName))
                issue |= NpcScheduleIssue.ConditionUnverified;
            return issue;
        }

        public NpcRegistry(IMonitor monitor, NpcPathStore store)
        {
            _monitor = monitor;
            _store = store;
        }

        // ── Жизненный цикл ────────────────────────────────────────────────────────

        /// <summary>Собирает список всех NPC из всех локаций игры. Вызывается в начале каждого дня.</summary>
        public void RefreshGameNpcs()
        {
            GameNpcs = Game1.locations
                .Where(loc => loc?.characters != null)
                .SelectMany(loc => loc.characters)
                .Where(npc => npc != null)
                .ToList();

            _byName.Clear();
            foreach (var npc in GameNpcs)
            {
                if (!string.IsNullOrEmpty(npc.Name))
                    _byName.TryAdd(npc.Name, npc);
            }
        }

        /// <summary>Возвращает NPC по имени из индекса, без линейного перебора списка.</summary>
        public NPC FindNpc(string name) =>
            !string.IsNullOrEmpty(name) && _byName.TryGetValue(name, out var npc)
                ? npc
                : null;

        // ── Сброс ────────────────────────────────────────────────────────────────

        /// <summary>Очищает дневное состояние (вызывается в начале каждого дня).</summary>
        public void ClearDay()
        {
            TotalNpcList.Clear();
            TotalNpcListVersion++;
            GameNpcs = null;
            _byName.Clear();
            NpcVariantKeys.Clear();
            ApproximatePaths.Clear();
            ScheduleIssues.Clear();
            BuildStatus.Clear();
#if DEBUG
            Diagnostics.Clear();
#endif
            NpcModSource.Clear();
            NpcModIds.Clear();
            NotifyModSourcesChanged();
        }

        /// <summary>Дополняет список NPC хоста и заменяет ключи вариантов, сохраняя выбор NPC игрока.</summary>
        public void SyncFromSnapshot(
            IEnumerable<string> totalNpcList,
            Dictionary<string, List<string>> variantKeys,
            IEnumerable<string> approximatePaths = null)
        {
            // Хост строит маршруты лениво, поэтому его список неполный — имена не удаляем.
            if (totalNpcList != null)
            {
                foreach (var name in totalNpcList)
                {
                    if (string.IsNullOrEmpty(name) || !TotalNpcList.Add(name)) continue;
                    TotalNpcListVersion++;
                }
            }

            NpcVariantKeys.Clear();
            if (variantKeys != null)
            {
                foreach (var kvp in variantKeys)
                {
                    if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value != null)
                        NpcVariantKeys[kvp.Key] = new List<string>(kvp.Value);
                }
            }

            if (approximatePaths != null)
            {
                ApproximatePaths.Clear();
                foreach (string name in approximatePaths)
                {
                    if (!string.IsNullOrEmpty(name))
                        ApproximatePaths.Add(name);
                }
            }
        }
    }
}
