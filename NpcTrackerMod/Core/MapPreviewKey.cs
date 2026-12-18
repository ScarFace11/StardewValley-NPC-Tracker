using System.Collections.Generic;

namespace NpcTrackerMod.Core
{
    /// <summary>Ключ кеша превью карты: чистая функция без XNA и Game1, поэтому покрыта тестами.</summary>
    internal static class MapPreviewKey
    {
        /// <summary>Ключ: локация, хеш карты, сезон, версия мира, счётчики коллекций и отпечаток содержимого.</summary>
        public static string Build(string locationName, int mapHash, string season,
            long revision, long counts, long content)
            => KeyText.Format(locationName) + "|" + mapHash + "|" + KeyText.Format(season)
               + "|" + revision + "|" + counts + "|" + content;

        /// <summary>Счётчики коллекций за O(1): прямое добавление или удаление меняет ключ без обхода.</summary>
        public static long Counts(int objects, int terrainFeatures, int buildings)
            => Mix(Mix(Mix(17L, objects), terrainFeatures), buildings);

        /// <summary>Отпечаток содержимого: клетка и состояние каждого предмета, дерева и здания.</summary>
        public static long ContentStamp(IEnumerable<(int X, int Y, int State)> sprites)
        {
            long hash = 23;
            if (sprites == null) return hash;

            foreach (var sprite in sprites)
                hash = Mix(Mix(Mix(hash, sprite.X), sprite.Y), sprite.State);

            return hash;
        }

        private static long Mix(long hash, int value) => unchecked(hash * 31 + value);
    }
}
