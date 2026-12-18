using System;

namespace NpcTrackerMod.Rendering
{
    /// <summary>Переводит координаты мировой карты в экранные так же, как MapPage.</summary>
    public static class WorldMapProjection
    {
        /// <summary>Карта рисуется в 4 раза крупнее логических координат Data/WorldMap.</summary>
        public const int MapPixelZoom = 4;

        /// <summary>Переводит точку карты в экранную и отбрасывает её за пределами карты.</summary>
        public static bool TryProject(float mapPixelX, float mapPixelY,
            int mapX, int mapY, int mapWidth, int mapHeight,
            out int screenX, out int screenY, int offsetX = 0, int offsetY = 0)
        {
            screenX = (int)Math.Round(mapPixelX + mapX) + offsetX;
            screenY = (int)Math.Round(mapPixelY + mapY) + offsetY;

            int right = mapX + mapWidth * MapPixelZoom;
            int bottom = mapY + mapHeight * MapPixelZoom;
            return screenX >= mapX && screenX < right
                && screenY >= mapY && screenY < bottom;
        }
    }
}
