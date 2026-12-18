using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {

        // ── Выбор маршрута для пошагового просмотра ──────────────────────────────────

        // Поля шагов идут отдельными строками на всю ширину, подписи стоят в одной колонке.
        private int StepLabelW => (int)Math.Ceiling(Math.Max(
            UiMeasure.Width(Game1.smallFont, "NPC"),
            UiMeasure.Width(Game1.smallFont, T("main.stepVariant")))) + 12;
        private int StepNpcRowY => StepCardY + StepCardH + RoutesStepGap;
        private int StepVarRowY => StepNpcRowY + StepFieldH + RoutesStepGap;
        private int StepFieldX => Frame.Left + StepLabelW;
        private int StepFieldW => Math.Max(90, Frame.Right - StepFieldX);

        /// <summary>Поле выбора NPC для шагов: своя строка на всю ширину.</summary>
        private Rectangle StepNpcPickField() => _mainStep == null
            ? Rectangle.Empty
            : new Rectangle(StepFieldX, StepNpcRowY, StepFieldW, StepFieldH);

        /// <summary>Поле варианта расписания шагов: своя строка на всю ширину.</summary>
        private Rectangle StepNpcDropdownRect() => _mainStep == null
            ? Rectangle.Empty
            : new Rectangle(StepFieldX, StepVarRowY, StepFieldW, StepFieldH);

        // ── Выбор NPC для пошагового просмотра ───────────────────────────────────────

        private bool _stepNpcPickOpen;
        private int  _stepNpcPickScroll;
        private bool _stepNpcPickDragging;
        private readonly List<string> _stepNpcPickValues = new List<string>();
        private int _stepNpcPickVersion = -1;

        /// <summary>Список виден в пошаговом режиме, когда выбран хотя бы один NPC.</summary>
        private bool StepNpcPickVisible() =>
            _state.RouteStepMode
            && _state.SwitchTargetNPC
            && !_state.SwitchGlobalNpcPath
            && _mainStep != null
            && _state.SelectedNpcNames.Count > 0;

        /// <summary>Выбранные NPC по алфавиту: список пересобирается только при смене выбора.</summary>
        private List<string> StepNpcCandidates()
        {
            if (_stepNpcPickVersion != _state.SelectedNpcVersion)
            {
                _stepNpcPickVersion = _state.SelectedNpcVersion;
                _stepNpcPickValues.Clear();
                _stepNpcPickValues.AddRange(_state.SelectedNpcNames);
                // Порядок по подписи, а не ordinal: иначе строчные и русские имена падают в конец.
                NpcListQuery.SortByDisplayName(_stepNpcPickValues, _registry.DisplayNameOf);
                _stepNpcPickScroll = 0;
            }

            return _stepNpcPickValues;
        }

        private Rectangle StepNpcPickListRect() =>
            DropdownLayout.ListRect(StepNpcPickField(), StepNpcCandidates().Count, Frame);

        private int StepNpcPickVisibleRows() =>
            DropdownLayout.VisibleRows(StepNpcPickListRect());

        private int StepNpcPickMaxScroll
        {
            get
            {
                int rows = StepNpcPickVisibleRows();
                return rows <= 0 ? 0 : UiMath.ScrollMax(_stepNpcPickValues.Count, rows);
            }
        }

        private void ScrollStepNpcPick(int delta)
        {
            int rows = StepNpcPickVisibleRows();
            if (rows <= 0)
            {
                _stepNpcPickScroll = 0;
                return;
            }
            _stepNpcPickScroll = UiMath.ClampScroll(_stepNpcPickScroll + delta,
                _stepNpcPickValues.Count, rows);
        }

        private void ApplyStepNpcPickFromY(int y)
        {
            int max = StepNpcPickMaxScroll;
            if (max <= 0) return;

            var track = DropdownLayout.ScrollTrack(StepNpcPickListRect());
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height, _stepNpcPickValues.Count,
                StepNpcPickVisibleRows(), 20);
            _stepNpcPickScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height, thumbH, max);
        }

        /// <summary>Держит выбранного для шагов NPC в видимой части списка.</summary>
        private void EnsureStepNpcPickVisible()
        {
            StepNpcCandidates();

            int index = _stepNpcPickValues.IndexOf(_state.StepNpc);
            if (index < 0) return;

            int visible = StepNpcPickVisibleRows();
            if (visible <= 0)
            {
                _stepNpcPickScroll = 0;
                return;
            }
            if (index < _stepNpcPickScroll) _stepNpcPickScroll = index;
            else if (index >= _stepNpcPickScroll + visible)
                _stepNpcPickScroll = index - visible + 1;

            _stepNpcPickScroll = UiMath.ClampScroll(_stepNpcPickScroll,
                _stepNpcPickValues.Count, visible);
        }

        private void CloseStepNpcPick()
        {
            _stepNpcPickOpen = false;
            _stepNpcPickDragging = false;
        }

        /// <summary>Переключает шаги на другого выбранного NPC.</summary>
        private void SelectStepNpc(string npc)
        {
            if (string.IsNullOrEmpty(npc)) return;

            CloseStepNpcPick();
            if (npc == _state.StepNpc)
            {
                RebuildInteractive();
                return;
            }

            _state.StepNpcName = npc;
            _state.RouteStepIndex = 0;
            _state.RouteStepSnapToTime = true;
            _state.RouteStepScheduleKey = null;
            CloseStepNpcDropdown();
            SyncStepNpcDropdown();
            _tiles.Clear();
            _state.SwitchGetNpcPath = true;
            // Маршруты этого NPC могут быть ещё не построены: просим догрузить.
            _requestNpcRoutes?.Invoke();
            RebuildInteractive();
        }

        private void ToggleStepNpcPick()
        {
            if (!StepNpcPickVisible()) return;

            if (_stepNpcPickOpen)
            {
                CloseStepNpcPick();
            }
            else
            {
                CloseStepNpcDropdown();
                _stepNpcPickOpen = true;
                EnsureStepNpcPickVisible();
            }

            RebuildInteractive();
        }

        /// <summary>Клик по полю NPC и раскрытому списку. true — клик поглощён.</summary>
        private bool ClickStepNpcPick(int x, int y)
        {
            if (!StepNpcPickVisible()) return false;

            var field = StepNpcPickField();

            if (_stepNpcPickOpen)
            {
                var list = StepNpcPickListRect();

                if (StepNpcPickMaxScroll > 0
                    && StepNpcDropdownScrollHitRect(list).Contains(x, y))
                {
                    _stepNpcPickDragging = true;
                    ApplyStepNpcPickFromY(y);
                    return true;
                }

                if (list.Contains(x, y))
                {
                    int row = (y - list.Y - 4) / DropdownLayout.RowH;
                    if (row >= 0 && row < StepNpcPickVisibleRows())
                    {
                        int index = _stepNpcPickScroll + row;
                        if (index < _stepNpcPickValues.Count)
                            SelectStepNpc(_stepNpcPickValues[index]);
                    }
                    return true;
                }

                CloseStepNpcPick();
                RebuildInteractive();
                return true;
            }

            if (!field.Contains(x, y)) return false;

            ToggleStepNpcPick();
            return true;
        }

        /// <summary>Добавляет поле NPC и его строки в геймпад-навигацию.</summary>
        private void AddStepNpcPickInteractive()
        {
            if (!StepNpcPickVisible()) return;

            _interactive.Add((StepNpcPickField(), ToggleStepNpcPick,
                T("main.stepNpc.pick.tip")));
            if (!_stepNpcPickOpen) return;

            var list = StepNpcPickListRect();
            int rows = StepNpcPickVisibleRows();
            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcPickScroll + row;
                if (index >= _stepNpcPickValues.Count) break;

                string npc = _stepNpcPickValues[index];
                _interactive.Add((DropdownLayout.RowRect(list, row), () => SelectStepNpc(npc), npc));
            }
        }

        /// <summary>Список виден в пошаговом режиме при выбранном NPC.</summary>
        private bool StepNpcDropdownVisible() =>
            _state.RouteStepMode
            && _state.SwitchTargetNPC
            && !_state.SwitchGlobalNpcPath
            && _mainStep != null
            && _stepNpcDropdownValues.Count > 0;

        private Rectangle StepNpcDropdownListRect() =>
            DropdownLayout.ListRect(StepNpcDropdownRect(), _stepNpcDropdownValues.Count, Frame);

        private int StepNpcDropdownVisibleRows() =>
            DropdownLayout.VisibleRows(StepNpcDropdownListRect());

        private Rectangle StepNpcDropdownScrollHitRect(Rectangle list) =>
            new Rectangle(list.Right - ScrollPane.Inset - 2, list.Y + 2,
                ScrollPane.Width + 4, Math.Max(1, list.Height - 4));

        private void ApplyStepNpcScrollFromY(int y)
        {
            int max = StepNpcDropdownMaxScroll;
            if (max <= 0) return;

            var track = DropdownLayout.ScrollTrack(StepNpcDropdownListRect());
            if (track.Height <= 0) return;

            int thumbH = UiMath.ThumbHeight(track.Height,
                _stepNpcDropdownValues.Count, StepNpcDropdownVisibleRows(), 20);
            _stepNpcDropdownScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                thumbH, max);
        }

        private int StepNpcDropdownMaxScroll
        {
            get
            {
                int rows = StepNpcDropdownVisibleRows();
                return rows <= 0 ? 0 : UiMath.ScrollMax(_stepNpcDropdownValues.Count, rows);
            }
        }

        private void ScrollStepNpcDropdown(int delta)
        {
            int rows = StepNpcDropdownVisibleRows();
            if (rows <= 0)
            {
                _stepNpcDropdownScroll = 0;
                return;
            }
            _stepNpcDropdownScroll = UiMath.ClampScroll(
                _stepNpcDropdownScroll + delta,
                _stepNpcDropdownValues.Count, rows);
        }

        /// <summary>Держит выбранный маршрут в видимой части списка.</summary>
        private void EnsureStepNpcSelectionVisible()
        {
            int visible = StepNpcDropdownVisibleRows();
            if (visible <= 0)
            {
                _stepNpcDropdownScroll = 0;
                return;
            }
            if (_stepNpcDropdownSelected < _stepNpcDropdownScroll)
                _stepNpcDropdownScroll = _stepNpcDropdownSelected;
            else if (_stepNpcDropdownSelected >= _stepNpcDropdownScroll + visible)
                _stepNpcDropdownScroll = _stepNpcDropdownSelected - visible + 1;

            _stepNpcDropdownScroll = UiMath.ClampScroll(
                _stepNpcDropdownScroll,
                _stepNpcDropdownValues.Count,
                visible);
        }

        /// <summary>Закрывает список маршрутов без изменения выбора.</summary>
        private void CloseStepNpcDropdown()
        {
            _stepNpcDropdownOpen = false;
            _stepNpcDropdownScrollbarDragging = false;
        }

        /// <summary>Собирает список маршрутов только при смене NPC или набора вариантов.</summary>
        private void SyncStepNpcDropdown()
        {
            if (_mainStep == null) return;

            // Варианты относятся к тому NPC, чьи шаги показаны, а не к последнему выбранному.
            string npcName = _state.StepNpc;
            List<string> keys = null;
            if (!string.IsNullOrEmpty(npcName))
                _registry.NpcVariantKeys.TryGetValue(npcName, out keys);

            string activeKey = ActiveScheduleKey(npcName);

            // Ключи не пересобираются каждый кадр: списки и иконки обновляются только при смене источника.
            bool changed = !string.Equals(_stepNpcDropdownNpc, npcName)
                || !ReferenceEquals(_stepNpcDropdownSource, keys)
                || _stepNpcDropdownKeyCount != (keys?.Count ?? 0)
                || !string.Equals(_stepNpcDropdownActiveKey, activeKey)
                || _stepNpcDropdownSeason != Game1.seasonIndex;

            if (changed)
            {
                _stepNpcDropdownNpc = npcName;
                _stepNpcDropdownActiveKey = activeKey;
                _stepNpcDropdownSeason = Game1.seasonIndex;
                _stepNpcDropdownSource = keys;
                _stepNpcDropdownKeyCount = keys?.Count ?? 0;
                _stepNpcDropdownOpen = false;
                _stepNpcDropdownScroll = 0;

                var values = new List<string>();
                var full = new List<string>();
                var shortLabels = new List<string>();
                var icons = new List<VariantIcon[]>();

                // Активный маршрут показывается всегда: без вариантов список не должен исчезать.
                values.Add(null);
                full.Add(T("main.variant.active"));
                shortLabels.Add(T("main.variant.active"));
                icons.Add(ActiveVariantIcons(activeKey));

                if (keys != null)
                {
                    // Список идёт по подписи, которую видит игрок, а не по порядку загрузки расписаний.
                    foreach (string key in VariantKeyOrder.Sort(keys, VariantDisplayName))
                    {
                        values.Add(key);
                        full.Add(VariantDisplayName(key));
                        shortLabels.Add(VariantShortLabel(key));
                        icons.Add(VariantIconsForKey(key));
                    }
                }

                _stepNpcDropdownValues = values;
                _stepNpcDropdownFull = full;
                _stepNpcDropdownShort = shortLabels;
                _stepNpcDropdownIcons = icons;
            }

            if (_stepNpcDropdownValues.Count == 0)
            {
                _stepNpcDropdownSelected = 0;
                return;
            }

            int selected = _stepNpcDropdownValues.IndexOf(_state.SelectedVariantKey);
            if (selected < 0) selected = 0;
            if (selected != _stepNpcDropdownSelected)
            {
                _stepNpcDropdownSelected = selected;
                EnsureStepNpcSelectionVisible();
            }
        }

        /// <summary>Полное название варианта для подсказки.</summary>
        private string VariantDisplayName(string key) =>
            string.IsNullOrEmpty(key) ? T("main.variant.active") : key.Replace('_', ' ');

        /// <summary>Подсказка строки списка: активный маршрут объясняется отдельно.</summary>
        private string VariantTooltip(int index)
        {
            if (index < 0 || index >= _stepNpcDropdownFull.Count)
                return T("main.stepNpc.tip");

            if (index == 0)
            {
                string active = ActiveScheduleKey(_state.StepNpc);
                if (string.IsNullOrEmpty(active))
                    return T("main.variant.active.tipUnknown");

                return T("main.variant.active.tip", new
                {
                    route = active,
                    meaning = VariantMeaning(active)
                });
            }

            string full = _stepNpcDropdownFull[index];
            string meaning = VariantMeaning(full);
            return string.IsNullOrEmpty(meaning)
                ? full
                : T("main.variant.tip", new { route = full, meaning });
        }

        /// <summary>Человеческое объяснение ключа: 11_6 — день 11 и 6 сердец, spring_4 — весна и день 4.</summary>
        private string VariantMeaning(string key)
        {
            if (string.IsNullOrEmpty(key)) return null;

            string lower = key.ToLowerInvariant();
            string[] parts = lower.Split(new[] { '_', ' ', '-', '.' },
                StringSplitOptions.RemoveEmptyEntries);
            var bits = new List<string>();

            bool wedding = parts.Any(p => p == "marriage" || p == "married"
                || p == "wedding" || p == "spouse");
            bool festival = parts.Any(p => p == "festival" || p == "fest"
                || p == "event" || p == "fair")
                || lower.Contains("festival") || lower.Contains("nightmarket")
                || lower.Contains("troutderby") || lower.Contains("squidfest");
            bool desert = lower.Contains("desert") || lower.Contains("deserfestival");

            if (wedding) bits.Add(T("main.variant.meaning.marriage"));
            if (festival) bits.Add(T(desert
                ? "main.variant.meaning.desertFestival"
                : "main.variant.meaning.festival"));

            if (!festival)
            {
                bool hasSeason = TryGetSeasonIndex(parts, out int seasonIndex);
                bool hasWeekday = parts.Any(IsDayOfWeekToken);
                var numbers = parts.Where(p => int.TryParse(p, out _))
                    .Select(int.Parse).ToList();

                int day = 0;
                int hearts = 0;
                if (numbers.Count >= 2)
                {
                    day = numbers[0];
                    hearts = numbers[1];
                }
                else if (numbers.Count == 1)
                {
                    if (hasWeekday) hearts = numbers[0];
                    else day = numbers[0];
                }

                if (hasSeason)
                    bits.Add(DisplayText.Season(
                        parts[Array.FindIndex(parts, IsSeasonToken)], _i18n));
                if (hasWeekday)
                {
                    string dayKey = parts.FirstOrDefault(IsDayOfWeekToken);
                    bits.Add(T("main.weekday." + WeekdayKey(dayKey)));
                }
                if (day > 0)
                    bits.Add(T("main.variant.meaning.day", new { day }));
                if (hearts > 0)
                    bits.Add(T("main.variant.meaning.hearts", new { hearts }));
            }

            if (lower.Contains("rain") || lower.Contains("storm"))
                bits.Add(T("main.variant.meaning.rain"));

            return bits.Count == 0 ? null : string.Join(", ", bits);
        }

        /// <summary>Короткая подпись: убирает длинный ID мода до последней точки.</summary>
        private string VariantShortLabel(string key)
        {
            if (string.IsNullOrEmpty(key)) return T("main.variant.active");

            string[] parts = key.Replace('_', ' ').Split(' ');
            for (int i = 0; i < parts.Length; i++)
            {
                int dot = parts[i].LastIndexOf('.');
                if (dot >= 0 && dot + 1 < parts[i].Length)
                    parts[i] = parts[i].Substring(dot + 1);
            }

            return string.Join(" ", parts);
        }

        /// <summary>Выбирает маршрут из списка и закрывает его.</summary>
        private void SelectStepNpcIndex(int index)
        {
            if (index < 0 || index >= _stepNpcDropdownValues.Count) return;

            _stepNpcDropdownSelected = index;
            CloseStepNpcDropdown();
            SelectVariant(_stepNpcDropdownValues[index]);
            RebuildInteractive();
        }

        /// <summary>Открывает или закрывает список маршрутов из геймпада и мыши.</summary>
        private void ToggleStepNpcDropdown()
        {
            if (!StepNpcDropdownVisible()) return;

            if (_stepNpcDropdownOpen)
            {
                CloseStepNpcDropdown();
            }
            else
            {
                // Два списка одновременно не раскрываются: нижний перекрывал бы верхний.
                CloseStepNpcPick();
                _stepNpcDropdownOpen = true;
                EnsureStepNpcSelectionVisible();
            }

            RebuildInteractive();

            // После раскрытия фокус остаётся на поле: следующее нажатие идёт в строки.
            if (_stepNpcDropdownOpen)
            {
                var field = StepNpcDropdownRect();
                for (int i = 0; i < _interactive.Count; i++)
                {
                    if (_interactive[i].Rect != field) continue;
                    _snapIndex = i;
                    break;
                }
            }
        }

        /// <summary>Добавляет поле и видимые строки списка в геймпад-навигацию.</summary>
        private void AddStepNpcDropdownInteractive()
        {
            if (!StepNpcDropdownVisible()) return;

            _interactive.Add((StepNpcDropdownRect(), ToggleStepNpcDropdown,
                T("main.stepNpc.tip")));
            if (!_stepNpcDropdownOpen) return;

            var list = StepNpcDropdownListRect();
            int rows = StepNpcDropdownVisibleRows();
            for (int row = 0; row < rows; row++)
            {
                int index = _stepNpcDropdownScroll + row;
                if (index >= _stepNpcDropdownValues.Count) break;

                var rect = DropdownLayout.RowRect(list, row);
                int idx = index;
                _interactive.Add((rect, () => SelectStepNpcIndex(idx), VariantTooltip(idx)));
            }
        }

        /// <summary>Обрабатывает клик по полю и раскрытому списку. true — клик поглощён.</summary>
        private bool ClickStepNpcDropdown(int x, int y)
        {
            if (!StepNpcDropdownVisible()) return false;

            var field = StepNpcDropdownRect();

            if (_stepNpcDropdownOpen)
            {
                var list = StepNpcDropdownListRect();
                var track = StepNpcDropdownScrollHitRect(list);
                if (track.Contains(x, y))
                {
                    _stepNpcDropdownScrollbarDragging = true;
                    ApplyStepNpcScrollFromY(y);
                    return true;
                }

                if (list.Contains(x, y))
                {
                    int row = (y - list.Y - 4) / DropdownLayout.RowH;
                    if (row >= 0 && row < StepNpcDropdownVisibleRows())
                        SelectStepNpcIndex(_stepNpcDropdownScroll + row);
                    return true;
                }

                // Клик по полю или мимо списка просто закрывает его.
                CloseStepNpcDropdown();
                RebuildInteractive();
                return true;
            }

            if (!field.Contains(x, y)) return false;

            _stepNpcDropdownOpen = true;
            EnsureStepNpcSelectionVisible();
            RebuildInteractive();
            return true;
        }

    }
}
