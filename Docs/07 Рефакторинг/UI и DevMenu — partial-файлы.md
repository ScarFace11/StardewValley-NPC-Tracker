---
tags:
  - npctracker/refactoring
type: refactoring
file: NpcTrackerMod/UI/, NpcTrackerMod/Dev/, NpcTrackerMod/ModEntry.Screen*.cs
aliases:
  - UI partial
  - DevMenu partial
updated: 2026-12-04
---

# UI и DevMenu — partial-файлы

Механические разбиения крупных исходников: текст перенесён диапазонами строк, сигнатуры и порядок вызовов не менялись. Каждый шаг проверен сборкой и полным прогоном тестов; UI проверяется компиляцией.

## TrackingMenu

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `TrackingMenu.cs` | 612 | каркас, вкладки, скролл окна, отрисовка |
| `TrackingMenu.Input.cs` | 399 | клики, клавиши, колесо, геймпад, размер окна |
| `TrackingMenu.Focus.cs` | 367 | фокус геймпада и клавиатуры, `RebuildInteractive` |
| `TrackingMenu.DrawHelpers.cs` | 128 | палитра SDV, стрелки, разделители, центрирование и усечение текста |
| `TrackingMenu.InfoTab.cs` | 376 | состояние мира, сеть, статистика, источники и подсказка Info |
| `TrackingMenu.NpcTab.cs` + `.Draw.cs` | 286 + 412 | поля, поиск и фильтры; отрисовка шапки, списка и подсказок |
| `TrackingMenu.NpcTab.Input.cs` + `.Dropdown.cs` | 296 + 236 | клики, клавиатура, выбор жителей; выпадающие фильтр модов/сортировка |
| `TrackingMenu.RoutesTab.cs` + `.Draw.cs` | 542 + 192 | маршруты, режимы и клики; отрисовка режимов, карточки шага и таймлайна |
| `TrackingMenu.RoutesTab.Steps.cs` + `.Steps.Draw.cs` | 615 + 196 | выбор NPC и варианта; отрисовка полей, списков и иконок |
| `TrackingMenu.RoutesTab.Icons.cs` | 201 | иконки вариантов и сезонов |
| `TrackingMenu.SettingsTab.cs` + `.Layout.cs` | 313 + 329 | поля, геометрия и уведомления; раскладка секций, прокрутка и палитра |
| `TrackingMenu.SettingsTab.Draw.cs` + `.Input.cs` | 398 + 288 | отрисовка раздела; клики, выбор цвета и сброс |
| `MainTab/TrackingMenu.MainTab.cs` + `.Layout.cs` + `.Modes.cs` | 157 + 215 + 313 | каркас вкладки, геометрия, режимы и время |
| `MainTab/TrackingMenu.MainTab.Data.cs` + `.Card.cs` + `.List.cs` | 445 + 243 + 282 | данные и кадр, карточка, список и поиск |
| `MainTab/TrackingMenu.MainTab.Rows.cs` + `.Labels.cs` + `.Actions.cs` | 323 + 99 + 389 | строки, подписи, действия и интерактив |
| `MainTab/TrackingMenu.MainTab.Clicks.cs` + `.Location.cs` + `.Location.Dropdown.cs` | 203 + 474 + 557 | клики вкладки; режим «По локации» и его список |

`MainTab` уже был разложен по темам (`Layout`, `Modes`, `Data`, `Card`, `List`, `Rows`, `Labels`, `Actions`, `Clicks`); новые файлы продолжают то же правило: один partial-класс, общее состояние.

## TileInspectMenu

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `TileInspectMenu.cs` | 688 | каркас, вкладки, карточки-контейнеры |
| `TileInspectMenu.Layout.cs` | 250 | высоты карточек, пиксельная прокрутка и полоса |
| `TileInspectMenu.Preview.cs` | 254 | превью карты и позиция |
| `TileInspectMenu.Cards.cs` | 207 | карточки NPC |
| `TileInspectMenu.Schedule.cs` | 350 | расписание и шаги |
| `TileInspectMenu.Input.cs` | 189 | клики, клавиши, геймпад |

## DevMenu

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `Dev/DevMenu.cs` | 380 | F8-обработчик, layout, вкладки, кнопки, ввод |
| `Dev/DevMenu.Diagnostics.cs` | 184 | статистика источников и портретов, логи маршрута и снимка |
| `Dev/DevMenu.Tools.cs` | 168 | телепорт к NPC/началу/концу/разрыву, `DrawDevOverlay` |
| `Dev/DevMenu.Draw.cs` | 245 | отрисовка четырёх вкладок и общие примитивы |

`DevMenu.Draw.cs` объявляет `private sealed partial class DevMenu`; база `IClickableMenu` указана в основной части.

## ModEntry.Screen

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `ModEntry.Screen.cs` | 453 | выбор на карте, открытие меню, refresh/reset, инспектор, источники, `ClearDay` |
| `ModEntry.Screen.Map.cs` | 299 | оверлей карты: маршруты до легенды, легенда, прокрутка/перетаскивание, тултип |
| `ModEntry.Screen.WarpGraph.cs` | 58 | debug-граф варпов и тайлы выбранного маршрута |

## Проверка

Release-сборка: 0 ошибок, 0 предупреждений. Тесты: 786/786. В игре не проверялось — поведение не менялось.

## Связанные заметки

- [[TrackingMenu]]
- [[ModEntry — partial-файлы]]
- [[Индекс рефакторинга]]
