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
| `TrackingMenu.cs` | 640 | каркас, вкладки (Info только в Debug), скролл окна, отрисовка; действие сброса выбора из `ModEntry` |
| `TrackingMenu.Input.cs` | 410 | клики, клавиши, колесо, геймпад, размер окна |
| `TrackingMenu.Focus.cs` | 392 | фокус геймпада и клавиатуры, `RebuildInteractive` |
| `TrackingMenu.DrawHelpers.cs` | 128 | палитра SDV, стрелки, разделители, центрирование и усечение текста |
| `TrackingMenu.InfoTab.cs` | 355 | вкладка «Инфо» целиком под `#if DEBUG`: состояние мира, статистика, источники и подсказка |
| `TrackingMenu.NpcTab.cs` + `.Draw.cs` | 304 + 372 | поля, поиск и фильтры; отрисовка шапки, списка и подсказок |
| `TrackingMenu.NpcTab.Input.cs` + `.Dropdown.cs` | 278 + 234 | клики, клавиатура, выбор жителей; выпадающие фильтр модов/сортировка |
| `TrackingMenu.RoutesTab.cs` + `.Draw.cs` | 682 + 220 | маршруты, режимы и клики; отрисовка режимов, карточки шага и таймлайна |
| `TrackingMenu.RoutesTab.Steps.cs` + `.Steps.Draw.cs` | 616 + 196 | выбор NPC и варианта; отрисовка полей, списков и иконок |
| `TrackingMenu.RoutesTab.Icons.cs` | 201 | иконки вариантов и сезонов |
| `TrackingMenu.SettingsTab.cs` + `.Layout.cs` | 236 + 308 | поля, геометрия, состояние сети; раскладка секций, прокрутка и палитра |
| `TrackingMenu.SettingsTab.Draw.cs` + `.Input.cs` | 319 + 278 | отрисовка раздела; клики, выбор цвета и сброс |
| `MainTab/TrackingMenu.MainTab.cs` + `.Layout.cs` + `.Modes.cs` | 165 + 253 + 299 | каркас вкладки, геометрия, режимы и время |
| `MainTab/TrackingMenu.MainTab.Data.cs` + `.Card.cs` + `.List.cs` | 461 + 275 + 250 | данные и кадр, карточка, список и поиск |
| `MainTab/TrackingMenu.MainTab.Rows.cs` + `.Labels.cs` + `.Actions.cs` | 345 + 82 + 388 | строки, подписи, действия и интерактив |
| `MainTab/TrackingMenu.MainTab.Clicks.cs` + `.Location.cs` + `.Location.Dropdown.cs` | 238 + 451 + 576 | клики вкладки; режим «По локации» и его список |

`MainTab` уже был разложен по темам (`Layout`, `Modes`, `Data`, `Card`, `List`, `Rows`, `Labels`, `Actions`, `Clicks`); новые файлы продолжают то же правило: один partial-класс, общее состояние.

## TileInspectMenu

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `TileInspectMenu.cs` | 925 | каркас, вкладки, карточки-контейнеры |
| `TileInspectMenu.Layout.cs` | 251 | высоты карточек, пиксельная прокрутка и полоса |
| `TileInspectMenu.Preview.cs` | 286 | превью карты и позиция |
| `TileInspectMenu.Cards.cs` | 209 | карточки NPC |
| `TileInspectMenu.Schedule.cs` | 358 | расписание и шаги |
| `TileInspectMenu.Input.cs` | 200 | клики, клавиши, геймпад |
| `TileInspectMenu.Style.cs` | 347 | кнопка оформления маршрута, пиксельная стрелка и глаз, список образцов |
| `TileInspectMenu.Alerts.cs` | 355 | значок-колокол, плашка порога и одна кнопка состояния на карточке, личный порог в конфиге |

## DevMenu

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `Dev/DevMenu.cs` | 371 | F8-обработчик, layout, вкладки, кнопки, ввод |
| `Dev/DevMenu.Diagnostics.cs` | 188 | статистика источников и портретов, логи маршрута и снимка |
| `Dev/DevMenu.Tools.cs` | 168 | телепорт к NPC/началу/концу/разрыву, `DrawDevOverlay` |
| `Dev/DevMenu.Draw.cs` | 247 | отрисовка четырёх вкладок и общие примитивы |

`DevMenu.Draw.cs` объявляет `private sealed partial class DevMenu`; база `IClickableMenu` указана в основной части.

## ModEntry.Screen

| Файл | Строк | Что внутри |
| --- | --- | --- |
| `ModEntry.Screen.cs` | 546 | выбор на карте, открытие меню, общий `ResetNpcSelection`, перечитка конфига, refresh, инспектор, источники, `ClearDay` |
| `ModEntry.Screen.Map.cs` | 646 | оверлей карты: маршруты до панели, панель выбора с поиском, прокрутка/перетаскивание, тултип |
| `ModEntry.Screen.WarpGraph.cs` | 58 | debug-граф варпов и тайлы выбранного маршрута |

## Проверка

Release-сборка: 0 ошибок, 0 предупреждений. Тесты: 844/844. В игре не проверялось — поведение не менялось.

## Связанные заметки

- [[TrackingMenu]]
- [[ModEntry — partial-файлы]]
- [[Индекс рефакторинга]]
