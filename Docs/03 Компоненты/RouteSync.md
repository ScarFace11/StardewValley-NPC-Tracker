---
tags:
  - npctracker/component
  - npctracker/multiplayer
type: component
file: NpcTrackerMod/Multiplayer/RouteSync.cs
aliases:
  - RouteSync
  - Синхронизация
updated: 2026-11-06
status: stable
---

# RouteSync

Весь lifecycle мультиплеерной синхронизации маршрутов: отправка, приём, проверка отправителя, ожидание, fallback, применение.

## Константы

| Имя | Значение | Смысл |
| --- | --- | --- |
| `MessageType` | `"RouteSnapshot"` | тип сообщения SMAPI |
| `FallbackTicks` | `300` | ~5 секунд ожидания снимка (60 тиков/с) |
| `State` | `Singleplayer` / `WaitingForHost` / `Synced` / `Fallback` / `SendFailed` | откуда взялись маршруты — читает меню; `SendFailed` ставится, если отправка снапшота упала |

## Состояние

| Поле | Назначение |
| --- | --- |
| `_pendingSnapshot` | снимок, пришедший до готовности мира/дня/рендерера |
| `_awaitingSync` | фарм-хэнд ждёт снимок |
| `_fallbackTicksLeft` | обратный отсчёт |
| `_fallbackBuild` | действие локального построения |
| `_dayActive` | собственный флаг дня (защита от `ClearDay`) |

## API

| Метод | Кто вызывает | Что делает |
| --- | --- | --- |
| `ShouldSkipLocalBuild` | `ModEntry.OnDayStarted` | `Context.IsMultiplayer && !Context.IsMainPlayer` |
| `WaitForHostRoutes(buildLocalRoutes)` | фарм-хэнд | применяет `_pendingSnapshot` или запускает ожидание |
| `BroadcastDayRoutes()` | хост | `Capture(includeGlobalPaths: false)` → отправка всем |
| `SendSnapshotToPeer(playerId)` | хост при `PeerConnected` | **полный** снимок (с глобальными путями) конкретному игроку |
| `Tick()` | каждый `UpdateTicked` | уменьшает счётчик, запускает fallback |
| `HandleModMessageReceived(e)` | `ModEntry` | валидация + применение/откладывание |
| `OnDayEnding()` | `ModEntry` | отмена ожидания и fallback |

## Приём сообщения

```mermaid
flowchart TD
    A["ModMessageReceived"] --> B{"Type == RouteSnapshot<br/>&& FromModID == мод?"}
    B -- нет --> Z["игнор"]
    B -- да --> C{"FromPlayerID ==<br/>MasterPlayer.UniqueMultiplayerID?"}
    C -- нет --> W["Warn: не от хоста"] --> Z
    C -- да --> D["ReadAs<RouteSyncEnvelope>"]
    D --> E{"TryUnpack OK?"}
    E -- нет --> F["Warn + TriggerFallback()"]
    E -- да --> G{"IsWorldReady && _dayActive?"}
    G -- нет --> H["_pendingSnapshot = snapshot"]
    G -- да --> I["ApplySnapshot()"]
```

> [!important] Только хост авторитетен
> Снимок от другого игрока отбрасывается с предупреждением. Это защита от рассинхронизации и от подделки данных.

## Применение снимка

```csharp
snapshot.ApplyTo(_store, _registry);   // атомарно (см. RouteSnapshot)
_populateModSources();
_refreshScreenVisuals();              // ModEntry.RefreshAllScreens(): кеши каждого экрана
```

При исключении — `LogLevel.Error` и `TriggerFallback()`.

## Отправка

```csharp
var envelope = RouteSyncEnvelope.Pack(snapshot);
_helper.Multiplayer.SendMessage(envelope, MessageType, new[] { _modId }, recipients);
_monitor.Log($"Отправлен снапшот маршрутов: {envelope.Data.Length} байт (gzip).", Debug);
```

Ошибка отправки (например, превышение лимита пакета) логируется; фарм-хэнд перейдёт на локальное построение по таймауту.

## Почему снимок откладывается

Сообщение может прийти:

- до `Context.IsWorldReady`;
- до `DayStarted` (подключение посреди дня) — иначе `ClearDay` сотрёт данные;
- до инициализации рендереров (`_tracker == null`).

Во всех случаях снимок сохраняется в `_pendingSnapshot` и применяется в `WaitForHostRoutes` на `DayStarted`.

## Fallback

```text
Tick(): --_fallbackTicksLeft <= 0 → TriggerFallback()
TriggerFallback(): Warn «Снапшот хоста недоступен — строим маршруты локально» + build()
```

Fallback в `ModEntry` — это `StartRouteBuild()` + сброс тайлов/кэша, то есть тот же путь, что и у хоста.

## Что здесь нельзя делать

- строить маршруты (это [[ScheduleProcessor]]);
- менять формат снимка без подъёма версии ([[Формат снимка маршрутов]]);
- добавлять второй механизм синхронизации;
- применять снимок, не сбросив визуальный слой.

## Связанные заметки

- [[Мультиплеер]]
- [[RouteSyncEnvelope]]
- [[RouteSnapshot]]
- [[Известные ограничения]]
