---
tags:
  - npctracker/reference
type: reference
aliases:
  - API
  - Классы и методы
updated: 2026-11-12
---

# Справочник API

Краткая карта публичных типов по файлам. Подробности — в заметках компонентов.

## Корень

| Тип | Файл | Роль |
| --- | --- | --- |
| `ModEntry : Mod` | `ModEntry.cs` | точка входа, события SMAPI |
| `ModConfig` | `ModConfig.cs` | `config.json`, `MenuKey`, `DebugKey`, `SelectNpcKey`, `RouteColor`, `PositionColor`, `LastActiveTab`, `ShowMapRoutes`, `MapRoutesSingleColor`, `MapRouteOffsetX`, `MapRouteOffsetY`, `ShowGameFaces`, `FestivalRoutesGlobal`, `DrawRoutesOnTop`, `DebugRouteBreaks`, `EnableRouteCache`, `ShowTechnicalNames`, `DepartureAlertMinutes`, `QuietMode`, `DepartureAlertMutedNpcs`, `NpcAlertMinutes`, `AlertMinutesFor`, `IsAlertMuted`, `NpcAvailableOnly`, `NpcHideNoRoute`, `NpcSortMode`, `ParseColor`, `ResetToDefaults`; `PerfDiagnostics` и `NpcOnlyIssues` только в DEBUG |

## Core

| Тип | Ключевые члены |
| --- | --- |
| `ModState` | `EnableDisplay`, `DisplayGrid`, `SwitchTargetNPC`, `SwitchGetNpcPath`, `SwitchGlobalNpcPath`, `SwitchTargetLocations`, `TimeFilter`, `RouteStep*`, `SelectedVariantKey`, `SwitchBuildVariant`, `NpcPreviousPositions`, `LocationSet`, `SelectedNpcNames`, `CurrentNpcName`, `CurrentNpcList`, `PreviousLocationName` |
| `NpcPathStore` | `DayPaths`, `GlobalPaths`, `TimedDayPaths`, `TimedDaySteps`, `VariantTimedPaths`, `VariantTimedSteps`, `VariantRawSchedules`, `ActiveScheduleKeys`, `Breaks`, `AddPath(string, target, route)`, `AddBreak`, `SetVariantRawSchedule`, `MergeSegments`, `ClearDay`, `ClearAll`, `InvalidateStepKeys`, `InvalidateVariantStepKeys`, `GetStepKeys`, `GetVariantStepKeys` |
| `RouteSnapshot` | `CurrentVersion = 4`, `Capture`, `ApplyTo`, `ToList*`, `ToSet*` |
| `TilePoint` | `X`, `Y`, `Equals`, `GetHashCode`, `ToString` |
| `LocalizationHelper` | `static string Get(i18n, key, tokens = null)`, `static bool TryGet(i18n, key, out text)` — без подстановки ключа |
| `DisplayText` | `Time`, `TimeOfDay`, `Date`, `Season`, `Weather`, `Key`, `Location`, `Source`; `ShowTechnicalNames` для диагностики |
| `ScheduleDisplayHelper` | `static string GetNextDestinationLabel(NPC, i18n)` |
| `ScheduleSpanGrouper` | `Group(entries)` — склеивает стоянки |
| `ScheduleView` | `Create(spans, time, currentLocation)`, `Current`, `Next`, `HiddenRows`, `CurrentSpanIndex` |
| `LocationTravel` | `FindPath(from, to)` — BFS по варпам и дверям, `EstimateTimes(fromTime, toTime, hops)` |
| `ScheduleTime` | `EstimateTimes`, `ToMinutes`, `FromMinutes` — арифметика игрового времени без XNA |

## Tracking

| Тип | Ключевые члены |
| --- | --- |
| `NpcRegistry` | `TotalNpcList`, `TotalNpcListVersion`, `Villagers`, `DisplayNameOf`, `CanonicalName`, `SameVillager`, `GameNpcs`, `NpcModSource`, `NpcModIds`, `NpcVariantKeys`, `Store`, `HasScheduleData`, `RefreshGameNpcs`, `ClearDay`, `SyncFromSnapshot` |
| `VillagerRoster` | `Build(names, displayNameOf, rankOf, out canonicalByName)` — дедуп жителей по отображаемому имени без XNA/SMAPI |
| `VillagerEntry` | `Name` (внутреннее имя), `DisplayName` |
| `NpcTracker` | `DrawPaths`, `InvalidateNpcCache` |
| `NpcRow` | `Name`, `DisplayName`, `ModSource`, `RawLocation`, `DisplayLocation`, `StatusRank`, `SortLocation` |
| `NpcListQuery` | `Matches(row, query)`, `FilterAndSort(rows, query, modFilter, availableLocation, sortMode)` |
| `NpcTableModel` (internal, файл в `UI/`) | `Rebuild`, `Search`, `ModFilter`, `AvailableOnly`, `HideNoRoute`, `SortMode`, `FilteredNpcs`, `HasRoute`, `Info`, `Portraits` |

