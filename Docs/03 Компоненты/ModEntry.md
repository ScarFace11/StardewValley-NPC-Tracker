---
tags:
  - npctracker/component
type: component
file: NpcTrackerMod/ModEntry.cs (+ .Events, .Update, .RouteBuild, .Screen)
aliases:
  - ModEntry.cs
  - Точка входа
updated: 2026-11-09
status: stable
---

# ModEntry

`NpcTrackerMod.ModEntry : Mod` — точка входа и **composition root**. Единственное место, где создаются сервисы и подписываются события SMAPI.

## Файлы

Класс — `partial`, разложен по ответственности ([[ModEntry — partial-файлы]]):

| Файл | Содержимое |
| --- | --- |
| `ModEntry.cs` | поля, `ScreenRuntime`, `Runtime`, `_state`/рендереры, `Entry` |
| `ModEntry.Events.cs` | `OnGameLaunched`, `OnDayStarted`, `OnDayEnding`, `OnSaveLoaded`, `OnModMessageReceived`, `OnPeerConnected`, `OnButtonPressed`, `OnRenderedStep`, `OnRenderedWorld`, `OnPlayerWarped` |
| `ModEntry.Update.cs` | `OnUpdateTicked`, `BuildSelectedVariantRoute` |
| `ModEntry.RouteBuild.cs` | `StartRouteBuild`, `QueueRoutesForNeededNpcs`, `QueueGlobalRoutes`, `SeedTrackedNpcList`, `ProcessRouteBuildQueue`, `CompleteRouteBuild`, `LogPerf` |
| `ModEntry.Screen.cs` | `OpenMenu`, `RefreshCurrentNpcList`, `ResetScreenState`, `RefreshAllScreens`, `LogCurrentLocationWarps`, `ToggleNpc`, `OpenInspectorNpcInMenu`, `PopulateModSources`, `ClearDay` |

## Поля

| Поле | Тип | Роль |
| --- | --- | --- |
| `_state` | `ModState` | runtime-состояние |
| `_pathStore` | `NpcPathStore` | маршруты |
| `_locationMapper` | `LocationMapper` | варпы |
| `_registry` | `NpcRegistry` | NPC |
| `_scheduleProcessor` | `ScheduleProcessor` | построение маршрутов |
| `_scheduleLoader` | `CustomScheduleLoader` | расписания модов |
| `_runtimes` | `PerScreen<ScreenRuntime>` | на каждый экран: `ModState`, `TileRenderer`, `RouteRenderer`, `TooltipRenderer`, `NpcTracker` |
| `_config` | `ModConfig` | настройки |
| `_routeSync` | `RouteSync` | мультиплеер |
| `_dayRoutesQueued`, `_globalRoutesQueued` | `HashSet<string>` | что уже поставлено в очередь; дневные чистятся в `ClearDay` и `OnDayEnding`, глобальные живут до `OnSaveLoaded` (смена дня их не сбрасывает) |
| `_dayActive` | `bool` | день активен |
| `_debugWarpGraph` | `bool` | включён отладочный граф варпов |
| `_departureAlertsShown` | `HashSet<string>` | уже показанные HUD-уведомления об уходе NPC |
| `_departureAlertLastAt` | `Dictionary<string, int>` | время последнего уведомления по экрану и NPC для cooldown |

Свойства `_state`, `_tileRenderer`, `_routeRenderer`, `_tooltipRenderer` и `_tracker` — сокращения к `Runtime` (экземпляру текущего экрана).

## Методы

