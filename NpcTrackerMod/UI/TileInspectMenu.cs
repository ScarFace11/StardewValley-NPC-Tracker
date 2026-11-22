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
        private int PAD       => UiMetrics.InspectPad;
        private int HEADER_H  => UiMetrics.InspectHeaderH;
        // Базовая высота — свёрнутая карточка: шапка, две остановки и ряд кнопок.
        private int CARD_H =>
            ROWS_TOP + 2 * ROW_H + CardRowGap + BTN_H + CardBottomPad + CardSlotPad;
        private int ROW_H     => UiMetrics.InspectRowH;
        private int DETAIL_H  => UiMetrics.InspectDetailH;
        // Верхний отступ шапки совпадает с отступом портрета: строка имени и лицо начинаются на одной линии.
        private int CardTopInset => Math.Max(10, UiMetrics.Gap + 3);
        // Высота шапки — более высокое из двух: лицо или имя с маршрутом.
        private int CardHeadH => Math.Max(UiMetrics.AvatarSize, UiMetrics.DialogueLineH);
        private int ROWS_TOP  =>
            CardTopInset + CardRouteY + UiMetrics.SmallLineH + CardRouteGap;
        // Единый левый отступ карточки: строки расписания и подсказки не липнут к рамке.
        private int CARD_INSET => Math.Max(28, PAD + 6);
        private const int CARD_MAX  = 5;
        private int BTN_H     => UiMetrics.InspectButtonH;
        private int MORE_H    => UiMetrics.InspectButtonH;
        private int CardRouteY => CardHeadH + CardRouteGap;
        private int CardSlotPad => Math.Max(10, UiMetrics.Gap + 2);
        private int CardRowGap => Math.Max(6, UiMetrics.Gap);
        private int CardBottomPad => Math.Max(12, UiMetrics.Gap + 4);
        // Нижний отступ под счётчик страниц и его вариант, когда карточек больше, чем видно.
        private int CounterFooter => Math.Max(24, UiMetrics.SmallLineH);
        private int MoreFooter => Math.Max(26, UiMetrics.SmallLineH) + UiMetrics.Gap;
        private int AvatarSize => UiMetrics.AvatarSize;

        // Место справа под полоску прокрутки, чтобы карточки не упирались в неё.
        private const int SCROLL_RESERVE = 26;
        private const int WHEEL_SCROLL_STEP = 72;
        private const float SCROLL_SMOOTHING = 18f;

        private int BoxW => width;

        /// <summary>Сколько карточек влезает по высоте окна: на маленьком экране показываем меньше.</summary>
        private int VisibleCards =>
            Math.Min(MathHelper.Clamp((Game1.uiViewport.Height - HEADER_H - 44) / CARD_H, 1, CARD_MAX),
                MenuCardLimit);

        /// <summary>Потолок карточек по высоте основного меню: инспектор не должен быть выше него.</summary>
        private int MenuCardLimit
        {
            get
            {
                int reserved = HEADER_H + UiMetrics.Gap + MoreFooter;
                return Math.Max(1, (TrackingMenu.BOX_H - reserved) / CARD_H);
            }
        }

        /// <summary>Высота меню по реальным слотам карточек: с «Ещё N» слот выше CARD_H.</summary>
        private int BoxH =>
            HEADER_H + UiMetrics.Gap
            + VisibleSlotHeight
            + (_npcData.Count > VisibleCards ? MoreFooter : CounterFooter);

        // ── Зависимости ───────────────────────────────────────────────────────────
        private readonly IMonitor _monitor;
        private readonly ModState _state;
        private readonly NpcRegistry _registry;
        private readonly ITranslationHelper _i18n;

        /// <summary>Callback, переключающий NPC в множестве выбранных. Реализован в ModEntry.</summary>
        private readonly Action<string> _onToggleNpc;

        /// <summary>Открывает главное меню с этим NPC (кнопка «Меню» на карточке).</summary>
        private readonly Action<string> _onOpenInMenu;

        /// <summary>Открывает меню на «Маршрутах» с пошаговым просмотром этого NPC (кнопка «Шаги»).</summary>
        private readonly Action<string> _onOpenSteps;

        // ── Данные ────────────────────────────────────────────────────────────────
        private readonly Point _tile;

        /// <summary>Внутреннее имя локации тайла (для бейджа «здесь сейчас»).</summary>
        private readonly string _locationName;

        private readonly List<NpcCardData> _npcData;
        private readonly List<(string NpcName, string TimeInfo)> _owners;
        private readonly Func<Point, List<(string NpcName, string TimeInfo)>> _refreshOwners;
        private int _dataRevision;
        private string _selectionSignature;
        private double _updatedAtMs = -10000;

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
        private readonly List<DetailLine> _detailLines = new List<DetailLine>();

        // Высоты слотов кэшируются: CardSlotHeight строит ScheduleView, а BoxH/ContentHeight читаются каждый кадр.
        private int[] _slotHeights = Array.Empty<int>();
        private int _slotHeightsKey = int.MinValue;

        // Высоты свёрнутых слотов: из них считается окно, поэтому раскрытие их не сбрасывает.
        private int[] _baseSlotHeights = Array.Empty<int>();
        private int _baseSlotHeightsKey = int.MinValue;

        // Строка подмаршрута: время и локация выровнены по колонкам.
        private readonly struct DetailLine
        {
            public DetailLine(string time, string location, Color timeColor, Color locationColor)
            {
                Time = time;
                Location = location;
                TimeColor = timeColor;
                LocationColor = locationColor;
            }

            public string Time { get; }
            public string Location { get; }
            public Color TimeColor { get; }
            public Color LocationColor { get; }
        }

        // ── Превью карты ──────────────────────────────────────────────────────────
        private string _previewLocation;
        private Point  _previewTile;

        // Портрет под курсором, чья карта показывается; -1 — превью скрыто.
        private int _previewIndex = -1;

        // Карту в инспекторе можно выключить в настройках.
        private readonly bool _showMapPreview;

        // Игровые лица включены в настройках; иначе сначала берётся портрет.
        private readonly bool _useGameFaces;

        // Цвет маршрута берётся из той же настройки, что и в мире.
        private readonly Color _routeColor;

        // Буфер time filter для превью: не аллоцируем наборы на каждый кадр.
        private readonly Dictionary<string, HashSet<TilePoint>> _previewRouteBuffer
            = new Dictionary<string, HashSet<TilePoint>>(StringComparer.Ordinal);

        // Общий набор тайлов текущих маршрутов в кадре превью; пересобирается только при смене состояния.
        private readonly HashSet<TilePoint> _previewRouteTiles = new HashSet<TilePoint>();
        private string _previewRouteKey;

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
            Action<string> onOpenSteps = null,
            bool showMapPreview = true,
            bool useGameFaces = true,
            Func<Point, List<(string NpcName, string TimeInfo)>> refreshOwners = null,
            string routeColor = null)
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
            _onOpenSteps = onOpenSteps;
            _showMapPreview = showMapPreview;
            _useGameFaces = useGameFaces;
            _routeColor = ModConfig.ParseColor(routeColor, Color.Green);
            _refreshOwners = refreshOwners;
            _owners = owners ?? new List<(string NpcName, string TimeInfo)>();
            _dataRevision = _registry.Store.Revision;
            _selectionSignature = SelectionSignature();

            _npcData = TileInspectProvider.Build(
                _registry, _state, _owners, gameNpcs, _state.SelectedNpcNames);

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

        /// <summary>Время отрезка: «09:30» для мгновенной записи и «09:30–15:00» для стоянки.</summary>
        private static string FormatSpanTime(ScheduleSpan span) =>
            FormatSpanTime(span.Start, span.End);

        private static string FormatSpanTime(int start, int end) =>
            start == end
                ? DisplayText.Time(start)
                : DisplayText.Time(start) + "–" + DisplayText.Time(end);

        private string ForecastTime(int time) =>
            T("inspect.forecast", new { time = DisplayText.Time(time) });

        /// <summary>Локализованное имя локации с очисткой внутренних имён модовых карт.</summary>
        private string DisplayLocation(string name) => DisplayText.Location(name, _i18n);

        /// <summary>Запись расписания скрыта фильтром времени?</summary>
        private bool IsFiltered(int time) => _state.TimeFilter >= 0 && time > _state.TimeFilter;

        // ── Отрисовка ────────────────────────────────────────────────────────────

        public override void draw(SpriteBatch b)
        {
            try
            {
                RefreshIfDirty();
                int h = BoxH;
                _lineTip      = null;
                ClampScrollState();

                var panel = new Rectangle(BX, BY, BoxW, h);
                UiTheme.DrawPanel(b, panel);

                // Заголовок и строка координат — внутри панели, над карточками.
                int contentW = BoxW - PAD * 2;
                // Плашка сидит по центру верхней границы, как у остальных окон мода.
                UiTheme.DrawTitlePlate(b, panel, T("inspect.title"));

                int lineH = UiMetrics.SmallLineH;
                int coordsY = BY + Math.Max(54, HEADER_H - lineH * 2 + 14);
                UiText.Draw(b, Game1.smallFont, T("inspect.coords", new
                {
                    location = DisplayLocation(_locationName),
                    x = _tile.X,
                    y = _tile.Y,
                    count = _npcData.Count
                }), new Rectangle(BX + PAD, coordsY, contentW, lineH),
                    UiColors.InkSoft, UiTextAlign.Center, 1f, false, 0f,
                    full => _lineTip = full);

                if (Game1.currentGameTime != null
                    && Game1.currentGameTime.TotalGameTime.TotalMilliseconds - _updatedAtMs < 2500)
                {
                    string updated = T("inspect.updated");
                    var updatedSz = Game1.smallFont.MeasureString(updated);
                    UiTheme.DrawText(b, updated, Game1.smallFont,
                        new Vector2(BX + (BoxW - updatedSz.X) / 2f,
                            coordsY + Math.Max(20, lineH - 6)), UiColors.Muted);
                }

                if (_npcData.Count == 0)
                {
                    DrawCentered(b, T("inspect.empty"),
                        BY + HEADER_H + Math.Max(40, UiMetrics.SmallLineH + 14), UiColors.InkSoft);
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
                _monitor.Log($"Ошибка отрисовки инспектора тайла: {ex.Message}", LogLevel.Error);
                base.draw(b);
                drawMouse(b);
            }
        }

        /// <summary>Обновляет открытый инспектор, когда маршруты изменились, не закрывая меню.</summary>
        private void RefreshIfDirty()
        {
            int revision = _registry.Store.Revision;
            string selection = SelectionSignature();
            if (revision == _dataRevision && selection == _selectionSignature) return;

            _dataRevision = revision;
            _selectionSignature = selection;
            var owners = _refreshOwners?.Invoke(_tile) ?? _owners;

            _npcData.Clear();
            _npcData.AddRange(TileInspectProvider.Build(
                _registry, _state, owners, _registry.GameNpcs, _state.SelectedNpcNames));

            if (_expandedCard >= _npcData.Count) _expandedCard = -1;
            if (_detailCard >= _npcData.Count) ClearDetail();
            _updatedAtMs = Game1.currentGameTime?.TotalGameTime.TotalMilliseconds ?? 0;
            RebuildInteractive();
            ClampScrollState();
        }

        private string SelectionSignature() =>
            string.Join("|", _state.SelectedNpcNames.OrderBy(n => n, StringComparer.Ordinal));

        private void DrawCentered(SpriteBatch b, string text, int y, Color color)
        {
            int lineH = (int)Math.Ceiling(Game1.smallFont.MeasureString("Ag").Y);
            UiText.Draw(b, Game1.smallFont, text,
                new Rectangle(BX + PAD, y, BoxW - PAD * 2, lineH),
                color, UiTextAlign.Center, 1f, false, 0f,
                full => _lineTip = full);
        }

        /// <summary>Рисует золотую рамку вокруг элемента, сфокусированного клавиатурой/геймпадом.</summary>
        private void DrawSnapFocus(SpriteBatch b)
        {
            if (!_snapVisible || _interactive.Count == 0) return;
            if (_snapIndex >= _interactive.Count) return;

            var r = _interactive[_snapIndex].Rect;

            // Кнопки карточек не должны подсвечиваться поверх шапки или нижней кромки.
            if (_snapIndex < _npcData.Count * 3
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

                _interactive.Add((StepsBtnRect(i),
                    (Action)(() => OpenInSteps(_npcData[idx].Name, playSound: true))));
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
            new Rectangle(BX + PAD, CardTopFor(index) + Math.Max(4, UiMetrics.Gap / 2),
                BoxW - PAD * 2 - SCROLL_RESERVE,
                CardSlotHeight(index) - CardSlotPad);

        private int CardInnerLeft(Rectangle card) => card.X + Math.Max(20, PAD);
        private int CardInnerRight(Rectangle card) => card.Right - Math.Max(20, PAD);
        private int CardNameX(Rectangle card) =>
            CardInnerLeft(card) + AvatarSize + Math.Max(12, UiMetrics.Gap);
        private int CardRouteGap => Math.Max(6, UiMetrics.Gap - 1);

        /// <summary>Строки расписания начинаются сразу под маршрутом: статуса между ними больше нет.</summary>
        private int CardRowsTop(int index) => ROWS_TOP;

        /// <summary>Зона закрепления карточки: с отступом от края; раскрытая карточка закрепляется только за шапку.</summary>
        private Rectangle CardClickRect(int index)
        {
            var card = CardRect(index);
            int height = _expandedCard == index || _detailCard == index
                ? Math.Min(card.Height, CardRowsTop(index) - 12)
                : card.Height - 12;

            int inset = Math.Max(6, UiMetrics.Gap - 1);
            return new Rectangle(card.X + inset, card.Y + inset,
                Math.Max(1, card.Width - inset * 2), Math.Max(1, height));
        }

        /// <summary>Портрет в карточке: наведение на него показывает карточку локации NPC.</summary>
        private Rectangle PortraitRect(int index)
        {
            var card = CardRect(index);
            return new Rectangle(card.X + Math.Max(16, PAD - 6),
                card.Y + CardTopInset + (CardHeadH - AvatarSize) / 2, AvatarSize, AvatarSize);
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
            return new Rectangle(card.Right - Math.Max(16, PAD - 6) - SelectBtnW,
                card.Bottom - Math.Max(12, UiMetrics.Gap + 5) - BTN_H, SelectBtnW, BTN_H);
        }

        /// <summary>Кнопка «Меню» в нижнем ряду карточки, слева от кнопки выбора.</summary>
        private Rectangle MenuBtnRect(int index)
        {
            var card = CardRect(index);
            var select = SelectBtnRect(index);
            return new Rectangle(select.X - Math.Max(8, UiMetrics.Gap + 1) - MenuBtnW,
                select.Y, MenuBtnW, BTN_H);
        }

        private int StepsBtnW => UiButton.Width(T("inspect.btn.steps"));

        /// <summary>Кнопка «Шаги» в нижнем ряду карточки, слева от «Меню».</summary>
        private Rectangle StepsBtnRect(int index)
        {
            var menu = MenuBtnRect(index);
            return new Rectangle(menu.X - Math.Max(8, UiMetrics.Gap + 1) - StepsBtnW,
                menu.Y, StepsBtnW, BTN_H);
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
            b.Draw(Game1.staminaRect, strip, new Color(246, 233, 200));

            UiText.Draw(b, Game1.smallFont,
                DisplayLocation(_previewLocation) + "      " + T("inspect.map.zoomHint"),
                new Rectangle(strip.X + 5, strip.Y, strip.Width - 10, strip.Height),
                UiColors.Ink, UiTextAlign.Center, 1f, true, 0f,
                full => _lineTip = full);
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
            _previewLocation,
            _registry.Store.Revision,
            _selectionSignature,
            _state.SwitchTargetNPC,
            _state.CurrentNpcName ?? string.Empty,
            _state.StepNpcName ?? string.Empty,
            _state.SwitchGlobalNpcPath,
            _state.RouteStepMode,
            _state.RouteStepIndex,
            _state.TimeFilter,
            _state.SelectedVariantKey ?? string.Empty,
            _registry.TotalNpcList.Count);

        /// <summary>Добавляет в набор тайлы маршрута одного NPC для текущей локации превью.</summary>
        private void AddPreviewRouteTiles(HashSet<TilePoint> result, string npcName)
        {
            if (result == null || string.IsNullOrEmpty(npcName)
                || string.IsNullOrEmpty(_previewLocation)) return;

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

        /// <summary>Пустое расписание: одна приглушённая строка вместо пустой полки под маршрутом.</summary>
        private void DrawEmptyScheduleHint(SpriteBatch b, Rectangle card, int index)
        {
            int y = card.Y + CardRowsTop(index);
            if (y < ContentTop || y + ROW_H > ContentBottom) return;

            UiTheme.DrawText(b, T("inspect.scheduleFinished"), Game1.smallFont,
                new Vector2(card.X + CARD_INSET, y), UiColors.Dim);
        }

        /// <summary>Лицо или портрет NPC; без портрета всегда рисуется голова из спрайта.</summary>
        private void DrawCardPortrait(SpriteBatch b, NpcCardData data, Rectangle portraitRect)
        {
            var face = new Rectangle(portraitRect.X + 2, portraitRect.Y + 2,
                portraitRect.Width - 4, portraitRect.Height - 4);

            if (NpcAvatarDraw.TryDraw(b, data.Npc, data.Portrait, face,
                preferPortrait: !_useGameFaces))
                return;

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
            if (card.Y + Math.Max(60, UiMetrics.DialogueH + UiMetrics.SmallH) > ContentBottom) return;

            int px = CardInnerLeft(card);
            int py = card.Y + CardTopInset;
            int contentRight = CardInnerRight(card);

            // Шапка не должна вылезать в заголовок окна при пиксельной прокрутке.
            bool headerVisible = card.Y >= ContentTop;
            if (headerVisible)
            {

            // ── Строка 1: портрет, имя, чип источника ──
            int avatar = AvatarSize;
            DrawCardPortrait(b, data, PortraitRect(index));

            int nameX = px + avatar + Math.Max(12, UiMetrics.Gap);

            // Имя получает всю ширину: чип мода больше не отнимает её у названия.
            string name = UiText.Fit(Game1.dialogueFont, data.Name,
                contentRight - nameX);
            float nameY = py + (CardHeadH - Game1.dialogueFont.MeasureString(name).Y) / 2f;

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

            // ── Строка 2: маршрут; мод и пояснения остаются в подсказке ──
            string issue = DescribeIssue(data);
            if (!string.IsNullOrEmpty(data.BuildError))
                issue = T("npc.issue.error") + ": " + data.BuildError;

            string routeLine = T("inspect.route", new
            {
                route = string.IsNullOrEmpty(data.RouteKey)
                    ? "—"
                    : data.RouteKey.Replace('_', ' ')
            });

            // Время прохода по тайлу раньше стояло в строке статуса; метка нужна, а строки больше нет.
            if (!string.IsNullOrEmpty(data.TimeInfo))
                routeLine += " · " + data.TimeInfo;

            string routeTip = routeLine;
            if (!string.IsNullOrEmpty(data.Source))
                routeTip += " · " + data.Source;
            if (!string.IsNullOrEmpty(issue))
                routeTip += " · " + issue;

            string routeShown = UiText.Fit(Game1.smallFont, routeLine, contentRight - nameX);
            int routeY = py + CardRouteY;
            UiTheme.DrawText(b, routeShown, Game1.smallFont,
                new Vector2(nameX, routeY), UiColors.Muted);

            if ((routeShown != routeLine || routeTip != routeLine)
                && new Rectangle(nameX, routeY, contentRight - nameX, UiMetrics.SmallLineH)
                    .Contains(Game1.getMouseX(), Game1.getMouseY()))
            {
                _lineTip = routeTip;
            }

            }

            // ── Расписание: свёрнуто — одна строка «сейчас → далее», раскрыто — все строки ──
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            var view = ScheduleView.Create(data.Schedule, Game1.timeOfDay,
                data.Npc?.currentLocation?.Name);

            if (SingleColumn(index))
            {
                if (data.Schedule == null || data.Schedule.Count == 0)
                    DrawEmptyScheduleHint(b, card, index);

                foreach (var (row, rect) in ScheduleRowRects(index))
                {
                    if (rect.Y < ContentTop || rect.Bottom > ContentBottom) continue;

                    bool isCurrent = view.Current.HasValue && view.Current.Value.IsCurrent
                        && view.CurrentSpanIndex == row;
                    bool isHover = rect.Contains(mouse);

                    if (isCurrent || isHover)
                        UiTheme.DrawRowFill(b, rect,
                            isHover ? UiColors.RowHover * 0.75f : UiColors.RowCurrent * 0.62f);

                    DrawScheduleRow(b, data, row, rect);

                    if (_detailCard == index && _detailRow == row)
                        DrawInlineDetail(b, rect);
                }
            }
            else
            {
                DrawQuickSchedule(b, view, card, index);
            }

            if (HasHiddenRows(index))
            {
                var link = MoreLinkRect(index);
                if (link.Y >= ContentTop && link.Bottom <= ContentBottom)
                {
                    bool linkHover = link.Contains(mouse);
                    bool expanded = _expandedCard == index;

                    // Ссылка выглядит кнопкой: ванильная плашка, а не строка текста.
                    UiTheme.DrawRowBox(b, link,
                        linkHover ? new Color(255, 236, 190) : Color.White);

                    var labelRect = new Rectangle(link.X + 10, link.Y,
                        Math.Max(1, link.Width - 30), link.Height);
                    UiText.Draw(b, Game1.smallFont, MoreLabel(index),
                        labelRect, expanded || linkHover ? UiColors.Ink : UiColors.Muted,
                        UiTextAlign.Left, 1f, false, 0f);

                    if (!expanded)
                    {
                        // Ванильная стрелка справа: ссылка читается как переход, а не как подпись.
                        b.Draw(Game1.mouseCursors,
                            new Rectangle(link.Right - 20, link.Y + (link.Height - 11) / 2, 12, 11),
                            new Rectangle(365, 495, 12, 11), Color.White);
                    }
                }
            }

            // ── Нижний ряд: кнопки ──
            var stepsBtn  = StepsBtnRect(index);
            var menuBtn   = MenuBtnRect(index);
            var selectBtn = SelectBtnRect(index);

            bool stepsHover  = stepsBtn.Contains(mouse);
            bool menuHover   = menuBtn.Contains(mouse);
            bool selectHover = selectBtn.Contains(mouse);

            if (stepsBtn.Y >= ContentTop && stepsBtn.Bottom <= ContentBottom)
                UiTheme.DrawButton(b, stepsBtn, T("inspect.btn.steps"), stepsHover,
                    stepsHover ? UiColors.Gold : UiColors.Ink);

            if (menuBtn.Y >= ContentTop && menuBtn.Bottom <= ContentBottom)
                UiTheme.DrawButton(b, menuBtn, T("inspect.btn.menu"), menuHover,
                    menuHover ? UiColors.Gold : UiColors.Ink);

            // Ванильная деревянная кнопка: тёмный текст читается на пергаменте.
            if (selectBtn.Y >= ContentTop && selectBtn.Bottom <= ContentBottom)
                UiTheme.DrawButton(b, selectBtn, SelectLabel(selected), selectHover,
                    selected ? UiColors.Wood : UiColors.Ink);

        }

        private string DescribeIssue(NpcCardData data)
        {
            NpcScheduleIssue issue = data.Issue;
            var labels = new List<string>(4);
            if ((issue & NpcScheduleIssue.Building) != 0)
                labels.Add(T(data.ScheduleLoaded
                    ? "npc.issue.routePending" : "npc.issue.building"));
            if ((issue & NpcScheduleIssue.BuildError) != 0) labels.Add(T("npc.issue.error"));
            if ((issue & NpcScheduleIssue.NpcNotFound) != 0) labels.Add(T("npc.issue.npcNotFound"));
            if ((issue & NpcScheduleIssue.TokenSkipped) != 0) labels.Add(T("npc.issue.tokenSkipped"));
            if ((issue & NpcScheduleIssue.ConditionFalse) != 0) labels.Add(T("npc.issue.conditionFalse"));
            if ((issue & NpcScheduleIssue.SourceSkipped) != 0) labels.Add(T("npc.issue.sourceSkipped"));
            if ((issue & NpcScheduleIssue.NoSchedule) != 0)
                labels.Add(T(data.ScheduleLoaded
                    ? "npc.issue.routePending" : "npc.issue.noSchedule"));
            return labels.Count > 0 ? string.Join(" · ", labels) : null;
        }

        /// <summary>Счётчик на нижней рамке окна: номер последнего видимого NPC и всего на тайле.</summary>
        private void DrawCounterPlate(SpriteBatch b, int boxH)
        {
            if (_npcData.Count == 0) return;

            string counter = T("inspect.counter", new
            {
                index = LastVisibleCard + 1,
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
            Math.Min(VisibleSlotHeight, BoxH - HEADER_H - CounterFooter));

        private int ContentBottom => ContentTop + ContentHeight;

        /// <summary>Сумма свёрнутых слотов на экране: окно от раскрытия карточки не меняется.</summary>
        private int VisibleSlotHeight
        {
            get
            {
                int count = Math.Min(_npcData.Count, VisibleCards);
                int height = 0;
                for (int i = 0; i < count; i++) height += BaseSlotHeight(i);
                return height;
            }
        }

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

        private int LastVisibleCard
        {
            get
            {
                int last = -1;

                for (int i = 0; i < _npcData.Count; i++)
                {
                    int top = Math.Max(CardTopFor(i), ContentTop);
                    int bottom = Math.Min(CardTopFor(i) + CardSlotHeight(i), ContentBottom);
                    if (bottom > top) last = i;
                }

                return last >= 0 ? last : 0;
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

        /// <summary>Ключ кэша: данные, раскрытие и время суток меняют высоту слотов.</summary>
        private int SlotHeightsKey()
        {
            unchecked
            {
                int key = _dataRevision;
                key = key * 397 ^ _npcData.Count;
                key = key * 397 ^ _expandedCard;
                key = key * 397 ^ _detailCard;
                key = key * 397 ^ _detailRow;
                key = key * 397 ^ _detailLines.Count;
                key = key * 397 ^ Game1.timeOfDay;
                return key;
            }
        }

        /// <summary>Пересчитывает высоты слотов только при смене данных, раскрытия или времени.</summary>
        private void EnsureSlotHeights()
        {
            int key = SlotHeightsKey();
            if (key == _slotHeightsKey && _slotHeights.Length == _npcData.Count) return;

            _slotHeightsKey = key;
            if (_slotHeights.Length != _npcData.Count)
                _slotHeights = new int[_npcData.Count];

            for (int i = 0; i < _npcData.Count; i++)
                _slotHeights[i] = ComputeSlotHeight(i);
        }

        /// <summary>Ключ свёрнутых высот: раскрытие и подсписок в него не входят.</summary>
        private int BaseSlotHeightsKey()
        {
            unchecked
            {
                int key = _dataRevision;
                key = key * 397 ^ _npcData.Count;
                key = key * 397 ^ Game1.timeOfDay;
                return key;
            }
        }

        /// <summary>Высота свёрнутого слота: окно и нижний отступ считаются только по ней.</summary>
        private int BaseSlotHeight(int index)
        {
            if (index < 0 || index >= _npcData.Count) return CARD_H;

            int key = BaseSlotHeightsKey();
            if (key == _baseSlotHeightsKey && _baseSlotHeights.Length == _npcData.Count)
                return _baseSlotHeights[index];

            _baseSlotHeightsKey = key;
            if (_baseSlotHeights.Length != _npcData.Count)
                _baseSlotHeights = new int[_npcData.Count];

            for (int i = 0; i < _npcData.Count; i++)
                _baseSlotHeights[i] = ComputeSlotHeight(i, expanded: false);

            return _baseSlotHeights[index];
        }

        /// <summary>Рост карточки при раскрытии расписания или подсписка.</summary>
        private int CardSlotHeight(int index)
        {
            if (index < 0 || index >= _npcData.Count) return CARD_H;

            EnsureSlotHeights();
            return _slotHeights[index];
        }

        private int ComputeSlotHeight(int index) =>
            ComputeSlotHeight(index, SingleColumn(index));

        /// <summary>Высота слота: свёрнутый вариант не зависит от раскрытия и подсписка.</summary>
        private int ComputeSlotHeight(int index, bool expanded)
        {
            int scheduleH = expanded
                ? ShownRows(index) * ROW_H
                : QuickScheduleRows(index) * ROW_H;
            int linkH = HasHiddenRows(index) ? MORE_H : 0;
            int detailH = expanded ? DetailBlockHeight(index) : 0;

            int content = CardRowsTop(index) + scheduleH + detailH
                + linkH + CardRowGap + BTN_H + CardBottomPad;

            return Math.Max(CARD_H, content + CardSlotPad);
        }

        private bool SingleColumn(int index) =>
            _expandedCard == index || _detailCard == index;

        /// <summary>Свёрнутая карточка показывает текущую и следующую остановку отдельными полными строками.</summary>
        private int QuickScheduleRows(int index)
        {
            var view = ViewFor(index);
            return view.Current.HasValue && view.Next.HasValue ? 2 : 1;
        }

        private int ShownRows(int index) =>
            _expandedCard == index ? _npcData[index].Schedule.Count : 0;

        private ScheduleView ViewFor(int index) =>
            ScheduleView.Create(_npcData[index].Schedule, Game1.timeOfDay,
                _npcData[index].Npc?.currentLocation?.Name);

        private int HiddenRows(int index) => ViewFor(index).HiddenRows;
        private bool HasHiddenRows(int index) => ViewFor(index).HasHiddenRows;

        private int DetailBlockHeight(int index) =>
            index == _detailCard && _detailLines.Count > 0
                ? _detailLines.Count * DETAIL_H + 12
                : 0;

        /// <summary>Строки расписания, которые видны в карточке: их же используют клики.</summary>
        private List<(int Row, Rectangle Rect)> ScheduleRowRects(int index)
        {
            var result = new List<(int, Rectangle)>();
            var data = _npcData[index];
            var card = CardRect(index);

            // В свёрнутой карточке строки заменены одной горизонтальной строкой «сейчас → далее».
            if (!SingleColumn(index)) return result;

            int y = card.Y + CardRowsTop(index);
            for (int row = 0; row < ShownRows(index); row++)
            {
                result.Add((row, new Rectangle(card.X + CARD_INSET, y,
                    card.Width - CARD_INSET - 20, Math.Max(20, ROW_H - 8))));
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

        private Color SpanTimeColor(ScheduleSpan span)
        {
            if (IsFiltered(span.Start)) return UiColors.Muted;
            if (IsPastSpan(span)) return UiColors.Dim;
            return IsCurrentSpan(span) ? UiColors.Leaf : UiColors.Time;
        }

        private Color SpanLocationColor(ScheduleSpan span)
        {
            if (IsFiltered(span.Start)) return UiColors.Muted;
            if (IsPastSpan(span)) return UiColors.Dim;
            return IsCurrentSpan(span) ? UiColors.Ink : UiColors.InkSoft;
        }

        private void DrawScheduleRow(SpriteBatch b, NpcCardData data, int row, Rectangle rect)
        {
            var entry = data.Schedule[row];
            string time = FormatSpanTime(entry);

            UiTheme.DrawText(b, time, Game1.smallFont,
                new Vector2(rect.X, rect.Y), SpanTimeColor(entry));

            float timeW = ScheduleTimeColumnWidth;
            string display = DisplayLocation(entry.Location);
            string loc = UiText.Fit(Game1.smallFont, display,
                rect.Width - timeW - 6);

            UiTheme.DrawText(b, loc, Game1.smallFont,
                new Vector2(rect.X + timeW + 6, rect.Y), SpanLocationColor(entry));

            if (loc != display && rect.Contains(Game1.getMouseX(), Game1.getMouseY()))
                _lineTip = display;
        }

        /// <summary>Свёрнутая строка: текущая стоянка и следующая остановка.</summary>
        private void DrawQuickSchedule(SpriteBatch b, ScheduleView view, Rectangle card, int index)
        {
            if (!view.Current.HasValue && !view.Next.HasValue)
            {
                DrawEmptyScheduleHint(b, card, index);
                return;
            }

            int x = card.X + CARD_INSET;
            int y = card.Y + CardRowsTop(index);
            if (y < ContentTop || y + ROW_H > ContentBottom) return;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int width = card.Width - CARD_INSET - 12;

            // Полная ширина строки: длинные английские локации не обрезаются в двух колонках.
            if (view.Current.HasValue)
                DrawQuickStop(b, view.Current.Value, x, y, width, mouse);
            if (view.Next.HasValue)
            {
                int nextY = y + ROW_H;
                if (nextY + ROW_H <= ContentBottom)
                {
                    UiTheme.DrawText(b, ">  ", Game1.smallFont,
                        new Vector2(x, nextY), UiColors.Dim);
                    int indent = Math.Max(24, UiMetrics.SmallH + 4);
                    DrawQuickStop(b, view.Next.Value, x + indent, nextY,
                        Math.Max(1, width - indent), mouse);
                }
            }
        }

        private string FormatStopTime(ScheduleStop stop)
        {
            if (stop.NowOnly) return T("inspect.now");
            if (stop.UntilOnly)
                return T("inspect.until", new { time = DisplayText.Time(stop.End) });

            return FormatSpanTime(stop.Start, stop.End);
        }

        private void DrawQuickStop(SpriteBatch b, ScheduleStop stop, int x, int y,
            int width, Point mouse)
        {
            string time = FormatStopTime(stop);
            float timeW = Game1.smallFont.MeasureString(time).X;
            string display = DisplayLocation(stop.Location);
            string loc = UiText.Fit(Game1.smallFont, display,
                Math.Max(1, width - timeW - 6));

            Color timeColor = stop.IsCurrent ? UiColors.Leaf
                : IsFiltered(stop.Start) ? UiColors.Muted
                : stop.IsPast ? UiColors.Dim
                : UiColors.Time;
            Color locColor = stop.IsCurrent ? UiColors.Ink
                : IsFiltered(stop.Start) ? UiColors.Muted
                : stop.IsPast ? UiColors.Dim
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
            int y = rowRect.Bottom + 8;
            int x = rowRect.X + 18;
            int width = rowRect.Width - 18;
            float timeW = ScheduleTimeColumnWidth;

            foreach (var line in _detailLines)
            {
                if (y + DETAIL_H > ContentBottom) break;
                if (y < ContentTop)
                {
                    y += DETAIL_H;
                    continue;
                }

                UiTheme.DrawText(b, line.Time, Game1.smallFont,
                    new Vector2(x, y), line.TimeColor);

                string location = UiText.Fit(Game1.smallFont, line.Location,
                    Math.Max(1, width - (int)timeW - 8));
                UiText.Draw(b, Game1.smallFont, location,
                    new Rectangle(x + (int)timeW + 8, y,
                        Math.Max(1, width - (int)timeW - 8), DETAIL_H),
                    line.LocationColor, UiTextAlign.Left, 1f, false, 0f,
                    full => _lineTip = full);
                y += DETAIL_H;
            }
        }

        private List<DetailLine> BuildDetailLines(NpcCardData data, int row)
        {
            var lines = new List<DetailLine>();
            if (data?.Schedule == null || row < 0 || row >= data.Schedule.Count)
                return lines;

            var span = data.Schedule[row];
            bool current = IsCurrentSpan(span);
            Color timeColor = current ? UiColors.Leaf : UiColors.Time;
            int arrival = span.Start;
            bool hasForecast = false;

            if (row > 0)
            {
                var previous = data.Schedule[row - 1];
                if (!string.Equals(previous.Location, span.Location,
                        StringComparison.OrdinalIgnoreCase))
                {
                    lines.Add(new DetailLine(
                        DisplayText.Time(previous.End),
                        DisplayLocation(previous.Location),
                        timeColor, UiColors.InkSoft));

                    Dictionary<string, List<TilePoint>> segments = null;
                    data.RouteSteps?.TryGetValue(span.Start, out segments);

                    if (segments != null && segments.Count > 0)
                    {
                        var estimate = NpcTravelTime.Estimate(
                            span.Start, segments, TravelSpeed(data),
                            _state.RealMillisecondsPerGameMinute);
                        hasForecast = true;
                        // Строка локации — момент входа в неё; путь до тайла внутри неё не показываем.
                        arrival = estimate.DestinationTime;

                        // Источник уже показан строкой выше; остальные локации — время входа в них.
                        for (int i = 1; i < estimate.Stops.Count - 1; i++)
                        {
                            var stop = estimate.Stops[i];
                            lines.Add(new DetailLine(
                                ForecastTime(stop.Time),
                                "> " + DisplayLocation(stop.Location),
                                timeColor, UiColors.InkSoft));
                        }
                    }
                    else if (data.RouteSteps == null)
                    {
                        // Старые/неполные данные: прежняя оценка по числу переходов.
                        var path = LocationTravel.FindPath(previous.Location, span.Location);
                        if (path.Count > 1)
                        {
                            hasForecast = true;
                            var times = LocationTravel.EstimateTravelTimes(
                                previous.End, span.Start, path.Count - 1);
                            arrival = times[times.Count - 1];

                            for (int i = 1; i < path.Count - 1; i++)
                            {
                                lines.Add(new DetailLine(
                                    ForecastTime(times[i]),
                                    "> " + DisplayLocation(path[i]),
                                    timeColor, UiColors.InkSoft));
                            }
                        }
                        else if (path.Count == 0)
                        {
                            lines.Add(new DetailLine(
                                string.Empty, T("inspect.list.noPath"),
                                UiColors.Time, UiColors.Dim));
                        }
                    }
                }
            }

            lines.Add(new DetailLine(
                hasForecast ? ForecastTime(arrival) : DisplayText.Time(span.Start),
                DisplayLocation(span.Location),
                timeColor,
                current ? UiColors.Ink : UiColors.InkSoft));

            return lines;
        }

        /// <summary>Фактическая скорость NPC с учётом модов, меняющих speed/addedSpeed.</summary>
        private static double TravelSpeed(NpcCardData data)
        {
            NPC npc = data?.Npc;
            if (npc == null && !string.IsNullOrEmpty(data?.Name))
                npc = Game1.getCharacterFromName(data.Name);

            return npc == null
                ? NpcTravelTime.DefaultSpeed
                : Math.Max(1.0, npc.Speed + npc.addedSpeed);
        }

        private string MoreLabel(int index) =>
            _expandedCard == index
                ? T("inspect.less")
                : T("inspect.more", new { count = HiddenRows(index) });

        /// <summary>Кнопка «Ещё N» / «Свернуть» под расписанием.</summary>
        private Rectangle MoreLinkRect(int index)
        {
            var card = CardRect(index);
            string label = MoreLabel(index);

            int y = card.Y + CardRowsTop(index) + (SingleColumn(index)
                ? ShownRows(index) * ROW_H
                : QuickScheduleRows(index) * ROW_H) + DetailBlockHeight(index) + 4;

            int x = card.X + CARD_INSET;
            int width = Math.Min(card.Right - 20 - x,
                (int)Math.Ceiling(Game1.smallFont.MeasureString(label).X) + 38);

            return new Rectangle(x, y, Math.Max(76, width), MORE_H);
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

            // Окно больше не растёт: раскрытая карточка подтягивается к верху списка.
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
                // Клики вне окна инспектора не должны закреплять карточку или нажимать кнопки.
                if (!new Rectangle(BX, BY, BoxW, BoxH).Contains(x, y)) return;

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

    }
}
