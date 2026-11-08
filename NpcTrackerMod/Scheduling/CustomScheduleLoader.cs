using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Newtonsoft.Json.Linq;
using NpcTrackerMod.Core;
using NpcTrackerMod.Tracking;
using StardewModdingAPI;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Загружает расписания NPC из JSON-файлов других модов (Content Patcher формат). Отвечает только за I/O и парсинг — без игровой логики.</summary>
    public class CustomScheduleLoader
    {
        /// <summary>Один патч расписания: сырая строка и условие When, под которым он действует.</summary>
        private sealed class SchedulePatch
        {
            public string Raw;
            public JToken When;
        }

        private readonly IMonitor _monitor;
        private readonly IModHelper _helper;
        private readonly ScheduleProcessor _processor;
        private readonly NpcRegistry _registry;

        /// <summary>Собранные расписания: имя NPC → ключ расписания → патчи с условиями.</summary>
        private readonly Dictionary<string, Dictionary<string, List<SchedulePatch>>> _rawPaths
            = new Dictionary<string, Dictionary<string, List<SchedulePatch>>>();

        /// <summary>Выбранный на прошлый день набор (NPC → подпись) — чтобы понимать, что условия сменились.</summary>
        private readonly Dictionary<string, string> _selectionSignatures
            = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        /// <summary>Имя NPC из пути файла — фолбэк, когда в файле несколько NPC.</summary>
        private string _fileFallbackNpc;

        private string _currentNpcName;
        private string _currentModName;

        // Счётчики для одной сводки вместо строки на каждый файл.
        private int _skippedI18n;
        private int _skippedNoEntries;
        private int _unknownNpcSchedules;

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

                _monitor.Log(
                    $"[CustomScheduleLoader] расписания загружены: NPC {_rawPaths.Count}, " +
                    $"i18n-патчей {_skippedI18n}, без Entries {_skippedNoEntries}.",
                    LogLevel.Debug);
            }
            catch (Exception ex)
            {
                _monitor.Log($"Ошибка загрузки кастомных расписаний: {ex.Message}", LogLevel.Error);
            }
        }

        /// <summary>Выбирает патчи, действующие сегодня, регистрирует их и возвращает работы по глобальным маршрутам.</summary>
        public ScheduleTransferResult TransferToProcessor(ScheduleWhenContext today)
        {
            var result = new ScheduleTransferResult();

            // Расписания пересобираются каждый день: условия When меняются вместе с днём.
            _processor.ClearCustomSchedules();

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
                    _unknownNpcSchedules++;
                    if (LogSettings.Verbose)
                        _monitor.Log(
                            $"Пропуск кастомного расписания: '{rawName}' не является активным NPC",
                            LogLevel.Trace);
                    continue;
                }

                // Источник мода тоже ключуем по игровому имени, чтобы вкладка NPC
                if (NpcModNames.TryGetValue(rawName, out string modName) &&
                    !string.Equals(rawName, actualName, StringComparison.Ordinal))
                {
                    NpcModNames.Remove(rawName);
                    NpcModNames[actualName] = modName;
                }

                var selected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var signature = new StringBuilder();

                foreach (var keyEntry in npcEntry.Value)
                {
                    SchedulePatch chosen = SelectForToday(keyEntry.Value, today, actualName, keyEntry.Key);
                    if (chosen == null) continue;

                    selected[keyEntry.Key] = chosen.Raw;
                    signature.Append(keyEntry.Key).Append('=').Append(chosen.Raw).Append(';');
                }

                string signatureText = signature.ToString();
                bool changed = !_selectionSignatures.TryGetValue(actualName, out string previous)
                               || previous != signatureText;

                _selectionSignatures[actualName] = signatureText;
                if (changed) result.ChangedNpcs.Add(actualName);

                foreach (var kvp in selected)
                {
                    _processor.RegisterCustomSchedule(actualName, kvp.Key, kvp.Value);

                    // Глобальный маршрут строится позже, в очереди ModEntry.
                    result.GlobalWork.Add((actualName, kvp.Key, kvp.Value));
                }
            }

            return result;
        }

        /// <summary>Возвращает все варианты расписаний из файлов модов без отбора по условиям When.</summary>
        public Dictionary<string, List<(string Key, string Raw)>> GetAllVariants()
        {
            var result = new Dictionary<string, List<(string Key, string Raw)>>(StringComparer.OrdinalIgnoreCase);

            foreach (var npcEntry in _rawPaths)
            {
                var list = new List<(string Key, string Raw)>();

                foreach (var keyEntry in npcEntry.Value)
                {
                    if (keyEntry.Value == null) continue;

                    foreach (var patch in keyEntry.Value)
                        if (!string.IsNullOrEmpty(patch.Raw))
                            list.Add((keyEntry.Key, patch.Raw));
                }

                if (list.Count > 0)
                    result[npcEntry.Key] = list;
            }

            return result;
        }

        // ── Выбор патча на день ───────────────────────────────────────────────────

        /// <summary>Выбирает самый приоритетный действующий патч: подходящий по условию важнее неопределённого, поздний в файле важнее раннего.</summary>
        private SchedulePatch SelectForToday(
            List<SchedulePatch> patches, ScheduleWhenContext today, string npcName, string key)
        {
            SchedulePatch best     = null;
            int           bestRank = -1;
            bool          skipped  = false;

            foreach (var patch in patches)
            {
                var verdict = ScheduleWhenEvaluator.Evaluate(patch.When, today);

                if (verdict == WhenVerdict.False)
                {
                    skipped = true;
                    continue;
                }

                int rank = verdict == WhenVerdict.True ? 2 : 1;
                if (rank <= bestRank) continue;

                best     = patch;
                bestRank = rank;
            }

            // Выбран патч с непроверяемым условием — маршрут может не совпасть с тем, что делает игра.
            if (best != null && bestRank == 1)
                _registry.ApproximatePaths.Add(npcName);

            if (best == null && skipped && LogSettings.Verbose)
            {
                _monitor.Log(
                    $"[CustomScheduleLoader] {npcName} ключ '{key}': все патчи не подходят к сегодняшнему дню.",
                    LogLevel.Trace);
            }

            return best;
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
                    AddScheduleEntries(root, filePath, 0, whenToken: null);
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

                JToken whenToken = change["When"];
                if (whenToken != null && whenToken.HasValues && LogSettings.Verbose)
                {
                    _monitor.Log(
                        $"[CustomScheduleLoader] {filePath} патч #{patchIdx}: условие 'When' ({whenToken}) " +
                        "будет проверено для сезона, дня, дня недели и погоды.",
                        LogLevel.Trace);
                }

                // У каждого патча свой Target, поэтому и свой NPC — файл может содержать нескольких.
                _currentNpcName = GetNpcNameFromTarget(change) ?? _fileFallbackNpc;

                if (change["Entries"] is not JToken entriesToken)
                {
                    _skippedNoEntries++;
                    if (LogSettings.Verbose)
                        _monitor.Log($"[CustomScheduleLoader] {filePath} патч #{patchIdx}: нет 'Entries' — пропуск.", LogLevel.Trace);
                    continue;
                }

                if (ContainsI18nTokens(entriesToken))
                {
                    _skippedI18n++;
                    if (LogSettings.Verbose)
                        _monitor.Log(
                            $"[CustomScheduleLoader] {filePath} патч #{patchIdx}: " +
                            "расписание содержит i18n-токены — пропуск (не поддерживается).",
                            LogLevel.Trace);
                    continue;
                }

                if (entriesToken is JObject entriesObj)
                {
                    try
                    {
                        AddScheduleEntries(entriesObj, filePath, patchIdx, whenToken);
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

        private void AddScheduleEntries(JObject entries, string filePath, int patchIdx, JToken whenToken)
        {
            if (string.IsNullOrEmpty(_currentNpcName)) return;

            if (!_rawPaths.TryGetValue(_currentNpcName, out var npcSchedule))
            {
                npcSchedule = new Dictionary<string, List<SchedulePatch>>(StringComparer.OrdinalIgnoreCase);
                _rawPaths[_currentNpcName] = npcSchedule;
                if (!NpcModNames.ContainsKey(_currentNpcName))
                    NpcModNames[_currentNpcName] = _currentModName ?? "Unknown";
            }

            string whenText = whenToken?.ToString();

            foreach (var entry in entries)
            {
                string rawValue = entry.Value?.ToString() ?? string.Empty;

                // Content Patcher tokens ({{Season}}, {{Day}}, {{i18n:…}}, {{FromFile:…}})
                if (entry.Key.Contains("{{"))
                {
                    if (LogSettings.Verbose)
                        _monitor.Log(
                            $"[CustomScheduleLoader] {filePath ?? "?"} патч #{patchIdx}: " +
                            $"ключ '{entry.Key}' содержит CP-токен — пропуск.",
                            LogLevel.Trace);
                    continue;
                }

                if (rawValue.Contains("{{"))
                {
                    if (LogSettings.Verbose)
                        _monitor.Log(
                            $"[CustomScheduleLoader] {filePath ?? "?"} патч #{patchIdx} ключ '{entry.Key}': " +
                            "значение содержит CP-токен — пропуск.",
                            LogLevel.Trace);
                    continue;
                }

                if (!npcSchedule.TryGetValue(entry.Key, out var patches))
                {
                    patches = new List<SchedulePatch>();
                    npcSchedule[entry.Key] = patches;
                }

                // Одинаковые патчи из разных файлов не дублируем.
                bool duplicate = patches.Any(p =>
                    p.Raw == rawValue && p.When?.ToString() == whenText);
                if (duplicate) continue;

                patches.Add(new SchedulePatch { Raw = rawValue, When = whenToken });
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

    /// <summary>Итог ежедневного отбора: работы по глобальным маршрутам и NPC, у которых набор расписаний изменился.</summary>
    public sealed class ScheduleTransferResult
    {
        public List<(string Npc, string Key, string Path)> GlobalWork { get; }
            = new List<(string, string, string)>();

        public HashSet<string> ChangedNpcs { get; }
            = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }
}
