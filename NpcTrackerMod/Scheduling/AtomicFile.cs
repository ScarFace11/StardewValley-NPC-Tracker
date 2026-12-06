using System;
using System.IO;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Запись через временный файл и замену: сбой не оставляет половину файла.</summary>
    public static class AtomicFile
    {
        /// <summary>Пишет текст; при ошибке прежний файл остаётся нетронутым, временный удаляется.</summary>
        public static void WriteAllText(string path, string contents)
        {
            if (string.IsNullOrEmpty(path))
                throw new ArgumentException("Путь файла не задан.", nameof(path));

            string temp = path + ".tmp";
            try
            {
                File.WriteAllText(temp, contents);
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                try
                {
                    if (File.Exists(temp)) File.Delete(temp);
                }
                catch
                {
                    // Временный файл не должен скрывать исходную ошибку записи.
                }
            }
        }
    }
}
