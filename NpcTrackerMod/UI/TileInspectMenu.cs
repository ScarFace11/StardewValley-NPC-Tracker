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
    /// <summary>Меню-инспектор тайла маршрута. Открывается по клику на любой тайл, через который проходит хотя бы один NPC.</summary>
    public class TileInspectMenu : IClickableMenu
    {
        // ── Размеры ───────────────────────────────────────────────────────────────
        private const int BOX_W_MAX = 720;
        private const int PAD       = 20;
        private const int HEADER_H  = 92;
        private const int CARD_H    = 240;
        private const int ROW_H     = 28;
        private const int DETAIL_H  = 18;
        private const int ROWS_TOP  = 104;
        // На 1440p и выше окно не должно оставаться трёхкарточным: потолок выше, низ окна всё равно держит VisibleCards.
        private const int CARD_MAX  = 5;
        private const int BTN_H     = 32;

        // Место справа под полоску прокрутки, чтобы карточки не упирались в неё.
        private const int SCROLL_RESERVE = 26;
        private const int WHEEL_SCROLL_STEP = 72;
        private const float SCROLL_SMOOTHING = 18f;

        private int BoxW => width;

        /// <summary>Сколько карточек влезает по высоте окна: на маленьком экране показываем меньше.</summary>
        private int VisibleCards =>
            MathHelper.Clamp((Game1.uiViewport.Height - HEADER_H - 44) / CARD_H, 1, CARD_MAX);

        /// <summary>Высота меню зависит от числа NPC и от высоты окна; снизу остаётся место под счётчик.</summary>
        private int BoxH =>
            HEADER_H + 8
            + Math.Min(_npcData.Count, VisibleCards) * CARD_H
            + (_npcData.Count > VisibleCards ? 26 : 24);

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
        private float _scrollPixels;
        private float _scrollTarget;
        private bool _draggingScroll;

        // Полный текст обрезанной строки карточки под курсором.
        private string _lineTip;

        // ── Навигация с клавиатуры/геймпада ───────────────────────────────────────
        private readonly List<(Rectangle Rect, Action Action)> _interactive
            = new List<(Rectangle, Action)>();
        private int  _snapIndex;
        private bool _snapVisible;

        // ── Раскрытие расписания внутри карточки ───────────────────────────────────
        private int _expandedCard = -1;
        private int _detailCard = -1;
        private int _detailRow = -1;
        private readonly List<(string Text, Color Color)> _detailLines
            = new List<(string, Color)>();

        // ── Превью карты ──────────────────────────────────────────────────────────
        private string _previewLocation;
        private Point  _previewTile;

        // Портрет под курсором, чья карта показывается; -1 — превью скрыто.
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

            ClampScrollState();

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

                var npc = gameNpcs.FirstOrDefault(n => n?.Name == npcName)
                          ?? Game1.getCharacterFromName(npcName);

                _registry.NpcModSource.TryGetValue(npcName, out string source);

                result.Add(new NpcCardData
                {
                    Name     = npcName,
                    TimeInfo = timeInfo,
                    Source   = source ?? "—",
                    Npc      = npc,
                    Schedule = BuildSchedule(npc, npcName),
                    Portrait = npc?.Portrait
                });
            }

            return result;
        }

        /// <summary>Сырые цели варианта, иначе игровое расписание, иначе тайминговый fallback.</summary>
        private List<ScheduleSpan> BuildSchedule(NPC npc, string npcName)
        {
            var store = _registry.Store;
            string variant = _state.SelectedVariantKey;

            // Для выбранного варианта точную цель знает только его сырая строка.
            if (!string.IsNullOrEmpty(variant)
                && store.VariantRawSchedules.TryGetValue(npcName, out var variantRaw)
                && variantRaw.TryGetValue(variant, out string rawVariant))
                return GroupSchedule(ScheduleTargetParser.Parse(rawVariant, npc?.DefaultMap));

            if (!string.IsNullOrEmpty(variant)
                && store.VariantTimedPaths.TryGetValue(npcName, out var variants)
                && variants.TryGetValue(variant, out var variantTimed))
                return GroupTimed(variantTimed);

            // Активное игровое расписание: targetLocationName, а не все локации пути.
            if (npc?.Schedule != null && npc.Schedule.Count > 0)
            {
                var raw = new List<(int Time, string Location)>(npc.Schedule.Count);
                foreach (int t in npc.Schedule.Keys.OrderBy(k => k))
                    raw.Add((t, npc.Schedule[t]?.targetLocationName));

                return GroupSchedule(raw);
            }

            if (store.TimedDayPaths.TryGetValue(npcName, out var timed))
                return GroupTimed(timed);

            return new List<ScheduleSpan>();
        }

        /// <summary>Fallback по тайминговому пути: из всех локаций шага берём последнюю цель.</summary>
        private static List<ScheduleSpan> GroupTimed(
            Dictionary<int, Dictionary<string, HashSet<TilePoint>>> timed)
        {
            var raw = new List<(int Time, string Location)>();
            if (timed != null)
            {
                foreach (int t in timed.Keys.OrderBy(k => k))
                {
                    // Сегменты добавляются в порядке пути: последний ключ — цель шага.
                    string target = timed[t].Keys.LastOrDefault();

                    if (!string.IsNullOrEmpty(target)) raw.Add((t, target));
                }
            }

            return GroupSchedule(raw);
        }

        /// <summary>Склеивает подряд идущие записи одной локации; пустые цели пропускает.</summary>
        private static List<ScheduleSpan> GroupSchedule(
            IEnumerable<(int Time, string Location)> raw) =>
            ScheduleSpanGrouper.Group(raw)
                .Where(span => !string.IsNullOrEmpty(span.Location))
                .ToList();

        /// <summary>Время отрезка: «09:30» для мгновенной записи и «09:30–15:00» для стоянки.</summary>
        private static string FormatSpanTime(ScheduleSpan span) =>
            FormatSpanTime(span.Start, span.End);

        private static string FormatSpanTime(int start, int end) =>
            start == end
                ? RouteRenderer.FormatTime(start)
                : RouteRenderer.FormatTime(start) + "–" + RouteRenderer.FormatTime(end);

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
                ClampScrollState();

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
                    int contentBottom = ContentBottom;

                    for (int i = 0; i < _npcData.Count; i++)
                    {
                        int cardTop = CardTopFor(i);
                        if (cardTop >= contentBottom) break;
                        if (cardTop + CardSlotHeight(i) <= ContentTop) continue;

                        DrawCard(b, _npcData[i], cardTop, i);
                    }

                    if (MaxScrollPixels > 0)
                        DrawScrollbar(b);

                    DrawCounterPlate(b, h);
                }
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

            // Кнопки карточек не должны подсвечиваться поверх шапки или нижней кромки.
            if (_snapIndex < _npcData.Count * 2
                && (r.Y < ContentTop || r.Bottom > ContentBottom)) return;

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
                int idx = i;

                _interactive.Add((MenuBtnRect(i),
                    (Action)(() => OpenInMenu(_npcData[idx].Name, playSound: true))));
                _interactive.Add((SelectBtnRect(i),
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
                    if (_detailCard >= 0)
                    {
                        ClearDetail();
                        RebuildInteractive();
                        break;
                    }
                    if (_expandedCard >= 0)
                    {
                        _expandedCard = -1;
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

            int card   = _snapIndex / 2;
            int top    = CardContentTop(card);
            int bottom = top + CardSlotHeight(card);
            int viewTop = (int)Math.Round(_scrollTarget);
            int viewBottom = viewTop + ContentHeight;

            if (top < viewTop)
                _scrollTarget = top;
            else if (bottom > viewBottom)
                _scrollTarget = Math.Min(top, Math.Max(0, bottom - ContentHeight));

            ClampScrollState();
        }

        private void ActivateSnapped()
        {
            if (_interactive.Count == 0) return;
            _interactive[_snapIndex].Action?.Invoke();
        }

        // ── Карточка ──────────────────────────────────────────────────────────────

        private Rectangle CardRect(int index) =>
            new Rectangle(BX + PAD, CardTopFor(index) + 4,
                BoxW - PAD * 2 - SCROLL_RESERVE, CardSlotHeight(index) - 14);

        /// <summary>Портрет в карточке: наведение на него показывает карточку локации NPC.</summary>
        private Rectangle PortraitRect(int index)
        {
            var card = CardRect(index);
            return new Rectangle(card.X + 16, card.Y + 10, 40, 40);
        }

        private string SelectLabel(bool selected) =>
            selected ? T("inspect.btn.deselect") : T("inspect.btn.select");

        private int MenuBtnW => UiButton.Width(T("inspect.btn.menu"));

        private int SelectBtnW =>
            Math.Max(UiButton.Width(T("inspect.btn.select")), UiButton.Width(T("inspect.btn.deselect")));

        /// <summary>Кнопка «Выбрать/Снять» в нижнем ряду карточки.</summary>
        private Rectangle SelectBtnRect(int index)
        {
            var card = CardRect(index);
            return new Rectangle(card.Right - 16 - SelectBtnW, card.Bottom - 12 - BTN_H,
                SelectBtnW, BTN_H);
        }

        /// <summary>Кнопка «Меню» в нижнем ряду карточки, слева от кнопки выбора.</summary>
        private Rectangle MenuBtnRect(int index)
        {
            var card = CardRect(index);
            var select = SelectBtnRect(index);
            return new Rectangle(select.X - 8 - MenuBtnW, select.Y, MenuBtnW, BTN_H);
        }

        /// <summary>Превью строится в update: пока курсор на портрете карточки, SpriteBatch не активен.</summary>
        public override void update(GameTime time)
        {
            base.update(time);
            UpdateScrollAnimation(time);

            _previewIndex = HoveredPortraitIndex();
            if (_previewIndex < 0 || !_showMapPreview) return;

            UpdatePreviewTarget(_npcData[_previewIndex]);
            LocationMapPreview.Ensure(_previewLocation);
        }

        /// <summary>Индекс карточки, на видимый портрет которой наведён курсор (-1 — ни одной).</summary>
        private int HoveredPortraitIndex()
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            if (mouse.Y < ContentTop || mouse.Y >= ContentBottom) return -1;

            for (int i = 0; i < _npcData.Count; i++)
            {
                int cardTop = CardTopFor(i);
                if (cardTop >= ContentBottom) break;
                if (cardTop + CardSlotHeight(i) <= ContentTop) continue;

                var visible = Rectangle.Intersect(PortraitRect(i),
                    new Rectangle(BX, ContentTop, BoxW, ContentHeight));
                if (visible.Contains(mouse)) return i;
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

        /// <summary>Статус NPC для карточки и всплывающей подсказки.</summary>
        private string BuildStatusLine(NpcCardData data, out bool hasNext,
            out int nextTime, out bool currentStay)
        {
            string currentLoc = data.Npc?.currentLocation != null
                ? DisplayLocation(data.Npc.currentLocation.Name)
                : "—";
            string currentInternal = data.Npc?.currentLocation?.Name;

            hasNext = ScheduleDisplayHelper.TryGetNextStop(data.Npc,
                out nextTime, out string nextLocation);
            currentStay = false;

            string statusLine;
            if (!hasNext)
            {
                statusLine = T("inspect.finished", new { location = currentLoc });
            }
            else if (NextStopStatus.Classify(currentInternal, nextLocation) == NextStopKind.Stay)
            {
                currentStay = true;
                int stayUntil = nextTime;
                if (ScheduleDisplayHelper.TryGetStayUntil(data.Npc, currentInternal, out int until))
                    stayUntil = until;

                // Подсветка времени должна искать конец пребывания, а не первую запись.
                nextTime = stayUntil;

                statusLine = T("inspect.stayUntil", new
                {
                    location = currentLoc,
                    time     = RouteRenderer.FormatTime(stayUntil)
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

            bool hereNow = data.Npc != null
                           && !string.IsNullOrEmpty(_locationName)
                           && data.Npc.currentLocation?.Name == _locationName
                           && data.Npc.TilePoint.X == _tile.X
                           && data.Npc.TilePoint.Y == _tile.Y;
            if (hereNow)
                statusLine += "  ● " + T("inspect.hereNow");

            return statusLine;
        }

        /// <summary>Портрет с подписью-заглушкой для карточки NPC и карточки локации.</summary>
        private void DrawCardPortrait(SpriteBatch b, NpcCardData data, Rectangle face)
        {
            if (PortraitDraw.IsUsable(data.Portrait))
            {
                PortraitDraw.Draw(b, data.Portrait, face);
                return;
            }

            b.Draw(Game1.staminaRect, face, new Color(198, 178, 142));
            string initial = data.Name.Length > 0
                ? data.Name.Substring(0, 1).ToUpperInvariant()
                : "?";
            var insz = Game1.smallFont.MeasureString(initial);
            UiTheme.DrawText(b, initial, Game1.smallFont,
                new Vector2(face.X + (face.Width - insz.X) / 2f,
                            face.Y + (face.Height - insz.Y) / 2f),
                UiColors.InkSoft);
        }

        /// <summary>Фон карточки обрезается по верхней и нижней границе контента.</summary>
        private void DrawCardBackground(SpriteBatch b, Rectangle card, Color tint)
        {
            int top = Math.Max(card.Y, ContentTop);
            int bottom = Math.Min(card.Bottom, ContentBottom);
            if (bottom <= top) return;

            if (top == card.Y && bottom == card.Bottom)
            {
                IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                    card.X, card.Y, card.Width, card.Height, tint, 1f, false);
                return;
            }

            const int s = 16;
            var src = UiTheme.BoxSource;
            int midW = card.Width - s * 2;
            int h = bottom - top;

            // Боковые кромки и середина тянутся по видимой высоте; обрезанная кромка не рисуется.
            b.Draw(Game1.menuTexture, new Rectangle(card.X, top, s, h),
                new Rectangle(src.X, src.Y + s, s, src.Height - s * 2), tint);
            b.Draw(Game1.menuTexture, new Rectangle(card.Right - s, top, s, h),
                new Rectangle(src.Right - s, src.Y + s, s, src.Height - s * 2), tint);
            if (midW > 0)
                b.Draw(Game1.menuTexture, new Rectangle(card.X + s, top, midW, h),
                    new Rectangle(src.X + s, src.Y + s,
                        src.Width - s * 2, src.Height - s * 2), tint);

            if (top == card.Y && h >= s)
            {
                b.Draw(Game1.menuTexture, new Rectangle(card.X, card.Y, s, s),
                    new Rectangle(src.X, src.Y, s, s), tint);
                b.Draw(Game1.menuTexture, new Rectangle(card.Right - s, card.Y, s, s),
                    new Rectangle(src.Right - s, src.Y, s, s), tint);
                if (midW > 0)
                    b.Draw(Game1.menuTexture, new Rectangle(card.X + s, card.Y, midW, s),
                        new Rectangle(src.X + s, src.Y, src.Width - s * 2, s), tint);
            }

            if (bottom == card.Bottom && h >= s)
            {
                b.Draw(Game1.menuTexture, new Rectangle(card.X, card.Bottom - s, s, s),
                    new Rectangle(src.X, src.Bottom - s, s, s), tint);
                b.Draw(Game1.menuTexture, new Rectangle(card.Right - s, card.Bottom - s, s, s),
                    new Rectangle(src.Right - s, src.Bottom - s, s, s), tint);
                if (midW > 0)
                    b.Draw(Game1.menuTexture, new Rectangle(card.X + s, card.Bottom - s, midW, s),
                        new Rectangle(src.X + s, src.Bottom - s, src.Width - s * 2, s), tint);
            }
        }

        private void DrawCard(SpriteBatch b, NpcCardData data, int cardTop, int index)
        {
            var card = CardRect(index);
            bool selected = _state.SwitchTargetNPC &&
                            _state.SelectedNpcNames.Contains(data.Name);

            // Пергамент из ванильного 9-slice: плоская заливка выбивалась из дерева окна.
            bool cardHover = card.Contains(Game1.getMouseX(), Game1.getMouseY());
            Color cardTint = selected ? Color.Wheat
                           : cardHover ? new Color(255, 248, 222)
                           : Color.White;
            DrawCardBackground(b, card, cardTint);

            // Если от карточки видна только полоска у кромки, текст не должен вылезать за неё.
            if (card.Y + 60 > ContentBottom) return;

            int px = card.X + 20;
            int py = card.Y + 14;
            int contentRight = card.Right - 20;

            // Шапка не должна вылезать в заголовок окна при пиксельной прокрутке.
            bool headerVisible = card.Y >= ContentTop;
            if (headerVisible)
            {

            // ── Строка 1: портрет, имя, чип источника ──
            const int avatar = 40;
            var face = PortraitRect(index);
            DrawCardPortrait(b, data, new Rectangle(face.X + 2, face.Y + 2,
                face.Width - 4, face.Height - 4));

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

            // ── Строка 2: статус ──
            // Статус общий с карточкой локации: не дублируем правила «до» в двух местах.
            string statusLine = BuildStatusLine(data, out bool hasNext,
                out int nextTime, out bool currentStay);
            string statusShown = UiTextFit.Fit(Game1.smallFont, statusLine, contentRight - nameX);

            UiTheme.DrawText(b, statusShown, Game1.smallFont,
                new Vector2(nameX, py + 50),
                hasNext ? UiColors.InkSoft : UiColors.Dim);

            if (hasNext)
                DrawStatusTime(b, statusShown, nextTime, nameX, py + 50,
                    currentStay ? UiColors.Leaf : UiColors.Time);

            if (statusShown != statusLine
                && new Rectangle(nameX, py + 50, contentRight - nameX, 18)
                    .Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                _lineTip = statusLine;
            }
            }

            // ── Расписание: свёрнуто — одна строка «сейчас → далее», раскрыто — все строки ──
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var view = ScheduleView.Create(data.Schedule, Game1.timeOfDay,
                data.Npc?.currentLocation?.Name);

            if (SingleColumn(index))
            {
                foreach (var (row, rect) in ScheduleRowRects(index))
                {
                    if (rect.Y < ContentTop || rect.Bottom > ContentBottom) continue;

                    bool isCurrent = view.Current.HasValue && view.Current.Value.IsCurrent
                        && view.CurrentSpanIndex == row;
                    bool isHover = rect.Contains(mouse);

                    if (isCurrent || isHover)
                        b.Draw(Game1.staminaRect, rect,
                            isHover ? UiColors.RowHover * 0.75f : UiColors.RowCurrent * 0.62f);

                    DrawScheduleRow(b, data, row, rect);

                    if (_detailCard == index && _detailRow == row)
                        DrawInlineDetail(b, rect);
                }
            }
            else
            {
                DrawQuickSchedule(b, view, card);
            }

            if (HasHiddenRows(index))
            {
                var link = MoreLinkRect(index);
                if (link.Y >= ContentTop && link.Bottom <= ContentBottom)
                {
                bool linkHover = link.Contains(mouse);
                if (linkHover || _expandedCard == index)
                    b.Draw(Game1.staminaRect,
                        new Rectangle(link.X - 2, link.Y, link.Width + 4, link.Height),
                        Color.Wheat * 0.55f);

                string more = _expandedCard == index
                    ? T("inspect.less")
                    : T("inspect.more", new { count = HiddenRows(index) });
                b.DrawString(Game1.smallFont, more, new Vector2(link.X, link.Y), UiColors.Dim);
                }
            }

            // ── Нижний ряд: кнопки ──
            var menuBtn   = MenuBtnRect(index);
            var selectBtn = SelectBtnRect(index);

            bool menuHover   = menuBtn.Contains(mouse);
            bool selectHover = selectBtn.Contains(mouse);

            if (menuBtn.Y >= ContentTop && menuBtn.Bottom <= ContentBottom)
                drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                    menuBtn.X, menuBtn.Y, menuBtn.Width, menuBtn.Height,
                    menuHover ? new Color(90, 110, 150) : new Color(70, 88, 120), 0.8f, false);

            string menuLabel = T("inspect.btn.menu");
            var menuSz = Game1.smallFont.MeasureString(menuLabel);
            if (menuBtn.Y >= ContentTop && menuBtn.Bottom <= ContentBottom)
                UiTheme.DrawText(b, menuLabel, Game1.smallFont,
                    new Vector2(menuBtn.X + (menuBtn.Width - menuSz.X) / 2f,
                                menuBtn.Y + (menuBtn.Height - menuSz.Y) / 2f),
                    Color.White);

            // Ванильная деревянная кнопка: тёмный текст читается на пергаменте.
            if (selectBtn.Y >= ContentTop && selectBtn.Bottom <= ContentBottom)
                UiTheme.DrawButton(b, selectBtn, SelectLabel(selected), selectHover,
                    selected ? UiColors.Wood : UiColors.Ink);

        }

        /// <summary>Счётчик на нижней рамке окна: номер первого видимого NPC и всего на тайле.</summary>
        private void DrawCounterPlate(SpriteBatch b, int boxH)
        {
            if (_npcData.Count == 0) return;

            string counter = T("inspect.counter", new
            {
                index = FirstVisibleCard + 1,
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

        private int ContentTop => BY + HEADER_H;

        /// <summary>Высота списка внутри окна: нижний отступ оставляет место плашке счётчика.</summary>
        private int ContentHeight => Math.Max(1,
            Math.Min(VisibleCards * CARD_H, BoxH - HEADER_H - 24));

        private int ContentBottom => ContentTop + ContentHeight;

        private int TotalCardHeight
        {
            get
            {
                int height = 0;
                for (int i = 0; i < _npcData.Count; i++) height += CardSlotHeight(i);
                return height;
            }
        }

        private int MaxScrollPixels => Math.Max(0, TotalCardHeight - ContentHeight);
        private int ScrollPixels => (int)Math.Round(_scrollPixels);

        private int CardContentTop(int index)
        {
            int top = 0;
            for (int i = 0; i < index && i < _npcData.Count; i++)
                top += CardSlotHeight(i);
            return top;
        }

        private int CardTopFor(int index) =>
            ContentTop + CardContentTop(index) - ScrollPixels;

        private int FirstVisibleCard
        {
            get
            {
                int bestIndex = -1;
                int bestVisible = 0;

                for (int i = 0; i < _npcData.Count; i++)
                {
                    int top = Math.Max(CardTopFor(i), ContentTop);
                    int bottom = Math.Min(CardTopFor(i) + CardSlotHeight(i), ContentBottom);
                    int visible = bottom - top;
                    if (visible <= 0) continue;

                    if (visible > bestVisible)
                    {
                        bestVisible = visible;
                        bestIndex = i;
                    }
                }

                return bestIndex >= 0 ? bestIndex : 0;
            }
        }

        private void ClampScrollState()
        {
            int max = MaxScrollPixels;
            _scrollTarget = MathHelper.Clamp(_scrollTarget, 0f, max);
            _scrollPixels = MathHelper.Clamp(_scrollPixels, 0f, max);
        }

        private void UpdateScrollAnimation(GameTime time)
        {
            ClampScrollState();

            float dt = (float)time.ElapsedGameTime.TotalSeconds;
            if (dt <= 0f) return;

            float before = _scrollPixels;
            float t = 1f - (float)Math.Exp(-SCROLL_SMOOTHING * dt);
            _scrollPixels += (_scrollTarget - _scrollPixels) * t;
            if (Math.Abs(_scrollTarget - _scrollPixels) < 0.5f)
                _scrollPixels = _scrollTarget;

            // Регионы кнопок заданы в экранных координатах — после сдвига их нужно пересобрать.
            if (Math.Abs(_scrollPixels - before) >= 0.01f)
                RebuildInteractive();
        }

        private void ScrollToCardTop(int index)
        {
            _scrollTarget = Math.Min(CardContentTop(index), MaxScrollPixels);
            ClampScrollState();
        }

        /// <summary>Рост карточки при раскрытии расписания или подсписка.</summary>
        private int CardSlotHeight(int index)
        {
            if (index < 0 || index >= _npcData.Count) return CARD_H;

            var data = _npcData[index];
            int scheduleH = SingleColumn(index) ? ShownRows(index) * ROW_H : ROW_H;
            int linkH = HasHiddenRows(index) ? 22 : 0;

            int content = ROWS_TOP + scheduleH + DetailBlockHeight(index)
                + linkH + 10 + BTN_H + 12;

            return Math.Max(CARD_H, content + 14);
        }

        private bool SingleColumn(int index) =>
            _expandedCard == index || _detailCard == index;

        private int ShownRows(int index) =>
            _expandedCard == index ? _npcData[index].Schedule.Count : 0;

        private ScheduleView ViewFor(int index) =>
            ScheduleView.Create(_npcData[index].Schedule, Game1.timeOfDay,
                _npcData[index].Npc?.currentLocation?.Name);

        private int HiddenRows(int index) => ViewFor(index).HiddenRows;
        private bool HasHiddenRows(int index) => ViewFor(index).HasHiddenRows;

        private int DetailBlockHeight(int index) =>
            index == _detailCard && _detailLines.Count > 0
                ? _detailLines.Count * DETAIL_H + 8
                : 0;

        /// <summary>Строки расписания, которые видны в карточке: их же используют клики.</summary>
        private List<(int Row, Rectangle Rect)> ScheduleRowRects(int index)
        {
            var result = new List<(int, Rectangle)>();
            var data = _npcData[index];
            var card = CardRect(index);

            // В свёрнутой карточке строки заменены одной горизонтальной строкой «сейчас → далее».
            if (!SingleColumn(index)) return result;

            int y = card.Y + ROWS_TOP;
            for (int row = 0; row < ShownRows(index); row++)
            {
                result.Add((row, new Rectangle(card.X + 20, y, card.Width - 40, 20)));
                y += ROW_H;
                if (_detailCard == index && _detailRow == row)
                    y += DetailBlockHeight(index);
            }

            return result;
        }

        private static float ScheduleTimeColumnWidth =>
            Game1.smallFont.MeasureString("00:00–00:00").X + 4f;

        private bool IsCurrentSpan(ScheduleSpan span) =>
            Game1.timeOfDay >= span.Start && Game1.timeOfDay <= span.End;

        private bool IsPastSpan(ScheduleSpan span) =>
            Game1.timeOfDay > span.End;

        private Color SpanTimeColor(ScheduleSpan span) =>
            IsFiltered(span.Start) || IsPastSpan(span) ? UiColors.Dim
            : IsCurrentSpan(span) ? UiColors.Leaf
            : UiColors.Time;

        private Color SpanLocationColor(ScheduleSpan span) =>
            IsFiltered(span.Start) || IsPastSpan(span) ? UiColors.Dim
            : IsCurrentSpan(span) ? UiColors.Ink
            : UiColors.InkSoft;

        private void DrawScheduleRow(SpriteBatch b, NpcCardData data, int row, Rectangle rect)
        {
            var entry = data.Schedule[row];
            string time = FormatSpanTime(entry);

            UiTheme.DrawText(b, time, Game1.smallFont,
                new Vector2(rect.X, rect.Y), SpanTimeColor(entry));

            float timeW = ScheduleTimeColumnWidth;
            string loc = UiTextFit.Fit(Game1.smallFont, DisplayLocation(entry.Location),
                rect.Width - timeW - 6);

            UiTheme.DrawText(b, loc, Game1.smallFont,
                new Vector2(rect.X + timeW + 6, rect.Y), SpanLocationColor(entry));
        }

        /// <summary>Свёрнутая строка: текущая стоянка и следующая остановка.</summary>
        private void DrawQuickSchedule(SpriteBatch b, ScheduleView view, Rectangle card)
        {
            if (!view.Current.HasValue && !view.Next.HasValue) return;

            int x = card.X + 20;
            int y = card.Y + ROWS_TOP;
            if (y < ContentTop || y + ROW_H > ContentBottom) return;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int width = card.Width - 40;
            int gap = (int)Math.Ceiling(Game1.smallFont.MeasureString("  →  ").X);
            int slot = view.Next.HasValue ? Math.Max(80, (width - gap) / 2) : width;

            if (view.Current.HasValue)
                DrawQuickStop(b, view.Current.Value, x, y, slot, mouse);
            if (view.Next.HasValue)
            {
                UiTheme.DrawText(b, "  →  ", Game1.smallFont,
                    new Vector2(x + slot, y), UiColors.Dim);
                DrawQuickStop(b, view.Next.Value, x + slot + gap, y, slot, mouse);
            }
        }

        private string FormatStopTime(ScheduleStop stop)
        {
            if (stop.NowOnly) return T("inspect.now");
            if (stop.UntilOnly)
                return T("inspect.until", new { time = RouteRenderer.FormatTime(stop.End) });

            return FormatSpanTime(stop.Start, stop.End);
        }

        private void DrawQuickStop(SpriteBatch b, ScheduleStop stop, int x, int y,
            int width, Point mouse)
        {
            string time = FormatStopTime(stop);
            float timeW = Game1.smallFont.MeasureString(time).X;
            string display = DisplayLocation(stop.Location);
            string loc = UiTextFit.Fit(Game1.smallFont, display,
                Math.Max(1, width - timeW - 6));

            Color timeColor = stop.IsCurrent ? UiColors.Leaf
                : stop.IsPast || IsFiltered(stop.Start) ? UiColors.Dim
                : UiColors.Time;
            Color locColor = stop.IsCurrent ? UiColors.Ink
                : stop.IsPast || IsFiltered(stop.Start) ? UiColors.Dim
                : UiColors.InkSoft;

            UiTheme.DrawText(b, time, Game1.smallFont,
                new Vector2(x, y), timeColor);
            UiTheme.DrawText(b, loc, Game1.smallFont,
                new Vector2(x + timeW + 6, y), locColor);

            if (loc != display && new Rectangle(x, y, width, ROW_H).Contains(mouse))
                _lineTip = display;
        }

        /// <summary>Смежные локации под выбранной строкой, без отдельного окна.</summary>
        private void DrawInlineDetail(SpriteBatch b, Rectangle rowRect)
        {
            int y = rowRect.Bottom + 4;
            int x = rowRect.X + 14;
            int width = rowRect.Width - 14;

            foreach (var line in _detailLines)
            {
                if (y + DETAIL_H > ContentBottom) break;
                if (y < ContentTop)
                {
                    y += DETAIL_H;
                    continue;
                }

                string shown = UiTextFit.Fit(Game1.smallFont, line.Text, width);
                UiTheme.DrawText(b, shown, Game1.smallFont,
                    new Vector2(x, y), line.Color);
                y += DETAIL_H;
            }
        }

        private List<(string Text, Color Color)> BuildDetailLines(NpcCardData data, int row)
        {
            var lines = new List<(string, Color)>();
            if (data?.Schedule == null || row < 0 || row >= data.Schedule.Count)
                return lines;

            var span = data.Schedule[row];

            if (row > 0)
            {
                var previous = data.Schedule[row - 1];
                if (!string.Equals(previous.Location, span.Location,
                        StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add((T("inspect.list.start", new
                    {
                        location = DisplayLocation(previous.Location),
                        time     = RouteRenderer.FormatTime(previous.End)
                    }), UiColors.InkSoft));

                    var path = LocationTravel.FindPath(previous.Location, span.Location);
                    if (path.Count > 2)
                    {
                        var times = LocationTravel.EstimateTimes(
                            previous.End, span.Start, path.Count - 1);

                        for (int i = 1; i < path.Count - 1; i++)
                        {
                            lines.Add((T("inspect.list.via", new
                            {
                                time     = RouteRenderer.FormatTime(times[i]),
                                location = DisplayLocation(path[i])
                            }), UiColors.Time));
                        }
                    }
                    else if (path.Count == 0)
                    {
                        lines.Add((T("inspect.list.noPath"), UiColors.Dim));
                    }
                }
            }

            lines.Add((T("inspect.list.finish", new
            {
                location = DisplayLocation(span.Location),
                time     = RouteRenderer.FormatTime(span.Start)
            }), UiColors.Ink));

            return lines;
        }

        /// <summary>Ссылка «Ещё N» / «Свернуть» под расписанием.</summary>
        private Rectangle MoreLinkRect(int index)
        {
            var card = CardRect(index);

            string label = _expandedCard == index
                ? T("inspect.less")
                : T("inspect.more", new { count = HiddenRows(index) });

            int y = card.Y + ROWS_TOP + (SingleColumn(index)
                ? ShownRows(index) * ROW_H
                : ROW_H) + DetailBlockHeight(index) + 4;

            return new Rectangle(card.X + 20, y,
                (int)Math.Ceiling(Game1.smallFont.MeasureString(label).X) + 4, 20);
        }

        private void DrawStatusTime(SpriteBatch b, string shown, int time,
            int x, int y, Color color)
        {
            if (string.IsNullOrEmpty(shown)) return;

            string token = RouteRenderer.FormatTime(time);
            int at = shown.IndexOf(token, StringComparison.Ordinal);
            if (at < 0) return;

            float tx = x + Game1.smallFont.MeasureString(shown.Substring(0, at)).X;
            b.DrawString(Game1.smallFont, token, new Vector2(tx, y), color);
        }

        private void ToggleExpanded(int index)
        {
            if (_expandedCard == index)
            {
                _expandedCard = -1;
                ClearDetail();
            }
            else
            {
                _expandedCard = index;
                ClearDetail();
            }

            ScrollToCardTop(index);
            RebuildInteractive();
        }

        private void ToggleDetail(int index, int row)
        {
            if (_detailCard == index && _detailRow == row)
            {
                ClearDetail();
                RebuildInteractive();
                return;
            }

            _detailCard = index;
            _detailRow = row;
            _detailLines.Clear();
            _detailLines.AddRange(BuildDetailLines(_npcData[index], row));

            if (CardContentTop(index) + CardSlotHeight(index) >
                (int)Math.Round(_scrollTarget) + ContentHeight)
                ScrollToCardTop(index);

            RebuildInteractive();
        }

        private void ClearDetail()
        {
            _detailCard = -1;
            _detailRow = -1;
            _detailLines.Clear();
            ClampScrollState();
        }

        // ── Скроллбар ─────────────────────────────────────────────────────────────

        private int ScrollTrackTop => ContentTop + 4;
        private int ScrollTrackH   => ContentHeight;

        private Rectangle ScrollTrackRect() =>
            new Rectangle(BX + BoxW - PAD - 20, ScrollTrackTop, 18, ScrollTrackH);

        private int ScrollThumbH =>
            UiMath.ThumbHeight(ScrollTrackH, TotalCardHeight, ContentHeight, 24);

        private int ScrollThumbY =>
            UiMath.ThumbY(ScrollTrackTop, ScrollTrackH, ScrollThumbH,
                ScrollPixels, MaxScrollPixels);

        private void DrawScrollbar(SpriteBatch b)
        {
            UiTheme.DrawScrollbar(b, ScrollTrackRect(), ScrollThumbY, ScrollThumbH);
        }

        private void ApplyScrollFromY(int y)
        {
            if (MaxScrollPixels <= 0) return;

            _scrollTarget = UiMath.ScrollFromThumbY(y, ScrollTrackTop, ScrollTrackH,
                ScrollThumbH, MaxScrollPixels);
            _scrollPixels = _scrollTarget;
            ClampScrollState();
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
                    if (HasHiddenRows(i)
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
            // Колесо над портретом меняет масштаб карты, а не прокручивает карточки.
            if (_previewIndex >= 0 && _showMapPreview)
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

        // ── Внутренняя модель данных ──────────────────────────────────────────────

        private class NpcCardData
        {
            public string Name;
            public string TimeInfo;
            public string Source;

            /// <summary>Ссылка на игрового NPC — «Сейчас» и «следующий пункт» читаются живьём.</summary>
            public NPC Npc;

            /// <summary>Склеенные отрезки расписания; отображаемое имя считается при рисовании.</summary>
            public List<ScheduleSpan> Schedule;

            public Texture2D Portrait;
        }
    }
}
