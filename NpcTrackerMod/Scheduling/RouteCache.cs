using System.Collections.Generic;
using Newtonsoft.Json;
using NpcTrackerMod.Core;

namespace NpcTrackerMod.Scheduling
{
    /// <summary>Кэш дневных и глобальных маршрутов; по умолчанию не используется.</summary>
    public class RouteCacheFile
    {
        public const int CurrentVersion = 1;

        [JsonRequired]
        public int Version { get; set; } = CurrentVersion;
        public string SaveId { get; set; }
        public int Date { get; set; }
        public string WhenSignature { get; set; }
        public string ModSignature { get; set; }
        public List<string> ActiveConditions { get; set; } = new List<string>();
        public RouteSnapshot Snapshot { get; set; }
    }
}
