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

        // ── Обработка ввода ───────────────────────────────────────────────────────

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            try
            {
                // Клики вне окна инспектора не должны закреплять карточку или нажимать кнопки.
                if (!new Rectangle(BX, BY, BoxW, BoxH).Contains(x, y)) return;

                // Мышь снимает фокус клавиатуры: золотая рамка не должна оставаться после клика.
                _snapVisible = false;

                // Сброс забирает клик первым: открытый попап не должен съедать нажатие.
                if (InspectFavoritesRules.ClicksReset(FavoritesResetButton(), x, y))
                {
                    ResetFavorites();
                    return;
                }

                // Кнопка оформления и её список лежат в карточках: проверяются раньше остальных зон.
                if (TryClickStyle(x, y, playSound)) return;
                if (TryClickAlert(x, y, playSound)) return;

                if (_closeBtn.containsPoint(x, y))
                {
                    CloseInspector();
                    return;
                }

                if (MaxScrollPixels > 0 && ScrollTrackRect().Contains(x, y))
                {
                    _draggingScroll = true;
                    ApplyScrollFromY(y);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                // Клики по шапке и нижней кромке не должны попадать в прокрученные карточки.
                if (y < ContentTop || y >= ContentBottom) return;

                for (int i = 0; i < _npcData.Count; i++)
                {
                    int cardTop = CardTopFor(i);
                    if (cardTop >= ContentBottom) break;
                    if (cardTop + CardSlotHeight(i) <= ContentTop) continue;

                    var data = _npcData[i];

                    var more = MoreLinkRect(i);
                    if (ShowMoreLink(i)
                        && more.Y >= ContentTop && more.Bottom <= ContentBottom
                        && more.Contains(x, y))
                    {
                        ToggleExpanded(i);
                        if (playSound) Game1.playSound("smallSelect");
                        return;
                    }

                    foreach (var (row, rect) in ScheduleRowRects(i))
                    {
                        if (rect.Y < ContentTop || rect.Bottom > ContentBottom
                            || !rect.Contains(x, y)) continue;

                        ToggleDetail(i, row);
                        if (playSound) Game1.playSound("smallSelect");
                        return;
                    }

                    var steps = StepsBtnRect(i);
                    if (steps.Y >= ContentTop && steps.Bottom <= ContentBottom
                        && steps.Contains(x, y))
                    {
                        OpenInSteps(data.Name, playSound);
                        return;
                    }

                    var menu = MenuBtnRect(i);
                    if (menu.Y >= ContentTop && menu.Bottom <= ContentBottom
                        && menu.Contains(x, y))
                    {
                        OpenInMenu(data.Name, playSound);
                        return;
                    }

                    var select = SelectBtnRect(i);
                    if (select.Y >= ContentTop && select.Bottom <= ContentBottom
                        && select.Contains(x, y))
                    {
                        ToggleNpc(data.Name, playSound);
                        return;
                    }

                    // Только фон карточки поднимает её наверх; строки и подробности — в своей зоне.
                    var clickZone = Rectangle.Intersect(CardClickRect(i),
                        new Rectangle(BX, ContentTop, BoxW, ContentHeight));
                    if (clickZone.Contains(x, y))
                    {
                        ScrollToCardTop(i);
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка клика в инспекторе тайла: {ex.Message}", LogLevel.Error);
            }
        }

        public override void leftClickHeld(int x, int y)
        {
            if (_draggingScroll)
                ApplyScrollFromY(y);
        }

        public override void releaseLeftClick(int x, int y)
        {
            _draggingScroll = false;
        }

        /// <summary>Делегирует переключение NPC в ModEntry — бизнес-логика выбора не живёт в UI.</summary>
        private void ToggleNpc(string npcName, bool playSound)
        {
            _onToggleNpc?.Invoke(npcName);
            if (playSound) Game1.playSound("smallSelect");
        }

        /// <summary>Закрывает инспектор и открывает главное меню с этим NPC.</summary>
        private void OpenInMenu(string npcName, bool playSound)
        {
            _onOpenInMenu?.Invoke(npcName);
            if (playSound) Game1.playSound("smallSelect");
        }

        private void OpenInSteps(string npcName, bool playSound)
        {
            _onOpenSteps?.Invoke(npcName);
            if (playSound) Game1.playSound("smallSelect");
        }

        /// <summary>Закрывает меню (общий путь для мыши, клавиатуры и геймпада).</summary>
        private void CloseInspector()
        {
            exitThisMenu();
            Game1.playSound("bigDeSelect");
        }

        public override void receiveScrollWheelAction(int direction)
        {
            // Колесо над портретом меняет масштаб карты, а не прокручивает карточки.
            if (_previewIndex >= 0)
            {
                ZoomPreview(direction > 0 ? -PREVIEW_TILE_STEP : PREVIEW_TILE_STEP);
                return;
            }

            int max = MaxScrollPixels;
            if (max <= 0) return;

            _scrollTarget = MathHelper.Clamp(
                _scrollTarget + (direction > 0 ? -WHEEL_SCROLL_STEP : WHEEL_SCROLL_STEP),
                0f, max);
        }

        /// <summary>Масштаб превью колесом мыши: меньше тайлов в кадре — ближе, в пределах PREVIEW_TILES_MIN..MAX.</summary>
        private void ZoomPreview(int deltaTiles)
        {
            int next = Math.Clamp(_previewTilesW + deltaTiles, PREVIEW_TILES_MIN, PREVIEW_TILES_MAX);
            if (next == _previewTilesW) return;

            _previewTilesW = next;
            Game1.playSound("shwip");
        }

        public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
        {
            base.gameWindowSizeChanged(oldBounds, newBounds);
            InitPosition();
        }

    }
}
