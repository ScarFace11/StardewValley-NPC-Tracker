using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Monsters;

namespace NpcTrackerMod
{
    public partial class ModEntry
    {
        // Питомцы, лошади и монстры не в TotalNpcList: в таблице источников у них своя подпись.
        private string SourceLabelFor(NPC npc)
        {
            if (_registry.NpcModSource.TryGetValue(npc.Name, out string mod)) return mod;

            if (npc is Pet) return Helper.Translation.Get("dev.source.pet").ToString();
            if (npc is Horse) return Helper.Translation.Get("dev.source.horse").ToString();
            if (npc is Monster) return Helper.Translation.Get("dev.source.monster").ToString();
            return "—";
        }

        /// <summary>Полная статистика источников: NPC, годные портреты и буквы-заглушки.</summary>
        private List<(string Source, int Total, int Portraits, int Fallbacks)> BuildSourceStats()
        {
            var rows = new Dictionary<string, (int Total, int Portraits, int Fallbacks)>(
                StringComparer.OrdinalIgnoreCase);
            var seen = new HashSet<string>(StringComparer.Ordinal);

            if (_registry.GameNpcs != null)
            {
                foreach (var npc in _registry.GameNpcs)
                {
                    if (npc == null || string.IsNullOrEmpty(npc.Name) || !seen.Add(npc.Name))
                        continue;

                    string source = SourceLabelFor(npc);
                    rows.TryGetValue(source, out var stat);

                    bool hasPortrait = PortraitDraw.GetFallbackReason(npc.Portrait) == null;
                    rows[source] = (
                        stat.Total + 1,
                        stat.Portraits + (hasPortrait ? 1 : 0),
                        stat.Fallbacks + (hasPortrait ? 0 : 1));
                }
            }

            return rows
                .Select(kvp => (
                    Source: kvp.Key,
                    Total: kvp.Value.Total,
                    Portraits: kvp.Value.Portraits,
                    Fallbacks: kvp.Value.Fallbacks))
                .OrderByDescending(row => row.Total)
                .ThenBy(row => row.Source, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>Пишет в лог полную таблицу источников и портретов.</summary>
        private void LogSourceDiagnostics()
        {
            var rows = BuildSourceStats();
            Monitor.Log($"[DevSources] sources={rows.Count}", LogLevel.Info);

            foreach (var row in rows)
            {
                Monitor.Log(
                    $"[DevSources] {row.Source}: total={row.Total}, portraits={row.Portraits}, fallbacks={row.Fallbacks}",
                    LogLevel.Info);
            }
        }

        /// <summary>Пишет в лог портретный статус всех NPC — по нему видно, кто получил букву и почему.</summary>
        private void LogPortraitDiagnostics()
        {
            if (_registry.GameNpcs == null)
            {
                Monitor.Log("[PortraitDiag] NPC list is not ready.", LogLevel.Info);
                return;
            }

            var seen = new HashSet<string>();
            foreach (var npc in _registry.GameNpcs
                         .Where(n => n != null && !string.IsNullOrEmpty(n.Name))
                         .OrderBy(n => n.Name, StringComparer.Ordinal))
            {
                if (!seen.Add(npc.Name)) continue;

                string source = SourceLabelFor(npc);
                string reason = PortraitDraw.GetFallbackReason(npc.Portrait) ?? "ok";
                Monitor.Log($"[PortraitDiag] {npc.Name} | source={source} | {reason}",
                    LogLevel.Info);
            }
        }

        /// <summary>Пишет в лог выбранный маршрут: пути, тайминговые срезы и упорядоченные шаги.</summary>
        private void LogDevRoute()
        {
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc))
            {
                Monitor.Log("[DevRoute] NPC is not selected.", LogLevel.Warn);
                return;
            }

            var text = new StringBuilder();
            text.AppendLine($"[DevRoute] npc={npc} location={Game1.currentLocation?.Name ?? "—"}");
            text.AppendLine($"  mode={(_state.SwitchGlobalNpcPath ? "file" : "day")} " +
                            $"targets={(_state.SwitchTargetLocations ? "all" : "current")} " +
                            $"step={_state.RouteStepIndex + 1}/{_state.RouteStepTotal} " +
                            $"time={RouteRenderer.FormatTime(_state.RouteStepTime)} " +
                            $"variant={_state.SelectedVariantKey ?? "—"}");

            AppendPaths(text, "day", _pathStore.DayPaths.TryGetValue(npc, out var day) ? day : null);
            AppendTimedPaths(text, "timed",
                _pathStore.TimedDayPaths.TryGetValue(npc, out var timed) ? timed : null);
            AppendSteps(text, "day-step",
                _pathStore.TimedDaySteps.TryGetValue(npc, out var steps) ? steps : null);
            AppendPaths(text, "global",
                _pathStore.GlobalPaths.TryGetValue(npc, out var global) ? global : null);

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedPaths.TryGetValue(npc, out var variants)
                && variants.TryGetValue(_state.SelectedVariantKey, out var variantPaths))
            {
                AppendTimedPaths(text, "variant", variantPaths);
            }

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedSteps.TryGetValue(npc, out var variantSteps)
                && variantSteps.TryGetValue(_state.SelectedVariantKey, out var variantStepMap))
            {
                AppendSteps(text, "variant-step", variantStepMap);
            }

            Monitor.Log(text.ToString(), LogLevel.Info);
        }

        private static void AppendPaths(StringBuilder text, string label,
            Dictionary<string, HashSet<TilePoint>> paths)
        {
            if (paths == null) return;

            foreach (var kvp in paths.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
                text.AppendLine($"  {label} {kvp.Key}: {kvp.Value.Count} tiles");
        }

        private static void AppendTimedPaths(StringBuilder text, string label,
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> paths)
        {
            if (paths == null) return;

            foreach (var time in paths.OrderBy(kvp => kvp.Key))
            foreach (var location in time.Value.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
                text.AppendLine($"  {label} {time.Key} {location.Key}: {location.Value.Count} tiles");
        }

        private static void AppendSteps(StringBuilder text, string label,
            Dictionary<int, Dictionary<string, List<TilePoint>>> steps)
        {
            if (steps == null) return;

            foreach (var time in steps.OrderBy(kvp => kvp.Key))
            foreach (var location in time.Value.OrderBy(kvp => kvp.Key, StringComparer.Ordinal))
            {
                string tiles = string.Join(" ", location.Value.Select(tile => $"{tile.X},{tile.Y}"));
                text.AppendLine($"  {label} {time.Key} {location.Key}: [{tiles}]");
            }
        }

        /// <summary>Пишет в лог сводку снимка, который уйдёт фарм-хэндам.</summary>
        private void LogDevSnapshot()
        {
            var snapshot = RouteSnapshot.Capture(_pathStore, _registry);
            Monitor.Log(
                $"[DevSnapshot] version={snapshot.Version} npcs={snapshot.TotalNpcList.Count} " +
                $"dayPaths={snapshot.DayPaths.Count} timed={snapshot.TimedDayPaths.Count} " +
                $"daySteps={snapshot.TimedDaySteps.Count} variantPaths={snapshot.VariantTimedPaths.Count} " +
                $"variantSteps={snapshot.VariantTimedSteps.Count}",
                LogLevel.Info);
        }
    }
}
