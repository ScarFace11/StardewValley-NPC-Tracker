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
        private const int CARD_H    = 190;
        // На 1440p и выше окно не должно оставаться трёхкарточным: потолок выше, низ окна всё равно держит VisibleCards.
        private const int CARD_MAX  = 5;
        private const int BTN_H     = 32;

        // Место справа под полоску прокрутки, чтобы карточки не упирались в неё.
        private const int SCROLL_RESERVE = 18;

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

        // «Актуальное»: прячем пункты расписания, которые уже прошли.
        private bool _actualOnly;

        // ── Навигация с клавиатуры/геймпада ───────────────────────────────────────
        private readonly List<(Rectangle Rect, Action Action)> _interactive
            = new List<(Rectangle, Action)>();
        private int  _snapIndex;
        private bool _snapVisible;

        // ── Hover: полное расписание карточки (+N) ─────────────────────────────────
        private List<(int Time, string Location)> _hoverEntries;
        private string _hoverTitle;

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
                    Portrait = npc?.Portrait
                });
            }

            return result;
        }

        /// <summary>Расписание из данных МОДА (то, что реально отрисовано на карте): вариант, если выбран и построен, иначе дневные тайминговые пути.</summary>
        private List<(int Time, string Location)> BuildSchedule(NPC npc, string npcName)
        {
            var result = new List<(int, string)>();
            var store  = _registry.Store;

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
                        result.Add((t, DisplayLocation(loc)));
                }
                return result;
            }

            // Фолбэк: у мода нет данных — показываем сырое игровое расписание.
            if (npc?.Schedule != null)
            {
                foreach (int t in npc.Schedule.Keys.OrderBy(k => k))
                {
                    var entry = npc.Schedule[t];
                    result.Add((t, DisplayLocation(entry.targetLocationName ?? "?")));
                }
            }

            return result;
        }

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
                _hoverEntries = null;
                _hoverTitle   = null;

                var panel = new Rectangle(BX, BY, BoxW, h);
                UiTheme.DrawPanel(b, panel);

                // Заголовок и строка координат — внутри панели, над карточками.
                int contentW = BoxW - PAD * 2;
                // Заголовок живёт между кнопкой «только актуальные» и закрытием, иначе на узком окне они наезжают.
                int titleX = ActualBtnRect().Right + 10;
                var titleArea = new Rectangle(titleX, BY,
                    Math.Max(80, _closeBtn.bounds.X - 10 - titleX), HEADER_H);
                UiTheme.DrawHeader(b, titleArea, T("inspect.title"), Game1.dialogueFont);
                DrawHeaderButtons(b);

                string coords = UiTextFit.Fit(Game1.smallFont, T("inspect.coords", new
                {
                    location = DisplayLocation(_locationName),
                    x = _tile.X,
                    y = _tile.Y,
                    count = _npcData.Count
                }), contentW);
                var coordSz = Game1.smallFont.MeasureString(coords);
                Utility.drawTextWithShadow(b, coords, Game1.smallFont,
                    new Vector2(BX + (BoxW - coordSz.X) / 2f, BY + 54), UiColors.InkSoft);

                int divY = BY + HEADER_H - 10;
                b.Draw(Game1.staminaRect,
                    new Rectangle(BX + PAD, divY, contentW, 2),
                    new Color(180, 155, 110, 150));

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
                        DrawCard(b, _npcData[i], cardTop);
                        cardTop += CARD_H;
                    }

                    if (_npcData.Count > VisibleCards)
                    {
                        DrawScrollbar(b);

                        string counter = T("inspect.pagination", new
                        {
                            from  = _scrollOffset + 1,
                            to    = end,
                            total = _npcData.Count
                        });
                        var cSz = Game1.smallFont.MeasureString(counter);
                        Utility.drawTextWithShadow(b, counter, Game1.smallFont,
                            new Vector2(BX + (BoxW - cSz.X) / 2f, BY + h - 26),
                            UiColors.InkSoft);
                    }
                }

                DrawSnapFocus(b);
                _closeBtn.draw(b);

                if (_hoverEntries != null)
                    DrawScheduleHover(b);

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
            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(BX + (BoxW - sz.X) / 2f, y), color);
        }

        /// <summary>Рисует золотую рамку вокруг элемента, сфокусированного клавиатурой/геймпадом.</summary>
        private void DrawSnapFocus(SpriteBatch b)
        {
            if (!_snapVisible || _interactive.Count == 0) return;
            if (_snapIndex >= _interactive.Count) return;

            var r = _interactive[_snapIndex].Rect;
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 2, r.Y - 2, r.Width + 4, 2), Color.Gold);
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 2, r.Bottom, r.Width + 4, 2), Color.Gold);
            b.Draw(Game1.staminaRect, new Rectangle(r.X - 2, r.Y - 2, 2, r.Height + 4), Color.Gold);
            b.Draw(Game1.staminaRect, new Rectangle(r.Right, r.Y - 2, 2, r.Height + 4), Color.Gold);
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

            _interactive.Add((ActualBtnRect(), (Action)ToggleActualOnly));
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
            int maxOffset = Math.Max(0, _npcData.Count - VisibleCards);
            int newOffset = _scrollOffset;

            if (card < _scrollOffset)
                newOffset = card;
            else if (card >= _scrollOffset + VisibleCards)
                newOffset = card - VisibleCards + 1;

            newOffset = MathHelper.Clamp(newOffset, 0, maxOffset);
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
                BoxW - PAD * 2 - SCROLL_RESERVE, CARD_H - 8);

        /// <summary>Портрет в карточке: наведение на него показывает карту локации NPC.</summary>
        private Rectangle PortraitRect(int cardTop)
        {
            var card = CardRect(cardTop);
            return new Rectangle(card.X + 12, card.Y + 8, 40, 40);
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
            return new Rectangle(card.Right - 12 - SelectBtnW, card.Bottom - 10 - BTN_H,
                SelectBtnW, BTN_H);
        }

        /// <summary>Кнопка «Меню» в нижнем ряду карточки, слева от кнопки выбора.</summary>
        private Rectangle MenuBtnRect(int cardTop)
        {
            var card = CardRect(cardTop);
            var select = SelectBtnRect(cardTop);
            return new Rectangle(select.X - 8 - MenuBtnW, select.Y, MenuBtnW, BTN_H);
        }

        private int ActualBtnW => UiButton.Width(T("inspect.actualOnly"), 86);

        /// <summary>Переключатель «только актуальные пункты» в шапке.</summary>
        private Rectangle ActualBtnRect() =>
            new Rectangle(BX + PAD + 12, BY + 12, ActualBtnW, 32);

        private void DrawHeaderButtons(SpriteBatch b)
        {
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());

            var actual = ActualBtnRect();
            UiTheme.DrawButton(b, actual, T("inspect.actualOnly"), actual.Contains(mouse),
                _actualOnly ? UiColors.Positive : null);
        }

        private void ToggleActualOnly() => _actualOnly = !_actualOnly;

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
                Utility.drawTextWithShadow(b, empty, Game1.smallFont,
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
            Utility.drawTextWithShadow(b, caption, Game1.smallFont,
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

        private void DrawCard(SpriteBatch b, NpcCardData data, int cardTop)
        {
            var card = CardRect(cardTop);
            bool selected = _state.SwitchTargetNPC &&
                            _state.SelectedNpcNames.Contains(data.Name);

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                card.X, card.Y, card.Width, card.Height,
                selected ? new Color(255, 233, 140) : new Color(252, 246, 232), 1f, false);

            int px = card.X + 12;
            int py = card.Y + 8;
            int contentRight = card.Right - 12;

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
                Utility.drawTextWithShadow(b, initial, Game1.smallFont,
                    new Vector2(face.X + (avatar - insz.X) / 2f,
                                face.Y + (avatar - insz.Y) / 2f),
                    UiColors.InkSoft);
            }

            int nameX = px + avatar + 8;
            int chipW = Math.Min((int)Game1.smallFont.MeasureString(data.Source).X + 16, 132);
            int chipX = contentRight - chipW;

            // Чип источника не нужен, если он съедает имя.
            if (chipX - 8 - nameX < 120)
            {
                chipW = 0;
                chipX = contentRight;
            }

            int nameMax = (chipW > 0 ? chipX - 8 : contentRight) - nameX;
            string name = UiTextFit.Fit(Game1.dialogueFont, data.Name, nameMax);
            float nameY = py + (avatar - Game1.dialogueFont.MeasureString(name).Y) / 2f;

            Utility.drawTextWithShadow(b, name, Game1.dialogueFont,
                new Vector2(nameX, nameY),
                selected ? new Color(140, 78, 0) : UiColors.Ink);

            if (chipW > 0)
                DrawSourceChip(b, data.Source, chipX, py + 9, chipW);

            // ── Строка 2: текущая локация и «здесь сейчас» ──
            bool hereNow = data.Npc != null
                           && !string.IsNullOrEmpty(_locationName)
                           && data.Npc.currentLocation?.Name == _locationName
                           && data.Npc.TilePoint.X == _tile.X
                           && data.Npc.TilePoint.Y == _tile.Y;

            string currentLoc = data.Npc?.currentLocation != null
                ? DisplayLocation(data.Npc.currentLocation.Name)
                : "—";
            string locLine = T("inspect.currentLocation", new { location = currentLoc });
            if (!string.IsNullOrEmpty(data.TimeInfo))
                locLine += $"  ({data.TimeInfo})";
            if (hereNow)
                locLine += "  ● " + T("inspect.hereNow");

            Utility.drawTextWithShadow(b,
                UiTextFit.Fit(Game1.smallFont, locLine, contentRight - px),
                Game1.smallFont, new Vector2(px, py + 44),
                hereNow ? UiColors.Positive : UiColors.Ink);

            // ── Строка 3: следующий пункт назначения ──
            string nextDest = ScheduleDisplayHelper.GetNextDestinationLabel(data.Npc, _i18n);
            Utility.drawTextWithShadow(b,
                UiTextFit.Fit(Game1.smallFont,
                    nextDest ?? T("inspect.scheduleFinished"),
                    contentRight - px),
                Game1.smallFont, new Vector2(px, py + 62),
                nextDest != null ? UiColors.Positive : UiColors.InkSoft);

            // ── Разделитель и расписание в две колонки ──
            int dividerY = py + 82;
            b.Draw(Game1.staminaRect,
                new Rectangle(px, dividerY, contentRight - px, 2),
                new Color(180, 155, 110, 150));

            // «Актуальное» прячет пункты, которые уже прошли.
            var entries = _actualOnly
                ? data.Schedule
                    .Where(e => e.Time >= (Context.IsWorldReady ? Game1.timeOfDay : 0))
                    .ToList()
                : data.Schedule;

            int rowsTop = dividerY + 4;
            int colGap  = 12;
            int colW    = Math.Max(80, (contentRight - px - colGap) / 2);
            const int maxShow = 4;

            int  shown = 0, col = 0, sx = px, sy = rowsTop;
            bool anyTruncated = false;

            foreach (var entry in entries)
            {
                if (shown >= maxShow) break;

                bool dim = IsFiltered(entry.Time);
                string time = RouteRenderer.FormatTime(entry.Time);
                Utility.drawTextWithShadow(b, time, Game1.smallFont,
                    new Vector2(sx, sy), dim ? UiColors.Dim : UiColors.Time);

                float timeW = Game1.smallFont.MeasureString(time).X;
                string loc = UiTextFit.Fit(Game1.smallFont, entry.Location,
                    colW - timeW - 10);
                if (loc != entry.Location) anyTruncated = true;

                Utility.drawTextWithShadow(b, loc, Game1.smallFont,
                    new Vector2(sx + timeW + 6, sy), dim ? UiColors.Dim : UiColors.InkSoft);

                col++;
                shown++;
                if (col % 2 == 0) { sx = px; sy += 18; }
                else              { sx = px + colW + colGap; }
            }

            if (entries.Count > maxShow)
            {
                // Счётчик скрытых строк — в свободном месте слева от кнопок.
                var selectRect = SelectBtnRect(cardTop);
                Utility.drawTextWithShadow(b, $"+{entries.Count - maxShow}",
                    Game1.smallFont, new Vector2(px, selectRect.Y + 4), UiColors.InkSoft);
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
            Utility.drawTextWithShadow(b, menuLabel, Game1.smallFont,
                new Vector2(menuBtn.X + (menuBtn.Width - menuSz.X) / 2f,
                            menuBtn.Y + (menuBtn.Height - menuSz.Y) / 2f),
                Color.White);

            Color btnBg = selected
                ? (selectHover ? new Color(190, 55, 35) : new Color(215, 72, 52))
                : (selectHover ? new Color(65, 138, 50) : new Color(48, 118, 36));

            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                selectBtn.X, selectBtn.Y, selectBtn.Width, selectBtn.Height, btnBg, 0.8f, false);

            string btnLabel = SelectLabel(selected);
            var btnSz = Game1.smallFont.MeasureString(btnLabel);
            Utility.drawTextWithShadow(b, btnLabel, Game1.smallFont,
                new Vector2(selectBtn.X + (selectBtn.Width - btnSz.X) / 2f,
                            selectBtn.Y + (selectBtn.Height - btnSz.Y) / 2f),
                Color.White);

            // ── Hover с полным расписанием ──
            bool overflow = entries.Count > maxShow;
            if (overflow || anyTruncated)
            {
                var schedArea = new Rectangle(px, dividerY, Math.Max(1, contentRight - px), 44);
                if (schedArea.Contains(mouse.X, mouse.Y))
                {
                    _hoverEntries = entries;
                    _hoverTitle   = data.Name;
                }
            }
        }

        /// <summary>Hover-панель с полным расписанием карточки; записи после фильтра времени затемняются.</summary>
        private void DrawScheduleHover(SpriteBatch b)
        {
            const int lineH = 20;
            const int pad   = 10;

            float maxW = 0f;
            if (!string.IsNullOrEmpty(_hoverTitle))
                maxW = Game1.smallFont.MeasureString(_hoverTitle).X;

            foreach (var e in _hoverEntries)
            {
                float tw = Game1.smallFont.MeasureString(
                    RouteRenderer.FormatTime(e.Time) + "  " + e.Location).X;
                if (tw > maxW) maxW = tw;
            }

            int w = Math.Min((int)maxW + pad * 2 + 12, Math.Max(160, Game1.uiViewport.Width - 16));
            int h = (_hoverEntries.Count + (_hoverTitle != null ? 1 : 0)) * lineH + pad * 2 + 8;

            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int x = Math.Max(8, Math.Min(mouse.X + 18, Game1.uiViewport.Width  - w - 8));
            int y = Math.Max(8, Math.Min(mouse.Y + 18, Game1.uiViewport.Height - h - 8));

            var hoverPanel = new Rectangle(x, y, w, h);
            drawTextureBox(b, Game1.menuTexture, new Rectangle(0, 256, 60, 60),
                hoverPanel.X, hoverPanel.Y, hoverPanel.Width, hoverPanel.Height,
                new Color(252, 246, 232), 1f, false);

            int ty = y + pad;

            if (!string.IsNullOrEmpty(_hoverTitle))
            {
                Utility.drawTextWithShadow(b, _hoverTitle, Game1.smallFont,
                    new Vector2(x + pad, ty), UiColors.Ink);
                ty += lineH;
            }

            foreach (var e in _hoverEntries)
            {
                bool dim = IsFiltered(e.Time);
                string time = RouteRenderer.FormatTime(e.Time);

                Utility.drawTextWithShadow(b, time, Game1.smallFont,
                    new Vector2(x + pad, ty), dim ? UiColors.Dim : UiColors.Time);

                float tw = Game1.smallFont.MeasureString(time).X;
                string loc = UiTextFit.Fit(Game1.smallFont, e.Location, w - pad * 2 - tw - 8);
                Utility.drawTextWithShadow(b, loc, Game1.smallFont,
                    new Vector2(x + pad + tw + 8, ty), dim ? UiColors.Dim : UiColors.InkSoft);

                ty += lineH;
            }
        }

        /// <summary>Маленький чип с именем источника (мода); текст обрезается по ширине чипа.</summary>
        private static void DrawSourceChip(SpriteBatch b, string source, int x, int y, int chipW)
        {
            var rect = new Rectangle(x, y, chipW, 22);
            b.Draw(Game1.staminaRect, rect, new Color(185, 165, 120, 160));

            string shown = UiTextFit.Fit(Game1.smallFont, source, chipW - 12);
            var sz = Game1.smallFont.MeasureString(shown);
            Utility.drawTextWithShadow(b, shown, Game1.smallFont,
                new Vector2(rect.X + 6, rect.Y + (rect.Height - sz.Y) / 2f), new Color(80, 65, 40));
        }

        // ── Скроллбар ─────────────────────────────────────────────────────────────

        private int ScrollTrackTop => BY + HEADER_H + 4;
        private int ScrollTrackH   => VisibleCards * CARD_H;

        private Rectangle ScrollTrackRect() =>
            new Rectangle(BX + BoxW - PAD - 8, ScrollTrackTop, 6, ScrollTrackH);

        private int ScrollThumbH =>
            UiMath.ThumbHeight(ScrollTrackH, _npcData.Count, VisibleCards, 20);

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

                if (ActualBtnRect().Contains(x, y)) { ToggleActualOnly(); return; }

                if (_npcData.Count > VisibleCards && ScrollTrackRect().Contains(x, y))
                {
                    _draggingScroll = true;
                    ApplyScrollFromY(y);
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                int cardTop = BY + HEADER_H;
                int end = Math.Min(_scrollOffset + VisibleCards, _npcData.Count);

                for (int i = _scrollOffset; i < end; i++)
                {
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
            public List<(int Time, string Location)> Schedule;

            public Texture2D Portrait;
        }
    }
}
