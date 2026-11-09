using System;
using System.Collections.Generic;
using NpcTrackerMod.Core;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Разрыв маршрута: две точки без соседства тайлов и то, во что его разрешил маппер локаций.</summary>
    public readonly struct RouteJump
    {
        public RouteJump(string location, TilePoint from, TilePoint to, string destination, bool noWarp)
        {
            Location    = location;
            From        = from;
            To          = to;
            Destination = destination;
            NoWarp      = noWarp;
        }

        /// <summary>Локация, в которой произошёл разрыв.</summary>
        public string Location { get; }

        public TilePoint From { get; }

        public TilePoint To { get; }

        /// <summary>Локация после варпа; null — варп не найден.</summary>
        public string Destination { get; }

        public bool NoWarp { get; }
    }

    /// <summary>Итог разбиения: тайлы по локациям, разрывы и локация, на которой маршрут закончился.</summary>
    public sealed class RouteSplit
    {
        public Dictionary<string, HashSet<TilePoint>> Segments { get; } =
            new Dictionary<string, HashSet<TilePoint>>(StringComparer.Ordinal);

        /// <summary>Те же сегменты, но в порядке прохода: нужен для стрелок направления.</summary>
        public Dictionary<string, List<TilePoint>> OrderedSegments { get; } =
            new Dictionary<string, List<TilePoint>>(StringComparer.Ordinal);

        public List<RouteJump> Jumps { get; } = new List<RouteJump>();

        /// <summary>Локация последнего тайла; null — маршрут не обрабатывался.</summary>
        public string EndLocation { get; set; }
    }

    /// <summary>Режет односвязный список тайлов на сегменты по локациям. Без XNA, SMAPI и побочных эффектов.</summary>
    public static class RouteSegmenter
    {
        /// <summary>Разбивает точки на сегменты; разрыв смежности (> 1 тайл) разрешает через resolveDestination.</summary>
        public static RouteSplit Split(
            IEnumerable<(int X, int Y)> points,
            string startLocation,
            Func<string, TilePoint, string> resolveDestination)
        {
            var split = new RouteSplit();
            if (string.IsNullOrEmpty(startLocation) || points == null)
                return split;

            string currentLocation = startLocation;
            var    segment         = new HashSet<TilePoint>();
            var    orderedSegment  = new List<TilePoint>();
            var    prev            = new TilePoint(0, 0);
            bool   firstPoint      = true;
            bool   any             = false;

            foreach (var pt in points)
            {
                any = true;
                var tile = new TilePoint(pt.X, pt.Y);

                if (firstPoint)
                {
                    firstPoint = false;
                    prev       = tile;
                    segment.Add(tile);
                    orderedSegment.Add(tile);
                    continue;
                }

                bool adjacent = Math.Abs(tile.X - prev.X) <= 1 &&
                                Math.Abs(tile.Y - prev.Y) <= 1;

                if (adjacent)
                {
                    segment.Add(tile);
                    orderedSegment.Add(tile);
                    prev = tile;
                    continue;
                }

                string destination = resolveDestination?.Invoke(currentLocation, prev);

                split.Jumps.Add(new RouteJump(
                    currentLocation, prev, tile, destination, destination == null));

                AppendSegment(split.Segments, currentLocation, segment);
                AppendOrdered(split.OrderedSegments, currentLocation, orderedSegment);

                // Тайл прибытия принадлежит уже новой локации; раньше он терялся.
                segment = new HashSet<TilePoint> { tile };
                orderedSegment = new List<TilePoint> { tile };
                if (destination != null) currentLocation = destination;
                prev = tile;
            }

            if (!any) return split;

            if (segment.Count > 0)
                AppendSegment(split.Segments, currentLocation, segment);
            if (orderedSegment.Count > 0)
                AppendOrdered(split.OrderedSegments, currentLocation, orderedSegment);

            split.EndLocation = currentLocation;
            return split;
        }

        private static void AppendSegment(
            Dictionary<string, HashSet<TilePoint>> result,
            string location,
            HashSet<TilePoint> segment)
        {
            if (!result.TryGetValue(location, out var existing))
                result[location] = new HashSet<TilePoint>(segment);
            else
                existing.UnionWith(segment);
        }

        private static void AppendOrdered(
            Dictionary<string, List<TilePoint>> result,
            string location,
            List<TilePoint> segment)
        {
            if (!result.TryGetValue(location, out var existing))
                result[location] = new List<TilePoint>(segment);
            else
                existing.AddRange(segment);
        }
    }
}
