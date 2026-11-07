using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Инфо»: текущее состояние мира, статистика NPC, источники.</summary>
    public partial class TrackingMenu
    {
        private void DrawInfoTab(SpriteBatch b)
        {
            int x = BX + PAD + 6;
            int y = BY + 44;

            // Текущее состояние
            DrawSectionHeader(b, T("info.currentState"), x, y); y += 54;
            if (Context.IsWorldReady)
            {
                string season = Game1.currentSeason ?? "—";
                DrawKV(b, T("info.date"),
                    $"{Capitalize(season)}, {Game1.dayOfMonth}, {Game1.year}", x, ref y);
                DrawKV(b, T("info.location"),
                    Game1.currentLocation?.Name ?? "—", x, ref y);
            }
            else
            {
                DrawTextScaled(b, Game1.dialogueFont, T("info.worldNotReady"),
                    new Vector2(x, y), 0.62f, UiColors.InkSoft);
                y += 28;
            }

            DrawDivider(b, y + 6); y += 34;

            // Статистика NPC
            DrawSectionHeader(b, T("info.npcStats"), x, y); y += 54;
            DrawKV(b, T("info.tracked"), _registry.TotalNpcList.Count.ToString(), x, ref y);
            DrawKV(b, T("info.inLocation"), (Game1.currentLocation?.characters.Count ?? 0).ToString(), x, ref y);
            DrawKV(b, T("info.selected"),
                _state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0
                    ? _registry.SelectedNpcNames.Count.ToString()
                    : T("info.noneSelected"),
                x, ref y);

            if (_state.SwitchTargetNPC && _registry.SelectedNpcNames.Count > 0)
            {
                foreach (var sn in _registry.SelectedNpcNames.OrderBy(n => n))
                {
                    DrawKV(b, "  •", sn, x, ref y);
                    if (y > BY + BoxH - 60) break;
                }
            }

            DrawDivider(b, y + 6); y += 34;

            // Источники NPC
            DrawSectionHeader(b, T("info.bySource"), x, y); y += 54;

            // Пересчитываем группировку только при изменении состава источников, а не каждый кадр пока открыто меню.
            if (_sourceGroupCache == null || _sourceGroupCacheCount != _registry.NpcModSource.Count)
            {
                _sourceGroupCache = BuildSourceGroups();
                _sourceGroupCacheCount = _registry.NpcModSource.Count;
            }

            if (_sourceGroupCache.Count == 0)
            {
                DrawTextScaled(b, Game1.dialogueFont, T("info.noData"),
                    new Vector2(x, y), 0.62f, UiColors.InkSoft);
                y += 28;
            }
            else
            {
                // Используем Item1 и Item2 для доступа к полям кортежа
                foreach (var g in _sourceGroupCache)
                    DrawKV(b, g.Item1, $"{g.Item2} NPC", x, ref y);
            }

            DrawDivider(b, y + 8); y += 34;

            DrawSectionHeader(b, T("info.tip"), x, y); y += 54;
            DrawTextScaled(b, Game1.dialogueFont, T("info.tipText"),
                new Vector2(x, y), 0.62f, UiColors.InkSoft);
        }

        /// <summary>Строит список пар (источник, количество NPC) для вкладки «Инфо». Вызывается только при изменении NpcModSource, а не каждый кадр.</summary>
        private List<(string Source, int Count)> BuildSourceGroups()
        {
            var dict = new Dictionary<string, int>();
            foreach (var kvp in _registry.NpcModSource)
            {
                if (dict.TryGetValue(kvp.Value, out int cnt))
                    dict[kvp.Value] = cnt + 1;
                else
                    dict[kvp.Value] = 1;
            }

            var list = new List<(string Source, int Count)>(dict.Count);
            foreach (var kvp in dict)
                list.Add((kvp.Key, kvp.Value));

            // Сортируем по имени источника без LINQ-аллокаций.
            list.Sort((a, b) => string.Compare(a.Source, b.Source, StringComparison.Ordinal));
            return list;
        }
    }
}