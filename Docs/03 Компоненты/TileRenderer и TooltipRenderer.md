---
tags:
  - npctracker/component
  - npctracker/rendering
type: component
file: NpcTrackerMod/Rendering/TileRenderer.cs, NpcTrackerMod/Rendering/TooltipRenderer.cs
aliases:
  - TileRenderer
  - TooltipRenderer
updated: 2026-11-09
status: stable
---

# TileRenderer и TooltipRenderer

## TileRenderer

Примитивы рисования: цветные тайлы и сетка. Логики NPC нет — он не знает, **почему** тайл помечен.

### Состояние

| Структура | Смысл |
| --- | --- |
| `TileStates: Dictionary<Point, (Color Original, Color Current, int Priority)>` | тайлы к заливке |
| `NpcPositionColors: Dictionary<Point, Color>` | временный цвет позиции NPC (перекрывает `Current`) |
| `TileOwners: Dictionary<Point, List<(NpcName, TimeInfo)>>` | кто проходит через тайл, для тултипа и инспектора |
| `RouteAlpha` (private const) | фиксированная прозрачность заливки 0.1; не настраивается |

### Приоритеты

| Приоритет | Источник | Поведение |
| --- | --- | --- |
| 1 | позиция NPC | перекрывается любым маршрутным тайлом |
| 2 | тайл маршрута | базовый |
| 3 | старт/конец шага | перекрывает всё |

`MarkTile` заменяет цвет только если новый приоритет **больше** текущего:

```csharp
if (!TileStates.TryGetValue(tile, out var cur) || cur.Priority < priority)
    TileStates[tile] = (cur.Original, color, priority);
```

`RestorePosition(tile)` убирает временный цвет и удаляет тайл целиком, только если он был **только** позицией (`Priority == 1`).

### Методы

| Метод | Описание |
| --- | --- |
| `MarkTile(tile, color, priority)` | пометить тайл |
| `MarkNpcPosition(tile, color, priority)` | позиция NPC |
| `RegisterOwner(tile, npc, timeInfo)` | добавить владельца без дубликатов |
| `RestorePosition(tile)` | стереть позиционный тайл |
| `DrawAll(batch, camera)` | заливка только видимых тайлов |
| `DrawGrid(batch, camera)` | сетка только видимых тайлов |
| `Clear()` | очистка тайлов, владельцев и кэша сетки |

### Отсечение по вьюпорту

```csharp
int vpLeft = (int)(camera.X / TileSize) - 1;
int vpRight = (int)((camera.X + Game1.viewport.Width) / TileSize) + 1;
if (tx < vpLeft || tx > vpRight || ty < vpTop || ty > vpBottom) continue;
```

Даёт O(видимые тайлы) вместо O(все зарегистрированные). Размеры карты для сетки кэшируются по имени локации (`_cachedGridLocation`, `_cachedGridWidth/Height`).

> [!note] `Clear()` не сбрасывает `NpcPositionColors`
> Поэтому `ModEntry.ClearDay()` чистит этот словарь отдельно. Если добавляете новый сброс — проверяйте оба места.

## TooltipRenderer

Тултип при наведении на тайл маршрута. Вызывается каждый кадр из `OnRenderedWorld`, но только когда меню не открыто.

```text
тайл под курсором = (viewport + mouse) / tileSize
если в TileOwners нет записей → ничего не рисовать и забыть окно списка
иначе:
   окно = 3 NPC начиная с _scrollOffset (сбрасывается при смене тайла)
   для каждого в окне: "Имя" или "Имя (09:30)"
       + следующая точка расписания (ScheduleDisplayHelper)
   если NPC больше трёх → строка "..."
   + подсказка "[MouseMiddle] Open inspector"
   → своя плашка: drawTextureBox + menuTexture, строки рисуются по одной
   → сверху «(номер первого видимого/всего)», если NPC больше трёх
   → у следующей остановки серая стрелка высотой с заглавную букву
```

| Деталь | Реализация |
| --- | --- |
| Ограничение | `MaxRows = 3`; `_scrollOffset` зажимается в `0…Count-3` |
| Прокрутка | `HandleWheel(x, y, delta)` из `Helper.Events.Input.MouseWheelScrolled`; достаточно наведения на тайл (`_hoveringTile`) — плашка смещена от курсора |
| Стрелки | серые `mouseCursors` в правых углах плашки: верхняя при `_scrollOffset > 0`, нижняя при `_scrollOffset + 3 < Count` |
| Счётчик | `(1/9)` — страница и число страниц по три NPC; для 28 NPC получается `(1/10)`. Многоточие не дублирует счётчик |
| Стрелки страниц | две серые стрелки `Cursors (421,459/472)` в правом столбце: сверху и снизу плашки |
| Стрелка | обычный текстовый глиф в строке локализации, без ручной отрисовки |
| Разделитель | подсказка об инспекторе отделена отступом 12 px, без плашки |
| Скрытие | `OnRenderedWorld` не вызывает `Draw`, если `Game1.activeClickableMenu != null` — тултип не рисуется поверх меню |
| Буфер строк | `StringBuilder _sb` переиспользуется, не создаётся каждый кадр |
| Поиск NPC | линейный по `_registry.GameNpcs` |
| Ошибки | `try/catch` с `LogLevel.Trace` |
| Строки | `tooltip.inspector`, `tooltip.nextAt` из i18n |

> [!tip] Тултип и инспектор используют один источник
> И `TooltipRenderer`, и `TileInspectMenu` читают `TileRenderer.TileOwners` — поэтому «кто на тайле» всегда согласован между подсказкой и меню.

## Связанные заметки

- [[RouteRenderer]]
- [[TileInspectMenu]]
- [[Производительность и кэши]]
- [[Формат i18n и локализация]]
