using System;
using System.Collections.Generic;

namespace NpcTrackerMod.UI
{
    /// <summary>Кнопка сброса избранных в нижней полосе инспектора: положение и размеры без XNA.</summary>
    public readonly struct InspectResetButton
    {
        public InspectResetButton(int x, int y, int width, int height, bool compact)
        {
            X = x;
            Y = y;
            Width = width;
            Height = height;
            Compact = compact;
        }

        public int X { get; }
        public int Y { get; }
        public int Width { get; }
        public int Height { get; }

        /// <summary>Без подписи: в узком окне остаётся только значок.</summary>
        public bool Compact { get; }
    }

    /// <summary>Открытые попапы инспектора: список оформления и плашка порога.</summary>
    public sealed class InspectPopups
    {
        public int StyleOpen { get; set; } = -1;
        public int AlertOpen { get; set; } = -1;
        public bool AnyOpen => StyleOpen >= 0 || AlertOpen >= 0;

        public void CloseAll()
        {
            StyleOpen = -1;
            AlertOpen = -1;
        }
    }

    /// <summary>Чистые правила инспектора: кто получает колокол и где стоит кнопка сброса.</summary>
    public static class InspectFavoritesRules
    {
        public const int ResetHeight = 40;
        public const int ResetCompactSize = 30;
        public const int ResetGap = 8;

        /// <summary>Высота нижней полосы окна под кнопку сброса и плашку счётчика.</summary>
        public const int ResetFooter = ResetHeight + ResetGap * 2;

        /// <summary>Индекс есть в текущем списке карточек: устаревший индекс не должен ронять ввод.</summary>
        public static bool IsCardIndex(int index, int cardCount) =>
            index >= 0 && index < cardCount;

        public static bool IsFavourite(ISet<string> favourites, string npcName) =>
            !string.IsNullOrEmpty(npcName) && favourites != null && favourites.Contains(npcName);

        /// <summary>Колокол есть только у избранного жителя и только когда конфиг доступен.</summary>
        public static bool BellVisible(bool hasConfig, ISet<string> favourites, string npcName) =>
            hasConfig && IsFavourite(favourites, npcName);

        /// <summary>Флаги карточек: по ним рисуется колокол, строится хит-тест и регионы фокуса.</summary>
        public static bool[] BellFlags(bool hasConfig, ISet<string> favourites,
            IReadOnlyList<string> cardNames)
        {
            if (cardNames == null || cardNames.Count == 0) return Array.Empty<bool>();

            var flags = new bool[cardNames.Count];
            for (int i = 0; i < flags.Length; i++)
                flags[i] = BellVisible(hasConfig, favourites, cardNames[i]);

            return flags;
        }

        /// <summary>Клик по кнопке сброса: он проверяется раньше попапов и карточек.</summary>
        public static bool ClicksReset(InspectResetButton? button, int x, int y)
        {
            if (!button.HasValue) return false;

            var b = button.Value;
            return x >= b.X && x < b.X + b.Width && y >= b.Y && y < b.Y + b.Height;
        }

        /// <summary>Кнопка сброса: null без избранных; всегда внизу слева, в узком окне — значок без подписи.</summary>
        public static InspectResetButton? Reset(int favouritesCount, int boxX, int boxWidth,
            int boxBottom, int pad, int labelWidth)
        {
            if (favouritesCount <= 0 || boxWidth <= 0) return null;

            int margin = Math.Max(0, pad);
            int fullWidth = Math.Max(0, labelWidth) + 24;
            bool compact = fullWidth + margin * 2 > boxWidth;

            int width = compact ? Math.Min(ResetCompactSize, boxWidth) : fullWidth;
            int height = compact ? Math.Min(ResetCompactSize, ResetHeight) : ResetHeight;
            int x = Math.Max(boxX, Math.Min(boxX + margin, boxX + boxWidth - width));
            int y = boxBottom - height - ResetGap;

            return new InspectResetButton(x, y, Math.Max(1, width), Math.Max(1, height), compact);
        }
    }
}
