---
tags:
  - npctracker/component
type: component
file: NpcTrackerMod/ModEntry.cs (+ .Events, .Update, .RouteBuild, .Screen, .Screen.Map, .Screen.WarpGraph)
aliases:
  - ModEntry.cs
  - Точка входа
updated: 2026-12-04
status: stable
---

# ModEntry

`NpcTrackerMod.ModEntry : Mod` — точка входа и **composition root**. Единственное место, где создаются сервисы и подписываются события SMAPI.

## Файлы

Класс — `partial`, разложен по ответственности ([[ModEntry — partial-файлы]]):

| Файл | Содержимое |
| --- | --- |
| `ModEntry.cs` | поля, `ScreenRuntime`, `Runtime`, `_state`/рендереры, `Entry` |
| `ModEntry.MapPatch.cs` | Harmony-патч `MapPage.drawMap`: маршруты между картой и подсказками локаций |
| `ModEntry.Events.cs` | `OnGameLaunched`, `OnDayStarted`, `OnDayEnding`, `OnSaveLoaded`, `SanitizeIncomingSnapshot`, `OnModMessageReceived`, `OnPeerConnected`, `OnMouseWheelScrolled`, `OnButtonPressed`, `OnRenderedStep`, `OnRenderedWorld`, `OnPlayerWarped`, `OnObjectListChanged`, `OnTerrainFeatureListChanged`, `OnBuildingListChanged` |
| `ModEntry.Update.cs` | `OnUpdateTicked`, `BuildSelectedVariantRoute` |
| `ModEntry.RouteBuild.cs` | `StartRouteBuild`, `QueueRoutesForNeededNpcs`, `QueueGlobalRoutes`, `SeedTrackedNpcList`, `ProcessRouteBuildQueue`, `CompleteRouteBuild`, `LogPerf` |
| `ModEntry.Screen.cs` | 546 строк: `OpenMenu`, `RefreshCurrentNpcList`, `ResetScreenState`, `ResetNpcSelection`, `RefreshAllScreens`, `LogCurrentLocationWarps`, `ToggleNpc`, `OpenInspectorNpcInMenu`, `PopulateModSources`, `ClearDay`, выбор на карте |
| `ModEntry.Screen.Map.cs` | 646 строк: поля панели, `DrawMapRoutesBeforeLabels`, `OnRenderedActiveMenu`, `MapPanelRect`, `MapPanelList`, `DrawMapNpcPanel`, `DrawMapFavorites`, `DrawMapAvatar`, `ThumbDrag`, `TryScrollMapPanel`, `DrawMapRouteTooltip`, `OnMapTextInput`, `HandleMapPanelClick` |
| `ModEntry.Screen.WarpGraph.cs` | 58 строк: `DrawWarpGraph`, `GetSelectedRouteTiles` |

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
| `_departureAlertsShown` | `AlertHistory` | ключи уже показанных уведомлений (время и локация перехода); `TryMark` отсекает дубли; сбрасывается в начале дня и при загрузке сохранения |
| `_alertClock` | `AlertClock` | минуты и день прошлой проверки: по разнице видно прыжок времени вперёд внутри суток |
| `_hudNotice` | `HudNotice` | очередь уведомлений в правом верхнем углу под часами |

Свойства `_state`, `_tileRenderer`, `_routeRenderer`, `_tooltipRenderer` и `_tracker` — сокращения к `Runtime` (экземпляру текущего экрана).

## Методы

