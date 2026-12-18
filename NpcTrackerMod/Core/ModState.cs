using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;

namespace NpcTrackerMod.Core
{
    /// <summary>Единственное место хранения глобального состояния мода. Передаётся через конструкторы — никакого статического синглтона.</summary>
    public class ModState : IStepTrackingState
    {
        // ── Состояние экрана (в сплитскрине у каждого игрока своё) ────────────────

        /// <summary>Множество NPC, выбранных для одновременного отслеживания на этом экране.</summary>
        public HashSet<string> SelectedNpcNames { get; } = new HashSet<string>(StringComparer.Ordinal);

        /// <summary>Порядок добавления в избранное: панель карты держит его вместо сортировки по имени.</summary>
        public List<string> SelectedNpcOrder { get; } = new List<string>();

        /// <summary>Версия набора выбранных NPC: кеши карты не перебирают имена каждый кадр.</summary>
        public int SelectedNpcVersion { get; private set; }

        /// <summary>Добавляет NPC в избранное и в конец порядка; false — уже выбран.</summary>
        public bool AddSelectedNpc(string name)
        {
            if (string.IsNullOrEmpty(name) || !SelectedNpcNames.Add(name)) return false;

            SelectedNpcOrder.Add(name);
            return true;
        }

        /// <summary>Убирает NPC из избранного и из порядка.</summary>
        public bool RemoveSelectedNpc(string name)
        {
            SelectedNpcOrder.Remove(name);
            return SelectedNpcNames.Remove(name);
        }

        /// <summary>Очищает выбор и порядок.</summary>
        public void ClearSelectedNpcs()
        {
            SelectedNpcNames.Clear();
            SelectedNpcOrder.Clear();
        }

        /// <summary>Заменяет выбор списком: порядок в списке становится порядком избранного.</summary>
        public void ReplaceSelectedNpcs(IEnumerable<string> names)
        {
            ClearSelectedNpcs();
            if (names == null) return;

            foreach (string name in names) AddSelectedNpc(name);
        }

        /// <summary>Сообщает, что набор SelectedNpcNames изменился.</summary>
        public void NotifySelectedNpcNamesChanged() => SelectedNpcVersion++;

        /// <summary>Имя последнего выбранного NPC на этом экране.</summary>
        public string CurrentNpcName { get; set; }

        /// <summary>Тишина до конца текущего дня: сбрасывается на новом дне, не трогая настройку QuietMode.</summary>
        public bool QuietToday { get; set; }

        /// <summary>NPC текущей локации игрока этого экрана, по алфавиту.</summary>
        public List<string> CurrentNpcList { get; } = new List<string>();

        /// <summary>Локация, для которой этот экран последний раз строил тайлы.</summary>
        public string PreviousLocationName { get; set; }

        /// <summary>Предыдущее значение трекера — чтобы заметить его включение.</summary>

        /// <summary>Предыдущее значение режима глобальных маршрутов.</summary>
        public bool LastGlobalMode { get; set; }

        /// <summary>Предыдущее значение режима всех локаций.</summary>
        public bool LastAllLocations { get; set; }

        /// <summary>Отображать пути NPC на экране. По умолчанию трекер включён.</summary>
        public bool EnableDisplay { get; set; } = true;

        /// <summary>Какой список показывает Главная: эту локацию, всех жителей или выделенных.</summary>
        public MainScope MainListScope { get; set; } = MainScope.All;

        /// <summary>Режим вкладки «Главное»: расписание, «На время» или «По локации».</summary>
        public MainViewMode MainViewMode { get; set; } = MainViewMode.Schedule;

        /// <summary>Развёрнута ли таблица «Главного» на весь экран.</summary>
        public bool MainTableExpanded { get; set; }

        /// <summary>Выбранный час режима «На время»; 0 — взять текущее игровое время.</summary>
        public int MainViewTime { get; set; }

        /// <summary>Группа «По локации»: все события, здесь, приходы или уходы.</summary>
        public MainLocationFilter MainLocationFilter { get; set; } = MainLocationFilter.All;

        /// <summary>Отображать тайловую сетку.</summary>
        public bool DisplayGrid { get; set; }

        /// <summary>Варп-карта локаций уже заполнена.</summary>
        public bool LocationSet { get; set; }

        /// <summary>Режим «один NPC» (вместо всех).</summary>
        public bool SwitchTargetNPC { get; set; }

        /// <summary>Требуется перерисовать пути (сбрасывается после отрисовки).</summary>
        public bool SwitchGetNpcPath { get; set; } = true;

        /// <summary>Показывать глобальный маршрут (по всему расписанию) вместо дневного.</summary>
        public bool SwitchGlobalNpcPath { get; set; }

