using System;
using System.Collections.Generic;

namespace NpcTrackerMod.UI
{
    /// <summary>Блоки тела вкладки «Главное»: порядок, высоты и подписи без зависимости от игры.</summary>
    public enum MainBodyBlock { Caption, World, Gap, NextCaption, Next, Summary, Actions }

    /// <summary>Высоты, из которых складывается тело; считает вкладка по своим метрикам.</summary>
    public readonly struct MainBodyMetrics
    {
        public MainBodyMetrics(int captionBlockH, int worldH, int gap, int nextH, int summaryH,
            int actionH, int actionGap, int actionRows = 2)
        {
            CaptionBlockH = captionBlockH;
            WorldH = worldH;
            Gap = gap;
            NextH = nextH;
            SummaryH = summaryH;
            ActionH = actionH;
            ActionGap = actionGap;
            ActionRows = Math.Max(2, actionRows);
        }

        public int CaptionBlockH { get; }
        public int WorldH { get; }
        public int Gap { get; }
        public int NextH { get; }
        public int SummaryH { get; }
        public int ActionH { get; }
        public int ActionGap { get; }
        public int ActionRows { get; }
    }

    /// <summary>Кандидат в «Ближайшее событие»: кто, когда и куда меняет локацию.</summary>
    public readonly struct MainEvent
    {
        public MainEvent(string npc, int time, string location)
        {
            Npc = npc;
            Time = time;
            Location = location;
        }

        public string Npc { get; }
        public int Time { get; }
        public string Location { get; }
    }

    public static class MainTabLayout
    {
        /// <summary>Ключ сортировки ленты: NPC без времени ухода уходит в конец.</summary>
        public static int StaySortKey(int? minutes) => minutes ?? int.MaxValue;

        /// <summary>Ближайшая смена локации: минимальное время и все NPC с ним, в переданном порядке.</summary>
        public static bool TryPickNextEvent(IEnumerable<MainEvent> events,
            out int time, out string location, out List<string> npcs)
        {
            time = 0;
            location = null;
            npcs = new List<string>();
            if (events == null) return false;

            bool found = false;
            int best = int.MaxValue;
            foreach (var candidate in events)
            {
                if (!found || candidate.Time < best)
                {
                    best = candidate.Time;
                    location = candidate.Location;
                    npcs.Clear();
                    npcs.Add(candidate.Npc);
                    found = true;
                }
                else if (candidate.Time == best)
                {
                    npcs.Add(candidate.Npc);
                }
            }

            if (!found) return false;
            time = best;
            return true;
        }

        /// <summary>Порядок тела: одно место и для высоты содержимого, и для отрисовки.</summary>
        public static IEnumerable<MainBodyBlock> BodyBlocks(bool nextVisible, bool hasSummary)
        {
            yield return MainBodyBlock.Caption;
            yield return MainBodyBlock.World;

            if (nextVisible)
            {
                yield return MainBodyBlock.Gap;
                yield return MainBodyBlock.NextCaption;
                yield return MainBodyBlock.Next;
            }

            if (hasSummary)
            {
                yield return MainBodyBlock.Gap;
                yield return MainBodyBlock.Summary;
            }

            yield return MainBodyBlock.Gap;
            yield return MainBodyBlock.Actions;
        }

        public static int BlockHeight(MainBodyBlock block, MainBodyMetrics metrics)
        {
            switch (block)
            {
                case MainBodyBlock.Caption:     return metrics.CaptionBlockH;
                case MainBodyBlock.World:       return metrics.WorldH;
                case MainBodyBlock.Gap:         return metrics.Gap;
                case MainBodyBlock.NextCaption: return metrics.CaptionBlockH;
                case MainBodyBlock.Next:        return metrics.NextH;
                case MainBodyBlock.Summary:     return metrics.SummaryH;
                default:                        return metrics.ActionH * metrics.ActionRows
                    + metrics.ActionGap * (metrics.ActionRows - 1);
            }
        }

        public static int ContentHeight(IEnumerable<MainBodyBlock> blocks, MainBodyMetrics metrics)
        {
            int total = 0;
            if (blocks == null) return total;

            foreach (var block in blocks) total += BlockHeight(block, metrics);
            return total;
        }

