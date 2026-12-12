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
            // Возврат из инспектора работает и тогда, когда день ещё не активен.
            ReopenMenuAfterInspector();
            UpdateMapSearchFocus();

            if (!Context.IsWorldReady) return;
            if (!_dayActive) return;

            UpdateGameClockRate();

            bool worldScreen = Context.ScreenId == 0;

            // Фолбэк для фарм-хэндов: локальное построение, если снапшот хоста не пришёл.
            if (worldScreen) _routeSync?.Tick();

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

#if DEBUG
                if (e.IsMultipleOf(600)) LogPerf();
#endif
            }

            // Навигатор шагов живёт на данных, а не на отрисовке: при выключенном отображении рендерер не работает.
            // Пошаговый режим считается для выбранного в меню NPC, а не всегда для последнего.
            string stepNpc = _state.StepNpc;
            if (_state.RouteStepMode && !_state.SwitchGlobalNpcPath && _state.SwitchTargetNPC
                && !string.IsNullOrEmpty(stepNpc))
                RouteStepInfo.Refresh(_pathStore, _state, stepNpc, Game1.timeOfDay);

            // Обработка запроса на построение маршрута выбранного варианта расписания.
            if (_state.SwitchBuildVariant)
            {
                _state.SwitchBuildVariant = false;
                BuildSelectedVariantRoute();
            }

            // Остальное — только каждые 60 тиков (~1 сек).
            if (!e.IsMultipleOf(60)) return;

            CheckNpcAlerts();

            if (!_state.EnableDisplay || _state.SwitchGlobalNpcPath || _state.SwitchTargetLocations) return;

            var characters = Game1.player?.currentLocation?.characters;
            if (characters == null) return;

            int npcCount = characters.Count;
            int rosterHash = 17;
            foreach (NPC npc in characters)
            {
                if (!string.IsNullOrEmpty(npc?.Name))
                    rosterHash = unchecked(rosterHash * 31 + StringComparer.Ordinal.GetHashCode(npc.Name));
            }
            if (npcCount == _state.NpcCount && rosterHash == _state.NpcRosterHash) return;

            _tileRenderer.Clear();
            _state.SwitchGetNpcPath = true;
            _state.NpcCount = npcCount;
            _state.NpcRosterHash = rosterHash;
            _tracker.InvalidateNpcCache();

            RefreshCurrentNpcList(_state);

            // Появившиеся NPC получают маршрут без повторного прохода по всем остальным.
            QueueRoutesForNeededNpcs();
            if (_routeBuildQueue.Count > 0) _routeBuildRunning = true;
        }

        /// <summary>Измеряет текущую длительность игровой минуты, чтобы учитывать моды скорости времени.</summary>
        private void UpdateGameClockRate()
        {
            if (!Context.IsWorldReady || Game1.currentGameTime == null) return;

            // Пауза меню или катсцены не должна выглядеть как медленное время: замер начинается заново.
            if (Game1.activeClickableMenu != null || !Context.IsPlayerFree)
            {
                _clockSampleValid = false;
                return;
            }

            int minute = ScheduleTime.ToMinutes(Game1.timeOfDay);
            double now = Game1.currentGameTime.TotalGameTime.TotalMilliseconds;

            if (!_clockSampleValid)
            {
                _clockSampleValid = true;
                _clockSampleMinute = minute;
                _clockSampleRealMs = now;
                return;
            }

            double elapsed = now - _clockSampleRealMs;
            if (elapsed < 3000) return;

            int delta = minute - _clockSampleMinute;
            if (delta < 0) delta += 1440;

            // Сброс дня или телепорт времени не должны искажать оценку скорости.
            if (delta <= 0 || delta > 120)
            {
                _clockSampleMinute = minute;
                _clockSampleRealMs = now;
                return;
            }

            double observed = elapsed / delta;
            observed = Math.Max(100.0, Math.Min(10000.0, observed));
            _observedGameMinuteMs = _observedGameMinuteMs * 0.7 + observed * 0.3;
            _state.RealMillisecondsPerGameMinute = _observedGameMinuteMs;

            _clockSampleMinute = minute;
            _clockSampleRealMs = now;
        }

        // Та же цель, что первой строкой списка Главной: текущий NPC, иначе ближайший уход.
        private string ResolveAlertTarget()
        {
            var entries = new List<KeyValuePair<string, int>>(_state.SelectedNpcNames.Count);
            foreach (string name in _state.SelectedNpcNames)
            {
                NPC npc = _registry.FindNpc(name);
                string location = npc?.currentLocation?.Name;
                int? left = null;
                if (!string.IsNullOrEmpty(location)
                    && ScheduleDisplayHelper.TryGetStayUntil(npc, location, out int until))
                    left = ScheduleTime.MinutesUntil(Game1.timeOfDay, until);

                entries.Add(new KeyValuePair<string, int>(name,
                    MainTabLayout.StaySortKey(left)));
            }

            return MainTabLayout.ResolveTarget(
                MainTabLayout.OrderRows(entries, _state.CurrentNpcName), _state.CurrentNpcName);
        }

        /// <summary>Показывает HUD-сообщения о скором уходе выбранных NPC.</summary>
        private void CheckNpcAlerts()
        {
            if (!Context.IsWorldReady) return;

            // Видимая цель «Главного» плюс остальные выбранные: кнопка оповещений и HUD работают с одним набором.
            var names = AlertScope.Resolve(_state.SelectedNpcNames, ResolveAlertTarget());
            if (names.Count == 0) return;

            bool quiet = _config.QuietMode || _state.QuietToday;

            // Уходы в одну минуту и в одну локацию идут одним сообщением, а не строкой на каждого.
            var alerts = new List<(int Time, string Location, int Minutes, string Npc)>();
            foreach (string name in names)
            {
                NPC npc = _registry.FindNpc(name);
                string npcLocation = npc?.currentLocation?.Name;
                if (quiet || _config.IsAlertMuted(name) || npc == null
                    || string.IsNullOrEmpty(npcLocation))
                    continue;

                // Ищем от локации самого жителя: уведомление нужно и тогда, когда его нет рядом с игроком.
                if (!DepartureAlert.TryGet(_pathStore, name, npcLocation, Game1.timeOfDay,
                    _config.AlertMinutesFor(name), out var notice))
                    continue;

                // В сплитскрине у каждого игрока свой набор уведомлений.
                string key = $"{Context.ScreenId}|{name}|{notice.Time}|{notice.Location}";
                if (_departureAlertsShown.Contains(key)) continue;
                _departureAlertsShown.Add(key);

                alerts.Add((notice.Time, notice.Location, notice.MinutesLeft,
                    DisplayName(npc, name)));
            }

            foreach (var group in alerts
                .GroupBy(alert => (alert.Time, alert.Location))
                .OrderBy(group => group.Key.Time)
                .ThenBy(group => group.Key.Location, StringComparer.Ordinal))
            {
                string target = DisplayText.Location(group.Key.Location, Helper.Translation);
                if (string.IsNullOrEmpty(target)) target = group.Key.Location;

                var npcs = group.Select(alert => alert.Npc).ToList();
                int minutes = group.First().Minutes;
                Game1.addHUDMessage(new HUDMessage(
                    npcs.Count == 1
                        ? LocalizationHelper.Get(Helper.Translation, "hud.nextStop", new
                        {
                            npc = npcs[0],
                            location = target,
                            minutes
                        })
                        : LocalizationHelper.Get(Helper.Translation, "hud.nextStopGroup", new
                        {
                            npcs = string.Join(", ", npcs),
                            location = target,
                            minutes
                        }), 2));
            }
        }

        private static string DisplayName(NPC npc, string fallback) =>
            string.IsNullOrWhiteSpace(npc?.displayName) ? fallback : npc.displayName;

        /// <summary>Строит тайминговые пути для текущего SelectedVariantKey и выбранного NPC. Вызывается из OnUpdateTicked при SwitchBuildVariant == true.</summary>
        private void BuildSelectedVariantRoute()
        {
            if (string.IsNullOrEmpty(_state.SelectedVariantKey)) return;

            var npc = _registry.GameNpcs?.FirstOrDefault(
                n => n?.Name == _state.CurrentNpcName);

            if (npc == null)
            {
                Monitor.Log(
                    $"Не удалось построить вариант маршрута: NPC «{_state.CurrentNpcName}» не найден.",
                    LogLevel.Warn);
                return;
            }

            try
            {
                // Вариант строится по запросу из меню, поэтому достижимость проверяем заново.
                _locationMapper.ClearReachabilityCache();
                _scheduleProcessor.BuildVariantTimedRoute(npc, _state.SelectedVariantKey);
                _tileRenderer.Clear();
                // Новый вариант тоже открывается на шаге, который идёт сейчас.
                _state.RouteStepSnapToTime = true;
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
