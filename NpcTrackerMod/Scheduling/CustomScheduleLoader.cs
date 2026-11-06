using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Загружает расписания NPC из JSON-файлов других модов (Content Patcher формат). Отвечает только за I/O и парсинг — без игровой логики.</summary>
    public class CustomScheduleLoader
    {
        private readonly IMonitor _monitor;
        private readonly IModHelper _helper;
        private readonly ScheduleProcessor _processor;
        private readonly NpcRegistry _registry;

        /// <summary>Собранные расписания: имя NPC → ключ расписания → список строк маршрутов.</summary>
        private readonly Dictionary<string, Dictionary<string, List<string>>> _rawPaths
            = new Dictionary<string, Dictionary<string, List<string>>>();

        /// <summary>Ключи (NPC|ключ расписания), пришедшие из безусловных патчей: условные их не перетирают.</summary>
        private readonly HashSet<string> _unconditionalKeys
            = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Имя NPC из пути файла — фолбэк, когда в файле несколько NPC.</summary>
        private string _fileFallbackNpc;

        private string _currentNpcName;
        private string _currentModName;

        /// <summary>Имя NPC → название мода-источника (из manifest.json).</summary>
        public Dictionary<string, string> NpcModNames { get; } = new Dictionary<string, string>();

        public CustomScheduleLoader(
            IMonitor monitor,
            IModHelper helper,
            ScheduleProcessor processor,
            NpcRegistry registry)
        {
            _monitor = monitor;
            _helper = helper;
            _processor = processor;
            _registry = registry;
        }

        // ── Публичный API ────────────────────────────────────────────────────────

        /// <summary>Обходит папку Mods и загружает расписания из всех папок Schedules/*.json. Вызывается один раз при старте мода.</summary>
        public void LoadAll()
        {
            try
            {
                // DirectoryPath указывает на папку мода (…/Mods/NpcTrackerMod).
                string modsRoot = Path.GetDirectoryName(_helper.DirectoryPath);

                foreach (var modFolder in Directory.GetDirectories(modsRoot))
                {
                    string schedulesFolder = FindSchedulesFolder(modFolder);
                    if (!string.IsNullOrEmpty(schedulesFolder))
                    {
                        _currentModName = GetModDisplayName(modFolder);
                        LoadFolder(schedulesFolder);
                    }
                }

                _monitor.Log("Все кастомные расписания загружены.", LogLevel.Debug);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка загрузки кастомных расписаний: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Регистрирует расписания в процессоре и возвращает работы по глобальным маршрутам для отложенного построения.</summary>
        public List<(string Npc, string Key, string Path)> TransferToProcessor()
        {
            var globalWork = new List<(string Npc, string Key, string Path)>();

            var knownNames = _registry.GameNpcs != null
                ? new HashSet<string>(_registry.GameNpcs.Select(n => n.Name), StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var npcEntry in _rawPaths)
            {
                string rawName = npcEntry.Key;

                // Имя в файле мода может отличаться регистром от игрового
                string actualName = knownNames.FirstOrDefault(
                    n => string.Equals(n, rawName, StringComparison.OrdinalIgnoreCase));

                if (actualName == null)
                {
                    _monitor.Log(
                        $"Пропуск кастомного расписания: '{rawName}' не является активным NPC",
                        LogLevel.Debug);
                    continue;
                }

                // Источник мода тоже ключуем по игровому имени, чтобы вкладка NPC
                if (NpcModNames.TryGetValue(rawName, out string modName) &&
                    !string.Equals(rawName, actualName, StringComparison.Ordinal))
                {
                    NpcModNames.Remove(rawName);
                    NpcModNames[actualName] = modName;
                }

                // Регистрируем все расписания в процессоре — источник для дневного маршрута.
                foreach (var scheduleEntry in npcEntry.Value)
                {
                    foreach (var path in scheduleEntry.Value)
                    {
                        _processor.RegisterCustomSchedule(actualName, scheduleEntry.Key, path);

                        // Глобальный маршрут строится позже, в очереди ModEntry.
                        globalWork.Add((actualName, scheduleEntry.Key, path));
                    }
                }
            }

            return globalWork;
        }

        // ── Загрузка файлов ───────────────────────────────────────────────────────

        private void LoadFolder(string folderPath)
        {
            foreach (var file in Directory.GetFiles(folderPath, "*.json", SearchOption.AllDirectories))
                LoadFile(file);
        }

        private void LoadFile(string filePath)
        {
            try
            {
                string json = JsonUtils.RemoveComments(File.ReadAllText(filePath));
                var root = Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(json);

                if (root == null)
                {
                    _monitor.Log($"Файл пропущен (некорректный JSON): {filePath}", LogLevel.Warn);
                    return;
                }

                // Имя из пути — только фолбэк: в одном файле может быть несколько NPC.
                _fileFallbackNpc = GetNpcNameFromPath(filePath);

                if (root.TryGetValue("Changes", out var changesToken))
                {
                    ProcessChanges(changesToken, filePath);
                }
                else
                {
                    _currentNpcName = _fileFallbackNpc;
                    AddScheduleEntries(root, filePath, 0, conditional: false);
                }
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка загрузки файла {filePath}: {ex.Message}", LogLevel.Error);
            }
        }

        private void ProcessChanges(JToken changesToken, string filePath)
        {
            if (changesToken is not JArray changesArray)
            {
                _monitor.Log($"'Changes' не является массивом в {filePath}", LogLevel.Warn);
                return;
            }

            int patchIdx = 0;
            foreach (var change in changesArray)
            {
                patchIdx++;

                // Патчи картинок и прочего к расписаниям не относятся.
                string action = change["Action"]?.ToString();
                if (!string.IsNullOrEmpty(action) &&
                    !action.Equals("EditData", StringComparison.OrdinalIgnoreCase) &&
                    !action.Equals("Load", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                bool conditional = false;
                if (change["When"] is JToken whenToken && whenToken.HasValues)
                {
                    conditional = true;
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath} патч #{patchIdx}: условие 'When' ({whenToken}) " +
                        "полностью не вычисляется; безусловный патч того же ключа имеет приоритет.",
                        LogLevel.Debug);
                }

                // У каждого патча свой Target, поэтому и свой NPC — файл может содержать нескольких.
                _currentNpcName = GetNpcNameFromTarget(change) ?? _fileFallbackNpc;

                if (change["Entries"] is not JToken entriesToken)
                {
                    _monitor.Log($"[CustomScheduleLoader] {filePath} патч #{patchIdx}: нет 'Entries' — пропуск.", LogLevel.Debug);
                    continue;
                }

                if (ContainsI18nTokens(entriesToken))
                {
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath} патч #{patchIdx}: " +
                        "расписание содержит i18n-токены — пропуск (не поддерживается).",
                        LogLevel.Debug);
                    continue;
                }

                if (entriesToken is JObject entriesObj)
                {
                    try
                    {
                        AddScheduleEntries(entriesObj, filePath, patchIdx, conditional);
                    }
                    catch (Exception ex)
                    {
                        _monitor.Log(
                            $"[CustomScheduleLoader] Ошибка разбора патча #{patchIdx} в {filePath}: {ex.Message}",
                            LogLevel.Error);
                    }
                }
                else
                {
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath} патч #{patchIdx}: 'Entries' не является объектом.",
                        LogLevel.Warn);
                }
            }
        }

        private void AddScheduleEntries(JObject entries, string filePath, int patchIdx, bool conditional)
        {
            if (string.IsNullOrEmpty(_currentNpcName)) return;

            if (!_rawPaths.TryGetValue(_currentNpcName, out var npcSchedule))
            {
                npcSchedule = new Dictionary<string, List<string>>();
                _rawPaths[_currentNpcName] = npcSchedule;
                _monitor.Log($"Добавлен кастомный NPC: {_currentNpcName}", LogLevel.Trace);
                if (!NpcModNames.ContainsKey(_currentNpcName))
                    NpcModNames[_currentNpcName] = _currentModName ?? "Unknown";
            }

            foreach (var entry in entries)
            {
                string rawValue = entry.Value?.ToString() ?? string.Empty;

                // Content Patcher tokens ({{Season}}, {{Day}}, {{i18n:…}}, {{FromFile:…}})
                if (entry.Key.Contains("{{"))
                {
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath ?? "?"} патч #{patchIdx}: " +
                        $"ключ '{entry.Key}' содержит CP-токен — пропуск.",
                        LogLevel.Debug);
                    continue;
                }

                if (rawValue.Contains("{{"))
                {
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath ?? "?"} патч #{patchIdx} ключ '{entry.Key}': " +
                        "значение содержит CP-токен — пропуск.",
                        LogLevel.Debug);
                    continue;
                }

                string keyId = _currentNpcName + "|" + entry.Key;

                // Условный патч не должен перетирать безусловный: иначе сезонные варианты склеивались в один.
                if (conditional && _unconditionalKeys.Contains(keyId))
                {
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath ?? "?"} патч #{patchIdx}: " +
                        $"ключ '{entry.Key}' для {_currentNpcName} пропущен — есть безусловный патч.",
                        LogLevel.Debug);
                    continue;
                }

                if (!conditional) _unconditionalKeys.Add(keyId);

                if (!npcSchedule.TryGetValue(entry.Key, out var list))
                {
                    list = new List<string>();
                    npcSchedule[entry.Key] = list;
                }

                if (!list.Contains(rawValue))
                    list.Add(rawValue);
            }
        }

        // ── Извлечение имени NPC ──────────────────────────────────────────────────

        /// <summary>Имя NPC из Target вида Data/Characters/Abigail, Characters/Schedules/Abigail.</summary>
        private static string GetNpcNameFromTarget(JToken change)
        {
            string target = change?["Target"]?.ToString();
            if (string.IsNullOrEmpty(target)) return null;

            string[] parts = target.Split('/');

            int charactersIdx = Array.FindIndex(parts,
                p => p.Equals("Characters", StringComparison.OrdinalIgnoreCase));
            if (charactersIdx < 0) return null;

            int nameIdx = charactersIdx + 1;
            if (nameIdx < parts.Length &&
                parts[nameIdx].Equals("Schedules", StringComparison.OrdinalIgnoreCase))
            {
                nameIdx++;
            }

            if (nameIdx >= parts.Length) return null;

            string name = parts[nameIdx].Trim();
            return name.Length > 0 ? name : null;
        }

        private static string GetNpcNameFromPath(string filePath)
        {
            string fileName = Path.GetFileNameWithoutExtension(filePath);
            return fileName.Equals("Schedule", StringComparison.OrdinalIgnoreCase)
                ? Path.GetFileName(Path.GetDirectoryName(filePath))
                : fileName;
        }

        // ── Вспомогательные ───────────────────────────────────────────────────────

        private static string GetModDisplayName(string modFolder)
        {
            try
            {
                string manifestPath = Path.Combine(modFolder, "manifest.json");
                if (File.Exists(manifestPath))
                {
                    var manifest = Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(
                        JsonUtils.RemoveComments(File.ReadAllText(manifestPath)));
                    string name = manifest?["Name"]?.ToString();
                    if (!string.IsNullOrEmpty(name)) return name;
                }
            }
            catch { /* fallback to folder name */ }
            return Path.GetFileName(modFolder);
        }

        private static string FindSchedulesFolder(string modRoot)
        {
            try
            {
                return Directory
                    .EnumerateDirectories(modRoot, "*", SearchOption.AllDirectories)
                    .FirstOrDefault(d =>
                        Path.GetFileName(d).Equals("Schedules", StringComparison.OrdinalIgnoreCase))
                    ?? string.Empty;
            }
            catch { return string.Empty; }
        }

        private static bool ContainsI18nTokens(JToken token)
        {
            if (token is not JObject obj) return false;
            foreach (var prop in obj)
                if (prop.Value.ToString().Contains("{{i18n:")) return true;
            return false;
        }
    }
}
