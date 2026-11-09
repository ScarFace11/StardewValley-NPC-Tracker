---
tags:
  - npctracker/component
  - npctracker/data
type: component
file: NpcTrackerMod/Core/NpcPathStore.cs
aliases:
  - NpcPathStore.cs
  - Хранилище маршрутов
updated: 2026-11-06
status: stable
---

# NpcPathStore

Чистое хранилище построенных маршрутов. Игровой логики нет — только данные и merge-операции. Не зависит от XNA благодаря [[TilePoint и утилиты Core|TilePoint]].

## Структуры данных

```csharp
// Дневные маршруты (только активное расписание сегодня)
Dictionary<string, Dictionary<string, HashSet<TilePoint>>> DayPaths;

// Глобальные маршруты (по всем вариантам, строятся раз за сессию)
Dictionary<string, Dictionary<string, HashSet<TilePoint>>> GlobalPaths;

// Дневные маршруты по времени
Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>> TimedDayPaths;

// Маршруты конкретных вариантов расписания
Dictionary<string, Dictionary<string, Dictionary<int, Dictionary<string, HashSet<TilePoint>>>>> VariantTimedPaths;

// Сырые строки вариантов без GOTO: цель каждого слота для инспектора
Dictionary<string, Dictionary<string, string>> VariantRawSchedules;

// Активный ключ расписания NPC ("spring_Mon", "marriage", "rain", ...)
Dictionary<string, string> ActiveScheduleKeys;
```

Все ключи первого уровня — **имя NPC** (как `npc.Name`, с сохранением регистра игры).

## Кэши

| Поле | Что кэширует | Инвалидация |
| --- | --- | --- |
| `_sortedStepKeyCache` | отсортированные временные ключи `TimedDayPaths` по NPC | `ClearDay()` / `ClearAll()` |
| `_variantStepKeyCache` | то же для `VariantTimedPaths` по NPC и варианту | `ClearDay()` / `ClearAll()` |

## Методы

| Метод | Описание |
| --- | --- |
| `AddPath(npc, target, route)` | сливает `route` в `target` (обычно `DayPaths`/`GlobalPaths`) через `UnionWith` |
| `MergeSegments(target, source)` | статический merge двух `Location → HashSet<TilePoint>` |
| `ClearDay()` | очищает дневные данные, `VariantRawSchedules` и кэши; **`GlobalPaths` не трогает** |
| `ClearAll()` | очищает всё, включая глобальные маршруты |
| `GetStepKeys(npcName)` | отсортированный список времён дневного маршрута (кэшируется) |
| `GetVariantStepKeys(npcName, variantKey)` | то же для варианта |
| `SetVariantRawSchedule(npcName, variantKey, raw)` | сохраняет разрешённую строку варианта для карточки инспектора |

> [!important] `ClearDay` не чистит `GlobalPaths`
> Это критично для мультиплеера: ежедневный снимок не содержит глобальных путей, и фарм-хэнд должен сохранить полученные ранее. См. [[RouteSnapshot]].
> Полный сброс (`ClearAll`) вызывается из `ModEntry.OnSaveLoaded` при загрузке другого сохранения.

## Пример использования

```csharp
// построение (ScheduleProcessor)
_registry.TotalNpcList.Add(npc.Name);
_store.TimedDayPaths[npc.Name] = timedPath;
_store.SetVariantRawSchedule(npc.Name, variantKey, resolvedRaw);
_store.ActiveScheduleKeys[npc.Name] = activeKey;
_store.AddPath(npc, _store.DayPaths, totalPath);

// чтение (RouteRenderer)
_store.DayPaths.TryGetValue(npc.Name, out var byLocation);
byLocation.TryGetValue(Game1.currentLocation.Name, out var tiles);
```

## Границы ответственности

Хранит и сливает. **Не** делает:

- pathfinding;
- выбор активного расписания;
- сериализацию (это [[RouteSnapshot]]);
- отрисовку;
- UI-запросы вроде «дай тайлы для таймлайна» (только ключи шагов).

## Замечания по коду

- Возвращаемые кэшированные `List<int>` нельзя изменять вызывающему коду: это общие объекты.
- Мёртвое поле `EmptyKeys` удалено в 1.2.0; методы возвращают `new List<int>()` в ветках «нет данных».

## Связанные заметки

- [[ScheduleProcessor]]
- [[RouteSnapshot]]
- [[RouteRenderer]]
- [[Построение маршрутов]]
