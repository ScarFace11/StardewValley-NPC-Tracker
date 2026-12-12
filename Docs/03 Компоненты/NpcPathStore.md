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

// Где кончается дневной шаг по проходу (для цели ухода)
Dictionary<string, Dictionary<int, string>> TimedDayDestinations;

// Активный ключ расписания NPC ("spring_Mon", "marriage", "rain", ...)
Dictionary<string, string> ActiveScheduleKeys;
```

Все ключи первого уровня — **имя NPC** (как `npc.Name`, с сохранением регистра игры).

## Поколение

`Revision` увеличивается при `AddPath`, `RemoveGlobalPath`, `SetVariantRawSchedule`, `ClearDay` и `ClearAll`. Открытый инспектор тайла сравнивает его в `Draw` и пересобирает карточки без закрытия меню; `ClearDay` во время открытого меню тоже даёт обновление.

## Кэши

| Поле | Что кэширует | Инвалидация |
| --- | --- | --- |
| `_sortedStepKeyCache` | отсортированные временные ключи `TimedDayPaths` по NPC | `InvalidateStepKeys()` после записи, `ClearDay()` / `ClearAll()` |
| `_variantStepKeyCache` | то же для `VariantTimedPaths` по NPC и варианту | `InvalidateVariantStepKeys()` после записи, `ClearDay()` / `ClearAll()` |

## Методы

| Метод | Описание |
| --- | --- |
| `AddPath(npcName, target, route)` | сливает `route` в `target` (обычно `DayPaths`/`GlobalPaths`) через `UnionWith`; принимает имя строкой |
| `MergeSegments(target, source)` | статический merge двух `Location → HashSet<TilePoint>` |
| `SetDayDestination(npcName, time, location)` | запоминает конец шага в `TimedDayDestinations`: карта сегментов порядок локаций не хранит, поэтому при возврате в ту же локацию последний ключ словаря — не цель; `DepartureAlert.ArrivalLocation` берёт запись только если локация входит в сегменты шага, иначе падает в запасной путь |
| `ClearDay()` | очищает дневные данные, `VariantRawSchedules` и кэши; **`GlobalPaths` не трогает** |
| `ClearAll()` | очищает всё, включая глобальные маршруты |
| `InvalidateStepKeys(npcName)` | сбрасывает кэш времён после изменения `TimedDayPaths` |
| `InvalidateVariantStepKeys(npcName, variantKey)` | сбрасывает кэш времён конкретного варианта |
| `GetStepKeys(npcName)` | отсортированный список времён дневного маршрута (кэшируется) |
| `GetVariantStepKeys(npcName, variantKey)` | то же для варианта |
| `SetVariantRawSchedule(npcName, variantKey, raw)` | сохраняет разрешённую строку варианта для карточки инспектора |

> [!important] `ClearDay` не чистит `GlobalPaths`
> Это критично для мультиплеера: промежуточный снимок не содержит глобальных путей, и фарм-хэнд должен сохранить полученные ранее; полный снимок после предзагрузки заменяет их. См. [[RouteSnapshot]].
> Полный сброс (`ClearAll`) вызывается из `ModEntry.OnSaveLoaded` при загрузке другого сохранения.

## Пример использования

```csharp
// построение (ScheduleProcessor)
_registry.TotalNpcList.Add(npc.Name);
_store.TimedDayPaths[npc.Name] = timedPath;
_store.SetVariantRawSchedule(npc.Name, variantKey, resolvedRaw);
_store.ActiveScheduleKeys[npc.Name] = activeKey;
_store.AddPath(npc.Name, _store.DayPaths, totalPath);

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
