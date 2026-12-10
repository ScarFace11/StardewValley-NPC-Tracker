---
tags:
  - npctracker/component
  - npctracker/multiplayer
type: component
file: NpcTrackerMod/Multiplayer/RouteSyncState.cs
aliases:
  - RouteSyncState
updated: 2026-11-12
status: stable
---

# RouteSyncState

Перечисление того, откуда взялись маршруты у текущего игрока. Живёт в `Multiplayer/RouteSyncState.cs` и выставляется только [[RouteSync]].

| Значение | Когда выставляется |
| --- | --- |
| `Singleplayer` | одиночная игра; строка в меню скрыта |
| `WaitingForHost` | фарм-хэнд ждёт снимок хоста |
| `Synced` | хост построил и отправил маршруты; фарм-хэнд получил и применил снимок |
| `Fallback` | снимок не пришёл за 300 тиков, маршруты строятся локально |
| `SendFailed` | хост не смог отправить снимок |
| `VersionMismatch` | handshake увидел другую версию протокола/снимка/мода; локальный маршрут |
| `SnapshotTooLarge` | снимок больше лимита 2 МБ или часть не прошла проверку размера; локальный маршрут |

## Где видно

Состояние показано в секции «Сеть» вкладки Settings (`settings.network.*`, только при `Context.IsMultiplayer`): `SyncStateLabel` в `TrackingMenu.SettingsTab.cs` читает переданный из `ModEntry` делегат `_syncState` через `CurrentSyncState` и печатает — «Ожидание хоста», «Синхронизировано с хостом» у фарм-хэнда, «Маршруты построены и отправлены игрокам» у хоста, «Fallback (локально)» или «Ошибка отправки»; для двух последних состояний есть явные строки «Версии мода не совпадают» и «Снимок слишком большой». В одиночной игре секции нет. Подробный протокол — [[Мультиплеер]].

## Связанные заметки

- [[RouteSync]]
- [[TrackingMenu]]
- [[Интерфейс и навигация]]