        /// <summary>Показывать пути NPC во всех локациях, а не только в текущей.</summary>
        public bool SwitchTargetLocations { get; set; }

        /// <summary>Количество NPC в текущей локации (для отслеживания изменений).</summary>
        public int NpcCount { get; set; }

        /// <summary>Хеш имён NPC в текущей локации: замена жителя при том же количестве тоже требует обновления.</summary>
        public int NpcRosterHash { get; set; }

        /// <summary>Индекс выбранного NPC в CurrentNpcList.</summary>
        public int NpcSelected { get; set; }

        /// <summary>Фильтр по времени дня. -1 = полный дневной маршрут. Иначе — только отрезки до указанного игрового времени (например, 900, 1200).</summary>
        public int TimeFilter { get; set; } = -1;

        /// <summary>Наблюдаемая длительность игровой минуты; учитывает моды скорости времени.</summary>
        public double RealMillisecondsPerGameMinute { get; set; }
            = NpcTravelTime.RealMillisecondsPerGameMinute;

        /// <summary>Предыдущие позиции NPC по имени (для восстановления цвета тайла при движении).</summary>
        public Dictionary<string, Point> NpcPreviousPositions { get; } = new Dictionary<string, Point>();

        // ── Пошаговый режим ───────────────────────────────────────────────────────

        /// <summary>Пошаговый режим просмотра дневного маршрута. Каждый шаг — один временной слот из TimedDayPaths.</summary>
        public bool RouteStepMode { get; set; }

        /// <summary>Просит RouteStepInfo начать пошаговый просмотр с шага, который идёт сейчас.</summary>
        public bool RouteStepSnapToTime { get; set; }

        /// <summary>Показывать стрелки направления на тайлах текущего шага.</summary>
        public bool ShowStepArrows { get; set; } = true;

        /// <summary>Индекс текущего шага (0-based) в отсортированном списке ключей TimedDayPaths.</summary>
        public int RouteStepIndex { get; set; }

        /// <summary>Общее число шагов для NPC из RouteStepNpcName. Обновляется RouteStepInfo. Читается меню для отображения «шаг X / N».</summary>
        public int RouteStepTotal { get; set; }

        /// <summary>Игровое время текущего шага NPC из RouteStepNpcName. Обновляется RouteStepInfo. Читается меню для метки времени в навигаторе.</summary>
        public int RouteStepTime { get; set; }

        /// <summary>Ключ активного расписания NPC из RouteStepNpcName в пошаговом режиме (например, "spring_Mon", "marriage", "rain").</summary>
        public string RouteStepScheduleKey { get; set; }

        /// <summary>NPC, чьи шаги сейчас посчитаны: меню показывает имя в строке шага только при совпадении с этим полем.</summary>
        public string RouteStepNpcName { get; set; }

        /// <summary>NPC, выбранный для пошагового просмотра из нескольких выбранных; null — текущий.</summary>
        public string StepNpcName { get; set; }

        /// <summary>Фактический NPC шагов: явный выбор, пока он выбран, иначе текущий, иначе первый выбранный.</summary>
        public string StepNpc =>
            NpcSelection.ResolveStepNpc(SelectedNpcNames, StepNpcName, CurrentNpcName);

        // ── Фильтры списка NPC ────────────────────────────────────────────────────
        // Живут дольше меню: закрытие и повторное открытие не сбрасывают фильтры и сортировку.

        public string NpcSearch { get; set; } = string.Empty;

        /// <summary>Поиск по имени в списке «Главного»; переживает закрытие меню.</summary>
        public string MainSearch { get; set; } = string.Empty;

        /// <summary>Поиск по названию локации в режиме «По локации».</summary>
        public string MainLocationSearch { get; set; } = string.Empty;

        /// <summary>Поиск NPC в панели выбора на карте мира; переживает закрытие карты.</summary>
        public string MapSearch { get; set; } = string.Empty;
        public string NpcModFilter { get; set; }
        public bool NpcAvailableOnly { get; set; }
        // По умолчанию список показывает всех жителей; выбранные всегда идут первыми.
        public bool NpcHideNoRoute { get; set; }
        public bool NpcOnlyIssues { get; set; }
        public int NpcSortMode { get; set; }

        // ── Выбор варианта расписания ──────────────────────────────────────────────

        /// <summary>Ключ варианта расписания, выбранного пользователем для отображения (например, "spring_Mon", "marriage", "rain").</summary>
        public string SelectedVariantKey { get; set; }

        /// <summary>Флаг-запрос на построение тайминговых путей для SelectedVariantKey. Устанавливается UI при выборе варианта. Обрабатывается и сбрасывается в ModEntry.</summary>
        public bool SwitchBuildVariant { get; set; }
    }
}
