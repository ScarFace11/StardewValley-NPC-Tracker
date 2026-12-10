using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Причина, по которой у NPC нет полного маршрута или он загружен частично.</summary>
    [Flags]
    public enum NpcScheduleIssue
    {
        None = 0,
        Building = 1,
        NoSchedule = 2,
        ConditionUnverified = 4,
        TokenSkipped = 8,
        NpcNotFound = 16,
        SourceSkipped = 32,
        BuildError = 64,
        ConditionFalse = 128
    }

    /// <summary>Общий статус очереди построения маршрутов и последняя ошибка.</summary>
    public sealed class RouteBuildStatus
    {
        public bool IsRunning { get; private set; }
        public int Total { get; private set; }
        public int Completed { get; private set; }
        public string LastError { get; private set; }
        public string LastErrorNpc { get; private set; }

        public Dictionary<string, NpcScheduleIssue> Issues { get; }
            = new Dictionary<string, NpcScheduleIssue>(StringComparer.OrdinalIgnoreCase);

        private readonly HashSet<string> _queuedNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private readonly HashSet<string> _completedNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        // Кому маршрут вообще заказывали в этот день: без заказа отсутствие пути — не проблема.
        // Набор живёт до конца дня и переживает пересборку: NPC из _dayRoutesQueued заново не встают в очередь.
        private readonly HashSet<string> _attemptedNames =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Начинает пересборку дня: волна стартует с чистой последней ошибкой.</summary>
        public void Begin()
        {
            Resume();
            LastError = null;
            LastErrorNpc = null;
        }

        /// <summary>Был ли маршрут этого NPC заказан сегодня хотя бы раз.</summary>
        public bool WasQueued(string npcName) =>
            !string.IsNullOrEmpty(npcName) && _attemptedNames.Contains(npcName);

        /// <summary>Начинает следующую волну, сохраняя последнюю ошибку и найденные причины для Info.</summary>
        public void Resume()
        {
            IsRunning = true;
            Total = 0;
            Completed = 0;
            _queuedNames.Clear();
            _completedNames.Clear();
            DropBuildingFlags();
        }

        // Снимает только текущую волну: сами причины принадлежат дню и остаются до Clear.
        private void DropBuildingFlags()
        {
            foreach (string name in new List<string>(Issues.Keys))
                Issues[name] &= ~NpcScheduleIssue.Building;
        }

        public void Queue(string npcName)
        {
            if (!IsRunning) Begin();

            if (string.IsNullOrEmpty(npcName)) Total++;
            else if (_queuedNames.Add(npcName)) Total++;
            if (string.IsNullOrEmpty(npcName)) return;

            _attemptedNames.Add(npcName);

            Issues.TryGetValue(npcName, out NpcScheduleIssue issue);
            Issues[npcName] = issue | NpcScheduleIssue.Building;
        }

        public void Complete(string npcName, bool hasRoute)
        {
            if (string.IsNullOrEmpty(npcName)) Completed++;
            else if (_completedNames.Add(npcName)) Completed++;
            if (string.IsNullOrEmpty(npcName)) return;

            Issues.TryGetValue(npcName, out NpcScheduleIssue issue);
            issue &= ~NpcScheduleIssue.Building;

            if (hasRoute)
            {
                issue &= ~NpcScheduleIssue.NoSchedule;
                // Успешная сборка снимает и прошлую ошибку: причина была временной.
                issue &= ~NpcScheduleIssue.BuildError;
            }
            else
                issue |= NpcScheduleIssue.NoSchedule;

            Issues[npcName] = issue;
        }

        public void Fail(string npcName, string error)
        {
            if (string.IsNullOrEmpty(npcName)) Completed++;
            else if (_completedNames.Add(npcName)) Completed++;
            LastError = error;
            LastErrorNpc = npcName;

            if (string.IsNullOrEmpty(npcName)) return;

            Issues.TryGetValue(npcName, out NpcScheduleIssue issue);
            issue &= ~NpcScheduleIssue.Building;
            issue |= NpcScheduleIssue.BuildError;
            Issues[npcName] = issue;
        }

        public void Finish()
        {
            IsRunning = false;
            if (Total < Completed) Total = Completed;

            DropBuildingFlags();
        }

        public void Clear()
        {
            IsRunning = false;
            Total = 0;
            Completed = 0;
            LastError = null;
            LastErrorNpc = null;
            Issues.Clear();
            _queuedNames.Clear();
            _completedNames.Clear();
            _attemptedNames.Clear();
        }
    }
}
