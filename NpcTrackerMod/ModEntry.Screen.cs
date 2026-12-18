using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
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
        /// <summary>Выбирает NPC с карты или забирает клик у легенды; false — клик остаётся ванильной карте.</summary>
        private bool TryHandleMapSelection(SButton button)
        {
            if (button != SButton.MouseLeft) return false;
            if (!_config.ShowMapRoutes || GetVisibleMapPage() == null) return false;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (_worldMapRouteRenderer.PanelBounds.Contains(mouse))
            {
                HandleMapPanelClick(mouse);

                // Иначе MapPage переключит вкладку GameMenu и откроет инвентарь.
                Helper.Input.Suppress(button);
                return true;
            }

            _mapPanelSearchFocused = false;
            if (!_state.EnableDisplay) return false;
            if (!_worldMapRouteRenderer.TryGetOwnersAt(mouse.X, mouse.Y, out var names))
                return false;

            SelectNpcsOnMap(names);
            Helper.Input.Suppress(button);
            Game1.playSound("smallSelect");
            return true;
        }

        /// <summary>Клик выбирает всех NPC маркера; повторный по той же группе снимает выбор.</summary>
        private void SelectNpcsOnMap(List<string> names)
        {
            if (names == null || names.Count == 0) return;

            var targets = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            foreach (string name in names)
            {
                string canonical = _registry.CanonicalName(name);
                if (string.IsNullOrEmpty(canonical) || !seen.Add(canonical)) continue;

                targets.Add(canonical);
            }
            if (targets.Count == 0) return;

            if (targets.Count == _state.SelectedNpcNames.Count
                && targets.All(_state.SelectedNpcNames.Contains))
            {
                _state.ClearSelectedNpcs();
                _state.CurrentNpcName = null;
                _state.StepNpcName = null;
            }
            else
            {
                _state.ReplaceSelectedNpcs(targets);
                _state.CurrentNpcName = targets[0];
                _state.StepNpcName = targets[0];
            }

            _state.NotifySelectedNpcNamesChanged();
            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            NpcSelection.ResetStepTrackingIfEmpty(_state, _state.SelectedNpcNames.Count);
            _state.CurrentNpcName = NpcSelection.ResolveCurrentAfterRemoval(
                _state.SelectedNpcNames, _state.CurrentNpcName);
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Карта может быть отдельным меню или вкладкой GameMenu.</summary>
        private static MapPage GetVisibleMapPage()
        {
            if (Game1.activeClickableMenu is MapPage page) return page;

            if (Game1.activeClickableMenu is GameMenu gameMenu
                && gameMenu.currentTab == GameMenu.mapTab)
                return gameMenu.GetCurrentPage() as MapPage;

            return null;
        }

        private void OpenMenu()
        {
            _reopenMenuAfterInspector = false;

            // Список NPC мог устареть, пока меню было закрыто.
            RefreshCurrentNpcList(_state);

            Game1.activeClickableMenu = new TrackingMenu(
                Monitor, _state, _registry, _tileRenderer, _config,
                () => Helper.WriteConfig(_config),
                ResetNpcSelection,
                Helper.Translation,
                () => _routeSync?.State ?? RouteSyncState.Singleplayer,
                npcName => OpenInspectorForNpc(npcName),
                RequestRoutesForStepNpc);
        }

        /// <summary>Обновляет список NPC текущей локации для экрана игрока.</summary>
        private void RefreshCurrentNpcList(ModState state)
        {
            state.CurrentNpcList.Clear();

            var characters = Game1.currentLocation?.characters;
            if (characters == null || characters.Count == 0)
            {
                state.CurrentNpcName = state.SwitchTargetNPC
                    ? state.SelectedNpcNames.FirstOrDefault()
                    : null;
                return;
            }

            var inLocation = new HashSet<string>(StringComparer.Ordinal);
            foreach (var npc in characters)
            {
                if (npc?.Name != null) inLocation.Add(_registry.CanonicalName(npc.Name));
            }

            foreach (var villager in _registry.Villagers)
            {
                if (inLocation.Contains(villager.Name)) state.CurrentNpcList.Add(villager.Name);
            }
            state.CurrentNpcList.Sort(StringComparer.Ordinal);

            // CurrentNpcName — только реально выбранный NPC, а не первый житель локации.
            if (!state.SwitchTargetNPC || state.SelectedNpcNames.Count == 0)
                state.CurrentNpcName = null;
            else if (string.IsNullOrEmpty(state.CurrentNpcName)
                || !state.SelectedNpcNames.Contains(state.CurrentNpcName))
                state.CurrentNpcName = state.SelectedNpcNames.FirstOrDefault();
        }

        /// <summary>Сбрасывает флаги дня экрана, не трогая выбор игрока.</summary>
        private static void ResetScreenState(ModState state)
        {
            state.SelectedVariantKey = null;
            state.SwitchBuildVariant = false;
            state.SwitchGetNpcPath = true;
            state.NpcPreviousPositions.Clear();
            state.LastGlobalMode = state.SwitchGlobalNpcPath;
            state.LastAllLocations = state.SwitchTargetLocations;
            state.QuietToday = false;
        }

        /// <summary>Сбрасывает экран при загрузке сохранения, включая выбор из прошлого мира.</summary>
        private static void ResetScreenStateForSave(ModState state)
        {
            ResetScreenState(state);
            state.ClearSelectedNpcs();
            state.NotifySelectedNpcNamesChanged();
            state.CurrentNpcName = null;
            state.CurrentNpcList.Clear();
            state.SwitchTargetNPC = false;
            state.NpcSelected = 0;
            state.PreviousLocationName = null;
            state.NpcCount = 0;
            NpcSelection.ResetStepTracking(state);
            state.LocationSet = false;
            state.RealMillisecondsPerGameMinute = NpcTravelTime.RealMillisecondsPerGameMinute;
        }

        /// <summary>Общий сброс выбора NPC: меню и панель карты меняют выбор только через него.</summary>
        private void ResetNpcSelection()
        {
            _state.ClearSelectedNpcs();
            _state.NotifySelectedNpcNamesChanged();
            NpcSelection.ResetStepTracking(_state);
            _state.CurrentNpcName = null;
            _state.SwitchTargetNPC = false;
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Перечитывает config.json и применяет значения без перезапуска игры.</summary>
        private void ReloadConfigCommand(string command, string[] args)
        {
            string path = Path.Combine(Helper.DirectoryPath, "config.json");
            if (!File.Exists(path))
            {
                Monitor.Log("config.json нет: настройки прежние.", LogLevel.Warn);
                return;
            }

            // ReadConfig на битом JSON молча возвращает значения по умолчанию — сначала проверяем синтаксис.
            string json;
            try
            {
                json = File.ReadAllText(path);
            }
            catch (Exception ex)
            {
                Monitor.Log($"config.json не прочитан, настройки прежние: {ex.Message}", LogLevel.Warn);
                return;
            }

            if (!ConfigReload.IsJsonObject(json))
            {
                Monitor.Log("config.json не JSON-объект, настройки прежние.", LogLevel.Warn);
                return;
            }

            // Читаем тем же терпимым способом, что и при запуске: одно неверное поле не отменяет остальные.
            if (!ConfigRead.TryDeserialize(json, out ModConfig fresh, out int skipped))
            {
                Monitor.Log("config.json не разобран, настройки прежние.", LogLevel.Warn);
                return;
            }

            if (skipped > 0)
                Monitor.Log($"config.json: полей с неверным типом пропущено — {skipped}.", LogLevel.Warn);

            string stylesBefore = RouteStyleSignature(_config);
            int changed = ConfigReload.Apply(_config, fresh);

            // Те же шаги, что в Entry: порог сводится к шагу, тексты и лог читают конфиг.
            _config.DepartureAlertMinutes = ModConfig.NearestAlertMinutes(_config.DepartureAlertMinutes);
            LogFixedAlertMinutes(_config);
            DisplayText.ShowTechnicalNames = _config.ShowTechnicalNames;
#if DEBUG
            LogSettings.Verbose = _config.PerfDiagnostics;
#endif

            // Оформление живёт в кешах по версии: без смены подписи они не заметили бы новое.
            if (RouteStyleSignature(_config) != stylesBefore) _config.NotifyRouteStylesChanged();

            RefreshAllScreens();
            Monitor.Log(changed == 0
                ? "config.json перечитан: значений не изменилось."
                : $"config.json перечитан: изменено полей — {changed}.",
                LogLevel.Info);
        }

        // Сравнение оформления по содержимому: словарь после перечитки новый, но может быть тем же.
        private static string RouteStyleSignature(ModConfig config)
        {
            if (config?.NpcRouteStyles == null) return string.Empty;

            var pairs = new List<string>(config.NpcRouteStyles.Count);
            foreach (var pair in config.NpcRouteStyles)
                pairs.Add(KeyText.Format(pair.Key) + "=" + KeyText.Format(pair.Value));
            pairs.Sort(StringComparer.Ordinal);
            return string.Join("|", pairs);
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
            var location = Game1.currentLocation;
            if (location == null)
            {
                Monitor.Log("Не удалось прочитать варпы: текущая локация ещё не загружена.", LogLevel.Warn);
                return;
            }

            Monitor.Log($"Варпы локации «{location.Name}»:", LogLevel.Info);
            foreach (var w in location.warps)
                Monitor.Log($"варп X={w.X}, Y={w.Y} → {w.TargetName}", LogLevel.Debug);
            foreach (var d in location.doors.Pairs)
                Monitor.Log($"дверь X={d.Key.X}, Y={d.Key.Y} → {d.Value}", LogLevel.Debug);
        }

        private List<(string NpcName, string TimeInfo)> GetTileOwners(Point tile) =>
            _tileRenderer.TileOwners.TryGetValue(tile, out var owners)
                ? owners
                : new List<(string NpcName, string TimeInfo)>();

        /// <summary>Переключает NPC в множестве выбранных и обновляет состояние для перерисовки.</summary>
        private void ToggleNpc(string npcName)
        {
            var aliases = _state.SelectedNpcNames
                .Where(name => _registry.SameVillager(name, npcName)).ToList();
            if (aliases.Count > 0)
                foreach (string alias in aliases)
                    _state.RemoveSelectedNpc(alias);
            else
            {
                _state.AddSelectedNpc(npcName);
                _state.CurrentNpcName = npcName;
                _state.StepNpcName = npcName;
            }

            _state.NotifySelectedNpcNamesChanged();
            _state.SwitchTargetNPC = _state.SelectedNpcNames.Count > 0;
            NpcSelection.ResetStepTrackingIfEmpty(_state, _state.SelectedNpcNames.Count);
            _state.CurrentNpcName = NpcSelection.ResolveCurrentAfterRemoval(
                _state.SelectedNpcNames, _state.CurrentNpcName);
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;

            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Выделяет всех NPC, которые проходят через тайл в текущем отображаемом маршруте.</summary>
        private void SelectNpcsOnTile(Point tile)
        {
            // В пошаговом режиме на экране один маршрут: клик не должен снимать выбор и гасить его.
            if (_state.RouteStepMode) return;

            if (!_tileRenderer.TileOwners.TryGetValue(tile, out var owners)
                || owners.Count == 0) return;

            // Источник — только нарисованные владельцы: DayPaths/GlobalPaths шире видимого режима.
            var names = new HashSet<string>(StringComparer.Ordinal);
            string current = null;

            foreach (var owner in owners)
            {
                if (string.IsNullOrEmpty(owner.NpcName)) continue;
                string canonical = _registry.CanonicalName(owner.NpcName);
                names.Add(canonical);
                if (current == null) current = canonical;
            }

            if (names.Count == 0) return;
            current ??= names.FirstOrDefault();

            if (names.SetEquals(_state.SelectedNpcNames))
            {
                ResetNpcSelection();
                return;
            }

            // Новый клик по пути задаёт новую группу, а не дополняет старый выбор.
            _state.ReplaceSelectedNpcs(names);
            _state.NotifySelectedNpcNamesChanged();

            _state.CurrentNpcName = current;
            _state.StepNpcName = current;
            _state.SwitchTargetNPC = true;
            _state.SelectedVariantKey = null;
            _state.SwitchBuildVariant = false;
            _tileRenderer.Clear();
            _state.CurrentNpcList.Clear();
            _state.SwitchGetNpcPath = true;
        }

        /// <summary>Инспектор тайла по правому клику в списке NPC: его текущая клетка и все владельцы этой клетки.</summary>
        private void OpenInspectorForNpc(string npcName, bool reopenMenu = true)
        {
            if (string.IsNullOrEmpty(npcName)) return;

            var npc = _registry.FindNpc(npcName);
            if (npc?.currentLocation == null) return;

            var tile = new Point(npc.TilePoint.X, npc.TilePoint.Y);
            _reopenMenuAfterInspector = reopenMenu;

            // На клетке может не быть маршрута (NPC ещё не сдвинулся) — тогда карточка одна.
            if (!_tileRenderer.TileOwners.TryGetValue(tile, out var owners) || owners.Count == 0)
                owners = new List<(string NpcName, string TimeInfo)> { (npcName, null) };

            Game1.activeClickableMenu = new TileInspectMenu(
                Monitor, _state, _registry, tile, owners, _registry.GameNpcs, Helper.Translation,
                ToggleNpc,
                locationName: npc.currentLocation.Name,
                onOpenInMenu: OpenInspectorNpcInMenu,
                onOpenSteps: OpenInspectorNpcInSteps,
                        useGameFaces: _config.ShowGameFaces,
                        refreshOwners: GetTileOwners,
                        routeColor: _config.RouteColor,
                        pinnedNpc: npcName,
                        config: _config,
                        saveConfig: () => Helper.WriteConfig(_config),
                        onRouteStyleChanged: () =>
                        {
                            // Цвет и скрытие видны сразу: старые клетки без очистки не перекрасятся.
                            _tileRenderer.Clear();
                            _state.SwitchGetNpcPath = true;
                        },
                        onResetSelection: ResetNpcSelection);

            Game1.playSound("smallSelect");
        }

        /// <summary>Закрывает инспектор и открывает главное меню с выбранным NPC. Вызывается из TileInspectMenu кнопкой «Меню».</summary>
        private void OpenInspectorNpcInMenu(string npcName)
        {
            _reopenMenuAfterInspector = false;

            // Кнопка «Меню» только открывает меню: NPC не должен становиться выбранным, а тайлы остаются.
            _state.CurrentNpcList.Clear();

            Game1.activeClickableMenu?.exitThisMenu();
            OpenMenu();
        }

        /// <summary>Инспектор → «Шаги»: меню на «Маршрутах» с пошаговым просмотром этого NPC.</summary>
        private void OpenInspectorNpcInSteps(string npcName)
        {
            if (string.IsNullOrEmpty(npcName)) return;

            _reopenMenuAfterInspector = false;

            // Без выбора NPC не удержится в StepNpc: резолвер берёт только выбранных.
            if (!_state.SelectedNpcNames.Contains(npcName)) ToggleNpc(npcName);

            _state.StepNpcName = npcName;
            _state.RouteStepMode = true;
            _state.SwitchTargetNPC = true;
            _state.SwitchGlobalNpcPath = false;
            // Старт с шага, который идёт сейчас, а не с начала маршрута.
            _state.RouteStepSnapToTime = true;

            // Шаги для этого NPC могли не строиться, пока он не был выбран.
            RequestRoutesForStepNpc();

            _tileRenderer.Clear();
            // Новый шаг рисуется заново: без флага очищенные тайлы не вернутся.
            _state.SwitchGetNpcPath = true;
            _state.CurrentNpcList.Clear();

            _config.LastActiveTab = TrackingMenu.TabRoutes;
            Game1.activeClickableMenu?.exitThisMenu();
            OpenMenu();
        }

        /// <summary>Инспектор, открытый из списка NPC, по закрытию возвращает в меню на ту же вкладку.</summary>
        private void ReopenMenuAfterInspector()
        {
            if (!_reopenMenuAfterInspector || Game1.activeClickableMenu != null) return;

            // Выставляем до OpenMenu: сам метод тоже сбрасывает флаг.
            _reopenMenuAfterInspector = false;
            if (!Context.IsWorldReady || Game1.CurrentEvent != null) return;

            OpenMenu();
        }

        private void PopulateModSources()
        {
            _registry.NpcModSource.Clear();
            foreach (string name in _registry.TotalNpcList)
            {
                bool known = _registry.GameNpcs == null || _registry.FindNpc(name) != null;
                bool custom = _scheduleLoader.NpcModNames.TryGetValue(name, out string mod);
                _scheduleLoader.NpcModIds.TryGetValue(name, out string modId);

                string id = custom ? modId : known ? "vanilla" : "unknown";
                string display = custom
                    ? mod
                    : Helper.Translation.Get(known ? "source.vanilla" : "source.unknown").ToString();

                _registry.NpcModIds[name] = id;
                _registry.NpcModSource[name] = DisplayText.Source(id, display, Helper.Translation);
            }

            _registry.NotifyModSourcesChanged();
        }

        private void ClearDay()
        {
            // Экранные кеши и флаги дня чистим у каждого игрока сплитскрина.
            foreach (var pair in _runtimes.GetActiveValues())
            {
                var runtime = pair.Value;
                if (runtime == null) continue;

                runtime.Tiles.Clear();

                var state = runtime.State;
                state.NpcPreviousPositions.Clear();
                    state.SwitchGetNpcPath = false;
                state.NpcCount = 0;
                state.NpcRosterHash = 0;
                state.RouteStepIndex = 0;
                state.RouteStepTime = 0;
                state.RouteStepTotal = 0;
                state.RouteStepScheduleKey = null;
                state.RouteStepNpcName = null;
                state.RouteStepSnapToTime = false;
                state.CurrentNpcList.Clear();
                state.CurrentNpcName = state.SelectedNpcNames.FirstOrDefault();

                // Сбрасываем выбранный вариант — данные варианта будут перестроены в новый день.
                state.SelectedVariantKey = null;
                state.SwitchBuildVariant = false;

                // Текущие режимы запоминаем, чтобы отловить их смену позже.
                state.LastGlobalMode = state.SwitchGlobalNpcPath;
                state.LastAllLocations = state.SwitchTargetLocations;
            }

            _registry.ClearDay();
            _pathStore.ClearDay();

            _routeBuildQueue.Clear();
            _dayRoutesQueued.Clear();
            _routeCacheSaved = false;
            _localFallbackBuild = false;

            // Глобальные маршруты переживают смену дня: их состав зависит от расписаний, а не от даты.
            // Сбрасывает их только загрузка сохранения (OnSaveLoaded) или смена When-условий у NPC.
            _routeBuildRunning = false;
            _routeBuildOnCompleted = null;
            _routeBuildPauseTicks = 0;
            _broadcastAfterRoutePreload = false;
            _lastTransfer = null;
        }
    }
}
