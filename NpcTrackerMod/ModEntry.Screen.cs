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
    /// <summary>Экранные данные: список NPC локации, сброс экрана и callbacks меню.</summary>
    public partial class ModEntry : Mod
    {
        private void OpenMenu()
        {
            // Список NPC мог устареть, пока меню было закрыто.
            RefreshCurrentNpcList(_state);

            Game1.activeClickableMenu = new TrackingMenu(
                Monitor, _state, _registry, _tileRenderer, _config,
                () => Helper.WriteConfig(_config),
                Helper.Translation,
                () => _routeSync?.State ?? RouteSyncState.Singleplayer,
                OpenInspectorForNpc);
        }

        /// <summary>Обновляет список NPC текущей локации для экрана игрока.</summary>
        private void RefreshCurrentNpcList(ModState state)
        {
            state.CurrentNpcList.Clear();

            var characters = Game1.currentLocation?.characters;
            if (characters == null || characters.Count == 0)
            {
                state.CurrentNpcName = null;
                return;
            }

            var inLocation = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in characters)
            {
                if (npc?.Name != null) inLocation.Add(npc.Name);
            }

            foreach (string name in _registry.TotalNpcList)
            {
                if (inLocation.Contains(name)) state.CurrentNpcList.Add(name);
            }
            state.CurrentNpcList.Sort(StringComparer.Ordinal);

            if (state.CurrentNpcName == null || !state.CurrentNpcList.Contains(state.CurrentNpcName))
                state.CurrentNpcName = state.CurrentNpcList.Count > 0 ? state.CurrentNpcList[0] : null;
        }

        /// <summary>Сбрасывает флаги дня экрана, не трогая выбор игрока.</summary>
        private static void ResetScreenState(ModState state)
        {
            state.SelectedVariantKey = null;
            state.SwitchBuildVariant = false;
            state.SwitchGetNpcPath = true;
            state.NpcPreviousPositions.Clear();
            state.LastEnableDisplay = state.EnableDisplay;
            state.LastGlobalMode = state.SwitchGlobalNpcPath;
            state.LastAllLocations = state.SwitchTargetLocations;
        }

        /// <summary>Сбрасывает кеши всех экранов после общего изменения маршрутов.</summary>
        private void RefreshAllScreens()
        {
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.State.SwitchGetNpcPath = true;
                runtime.Tracker.InvalidateNpcCache();
                RefreshCurrentNpcList(runtime.State);
            }
        }

        private void LogCurrentLocationWarps()
        {
            Monitor.Log(Game1.currentLocation.Name, LogLevel.Info);
            foreach (var w in Game1.currentLocation.warps)
                Monitor.Log($" warp: X={w.X} Y={w.Y} → {w.TargetName}", LogLevel.Debug);
            foreach (var d in Game1.currentLocation.doors.Pairs)
                Monitor.Log($" door: {d}", LogLevel.Debug);
        }

        /// <summary>Переключает NPC в множестве выбранных и обновляет состояние для перерисовки.</summary>
        private void ToggleNpc(string npcName)
        {
            if (_state.SelectedNpcNames.Contains(npcName))
                _state.SelectedNpcNames.Remove(npcName);
            else
            {
                _state.SelectedNpcNames.Add(npcName);
                _state.CurrentNpcName = npcName;
            }

            _state.SwitchTargetNPC  = _state.SelectedNpcNames.Count > 0;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Инспектор тайла по правому клику в списке NPC: его текущая клетка и все владельцы этой клетки.</summary>
        private void OpenInspectorForNpc(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return;

            var npc = _registry.GameNpcs?.FirstOrDefault(n => n?.Name == npcName);
            if (npc?.currentLocation == null) return;

            var tile = new Point(npc.TilePoint.X, npc.TilePoint.Y);

            // На клетке может не быть маршрута (NPC ещё не сдвинулся) — тогда карточка одна.
            if (!_tileRenderer.TileOwners.TryGetValue(tile, out var owners) || owners.Count == 0)
                owners = new List<(string NpcName, string TimeInfo)> { (npcName, null) };

            Game1.activeClickableMenu = new TileInspectMenu(
                Monitor, _state, _registry, tile, owners, _registry.GameNpcs, Helper.Translation,
                ToggleNpc,
                locationName: npc.currentLocation.Name,
                onOpenInMenu: OpenInspectorNpcInMenu,
                showMapPreview: _config.ShowMapPreview);

            Game1.playSound("smallSelect");
        }

        /// <summary>Закрывает инспектор и открывает главное меню с выбранным NPC. Вызывается из TileInspectMenu кнопкой «Меню».</summary>
        private void OpenInspectorNpcInMenu(string npcName)
        {
            if (!_state.SelectedNpcNames.Contains(npcName))
            {
                _state.SelectedNpcNames.Add(npcName);
                _state.CurrentNpcName = npcName;
            }

            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;

            Game1.activeClickableMenu?.exitThisMenu();
            OpenMenu();
        }

        private void PopulateModSources()
        {
            _registry.NpcModSource.Clear();
            foreach (string name in _registry.TotalNpcList)
            {
                _registry.NpcModSource[name] = _scheduleLoader.NpcModNames.TryGetValue(name, out string mod)
                    ? mod
                    : Helper.Translation.Get("source.vanilla").ToString();
            }
        }

        private void ClearDay()
        {
            // Экранные кеши и флаги дня чистим у каждого игрока сплитскрина.
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();
                runtime.Tiles.NpcPositionColors.Clear();

                var state = runtime.State;
                state.NpcPreviousPositions.Clear();
                state.SwitchGetNpcPath = false;
                state.NpcCount = 0;
                state.RouteStepIndex = 0;
                state.RouteStepTime = 0;
                state.RouteStepTotal = 0;
                state.RouteStepScheduleKey = null;
                state.CurrentNpcList.Clear();
                state.CurrentNpcName = null;

                // Сбрасываем выбранный вариант — данные варианта будут перестроены в новый день.
                state.SelectedVariantKey = null;
                state.SwitchBuildVariant = false;

                // Текущие режимы запоминаем, чтобы отловить их включение позже.
                state.LastEnableDisplay = state.EnableDisplay;
                state.LastGlobalMode = state.SwitchGlobalNpcPath;
                state.LastAllLocations = state.SwitchTargetLocations;
            }

            _registry.ClearDay();
            _pathStore.ClearDay();

            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();

            // Глобальные маршруты переживают смену дня: их состав зависит от расписаний, а не от даты.
            // Сбрасывает их только загрузка сохранения (OnSaveLoaded) или смена When-условий у NPC.
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _lastTransfer = null;
        }
    }
}
