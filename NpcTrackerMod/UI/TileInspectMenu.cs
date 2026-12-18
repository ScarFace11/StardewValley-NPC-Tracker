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
    public partial class TileInspectMenu : IClickableMenu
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
        private int CounterFooter => Math.Max(InspectFavoritesRules.ResetFooter, UiMetrics.SmallLineH);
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

        // Нижняя полоса: с «Ещё N» выше, иначе под кнопку сброса и счётчик.
        private int FooterH => _npcData.Count > VisibleCards ? MoreFooter : CounterFooter;

        /// <summary>Высота меню по реальным слотам карточек: с «Ещё N» слот выше CARD_H.</summary>
        private int BoxH => InspectLayoutRules.BoxHeight(HEADER_H, UiMetrics.Gap,
            VisibleSlotHeight, FooterH, _npcData.Count == 0, UiMetrics.SmallLineH);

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

        // Жители тайла на момент открытия: выбор NPC не должен убирать с карточки остальных.
        private readonly List<(string NpcName, string TimeInfo)> _tileOwners
            = new List<(string, string)>();

        /// <summary>NPC, через которого открыли инспектор: его карточка не исчезает при снятии выбора.</summary>
        private readonly string _pinnedNpc;
        private readonly Func<Point, List<(string NpcName, string TimeInfo)>> _refreshOwners;
        private int _dataRevision;
        private string _selectionSignature;

        // ── Скролл ────────────────────────────────────────────────────────────────
        private float _scrollPixels;
        private float _scrollTarget;
        private bool _draggingScroll;

        // Полный текст обрезанной строки карточки под курсором.
        private string _lineTip;

        // ── Навигация с клавиатуры/геймпада ───────────────────────────────────────
        private readonly List<(Rectangle Rect, Action Action)> _interactive
            = new List<(Rectangle, Action)>();
        // Номер карточки для каждого региона фокуса: у кнопки закрытия -1.
        private readonly List<int> _interactiveCards = new List<int>();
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

        // Игровые лица включены в настройках; иначе сначала берётся портрет.
        private readonly bool _useGameFaces;

        // Цвет маршрута берётся из той же настройки, что и в мире.
        private readonly Color _routeColor;

        // Оформление маршрута пишется в конфиг; сохранение и перерисовку делает ModEntry.
        private readonly ModConfig _config;
        private readonly Action _saveConfig;
        private readonly Action _onRouteStyleChanged;

        /// <summary>Снимает выбор со всех жителей через ModEntry: выбор меняется только там.</summary>
        private readonly Action _onResetSelection;

        // Ширина подписи сброса в нижней полосе окна.
        private int _favoritesLabelW;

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
            bool useGameFaces = true,
            Func<Point, List<(string NpcName, string TimeInfo)>> refreshOwners = null,
            string routeColor = null,
            string pinnedNpc = null,
            ModConfig config = null,
            Action saveConfig = null,
            Action onRouteStyleChanged = null,
            Action onResetSelection = null)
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
            _useGameFaces = useGameFaces;
            _routeColor = ModConfig.ParseColor(routeColor, Color.Green);
            _config = config;
            _saveConfig = saveConfig;
            _onRouteStyleChanged = onRouteStyleChanged;
            _onResetSelection = onResetSelection;
            _refreshOwners = refreshOwners;
            _pinnedNpc = pinnedNpc;
            _owners = owners ?? new List<(string NpcName, string TimeInfo)>();
            _tileOwners.AddRange(_owners);
            _dataRevision = _registry.Store.Revision;
            _selectionSignature = SelectionSignature();

            _npcData = TileInspectProvider.Build(
                _registry, _state, _owners, gameNpcs, _state.SelectedNpcNames, _pinnedNpc);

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

            // Ширина подписи сброса меряется здесь: окно и язык меняются редко, а рисуется она каждый кадр.
            _favoritesLabelW =
                (int)Math.Ceiling(UiMeasure.Width(Game1.smallFont, T("inspect.favorites.reset")));

            _closeBtn = new ClickableTextureComponent(
                new Rectangle(BX + width - 50, BY + 8, 44, 44),
                Game1.mouseCursors, new Rectangle(337, 494, 12, 12), 3.5f);

            RebuildInteractive();
        }

        // ── Избранные ────────────────────────────────────────────────────────────────

        private readonly InspectPopups _popups = new InspectPopups();
        private int _styleOpen { get => _popups.StyleOpen; set => _popups.StyleOpen = value; }
        private int _alertOpen { get => _popups.AlertOpen; set => _popups.AlertOpen = value; }

        // Колокол и кнопка сброса живут только для избранных жителей.
        private bool IsFavourite(string npcName) =>
            InspectFavoritesRules.IsFavourite(_state.SelectedNpcNames, npcName);

        private bool BellVisibleFor(int index) =>
            InspectFavoritesRules.BellVisible(AlertControlsVisible, _state.SelectedNpcNames,
                _npcData[index].Name);

        // Один список флагов на отрисовку, хит-тест и регионы фокуса: решение не может разойтись.
        private bool[] BellFlags()
        {
            var names = new string[_npcData.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _npcData[i].Name;
            return InspectFavoritesRules.BellFlags(AlertControlsVisible, _state.SelectedNpcNames, names);
        }

        // Кнопка сброса: в узком окне без подписи, но всегда кликабельная.
        private InspectResetButton? FavoritesResetButton() =>
            InspectFavoritesRules.Reset(_state.SelectedNpcNames.Count, BX, BoxW, BY + BoxH, PAD,
                _favoritesLabelW);

        private void DrawFavoritesReset(SpriteBatch b, InspectResetButton button)
        {
            var rect = new Rectangle(button.X, button.Y, button.Width, button.Height);
            bool hover = InspectFavoritesRules.ClicksReset(button, Game1.getMouseX(), Game1.getMouseY());
            UiTheme.DrawButton(b, rect,
                button.Compact ? string.Empty : T("inspect.favorites.reset"), hover);

            // Значок вместо подписи: сердце с косой чертой — «снять всех».
            if (button.Compact) DrawFavouritesResetIcon(b, rect, hover);

            if (hover)
                IClickableMenu.drawHoverText(b, T("inspect.favorites.reset.tip"), Game1.smallFont);
        }

        private static void DrawFavouritesResetIcon(SpriteBatch b, Rectangle rect, bool hover)
        {
            Color ink = hover ? UiColors.Ink : UiColors.InkSoft;
            var heart = new Rectangle(211, 428, 7, 6);
            var origin = new Vector2(rect.Center.X - 11, rect.Center.Y - 10);
            b.Draw(Game1.mouseCursors, origin, heart, ink, 0f, Vector2.Zero, 3f,
                SpriteEffects.None, 0.9f);

            // Диагональ блоками 2×2: поворот батча не нужен.
            for (int i = 0; i < 9; i++)
                b.Draw(Game1.staminaRect,
                    new Rectangle((int)origin.X + 2 + i * 2, (int)origin.Y + 2 + i * 2, 2, 2), ink);
        }

        private void ResetFavorites()
        {
            // Сброс закрывает открытые попапы, а не оставляет их на снятых жителях.
            _popups.CloseAll();
            _onResetSelection?.Invoke();
            Game1.playSound("smallSelect");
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
        private bool IsFiltered(int time) => RouteTimeFilter.IsAfterFilter(time, _state.TimeFilter);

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

                if (_npcData.Count == 0)
                {
                    DrawCentered(b, T("inspect.empty"),
                        BY + InspectLayoutRules.EmptyTextTop(HEADER_H, UiMetrics.Gap,
                            UiMetrics.SmallLineH), UiColors.InkSoft);
                }
                else
                {
                    DrawCardList(b);
                    DrawCounterPlate(b, h);
                }
                DrawStyleList(b);
                DrawAlertPlate(b);
                DrawStyleButtonTip(b);
                DrawAlertTips(b);
                DrawSnapFocus(b);
                _closeBtn.draw(b);
                if (FavoritesResetButton() is InspectResetButton favoritesReset)
                    DrawFavoritesReset(b, favoritesReset);

                // Подсказка относится к содержимому списка: над шапкой окна её не показываем.
                if (_lineTip != null
                    && Game1.getMouseY() >= ContentTop && Game1.getMouseY() < ContentBottom)
                    IClickableMenu.drawHoverText(b, _lineTip, Game1.smallFont);

                // Превью карты рисуется поверх карточек и только при наведении на портрет.
                if (_previewIndex >= 0 && _previewIndex < _npcData.Count)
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

        // Ножницы для списка: карточки уезжают под кромку окна, а не гаснут целиком.
        private readonly RasterizerState _clipRasterizer = new RasterizerState { ScissorTestEnable = true };

        /// <summary>Рисует карточки с обрезкой по области контента, чтобы край не мигал при прокрутке.</summary>
        private void DrawCardList(SpriteBatch b)
        {
            var device = Game1.graphics.GraphicsDevice;
            var previousScissor = device.ScissorRectangle;
            // Ножницы живут в пикселях текущей цели рендера: при UI-масштабе это uiScreen.
            var clip = Rectangle.Intersect(
                new Rectangle(BX, ContentTop, BoxW, ContentHeight),
                device.Viewport.Bounds);

            // Батан игры закрывается только на время списка: остальное меню рисуется как обычно.
            b.End();
            bool begun = false;

            try
            {
                device.ScissorRectangle = clip;
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp,
                    DepthStencilState.None, _clipRasterizer);
                begun = true;

                for (int i = 0; i < _npcData.Count; i++)
                {
                    int cardTop = CardTopFor(i);
                    if (cardTop >= ContentBottom) break;
                    if (cardTop + CardSlotHeight(i) <= ContentTop) continue;

                    DrawCard(b, _npcData[i], cardTop, i);
                }

                if (MaxScrollPixels > 0) DrawScrollbar(b);
            }
            finally
            {
                if (begun) b.End();

                device.ScissorRectangle = previousScissor;
                b.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.PointClamp);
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
            var owners = OwnersWithTile(_refreshOwners?.Invoke(_tile) ?? _owners);
            string expandedName = CardNameAt(_expandedCard);
            string detailName = CardNameAt(_detailCard);
            string styleName = CardNameAt(_styleOpen);
            string alertName = CardNameAt(_alertOpen);
            string previewName = CardNameAt(_previewIndex);
            int detailRow = _detailRow;

            _npcData.Clear();
            _npcData.AddRange(TileInspectProvider.Build(
                _registry, _state, owners, _registry.GameNpcs, _state.SelectedNpcNames, _pinnedNpc));

            // Раскрытие и подсписок привязаны к имени: после пересборки индекс мог указать на другого NPC.
            _expandedCard = ReindexCard(expandedName);
            int newDetail = ReindexCard(detailName);
            int newRow = newDetail >= 0
                ? InspectCardStateRules.ValidRow(detailRow,
                    _npcData[newDetail].Schedule?.Count ?? 0)
                : -1;
            if (newDetail >= 0 && newRow >= 0)
            {
                _detailCard = newDetail;
                _detailRow = newRow;
                _detailLines.Clear();
                _detailLines.AddRange(BuildDetailLines(_npcData[newDetail], newRow));
            }
            else
            {
                ClearDetail();
            }
            _styleOpen = ReindexCard(styleName);
            if (_styleOpen >= 0 && !HasStyleButton(_styleOpen)) _styleOpen = -1;
            _alertOpen = ReindexCard(alertName);
            // Плашка колокола не висит у жителя, которого сняли с избранного.
            if (_alertOpen >= 0 && !IsFavourite(_npcData[_alertOpen].Name)) _alertOpen = -1;
            _previewIndex = ReindexCard(previewName);
            RebuildInteractive();
            ClampScrollState();
        }

        /// <summary>Свежие владельцы тайла плюс жители, которые были на нём при открытии: список не сужается.</summary>
        private List<(string NpcName, string TimeInfo)> OwnersWithTile(
            IEnumerable<(string NpcName, string TimeInfo)> fresh)
        {
            var result = new List<(string NpcName, string TimeInfo)>(_tileOwners);
            if (fresh == null) return result;

            foreach (var owner in fresh)
            {
                if (string.IsNullOrEmpty(owner.NpcName)) continue;
                if (result.Any(o => string.Equals(o.NpcName, owner.NpcName,
                        StringComparison.OrdinalIgnoreCase))) continue;
                result.Add(owner);
            }

            return result;
        }

        private string CardNameAt(int index) =>
            index >= 0 && index < _npcData.Count ? _npcData[index].Name : null;

        private int ReindexCard(string npcName)
        {
            if (string.IsNullOrEmpty(npcName) || _npcData.Count == 0) return -1;

            var names = new string[_npcData.Count];
            for (int i = 0; i < names.Length; i++) names[i] = _npcData[i].Name;
            return InspectCardStateRules.Reindex(names, npcName);
        }

        private string SelectionSignature() =>
            string.Join("|", _state.SelectedNpcNames.OrderBy(n => n, StringComparer.Ordinal).Select(KeyText.Format));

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
            if (!_snapVisible || _snapIndex >= _interactive.Count) return;

            var r = _interactive[_snapIndex].Rect;

            // Кнопки карточек не должны подсвечиваться поверх шапки или нижней кромки.
            if (_interactiveCards[_snapIndex] >= 0
                && (r.Y < ContentTop || r.Bottom > ContentBottom)) return;

            // Рамка фокуса — только обводка: заливка закрывала подпись и рамку элемента.
            UiTheme.DrawRowBorder(b, new Rectangle(r.X - 4, r.Y - 4, r.Width + 8, r.Height + 8),
                UiColors.RowFrame, 3);
        }

        /// <summary>Пересобирает интерактивные регионы: кнопки всех карточек + закрытие.</summary>
        private void RebuildInteractive()
        {
            int keep = _snapIndex;
            _interactive.Clear();
            _interactiveCards.Clear();

            // Владелец региона: номер карточки или -1 для кнопки закрытия.
            void Add(Rectangle rect, Action action, int card)
            {
                _interactive.Add((rect, action));
                _interactiveCards.Add(card);
            }

            bool[] bells = BellFlags();

            // Регистрируются все карточки, включая прокрученные: иначе геймпад до них не доходит.
            for (int i = 0; i < _npcData.Count; i++)
            {
                int idx = i;

                Add(StepsBtnRect(i), () => OpenInSteps(_npcData[idx].Name, playSound: true), i);
                Add(MenuBtnRect(i), () => OpenInMenu(_npcData[idx].Name, playSound: true), i);
                Add(SelectBtnRect(i), () => ToggleNpc(_npcData[idx].Name, playSound: true), i);
                if (bells[idx])
                    Add(AlertBtnRect(i), () => ToggleAlertPlate(idx), i);

                if (_alertOpen != i) continue;
                Add(AlertPrevRect(i), () => StepAlertMinutes(idx, -1, playSound: true), i);
                Add(AlertNextRect(i), () => StepAlertMinutes(idx, +1, playSound: true), i);
                Add(AlertStateRect(i), () =>
                {
                    SetAlertsEnabled(idx, _config.IsAlertMuted(_npcData[idx].Name));
                    Game1.playSound("smallSelect");
                }, i);
            }

            Add(new Rectangle(BX + BoxW - 50, BY + 8, 44, 44), CloseInspector, -1);

            if (FavoritesResetButton() is InspectResetButton favoritesReset)
                Add(new Rectangle(favoritesReset.X, favoritesReset.Y,
                    favoritesReset.Width, favoritesReset.Height), ResetFavorites, -1);

            _snapIndex = _interactive.Count == 0 ? 0 : Math.Min(keep, _interactive.Count - 1);
        }

        public override void receiveGamePadButton(Buttons b)
        {
            switch (b)
            {
                case Buttons.B:
                    if (_styleOpen >= 0)
                    {
                        _styleOpen = -1;
                        break;
                    }
                    if (_alertOpen >= 0)
                    {
                        SetAlertPlate(-1);
                        break;
                    }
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
                case Buttons.DPadLeft:
                case Buttons.LeftThumbstickLeft:
                    if (_alertOpen >= 0) StepAlertMinutes(_alertOpen, -1, playSound: true);
                    break;
                case Buttons.DPadRight:
                case Buttons.LeftThumbstickRight:
                    if (_alertOpen >= 0) StepAlertMinutes(_alertOpen, +1, playSound: true);
                    break;
            }
        }

        public override void receiveKeyPress(Keys key)
        {
            switch (key)
            {
                case Keys.Escape:
                    if (_styleOpen >= 0)
                    {
                        _styleOpen = -1;
                        break;
                    }
                    if (_alertOpen >= 0)
                    {
                        SetAlertPlate(-1);
                        break;
                    }
                    if (_detailCard >= 0)
                    {
                        ClearDetail();
                        RebuildInteractive();
                        break;
                    }
                    if (_expandedCard >= 0)
                    {
                        _expandedCard = -1;
                        RebuildInteractive();
                        break;
                    }
                    CloseInspector();
                    break;
                case Keys.Left:
                    if (_alertOpen >= 0) StepAlertMinutes(_alertOpen, -1, playSound: true);
                    break;
                case Keys.Right:
                    if (_alertOpen >= 0) StepAlertMinutes(_alertOpen, +1, playSound: true);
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
            if (_npcData.Count == 0 || _snapIndex >= _interactiveCards.Count) return;

            int card = _interactiveCards[_snapIndex];
            if (card < 0) return;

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

        private int StepsBtnW => UiButton.Width(T("inspect.btn.steps"));

        private int CardButtonGap => Math.Max(8, UiMetrics.Gap + 1);

        private int CardButtonInsetRight => Math.Max(16, PAD - 6);

        /// <summary>Ширины кнопок нижнего ряда по доступному месту: в узком окне ряд сжимается.</summary>
        private (int Bell, int Steps, int Menu, int Select) CardRowButtons(int index)
        {
            var card = CardRect(index);
            int available = Math.Max(0, card.Width - CARD_INSET - CardButtonInsetRight);
            if (BellVisibleFor(index))
            {
                var fit = InspectCardRowRules.Fit(available, CardButtonGap, 4,
                    BTN_H, StepsBtnW, MenuBtnW, SelectBtnW);
                return (fit.W0, fit.W1, fit.W2, fit.W3);
            }

            var row = InspectCardRowRules.Fit(available, CardButtonGap, 3,
                StepsBtnW, MenuBtnW, SelectBtnW, 0);
            return (0, row.W0, row.W1, row.W2);
        }

        /// <summary>Кнопка «Выбрать/Снять» в нижнем ряду карточки.</summary>
        private Rectangle SelectBtnRect(int index)
        {
            var card = CardRect(index);
            int width = Math.Max(1, CardRowButtons(index).Select);
            return new Rectangle(card.Right - CardButtonInsetRight - width,
                card.Bottom - Math.Max(12, UiMetrics.Gap + 5) - BTN_H, width, BTN_H);
        }

        /// <summary>Кнопка «Меню» в нижнем ряду карточки, слева от кнопки выбора.</summary>
        private Rectangle MenuBtnRect(int index)
        {
            var select = SelectBtnRect(index);
            int width = Math.Max(1, CardRowButtons(index).Menu);
            return new Rectangle(select.X - CardButtonGap - width, select.Y, width, BTN_H);
        }

        /// <summary>Кнопка «Шаги» в нижнем ряду карточки, слева от «Меню».</summary>
        private Rectangle StepsBtnRect(int index)
        {
            var menu = MenuBtnRect(index);
            int width = Math.Max(1, CardRowButtons(index).Steps);
            return new Rectangle(menu.X - CardButtonGap - width, menu.Y, width, BTN_H);
        }

        /// <summary>Превью строится в update: пока курсор на портрете карточки, SpriteBatch не активен.</summary>
        public override void update(GameTime time)
        {
            base.update(time);
            UpdateScrollAnimation(time);

            int hovered = HoveredPortraitIndex();
            if (hovered != _previewIndex)
            {
                _previewIndex = hovered;
                // Вход на портрет: содержимое локации проверяется один раз, даже без событий другого мода.
                if (hovered >= 0) LocationMapPreview.BeginHover();
            }

            if (_previewIndex < 0) return;

            UpdatePreviewTarget(_npcData[_previewIndex]);
            LocationMapPreview.Ensure(_previewLocation, _monitor);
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

        /// <summary>Счётчик на нижней рамке окна: номер последнего видимого NPC и всего на тайле.</summary>
        private void DrawCounterPlate(SpriteBatch b, int boxH)
        {
            if (_npcData.Count == 0) return;

            string counter = T("inspect.counter", new
            {
                index = LastVisibleCard + 1,
                total = _npcData.Count
            });

            // Ширина по шаблону с максимальными цифрами: при прокрутке плашка не меняет размер.
            string digits = new string('9', _npcData.Count.ToString().Length);
            var sz = Game1.smallFont.MeasureString(
                T("inspect.counter", new { index = digits, total = digits }));

            int w = (int)Math.Ceiling(sz.X) + 28;
            int h = (int)Math.Ceiling(sz.Y) + 10;
            int x = BX + (BoxW - w) / 2;
            int y = BY + boxH - h / 2 - 2;

            IClickableMenu.drawTextureBox(b, Game1.menuTexture, UiTheme.BoxSource,
                x, y, w, h, Color.White, 1f, false);

            var textSize = Game1.smallFont.MeasureString(counter);
            b.DrawString(Game1.smallFont, counter,
                new Vector2(x + (w - textSize.X) / 2f, y + (h - textSize.Y) / 2f), UiColors.Ink);
        }

    }
}
