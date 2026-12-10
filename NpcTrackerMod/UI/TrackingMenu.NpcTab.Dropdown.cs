using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {

        // ── Список фильтра и сортировки: мышь, клавиатура и геймпад ───────────────────

        private Rectangle NpcDropdownFieldRect() =>
            _npcDropdown == NpcDropdownKind.Mod ? NpcModBtnRect() : NpcSortBtnRect();

        private Rectangle NpcDropdownRect() =>
            DropdownLayout.ListRect(NpcDropdownFieldRect(), _npcDropdownValues.Count, Frame);

        private int NpcDropdownVisibleRows() => DropdownLayout.VisibleRows(NpcDropdownRect());

        private int NpcDropdownMaxScroll =>
            UiMath.ScrollMax(_npcDropdownValues.Count, NpcDropdownVisibleRows());

        /// <summary>Открывает список под полем и тем же действием закрывает его.</summary>
        private void ToggleNpcDropdown(NpcDropdownKind kind)
        {
            if (_npcDropdown == kind)
            {
                CloseNpcDropdown();
                return;
            }

            _npcDropdown = kind;
            _npcDropdownValues.Clear();

            if (kind == NpcDropdownKind.Mod)
            {
                SyncModFilterValues();
                _npcDropdownValues.AddRange(_modFilterValues);
                _npcDropdownIndex = _npcTable.ModFilter == null
                    ? 0 : Math.Max(0, _modFilterValues.IndexOf(_npcTable.ModFilter));
            }
            else
            {
                foreach (string key in NpcTableModel.SortKeys)
                    _npcDropdownValues.Add(T(key));
                _npcDropdownIndex = _npcTable.SortMode;
            }

            _npcDropdownIndex = MathHelper.Clamp(_npcDropdownIndex, 0,
                Math.Max(0, _npcDropdownValues.Count - 1));
            EnsureNpcDropdownVisible();
            RebuildInteractive();
        }

        private void CloseNpcDropdown()
        {
            if (_npcDropdown == NpcDropdownKind.None) return;

            _npcDropdown = NpcDropdownKind.None;
            _npcDropdownValues.Clear();
            _npcDropdownScroll = 0;
            RebuildInteractive();
        }

        private void MoveNpcDropdown(int delta)
        {
            if (_npcDropdown == NpcDropdownKind.None || _npcDropdownValues.Count == 0) return;

            _npcDropdownIndex = UiMath.WrapIndex(_npcDropdownIndex, delta, _npcDropdownValues.Count);
            EnsureNpcDropdownVisible();
            Game1.playSound("smallSelect");
        }

        /// <summary>Держит подсвеченную строку в видимой части раскрытого списка.</summary>
        private void EnsureNpcDropdownVisible()
        {
            int visible = NpcDropdownVisibleRows();
            if (visible <= 0)
            {
                _npcDropdownScroll = 0;
                return;
            }
            if (_npcDropdownIndex < _npcDropdownScroll) _npcDropdownScroll = _npcDropdownIndex;
            else if (_npcDropdownIndex >= _npcDropdownScroll + visible)
                _npcDropdownScroll = _npcDropdownIndex - visible + 1;

            _npcDropdownScroll = UiMath.ClampScroll(_npcDropdownScroll,
                _npcDropdownValues.Count, visible);
        }

        /// <summary>Применяет пункт списка: фильтр модов или режим сортировки.</summary>
        private void ApplyNpcDropdown(int index)
        {
            if (_npcDropdown == NpcDropdownKind.None || index < 0 || index >= _npcDropdownValues.Count)
                return;

            if (_npcDropdown == NpcDropdownKind.Mod)
            {
                // Первый пункт — «все моды»: фильтр снимается.
                string mod = index == 0 ? null : _npcTable.ModGroups[index - 1];
                _npcTable.ModFilter = mod;
                _npcTable.AvailableOnly = false;
            }
            else
            {
                _npcTable.SortMode = index;
                SaveNpcFilters();
            }

            _npcDropdown = NpcDropdownKind.None;
            _npcDropdownValues.Clear();
            _npcDropdownScroll = 0;
            RebuildNpcFilter();
        }

        /// <summary>Клик по открытому списку: строка выбирает, клик мимо закрывает.</summary>
        private bool ClickNpcDropdown(int x, int y)
        {
            if (_npcDropdown == NpcDropdownKind.None) return false;

            var list = NpcDropdownRect();
            if (list.Contains(x, y))
            {
                int row = (y - list.Y - 4) / DropdownLayout.RowH;
                int index = _npcDropdownScroll + row;
                if (row >= 0 && row < NpcDropdownVisibleRows() && index < _npcDropdownValues.Count)
                    ApplyNpcDropdown(index);
                return true;
            }

            CloseNpcDropdown();
            return true;
        }

        /// <summary>Стрелки, Enter и Esc внутри списка, открытого фокусом.</summary>
        private bool HandleNpcDropdownKey(Microsoft.Xna.Framework.Input.Keys key)
        {
            if (_npcDropdown == NpcDropdownKind.None) return false;

            switch (key)
            {
                case Microsoft.Xna.Framework.Input.Keys.Up:
                    MoveNpcDropdown(-1);
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Down:
                    MoveNpcDropdown(+1);
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Enter:
                case Microsoft.Xna.Framework.Input.Keys.Space:
                    ApplyNpcDropdown(_npcDropdownIndex);
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Escape:
                    CloseNpcDropdown();
                    return true;
                case Microsoft.Xna.Framework.Input.Keys.Tab:
                    // Tab уводит фокус с поля: список больше не к чему привязать.
                    CloseNpcDropdown();
                    return false;
                default:
                    return false;
            }
        }

        /// <summary>Строки открытого списка участвуют в геймпад-навигации, как списки Routes.</summary>
        private void AddNpcDropdownInteractive()
        {
            if (_npcDropdown == NpcDropdownKind.None) return;

            var list = NpcDropdownRect();
            for (int row = 0; row < NpcDropdownVisibleRows(); row++)
            {
                int index = _npcDropdownScroll + row;
                if (index >= _npcDropdownValues.Count) break;

                int idx = index;
                _interactive.Add((DropdownLayout.RowRect(list, row), () => ApplyNpcDropdown(idx),
                    _npcDropdownValues[index]));
            }
        }

        /// <summary>Раскрытый фокусом список поверх строк: та же плашка, что у списков мыши.</summary>
        private void DrawNpcDropdown(SpriteBatch b)
        {
            if (_npcDropdown == NpcDropdownKind.None || _npcDropdownValues.Count == 0) return;

            var list = NpcDropdownRect();
            if (list.Height <= 8) return;

            IClickableMenu.drawTextureBox(b, Game1.mouseCursors, OptionsDropDown.dropDownBGSource,
                list.X, list.Y, list.Width, list.Height, Color.White, 4f, false);

            int rows = NpcDropdownVisibleRows();
            if (rows <= 0) return;
            _npcDropdownScroll = UiMath.ClampScroll(_npcDropdownScroll,
                _npcDropdownValues.Count, rows);

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            for (int row = 0; row < rows; row++)
            {
                int index = _npcDropdownScroll + row;
                if (index >= _npcDropdownValues.Count) break;

                var rect = DropdownLayout.RowRect(list, row);
                if (rect.Bottom > list.Bottom - 4) break;

                if (index == _npcDropdownIndex)
                    UiTheme.DrawRowFill(b, rect, UiColors.RowCurrent);
                else if (rect.Contains(mouse))
                    UiTheme.DrawRowFill(b, rect, UiColors.RowHover);

                string full = _npcDropdownValues[index];
                string shown = UiText.Fit(Game1.smallFont, full, Math.Max(20, rect.Width - 16));
                UiText.Draw(b, Game1.smallFont, shown, rect,
                    UiColors.Ink, UiTextAlign.Left, 1f, true, 0.88f, null);

                // Обрезанную строку подсказка показывает целиком, как поле фильтра.
                if (shown != full && rect.Contains(mouse)) _hoverText = full;
            }

            int maxScroll = NpcDropdownMaxScroll;
            if (maxScroll <= 0) return;

            var track = DropdownLayout.ScrollTrack(list);
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _npcDropdownValues.Count, rows, 20);
            int thumbY = UiMath.ThumbY(track.Y, track.Height, thumbH, _npcDropdownScroll, maxScroll);
            UiTheme.DrawScrollbar(b, track, thumbY, thumbH);
    }
    }
}
