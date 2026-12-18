using System.Globalization;

namespace NpcTrackerMod.Core
{
    /// <summary>Кусок составного строкового ключа: длина впереди, чтобы «|» в имени не сдвигал поля.</summary>
    public static class KeyText
    {
        /// <summary>Кодирует значение: null и пустая строка дают разные куски.</summary>
        public static string Format(string value) =>
            value == null
                ? "-"
                : value.Length.ToString(CultureInfo.InvariantCulture) + ":" + value;
    }
}
