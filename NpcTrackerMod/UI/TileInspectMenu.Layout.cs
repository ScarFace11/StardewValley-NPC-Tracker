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
    /// <summary>Инспектор тайла: высоты карточек, пиксельная прокрутка и полоса.</summary>
    public partial class TileInspectMenu
    {
        private int ContentTop => BY + HEADER_H;

        /// <summary>Высота списка внутри окна: нижний отступ оставляет место плашке счётчика.</summary>
        private int ContentHeight => InspectLayoutRules.ContentHeight(
            VisibleSlotHeight, BoxH, HEADER_H, CounterFooter);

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
            int linkH = ShowMoreLink(index) ? MORE_H : 0;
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

        // ── Скроллбар ─────────────────────────────────────────────────────────────

        private int ScrollTrackTop => ContentTop + 4;
        // Полоса не выходит за область контента: низ не срезается ножницами карточек.
        private int ScrollTrackH   => Math.Max(1, ContentHeight - 8);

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
    }
}
