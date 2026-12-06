---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/ScheduleProcessor.cs, NpcTrackerMod/Scheduling/ScheduleProcessor.GlobalRoute.cs, NpcTrackerMod/Scheduling/ScheduleProcessor.TimedRoute.cs
aliases:
  - ScheduleProcessor
  - Построитель маршрутов
updated: 2026-11-11
status: refactor
---

# ScheduleProcessor

Самый большой и самый ответственный компонент: превращает расписание NPC в тайлы. `partial` из трёх файлов:

| Файл | Содержимое |
| --- | --- |
| `ScheduleProcessor.cs` | дневные и вариантные маршруты, разбор сегментов |
| `ScheduleProcessor.GlobalRoute.cs` | `BuildGlobalRoute`, `BuildGlobalRouteEntry`, `BuildGlobalRouteCore`, регистрация и очистка кастомных расписаний |
| `ScheduleProcessor.TimedRoute.cs` | `BuildTimedRoute` и общий `WalkScheduleSlots` — один обход слотов для дневного, глобального и вариантного маршрутов |

## Зависимости

```csharp
IMonitor _monitor;
NpcPathStore _store;
NpcRegistry _registry;
LocationMapper _mapper;
Dictionary<string, Dictionary<string, List<string>>> _customSchedules;
```

## Публичный API

| Метод | Когда вызывается | Что делает |
| --- | --- | --- |
| `BuildDayRoutes(NPC)` | `DayStarted` (каждый день) | дневной маршрут из `npc.Schedule`; при пустом — кастомные расписания или `rawData` |
| `BuildGlobalRoute(NPC, name, customPath, customPathKey)` | раз за сессию, плюс для каждого кастомного пути | маршрут по **всем** ключам сырого расписания |
| `BuildVariantTimedRoute(NPC, variantKey)` | выбор варианта в списке маршрутов | тайминговый маршрут одного варианта |
| `BuildTimedRoute(NPC, key, raw)` | дневной fallback и кастомные пути | разбирает одну строку расписания и пишет `TimedDayPaths`/`DayPaths` |
| `RegisterCustomSchedule(npc, key, rawValue)` | `CustomScheduleLoader.TransferToProcessor` | накапливает расписания модов |
| `FilterRouteByLocation(start, Stack<Point>, ref lastLocation)` | внутри построения | адаптер над `RouteSegmenter.Split`: пишет разрывы в `NpcPathStore` и двигает `lastLocation` |

## BuildDayRoutes — три источника

```mermaid
flowchart TD
    A["BuildDayRoutes(npc)"] --> B{"npc.Schedule непуст?"}
    B -- да --> C["foreach entry:<br/>FilterRouteByLocation(entry.Value.route)"]
    B -- нет --> D{"есть кастомное расписание?"}
    D -- да --> E["BuildDayRoutesFromCustom"]
    D -- нет --> F["BuildDayRoutesFromRawData"]
    C --> G["TotalNpcList.Add + TimedDayPaths + ActiveScheduleKeys + PopulateVariantKeys + AddPath(DayPaths)"]
    E --> H["активный ключ через GetActiveKeyFromKeys<br/>→ BuildTimedRoute по активным путям"]
    F --> I["active key + GOTO → BuildTimedRoute → TimedDayPaths"]
    G --> J{"totalPath пуст?"}
```

> [!note] Почему `npc.Schedule` может быть пустым
> Content Patcher применяет патчи расписаний **после** `DayStarted`. У модовых NPC `npc.Schedule` пуст, а `getMasterScheduleRawData()` тоже может быть пуст — тогда единственный источник это JSON мода, собранный [[LocationMapper и CustomScheduleLoader|CustomScheduleLoader]] заранее.

Если `totalPath` пуст, `BuildDayRoutes` откатывается на `BuildGlobalRoute`; для кастомного и rawData-пути действует тот же fallback.

## BuildGlobalRoute

- берёт **все** записи `rawData` (не только активный вариант) — так работает режим «Global route»;
- разрешает `GOTO` с ограничением в 10 редиректов;
- для каждой записи вызывает `ProcessMasterScheduleEntry`, передавая `endLocationName` **по ref** — состояние прохода не хранится в полях, поэтому исключение не портит следующий ключ;
- ошибки логируются и не прерывают обход.

## WalkScheduleSlots — общий обход слотов

