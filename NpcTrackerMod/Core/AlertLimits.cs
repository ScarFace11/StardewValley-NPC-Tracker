using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Пределы порога уведомлений: значения из config.json сводятся к безопасному диапазону.</summary>
    public static class AlertLimits
    {
        /// <summary>Наименьший поддерживаемый порог в игровых минутах.</summary>
        public const int MinMinutes = 30;

        /// <summary>Наибольший поддерживаемый порог в игровых минутах.</summary>
        public const int MaxMinutes = 120;

        /// <summary>Порог по умолчанию.</summary>
        public const int DefaultMinutes = 30;

        /// <summary>Личный порог в диапазоне, иначе общий; общий тоже зажимается, иначе — по умолчанию.</summary>
        public static int Resolve(int personal, int fallbackMinutes) =>
            personal > 0 ? Clamp(personal) : Clamp(fallbackMinutes);

        /// <summary>Зажим порога в поддерживаемый диапазон 30–120 минут.</summary>
        public static int Clamp(int minutes) =>
            minutes < MinMinutes ? MinMinutes
            : minutes > MaxMinutes ? MaxMinutes
            : minutes;

        /// <summary>Порог уже внутри диапазона: уведомление сработает за разумное время.</summary>
        public static bool IsSupported(int minutes) =>
            minutes >= MinMinutes && minutes <= MaxMinutes;

        /// <summary>Ближайший шаг к значению; пустой список шагов возвращает значение как есть.</summary>
        public static int Nearest(int minutes, IReadOnlyList<int> steps)
        {
            if (steps == null || steps.Count == 0) return minutes;

            int best = steps[0];
            long bestDiff = Math.Abs((long)best - minutes);
            foreach (int step in steps)
            {
                long diff = Math.Abs((long)step - minutes);
                if (diff < bestDiff)
                {
                    bestDiff = diff;
                    best = step;
                }
            }

            return best;
        }
    }
}
