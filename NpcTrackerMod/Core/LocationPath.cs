using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Кратчайший путь по графу локаций: чистый BFS без XNA и StardewValley.</summary>
    public static class LocationPath
    {
        /// <summary>Путь из from в to включительно; пустой список, если узла или пути нет.</summary>
        public static List<string> ShortestPath(
            IReadOnlyDictionary<string, List<string>> graph, string from, string to)
        {
            var path = new List<string>();
            if (graph == null || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to))
                return path;

            if (string.Equals(from, to, StringComparison.OrdinalIgnoreCase))
            {
                path.Add(from);
                return path;
            }

            if (!graph.ContainsKey(from) || !graph.ContainsKey(to))
                return path;

            var previous = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var queue    = new Queue<string>();
            previous[from] = null;
            queue.Enqueue(from);

            while (queue.Count > 0)
            {
                string current = queue.Dequeue();
                if (string.Equals(current, to, StringComparison.OrdinalIgnoreCase))
                    break;

                if (!graph.TryGetValue(current, out var nexts) || nexts == null)
                    continue;

                foreach (string next in nexts)
                {
                    if (string.IsNullOrEmpty(next) || previous.ContainsKey(next))
                        continue;

                    previous[next] = current;
                    queue.Enqueue(next);
                }
            }

            if (!previous.ContainsKey(to))
                return path;

            string node = to;
            while (node != null)
            {
                path.Add(node);
                node = previous[node];
            }

            path.Reverse();
            return path;
        }
    }
}
