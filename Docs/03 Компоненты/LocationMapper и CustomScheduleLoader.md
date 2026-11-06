---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/LocationMapper.cs, NpcTrackerMod/Scheduling/CustomScheduleLoader.cs
aliases:
  - LocationMapper
  - CustomScheduleLoader
updated: 2026-11-06
status: watch
---

# LocationMapper и CustomScheduleLoader

## LocationMapper

Хранит таблицу переходов между локациями и по координате говорит, куда ведёт варп.

```csharp
public Dictionary<string, List<(Point Tile, string Target)>> TeleportCoords;
```

| Метод | Описание |
| --- | --- |
| `BuildFromGame()` | один раз за сессию обходит `Game1.locations`, собирает `warps` и `doors.Pairs` |
| `GetDestination(fromLocation, Point position)` | точное совпадение тайла → имя целевой локации, иначе `null` |

Вызывается из `ModEntry.OnDayStarted` при `!_state.LocationSet`, после чего `LocationSet = true`.

> [!note] Почему без логов при промахе
> Отсутствие варпа в точке разрыва — нормальная ситуация (разрыв смежности не обязан быть переходом). Раньше здесь был спам в лог; сейчас молча возвращается `null` (см. историю коммитов: «Remove spammy 'Warp not found' debug log»).

> [!warning] Только точное совпадение
> Если мод или игра сдвигают точку входа, `GetDestination` вернёт `null` и сегмент останется в старой локации. Диагностика — клавиша `DebugKey` (`Z`), она печатает все `warps` и `doors` текущей локации.

## CustomScheduleLoader

Отвечает **только за I/O и парсинг** расписаний из JSON сторонних модов (формат Content Patcher). Маршруты не строит — регистрирует данные в `ScheduleProcessor`.

### Поля

| Поле | Назначение |
| --- | --- |
| `_rawPaths` | `NPC → ключ расписания → список строк` |
| `NpcModNames` | `NPC → имя мода` (из `manifest.json`) |
| `_currentNpcName`, `_currentModName` | контекст текущего файла |

### Методы

| Метод | Описание |
| --- | --- |
| `LoadAll()` | вызывается в `Entry`; берёт `Path.GetDirectoryName(Helper.DirectoryPath)` = папка `Mods`, обходит все подпапки, ищет каталог `Schedules` (рекурсивно) |
| `TransferToProcessor(today)` | каждый `DayStarted`: канонизирует имена NPC по `GameNpcs` (регистр), выбирает по одному патчу на ключ под сегодняшние `When`-условия, регистрирует их и возвращает работы по глобальным маршрутам для очереди [[ModEntry]] |
| `LoadFile(path)` | `JsonUtils.RemoveComments` → `JObject` → `ExtractNpcName` → `Changes` или плоские записи |
| `ProcessChanges(token, path)` | обходит массив `Changes`, берёт `Entries` |
| `AddScheduleEntries(entries, ...)` | добавляет ключ → значение, пропуская CP-токены |
| `ExtractNpcName(root, path)` | последний сегмент `Target` (`Characters/Abigail` → `Abigail`) или имя файла/папки |
| `GetModDisplayName(folder)` | `Name` из `manifest.json` мода, иначе имя папки |
| `FindSchedulesFolder(root)` | первая папка с именем `Schedules` |

### Ограничения загрузчика

| Ситуация | Поведение | Почему |
| --- | --- | --- |
| `When`-условие в патче | вычисляется на текущий день через `ScheduleWhenEvaluator` | сезон, день, день недели, погода; остальные условия — `Unknown` |
| `{{Season}}`, `{{i18n:...}}`, `{{FromFile:...}}` | ключ/значение **пропускается** | нет движка токенов |
| `Entries` с i18n-токенами | патч пропускается целиком | нет словаря переводов CP |
| Имя NPC в другом регистре | канонизируется при `TransferToProcessor` | иначе расписание молча терялось |
| NPC не найден в игре | запись пропускается с `LogLevel.Debug` | не активный NPC |

> [!important] `TransferToProcessor` — единственное место канонизации
> Все дальнейшие структуры (`NpcModNames`, `_customSchedules`, `TotalNpcList`) должны использовать **игровое** имя, иначе вкладка NPC и источник мода не найдутся по ключу.

### Поток

```mermaid
flowchart LR
    A["Mods/*/**/Schedules/*.json"] --> B["LoadFile<br/>RemoveComments"]
    B --> C["ProcessChanges / Entries"]
    C --> D["_rawPaths + NpcModNames"]
    D --> E["TransferToProcessor"]
    E --> F["RegisterCustomSchedule"]
    E --> G["BuildGlobalRoute"]
```

Подробнее о формате файлов: [[Расписания сторонних модов]].

## Связанные заметки

- [[Расписания сторонних модов]]
- [[ScheduleProcessor]]
- [[Парсинг расписаний]]
- [[Построение маршрутов]]
