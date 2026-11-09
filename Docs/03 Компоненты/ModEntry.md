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
| `ModEntry.Events.cs` | `OnGameLaunched`, `OnDayStarted`, `OnDayEnding`, `OnSaveLoaded`, `OnModMessageReceived`, `OnPeerConnected`, `OnButtonPressed`, `OnRenderedWorld`, `OnPlayerWarped` |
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
| `_dayRoutesQueued`, `_globalRoutesQueued` | `HashSet<string>` | что уже поставлено в очередь; дневные чистятся в `ClearDay`, глобальные живут до `OnSaveLoaded` (смена дня их не сбрасывает) |
| `_dayActive` | `bool` | день активен |

Свойства `_state`, `_tileRenderer`, `_routeRenderer`, `_tooltipRenderer` и `_tracker` — сокращения к `Runtime` (экземпляру текущего экрана).

## Методы

| Метод | Что делает |
| --- | --- |
| `Entry(IModHelper)` | читает конфиг, создаёт Core/Scheduling, подписывает `GameLaunched`, `SaveLoaded`, `DayStarted`, `DayEnding`, `UpdateTicked`, вызывает `_scheduleLoader.LoadAll()` |
| `OnGameLaunched` | создаёт `RouteSync`; экранные рендереры — лениво в `Runtime` (нужен `GraphicsDevice`); подписывает `ButtonPressed`, `RenderedWorld`, `Warped`, `ModMessageReceived`, `PeerConnected` |
| `OnDayStarted` | `ClearDay` → `LocationMapper` → `RefreshGameNpcs` → host/farmhand ветка; мир строит только экран 0, остальные сбрасывают свои флаги |
| `OnDayEnding` | `_dayActive = false`, `_routeSync.OnDayEnding()` |
| `OnSaveLoaded` | сбрасывает «сессионные» данные при загрузке сохранения: `_dayRoutesQueued`/`_globalRoutesQueued`, `LocationSet`, кэши рендера, `NpcPathStore.ClearAll()`, `NpcRegistry.ClearDay()` |
| `OnUpdateTicked` | `RouteSync.Tick()` и очередь маршрутов — только на экране 0; режимы и раз в 60 тиков проверка состава NPC — на каждом экране |
| `OnRenderedWorld` | `DrawPaths` → грид → тултип, всё в `try/catch` |
| `OnPlayerWarped` | сброс тайлов и кэша NPC при смене локации (`ModState.PreviousLocationName`); работает на своём экране |
| `OnButtonPressed` | подавление ввода при фокусе поиска; меню / debug / инспектор тайла |
| `OnModMessageReceived` | делегирует в `RouteSync` |
| `OnPeerConnected` | хосту: отправить полный снимок новому игроку |
| `StartRouteBuild` | ставит в очередь маршруты нужных NPC; после завершения `CompleteRouteBuild` вызывает `QueueAllDayRoutes` и догружает остальных в фоне |
| `QueueAllDayRoutes` | дневные маршруты всех NPC в фоне после основной очереди; при выключенном трекере пропускается |
| `QueueAllGlobalRoutes` | глобальные маршруты всех NPC последней фазой — режим «весь файл» открывается без ожидания |
| `BuildSelectedVariantRoute` | постройка варианта расписания для `SelectedVariantKey` |
| `ToggleNpc`, `OpenInspectorNpcInMenu` | callbacks для `TileInspectMenu` |
| `PopulateModSources` | заполняет `NpcModSource` (мод или «Villagers») |
| `OpenMenu`, `LogCurrentLocationWarps`, `ClearDay` | утилиты |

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
