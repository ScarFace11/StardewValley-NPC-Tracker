using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Хранит кэш в папке мода и проверяет его перед применением.</summary>
    public class RouteCacheService
    {
        private const string FileName = "route-cache.json";

        private readonly IModHelper _helper;
        private readonly IMonitor _monitor;

        public RouteCacheService(IModHelper helper, IMonitor monitor)
        {
            _helper = helper;
            _monitor = monitor;
        }

        public bool TryLoad(
            ScheduleWhenContext today,
            string modSignature,
            out RouteSnapshot snapshot)
        {
            snapshot = null;

            try
            {
                var cache = _helper.Data.ReadJsonFile<RouteCacheFile>(FileName);
                if (cache == null
                    || cache.Version != RouteCacheFile.CurrentVersion
                    || cache.SaveId != CurrentSaveId()
                    || cache.Date != Game1.Date.TotalDays
                    || cache.WhenSignature != WhenSignature(today)
                    || cache.ModSignature != modSignature
                    || cache.Snapshot == null
                    || cache.Snapshot.Version != RouteSnapshot.CurrentVersion)
                {
                    return false;
                }

                snapshot = cache.Snapshot;
                return true;
            }
            catch (Exception ex)
            {
                _monitor.Log($"Кэш маршрутов не прочитан: {ex.Message}", LogLevel.Trace);
                return false;
            }
        }

        public void Save(ScheduleWhenContext today, string modSignature, RouteSnapshot snapshot)
        {
            if (snapshot == null) return;

            try
            {
                var file = new RouteCacheFile
                {
                    SaveId = CurrentSaveId(),
                    Date = Game1.Date.TotalDays,
                    WhenSignature = WhenSignature(today),
                    ModSignature = modSignature,
                    ActiveConditions = (snapshot.ActiveScheduleKeys
                            ?? new Dictionary<string, string>())
                        .OrderBy(kvp => kvp.Key, StringComparer.OrdinalIgnoreCase)
                        .Select(kvp => kvp.Key + "=" + kvp.Value)
                        .ToList(),
                    Snapshot = snapshot
                };

                AtomicFile.WriteAllText(Path.Combine(_helper.DirectoryPath, FileName),
                    JsonConvert.SerializeObject(file, Formatting.Indented));
            }
            catch (Exception ex)
            {
                _monitor.Log($"Кэш маршрутов не сохранён: {ex.Message}", LogLevel.Trace);
            }
        }

        // События и флаги входят в подпись: они меняются внутри дня и влияют на When.
        public static string WhenSignature(ScheduleWhenContext context) =>
            context.CacheSignature();

        private static string CurrentSaveId() =>
            Game1.uniqueIDForThisGame.ToString();
    }
}
