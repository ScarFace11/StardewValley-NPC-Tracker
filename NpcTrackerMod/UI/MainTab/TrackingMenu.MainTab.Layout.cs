using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    public partial class TrackingMenu
    {
        // ── Раскладка ─────────────────────────────────────────────────────────────────
        // Большая таблица — то же окно, но выше: ширину не меняет, снизу места больше.
        private int MainLeft  => MainTableOpen ? MainTablePanelRect().X + 18 : Frame.Left;
        private int MainRight => MainTableOpen ? MainTablePanelRect().Right - 18 : Frame.Right;
        private int MainWidth => Math.Max(1, MainRight - MainLeft);
        private int MainTitleLeft => MainLeft;
        // Справа в шапке стоит кнопка возврата: ширину названия задаёт её левый край.
        private int MainHeaderWidth
        {
            get
            {
                if (!MainTableOpen) return Math.Max(1, MainWidth - (MainTitleLeft - MainLeft));

                return Math.Max(1, MainTableCollapseRect().X - MainGap * 2 - MainLeft);
            }
        }
        // Ширина складывается из частей: отступ, стрелка 2x, зазор, подпись, отступ и запас на округление шрифта.
        private const int MAIN_COLLAPSE_PAD = 10;
        private const int MAIN_COLLAPSE_ICON = 24;
        private const int MAIN_COLLAPSE_GAP = 6;
        private int MainCollapseW => MainLabelW(T("main.table.collapse"))
            + MAIN_COLLAPSE_PAD * 2 + MAIN_COLLAPSE_ICON + MAIN_COLLAPSE_GAP + 2;
        // Первые подписи сидят чуть выше общей рамки контента, чтобы не упираться в заголовок окна.
        // В развёрнутой панели шапка отступает от кромки: снизу всё равно остаётся запас.
        private int MainContentTop => MainTableOpen
            ? MainTablePanelRect().Y + 24
            : Math.Max(Frame.Panel.Y + 26, Frame.Top - 14);
        // Время уходит к самой кромке окна: над ним остаётся место списку.
        private int MainBottom => MainTableOpen
            ? MainTablePanelRect().Bottom - 12
            : Frame.Panel.Bottom - 12;

        private int MainLineH  => Math.Max(24, UiMetrics.SmallLineH);
        private int MainTitleH => Math.Max(28, UiMetrics.DialogueLineH);
        private int MainGap    => Math.Max(6, UiMetrics.Gap - 2);
        private int MainAvatar => Math.Max(28, UiMetrics.SmallH + 4);
        private int MainCardAvatar => Math.Max(52, UiMetrics.SmallH + 18);
        // Запас по высоте нужен рамке выделения, но в тесном окне лишние 8 px съедают целую строку.
        private int MainRowH => MainLineH * 2 + 22;
        // Отступы держат рамку выделения внутри таблицы, не наезжая на её деревянный край.
        private const int MAIN_ROW_PAD_LEFT = 24;
        private const int MAIN_ROW_PAD_RIGHT = 24;
        // Отступ текста от аватара (вторая строка) и зазор до правой колонки времени.
        private const int MAIN_ROW_TEXT_GAP = 10;
        private const int MAIN_COLUMN_GAP = 8;
        private const int MAIN_ROW_FRAME = 3;
        private const int MAIN_ROW_FRAME_INSET_X = 14;
        private const int MAIN_ROW_FRAME_INSET_Y = 6;
        // Две строки вместо трёх: карточка и две строки списка должны помещаться вместе.
        // Вертикальный отступ держит текст внутри карточки, а не приклеивает его к кромке.
        private const int MAIN_CARD_PAD_Y = 10;
        private int MainCardH => Math.Max(MainCardAvatar + MainGap * 2,
            MainLineH * 2 + MAIN_CARD_PAD_Y * 2);
        private int MainScopeFieldH => Math.Max(36, UiMetrics.SmallH + 14);
        private static readonly string[] MainScopeKeys =
            { "main.scope.here", "main.scope.all", "main.scope.selected" };
        // Просвет между соседними строками: он же отступ жёлоба от краёв списка.
        private const int MAIN_ROW_GAP = 4;
        // Малый отступ сверху: первая строка не липнет к деревянной плашке.
        private const int MAIN_TABLE_TOP_PAD = 6;
        // Отступ полосы от деревянной рамки списка: бегунок стоит внутри плашки.
        private const int MAIN_SCROLL_INSET = 8;
        // Жёлоб плюс просвет: строка не заходит под полосу прокрутки.
        private const int MAIN_ROW_SCROLL_GAP = ScrollPane.Width + 12;
        private const int MAIN_LIST_MAX_ROWS = 14;
        private const int MAIN_TABLE_BUTTON = 32;
        private const int MAIN_TABLE_MAX_ROWS = 30;

        // Заголовок остаётся только в развёрнутой панели: в «По локации» место называет поле списка.
        private bool MainTitleVisible => MainTableOpen;

        // На вкладке первым идёт карточка ближайшего события: она и играет роль заголовка.
        private int MainPlaceTitleTop => MainContentTop;
        private int MainModeTop => MainTitleVisible
            ? MainPlaceTitleTop + MainTitleH + MainGap
            : MainCardTop + MainCardH + MainGap;
        private int MainModeH => Math.Max(MainScopeFieldH, UiTheme.SliderTrackH);
        // С заголовком порядок — название, режимы, карточка; без него карточка стоит первой.
        private int MainCardTop => MainTitleVisible
            ? MainModeTop + MainModeH + MainGap
            : MainContentTop;
        // Карточка остаётся всегда, пока три строки помещаются вместе с ней: скрытие — крайний случай.
        private bool MainCardShown => MainTabLayout.ShowsCard(MainTableOpen,
            MainMode == MainViewMode.AtTime, MainThirdRowFits) && MainCardFits(MainMode);

        // Карточка реально помещается в окно: иначе строка жителя должна остаться в списке.
        private bool MainCardFits(MainViewMode viewMode)
        {
            var card = new Rectangle(MainLeft, MainCardTop, MainWidth, MainCardH);
            return MainRowVisible(card) && card.Bottom <= MainListBottomFor(viewMode);
        }

        // Сводка набора — отдельная строка над таблицей: кнопки режимов она больше не сжимает.
        private int MainSummaryTopFor(int cardH) => MainTitleVisible
            ? (cardH > 0 ? MainCardTop + cardH : MainModeTop + MainModeH) + MainGap
            : MainModeTop + MainModeH + MainGap;

        private int MainSummaryTop => MainSummaryTopFor(MainCardShown ? MainCardH : 0);
        // Сброс избранных занимает строку сводки: слева кнопка, справа счётчик набора.
        private bool MainResetVisible => MainMode != MainViewMode.Location
            && MainScopeNow == MainScope.Selected && HasSelection;
        // В «По локации» строка сводки — кнопки групп, а в «избранных» — кнопка сброса.
        private int MainSummaryH => MainMode == MainViewMode.Location || MainResetVisible
            ? MainScopeFieldH : MainLineH;
        // Ширина по подписи (18 px снимает рамка кнопки, ещё 22 — запас), но не больше половины строки.
        private int MainResetBtnW => Math.Min(MainWidth / 2, MainLabelW(T("npc.reset")) + 40);

        private Rectangle? MainSelectionResetRect => MainResetVisible
            ? new Rectangle(MainLeft, MainSummaryTop, MainResetBtnW, MainSummaryH)
            : (Rectangle?)null;
        private int MainListHeaderTop => MainSummaryTop + MainSummaryH + MainGap;
        private int MainListHeaderH => Math.Max(MainLineH, MainScopeFieldH);

        // Поле режима не меняет ширину при смене подписи: меряется по всем вариантам.
        private int MainScopeFieldW
        {
            get
            {
                float widest = 0f;
                foreach (string key in MainScopeKeys)
                    widest = Math.Max(widest, UiMeasure.Width(Game1.smallFont, T(key)));

                int max = Math.Max(1, MainWidth - 120);
                return Math.Min((int)Math.Ceiling(widest) + 76, max);
            }
        }
        private int MainTimeBarH => Math.Max(MainModeH, UiMetrics.ButtonRowH);
        private int MainTimeBarTop => MainBottom - MainTimeBarH;

        private int _mainWorldScroll;
        private bool _mainWorldDragging;
        private bool MainTableOpen
        {
            get => _state.MainTableExpanded;
            set => _state.MainTableExpanded = value;
        }
        private MainRowSource _mainRowSource;

        // Отрисовка и тесты ходят через один и тот же MainRowSource: кеш шага живёт в нём.
        private MainRowSource MainRowAccess => _mainRowSource ??= new MainRowSource(
            () => Game1.timeOfDay, () => Game1.Date.TotalDays,
            () => _registry.Store.Revision, () => _registry.TotalNpcListVersion,
            _ => BuildMainAllRows(), BuildMainLocationRows);
        private bool _mainScopeDropdownOpen;
        private int _mainScopeDropdownIndex;
        private int _mainScopeDropdownScroll;
        private readonly List<MainScope> _mainScopeDropdownValues = new List<MainScope>();
        // Режим вкладки живёт в ModState: меню открывается в том виде, в котором его оставили.
        private MainViewMode MainMode
        {
            get => _state.MainViewMode;
            set => _state.MainViewMode = value;
        }
        private bool _mainTimeDragging;
        private List<MainPresenceRow> _mainTimeRows;
        private int _mainTimeRowsTime = -1;
        private int _mainTimeRowsDay = -1;
        private int _mainTimeRowsRevision = -1;
        private int _mainTimeRowsVersion = -1;

        // Расписания зависят от дня недели: одного времени суток для кеша мало.
        private static int MainCacheDay => Game1.Date.TotalDays;


        private static readonly MainViewMode[] MainModeOrder =
            { MainViewMode.Schedule, MainViewMode.AtTime, MainViewMode.Location };

        private int MainWorldCount => BuildMainFrame().Rows.Count;


        // Три строки с карточкой: список начинается под сводкой и заголовком, кончается над кроссбаром.
        private bool MainThirdRowFits
        {
            get
            {
                if (!MainTableOpen || MainMode != MainViewMode.AtTime) return true;

                int listTop = MainSummaryTopFor(MainCardH) + MainSummaryH + MainGap
                    + MainListHeaderH + MAIN_TABLE_TOP_PAD;
                int listBottom = MainTablePanelRect().Bottom - 12 - MainTimeBarH - MainGap * 2;
                return MainTabLayout.ListRows(listTop, listBottom, MainRowH, 3) >= 3;
            }
        }

        // Отступ от нижней полосы со «Сейчас»: список не липнет к ней.
        private int MainListBottomFor(MainViewMode mode) =>
            (mode == MainViewMode.AtTime ? MainTimeBarTop - MainGap : MainBottom - MainGap)
            - MainGap;

        private int MainListHFor(MainFrame frame) => Math.Max(0, frame.ListBottom - frame.ListTop);

        // Строки всегда уже плашки на место полосы: её появление не растягивает таблицу.
        private int MainRowWidthFor(MainFrame frame) =>
            Math.Max(1, frame.ListWidth - MAIN_ROW_SCROLL_GAP);

        private Rectangle MainWorldRowRect(MainFrame frame, int shown) =>
            new Rectangle(frame.ListLeft, frame.ListTop + shown * MainRowH,
                MainRowWidthFor(frame), MainRowH - MAIN_ROW_GAP);

        // Рамка выделения вписана в строку с отступом от её краёв.
        private static Rectangle MainRowFrameRect(Rectangle row) =>
            new Rectangle(row.X + MAIN_ROW_FRAME_INSET_X, row.Y + MAIN_ROW_FRAME_INSET_Y,
                Math.Max(1, row.Width - MAIN_ROW_FRAME_INSET_X * 2),
                Math.Max(1, row.Height - MAIN_ROW_FRAME_INSET_Y * 2));

        // Полоса идёт от верхнего края плашки и вплотную к правому краю списка.
        private Rectangle MainWorldTrackRect(MainFrame frame)
        {
            int height = Math.Min(frame.ListBottom - frame.TableTop,
                MAIN_TABLE_TOP_PAD + frame.Shown * MainRowH - MAIN_ROW_GAP);
            int x = frame.ListLeft + frame.ListWidth - MAIN_SCROLL_INSET - ScrollPane.Width;
            return new Rectangle(x, frame.TableTop + MAIN_SCROLL_INSET, ScrollPane.Width,
                Math.Max(1, height - MAIN_SCROLL_INSET * 2));
        }

        private int MainWorldThumbH(MainFrame frame) =>
            ScrollPane.ThumbHeight(MainWorldTrackRect(frame),
                Math.Max(1, frame.Rows.Count), frame.Shown);

        private void ScrollMainWorld(MainFrame frame, int delta) =>
            _mainWorldScroll = UiMath.ClampScroll(_mainWorldScroll + delta,
                frame.Rows.Count, frame.Shown);

        // Действие геймпада живёт дольше снимка: для него кадр берётся заново.
        private void ScrollMainWorld(int delta) => ScrollMainWorld(BuildMainFrame(), delta);

        private void ApplyMainWorldScrollFromY(int y)
        {
            var frame = BuildMainFrame();
            var track = MainWorldTrackRect(frame);
            if (track.Height <= 0) return;

            _mainWorldScroll = UiMath.ScrollFromThumbY(y, track.Y, track.Height,
                MainWorldThumbH(frame), frame.MaxScroll);
        }
    }
}
