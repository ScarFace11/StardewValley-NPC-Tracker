using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewValley;

namespace NpcTrackerMod.Tracking
{
    /// <summary>Оркестрирует покадровую отрисовку путей NPC. Не содержит ни данных, ни логики расписаний — только координирует вызовы.</summary>
    public class NpcTracker
    {
        private readonly ModState      _state;
        private readonly NpcRegistry   _registry;
        private readonly RouteRenderer _routeRenderer;
        private readonly TileRenderer  _tileRenderer;

        // Кеш NPC для текущего кадра — пересобирается только при явной инвалидации.
        private readonly List<NPC> _cachedNpcs = new List<NPC>();
        private bool _cachedAllLocations;
        private bool _npcCacheDirty = true;

        public NpcTracker(
            ModState      state,
            NpcRegistry   registry,
            RouteRenderer routeRenderer,
            TileRenderer  tileRenderer)
        {
            _state         = state;
            _registry      = registry;
            _routeRenderer = routeRenderer;
            _tileRenderer  = tileRenderer;
        }

        /// <summary>Сигнализирует, что список NPC нужно пересобрать при следующем кадре.</summary>
        public void InvalidateNpcCache() => _npcCacheDirty = true;

        /// <summary>Главный метод отрисовки — вызывается после мира, когда клетки рисуются поверх.</summary>
        public void DrawPaths(SpriteBatch spriteBatch, Vector2 cameraOffset)
        {
            PreparePaths();
            _tileRenderer.DrawAll(spriteBatch, cameraOffset);
        }

        /// <summary>Отмечает тайлы маршрутов; вызывается до или после мира, рисует их отдельно.</summary>
        public void PreparePaths()
        {
            bool allLocations = _state.SwitchTargetLocations || _state.SwitchGlobalNpcPath;

            // Пересобираем кеш только при явном запросе или смене режима локаций.
            if (_state.SwitchGetNpcPath || allLocations != _cachedAllLocations || _npcCacheDirty)
            {
                _cachedAllLocations = allLocations;
                _npcCacheDirty      = false;
                RebuildNpcCache(allLocations);
            }

            // Пошаговый маршрут показывает только выбранный NPC, а не всех отмеченных.
            bool stepOnlyCurrent = _state.RouteStepMode && !_state.SwitchGlobalNpcPath;
            string stepNpc = _state.StepNpc;

            foreach (var npc in _cachedNpcs)
            {
                if (!_state.SwitchTargetNPC || _state.SelectedNpcNames.Contains(npc.Name))
                {
                    if (!stepOnlyCurrent || npc.Name == stepNpc)
                        _routeRenderer.DrawRoute(npc);

                    _routeRenderer.DrawPositionTile(npc);
                }
            }

            _state.SwitchGetNpcPath = false;
        }

        /// <summary>Рисует уже отмеченные клетки и стрелки — до мира для слоя «как пол».</summary>
        public void DrawTiles(SpriteBatch spriteBatch, Vector2 cameraOffset) =>
            _tileRenderer.DrawAll(spriteBatch, cameraOffset);

        /// <summary>Пересобирает список NPC для отрисовки без LINQ-аллокаций. В обычном режиме — только NPC текущей локации.</summary>
        private void RebuildNpcCache(bool allLocations)
        {
            _cachedNpcs.Clear();
            var tracked = _registry.TotalNpcList;

            if (allLocations)
            {
                // Мир мог не догрузиться: пустой кеш лучше падения кадра.
                if (Game1.locations == null) return;

                foreach (var loc in Game1.locations)
                {
                    if (loc?.characters == null) continue;
                    foreach (var npc in loc.characters)
                    {
                        if (npc != null && !string.IsNullOrWhiteSpace(npc.Name)
                            && tracked.Contains(npc.Name))
                            _cachedNpcs.Add(npc);
                    }
                }
            }
            else
            {
                var chars = Game1.currentLocation?.characters;
                if (chars == null) return;
                foreach (var npc in chars)
                {
                    if (npc != null && !string.IsNullOrWhiteSpace(npc.Name)
                        && tracked.Contains(npc.Name))
                        _cachedNpcs.Add(npc);
                }
            }
        }
    }
}
