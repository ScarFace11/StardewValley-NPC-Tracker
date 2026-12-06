---
tags:
  - npctracker/refactoring
  - npctracker/ui
type: refactoring
file: NpcTrackerMod/Tracking/NpcListQuery.cs
aliases:
  - NpcListQuery
  - Список NPC
updated: 2026-11-12
---

# Список NPC — NpcListQuery

**Новый файл:** `NpcTrackerMod/Tracking/NpcListQuery.cs`
**Тесты:** `NpcTrackerMod.Tests/NpcListQueryTests.cs` (13)
**Затронут:** `NpcTrackerMod/UI/NpcTableModel.cs`; исторически — `NpcTrackerMod/UI/TrackingMenu.NpcTab.cs`

## Что было

В `TrackingMenu.NpcTab` фильтрация, поиск и сортировка были перемешаны с UI-состоянием и читали `Game1`, `_registry` и `_npcInfoCache` прямо в LINQ-конвейере:

```csharp
private bool MatchesSearch(string name, string query)      // имя + мод + сырая и читаемая локация
private IEnumerable<string> SortNpcs(IEnumerable<string> source)   // 0 имя / 1 статус / 2 локация
private int StatusRank(string name)                        // 0..3 из _npcInfoCache
private string LocationKey(string name)                    // «~» для неизвестной локации
```

`RebuildNpcFilter` собирал `all` из `_registry.TotalNpcList` четырьмя `Where`, потом сортировал. Ни одну из этих четырёх функций нельзя было вызвать в тестах: для них нужен SMAPI-контекст.

## Что стало

`NpcListQuery` — статический класс без XNA/SMAPI:

```csharp
public readonly struct NpcRow
{
    public NpcRow(string name, string modSource, string rawLocation,
                  string displayLocation, int statusRank, string sortLocation);
    public string Name { get; }
    public string ModSource { get; }
    public string RawLocation { get; }
    public string DisplayLocation { get; }
    public int    StatusRank { get; }
    public string SortLocation { get; }
}

// Все слова запроса (пробел/табуляция) должны найтись по любому из полей.
public static bool      Matches(NpcRow row, string query);
public static List<NpcRow> FilterAndSort(
    IEnumerable<NpcRow> rows, string query, string modFilter,
    string availableLocation, int sortMode);
```

Семантика сохранена один в один:

| Правило | Поведение |
| --- | --- |
| Поиск | подстрока без учёта регистра по имени, моду, внутреннему и читаемому имени локации |
| Фильтр мода | строгое сравнение с `ModSource`; строка без источника отбрасывается |
| «В этой локации» | сравнение `RawLocation` с текущей локацией; пустая/`null` локация отключает фильтр |
| Сортировка 0 | `string.CompareOrdinal` по имени |
| Сортировка 1 | ранг статуса, затем имя |
| Сортировка 2 | `SortLocation`, затем имя; у неизвестной локации ключ `"~"`, который в ordinal-порядке идёт раньше кириллицы |

## Что изменилось в вызывающем коде

> [!note] Актуальный вызывающий код
> После выделения `NpcTableModel` вызов находится в `NpcTableModel.Rebuild()`, а построение строк — в `NpcTableModel.BuildRows()`. Фрагмент ниже показывает исторический шаг, когда вызов ещё жил в `TrackingMenu.NpcTab`.

`TrackingMenu.NpcTab.RebuildNpcFilter` стал короче: вместо четырёх `Where` и `SortNpcs` —

```csharp
var rows = NpcListQuery.FilterAndSort(
    BuildNpcRows(),
    _npcSearch?.Trim() ?? string.Empty,
    _npcModFilter,
    _availableOnly ? Game1.currentLocation?.Name : null,
    _npcSortMode);

_filteredNpcs = rows.Select(r => r.Name).ToList();
```

Новый `BuildNpcRows()` остался в меню (он читает кеши и `DisplayLocationName`), `RankOfStatus(NpcStatus)` заменил `StatusRank` и живёт рядом с ним. Удалены `MatchesSearch`, `SortNpcs`, `LocationKey`.

## Тесты

`NpcListQueryTests` покрывает: пустой запрос, поиск по имени/моду/сырой и читаемой локации, фильтр мода (включая NPC без источника), фильтр локации и его отключение при пустом значении, три режима сортировки, `null`-коллекцию.

## Что не изменилось

Сборка кешей переехала в `NpcTableModel`: `BuildNpcInfoCache()` и `BuildPortraitCache()` по-прежнему зависят от `Game1`, `NPC` и текстур, но вызываются из `Rebuild()`, а не из UI-класса.
