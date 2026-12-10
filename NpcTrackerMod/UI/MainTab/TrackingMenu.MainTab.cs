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
    /// <summary>Вкладка «Жители»: текущая локация, ближайший уход и кто здесь сейчас.</summary>
    public partial class TrackingMenu
    {
        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var frame = BuildMainFrame();
            if (MainTableOpen) UiTheme.DrawPanel(b, MainTablePanelRect());

            DrawMainHeader(b, frame);
            DrawMainModeRow(b, frame, mouse);
            DrawMainNext(b, frame, mouse);
            DrawMainSummary(b, frame, mouse);
            DrawMainListHeader(b, frame, mouse);
            DrawMainWorld(b, frame);
            DrawMainTimeBar(b, mouse, frame);
            DrawMainScopeDropdown(b, frame);
            DrawMainLocationDropdown(b, frame);
            if (MainTableOpen) DrawMainTableCollapse(b, mouse);
        }

        private void DrawMainModeButton(SpriteBatch b, Rectangle rect, MainViewMode mode, Point mouse)
        {
            bool active = MainMode == mode;
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, MainModeLabel(mode), hover || active,
                style: active ? UiTheme.ButtonStyle.Primary : UiTheme.ButtonStyle.Default);
            if (hover) _hoverText = T(MainModeTipKey(mode));
        }

        // Шапка может начинаться выше контента, поэтому проверяется только нижняя кромка.
        private bool MainRowVisible(Rectangle rect) =>
            rect.Width > 0 && rect.Height > 0 && rect.Bottom <= MainBottom;

        private void DrawMainHeader(SpriteBatch b, MainFrame frame)
        {
            if (!MainTitleVisible) return;

            string title = MainPlaceTitle(frame);
            var titleRect = new Rectangle(MainTitleLeft, MainPlaceTitleTop, MainHeaderWidth, MainTitleH);
            if (MainRowVisible(titleRect))
                UiTheme.DrawSectionHeader(b, title, titleRect, full => _hoverText = full);

            // Время в шапке кликается: возвращает ползунок на «сейчас» без отдельной кнопки.
            if (MainNowLabelRect() is Rectangle now)
            {
                UiText.Draw(b, Game1.smallFont, T("main.time.now",
                        new { time = DisplayText.Time(Game1.timeOfDay) }), now,
                    UiColors.Time, UiTextAlign.Right, 1f, true, 0.87f, null);
                if (now.Contains(Game1.getMouseX(), Game1.getMouseY()))
                    _hoverText = T("main.time.now.tip");
            }
        }

        private void DrawMainTableButton(SpriteBatch b, MainFrame frame)
        {
            var rect = MainTableButtonRect(frame);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButton(b, rect, string.Empty, hover);
            DrawExpandIcon(b, rect.X + (rect.Width - 20) / 2,
                rect.Y + (rect.Height - 20) / 2, 20, hover ? UiColors.Gold : UiColors.Ink);
            if (hover) _hoverText = T("main.table.expand.tip");
        }

        // Стрелка «назад» и место на рамке: кнопку не спутать с переключателями режимов.
        private void DrawMainTableCollapse(SpriteBatch b, Point mouse)
        {
            var rect = MainTableCollapseRect();
            bool hover = rect.Contains(mouse);
            UiTheme.DrawButtonWithIcon(b, rect, T("main.table.collapse"), hover,
                new Rectangle(352, 495, 12, 11));
            if (hover) _hoverText = T("main.table.collapse.tip");
        }

        private void DrawMainModeRow(SpriteBatch b, MainFrame frame, Point mouse)
        {
            if (!MainRowVisible(new Rectangle(MainLeft, MainModeTop, MainWidth, MainModeH)))
                return;

            DrawMainModeButtons(b, frame, mouse);
        }

        private void DrawMainModeButtons(SpriteBatch b, MainFrame frame, Point mouse)
        {
            for (int slot = 0; slot < MainModeOrder.Length; slot++)
                DrawMainModeButton(b, MainModeRect(frame, slot), MainModeOrder[slot], mouse);
        }

        // Счёт и сводка набора живут отдельной строкой над таблицей, во всю ширину.
        private void DrawMainSummary(SpriteBatch b, MainFrame frame, Point mouse)
        {
            if (frame.ViewMode == MainViewMode.Location)
            {
                DrawMainLocationSummary(b, frame, mouse);
                return;
            }

            // В «Избранных» слева от счётчика стоит сброс всего выбора, как на вкладке NPC.
            int left = MainLeft;
            if (MainSelectionResetRect is Rectangle reset)
            {
                bool resetHover = reset.Contains(mouse);
                UiTheme.DrawButton(b, reset, T("npc.reset"), resetHover);
                if (resetHover) _hoverText = T("npc.reset.tip");
                left = reset.Right + MainGap;
            }

            string text = MainSummaryText(frame);
            if (string.IsNullOrEmpty(text)) return;

            // Высота строки равна кнопке сброса: иначе текст висит выше её центра.
            var rect = new Rectangle(left, MainSummaryTop,
                Math.Max(1, MainRight - left), MainSummaryH);
            if (!MainRowVisible(rect)) return;

            UiText.Draw(b, Game1.smallFont, text, rect, UiColors.InkSoft,
                UiTextAlign.Right, 1f, true, 0.87f, full => _hoverText = full);
        }

        // Кроссбар времени — отдельная нижняя строка и только в режиме «На время».
        private void DrawMainTimeBar(SpriteBatch b, Point mouse, MainFrame frame)
        {
            if (frame.ViewMode != MainViewMode.AtTime) return;

            var bar = MainTimeBarRect();
            if (!MainRowVisible(bar)) return;

            DrawMainTimeSlider(b, mouse, bar, frame.Time);
        }

        // Кроссбар один и тот же в нижней строке вкладки и в шапке панели.
        private void DrawMainTimeSlider(SpriteBatch b, Point mouse, Rectangle bar, int time)
        {
            if (MainNowButtonVisible)
            {
                var now = MainNowButtonRect();
                bool nowHover = now.Contains(mouse);
                UiTheme.DrawButton(b, now, T("main.time.now.button"), nowHover);
                if (nowHover) _hoverText = T("main.time.now.tip");
            }

            var track = MainTimeSliderTrackRect();
            if (track.Width > 20)
            {
                bool hover = _mainTimeDragging || MainTimeSliderHitRect().Contains(mouse);
                                UiTheme.DrawSlider(b, track, MainTimeThumbX(), hover);
                if (hover) _hoverText = T("main.time.tip");
            }

            // Час стоит рядом с ползунком: при перетаскивании не нужно смотреть наверх.
            UiText.Draw(b, Game1.smallFont, DisplayText.Time(time),
                new Rectangle(bar.Right - MainTimeLabelW, bar.Y, MainTimeLabelW, bar.Height),
                UiColors.Time, UiTextAlign.Right, 1f, true, 0.87f, null);
        }

        // Раскладка карточки: портрет жителя в рамке и две строки текста справа.
    }
}
