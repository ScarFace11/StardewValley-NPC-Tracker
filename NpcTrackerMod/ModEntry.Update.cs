using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using Microsoft.Xna.Framework;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Scheduling;
using NpcTrackerMod.Tracking;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewModdingAPI.Utilities;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.Monsters;

namespace NpcTrackerMod
{
    /// <summary>Тик обновления: проверка режимов, навигатор шагов и построение выбранного варианта.</summary>
    public partial class ModEntry : Mod
    {
        private void OnUpdateTicked(object sender, UpdateTickedEventArgs e)
        {
            if (!_dayActive) return;

            bool worldScreen = Context.ScreenId == 0;

            // Фолбэк для фарм-хэндов: локальное построение, если снапшот хоста не пришёл.
            if (worldScreen) _routeSync.Tick();

            // Режимы включаются позже старта дня: достраиваем маршруты под новый набор NPC.
            if (_state.EnableDisplay != _state.LastEnableDisplay)
            {
                _state.LastEnableDisplay = _state.EnableDisplay;
                if (_state.EnableDisplay) QueueRoutesForNeededNpcs();
            }

            if (_state.SwitchGlobalNpcPath != _state.LastGlobalMode)
            {
                _state.LastGlobalMode = _state.SwitchGlobalNpcPath;
                QueueRoutesForNeededNpcs();
            }

            if (_state.SwitchTargetLocations != _state.LastAllLocations)
            {
                _state.LastAllLocations = _state.SwitchTargetLocations;
                QueueRoutesForNeededNpcs();
            }

            if (worldScreen)
            {
                if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;

                // Отложенное построение маршрутов: небольшой бюджет на тик вместо фриза на старте дня.
                ProcessRouteBuildQueue();

                if (e.IsMultipleOf(600)) LogPerf();
            }

            // Навигатор шагов живёт на данных, а не на отрисовке: при выключенном отображении рендерер не работает.
            if (_state.RouteStepMode && !_state.SwitchGlobalNpcPath && _state.SwitchTargetNPC
                && !string.IsNullOrEmpty(_state.CurrentNpcName))
                RouteStepInfo.Refresh(_pathStore, _state, _state.CurrentNpcName);

            // Обработка запроса на построение маршрута выбранного варианта расписания.
            if (_state.SwitchBuildVariant)
            {
                _state.SwitchBuildVariant = false;
                BuildSelectedVariantRoute();
            }

            // Остальное — только каждые 60 тиков (~1 сек).
            if (!e.IsMultipleOf(60)) return;
            if (!_state.EnableDisplay || _state.SwitchGlobalNpcPath || _state.SwitchTargetLocations) return;

            int npcCount = Game1.player.currentLocation.characters.Count();
            if (npcCount == _state.NpcCount) return;

            _tileRenderer.Clear();
            _state.SwitchGetNpcPath = true;
            _state.NpcCount = npcCount;
            _tracker.InvalidateNpcCache();

            RefreshCurrentNpcList(_state);

            // Появившиеся NPC получают маршрут без повторного прохода по всем остальным.
            QueueRoutesForNeededNpcs();
            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }

        /// <summary>Строит тайминговые пути для текущего SelectedVariantKey и выбранного NPC. Вызывается из OnUpdateTicked при SwitchBuildVariant == true.</summary>
        private void BuildSelectedVariantRoute()
        {
            if (string.IsNullOrEmpty(_state.SelectedVariantKey)) return;

            var npc = _registry.GameNpcs?.FirstOrDefault(
                n => n?.Name == _state.CurrentNpcName);

            if (npc == null)
            {
                Monitor.Log(
                    $"[BuildVariantRoute] NPC '{_state.CurrentNpcName}' не найден.",
                    LogLevel.Warn);
                return;
            }

            try
            {
                _scheduleProcessor.BuildVariantTimedRoute(npc, _state.SelectedVariantKey);
                _tileRenderer.Clear();
                _state.RouteStepIndex = 0;
                _state.SwitchGetNpcPath = true;
            }
            catch (Exception ex)
            {
                Monitor.Log(
                    $"Ошибка построения варианта '{_state.SelectedVariantKey}' для {npc.Name}: {ex.Message}",
                    LogLevel.Error);
            }
        }
    }
}
