using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Снимок того, какой патч расписания выбран на сегодня и какие данные помешали маршруту.</summary>
    public sealed class ScheduleDiagnostic
    {
        public string NpcName;
        public string SourceMod;
        public string SourceModId;
        public string FilePath;
        public int PatchIndex;
        public string PatchKey;
        public string ActiveKey;
        public string WhenText;
        public WhenVerdict Verdict;
        public string RawValue;
        public bool AllPatchesSkipped;
        public int SelectedKeyCount;
        public List<string> UnresolvedTokens = new List<string>();
    }

#if DEBUG
    /// <summary>Собирает технический отчёт для баг-репорта без зависимости от UI.</summary>
    public static class ScheduleDiagnosticReport
    {
        public static string Build(NpcRegistry registry, string npcName)
        {
            if (registry == null)
                return "NPC Tracker: registry is not available.";

            if (string.IsNullOrEmpty(npcName))
                return "NPC Tracker: no NPC selected.";

            var diagnostic = registry.GetDiagnostic(npcName);
            var issues = registry.GetIssues(npcName);
            var builder = new StringBuilder();

            builder.AppendLine($"NPC: {npcName}");
            builder.AppendLine($"Source: {diagnostic?.SourceMod ?? Unknown(registry, npcName)}");
            builder.AppendLine($"Source ID: {diagnostic?.SourceModId ?? "unknown"}");
            builder.AppendLine($"Active key: {Value(diagnostic?.ActiveKey)}");
            builder.AppendLine($"File: {Value(diagnostic?.FilePath)}");
            builder.AppendLine($"Patch: {(diagnostic != null && diagnostic.PatchIndex > 0 ? "#" + diagnostic.PatchIndex : "—")}");
            builder.AppendLine($"Patch key: {Value(diagnostic?.PatchKey)}");
            builder.AppendLine($"When: {Value(diagnostic?.WhenText)}");
            builder.AppendLine($"Verdict: {Verdict(diagnostic)}");
            builder.AppendLine($"All patches skipped: {(diagnostic?.AllPatchesSkipped == true ? "yes" : "no")}");
            builder.AppendLine($"Selected keys: {diagnostic?.SelectedKeyCount ?? 0}");
            builder.AppendLine($"Unresolved tokens: {Tokens(diagnostic)}");
            builder.AppendLine($"Issues: {(issues == NpcScheduleIssue.None ? "none" : issues.ToString())}");
            builder.AppendLine($"Route: {RouteState(registry, npcName)}");
            builder.AppendLine($"Last build error: {LastError(registry, npcName)}");

            // Сырая строка нужна автору мода: по ней видно, какой патч реально победил.
            if (!string.IsNullOrEmpty(diagnostic?.RawValue))
                builder.AppendLine($"Selected raw: {diagnostic.RawValue}");

            return builder.ToString().TrimEnd();
        }

        private static string Unknown(NpcRegistry registry, string npcName) =>
            registry.NpcModSource.TryGetValue(npcName, out string source) ? source : "unknown";

        private static string Verdict(ScheduleDiagnostic diagnostic) =>
            diagnostic == null ? "unknown" : diagnostic.Verdict.ToString();

        private static string Tokens(ScheduleDiagnostic diagnostic) =>
            diagnostic?.UnresolvedTokens == null || diagnostic.UnresolvedTokens.Count == 0
                ? "none"
                : string.Join(", ", diagnostic.UnresolvedTokens
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .OrderBy(token => token, StringComparer.OrdinalIgnoreCase));

        private static string RouteState(NpcRegistry registry, string npcName)
        {
            var store = registry.Store;
            var states = new List<string>(3);
            if (store.DayPaths.ContainsKey(npcName)) states.Add("day");
            if (store.TimedDayPaths.ContainsKey(npcName)) states.Add("timed");
            if (store.GlobalPaths.ContainsKey(npcName)) states.Add("global");
            return states.Count == 0 ? "missing" : string.Join("+", states);
        }

        private static string LastError(NpcRegistry registry, string npcName) =>
            registry.BuildStatus.LastErrorNpc == npcName
                ? Value(registry.BuildStatus.LastError)
                : "none";

        private static string Value(string value) =>
            string.IsNullOrWhiteSpace(value) ? "—" : value;
    }
#endif
}
