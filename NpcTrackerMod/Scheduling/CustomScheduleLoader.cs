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
            public string Key;
            public string FilePath;
            public int PatchIndex;
            public string WhenText;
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
        private string _currentModId;

        // Счётчики для одной сводки вместо строки на каждый файл.
        private int _skippedNoEntries;
        private int _unknownNpcSchedules;

        /// <summary>Имя NPC → название мода-источника (из manifest.json).</summary>
        public Dictionary<string, string> NpcModNames { get; } = new Dictionary<string, string>();

        /// <summary>Имя NPC → UniqueID мода-источника для необязательных алиасов.</summary>
        public Dictionary<string, string> NpcModIds { get; } = new Dictionary<string, string>();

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
                // Мод может лежать вне папки Mods: без неё обход дал бы NullReferenceException.
                if (string.IsNullOrEmpty(modsRoot) || !Directory.Exists(modsRoot))
                {
                    _monitor.Log(
                        "[CustomScheduleLoader] папка Mods не найдена: расписания модов не загружены.",
                        LogLevel.Warn);
                    return;
                }

                foreach (var modFolder in Directory.GetDirectories(modsRoot))
                {
                    // В одной папке может быть несколько модов или модулей со своими Schedules.
                    foreach (string schedulesFolder in FindSchedulesFolders(modFolder))
                    {
                        string sourceFolder = FindManifestFolder(schedulesFolder, modFolder);
                        _currentModName = GetModDisplayName(sourceFolder);
                        _currentModId = GetModId(sourceFolder);
                        LoadFolder(schedulesFolder);
                    }
                }

                _monitor.Log(
                    $"[CustomScheduleLoader] расписания загружены: NPC {_rawPaths.Count}, " +
                    $"без Entries {_skippedNoEntries}.",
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
                ? new HashSet<string>(_registry.GameNpcs
                    .Where(n => n != null && !string.IsNullOrEmpty(n.Name))
                    .Select(n => n.Name), StringComparer.OrdinalIgnoreCase)
                : new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var npcEntry in _rawPaths)
            {
                if (npcEntry.Value == null) continue;

                string rawName = npcEntry.Key;

                // Имя в файле мода может отличаться регистром от игрового
                string actualName = knownNames.FirstOrDefault(
                    n => string.Equals(n, rawName, StringComparison.OrdinalIgnoreCase));

                if (actualName == null)
                {
                    _unknownNpcSchedules++;
                    _registry.AddScheduleIssue(rawName, NpcScheduleIssue.NpcNotFound);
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

                if (NpcModIds.TryGetValue(rawName, out string modId) &&
                    !string.Equals(rawName, actualName, StringComparison.Ordinal))
                {
                    NpcModIds.Remove(rawName);
                    NpcModIds[actualName] = modId;
                }

                var selected = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                var verdicts = new Dictionary<string, WhenVerdict>(StringComparer.OrdinalIgnoreCase);
                var selectedPatches = new Dictionary<string, SchedulePatch>(StringComparer.OrdinalIgnoreCase);
                bool anySkipped = false;
                bool tokenSkipped = false;
                var unresolvedTokens = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var signature = new StringBuilder();

                var npc = _registry.FindNpc(actualName);
                var context = npc != null
                    ? today.WithNpcGender(ScheduleVariantResolver.GetGenderKey(npc))
                    : today;

                // Сначала разворачиваем ключи и значения: Content Patcher отключает патч с недоступным токеном.
                var resolvedEntries = new Dictionary<string, List<SchedulePatch>>(StringComparer.OrdinalIgnoreCase);
                foreach (var rawKeyEntry in npcEntry.Value)
                {
                    ScheduleTokenResolver.CollectUnresolvedTokens(new JValue(rawKeyEntry.Key), context, unresolvedTokens);
                    if (!ScheduleTokenResolver.TryResolve(rawKeyEntry.Key, context, out string resolvedKey,
                        unresolvedTokens))
                    {
                        tokenSkipped = true;
                        continue;
                    }

                    List<SchedulePatch> resolvedPatches = null;
                    foreach (var patch in rawKeyEntry.Value)
                    {
                        if (patch == null) continue;
                        ScheduleTokenResolver.CollectUnresolvedTokens(patch.When, context, unresolvedTokens);
                        if (!ScheduleTokenResolver.TryResolve(patch.Raw, context, out string resolvedRaw,
                            unresolvedTokens))
                        {
                            tokenSkipped = true;
                            continue;
                        }

                        if (resolvedPatches == null)
                        {
                            if (!resolvedEntries.TryGetValue(resolvedKey, out resolvedPatches))
                            {
                                resolvedPatches = new List<SchedulePatch>();
                                resolvedEntries[resolvedKey] = resolvedPatches;
                            }
                        }

                        resolvedPatches.Add(new SchedulePatch
                        {
                            Raw = resolvedRaw,
                            When = patch.When,
                            Key = rawKeyEntry.Key,
                            FilePath = patch.FilePath,
                            PatchIndex = patch.PatchIndex,
                            WhenText = patch.WhenText
                        });
                    }
                }

                foreach (var keyEntry in resolvedEntries)
                {
                    SchedulePatch chosen = SelectForToday(keyEntry.Value, context, actualName,
                        keyEntry.Key, out var verdict, out bool keySkipped);
                    if (chosen == null)
                    {
                        anySkipped |= keySkipped;
                        continue;
                    }

                    selected[keyEntry.Key] = chosen.Raw;
                    selectedPatches[keyEntry.Key] = chosen;
                    verdicts[keyEntry.Key] = verdict;
                    signature.Append(keyEntry.Key).Append('=').Append(chosen.Raw).Append(';');
                }

                // Если игра уже дала NPC расписание, кастомный загрузчик не влияет на дневной маршрут.
                int rawCount = npc?.getMasterScheduleRawData()?.Count ?? 0;
                bool usesCustomDay = npc != null && npc.Schedule?.Any() != true
                    && (selected.Count > 0 || rawCount == 0);
                string activeKey = null;
                if (usesCustomDay && selected.Count == 0)
                {
                    // Условия не пропускают ни один вариант: это не ошибка загрузки источника.
                    if (anySkipped)
                        _registry.AddScheduleIssue(actualName, NpcScheduleIssue.ConditionFalse);
                }
                else if (usesCustomDay && npc != null)
                {
                    activeKey = ScheduleVariantResolver.GetActiveKeyFromKeys(
                        npc, _monitor, selected.Keys);
                    if (!string.IsNullOrEmpty(activeKey)
                        && verdicts.TryGetValue(activeKey, out var activeVerdict)
                        && activeVerdict == WhenVerdict.Unknown)
                    {
                        // Непроверяемое условие важно только у маршрута, который реально выбран.
                        _registry.ApproximatePaths.Add(actualName);
                        _registry.AddScheduleIssue(actualName, NpcScheduleIssue.ConditionUnverified);
                    }
                }

                if (tokenSkipped && usesCustomDay)
                    _registry.AddScheduleIssue(actualName, NpcScheduleIssue.TokenSkipped);

#if DEBUG
                SchedulePatch firstPatch = null;
                foreach (var rawKeyEntry in npcEntry.Value)
                {
                    firstPatch = rawKeyEntry.Value?.FirstOrDefault(patch => patch != null);
                    if (firstPatch != null) break;
                }

                string diagnosticKey = activeKey;
                if (string.IsNullOrEmpty(diagnosticKey) && selectedPatches.Count > 0)
                    diagnosticKey = selectedPatches.Keys.First();

                SchedulePatch diagnosticPatch = null;
                if (!string.IsNullOrEmpty(diagnosticKey))
                    selectedPatches.TryGetValue(diagnosticKey, out diagnosticPatch);
                diagnosticPatch ??= firstPatch;

                // Пустой список патчей не должен выглядеть как «все пропущено».
                if (diagnosticPatch != null)
                {
                    _registry.SetDiagnostic(new ScheduleDiagnostic
                    {
                        NpcName = actualName,
                        SourceMod = NpcModNames.TryGetValue(actualName, out string sourceMod)
                            ? sourceMod : null,
                        SourceModId = NpcModIds.TryGetValue(actualName, out string sourceModId)
                            ? sourceModId : null,
                        FilePath = diagnosticPatch.FilePath,
                        PatchIndex = diagnosticPatch.PatchIndex,
                        PatchKey = diagnosticPatch.Key,
                        ActiveKey = diagnosticKey,
                        WhenText = diagnosticPatch.WhenText,
                        Verdict = ScheduleWhenEvaluator.Evaluate(diagnosticPatch.When, context),
                        RawValue = diagnosticPatch.Raw,
                        AllPatchesSkipped = selected.Count == 0,
                        SelectedKeyCount = selected.Count,
                        UnresolvedTokens = unresolvedTokens.OrderBy(t => t, StringComparer.OrdinalIgnoreCase).ToList()
                    });
                }
#endif

                string signatureText = signature.ToString();
                bool changed = !_selectionSignatures.TryGetValue(actualName, out string previous)
                               || previous != signatureText;

                _selectionSignatures[actualName] = signatureText;
                if (changed) result.ChangedNpcs.Add(actualName);

                foreach (var kvp in selected)
                {
                    _processor.RegisterCustomSchedule(actualName, kvp.Key, kvp.Value);
                }
            }

            return result;
        }

        /// <summary>Возвращает все варианты расписаний из файлов модов без отбора по условиям When.</summary>
        public Dictionary<string, List<(string Key, string Raw)>> GetAllVariants(ScheduleWhenContext today)
        {
            var result = new Dictionary<string, List<(string Key, string Raw)>>(StringComparer.OrdinalIgnoreCase);

            foreach (var npcEntry in _rawPaths)
            {
                var npc = _registry.FindNpc(npcEntry.Key);
                if (npc == null && _registry.GameNpcs != null)
                {
                    npc = _registry.GameNpcs.FirstOrDefault(n =>
                        string.Equals(n.Name, npcEntry.Key, StringComparison.OrdinalIgnoreCase));
                }
                var context = npc != null
                    ? today.WithNpcGender(ScheduleVariantResolver.GetGenderKey(npc))
                    : today;
                var list = new List<(string Key, string Raw)>();

                foreach (var keyEntry in npcEntry.Value)
                {
                    if (keyEntry.Value == null) continue;
                    if (!ScheduleTokenResolver.TryResolve(keyEntry.Key, context, out string key)) continue;

                    foreach (var patch in keyEntry.Value)
                    {
                        if (string.IsNullOrEmpty(patch.Raw)) continue;
                        if (!ScheduleTokenResolver.TryResolve(patch.Raw, context, out string raw)) continue;
                        list.Add((key, raw));
                    }
                }

                if (list.Count > 0)
                    result[npcEntry.Key] = list;
            }

            return result;
        }

        // ── Выбор патча на день ───────────────────────────────────────────────────

        /// <summary>Выбирает самый приоритетный действующий патч; поздний в файле важнее раннего.</summary>
        private SchedulePatch SelectForToday(
            List<SchedulePatch> patches, ScheduleWhenContext context, string npcName, string key,
            out WhenVerdict verdict, out bool skipped)
        {
            var choice = ScheduleWhenEvaluator.SelectBestPatch(
                patches.Select(patch => patch.When), context);
            SchedulePatch best = choice.Index >= 0 ? patches[choice.Index] : null;
            verdict = choice.Verdict;
            skipped = choice.AnyFalse;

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
            try
            {
                foreach (var file in Directory.EnumerateFiles(folderPath, "*.json", SearchOption.AllDirectories))
                    LoadFile(file);
            }
            catch (Exception ex)
            {
                // Одна недоступная папка не должна отменять остальные моды.
                _monitor.Log(
                    $"[CustomScheduleLoader] папка пропущена ({folderPath}): {ex.Message}",
                    LogLevel.Warn);
            }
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
                    AddScheduleEntries(root, null, filePath, 0);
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

                // Патчи строк, диалогов и картинок не являются расписаниями NPC.
                string targetNpc = GetNpcNameFromTarget(change);
                if (string.IsNullOrEmpty(targetNpc))
                    continue;

                // У каждого патча свой Target, поэтому и свой NPC — файл может содержать нескольких.
                _currentNpcName = targetNpc;

                if (change["Entries"] is not JToken entriesToken)
                {
                    _skippedNoEntries++;
                    if (LogSettings.Verbose)
                        _monitor.Log($"[CustomScheduleLoader] {filePath} патч #{patchIdx}: нет 'Entries' — пропуск.", LogLevel.Trace);
                    continue;
                }

                if (entriesToken is JObject entriesObj)
                {
                    try
                    {
                        AddScheduleEntries(entriesObj, whenToken, filePath, patchIdx);
                    }
                    catch (Exception ex)
                    {
                        _registry.AddScheduleIssue(_currentNpcName, NpcScheduleIssue.SourceSkipped);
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

        private void AddScheduleEntries(JObject entries, JToken whenToken,
            string filePath, int patchIndex)
        {
            if (string.IsNullOrEmpty(_currentNpcName)) return;

            if (!_rawPaths.TryGetValue(_currentNpcName, out var npcSchedule))
            {
                npcSchedule = new Dictionary<string, List<SchedulePatch>>(StringComparer.OrdinalIgnoreCase);
                _rawPaths[_currentNpcName] = npcSchedule;
                if (!NpcModNames.ContainsKey(_currentNpcName))
                    NpcModNames[_currentNpcName] = _currentModName ?? "Unknown";
                if (!NpcModIds.ContainsKey(_currentNpcName))
                    NpcModIds[_currentNpcName] = _currentModId ?? "unknown";
            }

            string whenText = whenToken?.ToString();

            foreach (var entry in entries)
            {
                string rawValue = entry.Value?.ToString() ?? string.Empty;

                if (!npcSchedule.TryGetValue(entry.Key, out var patches))
                {
                    patches = new List<SchedulePatch>();
                    npcSchedule[entry.Key] = patches;
                }

                // Одинаковые патчи из разных файлов не дублируем.
                bool duplicate = patches.Any(p =>
                    p.Raw == rawValue && p.When?.ToString() == whenText);
                if (duplicate) continue;

                patches.Add(new SchedulePatch
                {
                    Raw = rawValue,
                    When = whenToken,
                    Key = entry.Key,
                    FilePath = filePath,
                    PatchIndex = patchIndex,
                    WhenText = whenText
                });
            }
        }

        // ── Извлечение имени NPC ──────────────────────────────────────────────────

        /// <summary>Имя NPC только из Target вида Characters/Schedules/Abigail; остальные данные не трогаем.</summary>
        private static string GetNpcNameFromTarget(JToken change)
        {
            string target = change?["Target"]?.ToString();
            if (string.IsNullOrEmpty(target)) return null;

            string[] parts = target.Split('/');

            int charactersIdx = Array.FindIndex(parts,
                p => p.Equals("Characters", StringComparison.OrdinalIgnoreCase));
            if (charactersIdx < 0 || charactersIdx + 2 >= parts.Length) return null;

            // Data/Characters, Characters/Peaches и Strings/schedules/... — не расписания.
            if (!parts[charactersIdx + 1].Equals("Schedules", StringComparison.OrdinalIgnoreCase))
                return null;

            string name = parts[charactersIdx + 2].Trim();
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

        private static string GetModId(string modFolder)
        {
            try
            {
                string manifestPath = Path.Combine(modFolder, "manifest.json");
                if (File.Exists(manifestPath))
                {
                    var manifest = Newtonsoft.Json.JsonConvert.DeserializeObject<JObject>(
                        JsonUtils.RemoveComments(File.ReadAllText(manifestPath)));
                    string id = manifest?["UniqueID"]?.ToString();
                    if (!string.IsNullOrEmpty(id)) return id;
                }
            }
            catch { /* fallback to folder name */ }
            return Path.GetFileName(modFolder);
        }

        private static IEnumerable<string> FindSchedulesFolders(string modRoot)
        {
            try
            {
                // Вложенные Schedules уже прочитаны родительской папкой LoadFolder.
                return Directory
                    .EnumerateDirectories(modRoot, "*", SearchOption.AllDirectories)
                    .Where(d => Path.GetFileName(d).Equals("Schedules", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(Path.GetFileName(Path.GetDirectoryName(d)),
                            "Schedules", StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch { return Array.Empty<string>(); }
        }

        // Манифест берём у ближайшего мода: у вложенного модуля свой источник и UniqueID.
        private static string FindManifestFolder(string schedulesFolder, string modRoot)
        {
            string current = Path.GetFullPath(schedulesFolder);
            string root = Path.GetFullPath(modRoot);
            while (!string.IsNullOrEmpty(current))
            {
                if (File.Exists(Path.Combine(current, "manifest.json"))) return current;
                if (string.Equals(current, root, StringComparison.OrdinalIgnoreCase)) break;

                string parent = Path.GetDirectoryName(current);
                if (string.IsNullOrEmpty(parent) || string.Equals(parent, current, StringComparison.OrdinalIgnoreCase)) break;
                current = parent;
            }
            return modRoot;
        }

    }

    /// <summary>Итог ежедневного отбора: NPC, у которых набор расписаний изменился.</summary>
    public sealed class ScheduleTransferResult
    {
        public HashSet<string> ChangedNpcs { get; }
            = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }
}
