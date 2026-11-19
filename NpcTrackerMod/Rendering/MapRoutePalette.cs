using System;
using System.Collections.Generic;
using System.Linq;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Контрастный цвет маршрута NPC на игровой карте.</summary>
    public readonly struct MapRouteColor
    {
        public MapRouteColor(byte r, byte g, byte b)
        {
            R = r;
            G = g;
            B = b;
        }

        public byte R { get; }
        public byte G { get; }
        public byte B { get; }

        /// <summary>RGB-значение для проверки различимости без зависимости от XNA.</summary>
        public int Packed => (R << 16) | (G << 8) | B;
    }

    /// <summary>Назначает видимым NPC на карте стабильные контрастные цвета.</summary>
    public static class MapRoutePalette
    {
        // Кураторская палитра: тёмные и насыщенные цвета не сливаются с картой.
        private static readonly MapRouteColor[] BaseColors =
        {
            new MapRouteColor(214, 48, 49),
            new MapRouteColor(35, 105, 220),
            new MapRouteColor(235, 130, 30),
            new MapRouteColor(190, 45, 150),
            new MapRouteColor(0, 140, 130),
            new MapRouteColor(125, 65, 200),
            new MapRouteColor(85, 165, 35),
            new MapRouteColor(0, 160, 215),
            new MapRouteColor(230, 90, 120),
            new MapRouteColor(30, 60, 150),
            new MapRouteColor(35, 130, 75),
            new MapRouteColor(235, 95, 60),
            new MapRouteColor(150, 90, 180),
            new MapRouteColor(170, 125, 15),
            new MapRouteColor(80, 180, 185),
            new MapRouteColor(150, 40, 80),
            new MapRouteColor(105, 105, 210),
            new MapRouteColor(220, 170, 20),
            new MapRouteColor(110, 70, 30),
            new MapRouteColor(70, 190, 120)
        };

        /// <summary>Возвращает цвет по слоту; после палитры генерирует дополнительные оттенки.</summary>
        public static MapRouteColor ColorAt(int slot)
        {
            if (slot < 0) slot = 0;
            if (slot < BaseColors.Length) return BaseColors[slot];

            int extra = slot - BaseColors.Length;
            double hue = (extra * 137.508 + 17.0) % 360.0;
            double lightness = extra % 2 == 0 ? 0.44 : 0.56;
            return FromHsl(hue, 0.72, lightness);
        }

        /// <summary>Назначает слоты по именам: сначала базовые цвета, затем уникальные оттенки.</summary>
        public static Dictionary<string, int> Assign(IEnumerable<string> npcNames)
        {
            var result = new Dictionary<string, int>(StringComparer.Ordinal);
            if (npcNames == null) return result;

            var names = npcNames
                .Where(name => !string.IsNullOrEmpty(name))
                .Distinct(StringComparer.Ordinal)
                .OrderBy(name => name, StringComparer.Ordinal);

            var used = new HashSet<int>();
            foreach (string name in names)
            {
                int slot = StableHash(name) % BaseColors.Length;
                int probes = 0;
                while (used.Contains(slot) && probes < BaseColors.Length)
                {
                    slot = (slot + 1) % BaseColors.Length;
                    probes++;
                }

                if (probes >= BaseColors.Length)
                {
                    slot = BaseColors.Length;
                    while (used.Contains(slot)) slot++;
                }

                used.Add(slot);
                result[name] = slot;
            }

            return result;
        }

        private static int StableHash(string value)
        {
            unchecked
            {
                uint hash = 2166136261;
                foreach (char c in value)
                {
                    hash ^= c;
                    hash *= 16777619;
                }
                return (int)(hash & 0x7fffffff);
            }
        }

        private static MapRouteColor FromHsl(double hue, double saturation, double lightness)
        {
            double c = (1.0 - Math.Abs(2.0 * lightness - 1.0)) * saturation;
            double h = hue / 60.0;
            double x = c * (1.0 - Math.Abs(h % 2.0 - 1.0));
            double m = lightness - c / 2.0;

            double r, g, b;
            if (h < 1.0) (r, g, b) = (c, x, 0);
            else if (h < 2.0) (r, g, b) = (x, c, 0);
            else if (h < 3.0) (r, g, b) = (0, c, x);
            else if (h < 4.0) (r, g, b) = (0, x, c);
            else if (h < 5.0) (r, g, b) = (x, 0, c);
            else (r, g, b) = (c, 0, x);

            return new MapRouteColor(
                ToByte(r + m),
                ToByte(g + m),
                ToByte(b + m));
        }

        private static byte ToByte(double value) =>
            (byte)Math.Round(Math.Clamp(value, 0.0, 1.0) * 255.0, MidpointRounding.AwayFromZero);
    }
}
