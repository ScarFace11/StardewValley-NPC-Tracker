using System;
using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Прибытие NPC в локацию по длине реального маршрута, а не по числу переходов.</summary>
    public readonly struct TravelStop
    {
        public TravelStop(string location, int time, int tiles)
        {
            Location = location;
            Time = time;
            Tiles = tiles;
        }

        public string Location { get; }

        /// <summary>Время входа в локацию.</summary>
        public int Time { get; }

        /// <summary>Пройдено тайлов до этой локации.</summary>
        public int Tiles { get; }
    }

    /// <summary>Итог оценки перехода: остановки по локациям и время прибытия в цель.</summary>
    public sealed class TravelEstimate
    {
        public TravelEstimate(int departureTime, int arrivalTime, IReadOnlyList<TravelStop> stops)
        {
            DepartureTime = departureTime;
            ArrivalTime = arrivalTime;
            Stops = stops;
        }

        public int DepartureTime { get; }

        /// <summary>Время прибытия в конечную точку маршрута.</summary>
        public int ArrivalTime { get; }

        /// <summary>Время входа в последнюю локацию — момент варпа.</summary>
        public int DestinationTime => Stops.Count > 0 ? Stops[Stops.Count - 1].Time : ArrivalTime;

        public IReadOnlyList<TravelStop> Stops { get; }
    }

    /// <summary>
    /// Оценка пути по скорости NPC и длительности игровой минуты. Базовая скорость — 2 px/tick,
    /// тайл 64 px; UI передаёт фактическую скорость и наблюдаемое время, чтобы учитывать моды.
    /// Паузы, толпа и ускорение после долгой блокировки не учитываются.
    /// </summary>
    public static class NpcTravelTime
    {
        public const int DefaultSpeed = 2;
        public const int TileSize = 64;
        public const int TicksPerSecond = 60;
        public const int RealMillisecondsPerGameMinute = 700;
        /// <summary>Средняя ходьба по одной локации до перехода: маршрута игрока у нас нет.</summary>
        public const int TilesPerLocation = 32;

        /// <summary>Сколько игровых минут занимает проход указанного числа тайлов.</summary>
        public static int MinutesForTiles(int tiles, double speed = DefaultSpeed,
            double realMillisecondsPerGameMinute = RealMillisecondsPerGameMinute)
        {
            if (tiles <= 0) return 0;
            if (speed <= 0) speed = DefaultSpeed;
            if (realMillisecondsPerGameMinute <= 0)
                realMillisecondsPerGameMinute = RealMillisecondsPerGameMinute;

            double realMilliseconds = tiles * ((double)TileSize / speed) *
                                      (1000.0 / TicksPerSecond);
            return (int)Math.Ceiling(realMilliseconds / realMillisecondsPerGameMinute);
        }

        /// <summary>Оценка пути игрока между локациями по числу переходов и его скорости.</summary>
        public static int PlayerMinutes(int hops, double speed = DefaultSpeed,
            double realMillisecondsPerGameMinute = RealMillisecondsPerGameMinute)
        {
            if (hops <= 0) return 0;
            return hops * MinutesForTiles(TilesPerLocation, speed, realMillisecondsPerGameMinute);
        }

        /// <summary>
        /// Считает время по упорядоченным сегментам маршрута. Первый сегмент — стартовая локация,
        /// последний — цель; разрывы между сегментами считаются варпами без затрат времени.
        /// </summary>
        public static TravelEstimate Estimate(
            int departureTime,
            IEnumerable<KeyValuePair<string, List<TilePoint>>> orderedSegments,
            double speed = DefaultSpeed,
            double realMillisecondsPerGameMinute = RealMillisecondsPerGameMinute)
        {
            var stops = new List<TravelStop>();
            int departureMinutes = ScheduleTime.ToMinutes(departureTime);
            int tiles = 0;

            if (orderedSegments != null)
            {
                foreach (var segment in orderedSegments)
                {
                    if (string.IsNullOrEmpty(segment.Key)) continue;

                    int enteredAt = departureMinutes + MinutesForTiles(
                        tiles, speed, realMillisecondsPerGameMinute);
                    stops.Add(new TravelStop(segment.Key,
                        ScheduleTime.FromMinutes(enteredAt), tiles));

                    tiles += CountMoves(segment.Value);
                }
            }

            int arrival = ScheduleTime.FromMinutes(
                departureMinutes + MinutesForTiles(tiles, speed, realMillisecondsPerGameMinute));
            return new TravelEstimate(departureTime, arrival, stops);
        }

        /// <summary>Один сегмент содержит точки через каждый пройденный тайл.</summary>
        private static int CountMoves(List<TilePoint> points) =>
            points == null || points.Count <= 1 ? 0 : points.Count - 1;
    }
}