| Метод | Что делает |
| --- | --- |
| `Entry(IModHelper)` | читает конфиг через `TryReadConfig` (терпимое чтение `config.json`: `Core/ConfigRead.TryDeserialize` применяет файл по полям, отсутствующее или `null`-поле остаётся по умолчанию, поле с неверным типом пропускается с WARN-логом, не JSON-объект — настройки по умолчанию; `ReadConfig` тут не используется, он бросал и ронял загрузку мода), создаёт Core/Scheduling, подписывает `GameLaunched`, `SaveLoaded`, `DayStarted`, `DayEnding`, `UpdateTicked` и три события `World.*ListChanged` (они поднимают `LocationMapPreview.MarkChanged`), вызывает `_scheduleLoader.LoadAll()` |
| `OnGameLaunched` | создаёт `RouteSync`; экранные рендереры — лениво в `Runtime` (нужен `GraphicsDevice`); подписывает `ButtonPressed`, `RenderedStep`, `RenderedWorld`, `Warped`, `ModMessageReceived`, `PeerConnected` |
| `OnDayStarted` | `ClearDay` → `LocationMapper` → `RefreshGameNpcs` → host/farmhand ветка; мир строит только экран 0, остальные сбрасывают свои флаги |
| `OnDayEnding` | `_dayActive = false`, очистка очереди и её флагов, `_dayRoutesQueued.Clear()`, `_routeSync.OnDayEnding()` |
| `OnSaveLoaded` | сбрасывает «сессионные» данные при загрузке сохранения: `LocationMapPreview.ClearCache()` (текстура прошлого сохранения не должна остаться), очередь построения, `_dayRoutesQueued`/`_globalRoutesQueued`, `LocationSet`, выбор NPC и route-step состояние, кэши рендера, `NpcPathStore.ClearAll()`, `NpcRegistry.ClearDay()`, `LocationTravel.ClearCache()` |
| `OnUpdateTicked` | `RouteSync.Tick()` и очередь маршрутов — только на экране 0; режимы, HUD-проверка уходов и раз в 60 тиков проверка состава NPC — на каждом экране |
| `OnRenderedStep` | при `RenderSteps.World_Background` и выключенном `DrawRoutesOnTop` готовит пути и рисует клетки после фона, но до NPC — как плитка пола |
| `OnRenderedWorld` | при включённом `DrawRoutesOnTop` — `DrawPaths`; затем грид и тултип, всё в `try/catch` |
| `OnPlayerWarped` | сброс тайлов и кэша NPC при смене локации (`ModState.PreviousLocationName`); работает на своём экране |
| `OnButtonPressed` | подавление ввода при фокусе поиска; меню / debug-граф / инспектор тайла |
| `OnModMessageReceived` | делегирует в `RouteSync` |
| `OnPeerConnected` | хосту: отправить полный снимок новому игроку |
| `RebuildAllRoutes` | ручная пересборка из dev-меню: `RouteRebuildPlan.Reset` снимает `_dayRoutesQueued`/`_globalRoutesQueued`, старые маршруты и отчёт дня, иначе NPC в очередь не попадают |
| `StartRouteBuild` | ставит в очередь маршруты нужных NPC; после завершения `CompleteRouteBuild` вызывает `QueueAllDayRoutes` и догружает остальных в фоне |
| `QueueAllDayRoutes` | дневные маршруты всех NPC в фоне после основной очереди; от показа маршрутов не зависит |
| `QueueAllGlobalRoutes` | глобальные маршруты всех NPC последней фазой — режим «Все» открывается без ожидания |
| `BuildSelectedVariantRoute` | постройка варианта расписания для `SelectedVariantKey` |
| `ToggleNpc`, `OpenInspectorNpcInMenu` | callbacks для `TileInspectMenu` |
| `PopulateModSources` | заполняет `NpcModSource` (мод или «Villagers») |
| `CheckNpcAlerts` | уведомление в правом верхнем углу о следующей остановке избранного NPC от его текущей локации, даже если игрок далеко; NPC вне избранного не уведомляет; порог — `AlertMinutesFor`, учитывает `QuietMode`, `IsAlertMuted` и `_departureAlertsShown`; уходы в одну минуту и место собираются в одно сообщение `hud.nextStopGroup`; после прыжка вперёд внутри дня `ReportPassedStop` сообщает ближайший перешагнутый уход (`hud.passedStop`), остальные пропускает |
| `TryApplyRouteCache` | вызывается из `OnDayStarted` после `RefreshGameNpcs` и `SeedTrackedNpcList`, поэтому оба набора имён уже полны; читает `route-cache.json` и чистит снимок через `RouteSnapshot.Sanitize(KnownNpcNames(), KnownLocationNames())`: пустые имена, дубликаты, NPC и локации, снятые другим модом, не попадают в хранилище и не дают строку-призрак (шаги, концы шагов и переходы в снятую карту отбрасываются); при пустом `GameNpcs` чистка пропускается, чтобы не потерять данные ранней загрузки; формат файла не меняется |
| `LogFixedAlertMinutes` | `ModConfig.NormalizeAlertMinutes`: личные пороги из `config.json` сводятся к 30–120, значения ≤ 0 удаляются (действует общий), число исправленных пишется WARN-логом; сам порог выдаёт `AlertLimits.Resolve`, поэтому огромное значение вроде 100000 не растягивает окно уведомлений |
| `OpenMenu`, `LogCurrentLocationWarps`, `DrawWarpGraph`, `ClearDay` | утилиты |

Dev-сборка дополнительно раскладывает `Dev/DevMenu.cs` (380 строк) на `DevMenu.Diagnostics.cs`, `DevMenu.Tools.cs` и `DevMenu.Draw.cs` — см. [[UI и DevMenu — partial-файлы]].

`ModEntry.RouteBuild.cs` — 361 строка: очередь, `_dayRoutesQueued`/`_globalRoutesQueued`, бюджет 2 мс и фазы. Файл уже в верхней части порога 300–400 строк, при котором стоит выделять `RouteBuildScheduler`; пока граница проходит по partial-файлу.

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
