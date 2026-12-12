using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using Xunit;

namespace NpcTrackerMod.Tests
{
    /// <summary>Цвет маршрута из спрайта NPC и разведение близких оттенков.</summary>
    public class NpcRouteColorTests
    {
        private static int Pixel(byte r, byte g, byte b, byte a = 255) =>
            a << 24 | r << 16 | g << 8 | b;

        private static (int R, int G, int B) Unpack(int packed) =>
            ((packed >> 16) & 0xFF, (packed >> 8) & 0xFF, packed & 0xFF);

        [Fact]
        public void FromPixels_PicksClothesAndIgnoresSkinAndOutline()
        {
            var pixels = new List<int>();
            for (int i = 0; i < 40; i++) pixels.Add(Pixel(220, 40, 60));
            for (int i = 0; i < 80; i++) pixels.Add(Pixel(230, 170, 120));
            for (int i = 0; i < 20; i++) pixels.Add(Pixel(20, 20, 24));

            int? color = NpcRouteColor.FromPixels(pixels);

            Assert.NotNull(color);
            var (r, g, b) = Unpack(color.Value);
            Assert.True(r > g && r > b);
        }

        [Fact]
        public void FromPixels_ReturnsNullForGrayOrTransparentPixels()
        {
            var gray = new List<int>();
            for (int i = 0; i < 16; i++) gray.Add(Pixel(128, 128, 128));

            var transparent = new List<int> { Pixel(220, 40, 60, 0) };

            Assert.Null(NpcRouteColor.FromPixels(gray));
            Assert.Null(NpcRouteColor.FromPixels(transparent));
            Assert.Null(NpcRouteColor.FromPixels(new List<int>()));
        }

        [Fact]
        public void Candidates_OfferSecondSpriteHue()
        {
            var pixels = new List<int>();
            for (int i = 0; i < 60; i++) pixels.Add(Pixel(200, 40, 50));
            for (int i = 0; i < 40; i++) pixels.Add(Pixel(40, 120, 60));

            int[] colors = NpcRouteColor.Candidates(pixels);

            Assert.Equal(2, colors.Length);
            Assert.NotEqual(colors[0], colors[1]);
        }

        [Fact]
        public void Assign_SpreadsManySameHueSprites()
        {
            var purple = Pixel(140, 60, 200);
            var candidates = new int[10][];
            for (int i = 0; i < candidates.Length; i++) candidates[i] = new[] { purple };

            int[] colors = NpcRouteColor.Assign(candidates, new int[candidates.Length]);

            Assert.Equal(candidates.Length, colors.Where(color => color != 0).Distinct().Count());
        }

        [Fact]
        public void Candidates_PreferTorsoOverTrousers()
        {
            const int width = 16;
            const int height = 32;
            var pixels = new List<int>(width * height);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    // Прозрачный верх, красная куртка в середине, синие штаны внизу.
                    pixels.Add(y < 12 ? Pixel(0, 0, 0, 0)
                        : y < 24 ? Pixel(180, 40, 60)
                        : Pixel(40, 60, 180));
                }
            }

            int[] colors = NpcRouteColor.Candidates(pixels, width);

            Assert.NotEmpty(colors);
            var (r, g, b) = Unpack(colors[0]);
            Assert.True(r > g && r > b);
        }

        [Fact]
        public void Assign_KeepsNearSpritesApart()
        {
            var preferred = new int?[] { Pixel(200, 40, 50), Pixel(205, 45, 55) };
            var fallback = new[] { Pixel(35, 105, 220), Pixel(35, 105, 220) };

            int[] colors = NpcRouteColor.Assign(preferred, fallback);

            Assert.NotEqual(colors[0], colors[1]);
        }

        [Fact]
        public void Assign_LeavesPaletteFallbackUnchanged()
        {
            var fallback = new[] { Pixel(35, 105, 220) };

            int[] colors = NpcRouteColor.Assign(new int?[] { null }, fallback);

            Assert.Equal(fallback[0], colors[0]);
        }
    }
}
