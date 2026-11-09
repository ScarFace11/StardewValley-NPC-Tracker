---
tags:
  - npctracker/architecture
  - npctracker/lifecycle
type: architecture
aliases:
  - Lifecycle
  - Жизненный цикл
updated: 2026-11-06
---

# Жизненный цикл SMAPI

Все подписки сосредоточены в [[ModEntry]]. Ниже — что реально происходит на каждом событии.

## Старт мода

```mermaid
sequenceDiagram
    participant SMAPI
    participant ME as ModEntry.Entry
    participant CL as CustomScheduleLoader
    participant GL as OnGameLaunched
    SMAPI->>ME: Entry(helper)
    ME->>ME: ReadConfig<ModConfig>()
    ME->>ME: new ModState / NpcPathStore
    ME->>ME: new LocationMapper / NpcRegistry
    ME->>ME: new ScheduleProcessor / CustomScheduleLoader
    ME->>SMAPI: подписка GameLaunched, SaveLoaded, DayStarted, DayEnding, UpdateTicked
    ME->>CL: LoadAll()  (сканирование Mods/*/Schedules/*.json)
    SMAPI->>GL: GameLaunched
    GL->>GL: TileRenderer(GraphicsDevice) + Alpha
    GL->>GL: RouteRenderer / TooltipRenderer / NpcTracker / RouteSync
    GL->>SMAPI: подписка ButtonPressed, RenderedWorld, Warped, ModMessageReceived, PeerConnected
```

> [!note] Почему расписания модов грузятся в `Entry`
> `LoadAll()` — это только I/O и парсинг JSON. Он должен успеть до первого `DayStarted`, иначе первый день останется без кастомных маршрутов. Игровых объектов он не трогает.

## Загрузка сохранения — `SaveLoaded`

```text
_globalRoutesBuilt = false
_dayActive = false
_state.LocationSet = false
_state.SelectedVariantKey = null
_state.SwitchBuildVariant = false
_state.SwitchGetNpcPath = true
_state.NpcPreviousPositions.Clear()
RouteSync.OnDayEnding()
NpcPathStore.ClearAll()          → включая GlobalPaths
NpcRegistry.ClearDay()
TileRenderer.Clear() + NpcPositionColors.Clear()
```

Нужно потому, что часть данных строится «раз за сессию»: `GlobalPaths` и таблица варпов. При загрузке другого сохранения в той же сессии они описывали бы прежний мир. `SaveLoaded` приходит **до** `DayStarted`, поэтому `StartRouteBuild()` затем построит глобальные маршруты заново.

> [!note] Почему не `ClearDay()`
> `SaveLoaded` чистит и глобальные маршруты (`ClearAll()`), и дневные (`ClearDay()`). `DayStarted` следом вызывает `ClearDay()` ещё раз — это безопасно и идемпотентно.

## Начало дня — `DayStarted`

```mermaid
flowchart TD
    A["DayStarted"] --> B{"Context.IsWorldReady?"}
    B -- нет --> Z["выход"]
    B -- да --> C["ClearDay()"]
    C --> D["_dayActive = true"]
    D --> E{"LocationSet?"}
    E -- нет --> F["LocationMapper.BuildFromGame()"]
    E -- да --> G
    F --> G["NpcRegistry.RefreshGameNpcs()"]
    G --> H{"RouteSync.ShouldSkipLocalBuild?"}
    H -- "фарм-хэнд" --> I["WaitForHostRoutes(fallback)"]
    I --> J{"снимок уже пришёл?"}
    J -- да --> K["ApplySnapshot()"]
    J -- нет --> L["ожидание 300 тиков"]
    L --> M["fallback: StartRouteBuild + refresh"]
    H -- "хост / одиночная игра" --> N["StartRouteBuild()"]
    N --> O["RouteSync.BroadcastDayRoutes()"]
```

`ClearDay()` (в `ModEntry`) делает:

1. `_tileRenderer.Clear()` и очистка `NpcPositionColors`;
2. `_state.NpcPreviousPositions.Clear()`, сброс `SwitchGetNpcPath`, `NpcCount = 0`;
3. сброс выбранного варианта: `SelectedVariantKey = null`, `SwitchBuildVariant = false`;
4. `_registry.ClearDay()` — списки NPC, выбор, `NpcVariantKeys`;
5. `_pathStore.ClearDay()` — дневные маршруты и кэши шагов.

`StartRouteBuild(onCompleted)` — только ставит работу в очередь, сам ничего не считает:

```text
CustomScheduleLoader.TransferToProcessor(ScheduleWhenContext.FromGame())
сброс глобальных путей NPC, у которых сменились When-условия
QueueRoutesForNeededNpcs()              // текущая локация, выбранные, режимы
ProcessRouteBuildQueue()                // по 2 мс за тик, кадр не блокируется
CompleteRouteBuild()                    // onCompleted → BroadcastDayRoutes
    QueueAllDayRoutes()                 // остальные NPC дня
    QueueAllGlobalRoutes()              // весь файл расписания (GlobalPaths), только если ещё не собран
```

`GlobalPaths` живут до загрузки сохранения: смена дня их не трогает, `_globalRoutesQueued` в `ClearDay` больше не чистится. Пересборка в новый день идёт только для NPC из `_lastTransfer.ChangedNpcs` — у них сменились разрешённые `When`-условия, старые глобальные пути удаляются и строятся заново.

