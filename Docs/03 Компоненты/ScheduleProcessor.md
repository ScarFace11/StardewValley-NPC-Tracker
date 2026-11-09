---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/ScheduleProcessor.cs, NpcTrackerMod/Scheduling/ScheduleProcessor.TimedRoute.cs
aliases:
  - ScheduleProcessor
  - Построитель маршрутов
updated: 2026-11-06
status: refactor
---

# ScheduleProcessor

Самый большой и самый ответственный компонент: превращает расписание NPC в тайлы. `partial` из двух файлов:

| Файл | Содержимое |
| --- | --- |
| `ScheduleProcessor.cs` | дневные/глобальные/вариантные маршруты, разбор сегментов |
| `ScheduleProcessor.TimedRoute.cs` | `BuildTimedRoute` — построение из одной строки кастомного расписания |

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
| `BuildVariantTimedRoute(NPC, variantKey)` | клик по чипу варианта | тайминговый маршрут одного варианта |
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
    F --> I["BuildMasterSchedule → парсинг слотов → TimedDayPaths"]
    G --> J{"totalPath пуст?"}
```

> [!note] Почему `npc.Schedule` может быть пустым
> Content Patcher применяет патчи расписаний **после** `DayStarted`. У модовых NPC `npc.Schedule` пуст, а `getMasterScheduleRawData()` тоже может быть пуст — тогда единственный источник это JSON мода, собранный [[LocationMapper и CustomScheduleLoader|CustomScheduleLoader]] заранее.

Если `totalPath` пуст, `BuildDayRoutes` откатывается на `BuildGlobalRoute`.

## BuildGlobalRoute

- берёт **все** записи `rawData` (не только активный вариант) — так работает режим «Global route»;
- разрешает `GOTO` с ограничением в 10 редиректов;
- для каждой записи вызывает `ProcessMasterScheduleEntry`, передавая `lastLocationName`/`endLocationName` **по ref** — состояние прохода не хранится в полях, поэтому исключение не портит следующий ключ;
- ошибки логируются и не прерывают обход.

## ProcessMasterScheduleEntry — сердце построения

```text
startLocName = endLocationName ?? npc.currentLocation.Name
lastLocation = startLocName; npcX/npcY = npc.TilePoint
foreach slot:
    skip  MAIL / friendship / GOTO / NO_SCHEDULE
    "TIME bed"     → дом = npc.DefaultMap, точка входа = первый warp дома
    parts <= 2     → skip
    Parse(...)     → time, location, x, y, facing, behavior, message
    IsAnimationLocation("a1000") → skip
    pathfindToNextScheduleLocation(...) → route
    FilterRouteByLocation(...) → MergeSegments(totalPath)
    lastLocation = location; npcX = x; npcY = y
endLocationName = lastLocation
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

1. Если вариант уже построен — выход (защита от повторных кликов); сырая строка к этому моменту уже сохранена.
2. Значение ищется в `rawData`, затем в `_customSchedules` (последняя зарегистрированная версия).
3. `GOTO` разрешается до 10 раз.
4. Слоты разбираются так же, как в дневном маршруте (включая `bed` и анимации).
5. Разрешённая строка без `GOTO` сохраняется в `VariantRawSchedules[npc][key]` до pathfinding — инспектору нужна цель каждого слота, а не только тайлы.
6. Результат пишется в `VariantTimedPaths[npc][key]`.

> [!note] Для варианта `bed` только меняет позицию
> Pathfinding до дома не строится — считается, что возвращение домой не нужно отображать; обновляются `lastLocation`/`npcX`/`npcY`.

## Вспомогательное

| Метод | Назначение |
| --- | --- |
| `PopulateVariantKeys(npc)` | заполняет `NpcVariantKeys` из `rawData` или кастомных расписаний, сортирует |
| `IsAnimationLocation(name)` | `a` + только цифры (`a1000`, `a1200`) — SpaceCore-анимация |
| `FindNpcByName(name)` | поиск по `GameNpcs` без учёта регистра |
| `BuildMasterSchedule(...)` | активное расписание + разрешение `GOTO` |
| `AppendSegment(...)` | merge сегмента в результат |
| `TryGetVariantValue(...)` | значение варианта из `rawData` / кастомных |

## Ограничения компонента

`ScheduleProcessor` уже смешивает: парсинг слотов, pathfinding, обработку локаций, разрешение вариантов и запись в storage. При добавлении новой логики сначала проверьте, действительно ли это «построение маршрута», и не пора ли выделить отдельный компонент. См. [[Известные ограничения]] и [[Соглашения кода]].

## Связанные заметки

- [[Построение маршрутов]]
- [[Расписания и варианты]]
- [[NpcPathStore]]
- [[LocationMapper и CustomScheduleLoader]]
