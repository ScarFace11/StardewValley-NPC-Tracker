---
tags:
  - npctracker/refactoring
type: refactoring
file: NpcTrackerMod/UI/UiTheme.cs
aliases:
  - UI — разбиение MenuComponents
updated: 2026-11-14
status: done
---

# UI — разбиение MenuComponents

## Что было

`UI/MenuComponents.cs` занимал 633 строки и содержал одиннадцать независимых типов: три способа рисовать аватар, обрезку и отрисовку текста, кеш измерения, палитру, геометрию кнопки и перечисление статуса NPC. Файл был общим контейнером, а не компонентом: его части не разделяли состояние и не зависели друг от друга.

## Что стало

| Файл | Ответственность |
| --- | --- |
| `UI/NpcPortraitDrawing.cs` | `PortraitDraw`, `NpcFaceDraw`, `NpcAvatarDraw`: выбор и отрисовка аватара |
| `UI/UiText.cs` | `UiTextFit`, `UiTextAlign`, `UiText`: обрезка, выравнивание и tooltip |
| `UI/UiMeasure.cs` | `UiMeasure`: кеш ширин `SpriteFont.MeasureString` |
| `UI/UiTheme.cs` | `UiTheme`: панели, кнопки, вкладки, поля, скроллбар и текст |
| `UI/UiColors.cs` | `UiColors`: палитра меню и инспектора |
| `UI/UiButton.cs` | `UiButton`: ширина кнопки по подписи |
| `UI/NpcStatus.cs` | `NpcStatus`: статус NPC для сортировки списка |

## Что не менялось

- Пространство имён осталось `NpcTrackerMod.UI`.
- Имена, сигнатуры, модификаторы доступа и реализации типов не менялись.
- Порядок отрисовки, координаты, цвета, шрифты и тексты не менялись.
- Новых зависимостей и абстракций нет.

## Проверка

- Сборка мода: 0 ошибок, 0 предупреждений.
- Тесты: 444/444.
- UI-код проверен компиляцией; игра не запускалась.

## Связанные заметки

- [[UI-стили]]
- [[TileInspectMenu]]
- [[TrackingMenu]]
