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

        // Полоса подписи превью: та же бумага, что у ванильных табличек.
        private static readonly Color StripPaper = new Color(246, 233, 200);

        /// <summary>Превью показывает живую позицию NPC с наведённого портрета, а не локацию игрока.</summary>
        private void UpdatePreviewTarget(NpcCardData card)
        {
            NPC npc = card?.Npc;

            if (npc?.currentLocation != null)
            {
                _previewLocation = npc.currentLocation.Name;
                // Тайл по центру спрайта: так же мир ставит клетку позиции NPC.
                int half = Game1.tileSize / 2;
                _previewTile = new Point(
                    (int)Math.Floor((npc.Position.X + half) / Game1.tileSize),
                    (int)Math.Floor((npc.Position.Y + half) / Game1.tileSize));
                return;
            }

            // Живого NPC нет — показываем тайл, на котором открыт инспектор.
            _previewLocation = _locationName;
            _previewTile = _tile;
        }

        /// <summary>Окно превью рядом с курсором: справа от портрета, а если не влезает — слева.</summary>
        private Rectangle MapPreviewPanelRect()
        {
            int panelW = Math.Min(320, Game1.uiViewport.Width - 16);
            int innerW = panelW - 24;
            int innerH = MathHelper.Clamp(
                (int)Math.Round(innerW * (float)PreviewTilesH() / _previewTilesW), 96, 260);
            int panelH = innerH + 24 + 34;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int x = mouse.X + 28;
            if (x + panelW > Game1.uiViewport.Width - 8)
                x = mouse.X - panelW - 28;

            x = MathHelper.Clamp(x, 8, Math.Max(8, Game1.uiViewport.Width - panelW - 8));
            int y = MathHelper.Clamp(mouse.Y - 24, 8,
                Math.Max(8, Game1.uiViewport.Height - panelH - 8));

            return new Rectangle(x, y, panelW, panelH);
        }

        /// <summary>Высота кадра в тайлах: те же пропорции, что у окна превью.</summary>
        private int PreviewTilesH() => Math.Max(4, (int)Math.Round(_previewTilesW * 5f / 8f));

        /// <summary>Окно превью: небольшой участок карты вокруг NPC, сам NPC и подпись его локации.</summary>
        private void DrawMapPreview(SpriteBatch b)
        {
            if (_previewIndex < 0 || _previewIndex >= _npcData.Count) return;

            UpdatePreviewTarget(_npcData[_previewIndex]);

            var texture = LocationMapPreview.Texture;
            int mapW = LocationMapPreview.MapWidth;
            int mapH = LocationMapPreview.MapHeight;

            var panel = MapPreviewPanelRect();
            var inner = new Rectangle(panel.X + 12, panel.Y + 12,
                panel.Width - 24, panel.Height - 24 - 34);

            int mapTilesW = Math.Max(1, mapW / 16);
            int mapTilesH = Math.Max(1, mapH / 16);

            // Кадр следует масштабу колеса; тайл NPC держим в центре, у краёв карты кадр прижимается к границе.
            int cropW = Math.Min(mapTilesW, _previewTilesW);
            int cropH = Math.Min(mapTilesH,
                Math.Max(3, (int)Math.Round(cropW * (float)inner.Height / Math.Max(1, inner.Width))));
            int cropX = Math.Clamp(_previewTile.X - cropW / 2, 0, Math.Max(0, mapTilesW - cropW));
            int cropY = Math.Clamp(_previewTile.Y - cropH / 2, 0, Math.Max(0, mapTilesH - cropH));
            var source = new Rectangle(cropX * 16, cropY * 16, cropW * 16, cropH * 16);

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                panel.X, panel.Y, panel.Width, panel.Height, Color.White, 1f, false);

            if (texture != null
                && LocationMapPreview.BuiltLocation == _previewLocation
                && source.Right <= mapW && source.Bottom <= mapH)
            {
                b.Draw(texture, inner, source, Color.White);

                // Маршруты лежат на карте под спрайтом NPC, как слой пола в мире.
                DrawPreviewRoute(b, inner, source);

                // Техническую рамку заменил сам житель: в превью видно NPC, а не метку его тайла.
                DrawPreviewNpc(b, inner, source);
            }
            else
            {
                string empty = T("inspect.map.unavailable");
                var sz = Game1.smallFont.MeasureString(empty);
                UiTheme.DrawText(b, empty, Game1.smallFont,
                    new Vector2(inner.X + (inner.Width - sz.X) / 2f,
                                inner.Y + (inner.Height - sz.Y) / 2f),
                    UiColors.InkSoft);
            }

            // Подпись локации NPC в нижней полосе, как на ванильных табличках.
            var strip = new Rectangle(inner.X, inner.Bottom + 2, inner.Width, 28);
            b.Draw(Game1.staminaRect, strip, StripPaper);

            // Знак колеса стоит у правого края, поэтому имя локации занимает всё остальное место.
            var hint = new Rectangle(strip.Right - 24, strip.Y + 5, 18, 18);
            var label = new Rectangle(strip.X + 5, strip.Y,
                Math.Max(1, hint.X - strip.X - 11), strip.Height);
            UiText.Draw(b, Game1.smallFont, DisplayLocation(_previewLocation), label,
                UiColors.Ink, UiTextAlign.Center, 1f, true, 0f, full => _lineTip = full);

            DrawWheelHintIcon(b, hint);
        }

        /// <summary>Знак «колесо мыши»: корпус с колесом и стрелки вверх-вниз справа.</summary>
        private static void DrawWheelHintIcon(SpriteBatch b, Rectangle area)
        {
            int x = area.X;
            int y = area.Y;

            // Корпус мыши 10×14 со скруглёнными углами.
            b.Draw(Game1.staminaRect, new Rectangle(x + 2, y + 1, 8, 16), UiColors.Ink);
            b.Draw(Game1.staminaRect, new Rectangle(x + 1, y + 3, 10, 12), UiColors.Ink);

            // Колесо — прорезь цветом полосы, чтобы знак читался без подписи.
            b.Draw(Game1.staminaRect, new Rectangle(x + 5, y + 4, 2, 5), StripPaper);

            // Стрелки прокрутки справа от корпуса.
            b.Draw(Game1.staminaRect, new Rectangle(x + 15, y + 4, 2, 1), UiColors.Ink);
            b.Draw(Game1.staminaRect, new Rectangle(x + 14, y + 5, 4, 3), UiColors.Ink);
            b.Draw(Game1.staminaRect, new Rectangle(x + 14, y + 10, 4, 3), UiColors.Ink);
            b.Draw(Game1.staminaRect, new Rectangle(x + 15, y + 13, 2, 1), UiColors.Ink);
        }

        /// <summary>Рисует тайлы всех маршрутов, которые сейчас видны в мире, тем же цветом.</summary>
        private void DrawPreviewRoute(SpriteBatch b, Rectangle inner, Rectangle source)
        {
            var tiles = PreviewRouteTiles();
            if (tiles.Count == 0) return;

            float scale = inner.Width / (float)source.Width;
            // Не приглушаем RGB: иначе светло-зелёный маршрут становится тёмно-зелёным.
            Color color = new Color((int)_routeColor.R, (int)_routeColor.G, (int)_routeColor.B, 190);

            foreach (var tile in tiles)
            {
                // Соседние тайлы делят округлённые границы, поэтому при дробном масштабе нет щелей и наложений.
                int left = inner.X + (int)Math.Round((tile.X * 16 - source.X) * scale);
                int right = inner.X + (int)Math.Round(((tile.X + 1) * 16 - source.X) * scale);
                int top = inner.Y + (int)Math.Round((tile.Y * 16 - source.Y) * scale);
                int bottom = inner.Y + (int)Math.Round(((tile.Y + 1) * 16 - source.Y) * scale);
                var dest = new Rectangle(left, top, Math.Max(1, right - left), Math.Max(1, bottom - top));

                var visible = Rectangle.Intersect(dest, inner);
                if (visible.Width > 0 && visible.Height > 0)
                    b.Draw(Game1.staminaRect, visible, color);
            }
        }

        /// <summary>Собирает тайлы всех маршрутов, которые сейчас отображаются в мире.</summary>
        private HashSet<TilePoint> PreviewRouteTiles()
        {
            string key = PreviewRouteKey();
            if (string.Equals(key, _previewRouteKey, StringComparison.Ordinal))
                return _previewRouteTiles;

            _previewRouteKey = key;
            _previewRouteTiles.Clear();
            if (string.IsNullOrEmpty(_previewLocation)) return _previewRouteTiles;

            // В пошаговом режиме мир показывает только выбранного для шагов NPC.
            if (_state.RouteStepMode && !_state.SwitchGlobalNpcPath)
            {
                AddPreviewRouteTiles(_previewRouteTiles, _state.StepNpc);
                return _previewRouteTiles;
            }

            if (_state.SwitchTargetNPC)
            {
                foreach (string name in _state.SelectedNpcNames)
                    AddPreviewRouteTiles(_previewRouteTiles, name);
                return _previewRouteTiles;
            }

            foreach (string name in _registry.TotalNpcList)
                AddPreviewRouteTiles(_previewRouteTiles, name);

            return _previewRouteTiles;
        }

        /// <summary>Ключ пересборки тайлов: меняется вместе с маршрутом, выбором и кадром.</summary>
        private string PreviewRouteKey() => string.Join("|",
            KeyText.Format(_previewLocation),
            _registry.Store.Revision,
            _selectionSignature,
            _state.SwitchTargetNPC,
            KeyText.Format(_state.CurrentNpcName),
            KeyText.Format(_state.StepNpcName),
            _state.SwitchGlobalNpcPath,
            _state.RouteStepMode,
            _state.RouteStepIndex,
            _state.TimeFilter,
            KeyText.Format(_state.SelectedVariantKey),
            _registry.TotalNpcList.Count,
            _config?.NpcRouteStylesVersion ?? 0);

        /// <summary>Добавляет в набор тайлы маршрута одного NPC для текущей локации превью.</summary>
        private void AddPreviewRouteTiles(HashSet<TilePoint> result, string npcName)
        {
            if (result == null || string.IsNullOrEmpty(npcName)
                || string.IsNullOrEmpty(_previewLocation)) return;
            if (RouteStyle.IsHidden(_config, npcName, _state.SelectedNpcNames.Contains(npcName)))
                return;

            RouteTileSelection selection = RouteTileSelector.Select(
                _registry.Store, _state, npcName, _previewRouteBuffer);
            if (!selection.HasSegments) return;

            var segments = selection.Segments;
            // В дневном режиме превью сохраняет старый fallback на global, если локации нет в дне.
            if (selection.Mode == RouteTileMode.Day
                && !segments.ContainsKey(_previewLocation)
                && selection.FallbackSegments != null)
                segments = selection.FallbackSegments;

            if (segments.TryGetValue(_previewLocation, out var tiles) && tiles != null)
                result.UnionWith(tiles);
        }

        /// <summary>Рисует NPC в кадре превью тем же кадром спрайта, что видит игрок в мире.</summary>
        private void DrawPreviewNpc(SpriteBatch b, Rectangle inner, Rectangle source)
        {
            var sprite = _npcData[_previewIndex].Npc?.Sprite;
            if (sprite?.Texture == null) return;

            var frame = sprite.SourceRect;
            if (frame.Width <= 0 || frame.Height <= 0) return;

            float scale = inner.Width / (float)source.Width;

            // Спрайт стоит по центру тайла и прижат низом к его нижней границе, как в игре.
            int mapX = _previewTile.X * 16 + (16 - frame.Width) / 2;
            int mapY = _previewTile.Y * 16 + 16 - frame.Height;

            var dest = new Rectangle(
                inner.X + (int)Math.Round((mapX - source.X) * scale),
                inner.Y + (int)Math.Round((mapY - source.Y) * scale),
                Math.Max(4, (int)Math.Round(frame.Width * scale)),
                Math.Max(6, (int)Math.Round(frame.Height * scale)));

            // Спрайт у края кадра обрезаем: рисовать его поверх рамки окна нельзя.
            var visible = Rectangle.Intersect(dest, inner);
            if (visible.Width <= 0 || visible.Height <= 0) return;

            var srcPart = new Rectangle(
                Math.Max(0, frame.X + (int)((visible.X - dest.X) / scale)),
                Math.Max(0, frame.Y + (int)((visible.Y - dest.Y) / scale)),
                Math.Max(1, (int)Math.Round(visible.Width / scale)),
                Math.Max(1, (int)Math.Round(visible.Height / scale)));

            srcPart.Width  = Math.Min(srcPart.Width,  sprite.Texture.Width  - srcPart.X);
            srcPart.Height = Math.Min(srcPart.Height, sprite.Texture.Height - srcPart.Y);
            if (srcPart.Width <= 0 || srcPart.Height <= 0) return;

            b.Draw(sprite.Texture, visible, srcPart, Color.White);
    }
    }
}
