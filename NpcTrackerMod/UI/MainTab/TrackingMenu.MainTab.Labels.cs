using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {
        // ── Подписи ───────────────────────────────────────────────────────────────────

        private int MainLabelW(string text) =>
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, text));

        // Сводка под локацией говорит о том наборе, который сейчас в списке.
        private string MainSummaryText(MainFrame frame)
        {
            // Пустые «избранные» уже названы карточкой — сводка не повторяет её.
            if (frame.EmptySelected) return string.Empty;
            if (frame.ViewMode == MainViewMode.Location)
                return MainLocationSummary(frame);
            // В «По времени» сводка называет тот час, на который построен список.
            if (frame.ViewMode == MainViewMode.AtTime)
                return MainTabLayout.AtTimeSummary(frame.Time, Game1.timeOfDay,
                    DisplayText.Time, T);

            switch (frame.Scope)
            {
                case MainScope.All:
                    return T("main.place.summaryAll", new { count = frame.AllRows.Count });
                case MainScope.Selected:
                    if (frame.AllRows.Count == 0) return T("main.place.summarySelectedEmpty");
                    if (!(frame.Nearest.MinutesLeft is int first))
                        return T("main.place.summarySelectedIdle", new { count = frame.AllRows.Count });
                    return T("main.place.summarySelected", new
                    {
                        count = frame.AllRows.Count,
                        npc = _registry.DisplayNameOf(frame.Nearest.NpcName),
                        time = T("main.now.until", new { time = MainMinutesLabel(Math.Max(0, first)) }),
                    });
                default:
                    if (frame.Summary.Count == 0) return T("main.now.empty");
                    if (frame.Summary.Leaving == 0)
                    {
                        if (MainTabLayout.MovesWithin(frame.AllRows, MainTabLayout.SummaryWindowMinutes) > 0)
                            return T("main.place.summaryMoves", new { count = frame.Summary.Count });
                        return T("main.place.summaryHereNone", new { count = frame.Summary.Count });
                    }
                    return T("main.place.summary", new
                    {
                        count = frame.Summary.Count,
                        leaving = frame.Summary.Leaving,
                    });
            }
        }

        // Метка — только исключение: у кого оповещения выключены (`ToggleNpcAlerts` включает обратно).
        private int MainAlertMarkW =>
            (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, T("main.now.alertsOff"))) + 8;

        private bool MainAlertsMuted(MainPresenceRow presence) =>
            IsDepartureAlertMuted(presence.NpcName);

        // Подсказка к статусу строки: куда и во сколько житель идёт по текущей записи.
        private string MainRowEventTip(MainPresenceRow row)
        {
            if (!(row.MinutesLeft is int)) return null;
            if (row.LeavesLocation && string.IsNullOrEmpty(row.Destination)) return null;

            string location = row.Destination ?? row.Location;
            if (string.IsNullOrEmpty(location)) return null;

            return T("main.now.next.tip", new
            {
                time = DisplayText.Time(row.LeaveTime),
                location = DisplayLocationName(location),
            });
        }

        // Один предикат выбора для «Обзора» и вкладки NPC: флаг маршрутов и непустой набор.
        private bool HasSelection =>
            _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0;

        private bool MainIsSelected(string npc) =>
            HasSelection && !string.IsNullOrEmpty(npc)
            && _state.SelectedNpcNames.Any(name => _registry.SameVillager(name, npc));

        private bool IsDepartureAlertMuted(string npc) =>
            !string.IsNullOrEmpty(npc)
            && (_config.DepartureAlertMutedNpcs?.Contains(npc) ?? false);
    }
}
