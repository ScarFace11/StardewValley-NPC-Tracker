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
            // В «По локации» сводку заменили кнопки групп со счётчиками.
            if (frame.ViewMode == MainViewMode.Location) return string.Empty;
            // Часы в сводке: при слежении точные, как ярлык «сейчас» в шапке; ползунок и список живут на шаге.
            if (frame.ViewMode == MainViewMode.AtTime)
                return MainTabLayout.AtTimeSummary(_mainTimeFollowNow,
                    _mainTimeFollowNow ? Game1.timeOfDay : MainViewTime, DisplayText.Time, T);

            switch (frame.Scope)
            {
                case MainScope.All:
                    return T("main.place.summaryAll", new { count = frame.AllRows.Count });
                case MainScope.Selected:
                    if (frame.AllRows.Count == 0) return T("main.place.summarySelectedEmpty");
                    return T("main.place.summarySelectedCount", new { count = frame.AllRows.Count });
                default:
                    if (frame.Summary.Count == 0) return T("main.now.empty");
                    return T("main.place.summaryCount", new { count = frame.Summary.Count });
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
