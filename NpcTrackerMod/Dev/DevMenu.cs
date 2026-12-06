using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using NpcTrackerMod.Core;
using NpcTrackerMod.Rendering;
using NpcTrackerMod.UI;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Characters;
using StardewValley.Menus;
using StardewValley.Monsters;

namespace NpcTrackerMod
{
    /// <summary>Локальное dev-меню: компилируется только с DeveloperBuild=true.</summary>
    public partial class ModEntry
    {
        private const SButton DevMenuButton = SButton.F8;

        partial void HandleDevKey(SButton button)
        {
            if (button != DevMenuButton) return;

            if (Game1.activeClickableMenu is DevMenu)
            {
                Game1.activeClickableMenu.exitThisMenu();
                Helper.Input.Suppress(button);
                return;
            }

            if (Game1.activeClickableMenu != null || !Context.IsWorldReady) return;

            Game1.activeClickableMenu = new DevMenu(this);
            Game1.playSound("bigSelect");
            Helper.Input.Suppress(button);
        }

        // Питомцы, лошади и монстры не в TotalNpcList: в таблице источников у них своя подпись.
        }


        /// <summary>Компактное dev-меню: обзор, маршруты, источники и инструменты.</summary>
        private sealed partial class DevMenu : IClickableMenu
        {
            private const int MaxW = 920;
            private const int MaxH = 700;
            private const int Pad = 22;
            private const int TabH = 32;
            private const int ButtonH = 32;
            private const int RowH = 24;
            private const int SourceRowH = 26;
            private const int TabCount = 4;
            private const int TabGap = 6;

            private sealed class DevButton
            {
                public Rectangle Rect;
                public string Label;
                public Action Click;
                public Func<bool> State;
            }

            private readonly ModEntry _owner;
            private readonly List<DevButton> _buttons = new List<DevButton>();
            private int _tab;
            private int _sourceScroll;
            private int _contentTop;
            private int _toolbarTop;

            private int BX => xPositionOnScreen;
            private int BY => yPositionOnScreen;

            public DevMenu(ModEntry owner)
                : base(0, 0, MaxW, MaxH)
            {
                _owner = owner ?? throw new ArgumentNullException(nameof(owner));
                Recalculate();
            }

            private void Recalculate()
            {
                width = Math.Min(MaxW, Math.Max(560, Game1.uiViewport.Width - 32));
                height = Math.Min(MaxH, Math.Max(440, Game1.uiViewport.Height - 32));
                xPositionOnScreen = (Game1.uiViewport.Width - width) / 2;
                yPositionOnScreen = (Game1.uiViewport.Height - height) / 2;

                _contentTop = BY + 84;
                _toolbarTop = BY + height - 124;
                BuildButtons();
            }

            private Rectangle TabRect(int index)
            {
                int tabW = Math.Max(120, (width - Pad * 2 - TabGap * (TabCount - 1)) / TabCount);
                return new Rectangle(BX + Pad + index * (tabW + TabGap), BY + 38, tabW, TabH);
            }

            private static string L(string en, string ru) =>
                LocalizedContentManager.CurrentLanguageCode == LocalizedContentManager.LanguageCode.ru
                    ? ru
                    : en;

            private void SelectTab(int tab)
            {
                if (_tab == tab) return;
                _tab = tab;
                _sourceScroll = 0;
                BuildButtons();
                Game1.playSound("smallSelect");
            }

