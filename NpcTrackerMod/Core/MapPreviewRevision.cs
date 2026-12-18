namespace NpcTrackerMod.Core
{
    /// <summary>Дешёвая версия данных превью: растёт от самих изменений, а не от обхода содержимого.</summary>
    public sealed class MapPreviewRevision
    {
        private long _value;

        /// <summary>Текущая версия: попадает в ключ кеша вместо отпечатка предметов и деревьев.</summary>
        public long Value => _value;

        /// <summary>Данные могли измениться: следующий ключ отличается от прежнего.</summary>
        public void MarkChanged() => _value = unchecked(_value + 1);
    }
}
