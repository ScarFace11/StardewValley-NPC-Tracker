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
        private void DrawMainRowSlot(SpriteBatch b, MainFrame frame, Rectangle rect,
            MainPresenceRow row, Point mouse, bool hoverEnabled)
        {
            bool hover = hoverEnabled && rect.Contains(mouse);
            bool selected = MainIsSelected(row.NpcName);
            // Сильная плашка — только у избранного; в самих «избранных» строки не выделяются.
            bool strongFill = frame.Scope != MainScope.Selected && selected;
            // В «Избранных» клик по строке ничего не делает: подсветка только у сердечка и шагов.
            bool rowHover = hover && frame.Scope != MainScope.Selected;
            // Плашка и рамка остаются внутри таблицы и не касаются её краёв.
            var fill = new Rectangle(rect.X + MAIN_ROW_FRAME_INSET_X + MAIN_ROW_FRAME,
                rect.Y + MAIN_ROW_FRAME_INSET_Y + MAIN_ROW_FRAME,
                Math.Max(1, rect.Width - (MAIN_ROW_FRAME_INSET_X + MAIN_ROW_FRAME) * 2),
                Math.Max(1, rect.Height - (MAIN_ROW_FRAME_INSET_Y + MAIN_ROW_FRAME) * 2));
            if (strongFill)
            {
                UiTheme.DrawRowFill(b, fill, UiColors.RowSelected);
                UiTheme.DrawRowFrame(b, MainRowFrameRect(rect), UiColors.RowFrame);
            }
            else if (rowHover)
            {
                UiTheme.DrawRowFill(b, fill, UiColors.RowHover);
                UiTheme.DrawRowFrame(b, MainRowFrameRect(rect), UiColors.RowFrame);
            }
            if (rowHover)
            {
                string tip = MainRowTipKey(frame, row.NpcName);
                string inspect = T("main.inspect.tip");
                _hoverText = string.IsNullOrEmpty(tip) ? inspect : tip + "\n" + inspect;
            }
            DrawMainRow(b, frame, rect, row, mouse);

            // Сердечко — кнопка снятия с избранного, нужна только там, где клик по строке не снимает выбор.
            if (frame.Scope == MainScope.Selected)
                DrawMainFavButton(b, rect, mouse, row.NpcName, hoverEnabled);
            // Без маршрута шагов нет: стрелка исчезает, полоса справа остаётся пустой.
            if (MainHasRoute(row.NpcName))
                DrawMainStepButton(b, rect, mouse, hoverEnabled);
        }

        // Сердечко дружбы уже знакомо по этому моду: цветное — в избранном, блёклое — нет.
        private void DrawMainFavButton(SpriteBatch b, Rectangle row, Point mouse, string npc,
            bool hoverEnabled) =>
            DrawMainFavIcon(b, MainFavRect(row), npc, mouse, hoverEnabled);

        private void DrawMainFavIcon(SpriteBatch b, Rectangle rect, string npc, Point mouse,
            bool hoverEnabled)
        {
            bool selected = MainIsSelected(npc);
            bool hover = hoverEnabled && rect.Contains(mouse);

            var heart = new Rectangle(211, 428, 7, 6);
            var position = new Vector2(rect.X, rect.Y + (rect.Height - MAIN_FAV_H) / 2);
            // Неактивное сердце — та же белая текстура с прозрачностью, как у флажков (`DrawCheckSprite`).
            Color tint = selected ? Color.White : Color.White * (hover ? 0.7f : 0.5f);
            b.Draw(Game1.mouseCursors, position, heart, tint, 0f, Vector2.Zero,
                MAIN_FAV_SCALE, SpriteEffects.None, 0.9f);

            if (hover) _hoverText = MainFavTip(npc);
        }

        // Маленькая кнопка «Шаги»: открывает пошаговый просмотр этого NPC, как в инспекторе.
        private void DrawMainStepButton(SpriteBatch b, Rectangle row, Point mouse,
            bool hoverEnabled)
        {
            var rect = MainStepButtonRect(row);
            bool hover = hoverEnabled && rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, string.Empty, hover);
            DrawArrow(b, new Rectangle(rect.X + (rect.Width - 12) / 2,
                rect.Y + (rect.Height - 11) / 2, 12, 11), left: false);
            if (hover) _hoverText = T("main.row.steps.tip");
        }

        // Две строки текста стоят по центру, но не выше двух пикселей от края.
        private int MainRowLineY(Rectangle row) =>
            row.Y + Math.Max(2, (row.Height - MainLineH * 2) / 2);

        // Раскладка строки: аватар, имя после сердца (только в «Избранных») и вторая строка от аватара.
        private (Rectangle Avatar, int TextX, int DetailX, int TextW, int LineY) MainRowLayout(
            Rectangle row, int columnW, bool showFav)
        {
            var avatar = new Rectangle(row.X + MAIN_ROW_PAD_LEFT,
                row.Y + (row.Height - MainAvatar) / 2, MainAvatar, MainAvatar);
            int textX = showFav
                ? MainFavRect(row).Right + MAIN_FAV_TEXT_GAP
                : avatar.Right + MAIN_ROW_TEXT_GAP;
            int reservedW = columnW > 0 ? columnW + MAIN_COLUMN_GAP : 0;
            return (avatar, textX, avatar.Right + MAIN_ROW_TEXT_GAP,
                Math.Max(1, MainRowAuxRight(row) - reservedW - textX),
                MainRowLineY(row));
        }

        // Маленькая кнопка «Шаги» в правом краю строки.
        private bool MainHasRoute(string npc) => _registry.HasRoute(npc);
        private int MainStepButtonSize => Math.Max(18, MainLineH - 4);
        private const int MAIN_STEP_BUTTON_GAP = 4;
        private Rectangle MainStepButtonRect(Rectangle row) =>
            new Rectangle(row.Right - MAIN_ROW_PAD_RIGHT - MainStepButtonSize,
                row.Y + (row.Height - MainStepButtonSize) / 2,
                MainStepButtonSize, MainStepButtonSize);
        // Хитбокс стрелки шире и выше самой иконки: промахнуться по маленькой кнопке легко.
        private Rectangle MainStepHitRect(Rectangle row)
        {
            var rect = MainStepButtonRect(row);
            return new Rectangle(rect.X - 4, row.Y, rect.Width + 4, row.Height);
        }
        // Сердечко избранного стоит перед именем в целом масштабе 4: пиксели не размазываются.
        private const float MAIN_FAV_SCALE = 4f;
        private const int MAIN_FAV_W = 28;
        private const int MAIN_FAV_H = 24;
        private const int MAIN_FAV_GAP = 4;
        private const int MAIN_FAV_TEXT_GAP = 3;
        private Rectangle MainFavRect(Rectangle row)
        {
            int height = Math.Max(MAIN_FAV_H, MainLineH);
            return new Rectangle(row.X + MAIN_ROW_PAD_LEFT + MainAvatar + MAIN_FAV_GAP,
                MainRowLineY(row) + (MainLineH - height) / 2, MAIN_FAV_W, height);
        }

        // Подсказка сердечка: что сделает клик по нему в любом наборе.
        private string MainFavTip(string npc) =>
            T(MainIsSelected(npc) ? "main.btn.deselect.tip" : "main.btn.select.tip");
        // Правый край текста и колонок строки не заходит под кнопку шагов.
        private int MainRowAuxRight(Rectangle row) =>
            row.Right - MAIN_ROW_PAD_RIGHT - MainStepButtonSize - MAIN_STEP_BUTTON_GAP;

        private void DrawMainAvatar(SpriteBatch b, Rectangle avatar, string npcName)
        {
            var npc = _registry.FindNpc(npcName);
            NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait, avatar,
                preferPortrait: !_config.ShowGameFaces);
        }

        // Единая отрисовка строки списка: режим задаёт только тексты, раскладка и бюджет высоты — здесь.
        private void DrawMainRow(SpriteBatch b, MainFrame frame, Rectangle row,
            MainPresenceRow presence, Point mouse)
        {
            var mode = frame.ViewMode;
            // Правая колонка живёт на первой строке, поэтому вторая её не делит.
            // В «На время» второй колонки нет: остаток заменило абсолютное время в подробности.
            int columnW = mode == MainViewMode.AtTime ? 0 : MainTimeWidth();
            var (avatar, textX, detailX, textW, lineY) =
                MainRowLayout(row, columnW, frame.Scope == MainScope.Selected);
            DrawMainAvatar(b, avatar, presence.NpcName);
            int auxRight = MainRowAuxRight(row);
            // Имя и время на пару пикселей ниже: верхняя рамка выделения не задевает текст.
            int nameY = lineY + 2;

            // Печатаем отображаемое имя, а ключ строки остаётся внутренним.
            string name = _registry.DisplayNameOf(presence.NpcName);
            int nameW;
            int detailW;
            string origin = null;
            string right;
            int rightW;
            string detail;
            Rectangle? mark = null;

            switch (mode)
            {
                case MainViewMode.AtTime:
                {
                    // Место и время идут слева, как остальные строки: без правой колонки.
                    right = null;
                    rightW = 0;
                    nameW = Math.Min(MainLabelW(name) + 2, textW);
                    string place = MainTabLayout.AtTimePlaceLabel(presence.Location,
                        frame.Time, Game1.timeOfDay, DisplayLocationName,
                        DisplayText.Time, T);
                    if (!string.IsNullOrEmpty(place) && textW - nameW - 12 > 24)
                        origin = place;
                    detailW = Math.Max(1, auxRight - detailX);
                    detail = MainAtTimeDetail(presence);
                    break;
                }
                case MainViewMode.Location:
                {
                    nameW = textW;
                    rightW = columnW;
                    right = presence.MinutesLeft is int left
                        ? T(presence.Kind == MainRowKind.Here
                                ? "main.time.remaining"
                                : "main.now.until",
                            new { time = MainMinutesLabel(left) })
                        : presence.Kind switch
                        {
                            MainRowKind.Here => T(presence.ScheduleElsewhere != null
                                ? "main.location.scheduleElsewhere"
                                : "main.location.timeUnknown"),
                            MainRowKind.Arrive => T("main.location.arriving"),
                            _ => "—",
                        };
                    detail = presence.Kind switch
                    {
                        MainRowKind.Arrive => string.IsNullOrEmpty(presence.Location)
                            ? T("main.location.arrives")
                            : T("main.location.arrivesFrom",
                                new { location = DisplayLocationName(presence.Location) }),
                        MainRowKind.Leaves => string.IsNullOrEmpty(presence.Destination)
                            ? T("main.location.leaves")
                            : T("main.location.leavesTo",
                                new { location = DisplayLocationName(presence.Destination) }),
                        MainRowKind.Here when presence.LeaveTime > 0
                            && MainNextPlace(presence) != null =>
                            T("main.location.hereUntilNext", new
                            {
                                time = DisplayText.Time(presence.LeaveTime),
                                location = DisplayLocationName(MainNextPlace(presence)),
                            }),
                        MainRowKind.Here when presence.LeaveTime > 0 =>
                            T("main.location.hereUntil",
                                new { time = DisplayText.Time(presence.LeaveTime) }),
                        MainRowKind.NoSchedule => MainScheduleIssueText(presence.NpcName),
                        MainRowKind.Here when presence.ScheduleElsewhere != null =>
                            T("main.location.hereScheduleElsewhere", new
                            {
                                location = DisplayLocationName(presence.ScheduleElsewhere),
                            }),
                        _ => T("main.location.here"),
                    };
                    // Вторая строка занимает всю ширину: колонка времени живёт только на первой.
                    detailW = Math.Max(1, auxRight - detailX);
                    break;
                }
                default:
                {
                    nameW = Math.Min(MainLabelW(name) + 2, textW);
                    // В смешанном списке видно, откуда житель: иначе «текущая локация» в шапке путает.
                    if (frame.Scope != MainScope.Here && !string.IsNullOrEmpty(presence.Location))
                    {
                        string text = DisplayLocationName(presence.Location);
                        if (textW - nameW - 12 > 24) origin = text;
                    }

                    mark = MainAlertMarkRect(row, presence);
                    int markW = mark?.Width ?? 0;
                    string status = presence.Kind switch
                    {
                        MainRowKind.UnknownLocation => T("main.now.unknownLocation"),
                        MainRowKind.NoSchedule => MainScheduleIssueText(presence.NpcName),
                        MainRowKind.Finished => T("inspect.scheduleFinished"),
                        MainRowKind.Leaves when string.IsNullOrEmpty(presence.Destination) =>
                            T("main.now.leavesAtTime",
                                new { time = DisplayText.Time(presence.LeaveTime) }),
                        MainRowKind.Leaves => T("main.now.leavesAt", new
                        {
                            time = DisplayText.Time(presence.LeaveTime),
                            location = DisplayLocationName(presence.Destination),
                        }),
                        MainRowKind.Moves => T("main.now.movesAt",
                            new { time = DisplayText.Time(presence.LeaveTime) }),
                        MainRowKind.Scheduled => T("main.now.scheduledAt",
                            new { time = DisplayText.Time(presence.LeaveTime) }),
                        // Пустое время во время сборки — ожидание, а не отсутствие расписания.
                        _ => T(_registry.BuildStatus.IsRunning ? "main.now.building" : "main.now.stays"),
                    };
                    // Длинное «· Локация» не обрезается до многоточия: остаётся время ухода.
                    if (presence.Kind == MainRowKind.Leaves
                        && UiMeasure.Width(Game1.smallFont, status)
                            > Math.Max(1, auxRight - detailX - markW))
                    {
                        status = T("main.now.leavesAtTime",
                            new { time = DisplayText.Time(presence.LeaveTime) });
                    }

                    rightW = columnW;
                    right = presence.MinutesLeft is int minutes
                        ? T("main.now.until", new { time = MainMinutesLabel(minutes) })
                        : "—";
                    detail = status;
                    detailW = Math.Max(1, auxRight - detailX - markW);
                    break;
                }
            }

            UiText.Draw(b, Game1.smallFont, name,
                new Rectangle(textX, nameY, nameW, MainLineH),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            if (origin != null)
                UiText.Draw(b, Game1.smallFont, origin,
                    new Rectangle(textX + nameW + 12, nameY, textW - nameW - 12, MainLineH),
                    UiColors.Muted, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);

            if (rightW > 0)
                UiText.Draw(b, Game1.smallFont, right,
                    new Rectangle(auxRight - rightW, nameY, rightW, MainLineH),
                    UiColors.Time, UiTextAlign.Right, 1f, false, 0.87f,
                    full => _hoverText = full);

            var detailRect = new Rectangle(detailX, lineY + MainLineH, detailW, MainLineH);
            UiText.Draw(b, Game1.smallFont, detail, detailRect,
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);
            if (mode == MainViewMode.Schedule && detailRect.Contains(mouse))
            {
                string eventTip = MainRowEventTip(presence);
                if (eventTip != null) _hoverText = eventTip;
            }

            if (mark is Rectangle markRect)
            {
                UiText.Draw(b, Game1.smallFont, T("main.now.alertsOff"), markRect,
                    UiColors.Muted, UiTextAlign.Right, 1f, false, 0.87f,
                    full => _hoverText = full);
                if (markRect.Contains(mouse)) _hoverText = T("main.row.alerts.tip");
            }
        }

        // Тот же текст причины, что печатает строка вкладки NPC.
        private string MainScheduleIssueText(string npc) =>
            T(_registry.HasScheduleData(npc) ? "npc.issue.routePending" : "npc.issue.noSchedule");

        // «По времени»: текущая стоянка, её конец и следующая локация.
        private string MainAtTimeDetail(MainPresenceRow row, bool withCurrentLocation = false) =>
            MainTabLayout.AtTimeDetail(row, withCurrentLocation, DisplayLocationName,
                DisplayText.Time, T,
                row.ScheduleMissing ? MainScheduleIssueText(row.NpcName) : null);

        // Метка алертов на второй строке; null — у этой строки её нет.
        private Rectangle? MainAlertMarkRect(Rectangle row, MainPresenceRow presence) =>
            MainAlertsMuted(presence)
                ? new Rectangle(MainRowAuxRight(row) - MainAlertMarkW,
                    MainRowLineY(row) + MainLineH, MainAlertMarkW, MainLineH)
                : (Rectangle?)null;
    }
}