| Метод | Что делает |
| --- | --- |
| `Entry(IModHelper)` | читает конфиг, создаёт Core/Scheduling, подписывает `GameLaunched`, `SaveLoaded`, `DayStarted`, `DayEnding`, `UpdateTicked`, вызывает `_scheduleLoader.LoadAll()` |
| `OnGameLaunched` | создаёт `RouteSync`; экранные рендереры — лениво в `Runtime` (нужен `GraphicsDevice`); подписывает `ButtonPressed`, `RenderedStep`, `RenderedWorld`, `Warped`, `ModMessageReceived`, `PeerConnected` |
| `OnDayStarted` | `ClearDay` → `LocationMapper` → `RefreshGameNpcs` → host/farmhand ветка; мир строит только экран 0, остальные сбрасывают свои флаги |
| `OnDayEnding` | `_dayActive = false`, очистка очереди и её флагов, `_dayRoutesQueued.Clear()`, `_routeSync.OnDayEnding()` |
| `OnSaveLoaded` | сбрасывает «сессионные» данные при загрузке сохранения: очередь построения, `_dayRoutesQueued`/`_globalRoutesQueued`, `LocationSet`, выбор NPC и route-step состояние, кэши рендера, `NpcPathStore.ClearAll()`, `NpcRegistry.ClearDay()`, `LocationTravel.ClearCache()` |
| `OnUpdateTicked` | `RouteSync.Tick()` и очередь маршрутов — только на экране 0; режимы, HUD-проверка уходов и раз в 60 тиков проверка состава NPC — на каждом экране |
| `OnRenderedStep` | при `RenderSteps.World_Background` и выключенном `DrawRoutesOnTop` готовит пути и рисует клетки после фона, но до NPC — как плитка пола |
| `OnRenderedWorld` | при включённом `DrawRoutesOnTop` — `DrawPaths`; затем грид и тултип, всё в `try/catch` |
| `OnPlayerWarped` | сброс тайлов и кэша NPC при смене локации (`ModState.PreviousLocationName`); работает на своём экране |
| `OnButtonPressed` | подавление ввода при фокусе поиска; меню / debug-граф / инспектор тайла |
| `OnModMessageReceived` | делегирует в `RouteSync` |
| `OnPeerConnected` | хосту: отправить полный снимок новому игроку |
| `StartRouteBuild` | ставит в очередь маршруты нужных NPC; после завершения `CompleteRouteBuild` вызывает `QueueAllDayRoutes` и догружает остальных в фоне |
| `QueueAllDayRoutes` | дневные маршруты всех NPC в фоне после основной очереди; при выключенном трекере пропускается |
| `QueueAllGlobalRoutes` | глобальные маршруты всех NPC последней фазой — режим «Все варианты» открывается без ожидания |
| `BuildSelectedVariantRoute` | постройка варианта расписания для `SelectedVariantKey` |
| `ToggleNpc`, `OpenInspectorNpcInMenu` | callbacks для `TileInspectMenu` |
| `PopulateModSources` | заполняет `NpcModSource` (мод или «Villagers») |
| `CheckDepartureAlerts` | HUD-сообщение об уходе выбранного NPC из текущей локации; учитывает `DepartureAlertMinutes`, `QuietMode`, `DepartureAlertMutedNpcs` и cooldown |
| `OpenMenu`, `LogCurrentLocationWarps`, `DrawWarpGraph`, `ClearDay` | утилиты |

`ModEntry.RouteBuild.cs` — 286 строк: очередь, `_dayRoutesQueued`/`_globalRoutesQueued`, бюджет 2 мс и фазы. Это ещё ниже порога 300–400 строк, при котором стоит выделять `RouteBuildScheduler`; пока граница проходит по partial-файлу.

## Ветка мультиплеера в `OnDayStarted`

```csharp
if (_routeSync.ShouldSkipLocalBuild)
    _routeSync.WaitForHostRoutes(() => StartRouteBuild(null));
else
    StartRouteBuild(() => _routeSync.BroadcastDayRoutes());
```

> [!note] Fallback повторяет «танец обновления»
> Локальное построение на фарм-хэнде выполняется с тем же набором сбросов, что и `ApplySnapshot`, иначе тайлы/кэш останутся от предыдущего состояния.

## Подавление ввода при поиске NPC

```csharp
if (Game1.activeClickableMenu is TrackingMenu tm && tm.IsSearchFocused)
{
    if (e.Button == Escape || MouseLeft || MouseRight || Enter || Back) return;
    Helper.Input.Suppress(e.Button);
    return;
}
```

Причина: меню использует `Window.TextInput`, и без подавления буквы открывали бы игровые меню/чат.

## Что здесь НЕ должно появляться

- парсинг расписаний и pathfinding;
- сериализация снимков;
- протокол мультиплеера (кроме делегирования);
- верстка/логика вкладок меню;
- алгоритмы выбора варианта расписания.

`ModEntry` **координирует**, а не выполняет работу. Если метод разрастается — ему место в соответствующем компоненте.

## Связанные заметки

- [[Жизненный цикл SMAPI]]
- [[Архитектурный обзор]]
- [[RouteSync]]
- [[TrackingMenu]]
