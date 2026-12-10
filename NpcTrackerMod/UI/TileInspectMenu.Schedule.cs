using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Scheduling;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TileInspectMenu : IClickableMenu
    {

        private int DetailBlockHeight(int index) =>
            index == _detailCard && _detailLines.Count > 0
                ? _detailLines.Count * DETAIL_H + 12
                : 0;

        /// <summary>Строки расписания, которые видны в карточке: их же используют клики.</summary>
        private List<(int Row, Rectangle Rect)> ScheduleRowRects(int index)
        {
            var result = new List<(int, Rectangle)>();
            var data = _npcData[index];
            var card = CardRect(index);

            // В свёрнутой карточке строки заменены одной горизонтальной строкой «сейчас → далее».
            if (!SingleColumn(index)) return result;

            int y = card.Y + CardRowsTop(index);
            for (int row = 0; row < ShownRows(index); row++)
            {
                result.Add((row, new Rectangle(card.X + CARD_INSET, y,
                    card.Width - CARD_INSET - 20, Math.Max(20, ROW_H - 8))));
                y += ROW_H;
                if (_detailCard == index && _detailRow == row)
                    y += DetailBlockHeight(index);
            }

            return result;
        }

        // Ширина колонки по самым широким цифрам: иначе «13:00–16:00» почти касается локации.
        private const int TimeColumnGap = 12;

        private static float ScheduleTimeColumnWidth =>
            Game1.smallFont.MeasureString("88:88–88:88").X + TimeColumnGap;

        private bool IsCurrentSpan(ScheduleSpan span)
        {
            int now = ScheduleClock.Normalize(Game1.timeOfDay);
            return now >= ScheduleClock.Normalize(span.Start)
                && (now <= ScheduleClock.Normalize(span.End) || span.IsOpenEnded);
        }

        private bool IsPastSpan(ScheduleSpan span) =>
            !span.IsOpenEnded
            && ScheduleClock.Normalize(Game1.timeOfDay) > ScheduleClock.Normalize(span.End);

        private Color SpanTimeColor(ScheduleSpan span)
        {
            if (IsFiltered(span.Start)) return UiColors.Muted;
            if (IsPastSpan(span)) return UiColors.Dim;
            return IsCurrentSpan(span) ? UiColors.Leaf : UiColors.Time;
        }

        private Color SpanLocationColor(ScheduleSpan span)
        {
            if (IsFiltered(span.Start)) return UiColors.Muted;
            if (IsPastSpan(span)) return UiColors.Dim;
            return IsCurrentSpan(span) ? UiColors.Ink : UiColors.InkSoft;
        }

        private void DrawScheduleRow(SpriteBatch b, NpcCardData data, int row, Rectangle rect)
        {
            var entry = data.Schedule[row];
            string time = FormatSpanTime(entry);

            UiTheme.DrawText(b, time, Game1.smallFont,
                new Vector2(rect.X, rect.Y), SpanTimeColor(entry));

            float timeW = ScheduleTimeColumnWidth;
            string display = DisplayLocation(entry.Location);
            string loc = UiText.Fit(Game1.smallFont, display,
                Math.Max(1, rect.Width - (int)timeW));

            UiTheme.DrawText(b, loc, Game1.smallFont,
                new Vector2(rect.X + timeW, rect.Y), SpanLocationColor(entry));

            if (loc != display && rect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _lineTip = display;
        }

        /// <summary>Свёрнутая строка: текущая стоянка и следующая остановка.</summary>
        private void DrawQuickSchedule(SpriteBatch b, ScheduleView view, Rectangle card, int index)
        {
            if (!view.Current.HasValue && !view.Next.HasValue)
            {
                DrawEmptyScheduleHint(b, card, index);
                return;
            }

            int x = card.X + CARD_INSET;
            int y = card.Y + CardRowsTop(index);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int width = card.Width - CARD_INSET - 12;

            // Полная ширина строки: длинные английские локации не обрезаются в двух колонках.
            if (view.Current.HasValue)
                DrawQuickStop(b, view.Current.Value, x, y, width, mouse);
            if (view.Next.HasValue)
            {
                int nextY = y + ROW_H;
                int indent = Math.Max(24, UiMetrics.SmallH + 4);
                DrawQuickStop(b, view.Next.Value, x + indent, nextY,
                    Math.Max(1, width - indent), mouse);
            }
        }

        private string FormatStopTime(ScheduleStop stop)
        {
            if (stop.NowOnly) return T("inspect.now");
            if (stop.UntilOnly)
                return T("inspect.until", new { time = DisplayText.Time(stop.End) });

            return FormatSpanTime(stop.Start, stop.End);
        }

        private void DrawQuickStop(SpriteBatch b, ScheduleStop stop, int x, int y,
            int width, Point mouse)
        {
            string time = FormatStopTime(stop);
            float timeW = Game1.smallFont.MeasureString(time).X + TimeColumnGap;
            string display = DisplayLocation(stop.Location);
            string loc = UiText.Fit(Game1.smallFont, display,
                Math.Max(1, width - (int)timeW));

            Color timeColor = stop.IsCurrent ? UiColors.Leaf
                : IsFiltered(stop.Start) ? UiColors.Muted
                : stop.IsPast ? UiColors.Dim
                : UiColors.Time;
            Color locColor = stop.IsCurrent ? UiColors.Ink
                : IsFiltered(stop.Start) ? UiColors.Muted
                : stop.IsPast ? UiColors.Dim
                : UiColors.InkSoft;

            UiTheme.DrawText(b, time, Game1.smallFont,
                new Vector2(x, y), timeColor);
            UiTheme.DrawText(b, loc, Game1.smallFont,
                new Vector2(x + timeW, y), locColor);

            if (loc != display && new Rectangle(x, y, width, ROW_H).Contains(mouse))
                _lineTip = display;
        }

        /// <summary>Смежные локации под выбранной строкой, без отдельного окна.</summary>
        private void DrawInlineDetail(SpriteBatch b, Rectangle rowRect)
        {
            int y = rowRect.Bottom + 8;
            int x = rowRect.X + 18;
            int width = rowRect.Width - 18;
            float timeW = ScheduleTimeColumnWidth;

            foreach (var line in _detailLines)
            {
                UiTheme.DrawText(b, line.Time, Game1.smallFont,
                    new Vector2(x, y), line.TimeColor);

                string location = UiText.Fit(Game1.smallFont, line.Location,
                    Math.Max(1, width - (int)timeW));
                UiText.Draw(b, Game1.smallFont, location,
                    new Rectangle(x + (int)timeW, y,
                        Math.Max(1, width - (int)timeW), DETAIL_H),
                    line.LocationColor, UiTextAlign.Left, 1f, false, 0f,
                    full => _lineTip = full);
                y += DETAIL_H;
            }
        }

        private List<DetailLine> BuildDetailLines(NpcCardData data, int row)
        {
            var lines = new List<DetailLine>();
            if (data?.Schedule == null || row < 0 || row >= data.Schedule.Count)
                return lines;

            var span = data.Schedule[row];
            bool current = IsCurrentSpan(span);

            // Подсписок — пояснение под строкой, поэтому его время приглушено, а не как у отрезка.
            Color timeColor = UiColors.Muted;
            int arrival = span.Start;
            bool hasForecast = false;

            if (row > 0)
            {
                var previous = data.Schedule[row - 1];
                if (!string.Equals(previous.Location, span.Location,
                        StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add(new DetailLine(
                        DisplayText.Time(previous.End),
                        DisplayLocation(previous.Location),
                        timeColor, UiColors.InkSoft));

                    Dictionary<string, List<TilePoint>> segments = null;
                    data.RouteSteps?.TryGetValue(span.Start, out segments);

                    if (segments != null && segments.Count > 0)
                    {
                        var estimate = NpcTravelTime.Estimate(
                            span.Start, segments, TravelSpeed(data),
                            _state.RealMillisecondsPerGameMinute);
                        hasForecast = true;
                        // Строка локации — момент входа в неё; путь до тайла внутри неё не показываем.
                        arrival = estimate.DestinationTime;

                        // Источник уже показан строкой выше; остальные локации — время входа в них.
                        for (int i = 1; i < estimate.Stops.Count - 1; i++)
                        {
                            var stop = estimate.Stops[i];
                            lines.Add(new DetailLine(
                                ForecastTime(stop.Time),
                                DisplayLocation(stop.Location),
                                timeColor, UiColors.InkSoft));
                        }
                    }
                    else if (data.RouteSteps == null)
                    {
                        // Старые/неполные данные: прежняя оценка по числу переходов.
                        var path = LocationTravel.FindPath(previous.Location, span.Location);
                        if (path.Count > 1)
                        {
                            hasForecast = true;
                            var times = LocationTravel.EstimateTravelTimes(
                                previous.End, span.Start, path.Count - 1);
                            arrival = times[times.Count - 1];

                            for (int i = 1; i < path.Count - 1; i++)
                            {
                                lines.Add(new DetailLine(
                                    ForecastTime(times[i]),
                                    DisplayLocation(path[i]),
                                    timeColor, UiColors.InkSoft));
                            }
                        }
                        else if (path.Count == 0)
                        {
                            lines.Add(new DetailLine(
                                string.Empty, T("inspect.list.noPath"),
                                UiColors.Time, UiColors.Dim));
                        }
                    }
                }
            }

            lines.Add(new DetailLine(
                hasForecast ? ForecastTime(arrival) : DisplayText.Time(span.Start),
                DisplayLocation(span.Location),
                timeColor,
                current ? UiColors.Ink : UiColors.InkSoft));

            return lines;
        }

        /// <summary>Фактическая скорость NPC с учётом модов, меняющих speed/addedSpeed.</summary>
        private static double TravelSpeed(NpcCardData data)
        {
            NPC npc = data?.Npc;
            if (npc == null && !string.IsNullOrEmpty(data?.Name))
                npc = Game1.getCharacterFromName(data.Name);

            return npc == null
                ? NpcTravelTime.DefaultSpeed
                : Math.Max(1.0, npc.Speed + npc.addedSpeed);
        }

        // Кнопка раскрытия нужна и одному маршруту: без неё его подробности не открыть.
        private bool ShowMoreLink(int index) =>
            index >= 0 && index < _npcData.Count && _npcData[index].Schedule?.Count > 0;

        private string MoreLabel(int index) =>
            _expandedCard == index
                ? T("inspect.less")
                : HasHiddenRows(index)
                    ? T("inspect.more", new { count = HiddenRows(index) })
                    : T("inspect.expand");

        // Ширина по шаблону: «Ещё N», «Свернуть» и «Подробнее» дают одну кнопку.
        private int MoreLinkW()
        {
            float widest = Math.Max(
                Game1.smallFont.MeasureString(T("inspect.more", new { count = 99 })).X,
                Math.Max(Game1.smallFont.MeasureString(T("inspect.less")).X,
                    Game1.smallFont.MeasureString(T("inspect.expand")).X));
            return (int)Math.Ceiling(widest) + 38;
        }

        /// <summary>Кнопка «Ещё N» / «Свернуть» под расписанием.</summary>
        private Rectangle MoreLinkRect(int index)
        {
            var card = CardRect(index);

            int y = card.Y + CardRowsTop(index) + (SingleColumn(index)
                ? ShownRows(index) * ROW_H
                : QuickScheduleRows(index) * ROW_H) + DetailBlockHeight(index) + 4;

            int x = card.X + CARD_INSET;
            int width = Math.Min(card.Right - 20 - x, MoreLinkW());

            return new Rectangle(x, y, Math.Max(76, width), MORE_H);
        }

        private void ToggleExpanded(int index)
        {
            if (_expandedCard == index)
            {
                _expandedCard = -1;
                ClearDetail();
            }
            else
            {
                _expandedCard = index;
                ClearDetail();
            }

            // Окно больше не растёт: раскрытая карточка подтягивается к верху списка.
            ScrollToCardTop(index);
            RebuildInteractive();
        }

        private void ToggleDetail(int index, int row)
        {
            if (_detailCard == index && _detailRow == row)
            {
                ClearDetail();
                RebuildInteractive();
                return;
            }

            _detailCard = index;
            _detailRow = row;
            _detailLines.Clear();
            _detailLines.AddRange(BuildDetailLines(_npcData[index], row));

            RebuildInteractive();
        }

        private void ClearDetail()
        {
            _detailCard = -1;
            _detailRow = -1;
            _detailLines.Clear();
            ClampScrollState();
    }
    }
}
