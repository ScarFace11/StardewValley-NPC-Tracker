---
tags:
  - npctracker/component
  - npctracker/data
type: component
file: NpcTrackerMod/Core/TilePoint.cs, LocalizationHelper.cs, ScheduleDisplayHelper.cs
aliases:
  - TilePoint
  - LocalizationHelper
  - ScheduleDisplayHelper
updated: 2026-11-06
status: stable
---

# TilePoint и утилиты Core

Три небольших типа `Core/`, которые используются несколькими подсистемами.

## TilePoint (`Core/TilePoint.cs`)

```csharp
public struct TilePoint : IEquatable<TilePoint>
{
    public int X { get; set; }
    public int Y { get; set; }
    public override int GetHashCode() => (X * 397) ^ Y;
    public override string ToString() => $"({X}, {Y})";
}
```

| Свойство | Значение |
| --- | --- |
| Смысл | координата тайла на карте |
| Зачем | заменить `Microsoft.Xna.Framework.Point` на слое данных |
| Почему `struct` | значение-тип, дешёвое хеширование в `HashSet` |
| Почему не `Point` | XNA-тип тянет зависимость в DTO и тесты |

> [!important] Граница конвертации
> XNA `Point` появляется только на границе рендеринга: `new Point(coord.X, coord.Y)` внутри `RouteRenderer`/`TileRenderer`. Обратной конвертации в данные быть не должно.

Равенство и хеш-код покрыты тестами (`TilePoint_EqualityAndHashCode`, `TilePoint_HashSet_KeySemantics`).

## LocalizationHelper (`Core/LocalizationHelper.cs`)

```csharp
public static string Get(ITranslationHelper i18n, string key, object tokens = null)
```

- `i18n == null` → возвращает `key` (никогда не бросает).
- Ключ не найден → возвращает `key`.
- `tokens` → `i18n.Get(key, tokens)` для `{{placeholder}}`.

Единая точка получения строк: UI и рендеринг не вызывают `ITranslationHelper` напрямую (кроме `TrackingMenu.T`/`TileInspectMenu.T`, которые делегируют сюда же).

> [!tip] Правило
> Никаких строк интерфейса в коде — только ключи из [[Формат i18n и локализация|i18n]] (исключение: отладочные сообщения `Monitor.Log`).

## ScheduleDisplayHelper (`Core/ScheduleDisplayHelper.cs`)

```csharp
public static string GetNextDestinationLabel(NPC npc, ITranslationHelper i18n)
```

Возвращает локализованную строку `→ Saloon at 12:00` (`tooltip.nextAt`) для **ближайшей будущей** записи `npc.Schedule`, либо `null` если:

- расписание пустое/`null`;
- нет записей позже `Game1.timeOfDay`.

Алгоритм — линейный поиск минимального ключа `> currentTime`, без LINQ и сортировки.

| Где используется | Зачем |
| --- | --- |
| `TooltipRenderer.Draw` | подсказка под именем NPC на тайле |
| `TileInspectMenu.DrawCard` | строка «следующий пункт» в карточке |

Общий хелпер нужен, чтобы оба места не разъехались в форматировании и обработке краевых случаев.

## Связанные заметки

- [[NpcPathStore]]
- [[RouteSnapshot]]
- [[Формат i18n и локализация]]
- [[TileRenderer и TooltipRenderer]]