> [!note] Порядок фаз важен
> Сначала — то, что видно сейчас; снапшот хоста уходит до предзагрузки; остальные дневные маршруты идут до глобальных, чтобы «все локации» открылись раньше режима «весь файл». Все три фазы используют одну очередь и один бюджет, поэтому суммарная работа та же, что при старом построении по нажатию, только начинается раньше.
>
> Раньше глобальные маршруты строились «раз за сессию» флагом `_globalRoutesBuilt`; флаг удалён вместе с этим поведением.

## Конец дня — `DayEnding`

```text
_dayActive = false
RouteSync.OnDayEnding()   → отменяет ожидание снимка и fallback
```

## Апдейт — `UpdateTicked`

```mermaid
flowchart TD
    A["UpdateTicked"] --> B{"_dayActive?"}
    B -- нет --> Z["выход"]
    B -- да --> C["RouteSync.Tick()  (fallback-таймер)"]
    C --> D{"SwitchBuildVariant?"}
    D -- да --> E["сброс флага → BuildSelectedVariantRoute()"]
    D -- нет --> F
    E --> F{"IsMultipleOf(60)?"}
    F -- нет --> Z
    F -- да --> G{"EnableDisplay && !SwitchGlobalNpcPath && !SwitchTargetLocations?"}
    G -- нет --> Z
    G -- да --> H{"изменилось число NPC в локации?"}
    H -- нет --> Z
    H -- да --> I["Clear тайлов + инвалидация кэша + RefreshCurrentNpcList"]
```

| Что | Частота | Почему так |
| --- | --- | --- |
| `RouteSync.Tick()` | каждый тик, только экран 0 | нужен точный таймаут fallback |
| `SwitchBuildVariant` | каждый тик | минимальная задержка после клика по чипу варианта |
| Проверка числа NPC | раз в 60 тиков (~1 с) | дешёвая эвристика изменения состава |

## Кадр — `RenderedWorld`

```text
if (!EnableDisplay) return
try:
    NpcTracker.DrawPaths(batch, camera)
    if (DisplayGrid) TileRenderer.DrawGrid(...)
    TooltipRenderer.Draw(batch)
catch (Exception ex) → Monitor.Log(Error)
```

> [!important] Ошибка отрисовки не должна ломать игру
> Весь блок обёрнут в `try/catch` с логированием — единственное место, где допустим «широкий» catch, потому что альтернатива — краш кадра.

Внутри `NpcTracker.DrawPaths`:

1. проверка кэша NPC (пересборка только при `SwitchGetNpcPath`, смене режима локаций или `_npcCacheDirty`);
2. для каждого NPC: `RouteRenderer.DrawRoute(npc)` + `DrawPositionTile(npc)`;
3. `TileRenderer.DrawAll(...)` — фактическая заливка тайлов;
4. `_state.SwitchGetNpcPath = false`.

## Смена локации — `Warped`

```text
if (currentLocation.Name == _state.PreviousLocationName) return
TileRenderer.Clear()
_state.PreviousLocationName = ...
SwitchGetNpcPath = true
NpcCount = characters.Count()
NpcTracker.InvalidateNpcCache()
RefreshCurrentNpcList(_state)
```

## Сплитскрин

- `ModEntry` держит `PerScreen<ScreenRuntime>`: у каждого экрана свои `ModState`, тайлы, маршруты, тултипы, кэш NPC и меню.
- Общие данные остаются одними на процесс: `NpcPathStore`, `NpcRegistry`, очередь маршрутов и `RouteSync`.
- Мировые события (`DayStarted`, `DayEnding`, `SaveLoaded`) и очередь построения обслуживает только экран 0; остальные сбрасывают свои флаги дня и не дублируют построение.
- `Warped`, `ButtonPressed`, `RenderedWorld` и `UpdateTicked` приходят на каждый экран и работают с его `Runtime`, поэтому выбор NPC и вкладки не перетекают между игроками.
- Ограничение: `ModConfig` общий, поэтому последняя вкладка и настройки сохраняются на всех экранах одинаково.

## Сеть — `ModMessageReceived` / `PeerConnected`

```text
ModMessageReceived → RouteSync.HandleModMessageReceived(e)
PeerConnected      → если хост и день активен: RouteSync.SendSnapshotToPeer(playerId)
```

Подробный протокол: [[Мультиплеер]].

## Ввод — `ButtonPressed`

1. Если поле поиска NPC в фокусе (`TrackingMenu.IsSearchFocused`):
   - `Escape`, `MouseLeft`, `MouseRight`, `Enter`, `Back` — пропускаются;
   - остальные клавиши **подавляются** (`Helper.Input.Suppress`), чтобы не открывались чат/инвентарь.
2. Если открыто любое меню или игрок не свободен — выход.
3. `MenuKey` → открыть [[TrackingMenu]].
4. `DebugKey` → `LogCurrentLocationWarps()`.
5. `SelectNpcKey` + `EnableDisplay` → если на тайле под курсором есть владельцы, открыть [[TileInspectMenu]].

## Связанные заметки

- [[ModEntry]]
- [[Архитектурный обзор]]
- [[Мультиплеер]]
- [[Производительность и кэши]]
