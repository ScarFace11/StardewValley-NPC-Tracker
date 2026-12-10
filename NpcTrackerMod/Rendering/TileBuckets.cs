namespace NpcTrackerMod.Rendering
{
    /// <summary>Ключи вёдер тайлов: кадр перебирает только вёдра, пересекающие вьюпорт.</summary>
    internal static class TileBuckets
    {
        private const int Shift = 3;

        /// <summary>Сторона ведра в тайлах: на экран приходится несколько вёдер.</summary>
        public const int Size = 1 << Shift;

        /// <summary>Номер ведра по координате тайла; отрицательные координаты округляются вниз.</summary>
        public static int Bucket(int tile) => tile >> Shift;

        /// <summary>Ключ ведра по номерам: половины int не пересекаются.</summary>
        public static long Key(int bucketX, int bucketY) => ((long)bucketX << 32) | (uint)bucketY;

        /// <summary>Ключ ведра, в котором лежит тайл.</summary>
        public static long KeyOfTile(int tileX, int tileY) => Key(Bucket(tileX), Bucket(tileY));
    }
}