        /// <summary>Цель без явного выбора — верхняя строка ленты; порядок задаёт вызывающий.</summary>
        public static string ResolveTarget(IEnumerable<string> orderedNames, string current)
        {
            if (orderedNames == null) return null;

            string first = null;
            foreach (string name in orderedNames)
            {
                if (first == null) first = name;
                if (string.Equals(name, current, StringComparison.Ordinal)) return name;
            }

            return first;
        }

        /// <summary>Подпись влезает в половину ряда с отступами по краям.</summary>
        public static bool FitsHalf(int width, int gap, int labelW, int pad)
        {
            int half = Math.Max(1, (width - gap) / 2);
            return labelW <= Math.Max(1, half - pad);
        }

        /// <summary>Сколько кнопок в ряду действий: 2, если обе подписи влезают в половину, иначе 1.</summary>
        public static int ActionColumns(int width, int gap, int firstLabelW, int secondLabelW,
            int pad) => FitsHalf(width, gap, firstLabelW, pad)
                && FitsHalf(width, gap, secondLabelW, pad) ? 2 : 1;

        /// <summary>Заголовок чипа остаётся, только если влезает в его половину; иначе видно значение.</summary>
        public static bool ChipCaptionFits(int width, int gap, int captionW, int pad) =>
            FitsHalf(width, gap, captionW, pad);

        /// <summary>Строка влезает в ширину с отступами: длинные подписи шапки сокращаются.</summary>
        public static bool FitsWidth(int width, int textW, int pad) =>
            textW <= Math.Max(1, width - pad);

        /// <summary>Верх закреплённой строки: не выше кромки прокручиваемого тела.</summary>
        public static int PinnedRowTop(int naturalTop, int viewTop) =>
            Math.Max(naturalTop, viewTop);

        /// <summary>Верх жёлоба ленты при закреплении: под строкой и внутри тела.</summary>
        public static int PinnedTrackTop(int naturalTop, int viewTop, int rowH) =>
            Math.Max(naturalTop, viewTop + rowH);

        /// <summary>Высота жёлоба не выходит за нижнюю кромку тела.</summary>
        public static int PinnedTrackHeight(int height, int trackTop, int viewBottom) =>
            Math.Max(1, Math.Min(height, viewBottom - trackTop));

        /// <summary>Низ области колеса: закреплённая строка входит в неё целиком.</summary>
        public static int PinnedWheelBottom(int naturalBottom, int top, int rowH) =>
            Math.Max(naturalBottom, top + rowH);

        /// <summary>Порядок ленты: явная цель закреплена первой, остальные — по времени ухода, затем по имени.</summary>
        public static List<string> OrderRows(IEnumerable<KeyValuePair<string, int>> rows, string target)
        {
            var ordered = rows == null
                ? new List<KeyValuePair<string, int>>()
                : new List<KeyValuePair<string, int>>(rows);

            ordered.Sort((a, b) =>
            {
                bool aTarget = string.Equals(a.Key, target, StringComparison.Ordinal);
                bool bTarget = string.Equals(b.Key, target, StringComparison.Ordinal);
                if (aTarget != bTarget) return aTarget ? -1 : 1;

                int byTime = a.Value.CompareTo(b.Value);
                return byTime != 0 ? byTime : string.CompareOrdinal(a.Key, b.Key);
            });

            var names = new List<string>(ordered.Count);
            foreach (var row in ordered) names.Add(row.Key);
            return names;
        }

        /// <summary>Позиция ленты делит строку с подписью: не влезает — уходит целиком.</summary>
        public static bool RangeFitsBeside(int width, int rangeW, int titleW) =>
            rangeW <= 0 || width - rangeW >= titleW;

        /// <summary>Плашка сводки: заголовок и по строке на маршруты и синхронизацию.</summary>
        public static int SummaryHeight(int pad, int captionBlockH, int lineH, int lines) =>
            lines > 0 ? pad * 2 + captionBlockH + lineH * lines : 0;

        /// <summary>Длительность: до часа — минуты, дальше «1ч30» без нулевого остатка.</summary>
        public static string MinutesLabel(int minutes, Func<string, object, string> translate)
        {
            if (translate == null) throw new ArgumentNullException(nameof(translate));
            if (minutes < 60) return translate("settings.notifications.minutes", new { minutes });

            int hours = minutes / 60;
            int rest = minutes % 60;
            return rest == 0
                ? translate("main.now.hours", new { hours })
                : translate("main.now.hoursMinutes", new { hours, minutes = rest });
        }
    }
}
