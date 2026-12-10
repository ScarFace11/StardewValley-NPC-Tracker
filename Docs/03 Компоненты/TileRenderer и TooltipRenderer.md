---
tags:
  - npctracker/component
  - npctracker/rendering
type: component
file: NpcTrackerMod/Rendering/TileRenderer.cs, NpcTrackerMod/Rendering/TooltipRenderer.cs
aliases:
  - TileRenderer
  - TooltipRenderer
updated: 2026-12-08
status: stable
---

# TileRenderer и TooltipRenderer

## TileRenderer

Примитивы рисования: цветные тайлы и сетка. Логики NPC нет — он не знает, **почему** тайл помечен.

### Состояние

| Структура | Смысл |
| --- | --- |
| `TileStates: Dictionary<Point, (Color Original, Color Current, int Priority)>` | тайлы к заливке |
| `NpcPositionColors: Dictionary<Point, Color>` | временный цвет позиции NPC; рисуется отдельным слоем поверх маршрута |
| `TileOwners: Dictionary<Point, List<(NpcName, TimeInfo)>>` | кто проходит через тайл, для тултипа и инспектора |
| `_tileLocation` | локация, для которой собраны тайлы; защищает от чужих координат после варпа |
| `_tileBuckets`, `_npcBuckets`, `_arrowBuckets` | вёдра тайлов каждого слоя: ведро → помеченные тайлы, для обхода вьюпорта |
| `RouteAlpha` (private const) | фиксированная прозрачность заливки 0.1; не настраивается |

### Приоритеты

| Приоритет | Источник | Поведение |
| --- | --- | --- |
| 2 | тайл маршрута | базовый |
| 3 | старт/конец шага | перекрывает маршрут |

Позиция NPC не участвует в приоритетах `TileStates`: `NpcPositionColors` рисуется отдельным проходом после маршрута, поэтому не пропадает на тайле, который одновременно принадлежит маршруту.

`MarkTile` заменяет цвет только если новый приоритет **больше** текущего:

```csharp
if (!TileStates.TryGetValue(tile, out var cur) || cur.Priority < priority)
    TileStates[tile] = (cur.Original, color, priority);
```

`RestorePosition(tile)` убирает только временный цвет позиции; маршрутный тайл под ним остаётся.

### Методы

| Метод | Описание |
| --- | --- |
| `MarkTile(tile, color, priority)` | пометить тайл |
| `MarkNpcPosition(tile, color)` | позиция NPC отдельным слоем |
| `RegisterOwner(tile, npc, timeInfo)` | добавить владельца без дубликатов |
| `RestorePosition(tile)` | стереть позиционный тайл |
| `DrawAll(batch, camera)` | заливка только видимых тайлов и стрелок; вызывается до мира для слоя «как пол» или после мира для верхнего слоя |
| `DrawGrid(batch, camera)` | сетка только видимых тайлов |
| `Clear()` | очистка тайлов, владельцев, стрелок, цветов NPC и кэша сетки |

### Вёдра тайлов

`TileBuckets.KeyOfTile` режет карту на квадраты `TileBuckets.Size` (8×8) и даёт ключ ведра; ключ — это пара номеров ведра в одном `long`, без аллокации. `DrawAll` собирает тайлы только из вёдер, пересекающих вьюпорт (`CollectVisible`), а не перебирает всю карту:

```csharp
for (int by = topBucket; by <= bottomBucket; by++)
    for (int bx = leftBucket; bx <= rightBucket; bx++)
        if (buckets.TryGetValue(TileBuckets.Key(bx, by), out var tiles)) ...
```

Ведро хранит только помеченные тайлы, поэтому промахов по пустым клеткам нет: кадр стоит O(видимые тайлы + число вёдер вьюпорта). Индекс поддерживают `MarkTile`, `MarkStepArrow` и `MarkNpcPosition` (тайл попадает в ведро только при первом появлении) и `RestorePosition` (удаляет пустое ведро); `ClearState` чистит его вместе с самими словарями, а общий буфер кадра `_visibleTiles` переиспользуется по слоям. Размеры карты для сетки кэшируются по имени локации (`_cachedGridLocation`, `_cachedGridWidth/Height`).

Перед изменением состояния и в `DrawAll`/`DrawGrid` вызывается `EnsureLocation()`: при смене `Game1.currentLocation` он сразу очищает тайлы, владельцев, стрелки и цвета NPC. Поэтому старые координаты не остаются на новой карте, даже если событие варпа пропущено; `Clear()` делает то же самое принудительно.

## TooltipRenderer

Тултип при наведении на тайл маршрута. Вызывается каждый кадр из `OnRenderedWorld`, но только когда меню не открыто.

```text
тайл под курсором = (viewport + mouse) / tileSize
если в TileOwners нет записей → ничего не рисовать и забыть окно списка
иначе:
   страница = 3 NPC начиная с TooltipPaging.Start(_page) (_page сбрасывается при смене тайла)
   для каждого на странице: "Имя" или "Имя (09:30)"
       + " [Выбран]" после имени, если NPC выбран для отслеживания
       + ближайшая запись расписания (ScheduleDisplayHelper)
   если страниц больше одной → строка "(1/2)" сверху
   + подсказка "[MouseMiddle] Open inspector"
   → своя плашка: drawTextureBox + menuTexture, строки рисуются по одной
   → у следующей остановки серая стрелка высотой с заглавную букву
```

| Деталь | Реализация |
| --- | --- |
| Ограничение | `MaxRows = 3`; `_page` зажимается через `TooltipPaging.ClampPage` |
| Листание | `HandleWheel(x, y, delta)` из `Helper.Events.Input.MouseWheelScrolled`; достаточно наведения на тайл (`_hoveringTile`) — плашка смещена от курсора |
| Стрелки | две серые стрелки `Cursors (421,459/472)` в правом столбце: верхняя при `_page > 0`, нижняя при `(_page + 1) * MaxRows < Count` |
| Счётчик | `(1/9)` — страница и число страниц по три NPC; для 28 NPC получается `(1/10)`. Многоточия нет |
| Стрелка | обычный текстовый глиф в строке локализации, без ручной отрисовки |
| Разделитель | подсказка об инспекторе отделена отступом 12 px, без плашки |
| Скрытие | `OnRenderedWorld` не вызывает `Draw`, если `Game1.activeClickableMenu != null` — тултип не рисуется поверх меню |
| Буфер строк | `List<string> _lines` очищается и переиспользуется, не создаётся каждый кадр |
| Поиск NPC | линейный по `_registry.GameNpcs` |
| Ошибки | `try/catch` с `LogLevel.Trace` |
| Строки | `tooltip.inspector`, `tooltip.selected`, `tooltip.nextAt` из i18n |
| Выбор | `ModState.SelectedNpcNames` (состояние экрана): выбранному NPC дописывается `tooltip.selected` — `[Выбран]` — сразу после имени, перед временем отрезка |
| Следующая точка | `GetNextDestinationLabel`: ближайшая будущая запись `npc.Schedule`, одна строка на NPC |

> [!tip] Тултип и инспектор используют один источник
> И `TooltipRenderer`, и `TileInspectMenu` читают `TileRenderer.TileOwners` — поэтому «кто на тайле» всегда согласован между подсказкой и меню.

## Связанные заметки

- [[RouteRenderer]]
- [[TileInspectMenu]]
- [[Производительность и кэши]]
- [[Формат i18n и локализация]]
