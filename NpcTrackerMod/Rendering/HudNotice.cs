using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using NpcTrackerMod.UI;
using StardewValley;
using StardewValley.Menus;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Сообщения мода в правом верхнем углу: очередь, плавное исчезновение, без ванильного HUD-списка.</summary>
    internal sealed class HudNotice
    {
        private const int MaxNotices = 3;
        private const int WrapWidth = 320;
        private const int Pad = 8;
        private const int Gap = 4;
        private const int RightMargin = 12;
        private const int LifeMs = 7000;
        private const int FadeMs = 900;

        private sealed class Notice
        {
            public List<string> Lines;
            public int Width;
            public int Height;
            public int LeftMs;
        }

        private readonly List<Notice> _notices = new List<Notice>();

        /// <summary>Ставит сообщение в очередь; длинный текст переносится один раз, а не в кадре.</summary>
        public void Add(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return;

            var lines = UiText.Wrap(Game1.smallFont, text, WrapWidth);
            int width = 0;
            foreach (string line in lines)
                width = Math.Max(width, (int)Math.Ceiling(Game1.smallFont.MeasureString(line).X));

            int lineHeight = (int)Math.Ceiling(Game1.smallFont.MeasureString("A").Y);
            _notices.Add(new Notice
            {
                Lines = lines,
                Width = Math.Min(WrapWidth, width) + Pad * 2,
                Height = lineHeight * lines.Count + Pad * 2,
                LeftMs = LifeMs,
            });

            // Старые сообщения уходят первыми: экран не зарастает плашками.
            while (_notices.Count > MaxNotices) _notices.RemoveAt(0);
        }

        public void Clear() => _notices.Clear();

        public void Update(int elapsedMs)
        {
            if (elapsedMs <= 0) return;

            for (int i = _notices.Count - 1; i >= 0; i--)
            {
                _notices[i].LeftMs -= elapsedMs;
                if (_notices[i].LeftMs > 0) continue;

                _notices.RemoveAt(i);
            }
        }

        /// <summary>Столбец под ванильными часами: правый верхний угол занят блоком даты и времени.</summary>
        public void Draw(SpriteBatch b)
        {
            if (b == null || _notices.Count == 0) return;

            var viewport = Game1.uiViewport;
            int y = Top();
            int right = viewport.Width - RightMargin;

            foreach (var notice in _notices)
            {
                float alpha = Math.Min(1f, notice.LeftMs / (float)FadeMs);
                var plate = new Rectangle(right - notice.Width, y, notice.Width, notice.Height);
                UiTheme.DrawWoodTrack(b, plate, Color.White * alpha);

                for (int i = 0; i < notice.Lines.Count; i++)
                {
                    var line = new Rectangle(plate.X + Pad, plate.Y + Pad + i * (notice.Height - Pad * 2) / notice.Lines.Count,
                        plate.Width - Pad * 2, (notice.Height - Pad * 2) / notice.Lines.Count);
                    UiText.Draw(b, Game1.smallFont, notice.Lines[i], line, UiColors.Ink * alpha,
                        UiTextAlign.Left, 1f, true, 0.9f);
                }

                y = plate.Bottom + Gap;
            }
        }

        // Под часами с отступом; в узком окне сообщение всё равно остаётся в верхней трети.
        private static int Top()
        {
            var clock = Game1.dayTimeMoneyBox;
            int top = clock != null ? clock.yPositionOnScreen + DayTimeMoneyBox.height + Pad : Pad;
            return Math.Max(Pad, Math.Min(top, Game1.uiViewport.Height / 3));
        }
    }
}
