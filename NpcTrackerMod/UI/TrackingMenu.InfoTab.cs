using System;
using System.Collections.Generic;
using System.Linq;
using StardewModdingAPI;
using StardewModdingAPI.Utilities;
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
                // Дата форматируется игрой, поэтому сезон и порядок слов локализованы.
                DrawKV(b, T("info.date"),
                    SDate.From(Game1.Date).ToLocaleString(withYear: true), x, ref y);

                string location = Game1.currentLocation?.Name;
                DrawKV(b, T("info.location"),
                    string.IsNullOrEmpty(location) ? "—" : DisplayLocationName(location), x, ref y);
            }
            else
            {
                b.DrawString(Game1.smallFont, T("info.worldNotReady"),
                    new Vector2(x, y), UiColors.InkSoft,
                    0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
                y += 28;
            }

            DrawDivider(b, y + 6); y += 34;

            // Статистика NPC
            DrawSectionHeader(b, T("info.npcStats"), x, y); y += 54;
            DrawKV(b, T("info.tracked"), _registry.TotalNpcList.Count.ToString(), x, ref y);
            DrawKV(b, T("info.inLocation"), (Game1.currentLocation?.characters.Count ?? 0).ToString(), x, ref y);
            DrawKV(b, T("info.selected"),
                _state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0
                    ? _state.SelectedNpcNames.Count.ToString()
                    : T("info.noneSelected"),
                x, ref y);

            if (_state.SwitchTargetNPC && _state.SelectedNpcNames.Count > 0)
            {
                foreach (var sn in _state.SelectedNpcNames.OrderBy(n => n))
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
                b.DrawString(Game1.smallFont, T("info.noData"),
                    new Vector2(x, y), UiColors.InkSoft,
                    0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
                y += 28;
            }
            else
            {
                // Счётчик берётся из i18n: подпись отличается в разных языках.
                // Длинный список модов не должен рисоваться за нижней границей панели.
                foreach (var g in _sourceGroupCache)
                {
                    if (y > BY + BoxH - 60) break;
                    DrawKV(b, g.Item1, T("info.sourceCount", new { count = g.Item2 }), x, ref y);
                }
            }

            DrawDivider(b, y + 8); y += 34;

            // Подсказка влезает только если под список источников осталось место.
            if (y + 54 > BY + BoxH - PAD) return;

            DrawSectionHeader(b, T("info.tip"), x, y); y += 54;
            b.DrawString(Game1.smallFont, T("info.tipText"),
                new Vector2(x, y), UiColors.InkSoft,
                0f, Vector2.Zero, 1f, SpriteEffects.None, 0.87f);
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