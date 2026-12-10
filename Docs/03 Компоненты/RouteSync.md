---
tags:
  - npctracker/component
  - npctracker/multiplayer
type: component
file: NpcTrackerMod/Multiplayer/RouteSync.cs
aliases:
  - RouteSync
  - Синхронизация
updated: 2026-11-14
status: stable
---

# RouteSync

Весь lifecycle мультиплеерной синхронизации маршрутов: отправка, приём, проверка отправителя, ожидание, fallback, применение.

## Константы

| Имя | Значение | Смысл |
| --- | --- | --- |
| `MessageType` | `"RouteSnapshot"` | старый цельный снимок; приём сохранён для совместимости |
| `RouteSyncProtocol.HelloType` | `"RouteSnapshotHello"` | handshake версий и возможностей |
| `RouteSyncProtocol.ChunkType` | `"RouteSnapshotChunk"` | одна часть снимка |
| `RouteSyncProtocol.StatusType` | `"RouteSnapshotStatus"` | отказ хоста, например `too-large` |
| `FallbackTicks` | `300` | ~5 секунд ожидания снимка (60 тиков/с) |
| `State` | `Singleplayer` / `WaitingForHost` / `Synced` / `Fallback` / `SendFailed` / `VersionMismatch` / `SnapshotTooLarge` | откуда взялись маршруты — читает меню; два последних состояния означают локальный маршрут после handshake/лимита |

## Состояние

| Поле | Назначение |
| --- | --- |
| `_pendingSnapshot` | снимок, пришедший до готовности мира/дня/рендерера |
| `_awaitingSync` | фарм-хэнд ждёт снимок |
| `_fallbackTicksLeft` | обратный отсчёт |
| `_fallbackBuild` | действие локального построения |
| `_dayActive` | собственный флаг дня (защита от `ClearDay`) |
| `_forceFallback` / `_fallbackProblem` | handshake или размер снимка требуют локального маршрута |
| `_incoming*` | сборка частей: id передачи, checksum, число частей и буферы |

## API

| Метод | Кто вызывает | Что делает |
| --- | --- | --- |
| `ShouldSkipLocalBuild` | `ModEntry.OnDayStarted` | `Context.IsMultiplayer && !Context.IsMainPlayer` |
| `WaitForHostRoutes(buildLocalRoutes)` | фарм-хэнд | применяет `_pendingSnapshot` или запускает ожидание |
| `BroadcastDayRoutes(includeGlobalPaths = false)` | хост | промежуточный снимок без `GlobalPaths` или полный после предзагрузки → отправка всем |
| `SendSnapshotToPeer(playerId)` | хост при `PeerConnected` | **полный** снимок (с глобальными путями) конкретному игроку |
| `Tick()` | каждый `UpdateTicked` | уменьшает счётчик, запускает fallback |
| `HandleModMessageReceived(e)` | `ModEntry` | hello, chunk, status или старый цельный снимок |
| `OnDayEnding()` | `ModEntry` | отмена ожидания, сборки частей и fallback |

## Приём сообщения

```mermaid
flowchart TD
    A["ModMessageReceived"] --> B{"FromModID == мод?"}
    B -- нет --> Z["игнор"]
    B -- да --> C{"FromPlayerID ==<br/>MasterPlayer.UniqueMultiplayerID?"}
    C -- нет --> Z
    C -- да --> D{"Hello / Chunk / Status /<br/>старый RouteSnapshot?"}
    D -- Hello --> E{"версии и capabilities совпали?"}
    E -- нет --> F["VersionMismatch + fallback"]
    E -- да --> Z
    D -- Chunk --> G["собрать части + SHA-256"]
    G -- ошибка --> H["VersionMismatch / SnapshotTooLarge + fallback"]
    G -- готово --> I["TryUnpack"]
    D -- Status --> H
    D -- старый --> I
    I --> J{"TryUnpack OK?"}
    J -- нет --> H
    J -- да --> K{"IsWorldReady && _dayActive?"}
    K -- нет --> L["_pendingSnapshot"]
    K -- да --> M["ApplySnapshot()"]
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

```text
1. Pack(snapshot) → gzip JSON.
2. Если Data > 2 МБ → Status("too-large"), локальный маршрут у получателя.
3. Hello: ProtocolVersion, SnapshotVersion, ModVersion из `manifest.json`, Capabilities="chunked,gzip".
4. Data режется по 64 КиБ; каждая часть несёт TransferId, Index/Count,
   TotalBytes, SnapshotVersion и общий SHA-256.
5. Получатель собирает части, проверяет длину и SHA-256, затем TryUnpack.
```

Ошибка отправки логируется; фарм-хэнд перейдёт на локальное построение по таймауту. Несовпадение версии протокола, версии снимка, версии мода из манифеста или отсутствие `chunked`/`gzip` включает `VersionMismatch` и тот же fallback. После явного отказа handshake/размера входящие чанки и старый цельный снимок игнорируются до следующего дня; поздно пришедший повреждённый или слишком большой снимок после `Synced` не сбрасывает уже применённые маршруты.

## Почему снимок откладывается

Сообщение может прийти:

- до `Context.IsWorldReady`;
- до `DayStarted` (подключение посреди дня) — иначе `ClearDay` сотрёт данные;
- до инициализации рендереров (`_tracker == null`).

Во всех случаях снимок сохраняется в `_pendingSnapshot` и применяется в `WaitForHostRoutes` на `DayStarted`. Если до `DayStarted` уже пришёл полный снимок с `GlobalPaths`, более поздний дневной снимок без глобальных путей его не затирает.

## Fallback

```text
Tick(): --_fallbackTicksLeft <= 0 → TriggerFallback()
Hello/Chunk/Status mismatch → State = VersionMismatch или SnapshotTooLarge → TriggerFallback()
TriggerFallback(): Warn «Снапшот хоста недоступен — строим маршруты локально» + build()
```

Fallback — последняя линия защиты: даже при повреждённой части, чужой версии или превышении лимита игра получает локально построенные маршруты, а секция «Сеть» в Settings показывает причину.

Fallback в `ModEntry` — это `StartRouteBuild(null)` + сброс тайлов/кэша, то есть тот же путь, что и у хоста. Если авторитетный снимок всё же пришёл после начала fallback, `RouteSync` вызывает `CancelLocalRouteBuild`, чтобы очередь не перезаписала данные хоста.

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
