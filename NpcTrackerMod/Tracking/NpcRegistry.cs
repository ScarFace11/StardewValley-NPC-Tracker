using System;
using System.Collections.Generic;
using System.Linq;
using NpcTrackerMod.Core;
using StardewModdingAPI;
using StardewValley;

namespace NpcTrackerMod.Tracking
{
    /// <summary>Хранит общие для всех экранов списки NPC и источники. Не содержит данных о путях и выборе игрока.</summary>
    public class NpcRegistry
    {
        private readonly IMonitor _monitor;
        private readonly NpcPathStore _store;

        /// <summary>Все отслеживаемые NPC (O(1) Contains).</summary>
        public HashSet<string> TotalNpcList { get; } = new HashSet<string>();

        /// <summary>Все NPC игры (обновляется в начале дня).</summary>
        public List<NPC> GameNpcs { get; private set; }

        /// <summary>Доступ к хранилищу путей (нужен UI для тайминговых данных маршрутов).</summary>
        public NpcPathStore Store => _store;

        /// <summary>Источник каждого NPC: \"Жители деревни\" или название мода.</summary>
        public Dictionary<string, string> NpcModSource { get; } = new Dictionary<string, string>();

        /// <summary>Все ключи вариантов расписания для каждого NPC. Заполняется ScheduleProcessor при построении дневного маршрута.</summary>
        public Dictionary<string, List<string>> NpcVariantKeys { get; }
            = new Dictionary<string, List<string>>();

        /// <summary>NPC, чьё расписание зависит от непроверяемых условий: маршрут приблизительный.</summary>
        public HashSet<string> ApproximatePaths { get; } = new HashSet<string>(StringComparer.Ordinal);

        public NpcRegistry(IMonitor monitor, NpcPathStore store)
        {
            _monitor = monitor;
            _store = store;
        }

        // ── Жизненный цикл ────────────────────────────────────────────────────────

        /// <summary>Собирает список всех NPC из всех локаций игры. Вызывается в начале каждого дня.</summary>
        public void RefreshGameNpcs()
        {
            GameNpcs = Game1.locations
                .Where(loc => loc?.characters != null)
                .SelectMany(loc => loc.characters)
                .Where(npc => npc != null)
                .ToList();
        }

        // ── Сброс ────────────────────────────────────────────────────────────────

        /// <summary>Очищает дневное состояние (вызывается в начале каждого дня).</summary>
        public void ClearDay()
        {
            TotalNpcList.Clear();
            NpcVariantKeys.Clear();
            ApproximatePaths.Clear();
        }

        /// <summary>Дополняет список NPC хоста и заменяет ключи вариантов, сохраняя выбор NPC игрока.</summary>
        public void SyncFromSnapshot(
            IEnumerable<string> totalNpcList,
            Dictionary<string, List<string>> variantKeys)
        {
            // Хост строит маршруты лениво, поэтому его список неполный — имена не удаляем.
            if (totalNpcList != null)
            {
                foreach (var name in totalNpcList)
                {
                    if (!string.IsNullOrEmpty(name))
                        TotalNpcList.Add(name);
                }
            }

            NpcVariantKeys.Clear();
            if (variantKeys != null)
            {
                foreach (var kvp in variantKeys)
                {
                    if (!string.IsNullOrEmpty(kvp.Key) && kvp.Value != null)
                        NpcVariantKeys[kvp.Key] = new List<string>(kvp.Value);
                }
            }
        }
    }
}
