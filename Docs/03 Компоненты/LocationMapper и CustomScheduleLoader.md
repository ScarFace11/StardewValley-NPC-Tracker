---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/LocationMapper.cs, NpcTrackerMod/Scheduling/CustomScheduleLoader.cs
aliases:
  - LocationMapper
  - CustomScheduleLoader
updated: 2026-11-11
status: watch
---

# LocationMapper и CustomScheduleLoader

## LocationMapper

Хранит таблицу переходов между локациями и по координате говорит, куда ведёт варп.

```csharp
public Dictionary<string, List<(Point Tile, string Target)>> TeleportCoords;
```

Дополнительно строится `_teleportByTile` — индекс `(локация, тайл) → цель`, поэтому `GetDestination` не перебирает список варпов на каждом разрыве маршрута.

| Метод | Описание |
| --- | --- |
| `BuildFromGame()` | обходит `Game1.locations`, собирает `warps` и `doors.Pairs`, увеличивает `Version`; варпы отбирает чистый `Core/WarpEdges.Collect` (`null`-элемент и пустой `TargetName` от битого мода пропускаются), как и в `ComputeSignature`; поведение отбора закреплено `WarpEdgesTests` |
| `RefreshIfChanged()` | сравнивает подпись локаций/варпов/дверей; при изменении пересобирает граф и сбрасывает кеш достижимости |
| `Version` | поколение графа; показывается в легенде debug-режима и меняется при пересборке |
| `GetDestination(fromLocation, Point position)` | O(1) по индексу `(локация, тайл)` → имя целевой локации, иначе `null` |
| `CanReach(start, end)` | BFS по уже собранному `TeleportCoords` без вызова pathfind и `Game1.getLocationFromName`; учитывает `WarpPathfindingCache.OverrideTargetNames`/`IgnoreLocationNames` (статический кэш игры из `StardewValley.Pathfinding`, не SpaceCore) и отсекает сгенерированные шахты и вулкан |
| `ClearReachabilityCache()` | сбрасывает кеш `CanReach` перед дневным/вариантным построением и при `QueueRoutesForNeededNpcs` (warp, смена режима, выбор NPC) |

Вызывается из `ModEntry.OnDayStarted` при `!_state.LocationSet`, после чего `LocationSet = true`; в остальные дни и перед `QueueRoutesForNeededNpcs` вызывается `RefreshIfChanged()`, поэтому новый варп или дверь не оставляют старый граф.

> [!note] Почему без логов при промахе
> Отсутствие варпа в точке разрыва — нормальная ситуация (разрыв смежности не обязан быть переходом). Раньше здесь был спам в лог; сейчас молча возвращается `null` (см. историю коммитов: «Remove spammy 'Warp not found' debug log»).

> [!warning] Только точное совпадение
> Если мод или игра сдвигают точку входа, `GetDestination` вернёт `null` и сегмент останется в старой локации. Диагностика — dev-сборка: `F8` или `DebugKey` (`Z`) включает граф варпов и печатает все `warps` и `doors` текущей локации.

> `WarpPathfindingCache` — часть Stardew Valley 1.6, SpaceCore для неё не требуется; обращения к её словарям защищены проверкой на `null`.

> [!note] Зачем `CanReach`
> `ScheduleProcessor` проверяет достижимость до каждого `pathfindToNextScheduleLocation`. Если локация исключена из планировщика или недостижима по графу варпов, слот пропускается: SpaceCore не получает запрос и не пишет WARN `blacklisted from pathing` / `could not find route`.

## CustomScheduleLoader

Отвечает **только за I/O и парсинг** расписаний из JSON сторонних модов (формат Content Patcher). Маршруты не строит — регистрирует данные в `ScheduleProcessor`.

### Поля

| Поле | Назначение |
| --- | --- |
| `_rawPaths` | `NPC → ключ расписания → список строк` |
| `NpcModNames` | `NPC → имя мода` (из `manifest.json`) |
| `NpcModIds` | `NPC → UniqueID` мода; ключ необязательного алиаса `source.<mod_id>` |
| `_currentNpcName`, `_currentModName`, `_currentModId` | контекст текущего файла |

### Методы