            private void BuildButtons()
            {
                _buttons.Clear();

                int innerW = width - Pad * 2;
                int gap = 6;
                int actionW = (innerW - gap * 2) / 3;
                int actionY = _toolbarTop + ButtonH + 8;

                if (_tab == 0)
                {
                    AddAction(L("Rebuild routes", "Пересобрать маршруты"), () =>
                    {
                        _owner._state.EnableDisplay = true;
                        _owner.StartRouteBuild(null);
                    }, BX + Pad, _toolbarTop, actionW);
                    AddAction(L("Close", "Закрыть"), Close,
                        BX + Pad + actionW + gap, _toolbarTop, actionW);
                    return;
                }

                if (_tab == 1)
                {
                    int toggleW = (innerW - gap * 4) / 5;
                    AddToggle(L("Display", "Показ"), () => _owner._state.EnableDisplay,
                        () => _owner._state.EnableDisplay = !_owner._state.EnableDisplay,
                        BX + Pad, _toolbarTop, toggleW);
                    AddToggle(L("Grid", "Сетка"), () => _owner._state.DisplayGrid,
                        () => _owner._state.DisplayGrid = !_owner._state.DisplayGrid,
                        BX + Pad + toggleW + gap, _toolbarTop, toggleW);
                    AddToggle(L("Step", "Шаг"), () => _owner._state.RouteStepMode,
                        () => _owner._state.RouteStepMode = !_owner._state.RouteStepMode,
                        BX + Pad + (toggleW + gap) * 2, _toolbarTop, toggleW);
                    AddToggle(L("Arrows", "Стрелки"), () => _owner._state.ShowStepArrows,
                        () => _owner._state.ShowStepArrows = !_owner._state.ShowStepArrows,
                        BX + Pad + (toggleW + gap) * 3, _toolbarTop, toggleW);
                    AddToggle(L("All locations", "Все локации"), () => _owner._state.SwitchTargetLocations,
                        () => _owner._state.SwitchTargetLocations = !_owner._state.SwitchTargetLocations,
                        BX + Pad + (toggleW + gap) * 4, _toolbarTop, toggleW);

                    AddToggle(L("Global route", "Весь файл"), () => _owner._state.SwitchGlobalNpcPath,
                        () => _owner._state.SwitchGlobalNpcPath = !_owner._state.SwitchGlobalNpcPath,
                        BX + Pad, actionY, toggleW);
                    AddToggle(L("Warp graph", "Граф варпов"), () => _owner._debugWarpGraph,
                        () =>
                        {
                            _owner._debugWarpGraph = !_owner._debugWarpGraph;
                            _owner._debugWarpGraphRouteOnly = false;
                            _owner.LogCurrentLocationWarps();
                        },
                        BX + Pad + toggleW + gap, actionY, toggleW);
                    AddToggle(L("Route warps", "Варпы маршрута"), () => _owner._debugWarpGraphRouteOnly,
                        () => _owner._debugWarpGraphRouteOnly = !_owner._debugWarpGraphRouteOnly,
                        BX + Pad + (toggleW + gap) * 2, actionY, toggleW);
#if DEBUG
                    AddToggle(L("Perf", "Производительность"), () => _owner._config.PerfDiagnostics,
                        () =>
                        {
                            _owner._config.PerfDiagnostics = !_owner._config.PerfDiagnostics;
                            LogSettings.Verbose = _owner._config.PerfDiagnostics;
                            _owner.Helper.WriteConfig(_owner._config);
                        },
                        BX + Pad + (toggleW + gap) * 3, actionY, toggleW);
#endif

                    int actionTop = actionY + ButtonH + 8;
                    AddAction(L("Rebuild", "Пересобрать"), () =>
                    {
                        _owner._state.EnableDisplay = true;
                        _owner.StartRouteBuild(null);
                    }, BX + Pad, actionTop, actionW);
                    AddAction(L("Log route", "Лог маршрута"), _owner.LogDevRoute,
                        BX + Pad + actionW + gap, actionTop, actionW);
                    AddAction(L("Dump snapshot", "Дамп снимка"), _owner.LogDevSnapshot,
                        BX + Pad + (actionW + gap) * 2, actionTop, actionW);
                    return;
                }

                if (_tab == 2)
                {
                    AddAction(L("Dump sources", "Дамп источников"), _owner.LogSourceDiagnostics,
                        BX + Pad, _toolbarTop, actionW);
                    AddAction(L("Dump portraits", "Дамп портретов"), _owner.LogPortraitDiagnostics,
                        BX + Pad + actionW + gap, _toolbarTop, actionW);
                    AddAction(L("Close", "Закрыть"), Close,
                        BX + Pad + (actionW + gap) * 2, _toolbarTop, actionW);
                    return;
                }

                int teleportW = (innerW - gap * 3) / 4;
                AddAction(L("Teleport NPC", "К NPC"), _owner.TeleportToNpc,
                    BX + Pad, _toolbarTop, teleportW);
                AddAction(L("Route start", "Начало маршрута"), _owner.TeleportToRouteStart,
                    BX + Pad + teleportW + gap, _toolbarTop, teleportW);
                AddAction(L("Route end", "Конец маршрута"), _owner.TeleportToRouteEnd,
                    BX + Pad + (teleportW + gap) * 2, _toolbarTop, teleportW);
                AddAction(L("Route warp", "К варпу"), _owner.TeleportToRouteWarp,
                    BX + Pad + (teleportW + gap) * 3, _toolbarTop, teleportW);

                AddAction(L("Log warps", "Лог варпов"), _owner.LogCurrentLocationWarps,
                    BX + Pad, actionY, actionW);
                AddAction(L("Close", "Закрыть"), Close,
                    BX + Pad + actionW + gap, actionY, actionW);
            }