## Scheduling

| Тип | Ключевые члены |
| --- | --- |
| `ScheduleProcessor` | `BuildDayRoutes`, `BuildGlobalRoute`, `BuildVariantTimedRoute`, `BuildTimedRoute`, `RegisterCustomSchedule`, `FilterRouteByLocation` |
| `ScheduleEntryParser` | `Parse`, `IsValid`, `ShouldSkip` |
| `ScheduleTargetParser` | `Parse(raw, bedLocation)` — цели слотов без pathfinding |
| `RouteSegmenter` | `Split(points, startLocation, resolveDestination)` — режет маршрут по локациям без XNA/SMAPI |
| `RouteSplit` | `Segments`, `OrderedSegments`, `Jumps`, `EndLocation` |
| `RouteJump` | `Location`, `From`, `To`, `Destination`, `NoWarp` |
| `ScheduleVariantResolver` | `GetActiveKey`, `GetActiveKeyFromKeys`, `GetActiveSchedule` |
| `ScheduleTokenResolver` | `TryResolve`, `ResolveTokenTree` |
| `LocationMapper` | `TeleportCoords`, `BuildFromGame`, `GetDestination` |
| `CustomScheduleLoader` | `LoadAll`, `TransferToProcessor`, `NpcModNames`, `NpcModIds` |
| `JsonUtils` | `RemoveComments` |

## Rendering

| Тип | Ключевые члены |
| --- | --- |
| `RouteRenderer` | `DrawRoute`, `DrawPositionTile`, `static FormatTime` |
| `TileRenderer` | `TileStates`, `NpcPositionColors`, `TileOwners`, `Alpha`, `MarkTile`, `MarkNpcPosition`, `RegisterOwner`, `RestorePosition`, `DrawAll`, `DrawGrid`, `Clear` |
| `TooltipRenderer` | `Draw` |

## UI

| Тип | Ключевые члены |
| --- | --- |
| `TrackingMenu` | `IsSearchFocused`, `draw`, `receiveLeftClick`, `receiveKeyPress`, `receiveScrollWheelAction`, `receiveGamePadButton`; partial-файлы по вкладкам |
| `MainTabLayout` | `NearestHereRow`, `FilterSearch`, `OrderRows`, `OrderTimeRows`, `MinutesLabel`, `NavRows` — чистая раскладка «Обзора» |
| `TileInspectMenu` | конструктор с callbacks, `draw`, `receiveLeftClick`, `receiveKeyPress`, `receiveGamePadButton`; использует `ScheduleView`, `ScheduleDisplayHelper`, а через `TileInspectProvider` — `ScheduleTargetParser` и `ScheduleSpanGrouper` |
| `TileInspectProvider` (internal) | `Build(registry, state, owners, gameNpcs)` — карточки без отрисовки |
| `ClickableCheckbox` (internal) | `Bounds`, `IsChecked`, `Toggle`, `Draw` |
| `NpcStatus` (internal enum) | `Available`, `Unavailable`, `Offline` |

## Multiplayer

| Тип | Ключевые члены |
| --- | --- |
| `RouteSync` | `MessageType = "RouteSnapshot"`, `State`, `ShouldSkipLocalBuild`, `WaitForHostRoutes`, `BroadcastDayRoutes`, `SendSnapshotToPeer`, `Tick`, `HandleModMessageReceived`, `OnDayEnding` |
| `RouteSyncEnvelope` | `Version`, `Data`, `Pack`, `TryUnpack` |
| `RouteSyncState` | `Singleplayer`, `WaitingForHost`, `Synced`, `Fallback`, `SendFailed`, `VersionMismatch`, `SnapshotTooLarge` |

## Соглашения вызовов

```csharp
// строки
LocalizationHelper.Get(_i18n, "npc.count", new { count = 5 });

// время и подписи
DisplayText.Time(930);              // "09:30"
DisplayText.Time(2450);             // "00:50"
DisplayText.Location("Custom_Farm", _i18n);
DisplayText.Source("Author.Mod", "Mod name", _i18n);

// тайлы
_tiles.MarkTile(new Point(x, y), color, priority: 2);
_tiles.RegisterOwner(new Point(x, y), npc.Name, "09:30");

// цвета
ModConfig.ParseColor("#4CAF50", Color.Green);
```

## Связанные заметки

- [[Архитектурный обзор]]
- [[Потоки данных и владение]]
- [[Известные ограничения]]
