using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Меню-инспектор тайла маршрута. Открывается по клику на любой тайл, через который проходит хотя бы один NPC.</summary>
    public class TileInspectMenu : IClickableMenu
    {
        // ── Размеры ───────────────────────────────────────────────────────────────
        private const int BOX_W_MAX = 720;
        private const int PAD       = 20;
        private const int HEADER_H  = 92;
        private const int CARD_H    = 240;
        // На 1440p и выше окно не должно оставаться трёхкарточным: потолок выше, низ окна всё равно держит VisibleCards.
        private const int CARD_MAX  = 5;
        private const int BTN_H     = 32;

        // Место справа под полоску прокрутки, чтобы карточки не упирались в неё.
        private const int SCROLL_RESERVE = 26;

        private int BoxW => width;

        /// <summary>Сколько карточек влезает по высоте окна: на маленьком экране показываем меньше.</summary>
        private int VisibleCards =>
            MathHelper.Clamp((Game1.uiViewport.Height - HEADER_H - 44) / CARD_H, 1, CARD_MAX);

        /// <summary>Высота меню зависит от числа NPC и от высоты окна.</summary>
        private int BoxH =>
            HEADER_H + 8
            + Math.Min(_npcData.Count, VisibleCards) * CARD_H
            + (_npcData.Count > VisibleCards ? 26 : 8);

        // ── Зависимости ───────────────────────────────────────────────────────────
        private readonly IMonitor _monitor;
        private readonly ModState _state;
        private readonly NpcRegistry _registry;
        private readonly ITranslationHelper _i18n;

        /// <summary>Callback, переключающий NPC в множестве выбранных. Реализован в ModEntry.</summary>
        private readonly Action<string> _onToggleNpc;

        /// <summary>Открывает главное меню с этим NPC (кнопка «Меню» на карточке).</summary>
        private readonly Action<string> _onOpenInMenu;

        // ── Данные ────────────────────────────────────────────────────────────────
        private readonly Point _tile;

        /// <summary>Внутреннее имя локации тайла (для бейджа «здесь сейчас»).</summary>
        private readonly string _locationName;

        private readonly List<NpcCardData> _npcData;

        // ── Скролл ────────────────────────────────────────────────────────────────
        private int _scrollOffset;
        private bool _draggingScroll;

        // Полный текст обрезанной строки карточки под курсором.
        private string _lineTip;

        // ── Навигация с клавиатуры/геймпада ───────────────────────────────────────
        private readonly List<(Rectangle Rect, Action Action)> _interactive
            = new List<(Rectangle, Action)>();
        private int  _snapIndex;
        private bool _snapVisible;

        // ── Раскрытый список расписания ────────────────────────────────────────────
        private int _scheduleCard = -1;
        private int _scheduleDetailRow = -1;

        // ── Превью карты ──────────────────────────────────────────────────────────
        private string _previewLocation;
        private Point  _previewTile;

        // Карточка под курсором, чей портрет показывает карту; -1 — превью скрыто.
        private int _previewIndex = -1;

        // Карту в инспекторе можно выключить в настройках.
        private readonly bool _showMapPreview;

        // Ширина кадра превью в тайлах: колесо мыши приближает и отдаляет в этих пределах.
        private const int PREVIEW_TILES_MIN  = 7;
        private const int PREVIEW_TILES_MAX  = 33;
        private const int PREVIEW_TILE_STEP  = 2;
        private int _previewTilesW = 13;

        // ── Кнопка закрытия ───────────────────────────────────────────────────────
        private ClickableTextureComponent _closeBtn;

        // Короткие ссылки
        private int BX => xPositionOnScreen;
        private int BY => yPositionOnScreen;

        // ── Конструктор ───────────────────────────────────────────────────────────

        public TileInspectMenu(
            IMonitor monitor,
            ModState state,
            NpcRegistry registry,
            Point tile,
            List<(string NpcName, string TimeInfo)> owners,
            List<NPC> gameNpcs,
            ITranslationHelper i18n = null,
            Action<string> onToggleNpc = null,
            string locationName = null,
            Action<string> onOpenInMenu = null,
            bool showMapPreview = true)
            : base(0, 0, BOX_W_MAX, 0)
        {
            _monitor     = monitor  ?? throw new ArgumentNullException(nameof(monitor));
            _state       = state    ?? throw new ArgumentNullException(nameof(state));
            _registry    = registry ?? throw new ArgumentNullException(nameof(registry));
            _i18n        = i18n;
            _tile        = tile;
            _locationName = locationName;
            _onToggleNpc = onToggleNpc;
            _onOpenInMenu = onOpenInMenu;
            _showMapPreview = showMapPreview;

            _npcData = BuildNpcData(owners, gameNpcs ?? new List<NPC>());

            InitPosition();
        }

        // ── Локализация ───────────────────────────────────────────────────────────

        /// <summary>Возвращает перевод по ключу с необязательными токенами.</summary>
        private string T(string key, object tokens = null) =>
            LocalizationHelper.Get(_i18n, key, tokens);

        // ── Инициализация ─────────────────────────────────────────────────────────

        private void InitPosition()
        {
            width  = Math.Min(BOX_W_MAX, Math.Max(300, Game1.uiViewport.Width - 16));
            height = BoxH;

            xPositionOnScreen = Math.Max(8,
                Math.Min((Game1.uiViewport.Width - width) / 2,
                         Math.Max(8, Game1.uiViewport.Width - width - 8)));
            yPositionOnScreen = Math.Max(8,
                Math.Min((Game1.uiViewport.Height - height) / 2,
                         Math.Max(8, Game1.uiViewport.Height - height - 8)));

            _scrollOffset = UiMath.ClampScroll(_scrollOffset, _npcData.Count, VisibleCards);

            _closeBtn = new ClickableTextureComponent(
                new Rectangle(BX + width - 50, BY + 8, 44, 44),
                Game1.mouseCursors, new Rectangle(337, 494, 12, 12), 3.5f);

            RebuildInteractive();
        }

        // ── Сборка данных карточек ────────────────────────────────────────────────

        private List<NpcCardData> BuildNpcData(
            List<(string NpcName, string TimeInfo)> owners,
            List<NPC> gameNpcs)
        {
            var result = new List<NpcCardData>();

            foreach (var (npcName, timeInfo) in owners)
            {
                // Пустое имя сломало бы карточку: SeekByName вернул бы первого NPC без имени.
                if (string.IsNullOrEmpty(npcName)) continue;

                var npc = gameNpcs.FirstOrDefault(n => n?.Name == npcName);

                _registry.NpcModSource.TryGetValue(npcName, out string source);

                result.Add(new NpcCardData
                {
                    Name     = npcName,
                    TimeInfo = timeInfo,
                    Source   = source ?? "—",
                    Npc      = npc,
                    Schedule = BuildSchedule(npc, npcName),
                    Steps    = BuildSteps(npc, npcName),
                    Portrait = npc?.Portrait
                });
            }

            return result;
        }

        /// <summary>Расписание из данных МОДА (то, что реально отрисовано на карте): вариант, если выбран и построен, иначе дневные тайминговые пути.</summary>
        private List<ScheduleSpan> BuildSchedule(NPC npc, string npcName)
        {
            var raw   = new List<(int Time, string Location)>();
            var store = _registry.Store;

            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timed = null;

            string variant = _state.SelectedVariantKey;
            if (!string.IsNullOrEmpty(variant)
                && store.VariantTimedPaths.TryGetValue(npcName, out var vp)
                && vp.TryGetValue(variant, out timed))
            {
                // Активный вариант — тот же источник, что и у пошагового рендерера.
            }
            else if (store.TimedDayPaths.TryGetValue(npcName, out timed))
            {
                // Активное дневное расписание.
            }

            if (timed != null)
            {
                var keys = new List<int>(timed.Keys);
                keys.Sort();

                foreach (int t in keys)
                {
                    foreach (string loc in timed[t].Keys.OrderBy(l => l, StringComparer.Ordinal))
                        raw.Add((t, DisplayLocation(loc)));
                }
                return ScheduleSpanGrouper.Group(raw);
            }

            // Фолбэк: у мода нет данных — показываем сырое игровое расписание.
            if (npc?.Schedule != null)
            {
                foreach (int t in npc.Schedule.Keys.OrderBy(k => k))
                {
                    var entry = npc.Schedule[t];
                    raw.Add((t, DisplayLocation(entry.targetLocationName ?? "?")));
                }
            }

            return ScheduleSpanGrouper.Group(raw);
        }

        /// <summary>Полное расписание шагами: время и все локации этого слота, с внутренними именами.</summary>
        private List<ScheduleStep> BuildSteps(NPC npc, string npcName)
        {
            var steps = new List<ScheduleStep>();
            var store = _registry.Store;

            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timed = null;

            string variant = _state.SelectedVariantKey;
            if (!string.IsNullOrEmpty(variant)
                && store.VariantTimedPaths.TryGetValue(npcName, out var vp)
                && vp.TryGetValue(variant, out timed))
            {
                // Активный вариант.
            }
            else if (store.TimedDayPaths.TryGetValue(npcName, out timed))
            {
                // Активное дневное расписание.
            }

            if (timed != null)
            {
                foreach (int t in timed.Keys.OrderBy(k => k))
                {
                    var step = new ScheduleStep { Time = t };
                    foreach (string loc in timed[t].Keys.OrderBy(l => l, StringComparer.Ordinal))
                    {
                        if (string.IsNullOrEmpty(loc)) continue;
                        step.Locations.Add(loc);
                        step.Display.Add(DisplayLocation(loc));
                    }

                    if (step.Locations.Count > 0)
                        steps.Add(step);
                }

                return steps;
            }

            if (npc?.Schedule != null)
            {
                foreach (int t in npc.Schedule.Keys.OrderBy(k => k))
                {
                    string loc = npc.Schedule[t]?.targetLocationName;
                    if (string.IsNullOrEmpty(loc)) continue;

                    var step = new ScheduleStep { Time = t };
                    step.Locations.Add(loc);
                    step.Display.Add(DisplayLocation(loc));
                    steps.Add(step);
                }
            }

            return steps;
        }

        /// <summary>Время отрезка: «09:30» для мгновенной записи и «09:30–15:00» для стоянки.</summary>
        private static string FormatSpanTime(ScheduleSpan span) =>
            span.Start == span.End
                ? RouteRenderer.FormatTime(span.Start)
                : RouteRenderer.FormatTime(span.Start) + "–" + RouteRenderer.FormatTime(span.End);

        /// <summary>Локализованное имя локации с очисткой внутренних имён модовых карт.</summary>
        private static string DisplayLocation(string name) => LocationNames.Clean(name);

        /// <summary>Запись расписания скрыта фильтром времени?</summary>
        private bool IsFiltered(int time) => _state.TimeFilter >= 0 && time > _state.TimeFilter;

        // ── Отрисовка ────────────────────────────────────────────────────────────

        public override void draw(SpriteBatch b)
        {
            try
            {
                int h = BoxH;
                _lineTip      = null;

                var panel = new Rectangle(BX, BY, BoxW, h);
                UiTheme.DrawPanel(b, panel);

                // Заголовок и строка координат — внутри панели, над карточками.
                int contentW = BoxW - PAD * 2;
                // Заголовок занимает всю шапку до кнопки закрытия.
                int titleX = BX + PAD + 12;
                var titleArea = new Rectangle(titleX, BY,
                    Math.Max(80, _closeBtn.bounds.X - 10 - titleX), HEADER_H);
                // Заголовок — активная вкладка, а не строка без фона.
                string inspectTitle = T("inspect.title");
                int tabW = Math.Min(titleArea.Width,
                    (int)Game1.dialogueFont.MeasureString(inspectTitle).X + 56);
                var titleTab = new Rectangle(titleArea.X + (titleArea.Width - tabW) / 2,
                    BY + 4, tabW, 44);
                UiTheme.DrawTab(b, titleTab, inspectTitle, true);

                string coords = UiTextFit.Fit(Game1.smallFont, T("inspect.coords", new
                {
                    location = DisplayLocation(_locationName),
                    x = _tile.X,
                    y = _tile.Y,
                    count = _npcData.Count
                }), contentW);
                var coordSz = Game1.smallFont.MeasureString(coords);
                UiTheme.DrawText(b, coords, Game1.smallFont,
                    new Vector2(BX + (BoxW - coordSz.X) / 2f, BY + 54), UiColors.InkSoft);

                if (_npcData.Count == 0)
                {
                    DrawCentered(b, T("inspect.empty"), BY + HEADER_H + 40, UiColors.InkSoft);
                }
                else
                {
                    int cardTop = BY + HEADER_H;
                    int end = Math.Min(_scrollOffset + VisibleCards, _npcData.Count);

                    for (int i = _scrollOffset; i < end; i++)
                    {
                        DrawCard(b, _npcData[i], cardTop, i);
                        cardTop += CARD_H;
                    }

                    if (_npcData.Count > VisibleCards)
                        DrawScrollbar(b);

                    DrawCounterPlate(b, h);
                }

                DrawSchedulePanel(b);
                DrawSnapFocus(b);
                _closeBtn.draw(b);

                if (_lineTip != null)
                    IClickableMenu.drawHoverText(b, _lineTip, Game1.smallFont);

                // Превью карты рисуется поверх карточек и только при наведении на портрет.
                if (_previewIndex >= 0 && _showMapPreview && _previewIndex < _npcData.Count)
                    DrawMapPreview(b);

                drawMouse(b);
            }
            catch (Exception ex)
            {
                _monitor.Log($"TileInspectMenu.draw: {ex.Message}", LogLevel.Error);
                base.draw(b);
                drawMouse(b);
            }
        }

        private void DrawCentered(SpriteBatch b, string text, int y, Color color)
        {
            string shown = UiTextFit.Fit(Game1.smallFont, text, BoxW - PAD * 2);
            var sz = Game1.smallFont.MeasureString(shown);
            UiTheme.DrawText(b, shown, Game1.smallFont,
                new Vector2(BX + (BoxW - sz.X) / 2f, y), color);
        }

        /// <summary>Рисует золотую рамку вокруг элемента, сфокусированного клавиатурой/геймпадом.</summary>
        private void DrawSnapFocus(SpriteBatch b)
        {
            if (!_snapVisible || _interactive.Count == 0) return;
            if (_snapIndex >= _interactive.Count) return;

            var r = _interactive[_snapIndex].Rect;
            UiTheme.DrawInkBox(b, new Rectangle(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8),
                new Color(255, 236, 170));
        }

        /// <summary>Пересобирает интерактивные регионы: кнопки всех карточек + закрытие.</summary>
        private void RebuildInteractive()
        {
            int keep = _snapIndex;
            _interactive.Clear();

            // Регистрируются все карточки, включая прокрученные: иначе геймпад до них не доходит.
            for (int i = 0; i < _npcData.Count; i++)
            {
                int idx     = i;
                int cardTop = BY + HEADER_H + (i - _scrollOffset) * CARD_H;

                _interactive.Add((MenuBtnRect(cardTop),
                    (Action)(() => OpenInMenu(_npcData[idx].Name, playSound: true))));
                _interactive.Add((SelectBtnRect(cardTop),
                    (Action)(() => ToggleNpc(_npcData[idx].Name, playSound: true))));
            }

            _interactive.Add((new Rectangle(BX + BoxW - 50, BY + 8, 44, 44),
                (Action)CloseInspector));

            _snapIndex = _interactive.Count == 0 ? 0 : Math.Min(keep, _interactive.Count - 1);
        }

        public override void receiveGamePadButton(Buttons b)
        {
            switch (b)
            {
                case Buttons.B:
                    CloseInspector();
                    break;
                case Buttons.DPadUp:
                case Buttons.LeftThumbstickUp:
                    MoveSnap(-1);
                    break;
                case Buttons.DPadDown:
                case Buttons.LeftThumbstickDown:
                    MoveSnap(+1);
                    break;
                case Buttons.A:
                    _snapVisible = true;
                    ActivateSnapped();
                    break;
            }
        }

        public override void receiveKeyPress(Keys key)
        {
            switch (key)
            {
                case Keys.Escape:
                    if (_scheduleCard >= 0)
                    {
                        _scheduleCard = -1;
                        _scheduleDetailRow = -1;
                        break;
                    }
                    CloseInspector();
                    break;
                case Keys.Up:
                    MoveSnap(-1);
                    break;
                case Keys.Down:
                    MoveSnap(+1);
                    break;
                case Keys.Enter:
                    _snapVisible = true;
                    ActivateSnapped();
                    break;
            }
        }

        private void MoveSnap(int delta)
        {
            if (_interactive.Count == 0) return;
            _snapVisible = true;
            _snapIndex = UiMath.WrapIndex(_snapIndex, delta, _interactive.Count);
            EnsureSnapCardVisible();
            Game1.playSound("smallSelect");
        }

        /// <summary>Прокручивает карточки вслед за фокусом, чтобы он не уезжал за пределы окна.</summary>
        private void EnsureSnapCardVisible()
        {
            // Служебные кнопки идут после карточек — для них прокрутка не нужна.
            if (_npcData.Count == 0 || _snapIndex >= _npcData.Count * 2) return;

            int card      = _snapIndex / 2;
            int newOffset = UiMath.EnsureVisible(_scrollOffset, card, VisibleCards, _npcData.Count);
            if (newOffset == _scrollOffset) return;

            _scrollOffset = newOffset;
            RebuildInteractive();
        }

        private void ActivateSnapped()
        {
            if (_interactive.Count == 0) return;
            _interactive[_snapIndex].Action?.Invoke();
        }

        // ── Карточка ──────────────────────────────────────────────────────────────

        private Rectangle CardRect(int cardTop) =>
            new Rectangle(BX + PAD, cardTop + 4,
                BoxW - PAD * 2 - SCROLL_RESERVE, CARD_H - 14);

        /// <summary>Портрет в карточке: наведение на него показывает карту локации NPC.</summary>
        private Rectangle PortraitRect(int cardTop)
        {
            var card = CardRect(cardTop);
            return new Rectangle(card.X + 16, card.Y + 10, 40, 40);
        }

        private string SelectLabel(bool selected) =>
            selected ? T("inspect.btn.deselect") : T("inspect.btn.select");

        private int MenuBtnW => UiButton.Width(T("inspect.btn.menu"));

        private int SelectBtnW =>
            Math.Max(UiButton.Width(T("inspect.btn.select")), UiButton.Width(T("inspect.btn.deselect")));

        /// <summary>Кнопка «Выбрать/Снять» в нижнем ряду карточки.</summary>
        private Rectangle SelectBtnRect(int cardTop)
        {
            var card = CardRect(cardTop);
            return new Rectangle(card.Right - 16 - SelectBtnW, card.Bottom - 12 - BTN_H,
                SelectBtnW, BTN_H);
        }

        /// <summary>Кнопка «Меню» в нижнем ряду карточки, слева от кнопки выбора.</summary>
        private Rectangle MenuBtnRect(int cardTop)
        {
            var card = CardRect(cardTop);
            var select = SelectBtnRect(cardTop);
            return new Rectangle(select.X - 8 - MenuBtnW, select.Y, MenuBtnW, BTN_H);
        }

        /// <summary>Превью строится в update: пока курсор на портрете карточки, SpriteBatch не активен.</summary>
        public override void update(GameTime time)
        {
            base.update(time);

            _previewIndex = HoveredPortraitIndex();
            if (_previewIndex < 0 || !_showMapPreview) return;

            UpdatePreviewTarget(_npcData[_previewIndex]);
            LocationMapPreview.Ensure(_previewLocation);
        }

        /// <summary>Индекс видимой карточки, на портрет которой наведён курсор (-1 — ни одной).</summary>
        private int HoveredPortraitIndex()
        {
            int cardTop = BY + HEADER_H;
            int end = Math.Min(_scrollOffset + VisibleCards, _npcData.Count);

            for (int i = _scrollOffset; i < end; i++)
            {
                if (PortraitRect(cardTop).Contains(Game1.getMouseX(), Game1.getMouseY()))
                    return i;

                cardTop += CARD_H;
            }

            return -1;
        }

        /// <summary>Превью показывает живую позицию NPC с наведённого портрета, а не локацию игрока.</summary>
        private void UpdatePreviewTarget(NpcCardData card)
        {
            NPC npc = card?.Npc;

            if (npc?.currentLocation != null)
            {
                _previewLocation = npc.currentLocation.Name;
                _previewTile = new Point((int)(npc.Position.X / Game1.tileSize),
                                         (int)(npc.Position.Y / Game1.tileSize));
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
            b.Draw(Game1.staminaRect, strip, new Color(246, 233, 200));

            string caption = UiTextFit.Fit(Game1.smallFont,
                DisplayLocation(_previewLocation) + "   ·   " + T("inspect.map.zoomHint"),
                strip.Width - 10);
            var captionSize = Game1.smallFont.MeasureString(caption);
            UiTheme.DrawText(b, caption, Game1.smallFont,
                new Vector2(strip.X + (strip.Width - captionSize.X) / 2f,
                            strip.Y + (strip.Height - captionSize.Y) / 2f),
                UiColors.Ink);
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

        private void DrawCard(SpriteBatch b, NpcCardData data, int cardTop, int index)
        {
            var card = CardRect(cardTop);
            bool selected = _state.SwitchTargetNPC &&
                            _state.SelectedNpcNames.Contains(data.Name);

            // Пергамент из ванильного 9-slice: плоская заливка выбивалась из дерева окна.
            bool cardHover = card.Contains(Game1.getMouseX(), Game1.getMouseY());
            Color cardTint = selected ? Color.Wheat
                           : cardHover ? new Color(255, 248, 222)
                           : Color.White;
            IClickableMenu.drawTextureBox(b, Game1.menuTexture,
                UiTheme.BoxSource, card.X, card.Y, card.Width, card.Height,
                cardTint, 1f, false);

            int px = card.X + 20;
            int py = card.Y + 14;
            int contentRight = card.Right - 20;

            // ── Строка 1: портрет, имя, чип источника ──
            const int avatar = 40;
            var face = PortraitRect(cardTop);

            if (PortraitDraw.IsUsable(data.Portrait))
            {
                PortraitDraw.Draw(b, data.Portrait,
                    new Rectangle(face.X + 2, face.Y + 2, face.Width - 4, face.Height - 4));
            }
            else
            {
                b.Draw(Game1.staminaRect, face, new Color(198, 178, 142));
                string initial = data.Name.Length > 0
                    ? data.Name.Substring(0, 1).ToUpperInvariant()
                    : "?";
                var insz = Game1.smallFont.MeasureString(initial);
                UiTheme.DrawText(b, initial, Game1.smallFont,
                    new Vector2(face.X + (avatar - insz.X) / 2f,
                                face.Y + (avatar - insz.Y) / 2f),
                    UiColors.InkSoft);
            }

            int nameX = px + avatar + 12;

            // Имя получает всю ширину: чип мода больше не отнимает её у названия.
            string name = UiTextFit.Fit(Game1.dialogueFont, data.Name,
                contentRight - nameX);
            float nameY = py + (avatar - Game1.dialogueFont.MeasureString(name).Y) / 2f;

            UiTheme.DrawText(b, name, Game1.dialogueFont,
                new Vector2(nameX, nameY),
                selected ? UiColors.Wood : UiColors.Ink);

            // Обрезанное имя показывается целиком подсказкой.
            if (name != data.Name
                && new Rectangle(nameX, py, contentRight - nameX, avatar)
                    .Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                _lineTip = data.Name;
            }

            // Источник — мелким шрифтом справа от имени, если остаётся место.
            if (name == data.Name && !string.IsNullOrEmpty(data.Source))
            {
                float sourceX = nameX + Game1.dialogueFont.MeasureString(name).X + 10f;
                if (contentRight - sourceX > 60)
                {
                    string source = UiTextFit.Fit(Game1.smallFont,
                        "· " + data.Source, contentRight - sourceX);
                    UiTheme.DrawText(b, source, Game1.smallFont,
                        new Vector2(sourceX,
                            py + (avatar - Game1.smallFont.MeasureString(source).Y) / 2f),
                        UiColors.Dim);
                }
            }

            // ── Строка 2: текущая локация и «здесь сейчас» ──
            bool hereNow = data.Npc != null
                           && !string.IsNullOrEmpty(_locationName)
                           && data.Npc.currentLocation?.Name == _locationName
                           && data.Npc.TilePoint.X == _tile.X
                           && data.Npc.TilePoint.Y == _tile.Y;

            string currentLoc = data.Npc?.currentLocation != null
                ? DisplayLocation(data.Npc.currentLocation.Name)
                : "—";
            string currentInternal = data.Npc?.currentLocation?.Name;

            // Одна фраза вместо двух кусков с неясным разделителем.
            string statusLine;
            bool hasNext = ScheduleDisplayHelper.TryGetNextStop(data.Npc,
                out int nextTime, out string nextLocation);

            if (!hasNext)
            {
                statusLine = T("inspect.finished", new { location = currentLoc });
            }
            else if (NextStopStatus.Classify(currentInternal, nextLocation) == NextStopKind.Stay)
            {
                // NPC остаётся в той же локации: не повторяем её второй раз.
                statusLine = T("inspect.stayUntil", new
                {
                    location = currentLoc,
                    time     = RouteRenderer.FormatTime(nextTime)
                });
            }
            else
            {
                statusLine = T("inspect.thenAt", new
                {
                    location = currentLoc,
                    next     = DisplayLocation(nextLocation),
                    time     = RouteRenderer.FormatTime(nextTime)
                });
            }

            if (!string.IsNullOrEmpty(data.TimeInfo))
                statusLine += $"  ({data.TimeInfo})";
            if (hereNow)
                statusLine += "  ● " + T("inspect.hereNow");

            string statusShown = UiTextFit.Fit(Game1.smallFont, statusLine, contentRight - nameX);

            UiTheme.DrawText(b, statusShown, Game1.smallFont,
                new Vector2(nameX, py + 50),
                hasNext ? UiColors.InkSoft : UiColors.Dim);

            if (statusShown != statusLine
                && new Rectangle(nameX, py + 50, contentRight - nameX, 18)
                    .Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                _lineTip = statusLine;
            }

            // ── Расписание в две колонки ──
            int dividerY = py + 82;
            var entries = data.Schedule;

            int rowsTop = dividerY + 8;
            int colGap  = 20;
            int colW    = Math.Max(80, (contentRight - px - colGap) / 2);
            const int maxShow = 4;

            int shown = 0, col = 0, sx = px, sy = rowsTop;

            foreach (var entry in entries)
            {
                if (shown >= maxShow) break;

                bool dim = IsFiltered(entry.Start);
                string time = FormatSpanTime(entry);
                UiTheme.DrawText(b, time, Game1.smallFont,
                    new Vector2(sx, sy), dim ? UiColors.Dim : UiColors.Time);

                float timeW = Game1.smallFont.MeasureString(time).X;
                string loc = UiTextFit.Fit(Game1.smallFont, entry.Location,
                    colW - timeW - 10);

                UiTheme.DrawText(b, loc, Game1.smallFont,
                    new Vector2(sx + timeW + 6, sy), dim ? UiColors.Dim : UiColors.InkSoft);

                col++;
                shown++;
                if (col % 2 == 0) { sx = px; sy += 22; }
                else              { sx = px + colW + colGap; }
            }

            if (entries.Count > maxShow)
            {
                var link = MoreLinkRect(data, cardTop);
                bool linkHover = link.Contains(Game1.getMouseX(), Game1.getMouseY());
                if (linkHover || _scheduleCard == index)
                    b.Draw(Game1.staminaRect,
                        new Rectangle(link.X - 2, link.Y, link.Width + 4, link.Height),
                        Color.Wheat * 0.55f);

                string more = T("inspect.more", new { count = entries.Count - maxShow });
                b.DrawString(Game1.smallFont, more, new Vector2(link.X, link.Y), UiColors.Dim);
            }

            // ── Нижний ряд: кнопки ──
            var menuBtn   = MenuBtnRect(cardTop);
            var selectBtn = SelectBtnRect(cardTop);
            var mouse     = new Point(Game1.getMouseX(), Game1.getMouseY());

            bool menuHover   = menuBtn.Contains(mouse);
            bool selectHover = selectBtn.Contains(mouse);

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                menuBtn.X, menuBtn.Y, menuBtn.Width, menuBtn.Height,
                menuHover ? new Color(90, 110, 150) : new Color(70, 88, 120), 0.8f, false);

            string menuLabel = T("inspect.btn.menu");
            var menuSz = Game1.smallFont.MeasureString(menuLabel);
            UiTheme.DrawText(b, menuLabel, Game1.smallFont,
                new Vector2(menuBtn.X + (menuBtn.Width - menuSz.X) / 2f,
                            menuBtn.Y + (menuBtn.Height - menuSz.Y) / 2f),
                Color.White);

            // Ванильная деревянная кнопка: тёмный текст читается на пергаменте.
            UiTheme.DrawButton(b, selectBtn, SelectLabel(selected), selectHover,
                selected ? UiColors.Wood : UiColors.Ink);

        }

        /// <summary>Счётчик на нижней рамке окна: номер первого видимого NPC и всего на тайле.</summary>
        private void DrawCounterPlate(SpriteBatch b, int boxH)
        {
            if (_npcData.Count == 0) return;

            string counter = T("inspect.counter", new
            {
                index = _scrollOffset + 1,
                total = _npcData.Count
            });
            var sz = Game1.smallFont.MeasureString(counter);

            int w = (int)sz.X + 28;
            int h = (int)sz.Y + 10;
            int x = BX + (BoxW - w) / 2;
            int y = BY + boxH - h / 2 - 2;

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                x, y, w, h, Color.White, 1f, false);

            b.DrawString(Game1.smallFont, counter,
                new Vector2(x + 14, y + 5), UiColors.Ink);
        }

        private int CardTopFor(int index) =>
            BY + HEADER_H + (index - _scrollOffset) * CARD_H;

        /// <summary>Кликабельная ссылка «Ещё N...» в карточке.</summary>
        private Rectangle MoreLinkRect(NpcCardData data, int cardTop)
        {
            var card = CardRect(cardTop);
            int count = Math.Max(0, data.Schedule.Count - 4);
            string more = T("inspect.more", new { count });

            return new Rectangle(card.X + 20, card.Y + 14 + 140,
                (int)Math.Ceiling(Game1.smallFont.MeasureString(more).X) + 4, 20);
        }

        /// <summary>Плоский список строк расписания: время, внутреннее имя и отображаемое имя локации.</summary>
        private static List<(int Time, string Internal, string Display)> ScheduleRowsOf(NpcCardData data)
        {
            var rows = new List<(int, string, string)>();
            foreach (var step in data.Steps)
            {
                for (int i = 0; i < step.Locations.Count; i++)
                    rows.Add((step.Time, step.Locations[i], step.Display[i]));
            }

            return rows;
        }

        /// <summary>Панель со всем расписанием: прижата к правому краю окна рядом с карточкой.</summary>
        private Rectangle SchedulePanelRect(NpcCardData data, int cardTop)
        {
            int count = 0;
            foreach (var step in data.Steps) count += step.Locations.Count;

            int w = Math.Min(340, BoxW - PAD * 2);
            int h = Math.Min(30 + count * 22 + 8, Game1.uiViewport.Height - 32);
            int x = BX + BoxW - PAD - w;
            int y = MathHelper.Clamp(cardTop + 30, BY + HEADER_H,
                Math.Max(BY + HEADER_H, BY + BoxH - h - 8));

            return new Rectangle(x, y, w, h);
        }

        /// <summary>Прямоугольники строк панели: те же, что используются для кликов.</summary>
        private List<Rectangle> ScheduleRowRects(NpcCardData data, Rectangle panel)
        {
            var rects = new List<Rectangle>();
            int y = panel.Y + 30;
            int count = 0;
            foreach (var step in data.Steps) count += step.Locations.Count;

            for (int i = 0; i < count; i++)
            {
                if (y + 22 > panel.Bottom - 8) break;
                rects.Add(new Rectangle(panel.X + 8, y, panel.Width - 16, 20));
                y += 22;
            }

            return rects;
        }

        /// <summary>Вертикальный список расписания; строка под курсором подсвечена.</summary>
        private void DrawSchedulePanel(SpriteBatch b)
        {
            if (_scheduleCard < 0 || _scheduleCard >= _npcData.Count) return;

            var data = _npcData[_scheduleCard];
            if (data.Steps == null || data.Steps.Count == 0) return;

            var panel = SchedulePanelRect(data, CardTopFor(_scheduleCard));
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                panel.X, panel.Y, panel.Width, panel.Height, Color.White, 1f, false);

            b.DrawString(Game1.smallFont, T("inspect.list.title", new { name = data.Name }),
                new Vector2(panel.X + 12, panel.Y + 8), UiColors.Ink);

            var rows  = ScheduleRowsOf(data);
            var rects = ScheduleRowRects(data, panel);
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            for (int i = 0; i < rects.Count && i < rows.Count; i++)
            {
                if (rects[i].Contains(mouse))
                    b.Draw(Game1.staminaRect, rects[i], Color.Wheat * 0.45f);

                string time = RouteRenderer.FormatTime(rows[i].Time);
                b.DrawString(Game1.smallFont, time,
                    new Vector2(rects[i].X + 4, rects[i].Y + 2), UiColors.Time);

                float timeW = Game1.smallFont.MeasureString(time).X;
                string loc = UiTextFit.Fit(Game1.smallFont, rows[i].Display,
                    rects[i].Width - timeW - 14);
                b.DrawString(Game1.smallFont, loc,
                    new Vector2(rects[i].X + timeW + 10, rects[i].Y + 2), UiColors.InkSoft);
            }

            if (_scheduleDetailRow >= 0)
                DrawScheduleDetail(b, panel, rows);
        }

        /// <summary>Подсписок строки: старт, промежуточные локации с примерным временем и финиш.</summary>
        private void DrawScheduleDetail(SpriteBatch b, Rectangle panel,
            List<(int Time, string Internal, string Display)> rows)
        {
            int row = Math.Min(_scheduleDetailRow, rows.Count - 1);
            if (row < 0) return;

            string fromInternal = row > 0 ? rows[row - 1].Internal : null;
            int fromTime = row > 0 ? rows[row - 1].Time : rows[row].Time;
            int toTime   = rows[row].Time;

            var lines = new List<(string Text, Color Color)>();
            if (fromInternal != null)
            {
                lines.Add((T("inspect.list.start", new
                {
                    location = DisplayLocation(fromInternal),
                    time     = RouteRenderer.FormatTime(fromTime)
                }), UiColors.InkSoft));
            }

            var path = LocationTravel.FindPath(fromInternal, rows[row].Internal);
            if (path.Count > 2)
            {
                var times = LocationTravel.EstimateTimes(fromTime, toTime, path.Count - 1);
                for (int i = 1; i < path.Count - 1; i++)
                {
                    lines.Add((T("inspect.list.via", new
                    {
                        time     = RouteRenderer.FormatTime(times[i]),
                        location = DisplayLocation(path[i])
                    }), UiColors.Time));
                }
            }
            else if (fromInternal != null
                     && !string.Equals(fromInternal, rows[row].Internal,
                                       StringComparison.OrdinalIgnoreCase))
            {
                lines.Add((T("inspect.list.noPath"), UiColors.Dim));
            }

            lines.Add((T("inspect.list.finish", new
            {
                location = rows[row].Display,
                time     = RouteRenderer.FormatTime(toTime)
            }), UiColors.Ink));

            float maxW = 0f;
            foreach (var line in lines)
                maxW = Math.Max(maxW, Game1.smallFont.MeasureString(line.Text).X);

            int w = Math.Min((int)maxW + 28, Math.Max(180, Game1.uiViewport.Width - 16));
            int h = lines.Count * 20 + 20;
            int maxX = Math.Max(8, Game1.uiViewport.Width - w - 8);
            int x = panel.X - w - 8;
            if (x < 8) x = Math.Min(maxX, panel.Right + 8);
            x = Math.Max(8, x);
            int y = MathHelper.Clamp(panel.Y, 8,
                Math.Max(8, Game1.uiViewport.Height - h - 8));

            var detail = new Rectangle(x, y, w, h);
            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                detail.X, detail.Y, detail.Width, detail.Height, Color.White, 1f, false);

            int ty = detail.Y + 10;
            foreach (var line in lines)
            {
                b.DrawString(Game1.smallFont, line.Text,
                    new Vector2(detail.X + 14, ty), line.Color);
                ty += 20;
            }
        }

        // ── Скроллбар ─────────────────────────────────────────────────────────────

        private int ScrollTrackTop => BY + HEADER_H + 4;
        private int ScrollTrackH   => VisibleCards * CARD_H;

        private Rectangle ScrollTrackRect() =>
            new Rectangle(BX + BoxW - PAD - 14, ScrollTrackTop, 14, ScrollTrackH);

        private int ScrollThumbH =>
            UiMath.ThumbHeight(ScrollTrackH, _npcData.Count, VisibleCards, 24);

        private int ScrollMaxOffset => UiMath.ScrollMax(_npcData.Count, VisibleCards);

        private int ScrollThumbY =>
            UiMath.ThumbY(ScrollTrackTop, ScrollTrackH, ScrollThumbH,
                _scrollOffset, ScrollMaxOffset);

        private void DrawScrollbar(SpriteBatch b)
        {
            UiTheme.DrawScrollbar(b, ScrollTrackRect(), ScrollThumbY, ScrollThumbH);
        }

        private void ApplyScrollFromY(int y)
        {
            if (ScrollMaxOffset <= 0) return;

            _scheduleCard = -1;
            _scheduleDetailRow = -1;
            _scrollOffset = UiMath.ScrollFromThumbY(y, ScrollTrackTop, ScrollTrackH,
                ScrollThumbH, ScrollMaxOffset);
            RebuildInteractive();
        }

        // ── Обработка ввода ───────────────────────────────────────────────────────

        public override void receiveLeftClick(int x, int y, bool playSound = true)
        {
            try
            {
                // Мышь снимает фокус клавиатуры: золотая рамка не должна оставаться после клика.
                _snapVisible = false;

                if (_closeBtn.containsPoint(x, y))
                {
                    CloseInspector();
                    return;
                }

                if (_npcData.Count > VisibleCards && ScrollTrackRect().Contains(x, y))
                {
                    _draggingScroll = true;
                    ApplyScrollFromY(y);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                // Клик по открытому списку расписания: выбор строки или закрытие.
                if (_scheduleCard >= 0 && _scheduleCard < _npcData.Count)
                {
                    var listData = _npcData[_scheduleCard];
                    var listRect = SchedulePanelRect(listData, CardTopFor(_scheduleCard));
                    var listRows = ScheduleRowRects(listData, listRect);

                    if (listRect.Contains(x, y))
                    {
                        for (int r = 0; r < listRows.Count; r++)
                        {
                            if (!listRows[r].Contains(x, y)) continue;
                            _scheduleDetailRow = _scheduleDetailRow == r ? -1 : r;
                            if (playSound) Game1.playSound("smallSelect");
                            return;
                        }
                        return;
                    }

                    _scheduleCard = -1;
                    _scheduleDetailRow = -1;
                    return;
                }

                int cardTop = BY + HEADER_H;
                int end = Math.Min(_scrollOffset + VisibleCards, _npcData.Count);

                for (int i = _scrollOffset; i < end; i++)
                {
                    if (_npcData[i].Schedule.Count > 4
                        && MoreLinkRect(_npcData[i], cardTop).Contains(x, y))
                    {
                        _scheduleCard = _scheduleCard == i ? -1 : i;
                        _scheduleDetailRow = -1;
                        if (playSound) Game1.playSound("smallSelect");
                        return;
                    }
                    if (MenuBtnRect(cardTop).Contains(x, y))
                    {
                        OpenInMenu(_npcData[i].Name, playSound);
                        return;
                    }
                    if (SelectBtnRect(cardTop).Contains(x, y))
                    {
                        ToggleNpc(_npcData[i].Name, playSound);
                        return;
                    }
                    cardTop += CARD_H;
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"TileInspectMenu.receiveLeftClick: {ex.Message}", LogLevel.Error);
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

        /// <summary>Закрывает меню (общий путь для мыши, клавиатуры и геймпада).</summary>
        private void CloseInspector()
        {
            exitThisMenu();
            Game1.playSound("bigDeSelect");
        }

        public override void receiveScrollWheelAction(int direction)
        {
            // Колесо над портретом меняет масштаб превью, а не прокручивает карточки.
            if (_previewIndex >= 0)
            {
                ZoomPreview(direction > 0 ? -PREVIEW_TILE_STEP : PREVIEW_TILE_STEP);
                return;
            }

            int maxOff = ScrollMaxOffset;
            if (maxOff == 0) return;

            if (direction > 0 && _scrollOffset > 0)
                _scrollOffset--;
            else if (direction < 0 && _scrollOffset < maxOff)
                _scrollOffset++;
            else
                return;

            _scheduleCard = -1;
            _scheduleDetailRow = -1;
            RebuildInteractive();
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

        // ── Внутренняя модель данных ──────────────────────────────────────────────

        private class NpcCardData
        {
            public string Name;
            public string TimeInfo;
            public string Source;

            /// <summary>Ссылка на игрового NPC — «Сейчас» и «следующий пункт» читаются живьём.</summary>
            public NPC Npc;

            /// <summary>Расписание из данных мода: исходное время (для фильтра) + локация.</summary>
            public List<ScheduleSpan> Schedule;

            public Texture2D Portrait;

            /// <summary>Полное расписание шагами: время и все локации этого слота.</summary>
            public List<ScheduleStep> Steps;
        }

        private sealed class ScheduleStep
        {
            public int Time;
            public readonly List<string> Locations = new List<string>();
            public readonly List<string> Display    = new List<string>();
        }
    }
}