            private void AddToggle(string label, Func<bool> state, Action click,
                int x, int y, int w)
            {
                _buttons.Add(new DevButton
                {
                    Rect = new Rectangle(x, y, w, ButtonH),
                    Label = label,
                    Click = click,
                    State = state
                });
            }

            private void AddAction(string label, Action click, int x, int y, int w)
            {
                _buttons.Add(new DevButton
                {
                    Rect = new Rectangle(x, y, w, ButtonH),
                    Label = label,
                    Click = click
                });
            }

            public override void draw(SpriteBatch b)
            {
                try
                {
                    UiTheme.DrawPanel(b, new Rectangle(BX, BY, width, height));
                    UiTheme.DrawTitlePlate(b, new Rectangle(BX, BY, width, height),
                        "NPC Tracker - Dev");

                    string[] tabs =
                    {
                        L("Overview", "Обзор"),
                        L("Routes", "Маршруты"),
                        L("Sources", "Источники"),
                        L("Tools", "Инструменты")
                    };
                    for (int i = 0; i < TabCount; i++)
                        UiTheme.DrawTab(b, TabRect(i), tabs[i], _tab == i);

                    switch (_tab)
                    {
                        case 0: DrawOverview(b); break;
                        case 1: DrawRoutes(b); break;
                        case 2: DrawSources(b); break;
                        default: DrawTools(b); break;
                    }

                    foreach (var button in _buttons)
                    {
                        bool hover = button.Rect.Contains(Game1.getMouseX(), Game1.getMouseY());
                        if (button.State != null)
                            UiTheme.DrawStateButton(b, button.Rect, button.Label,
                                button.State(), hover);
                        else
                            UiTheme.DrawButton(b, button.Rect, button.Label, hover);
                    }

                    drawMouse(b);
                }
                catch (Exception ex)
                {
                    _owner.Monitor.Log($"Ошибка отрисовки dev-меню: {ex.Message}", LogLevel.Error);
                    base.draw(b);
                    drawMouse(b);
                }
            }


            public override void receiveLeftClick(int x, int y, bool playSound = true)
            {
                for (int i = 0; i < TabCount; i++)
                {
                    if (!TabRect(i).Contains(x, y)) continue;
                    SelectTab(i);
                    return;
                }

                foreach (var button in _buttons)
                {
                    if (!button.Rect.Contains(x, y)) continue;

                    button.Click?.Invoke();
                    if (playSound) Game1.playSound("smallSelect");
                    return;
                }

                base.receiveLeftClick(x, y, playSound);
            }

            public override void receiveScrollWheelAction(int direction)
            {
                if (_tab != 2)
                {
                    base.receiveScrollWheelAction(direction);
                    return;
                }

                int visible = SourceVisibleRows();
                int maxScroll = Math.Max(0, _owner.BuildSourceStats().Count - visible);
                _sourceScroll = Math.Clamp(_sourceScroll +
                    (direction > 0 ? -3 : 3), 0, maxScroll);
            }

            public override void receiveKeyPress(Keys key)
            {
                if (key == Keys.Escape)
                {
                    Close();
                    return;
                }

                base.receiveKeyPress(key);
            }

            public override void gameWindowSizeChanged(Rectangle oldBounds, Rectangle newBounds)
            {
                base.gameWindowSizeChanged(oldBounds, newBounds);
                Recalculate();
            }

            private void Close()
            {
                exitThisMenu();
                Game1.playSound("bigDeSelect");
            }

            private string CurrentSource()
            {
                string npc = _owner._state.CurrentNpcName;
                return !string.IsNullOrEmpty(npc)
                       && _owner._registry.NpcModSource.TryGetValue(npc, out string source)
                    ? source
                    : "—";
            }

            private int PortraitFallbacks() =>
                _owner.BuildSourceStats().Sum(row => row.Fallbacks);

            private int SourceVisibleRows()
            {
                int listTop = _contentTop + 28;
                int bottom = _toolbarTop - 12;
                return Math.Max(1, (bottom - listTop - 22) / SourceRowH);
            }

            private string WarpInfo()
            {
                string npc = _owner._state.CurrentNpcName;
                if (string.IsNullOrEmpty(npc)
                    || !_owner._pathStore.Breaks.TryGetValue(npc, out var breaks)
                    || breaks.Count == 0)
                    return "—";

                int index = Math.Abs(_owner._devWarpIndex) % breaks.Count;
                return $"{index + 1}/{breaks.Count}";
            }
        }
    }
}
