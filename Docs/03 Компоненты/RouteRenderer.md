---
tags:
  - npctracker/component
  - npctracker/rendering
type: component
file: NpcTrackerMod/Rendering/RouteRenderer.cs
aliases:
  - RouteRenderer
updated: 2026-11-06
status: stable
---

# RouteRenderer

Работает на каждом кадре. Читает готовые маршруты из [[NpcPathStore]] и **регистрирует тайлы** в [[TileRenderer и TooltipRenderer|TileRenderer]]; сам пиксели не рисует. Данных не хранит.

## Зависимости

```csharp
IMonitor _monitor;
ModState _state;
NpcPathStore _store;
TileRenderer _tiles;
ModConfig _config;
ITranslationHelper _i18n;
```

## Публичный API

| Метод | Описание |
| --- | --- |
| `DrawRoute(NPC)` | регистрирует тайлы маршрута; учитывает пошаговый режим, global и `TimeFilter` |
| `DrawPositionTile(NPC)` | синий тайл под NPC + стирание предыдущего |
| `static FormatTime(int)` | `930 → "09:30"`, `2450 → "00:50"` (после 2400 вычитается 2400) |

## Ветвление `DrawRoute`

```mermaid
flowchart TD
    A["DrawRoute(npc)"] --> B{"SwitchGetNpcPath?"}
    B -- нет --> Z["выход"]
    B -- да --> C{"RouteStepMode && !SwitchGlobalNpcPath?"}
    C -- да --> D["DrawStepRoute(npc)"]
    C -- нет --> E{"SwitchGlobalNpcPath?"}
    E -- да --> F["GlobalPaths[name]"]
    E -- нет --> G{"TimeFilter >= 0 && TimedDayPaths[name]?"}
    G -- да --> H["слить тайлы до TimeFilter<br/>метка route.upTo"]
    G -- нет --> I["DayPaths[name] → fallback GlobalPaths"]
    F --> J["отрисовка тайлов текущей локации"]
    H --> J
    I --> J
```

Ключевая деталь: тайлы рисуются **только для `Game1.currentLocation.Name`**. Тайлы из других локаций имеют другие координаты и на текущей карте были бы мусором.

```csharp
string drawLocation = Game1.currentLocation?.Name ?? string.Empty;
if (pathData.TryGetValue(drawLocation, out var tileSet))
    foreach (var coord in tileSet)
    {
        var tile = new Point(coord.X, coord.Y);
        _tiles.MarkTile(tile, routeColor, 2);
        _tiles.RegisterOwner(tile, npc.Name, timeLabel);
    }
```

## Позиция NPC

```csharp
var currentTile = new Point(
    (int)Math.Floor((npc.Position.X + half) / _tiles.TileSize),
    (int)Math.Floor((npc.Position.Y + half) / _tiles.TileSize));
```

- Если NPC не в текущей локации — выход.
- Предыдущий тайл из `ModState.NpcPreviousPositions` стирается через `TileRenderer.RestorePosition` (только приоритет 1 — маршрутные тайлы не страдают).
- Новый тайл помечается `MarkNpcPosition(..., priority: 1)`.

## Пошаговый режим `DrawStepRoute`

1. Если выбран вариант и он построен — берём `VariantTimedPaths` + `GetVariantStepKeys`.
2. Иначе — `TimedDayPaths` + `GetStepKeys`.
3. `Core.RouteStepInfo.Refresh` заполняет `RouteStepTotal`, `RouteStepTime`, `RouteStepScheduleKey` и зажимает индекс — рендерер их только читает.
4. Дальше отрисовка берёт шаг по `RouteStepIndex` (зажатому в диапазон ключей этого NPC); состояние навигатора в `ModState` пишет только NPC из `CurrentNpcName`, а тот же `Refresh` вызывает `ModEntry` каждый тик, поэтому значения не зависят от `EnableDisplay`.
5. Если данных нет: для варианта — просто ждём построения; для активного расписания — fallback на полный `DayPaths`.
6. Тайлы шага регистрируются с меткой `«09:30  (3/7)»`.
7. `DrawStepEndpoints` красит конечный тайл (`StepEndColor`, приоритет 3) и стартовый (`StepStartColor`) — только для активного дневного расписания и только если `npc.Schedule[timeKey].targetLocationName == targetLocation`.

| Цвет | Значение | Приоритет |
| --- | --- | --- |
| `RouteColor` (конфиг) | тайлы маршрута | 2 |
| `PositionColor` (конфиг) | позиция NPC | 1 |
| `StepStartColor` (30,185,215) | старт шага | 3 |
| `StepEndColor` (215,100,0) | конец шага | 3 |

## Кэши

| Поле | Что | Инвалидация |
| --- | --- | --- |
| `_cachedRouteColorName` / `_cachedRouteColor` | распарсенный цвет маршрута | смена строки в `ModConfig.RouteColor` |
| `_cachedPositionColorName` / `_cachedPositionColor` | цвет позиции | смена `ModConfig.PositionColor` |
| `_hereNowLabel` | строка `route.hereNow` | один раз за сессию |
| `_timedPathBuffer` | слитые тайлы до `TimeFilter` | `Clear()` перед каждым использованием |

## Ошибки

Каждый `DrawRoute` обёрнут в `try/catch` с `Monitor.Log(Error)` — рендерер не должен ронять кадр. Отсутствие пути логируется на `Warn`.

## Связанные заметки

- [[TileRenderer и TooltipRenderer]]
- [[NpcRegistry и NpcTracker]]
- [[Производительность и кэши]]
- [[Интерфейс и навигация]]