| Метод | Описание |
| --- | --- |
| `LoadAll()` | вызывается в `Entry`; берёт `Path.GetDirectoryName(Helper.DirectoryPath)` = папка `Mods`, обходит все подпапки, ищет каталог `Schedules` (рекурсивно) |
| `TransferToProcessor(today)` | каждый `DayStarted`: канонизирует имена NPC по `GameNpcs` (регистр), выбирает по одному патчу на ключ под сегодняшние `When`-условия (при равном вердикте — последний в файле), регистрирует их и возвращает работы по глобальным маршрутам для очереди [[ModEntry]] |
| `LoadFile(path)` | `JsonUtils.RemoveComments` → `JObject` → `GetNpcNameFromTarget`/`GetNpcNameFromPath` → `Changes` или плоские записи |
| `ProcessChanges(token, path)` | обходит массив `Changes`, берёт `Entries` только у целей `Characters/Schedules/<NPC>`; строки, диалоги и картинки пропускаются |
| `AddScheduleEntries(entries, ...)` | добавляет ключ → значение, пропуская CP-токены |
| `_registry.AddScheduleIssue(...)` | сохраняет причину для строки NPC: `NpcNotFound`, `TokenSkipped`, `ConditionUnverified`, `ConditionFalse`, `SourceSkipped` |
| `GetNpcNameFromTarget(change)` | имя из `Target` только для `Characters/Schedules/<NPC>`; `Strings/schedules/...`, `Data/Characters` и портреты не считаются расписанием |
| `GetModDisplayName(folder)` | `Name` из `manifest.json` мода, иначе имя папки |
| `GetModId(folder)` | `UniqueID` из `manifest.json`, иначе имя папки; названия модов не переводятся автоматически |
| `FindSchedulesFolder(root)` | первая папка с именем `Schedules` |

### Ограничения загрузчика

| Ситуация | Поведение | Почему |
| --- | --- | --- |
| `When`-условие в патче | вычисляется на текущий день через `ScheduleWhenEvaluator` | сезон, день, день недели, погода, `Gender`/`NPCGender`, `Spouse`, `HasSeenEvent` и `HasFlag` (включая `|contains`) конкретного NPC; остальные условия — `Unknown` |
| Зависимость от Content Patcher | не нужна | события и флаги читаются из `Game1.player`/`Game1.worldStateIDs`; CP API вызывается только если понадобятся произвольные токены |
| `{{Season}}`, `{{Day}}`, `{{DayOfWeek}}`, `{{Weather}}`, `{{Gender}}`/`{{NPCGender}}` | ключ/значение разворачивается из `ScheduleWhenContext`; `{{DayOfWeek}}` понимает только полные и короткие названия дней, остальные слова остаются неразрешёнными | `ScheduleTokenResolver` |
| `{{i18n:...}}`, `{{FromFile:...}}` и прочие токены | ключ/значение **пропускается**, NPC получает `TokenSkipped` | нет движка токенов и словаря переводов CP |
| Имя NPC в другом регистре | канонизируется при `TransferToProcessor` | иначе расписание молча терялось |
| NPC не найден в игре | запись пропускается с `LogLevel.Debug`, в реестр пишется `NpcNotFound` | не активный NPC |
| У NPC уже есть `npc.Schedule` | кастомные предупреждения не ставятся | дневной маршрут строит игра, а не загрузчик |
| Все ключи NPC пропущены по `When` | `ConditionFalse` ставится только если кастомное расписание действительно используется | это не ошибка источника: условия просто не выполнены сегодня |
| `Load` без `Entries` | патч пропускается без `SourceSkipped` | `Load` может быть пустой загрузкой ассета, а не поломкой расписания |

> [!important] `TransferToProcessor` — единственное место канонизации
> Все дальнейшие структуры (`NpcModNames`, `NpcModIds`, `_customSchedules`, `TotalNpcList`) должны использовать **игровое** имя, иначе вкладка NPC и источник мода не найдутся по ключу.

### Поток

```mermaid
flowchart LR
    A["Mods/*/**/Schedules/*.json"] --> B["LoadFile<br/>RemoveComments"]
    B --> C["ProcessChanges / Entries"]
    C --> D["_rawPaths + NpcModNames + NpcModIds"]
    D --> E["TransferToProcessor"]
    E --> F["RegisterCustomSchedule"]
    E --> G["BuildGlobalRoute"]
```

Подробнее о формате файлов: [[Расписания сторонних модов]].

## Как работает граф варпов

`LocationMapper.BuildFromGame()` один раз обходит `Game1.locations` и строит ориентированный граф: узел — имя локации, рёбра — `location.warps` и `location.doors`. Для каждого ребра хранится точный тайл входа и имя целевой локации; отдельный индекс `(локация, тайл) → цель` нужен, чтобы находить переход по разрыву маршрута без перебора всех варпов.

`CanReach(start, end)` и `LocationPath.ShortestPath` идут по этому графу BFS. `WarpPathfindingCache` подменяет имена переходов, а сгенерированные шахты и вулкан отбрасываются, поэтому граф описывает только стабильные локации. Двери считаются такими же рёбрами, как варпы; если мод сдвинул точку входа, `GetDestination` вернёт `null`, и маршрут получит разрыв.

## Связанные заметки

- [[Расписания сторонних модов]]
- [[ScheduleProcessor]]
- [[Парсинг расписаний]]
- [[Построение маршрутов]]
