using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Цвет маршрута из палитры спрайта NPC: без XNA, поэтому правило проверяется тестами.</summary>
    public static class NpcRouteColor
    {
        // Сколько оттенков спрайта предлагать на выбор: одежда, затем следующие по весу.
        private const int CANDIDATES = 3;

        /// <summary>Преобладающий цвет одежды по пикселям спрайта (0xAARRGGBB); null — годных пикселей нет.</summary>
        public static int? FromPixels(IReadOnlyList<int> pixels)
        {
            int[] candidates = Candidates(pixels);
            return candidates.Length == 0 ? (int?)null : candidates[0];
        }

        /// <summary>Цвета спрайта по уровням: одежда, затем следующие по весу оттенки; пусто — годных пикселей нет.</summary>
        public static int[] Candidates(IReadOnlyList<int> pixels) => Candidates(pixels, 0);

        /// <summary>То же с шириной листа: верх спрайта весит больше, штаны — меньше.</summary>
        public static int[] Candidates(IReadOnlyList<int> pixels, int textureWidth)
        {
            if (pixels == null || pixels.Count == 0) return Array.Empty<int>();

            // Двенадцать секторов по 30°: первый — одежда, остальные дают запас для разведения.
            var weights = new double[12];
            var sums = new double[12, 3];
            for (int i = 0; i < pixels.Count; i++)
            {
                int packed = pixels[i];
                if (((packed >> 24) & 0xFF) < 200) continue;

                double r = ((packed >> 16) & 0xFF) / 255.0;
                double g = ((packed >> 8) & 0xFF) / 255.0;
                double b = (packed & 0xFF) / 255.0;

                ToHsv(r, g, b, out double hue, out double sat, out double val);
                // Серое, тёмное и светлое — контур, тени и фон листа, а не одежда.
                if (sat < 0.35 || val < 0.18 || val > 0.95) continue;
                if (IsSkin(hue, sat, val)) continue;

                int bucket = (int)(hue / 30.0) % 12;
                double weight = sat * (1.0 - Math.Abs(val - 0.6)) * BodyWeight(i, textureWidth);
                weights[bucket] += weight;
                sums[bucket, 0] += r * weight;
                sums[bucket, 1] += g * weight;
                sums[bucket, 2] += b * weight;
            }

            var order = new List<int>(12);
            for (int i = 0; i < weights.Length; i++)
                if (weights[i] > 0) order.Add(i);
            if (order.Count == 0) return Array.Empty<int>();

            order.Sort((left, right) => weights[right].CompareTo(weights[left]));

            var result = new List<int>(CANDIDATES);
            var hues = new List<double>(CANDIDATES);
            foreach (int bucket in order)
            {
                if (result.Count >= CANDIDATES) break;

                double red = sums[bucket, 0] / weights[bucket];
                double green = sums[bucket, 1] / weights[bucket];
                double blue = sums[bucket, 2] / weights[bucket];

                ToHsv(red, green, blue, out double chosenHue, out double chosenSat, out double chosenVal);
                // Соседний сектор того же цвета не даёт нового кандидата.
                if (hues.Exists(other => HueDistance(chosenHue, other) < 12)) continue;

                // Цвет держим насыщенным и светлее палитры: на зимней карте тёмный маршрут теряется.
                chosenSat = Math.Clamp(chosenSat, 0.70, 0.95);
                chosenVal = Math.Clamp(chosenVal, 0.52, 0.90);
                FromHsv(chosenHue, chosenSat, chosenVal, out red, out green, out blue);

                hues.Add(chosenHue);
                result.Add(Pack(red, green, blue));
            }

            return result.ToArray();
        }

        /// <summary>Назначает цвета по порядку: свой цвет NPC, иначе запасной; близкие оттенки разводит.</summary>
        public static int[] Assign(IReadOnlyList<int?> preferred, IReadOnlyList<int> fallback,
            double minHueGap = 24.0)
        {
            if (preferred == null) throw new ArgumentNullException(nameof(preferred));

            var candidates = new int[preferred.Count][];
            for (int i = 0; i < preferred.Count; i++)
            {
                candidates[i] = preferred[i].HasValue
                    ? new[] { preferred[i].Value }
                    : Array.Empty<int>();
            }

            return Assign(candidates, fallback, minHueGap);
        }

        /// <summary>Назначает по уровням: первый свободный кандидат; иначе сдвигает оттенок и яркость.</summary>
        public static int[] Assign(IReadOnlyList<int[]> candidates, IReadOnlyList<int> fallback,
            double minHueGap = 40.0)
        {
            if (candidates == null) throw new ArgumentNullException(nameof(candidates));

            var result = new int[candidates.Count];
            var used = new List<(double Hue, double Val)>(candidates.Count);

            for (int i = 0; i < candidates.Count; i++)
            {
                int[] own = candidates[i] ?? Array.Empty<int>();
                int packed = 0;

                foreach (int candidate in own)
                {
                    if (candidate == 0) continue;

                    ToHsv(Channel(candidate, 16), Channel(candidate, 8), Channel(candidate, 0),
                        out double hue, out _, out double val);
                    if (Conflicts(hue, val, used, minHueGap)) continue;

                    packed = candidate;
                    break;
                }

                if (packed == 0)
                {
                    // Готовая палитра остаётся побайтно прежней: сдвигаем только цвета из спрайта.
                    int baseColor = own.Length > 0
                        ? own[0]
                        : fallback != null && i < fallback.Count ? fallback[i] : 0;

                    if (baseColor == 0) continue;

                    ToHsv(Channel(baseColor, 16), Channel(baseColor, 8), Channel(baseColor, 0),
                        out double hue, out double sat, out double val);

                    packed = baseColor;

                    if (own.Length > 0)
                    {
                        // Обходим круг по оттенку в три прохода по яркости; одного оттенка мало для тёмных цветов.
                        for (int step = 0; step < 27; step++)
                        {
                            double shiftedHue = (hue + minHueGap * (step % 9)) % 360.0;
                            double shiftedVal = Math.Clamp(val + ValueShift(step / 9), 0.45, 0.88);
                            if (Conflicts(shiftedHue, shiftedVal, used, minHueGap)) continue;

                            FromHsv(shiftedHue, sat, shiftedVal,
                                out double red, out double green, out double blue);
                            packed = Pack(red, green, blue);
                            break;
                        }
                    }
                }

                result[i] = packed;
                ToHsv(Channel(packed, 16), Channel(packed, 8), Channel(packed, 0),
                    out double chosenHue, out _, out double chosenVal);
                used.Add((chosenHue, chosenVal));
            }

            return result;
        }

        // Кадр NPC — 16×32: верх это волосы и шляпа, середина — одежда, низ — штаны и обувь.
        private static double BodyWeight(int pixel, int textureWidth)
        {
            if (textureWidth <= 0) return 1.0;

            int row = pixel / textureWidth % 32;
            if (row < 12) return 1.0;
            return row < 24 ? 1.5 : 0.5;
        }

        // Кожа почти всегда попадает в тёплый сектор, но одежда того же оттенка бывает насыщеннее.
        private static bool IsSkin(double hue, double sat, double val) =>
            hue >= 8 && hue <= 45 && sat <= 0.6 && val >= 0.35;

        private static double HueDistance(double hue, double other)
        {
            double distance = Math.Abs(hue - other);
            return distance > 180 ? 360 - distance : distance;
        }

        // Оттенок рядом, но заметно другая яркость — уже другой цвет.
        private static bool Conflicts(double hue, double val,
            List<(double Hue, double Val)> used, double gap)
        {
            foreach (var (otherHue, otherVal) in used)
            {
                if (HueDistance(hue, otherHue) >= gap) continue;
                if (Math.Abs(val - otherVal) >= 0.08) continue;
                return true;
            }

            return false;
        }

        private static double ValueShift(int band) => band switch
        {
            1 => 0.12,
            2 => -0.12,
            _ => 0
        };

        private static double Channel(int packed, int shift) => ((packed >> shift) & 0xFF) / 255.0;

        private static int Pack(double red, double green, double blue) =>
            ((int)Math.Round(red * 255) << 16)
            | ((int)Math.Round(green * 255) << 8)
            | (int)Math.Round(blue * 255);

        private static void ToHsv(double red, double green, double blue,
            out double hue, out double sat, out double val)
        {
            double max = Math.Max(red, Math.Max(green, blue));
            double min = Math.Min(red, Math.Min(green, blue));
            double delta = max - min;

            hue = 0;
            if (delta > 0)
            {
                if (max == red) hue = 60 * (((green - blue) / delta) % 6);
                else if (max == green) hue = 60 * ((blue - red) / delta + 2);
                else hue = 60 * ((red - green) / delta + 4);
            }

            if (hue < 0) hue += 360;
            sat = max <= 0 ? 0 : delta / max;
            val = max;
        }

        private static void FromHsv(double hue, double sat, double val,
            out double red, out double green, out double blue)
        {
            double c = val * sat;
            double h = hue / 60.0;
            double x = c * (1.0 - Math.Abs(h % 2.0 - 1.0));
            double m = val - c;

            double r, g, b;
            if (h < 1) (r, g, b) = (c, x, 0);
            else if (h < 2) (r, g, b) = (x, c, 0);
            else if (h < 3) (r, g, b) = (0, c, x);
            else if (h < 4) (r, g, b) = (0, x, c);
            else if (h < 5) (r, g, b) = (x, 0, c);
            else (r, g, b) = (c, 0, x);

            red = Math.Clamp(r + m, 0.0, 1.0);
            green = Math.Clamp(g + m, 0.0, 1.0);
            blue = Math.Clamp(b + m, 0.0, 1.0);
        }
    }
}
