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

        /// <summary>Пустое расписание: одна приглушённая строка вместо пустой полки под маршрутом.</summary>
        private void DrawEmptyScheduleHint(SpriteBatch b, Rectangle card, int index)
        {
            int y = card.Y + CardRowsTop(index);

            UiTheme.DrawText(b, T("inspect.scheduleFinished"), Game1.smallFont,
                new Vector2(card.X + CARD_INSET, y), UiColors.Dim);
        }

        /// <summary>Лицо или портрет NPC; без портрета всегда рисуется голова из спрайта.</summary>
        private void DrawCardPortrait(SpriteBatch b, NpcCardData data, Rectangle portraitRect)
        {
            var face = new Rectangle(portraitRect.X + 2, portraitRect.Y + 2,
                portraitRect.Width - 4, portraitRect.Height - 4);

            if (NpcAvatarDraw.TryDraw(b, data.Npc, data.Portrait, face,
                preferPortrait: !_useGameFaces))
                return;

            string initialName = string.IsNullOrEmpty(data.DisplayName) ? data.Name : data.DisplayName;
            string initial = initialName.Length > 0
                ? initialName.Substring(0, 1).ToUpperInvariant()
                : "?";
            var insz = Game1.smallFont.MeasureString(initial);
            UiTheme.DrawText(b, initial, Game1.smallFont,
                new Vector2(face.X + (face.Width - insz.X) / 2f,
                            face.Y + (face.Height - insz.Y) / 2f),
                UiColors.InkSoft);
        }

        /// <summary>Фон карточки обрезается по верхней и нижней границе контента.</summary>
        private void DrawCardBackground(SpriteBatch b, Rectangle card, Color tint) =>
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                card.X, card.Y, card.Width, card.Height, tint, 1f, false);

        private void DrawCard(SpriteBatch b, NpcCardData data, int cardTop, int index)
        {
            var card = CardRect(index);
            bool selected = _state.SwitchTargetNPC &&
                            _state.SelectedNpcNames.Contains(data.Name);

            // Пергамент из ванильного 9-slice: плоская заливка выбивалась из дерева окна.
            bool cardHover = card.Contains(Game1.getMouseX(), Game1.getMouseY());
            Color cardTint = selected ? Color.Wheat
                           : cardHover ? new Color(255, 248, 222)
                           : Color.White;
            DrawCardBackground(b, card, cardTint);

            int px = CardInnerLeft(card);
            int py = card.Y + CardTopInset;
            int contentRight = CardTextRight(index);

            // ── Строка 1: портрет, имя, чип источника ──
            int avatar = AvatarSize;
            DrawCardPortrait(b, data, PortraitRect(index));

            int nameX = px + avatar + Math.Max(12, UiMetrics.Gap);
            string shownName = string.IsNullOrEmpty(data.DisplayName) ? data.Name : data.DisplayName;

            // Имя получает всю ширину: чип мода больше не отнимает её у названия.
            string name = UiText.Fit(Game1.dialogueFont, shownName,
                contentRight - nameX);
            float nameY = py + (CardHeadH - Game1.dialogueFont.MeasureString(name).Y) / 2f;

            UiTheme.DrawText(b, name, Game1.dialogueFont,
                new Vector2(nameX, nameY),
                selected ? UiColors.Wood : UiColors.Ink);

            // Обрезанное имя показывается целиком подсказкой.
            if (name != shownName
                && new Rectangle(nameX, py, contentRight - nameX, avatar)
                    .Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                _lineTip = string.Equals(shownName, data.Name, StringComparison.Ordinal)
                    ? shownName : shownName + " (" + data.Name + ")";
            }

            // ── Строка 2: маршрут; мод и пояснения остаются в подсказке ──
            string issue = DescribeIssue(data);
            if (!string.IsNullOrEmpty(data.BuildError))
                issue = T("npc.issue.error") + ": " + data.BuildError;

            string routeLine = T("inspect.route", new
            {
                route = string.IsNullOrEmpty(data.RouteKey)
                    ? "—"
                    : data.RouteKey.Replace('_', ' ')
            });

            // Время прохода по тайлу раньше стояло в строке статуса; метка нужна, а строки больше нет.
            if (!string.IsNullOrEmpty(data.TimeInfo))
                routeLine += ", " + data.TimeInfo;

            string routeShown = UiText.Fit(Game1.smallFont, routeLine, contentRight - nameX);
            int routeY = py + CardRouteY;
            UiTheme.DrawText(b, routeShown, Game1.smallFont,
                new Vector2(nameX, routeY), UiColors.Muted);

            // Подсказка только для обрезанной строки: полный текст читается в ней же, мод тут не нужен.
            if (routeShown != routeLine
                && new Rectangle(nameX, routeY, contentRight - nameX, UiMetrics.SmallLineH)
                    .Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                _lineTip = string.IsNullOrEmpty(issue) ? routeLine : routeLine + ", " + issue;
            }

            // ── Расписание: свёрнуто — одна строка «сейчас → далее», раскрыто — все строки ──
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var view = ScheduleView.Create(data.Schedule, Game1.timeOfDay,
                data.Npc?.currentLocation?.Name);

            if (SingleColumn(index))
            {
                if (data.Schedule == null || data.Schedule.Count == 0)
                    DrawEmptyScheduleHint(b, card, index);

                foreach (var (row, rect) in ScheduleRowRects(index))
                {
                    bool isCurrent = view.Current.HasValue && view.Current.Value.IsCurrent
                        && view.CurrentSpanIndex == row;
                    bool isHover = rect.Contains(mouse);

                    if (isCurrent || isHover)
                        UiTheme.DrawRowFill(b, rect,
                            isHover ? UiColors.RowHover * 0.75f : UiColors.RowCurrent * 0.62f);

                    DrawScheduleRow(b, data, row, rect);

                    if (_detailCard == index && _detailRow == row)
                        DrawInlineDetail(b, rect);
                }
            }
            else
            {
                DrawQuickSchedule(b, view, card, index);
            }

            if (ShowMoreLink(index))
            {
                var link = MoreLinkRect(index);
                bool linkHover = link.Contains(mouse);

                // Та же ванильная деревянная кнопка, что «Шаги»/«Меню»/«Выбрать», с подписью по центру.
                UiTheme.DrawButton(b, link, MoreLabel(index), linkHover,
                    linkHover ? UiColors.Gold : UiColors.Ink);
            }

            // ── Нижний ряд: кнопки ──
            var stepsBtn  = StepsBtnRect(index);
            var menuBtn   = MenuBtnRect(index);
            var selectBtn = SelectBtnRect(index);

            bool stepsHover  = stepsBtn.Contains(mouse);
            bool menuHover   = menuBtn.Contains(mouse);
            bool selectHover = selectBtn.Contains(mouse);

            UiTheme.DrawButton(b, stepsBtn, T("inspect.btn.steps"), stepsHover,
                stepsHover ? UiColors.Gold : UiColors.Ink,
                style: UiTheme.ButtonStyle.Primary);

            UiTheme.DrawButton(b, menuBtn, T("inspect.btn.menu"), menuHover,
                menuHover ? UiColors.Gold : UiColors.Ink);

            // Ванильная деревянная кнопка: тёмный текст читается на пергаменте.
            UiTheme.DrawButton(b, selectBtn, SelectLabel(selected), selectHover,
                selected ? UiColors.Wood : UiColors.Ink);

            if (HasStyleButton(index)) DrawStyleButton(b, index);
            DrawAlertControls(b, index);
        }

        private string DescribeIssue(NpcCardData data)
        {
            NpcScheduleIssue issue = data.Issue;
            var labels = new List<string>(4);
            if ((issue & NpcScheduleIssue.Building) != 0)
                labels.Add(T(data.ScheduleLoaded
                    ? "npc.issue.routePending" : "npc.issue.building"));
            if ((issue & NpcScheduleIssue.BuildError) != 0) labels.Add(T("npc.issue.error"));
            if ((issue & NpcScheduleIssue.NpcNotFound) != 0) labels.Add(T("npc.issue.npcNotFound"));
            if ((issue & NpcScheduleIssue.TokenSkipped) != 0) labels.Add(T("npc.issue.tokenSkipped"));
            if ((issue & NpcScheduleIssue.ConditionFalse) != 0) labels.Add(T("npc.issue.conditionFalse"));
            if ((issue & NpcScheduleIssue.SourceSkipped) != 0) labels.Add(T("npc.issue.sourceSkipped"));
            if ((issue & NpcScheduleIssue.NoSchedule) != 0)
                labels.Add(T(data.ScheduleLoaded
                    ? "npc.issue.routePending" : "npc.issue.noSchedule"));
            return labels.Count > 0 ? string.Join(", ", labels) : null;
    }
    }
}