`ProcessMasterScheduleEntry`, `BuildTimedRoute` и `BuildVariantTimedRoute` больше не содержат собственных копий цикла: общий разбор слота, `bed`, проверка `CanReach`, pathfind и `FilterRouteByLocation` живут в `WalkScheduleSlots`. Отличаются только параметры:

| Вызов | Что делает с найденными сегментами |
| --- | --- |
| `ProcessMasterScheduleEntry` | `MergeSegments(totalPath)`, без таймингов и без записи breaks |
| `BuildTimedRoute` | `MergeSegments` + `TimedDayPaths` + `TimedDaySteps` |
| `BuildVariantTimedRoute` | `VariantTimedPaths` + `VariantTimedSteps`, без pathfind для `bed` |

Состояние прохода (`lastLocation`, `npcX/npcY`) остаётся локальным для вызова; у глобального маршрута конечная локация всё так же передаётся в следующий ключ через `endLocationName`.

## ProcessMasterScheduleEntry — глобальный маршрут

```text
startLocName = endLocationName ?? npc.currentLocation.Name
WalkScheduleSlots(startLocName, onPath: MergeSegments(totalPath), out endLocationName)
```

> [!warning] Слот `bed`
> `defaultPosition` — `protected` поле `Character`, снаружи недоступно. Вместо него берётся первый warp домашней локации (или `(1,1)`), а исключение pathfind'а ловится и логируется.

## FilterRouteByLocation — эвристика перехода между локациями

```csharp
bool adjacent = Math.Abs(pt.X - prevCoord.X) <= 1 && Math.Abs(pt.Y - prevCoord.Y) <= 1;
```

| Ситуация | Что делает |
| --- | --- |
| Соседние тайлы | добавляет в текущий сегмент |
| Разрыв > 1 тайла | закрывает сегмент, спрашивает `LocationMapper.GetDestination(lastLocation, prevCoord)` и переключает локацию |

Возвращает `Dictionary<Location, HashSet<TilePoint>>`. `lastLocationName` передаётся по ref: метод читает его как стартовую локацию и обновляет при каждом обнаруженном варпе.

> [!important] Отсутствие варпа — норма
> Если `GetDestination` вернул `null`, локация не меняется и запись не логируется: разрыв смежности не обязательно означает переход.

## BuildVariantTimedRoute

1. Если непустой вариант уже построен — выход (защита от повторных кликов); пустой результат не кэшируется и перестраивается при повторе.
2. Значение ищется в `rawData`, затем в `_customSchedules` (последняя зарегистрированная версия).
3. `GOTO` разрешается до 10 раз.
4. Слоты разбираются так же, как в дневном маршруте (включая `bed` и анимации).
5. Разрешённая строка без `GOTO` сохраняется в `VariantRawSchedules[npc][key]` до pathfinding — инспектору нужна цель каждого слота, а не только тайлы.
6. Непустой результат пишется в `VariantTimedPaths[npc][key]`; пустой удаляет старый ключ и старые шаги.

> [!note] Для варианта `bed` только меняет позицию
> Pathfinding до дома не строится — считается, что возвращение домой не нужно отображать; обновляются `lastLocation`/`npcX`/`npcY`.

## Вспомогательное

| Метод | Назначение |
| --- | --- |
| `PopulateVariantKeys(npc)` | заполняет `NpcVariantKeys` из `rawData` или кастомных расписаний, сортирует |
| `IsAnimationLocation(name)` | `a` + только цифры (`a1000`, `a1200`) — SpaceCore-анимация |
| `FindNpcByName(name)` | `NpcRegistry.FindNpc` — O(1) по индексу имён без учёта регистра |
| `BuildDayRoutesFromRawData(npc)` | активный ключ + `GOTO` → `BuildTimedRoute` |
| `AppendSegment(...)` | merge сегмента в результат |
| `TryGetVariantValue(...)` | значение варианта из `rawData` / кастомных |

## Ограничения компонента

`ScheduleProcessor` уже смешивает: парсинг слотов, pathfinding, обработку локаций, разрешение вариантов и запись в storage. При добавлении новой логики сначала проверьте, действительно ли это «построение маршрута», и не пора ли выделить отдельный компонент. См. [[Известные ограничения]] и [[Соглашения кода]].

## Связанные заметки

- [[Построение маршрутов]]
- [[Расписания и варианты]]
- [[NpcPathStore]]
- [[LocationMapper и CustomScheduleLoader]]
