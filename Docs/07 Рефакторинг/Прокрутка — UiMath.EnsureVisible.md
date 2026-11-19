---
tags:
  - npctracker/refactoring
  - npctracker/ui
type: refactoring
file: NpcTrackerMod/UI/UiMath.cs
aliases:
  - UiMath.EnsureVisible
  - Прокрутка под фокус
updated: 2026-11-12
---

# Прокрутка — UiMath.EnsureVisible

> [!note] `EnsureVisible` сейчас не вызывается в рабочем коде
> После перехода на пиксельную прокрутку `TileInspectMenu.EnsureSnapCardVisible` считает цель через `CardContentTop`/`CardSlotHeight` и `ContentHeight`, а не через номер строки. `UiMath.EnsureVisible` остаётся общей утилитой для будущих строковых списков и покрыта тестами; других production-вызовов нет.

**Файл:** `NpcTrackerMod/UI/UiMath.cs`
**Тесты:** `NpcTrackerMod.Tests/UiMathEnsureVisibleTests.cs` (6)
**Исторический вызывающий код:** `NpcTrackerMod/UI/TileInspectMenu.cs`

## Что было

`TileInspectMenu.EnsureSnapCardVisible()` считал прокрутку вручную, рядом с UI-состоянием:

```csharp
int card      = _snapIndex / 2;
int maxOffset = Math.Max(0, _npcData.Count - VisibleCards);
int newOffset = _scrollOffset;

if (card < _scrollOffset)              newOffset = card;
else if (card >= _scrollOffset + VisibleCards)
    newOffset = card - VisibleCards + 1;

newOffset = MathHelper.Clamp(newOffset, 0, maxOffset);
```

Формула нужна и другим спискам, а проверить её можно было только запуском игры.

## Что стало

```csharp
public static int EnsureVisible(int offset, int index, int visible, int itemCount)
```

Правила:

| Ситуация | Результат |
| --- | --- |
| элемент уже в окне | `offset` не меняется |
| элемент выше окна | прокрутка встаёт на элемент |
| элемент ниже окна | прокрутка встаёт так, чтобы элемент был последним видимым |
| элемент последний, окно близко к концу | смещение зажимается до `ScrollMax` |
| всё помещается | `0` |
| пустой список | `0` |
| `index < 0` | только зажим текущего смещения |

## Текущее состояние вызывающего кода

`TileInspectMenu.EnsureSnapCardVisible` больше не вызывает `UiMath.EnsureVisible`: после перехода на пиксельную прокрутку он работает с `_scrollTarget`, `CardContentTop(card)` и `ContentHeight`. Строковый пример ниже — исторический, а не текущий код:

```csharp
// Было до пиксельной прокрутки; сейчас этот вызов не используется.
int card      = _snapIndex / 2;
int newOffset = UiMath.EnsureVisible(_scrollOffset, card, VisibleCards, _npcData.Count);
if (newOffset == _scrollOffset) return;
```

`MathHelper.Clamp` и локальная `maxOffset` убраны — зажим теперь внутри `EnsureVisible` (через `ScrollMax`/`Clamp`). Пересборка интерактивных регионов после смены смещения осталась прежней.

> [!tip] Если helper не понадобится
> `UiMath.EnsureVisible` и `UiMathEnsureVisibleTests` можно удалить одним изменением: в production у него нет вызовов.

## Тесты

`UiMathEnsureVisibleTests`: элемент в окне, выше, ниже, последний с зажимом, всё помещается, пустой список.
