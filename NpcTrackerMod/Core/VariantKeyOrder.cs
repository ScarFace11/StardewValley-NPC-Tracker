using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Порядок вариантов расписания в выпадающем списке.</summary>
    public static class VariantKeyOrder
    {
        /// <summary>Ключи по подписи, при равных подписях — по ключу; пустые ключи пропускаются.</summary>
        public static List<string> Sort(IEnumerable<string> keys, Func<string, string> labelOf)
        {
            var result = new List<string>();
            if (keys == null) return result;

            foreach (string key in keys)
            {
                if (!string.IsNullOrEmpty(key)) result.Add(key);
            }

            result.Sort((left, right) =>
            {
                int byLabel = string.Compare(Label(labelOf, left), Label(labelOf, right),
                    StringComparison.CurrentCultureIgnoreCase);
                return byLabel != 0 ? byLabel : string.CompareOrdinal(left, right);
            });

            return result;
        }

        private static string Label(Func<string, string> labelOf, string key)
        {
            string label = labelOf?.Invoke(key);
            return string.IsNullOrEmpty(label) ? key : label;
        }
    }
}
