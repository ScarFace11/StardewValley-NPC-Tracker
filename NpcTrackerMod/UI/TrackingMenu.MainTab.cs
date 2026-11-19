using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.Core;
using NpcTrackerMod.Multiplayer;
using NpcTrackerMod.Rendering;
using StardewModdingAPI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.UI
{
    /// <summary>Вкладка «Главное»: трекер, выбранный NPC и быстрые действия.</summary>
    public partial class TrackingMenu
    {
        // ── Общая раскладка контента ─────────────────────────────────────────────────
        private int MainLeft  => BX + PAD + 6;
        private int MainRight => BX + BoxW - PAD - 6;
        private int MainRowW  => Math.Min(360, MainRight - MainLeft);
        private int MainRowH  => UiMetrics.MainRowH;
        private int MainContentOffset => Math.Max(100, TAB_H + 46);
        private int MainContentTop => BY + MainContentOffset;

        private int MainCardGap => Math.Max(54, UiMetrics.DialogueLineH + 20);
        // Несколько выбранных показываются списком имён, поэтому карточка растёт под перенос строк.
        private bool MainCardListMode => _state.SelectedNpcNames.Count > 1;
        private int MainCardPad => Math.Max(18, PAD);
        private int MainCardLineH => Math.Max(24, UiMetrics.SmallLineH);
        private int MainCardTextW => Math.Max(1, MainRight - MainLeft - MainCardPad * 2);

        private int MainCardH
        {
            get
            {
                int baseH = Math.Max(124,
                    UiMetrics.AvatarSize + UiMetrics.SmallLineH * 2 + UiMetrics.Gap * 3);
                if (!MainCardListMode) return baseH;

                return Math.Max(baseH, MainSelectedNameLines().Count * MainCardLineH
                    + MainCardPad * 2);
            }
        }
        private int MainQuickGap => Math.Max(72, UiMetrics.DialogueLineH + 30);
        private int MainQuickH => Math.Max(44, MainRowH - 4);
        private int MainQuickAreaW => Math.Max(0, MainRight - MainLeft);
        private const int MainQuickMinW = 150;
        private bool MainQuickStacked => MainQuickAreaW < MainQuickMinW * 2 + UiMetrics.Gap;
        private int MainQuickBlockH => MainQuickStacked
            ? MainQuickH * 2 + UiMetrics.Gap
            : MainQuickH;

        private int MainGridBottom => MainContentTop + MainRowH + UiMetrics.Gap + MainRowH;
        private int MainCardTop => MainGridBottom + MainCardGap;
        private int MainQuickY => MainCardTop + MainCardH + MainQuickGap;
        private int MainQuickBottom => MainQuickY + MainQuickBlockH;

        // Запас по высоте нужен только при увеличенном UI; на стандартном масштабе остаётся 660.
        private int MainRequiredHeight => MainQuickBottom - BY + PAD;

        private void BuildMainControls()
        {
            int x = MainLeft;
            int y = MainContentTop;

            // Независимые эффекты — флажки с подписью справа.
            _mainTracker = new ClickableCheckbox(new Rectangle(x, y, MainRowW, MainRowH),
                T("main.enable"),
                () => _state.EnableDisplay,
                v =>
                {
                    _state.EnableDisplay = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });
            y += MainRowH + UiMetrics.Gap;

            _mainGrid = new ClickableCheckbox(new Rectangle(x, y, MainRowW, MainRowH),
                T("main.grid"),
                () => _state.DisplayGrid,
                v =>
                {
                    _state.DisplayGrid = v;
                    _tiles.Clear();
                    _state.SwitchGetNpcPath = true;
                });

            int quickH = MainQuickH;
            // На узкой панели две подписи не помещаются рядом — раскладываем кнопки в две строки.
            int quickW = MainQuickStacked
                ? Math.Max(1, Math.Min(MainRowW, MainQuickAreaW))
                : Math.Max(1, Math.Min(MainRowW,
                    (MainQuickAreaW - UiMetrics.Gap) / 2));
            int quick2Y = MainQuickY + quickH + UiMetrics.Gap;
            _mainQuickNpc = new ClickableActionButton(
                new Rectangle(x, MainQuickY, quickW, quickH),
                () => T("main.quick.npc"),
                () => SwitchTab(TabNpc));
            _mainQuickRoutes = new ClickableActionButton(
                new Rectangle(MainQuickStacked ? x : x + quickW + UiMetrics.Gap,
                    MainQuickStacked ? quick2Y : MainQuickY, quickW, quickH),
                () => T("main.quick.routes"),
                () => SwitchTab(TabRoutes));
        }

        /// <summary>Ширина кнопки переключателя: по самой длинной из двух подписей, без прыжков при смене состояния.</summary>
        private static int StateButtonWidth(string first, string second) =>
            Math.Min(360, Math.Max(120,
                Math.Max((int)Game1.smallFont.MeasureString(first).X,
                         (int)Game1.smallFont.MeasureString(second).X) + 46));

        /// <summary>Подпись переключателя и его описание справа от кнопки.</summary>
        private void DrawRowLabel(SpriteBatch b, string label, Rectangle control, string description)
        {
            int   left = control.Right + 18;
            float maxW = MainRight - left;
            if (maxW < 60) return;

            var font = Game1.smallFont;
            int labelW = Math.Min((int)(maxW * 0.45f),
                (int)font.MeasureString(label).X + 4);
            string shown = UiText.Draw(b, font, label,
                new Rectangle(left, control.Y, labelW, control.Height),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            if (string.IsNullOrEmpty(description)) return;

            int descX = left + (int)font.MeasureString(shown).X + 12;
            float room = MainRight - descX;
            if (room < 60) return;

            // Описание тише имени; длинную английскую строку переносим, а не режем.
            var lines = UiText.Wrap(font, description, room);
            int lineH = UiMetrics.SmallLineH;
            int startY = control.Y + Math.Max(0, (control.Height - lines.Count * lineH) / 2);
            for (int i = 0; i < lines.Count; i++)
            {
                UiText.Draw(b, font, lines[i],
                    new Rectangle(descX, startY + i * lineH, (int)room, lineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            }
        }

        /// <summary>Откуда взялись маршруты: в мультиплеере видно, ждём ли мы хост.</summary>
        private void DrawSyncState(SpriteBatch b)
        {
            var state = _syncState?.Invoke() ?? RouteSyncState.Singleplayer;
            if (state == RouteSyncState.Singleplayer) return;

            string text;
            switch (state)
            {
                case RouteSyncState.WaitingForHost: text = T("main.sync.waiting");  break;
                case RouteSyncState.Fallback:       text = T("main.sync.fallback"); break;
                case RouteSyncState.SendFailed:     text = T("main.sync.sendFailed"); break;
                case RouteSyncState.Synced:         text = T(Context.IsMainPlayer
                    ? "main.sync.hostSynced" : "main.sync.synced"); break;
                default: return;
            }

            // Строка живёт справа от заголовка группы и не сдвигает элементы управления.
            int room = MainRight - MainLeft - 140;
            if (room < 80) return;

            int y = _mainTracker.Bounds.Y - 34;
            UiText.Draw(b, Game1.smallFont, text,
                new Rectangle(MainRight - room, y, room, Math.Max(24, UiMetrics.SmallLineH)),
                state == RouteSyncState.Fallback || state == RouteSyncState.SendFailed
                    ? new Color(146, 44, 30)
                    : UiColors.InkSoft,
                UiTextAlign.Right, 1f, false, 0.86f,
                full => _hoverText = full);
        }

        /// <summary>Описание режима справа от подписи флажка.</summary>
        private void DrawControlHint(SpriteBatch b, string hint, ClickableCheckbox box)
        {
            if (box == null) return;

            float labelW = Game1.smallFont.MeasureString(box.Label).X;
            int   x      = box.Bounds.X + 48 + (int)labelW + 12;
            float room   = MainRight - x;
            if (room < 60) return;

            int lineH = Math.Max(24, UiMetrics.SmallLineH);
            var lines = UiText.Wrap(Game1.smallFont, hint, room);
            int startY = box.Bounds.Y
                + Math.Max(0, (box.Bounds.Height - lines.Count * lineH) / 2);
            for (int i = 0; i < lines.Count; i++)
            {
                UiText.Draw(b, Game1.smallFont, lines[i],
                    new Rectangle(x, startY + i * lineH, (int)room, lineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            }
        }

        // ── Отрисовка ─────────────────────────────────────────────────────────────────

        private void DrawMainTab(SpriteBatch b)
        {
            if (_mainTracker == null) return;

            int x = MainLeft;
            var mouse = new Point(Game1.getMouseX(), Game1.getMouseY());
            int groupGap = Math.Max(52, UiMetrics.DialogueLineH + 18);

            DrawGroupHeader(b, T("main.group.display"), x, _mainTracker.Bounds.Y - groupGap);
            DrawSyncState(b);
            _mainTracker.Draw(b);
            DrawControlHint(b, T("main.enable.tip"), _mainTracker);
            _mainGrid.Draw(b);
            DrawControlHint(b, T("main.grid.tip"), _mainGrid);

            if (_mainTracker.ContainsPoint(mouse.X, mouse.Y)) _hoverText = T("main.enable.tip");
            if (_mainGrid.ContainsPoint(mouse.X, mouse.Y))    _hoverText = T("main.grid.tip");

            DrawGroupHeader(b, T("main.selectedNpc"), x, MainCardTop - groupGap);
            DrawSelectedNpcCard(b, new Rectangle(x, MainCardTop,
                Math.Max(1, MainRight - MainLeft), MainCardH));

            DrawGroupHeader(b, T("main.group.actions"), x, MainQuickY - groupGap);
            DrawQuickAction(b, _mainQuickNpc, mouse);
            DrawQuickAction(b, _mainQuickRoutes, mouse);
        }

        private void DrawQuickAction(SpriteBatch b, ClickableActionButton button, Point mouse)
        {
            if (button == null) return;

            button.Draw(b, button.ContainsPoint(mouse.X, mouse.Y));
            if (button.ContainsPoint(mouse.X, mouse.Y))
                _hoverText = T(button == _mainQuickNpc ? "main.quick.npc" : "main.quick.routes");
        }

        /// <summary>Карточка выбранного NPC: только чтение состояния, без изменения выбора.</summary>
        private void DrawSelectedNpcCard(SpriteBatch b, Rectangle card)
        {
            UiTheme.DrawPanel(b, card);

            // Портрет принадлежит одному NPC: при нескольких выбранных карточка показывает только имена.
            if (MainCardListMode)
            {
                DrawSelectedNameList(b, card);
                return;
            }

            string npcName = _state.CurrentNpcName;
            if (string.IsNullOrEmpty(npcName) && _state.SelectedNpcNames.Count > 0)
                npcName = _state.SelectedNpcNames.OrderBy(n => n, StringComparer.Ordinal).First();

            int pad = Math.Max(18, PAD);
            if (string.IsNullOrEmpty(npcName))
            {
                UiText.Draw(b, Game1.smallFont, T("main.selectedNpc.none"),
                    new Rectangle(card.X + pad, card.Y, card.Width - pad * 2, card.Height),
                    UiColors.InkSoft, UiTextAlign.Center, 1f, false, 0.87f,
                    full => _hoverText = full);
                return;
            }

            int avatar = Math.Max(40, UiMetrics.AvatarSize);
            var avatarRect = new Rectangle(card.X + pad,
                card.Y + (card.Height - avatar) / 2, avatar, avatar);
            var npc = _registry.FindNpc(npcName);
            bool hasAvatar = NpcAvatarDraw.TryDraw(b, npc, npc?.Portrait,
                avatarRect, preferPortrait: !_config.ShowGameFaces);

            if (!hasAvatar)
            {
                string initial = npcName.Length > 0
                    ? npcName.Substring(0, 1).ToUpperInvariant() : "?";
                Vector2 size = Game1.dialogueFont.MeasureString(initial);
                b.DrawString(Game1.dialogueFont, initial,
                    new Vector2(avatarRect.X + (avatarRect.Width - size.X) / 2f,
                                avatarRect.Y + (avatarRect.Height - size.Y) / 2f),
                    new Color(170, 132, 82));
            }

            int textX = avatarRect.Right + Math.Max(16, UiMetrics.Gap + 4);
            int textW = Math.Max(1, card.Right - pad - textX);
            int lineH = Math.Max(24, UiMetrics.SmallLineH);
            int textY = card.Y + Math.Max(pad, (card.Height - lineH * 3) / 2);

            UiText.Draw(b, Game1.dialogueFont, npcName,
                new Rectangle(textX, textY, textW, Math.Max(28, UiMetrics.DialogueLineH)),
                UiColors.Ink, UiTextAlign.Left, 1f, true, 0.87f,
                full => _hoverText = full);

            string location = _state.LastNpcLocations.TryGetValue(npcName, out string known)
                ? DisplayLocationName(known)
                : T("main.selectedNpc.unknownLocation");
            UiText.Draw(b, Game1.smallFont,
                T("main.selectedNpc.location", new { location }),
                new Rectangle(textX, textY + Math.Max(28, UiMetrics.DialogueLineH),
                    textW, lineH),
                UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                full => _hoverText = full);

            if (_state.SelectedNpcNames.Count > 0)
            {
                UiText.Draw(b, Game1.smallFont,
                    T("npc.selectedCount", new { count = _state.SelectedNpcNames.Count }),
                    new Rectangle(textX, textY + Math.Max(28, UiMetrics.DialogueLineH) + lineH,
                        textW, lineH),
                    UiColors.InkSoft, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            }
        }

        /// <summary>Все выбранные имена по алфавиту, без портрета последнего клинутого NPC.</summary>
        private void DrawSelectedNameList(SpriteBatch b, Rectangle card)
        {
            var lines = MainSelectedNameLines();
            int y = card.Y + Math.Max(MainCardPad,
                (card.Height - lines.Count * MainCardLineH) / 2);

            for (int i = 0; i < lines.Count; i++)
            {
                UiText.Draw(b, Game1.smallFont, lines[i],
                    new Rectangle(card.X + MainCardPad, y + i * MainCardLineH,
                        card.Width - MainCardPad * 2, MainCardLineH),
                    UiColors.Ink, UiTextAlign.Left, 1f, false, 0.87f,
                    full => _hoverText = full);
            }
        }

        /// <summary>Имена всех выбранных по алфавиту, перенесённые по ширине карточки.</summary>
        private List<string> MainSelectedNameLines()
        {
            string text = string.Join(", ",
                _state.SelectedNpcNames.OrderBy(n => n, StringComparer.Ordinal));
            return UiText.Wrap(Game1.smallFont, text, MainCardTextW);
        }

        // ── Обработка кликов ──────────────────────────────────────────────────────────

        private void ClickMain(int x, int y, bool playSound)
        {
            if (_mainTracker == null) return;

            if (_mainTracker.ContainsPoint(x, y))
            {
                _mainTracker.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (_mainGrid.ContainsPoint(x, y))
            {
                _mainGrid.Toggle();
                if (playSound) Game1.playSound("drumkit6");
                return;
            }
            if (_mainQuickNpc != null && _mainQuickNpc.ContainsPoint(x, y))
            {
                _mainQuickNpc.Activate();
                if (playSound) Game1.playSound("smallSelect");
                return;
            }
            if (_mainQuickRoutes != null && _mainQuickRoutes.ContainsPoint(x, y))
            {
                _mainQuickRoutes.Activate();
                if (playSound) Game1.playSound("smallSelect");
            }
        }
    }
}
