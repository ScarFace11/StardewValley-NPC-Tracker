namespace NpcTrackerMod.Rendering
{
    /// <summary>Выбор слоя карты для сетки: пустая или битая карта не должна давать IndexOutOfRange.</summary>
    public static class GridLayerSelection
    {
        /// <summary>Индекс первого слоя или -1, если слоёв нет.</summary>
        public static int FirstLayerIndex(int layerCount) => layerCount > 0 ? 0 : -1;
    }
}
