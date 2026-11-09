---
tags:
  - npctracker/refactoring
  - npctracker/scheduling
type: refactoring
file: NpcTrackerMod/Scheduling/RouteSegmenter.cs
aliases:
  - RouteSegmenter
  - Разбиение маршрута
updated: 2026-11-09
---

# Маршрут — RouteSegmenter

**Новый файл:** `NpcTrackerMod/Scheduling/RouteSegmenter.cs`
**Тесты:** `NpcTrackerMod.Tests/RouteSegmenterTests.cs` (9)
**Затронут:** `NpcTrackerMod/Scheduling/ScheduleProcessor.cs`

## Что было

`ScheduleProcessor.FilterRouteByLocation(string start, Stack<Point>, ref string lastLocation, string npcName)` делал всё сразу:

1. разбивал стек точек на сегменты по разрыву смежности > 1 тайла;
2. на каждом разрыве спрашивал `_mapper.GetDestination`;
3. писал разрыв в `_store.AddBreak`;
4. двигал `ref lastLocationName`;
5. логировал пустой маршрут при `LogSettings.Verbose`.

Из-за `Stack<Point>` (XNA), `ref`-параметра и побочных эффектов метод нельзя было проверить без игры и без собранного `NpcPathStore`.

## Что стало

```csharp
public readonly struct RouteJump
{
    public RouteJump(string location, TilePoint from, TilePoint to,
                     string destination, bool noWarp);
    public string    Location { get; }     // локация до разрыва
    public TilePoint From     { get; }
    public TilePoint To       { get; }
    public string    Destination { get; }  // null — варп не найден
    public bool      NoWarp   { get; }
}

public sealed class RouteSplit
{
    public Dictionary<string, HashSet<TilePoint>> Segments { get; }
    public List<RouteJump> Jumps { get; }
    public string EndLocation { get; set; }   // null — маршрут не обрабатывался
}

public static RouteSplit RouteSegmenter.Split(
    IEnumerable<(int X, int Y)> points,
    string startLocation,
    Func<string, TilePoint, string> resolveDestination);
```

Правила те же: соседство диагональное включительно, сегменты одной локации сливаются через `UnionWith`, при отсутствии варпа локация не меняется, а разрыв помечается `NoWarp = true`.

> [!note] Исправлено попутно
> Старый код после разрыва очищал сегмент, но **не добавлял** в него тайл прибытия — одна точка на каждый варп терялась. Теперь тайл прибытия открывает новый сегмент, поэтому в сегменте после перехода на один тайл больше.

## Что изменилось в вызывающем коде

`ScheduleProcessor.FilterRouteByLocation` остался публичным с прежней сигнатурой (его зовут `BuildDayRoutes`, `BuildGlobalRoute` и `ScheduleProcessor.TimedRoute`), но теперь это адаптер на 20 строк:

```csharp
var split = RouteSegmenter.Split(
    ToTiles(points),
    lastLocationName ?? startLocation,
    (location, from) => _mapper.GetDestination(location, new Point(from.X, from.Y)));

foreach (var jump in split.Jumps)
    _store.AddBreak(npcName, jump.Location, jump.From, jump.To, jump.NoWarp);

if (split.EndLocation != null)
    lastLocationName = split.EndLocation;

return split.Segments;
```

Удалён приватный `AppendSegment` — он переехал в `RouteSegmenter` (`private static`). Логирование пустого маршрута осталось в адаптере: это SMAPI-зависимость.

## Тесты

`RouteSegmenterTests`: одна точка, цепочка соседей, диагональный шаг, варп с найденным и ненайденным переходом, цепочка из двух варпов, пустой маршрут, пустая стартовая локация, отсутствующий резолвер.

## Что не изменилось

`LocationMapper` и `NpcPathStore.Breaks` не тронуты: класс остаётся чистым и получает резолвер делегатом, а запись разрывов делает вызывающий.
