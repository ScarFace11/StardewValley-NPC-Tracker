---
tags:
  - npctracker/component
type: component
file: NpcTrackerMod/ModEntry.cs
aliases:
  - ModEntry.cs
  - Точка входа
updated: 2026-11-06
status: stable
---

# ModEntry

`NpcTrackerMod.ModEntry : Mod` — точка входа и **composition root**. Единственное место, где создаются сервисы и подписываются события SMAPI.

## Поля

| Поле | Тип | Роль |
| --- | --- | --- |
| `_state` | `ModState` | runtime-состояние |
| `_pathStore` | `NpcPathStore` | маршруты |
| `_locationMapper` | `LocationMapper` | варпы |
| `_registry` | `NpcRegistry` | NPC |
| `_scheduleProcessor` | `ScheduleProcessor` | построение маршрутов |
| `_scheduleLoader` | `CustomScheduleLoader` | расписания модов |
| `_tileRenderer` | `TileRenderer` | тайлы |
| `_routeRenderer` | `RouteRenderer` | маршруты |
| `_tooltipRenderer` | `TooltipRenderer` | тултипы |
| `_tracker` | `NpcTracker` | оркестрация кадра |
| `_config` | `ModConfig` | настройки |
| `_routeSync` | `RouteSync` | мультиплеер |
| `_globalRoutesBuilt` | `bool` | глобальные маршруты построены за сессию; сбрасывается в `OnSaveLoaded` |
| `_dayActive` | `bool` | день активен |
| `_previousLocationName` | `string` | защита от повторного `Warped` |

## Методы

| Метод | Что делает |
| --- | --- |
| `Entry(IModHelper)` | читает конфиг, создаёт Core/Scheduling, подписывает `GameLaunched`, `SaveLoaded`, `DayStarted`, `DayEnding`, `UpdateTicked`, вызывает `_scheduleLoader.LoadAll()` |
| `OnGameLaunched` | создаёт рендеринг (нужен `GraphicsDevice`), `NpcTracker`, `RouteSync`; подписывает `ButtonPressed`, `RenderedWorld`, `Warped`, `ModMessageReceived`, `PeerConnected` |
| `OnDayStarted` | `ClearDay` → `LocationMapper` → `RefreshGameNpcs` → host/farmhand ветка |
| `OnDayEnding` | `_dayActive = false`, `_routeSync.OnDayEnding()` |
| `OnSaveLoaded` | сбрасывает «сессионные» данные при загрузке сохранения: `_globalRoutesBuilt`, `LocationSet`, кэши рендера, `NpcPathStore.ClearAll()`, `NpcRegistry.ClearDay()` |
| `OnUpdateTicked` | `RouteSync.Tick()`, обработка `SwitchBuildVariant`, раз в 60 тиков — проверка состава NPC |
| `OnRenderedWorld` | `DrawPaths` → грид → тултип, всё в `try/catch` |
| `OnPlayerWarped` | сброс тайлов и кэша NPC при смене локации |
| `OnButtonPressed` | подавление ввода при фокусе поиска; меню / debug / инспектор тайла |
| `OnModMessageReceived` | делегирует в `RouteSync` |
| `OnPeerConnected` | хосту: отправить полный снимок новому игроку |
| `StartRouteBuild` | глобальные (раз за сессию) + дневные маршруты всех NPC |
| `BuildSelectedVariantRoute` | постройка варианта расписания для `SelectedVariantKey` |
| `ToggleNpc`, `OpenInspectorNpcInMenu` | callbacks для `TileInspectMenu` |
| `PopulateModSources` | заполняет `NpcModSource` (мод или «Villagers») |
| `OpenMenu`, `LogCurrentLocationWarps`, `ClearDay` | утилиты |

## Ветка мультиплеера в `OnDayStarted`

```csharp
if (_routeSync.ShouldSkipLocalBuild)
{
    _routeSync.WaitForHostRoutes(() =>
    {
        StartRouteBuild();
        _tileRenderer.Clear();
        _state.SwitchGetNpcPath = true;
        _registry.RefreshCurrentNpcList();
        _tracker.InvalidateNpcCache();
    });
}
else
{
    StartRouteBuild();
    _routeSync.BroadcastDayRoutes();
}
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
