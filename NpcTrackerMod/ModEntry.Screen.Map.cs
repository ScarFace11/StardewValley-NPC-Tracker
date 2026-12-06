using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewModdingAPI.Events;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod
{
    public partial class ModEntry
    {
        // Прокрутка легенды карты: панель слева, строки с аватарами и именем.
        private int _mapLegendScroll;
        private int _mapLegendEntryCount;
        private int _mapLegendMaxScroll;
        private bool _mapRoutesDrawnBeforeLabels;
        // Позиция бегунка для перетаскивания: считается при отрисовке, читается в тике.
        private Rectangle _mapLegendTrack;
        private int _mapLegendThumbY;
        private int _mapLegendThumbH;
        private bool _mapLegendDragging;
        private bool _mapLegendMouseDown;
        private int _mapLegendDragOffset;

        /// <summary>Рисует маршруты на карте после её текстуры, но до легенды и подсказок.</summary>
        internal void DrawMapRoutesBeforeLabels(MapPage page, SpriteBatch batch)
        {
            if (!Context.IsWorldReady || !_config.ShowMapRoutes || !_state.EnableDisplay) return;
            _mapRoutesDrawnBeforeLabels = _worldMapRouteRenderer.Draw(batch, page);
        }

        /// <summary>Дорисовывает маршруты поверх ванильной карты в GameMenu.</summary>
        private void OnRenderedActiveMenu(object sender, RenderedActiveMenuEventArgs e)
        {
            bool routesAlreadyDrawn = _mapRoutesDrawnBeforeLabels;
            _mapRoutesDrawnBeforeLabels = false;

            if (!Context.IsWorldReady || !_config.ShowMapRoutes) return;

            MapPage page = GetVisibleMapPage();
            if (page == null)
            {
                _worldMapRouteRenderer.LegendBounds = Rectangle.Empty;
                _mapLegendMaxScroll = 0;
                return;
            }

            try
            {
                if (routesAlreadyDrawn || _worldMapRouteRenderer.Draw(e.SpriteBatch, page))
                {
                    DrawMapRouteLegend(e.SpriteBatch, page);
                    DrawMapRouteTooltip(e.SpriteBatch);
                    page.drawMouse(e.SpriteBatch);
                }
                else
                {
                    _worldMapRouteRenderer.LegendBounds = Rectangle.Empty;
                    _mapLegendMaxScroll = 0;
                }
            }
            catch (Exception ex)
            {
                Monitor.Log($"Ошибка отрисовки маршрута на карте: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Ставит легенду снаружи карты, если есть место; иначе оставляет больший отступ внутри.</summary>
        private static Rectangle MapLegendPanelRect(MapPage page, int panelW, int panelH)
        {
            int mapX = page.mapBounds.X;
            int mapY = page.mapBounds.Y;
            int mapW = page.mapBounds.Width * WorldMapProjection.MapPixelZoom;

            const int gap = 24;
            int leftX = mapX - panelW - gap;
            if (leftX >= 8)
                return new Rectangle(leftX, Math.Max(8, mapY),
                    panelW, Math.Max(120, Math.Min(panelH,
                        Game1.uiViewport.Height - Math.Max(8, mapY) - 8)));

            int rightX = mapX + mapW + gap;
            if (rightX + panelW <= Game1.uiViewport.Width - 8)
                return new Rectangle(rightX, Math.Max(8, mapY),
                    panelW, Math.Max(120, Math.Min(panelH,
                        Game1.uiViewport.Height - Math.Max(8, mapY) - 8)));

            int x = Math.Max(64, mapX + Math.Max(28, gap + 4));
            int y = Math.Max(8, mapY + Math.Max(24, gap));
            int width = Math.Min(panelW, Math.Max(140, Game1.uiViewport.Width - x - 8));
            int height = Math.Min(panelH, Math.Max(120, Game1.uiViewport.Height - y - 8));
            return new Rectangle(x, y, width, height);
        }

        /// <summary>Рисует прокручиваемую легенду слева: цвет маршрута, аватар и имя NPC.</summary>
        private void DrawMapRouteLegend(SpriteBatch batch, MapPage page)
        {
            var entries = _worldMapRouteRenderer.Legend;
            if (entries.Count == 0)
            {
                _worldMapRouteRenderer.LegendBounds = Rectangle.Empty;
                _mapLegendScroll = 0;
                _mapLegendEntryCount = 0;
                _mapLegendMaxScroll = 0;
                return;
            }

            // Смена состава NPC возвращает список к началу, а не оставляет случайную позицию.
            if (entries.Count != _mapLegendEntryCount)
            {
                _mapLegendEntryCount = entries.Count;
                _mapLegendScroll = 0;
            }

            SpriteFont font = Game1.dialogueFont;
            string title = LocalizationHelper.Get(Helper.Translation, "map.legend.title",
                new { count = entries.Count });
            int titleH = (int)Math.Ceiling(font.MeasureString(title).Y);

            const int pad = 16;
            const int headerGap = 8;
            int rowH = Math.Max(46, UiMetrics.SmallLineH + 20);
            const int avatar = 36;
            const int swatch = 12;
            const int swatchFrame = 24;
            const int avatarGap = 8;
            const int scrollW = 16;
            const int scrollGap = 6;

            int mapX = page.mapBounds.X;
            int mapY = page.mapBounds.Y;
            int mapW = page.mapBounds.Width * WorldMapProjection.MapPixelZoom;
            int mapH = page.mapBounds.Height * WorldMapProjection.MapPixelZoom;

            int panelW = Math.Min(320, Math.Max(240, mapW / 3));
            panelW = Math.Min(panelW, Math.Max(140, mapW - 24));
            int panelH = Math.Max(160, mapH - 24);
            var panel = MapLegendPanelRect(page, panelW, panelH);
            _worldMapRouteRenderer.LegendBounds = panel;

            UiTheme.DrawPanel(batch, panel);
            batch.DrawString(font, UiText.Fit(font, title, panel.Width - pad * 2),
                new Vector2(panel.X + pad, panel.Y + pad), UiColors.Ink);

            int listTop = panel.Y + pad + titleH + headerGap;
            int listBottom = panel.Bottom - pad;
            int visibleRows = Math.Max(1, (listBottom - listTop) / rowH);
            int listH = visibleRows * rowH;
            int maxScroll = Math.Max(0, entries.Count - visibleRows);
            _mapLegendMaxScroll = maxScroll;
            _mapLegendScroll = Math.Clamp(_mapLegendScroll, 0, maxScroll);

            bool scrollable = maxScroll > 0;
            int contentRight = panel.Right - pad - (scrollable ? scrollW + scrollGap : 0);
            int end = Math.Min(_mapLegendScroll + visibleRows, entries.Count);

            for (int i = _mapLegendScroll; i < end; i++)
            {
                var cell = entries[i];
                int rowY = listTop + (i - _mapLegendScroll) * rowH;
                int colorX = panel.X + pad;
                int colorY = rowY + (rowH - swatchFrame) / 2;
                int avatarX = colorX + swatchFrame + avatarGap;

                // Цвет легенды сидит в деревянной плашке, а не висит голым квадратом.
                UiTheme.DrawWoodTrack(batch,
                    new Rectangle(colorX, colorY, swatchFrame, swatchFrame), Color.White);
                batch.Draw(Game1.staminaRect,
                    new Rectangle(colorX + 6, colorY + 6, swatch, swatch), cell.Color);

                var avatarRect = new Rectangle(avatarX, rowY + (rowH - avatar) / 2,
                    avatar, avatar);
                var npc = _registry.FindNpc(cell.NpcName);
                bool hasAvatar = NpcAvatarDraw.TryDraw(batch, npc, npc?.Portrait,
                    avatarRect, preferPortrait: !_config.ShowGameFaces);

                if (!hasAvatar)
                {
                    string initial = cell.NpcName.Length > 0
                        ? cell.NpcName.Substring(0, 1).ToUpperInvariant() : "?";
                    Vector2 initialSize = font.MeasureString(initial);
                    batch.DrawString(font, initial,
                        new Vector2(avatarRect.X + (avatarRect.Width - initialSize.X) / 2f,
                                    avatarRect.Y + (avatarRect.Height - initialSize.Y) / 2f),
                        new Color(170, 132, 82));
                }

                int nameX = avatarRect.Right + avatarGap;
                int nameW = Math.Max(40, contentRight - nameX);
                float nameY = rowY + (rowH - font.MeasureString("A").Y) / 2f;
                batch.DrawString(font, UiText.Fit(font, cell.NpcName, nameW),
                    new Vector2(nameX, (int)nameY), UiColors.Ink);
            }

            if (scrollable)
            {
                var track = new Rectangle(contentRight + scrollGap, listTop, scrollW, listH);
                int thumbH = UiMath.ThumbHeight(track.Height, entries.Count, visibleRows, 24);
                int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH,
                    _mapLegendScroll, maxScroll);
                _mapLegendTrack = track;
                _mapLegendThumbY = thumbY;
                _mapLegendThumbH = thumbH;
                UiTheme.DrawScrollbar(batch, track, thumbY, thumbH);
            }
            else
            {
                _mapLegendTrack = Rectangle.Empty;
                _mapLegendThumbH = 0;
            }
        }

        /// <summary>Тянет бегунок легенды мышью: жёлоб и бегунок живут вне меню, поэтому состояние мыши читаем в тике.</summary>
        private void UpdateMapLegendDrag()
        {
            if (!_config.ShowMapRoutes || !_state.EnableDisplay || GetVisibleMapPage() == null)
            {
                _mapLegendDragging = false;
                _mapLegendMouseDown = false;
                return;
            }

            bool down = Game1.input?.GetMouseState().LeftButton == ButtonState.Pressed;
            bool justPressed = down && !_mapLegendMouseDown;
            _mapLegendMouseDown = down;
            if (!down)
            {
                _mapLegendDragging = false;
                return;
            }

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (justPressed && _mapLegendThumbH > 0 && _mapLegendTrack.Contains(mouse))
            {
                var thumb = new Rectangle(_mapLegendTrack.X, _mapLegendThumbY,
                    _mapLegendTrack.Width, _mapLegendThumbH);
                _mapLegendDragging = true;
                // Клик по жёлобу ставит бегунок под курсор, а не тянет его с края.
                _mapLegendDragOffset = thumb.Contains(mouse)
                    ? mouse.Y - thumb.Y
                    : _mapLegendThumbH / 2;
            }

            if (!_mapLegendDragging || _mapLegendMaxScroll <= 0) return;

            int travel = _mapLegendTrack.Height - _mapLegendThumbH;
            if (travel <= 0) return;

            int thumbTop = Math.Clamp(mouse.Y - _mapLegendDragOffset,
                _mapLegendTrack.Y, _mapLegendTrack.Y + travel);
            double ratio = (thumbTop - _mapLegendTrack.Y) / (double)travel;
            _mapLegendScroll = (int)Math.Round(ratio * _mapLegendMaxScroll);
        }

        /// <summary>Колесо над легендой листает её список, не меняя масштаб карты.</summary>
        private bool TryScrollMapLegend(MouseWheelScrolledEventArgs e)
        {
            if (!_config.ShowMapRoutes || !_state.EnableDisplay) return false;
            if (GetVisibleMapPage() == null) return false;
            if (_worldMapRouteRenderer.LegendBounds.IsEmpty) return false;

            var mouse = new Point((int)e.Position.ScreenPixels.X,
                (int)e.Position.ScreenPixels.Y);
            if (!_worldMapRouteRenderer.LegendBounds.Contains(mouse)) return false;

            if (e.Delta != 0 && _mapLegendMaxScroll > 0)
            {
                _mapLegendScroll = Math.Clamp(_mapLegendScroll - Math.Sign(e.Delta),
                    0, _mapLegendMaxScroll);
            }

            Helper.Input.SuppressScrollWheel();
            return true;
        }

        /// <summary>Показывает имена NPC под курсором карты и подсказку выбора.</summary>
        private void DrawMapRouteTooltip(SpriteBatch batch)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (_worldMapRouteRenderer.LegendBounds.Contains(mouse)) return;

            if (!_worldMapRouteRenderer.TryGetOwnersAt(mouse.X, mouse.Y, out var names))
                return;

            string text = string.Join("\n", names);
            string hint = LocalizationHelper.Get(Helper.Translation, "map.selection.hint");
            if (!string.IsNullOrEmpty(hint))
                text += "\n" + hint;

            IClickableMenu.drawHoverText(batch, text, Game1.smallFont);
        }
    }
}
