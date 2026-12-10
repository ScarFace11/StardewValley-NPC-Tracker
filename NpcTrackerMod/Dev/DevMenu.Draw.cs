using System;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.UI;
using StardewValley;

namespace NpcTrackerMod
{
    public partial class ModEntry
    {
        private sealed partial class DevMenu
        {
            private void DrawOverview(SpriteBatch b)
            {
                int y = _contentTop;
                int maxY = _toolbarTop - 10;
                int x = BX + Pad + 4;
                int lineW = width - Pad * 2 - 8;

                y = DrawSection(b, L("World", "Мир"), y, maxY, x, lineW);
                y = DrawLine(b, L("Location", "Локация") + ": " + (Game1.currentLocation?.Name ?? "—"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Player tile", "Клетка игрока") + ": " +
                    $"{Game1.player?.TilePoint.X}, {Game1.player?.TilePoint.Y}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Time", "Время") + ": " + RouteRenderer.FormatTime(Game1.timeOfDay),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Selection", "Выбор"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("NPC", "NPC") + ": " + (_owner._state.CurrentNpcName ?? "—") +
                    "   " + L("source", "источник") + ": " + CurrentSource(),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Selected", "Выбрано") + ": " +
                    (_owner._state.SelectedNpcNames.Count == 0
                        ? "—"
                        : string.Join(", ", _owner._state.SelectedNpcNames.OrderBy(n => n))),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Step", "Шаг") + ": " +
                    $"{_owner._state.RouteStepIndex + 1}/{_owner._state.RouteStepTotal} " +
                    L("at", "в") + " " + RouteRenderer.FormatTime(_owner._state.RouteStepTime),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Routes", "Маршруты"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Day paths", "Дневные пути") + ": " +
                    $"{_owner._pathStore.DayPaths.Count}   " +
                    L("Timed", "Тайминги") + ": {_owner._pathStore.TimedDayPaths.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Day steps", "Шаги дня") + ": " +
                    $"{_owner._pathStore.TimedDaySteps.Count}   " +
                    L("Variant steps", "Шаги вариантов") + ": {_owner._pathStore.VariantTimedSteps.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Global", "Глобальные") + ": " +
                    $"{_owner._pathStore.GlobalPaths.Count}   " +
                    L("Breaks", "Разрывы") + ": {_owner._pathStore.Breaks.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Tracked", "Отслеживается") + ": " +
                    $"{_owner._registry.TotalNpcList.Count}   " +
                    L("Game NPCs", "NPC игры") + ": {_owner._registry.GameNpcs?.Count ?? 0}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Arrows on tiles", "Стрелок на тайлах") + ": " +
                    $"{_owner._tileRenderer.StepArrows.Count}   " +
                    L("Portrait fallbacks", "Заглушек портретов") + ": {PortraitFallbacks()}",
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Graph", "Граф"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Graph version", "Версия графа") + ": " +
                    $"{_owner._locationMapper.Version}   " +
                    L("Route warp", "Варп маршрута") + ": {WarpInfo()}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Warp graph", "Граф варпов") + ": " +
                    (_owner._debugWarpGraph
                        ? L("on", "вкл")
                        : L("off", "выкл")) + "   " +
                    L("Route warps", "Варпы маршрута") + ": " +
                    (_owner._debugWarpGraphRouteOnly ? L("on", "вкл") : L("off", "выкл")),
                    x, y, lineW, maxY);
            }

            private void DrawRoutes(SpriteBatch b)
            {
                int y = _contentTop;
                int maxY = _toolbarTop - 10;
                int x = BX + Pad + 4;
                int lineW = width - Pad * 2 - 8;

                y = DrawSection(b, L("Current route", "Текущий маршрут"), y, maxY, x, lineW);
                y = DrawLine(b, L("NPC", "NPC") + ": " + (_owner._state.CurrentNpcName ?? "—"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Mode", "Режим") + ": " +
                    (_owner._state.SwitchGlobalNpcPath ? L("file", "весь файл") : L("day", "день")) +
                    "   " + L("targets", "цели") + ": " +
                    (_owner._state.SwitchTargetLocations ? L("all", "все") : L("current", "текущая")),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Step", "Шаг") + ": " +
                    $"{_owner._state.RouteStepIndex + 1}/{_owner._state.RouteStepTotal} " +
                    L("at", "в") + " " + RouteRenderer.FormatTime(_owner._state.RouteStepTime) +
                    "   " + L("variant", "вариант") + ": " + (_owner._state.SelectedVariantKey ?? "—"),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Data", "Данные"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Day paths", "Дневные пути") + ": " +
                    $"{_owner._pathStore.DayPaths.Count}   " +
                    L("Timed", "Тайминги") + ": {_owner._pathStore.TimedDayPaths.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Steps", "Шаги") + ": " +
                    $"{_owner._pathStore.TimedDaySteps.Count}   " +
                    L("Variants", "Варианты") + ": {_owner._pathStore.VariantTimedPaths.Count}",
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Global", "Глобальные") + ": " +
                    $"{_owner._pathStore.GlobalPaths.Count}   " +
                    L("Breaks", "Разрывы") + ": {_owner._pathStore.Breaks.Count}",
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Debug layers", "Отладочные слои"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Grid", "Сетка") + ": " +
                    (_owner._state.DisplayGrid ? L("on", "вкл") : L("off", "выкл")) + "   " +
                    L("Arrows", "Стрелки") + ": " +
                    (_owner._state.ShowStepArrows ? L("on", "вкл") : L("off", "выкл")),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Warp graph", "Граф варпов") + ": " +
                    (_owner._debugWarpGraph ? L("on", "вкл") : L("off", "выкл")) + "   " +
                    L("Route warps", "Варпы маршрута") + ": " +
                    (_owner._debugWarpGraphRouteOnly ? L("on", "вкл") : L("off", "выкл")),
                    x, y, lineW, maxY);
            }

            private void DrawTools(SpriteBatch b)
            {
                int y = _contentTop;
                int maxY = _toolbarTop - 10;
                int x = BX + Pad + 4;
                int lineW = width - Pad * 2 - 8;

                y = DrawSection(b, L("Teleport", "Телепорт"), y, maxY, x, lineW);
                y = DrawLine(b, L("Teleport NPC", "К NPC") + ": " +
                    (_owner._state.CurrentNpcName ?? "—"), x, y, lineW, maxY);
                y = DrawLine(b, L("Route start / end", "Начало / конец маршрута") + ": " +
                    L("requires selected NPC with path data", "нужен выбранный NPC с данными маршрута"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Route warp", "К варпу") + ": " +
                    L("cycles through route breaks", "переключает разрывы маршрута"),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Warp graph", "Граф варпов"), y + 8, maxY, x, lineW);
                y = DrawLine(b, L("Toggle", "Переключатель") + ": " +
                    L("Routes tab", "вкладка «Маршруты»"), x, y, lineW, maxY);
                y = DrawLine(b, L("Arrows", "Стрелки") + ": " +
                    L("from player to each warp; labels show target locations",
                        "от игрока к каждому варпу; подписи показывают целевые локации"),
                    x, y, lineW, maxY);
                y = DrawLine(b, L("Route warps", "Варпы маршрута") + ": " +
                    L("show only warps near the selected route",
                        "показывать только варпы рядом с выбранным маршрутом"),
                    x, y, lineW, maxY);

                y = DrawSection(b, L("Hotkeys", "Клавиши"), y + 8, maxY, x, lineW);
                y = DrawLine(b, "F8 / Esc: " + L("close", "закрыть") +
                    "   Shift: " + L("toggle route-only warps", "переключить только варпы маршрута"),
                    x, y, lineW, maxY);
            }

            private int DrawSection(SpriteBatch b, string text, int y, int maxY, int x, int width)
            {
                if (y > maxY) return y;
                UiTheme.DrawText(b, text, Game1.smallFont,
                    new Vector2(x, y), UiColors.Wood);
                return y + RowH + 6;
            }

            private int DrawLine(SpriteBatch b, string text, int x, int y, int width, int maxY)
            {
                if (y > maxY) return y;
                string shown = UiTextFit.Fit(Game1.smallFont, text, width);
                UiTheme.DrawText(b, shown, Game1.smallFont,
                    new Vector2(x, y), UiColors.InkSoft);
                return y + RowH;
            }

            private void DrawSources(SpriteBatch b)
            {
                var rows = _owner.BuildSourceStats();
                int top = _contentTop;
                int bottom = _toolbarTop - 12;
                int headerY = top;
                int listTop = top + 28;
                int visible = SourceVisibleRows();
                int maxScroll = Math.Max(0, rows.Count - visible);
                _sourceScroll = Math.Clamp(_sourceScroll, 0, maxScroll);

                int nameX = BX + Pad + 4;
                int totalX = BX + width - Pad - 300;
                int portraitX = BX + width - Pad - 210;
                int fallbackX = BX + width - Pad - 100;
                int nameWidth = Math.Max(40, totalX - nameX - 12);

                UiTheme.DrawText(b, L("Source", "Источник"), Game1.smallFont,
                    new Vector2(nameX, headerY), UiColors.Dim);
                UiTheme.DrawText(b, "NPC", Game1.smallFont,
                    new Vector2(totalX, headerY), UiColors.Dim);
                UiTheme.DrawText(b, L("Portraits", "Портреты"), Game1.smallFont,
                    new Vector2(portraitX, headerY), UiColors.Dim);
                UiTheme.DrawText(b, L("Fallbacks", "Заглушки"), Game1.smallFont,
                    new Vector2(fallbackX, headerY), UiColors.Dim);

                int end = Math.Min(rows.Count, _sourceScroll + visible);
                for (int i = _sourceScroll; i < end; i++)
                {
                    var row = rows[i];
                    int y = listTop + (i - _sourceScroll) * SourceRowH;
                    string source = UiTextFit.Fit(Game1.smallFont, row.Source, nameWidth);
                    UiTheme.DrawText(b, source, Game1.smallFont,
                        new Vector2(nameX, y), UiColors.InkSoft);
                    UiTheme.DrawText(b, row.Total.ToString(), Game1.smallFont,
                        new Vector2(totalX, y), UiColors.Ink);
                    UiTheme.DrawText(b, row.Portraits.ToString(), Game1.smallFont,
                        new Vector2(portraitX, y), UiColors.InkSoft);
                    UiTheme.DrawText(b, row.Fallbacks.ToString(), Game1.smallFont,
                        new Vector2(fallbackX, y), row.Fallbacks > 0 ? UiColors.Wood : UiColors.InkSoft);
                }

                if (rows.Count == 0)
                {
                    UiTheme.DrawText(b, L("NPC list is not ready.", "Список NPC ещё не готов."),
                        Game1.smallFont, new Vector2(nameX, listTop), UiColors.Dim);
                }

                if (maxScroll > 0)
                {
                    int trackH = Math.Max(1, visible * SourceRowH);
                    int thumbH = Math.Max(24, trackH * visible / rows.Count);
                    int thumbY = listTop + (trackH - thumbH) * _sourceScroll / maxScroll;
                    UiTheme.DrawScrollbar(b, new Rectangle(BX + width - Pad - 18, listTop, 18, trackH),
                        thumbY, thumbH);
                }

                string footer = rows.Count == 0
                    ? L("Wheel: scroll sources", "Колесо: прокрутка источников")
                    : L($"Rows {_sourceScroll + 1}-{end} of {rows.Count} - wheel: scroll",
                        $"Строки {_sourceScroll + 1}-{end} из {rows.Count} — колесо: прокрутка");
                UiTheme.DrawText(b, footer, Game1.smallFont,
                    new Vector2(nameX, bottom - 20), UiColors.Dim);
            }
        }
    }
}
