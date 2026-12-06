using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod
{
    public partial class ModEntry
    {
        // ── Dev-телепорт ───────────────────────────────────────────────────────────

        private int _devWarpIndex;

        /// <summary>Телепортирует игрока к текущей клетке выбранного NPC.</summary>
        private void TeleportToNpc()
        {
            var npc = _registry.FindNpc(_state.CurrentNpcName);
            if (npc?.currentLocation == null)
            {
                Monitor.Log("[DevTeleport] NPC не выбран или не найден.", LogLevel.Warn);
                return;
            }

            WarpPlayer(npc.currentLocation.Name, npc.TilePoint.X, npc.TilePoint.Y);
        }

        private void TeleportToRouteStart() => TeleportToRouteEndpoint(end: false);

        private void TeleportToRouteEnd() => TeleportToRouteEndpoint(end: true);

        /// <summary>Телепортирует к следующему разрыву маршрута — точке перед варпом.</summary>
        private void TeleportToRouteWarp()
        {
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)
                || !_pathStore.Breaks.TryGetValue(npc, out var breaks)
                || breaks.Count == 0)
            {
                Monitor.Log($"[DevTeleport] У '{npc ?? "—"}' нет разрывов маршрута.", LogLevel.Warn);
                return;
            }

            int index = Math.Abs(_devWarpIndex) % breaks.Count;
            var point = breaks[index];
            WarpPlayer(point.Location, point.From.X, point.From.Y);
            Monitor.Log(
                $"[DevTeleport] warp {index + 1}/{breaks.Count}: {point.Location} " +
                $"({point.From.X},{point.From.Y}) → ({point.To.X},{point.To.Y}), noWarp={point.NoWarp}",
                LogLevel.Info);
            _devWarpIndex = (index + 1) % breaks.Count;
        }

        private void TeleportToRouteEndpoint(bool end)
        {
            if (!TryGetDevEndpoint(end, out string location, out TilePoint tile))
            {
                Monitor.Log("[DevTeleport] У выбранного NPC нет данных маршрута.", LogLevel.Warn);
                return;
            }

            WarpPlayer(location, tile.X, tile.Y);
        }

        private void WarpPlayer(string location, int x, int y)
        {
            if (string.IsNullOrEmpty(location))
            {
                Monitor.Log("[DevTeleport] Локация не определена.", LogLevel.Warn);
                return;
            }

            if (Game1.activeClickableMenu is DevMenu)
                Game1.activeClickableMenu.exitThisMenu();

            Game1.warpFarmer(location, x, y, false);
            Monitor.Log($"[DevTeleport] → {location} ({x},{y})", LogLevel.Info);
        }

        private bool TryGetDevEndpoint(bool end, out string location, out TilePoint tile)
        {
            location = null;
            tile = default;

            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)) return false;

            if (TryGetDevSteps(out var steps) && steps.Count > 0)
            {
                int time = end ? steps.Keys.Max() : steps.Keys.Min();
                var byLocation = steps[time];
                if (byLocation.Count > 0)
                {
                    var entry = end ? byLocation.Last() : byLocation.First();
                    if (entry.Value.Count > 0)
                    {
                        location = entry.Key;
                        tile = end ? entry.Value[entry.Value.Count - 1] : entry.Value[0];
                        return true;
                    }
                }
            }

            if (TryGetDevTimedPaths(out var paths) && paths.Count > 0)
            {
                int time = end ? paths.Keys.Max() : paths.Keys.Min();
                var byLocation = paths[time];
                if (byLocation.Count > 0)
                {
                    var entry = end ? byLocation.Last() : byLocation.First();
                    var ordered = entry.Value.OrderBy(p => p.X).ThenBy(p => p.Y).ToList();
                    if (ordered.Count > 0)
                    {
                        location = entry.Key;
                        tile = end ? ordered[ordered.Count - 1] : ordered[0];
                        return true;
                    }
                }
            }

            return false;
        }

        private bool TryGetDevSteps(out Dictionary<int, Dictionary<string, List<TilePoint>>> steps)
        {
            steps = null;
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)) return false;

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedSteps.TryGetValue(npc, out var variants)
                && variants.TryGetValue(_state.SelectedVariantKey, out steps))
                return true;

            return _pathStore.TimedDaySteps.TryGetValue(npc, out steps);
        }

        private bool TryGetDevTimedPaths(
            out Dictionary<int, Dictionary<string, HashSet<TilePoint>>> paths)
        {
            paths = null;
            string npc = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npc)) return false;

            if (!string.IsNullOrEmpty(_state.SelectedVariantKey)
                && _pathStore.VariantTimedPaths.TryGetValue(npc, out var variants)
                && variants.TryGetValue(_state.SelectedVariantKey, out paths))
                return true;

            return _pathStore.TimedDayPaths.TryGetValue(npc, out paths);
        }

        partial void DrawDevOverlay(SpriteBatch batch)
        {
            if (!Context.IsWorldReady || Game1.activeClickableMenu != null) return;

            const string hint = "F8 — NPC Tracker Dev";
            var font = Game1.smallFont;
            var size = font.MeasureString(hint);
            var plate = new Rectangle(8, 8, (int)size.X + 16, (int)size.Y + 10);
            batch.Draw(Game1.staminaRect, plate, new Color(20, 16, 12) * 0.78f);
            batch.DrawString(font, hint, new Vector2(plate.X + 8, plate.Y + 5), Color.White);
        }
    }
}
