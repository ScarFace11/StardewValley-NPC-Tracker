using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewValley;

namespace NpcTrackerMod
{
    public partial class ModEntry
    {
        /// <summary>Рисует debug-граф варпов текущей локации и легенду режима.</summary>
        private void DrawWarpGraph(SpriteBatch batch)
        {
#if DEV_BUILD
            if (!_debugWarpGraph) return;

            string location = Game1.currentLocation?.Name;
            var routeTiles = GetSelectedRouteTiles(location);
            string mode = LocalizationHelper.Get(Helper.Translation,
                _debugWarpGraphRouteOnly ? "debug.legend.route" : "debug.legend.all");
            string legend = LocalizationHelper.Get(Helper.Translation, "debug.legend", new
            {
                mode,
                npc = _state.CurrentNpcName
                    ?? LocalizationHelper.Get(Helper.Translation, "debug.legend.none"),
                graph = _locationMapper.Version
            });

            WarpGraphRenderer.Draw(batch, _locationMapper, location, routeTiles,
                _debugWarpGraphRouteOnly, legend, Helper.Translation);
#endif
        }

        /// <summary>Тайлы выбранного NPC в текущей локации: подсветка его варпов.</summary>
        private HashSet<Point> GetSelectedRouteTiles(string location)
        {
            var tiles = new HashSet<Point>();
            if (string.IsNullOrEmpty(location)) return tiles;

            var names = _state.SelectedNpcNames;

            foreach (string name in names)
            {
                if (string.IsNullOrEmpty(name)) continue;
                if (_pathStore.DayPaths.TryGetValue(name, out var byLocation)
                    && byLocation.TryGetValue(location, out var dayTiles))
                    tiles.UnionWith(dayTiles.Select(t => new Point(t.X, t.Y)));
                if (_pathStore.GlobalPaths.TryGetValue(name, out var globalByLocation)
                    && globalByLocation.TryGetValue(location, out var globalTiles))
                    tiles.UnionWith(globalTiles.Select(t => new Point(t.X, t.Y)));
            }

            return tiles;
        }
    }
}
