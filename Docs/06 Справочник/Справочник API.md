---
tags:
  - npctracker/reference
type: reference
aliases:
  - API
  - Классы и методы
updated: 2026-11-06
---

# Справочник API

Краткая карта публичных типов по файлам. Подробности — в заметках компонентов.

## Корень

| Тип | Файл | Роль |
| --- | --- | --- |
| `ModEntry : Mod` | `ModEntry.cs` | точка входа, события SMAPI |
| `ModConfig` | `ModConfig.cs` | `config.json`, `ParseColor`, `ResetToDefaults` |

## Core

| Тип | Ключевые члены |
| --- | --- |
| `ModState` | `EnableDisplay`, `DisplayGrid`, `SwitchTargetNPC`, `SwitchGetNpcPath`, `SwitchGlobalNpcPath`, `SwitchTargetLocations`, `TimeFilter`, `RouteStep*`, `SelectedVariantKey`, `SwitchBuildVariant`, `NpcPreviousPositions`, `LocationSet` |
| `NpcPathStore` | `DayPaths`, `GlobalPaths`, `TimedDayPaths`, `VariantTimedPaths`, `ActiveScheduleKeys`, `AddPath`, `MergeSegments`, `ClearDay`, `ClearAll`, `GetStepKeys`, `GetVariantStepKeys` |
| `RouteSnapshot` | `CurrentVersion = 2`, `Capture`, `ApplyTo`, `ToList*`, `ToSet*` |
| `TilePoint` | `X`, `Y`, `Equals`, `GetHashCode`, `ToString` |
| `LocalizationHelper` | `static string Get(i18n, key, tokens = null)` |
| `ScheduleDisplayHelper` | `static string GetNextDestinationLabel(NPC, i18n)` |

## Tracking

| Тип | Ключевые члены |
| --- | --- |
| `NpcRegistry` | `TotalNpcList`, `CurrentNpcList`, `GameNpcs`, `CurrentNpcName`, `SelectedNpcNames`, `NpcModSource`, `NpcVariantKeys`, `Store`, `RefreshGameNpcs`, `RefreshCurrentNpcList`, `ClearDay`, `SyncFromSnapshot`, `GetSelectedNpcName` |
| `NpcTracker` | `DrawPaths`, `InvalidateNpcCache` |

## Scheduling

| Тип | Ключевые члены |
| --- | --- |
| `ScheduleProcessor` | `BuildDayRoutes`, `BuildGlobalRoute`, `BuildVariantTimedRoute`, `BuildTimedRoute`, `RegisterCustomSchedule`, `FilterRouteByLocation` |
| `ScheduleEntryParser` | `Parse`, `IsValid`, `ShouldSkip` |
| `ScheduleVariantResolver` | `GetActiveKey`, `GetActiveKeyFromKeys`, `GetActiveSchedule` |
| `LocationMapper` | `TeleportCoords`, `BuildFromGame`, `GetDestination` |
| `CustomScheduleLoader` | `LoadAll`, `TransferToProcessor`, `NpcModNames` |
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
| `TrackingMenu` | `IsSearchFocused`, `draw`, `receiveLeftClick`, `receiveKeyPress`, `receiveScrollWheelAction`, `receiveGamePadButton` |
| `TileInspectMenu` | конструктор с callbacks, `draw`, `receiveLeftClick`, `receiveKeyPress`, `receiveGamePadButton` |
| `ClickableCheckbox` (internal) | `Bounds`, `IsChecked`, `Toggle`, `Draw` |
| `NpcStatus` (internal enum) | `Available`, `Leaving`, `Unavailable`, `Offline` |

## Multiplayer

| Тип | Ключевые члены |
| --- | --- |
| `RouteSync` | `MessageType = "RouteSnapshot"`, `ShouldSkipLocalBuild`, `WaitForHostRoutes`, `BroadcastDayRoutes`, `SendSnapshotToPeer`, `Tick`, `HandleModMessageReceived`, `OnDayEnding` |
| `RouteSyncEnvelope` | `Version`, `Data`, `Pack`, `TryUnpack` |

## Соглашения вызовов

```csharp
// строки
LocalizationHelper.Get(_i18n, "npc.count", new { count = 5 });

// время
RouteRenderer.FormatTime(930);      // "09:30"
RouteRenderer.FormatTime(2450);     // "00:50"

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
