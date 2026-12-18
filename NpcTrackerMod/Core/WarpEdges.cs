using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Отбор годных варпов: битый мод не должен ронять сборку графа переходов.</summary>
    public static class WarpEdges
    {
        /// <summary>Точка и цель каждого варпа; null-элемент и пустое имя цели пропускаются.</summary>
        public static List<(int X, int Y, string TargetName)> Collect<TSource>(
            IEnumerable<TSource> warps,
            Func<TSource, (int X, int Y, string TargetName)> read)
            where TSource : class
        {
            var result = new List<(int, int, string)>();
            if (warps == null) return result;

            foreach (TSource warp in warps)
            {
                if (warp == null) continue;

                var (x, y, targetName) = read(warp);
                if (string.IsNullOrEmpty(targetName)) continue;

                result.Add((x, y, targetName));
            }

            return result;
        }
    }
}
