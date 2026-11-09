---
tags:
  - npctracker/component
  - npctracker/ui
type: component
file: NpcTrackerMod/UI/TrackingMenu.cs (+ DrawHelpers, MainTab, NpcTab, SettingsTab, InfoTab)
aliases:
  - TrackingMenu
  - Главное меню
updated: 2026-11-06
status: watch
---

# TrackingMenu

Главное меню мода: `partial class TrackingMenu : IClickableMenu`, 4 боковые вкладки.

| Файл | Содержимое |
| --- | --- |
| `TrackingMenu.cs` | каркас, вкладки, скролл окна, ввод, геймпад |
| `TrackingMenu.DrawHelpers.cs` | палитра цветов SDV, `DrawArrow`, `DrawDivider`, `DrawCentered`, `TruncateToWidth`, `DrawKV`, `GetNpcStatus`, `FormatGameTime` |
| `TrackingMenu.MainTab.cs` | чекбоксы режимов, навигатор шагов, таймлайн, чипы вариантов |
| `TrackingMenu.NpcTab.cs` | поиск, фильтры-чипы, список NPC, сброс выбора |
| `TrackingMenu.SettingsTab.cs` | клавиши, цвета, прозрачность, палитра, сброс |
| `TrackingMenu.InfoTab.cs` | состояние мира, статистика, источники, подсказка |

> [!warning] `partial` ≠ независимые компоненты
> Все шесть файлов — **один класс** с общим состоянием. Не добавлять между ними «интерфейсы» и не считать их отдельными сервисами.

## Геометрия

| Константа | Значение |
| --- | --- |
| `BOX_W` / `BOX_H` | 580 × 660 |
| `TAB_W` / `TAB_H` / `TAB_GAP` | 58 / 110 / 6 |
| `PAD` | 22 |
| `NPC_ROW_H` / `NpcVisibleRows` | 38 / вычисляется по высоте окна |

`InitPosition()` центрирует окно; если `BOX_H` выше вьюпорта, окно прижимается к верху, а справа появляется собственная полоса прокрутки (`_menuScroll`, `MaxMenuScroll`, `DrawMenuScrollbar`).

## Состояние класса

| Поле | Назначение |
| --- | --- |
| `_activeTab`, `_tabLabels` | текущая вкладка и её локализованные названия |
| `_mainTracker`, `_mainGrid`, `_mainStep`, `_mainLocations`, `_mainRoute` | вкладка Main: кнопки-эффекты и переключатели из двух вариантов |
| `_npcSearch`, `_searchFocused`, `_npcModFilter`, `_availableOnly`, `_npcScrollOffset`, `_filteredNpcs` | фильтры NPC; курсор в поле поиска мигает раз в полсекунды |
| `_modGroups`, `_portraitCache`, `_npcInfoCache` | кэши вкладки NPC: группы модов для выпадающего фильтра, портреты и статусы (пересобираются в `RebuildNpcFilter`) |
| `_rebindTarget` | ожидание новой клавиши |
| `_timeFilterIndex` (фильтр времени на «Главном»), `_routeColorIndex`, `_positionColorIndex`, `_customRouteColor/_customPosColor`, `_pickingColor` | UI-состояние настроек |
| `_draggingSlider`, `_draggingAlpha`, `_draggingMenuScroll` | drag-состояния |
| `_interactive`, `_snapIndex`, `_gamepadActive` | фокус геймпада |
| `_hoverText` | тултип текущего кадра |
| `_sourceGroupCache`, `_sourceGroupCacheCount` | кэш группировки источников (Info) |

`RebuildNpcFilter` только собирает строки из кешей (`BuildNpcRows`) и отдаёт их в `NpcListQuery.FilterAndSort`: поиск, фильтры и порядок проверяются тестами без игры ([[Список NPC — NpcListQuery]]).

## Вкладка Main

5 чекбоксов в фиксированном порядке (индекс → подсказка):

| # | Флаг | i18n-подсказка |
| --- | --- | --- |
| 0 | `EnableDisplay` | `main.enable.tip` |
| 1 | `DisplayGrid` | `main.grid.tip` |
| 2 | `SwitchTargetLocations` | `main.allLocations.tip` |
| 3 | `SwitchGlobalNpcPath` | `main.globalRoute.tip` |
| 4 | `RouteStepMode` | `main.stepMode.tip` |

При включении/выключении режимов выполняется сброс: `TileRenderer.Clear()`, `SwitchGetNpcPath = true`, сброс выбора/варианта (для step mode).

Навигатор шагов виден при `RouteStepTotal > 0`, выбранном NPC и выключенном global route (значение заполняет `RouteStepInfo.Refresh`, а не рендерер — работает и при выключенном отображении):

- стрелки ◄ ► — `ChangeStep(±1)`;
- таймлайн (`TimelineRect`) — клик по позиции → `ChangeStepTo(idx)`;
- сверху подпись `main.stepOf` и ключ расписания.

В мультиплеере над первым флажком справа выводится состояние синхронизации (`main.sync.*`): ожидание хоста, синхронизировано или локальный фолбэк.

Чипы вариантов (`ComputeVariantChipRects`): первый — «Today» (`null`), далее все `NpcVariantKeys` с переносом строк. Клик → `SelectVariant(key)` → `SwitchBuildVariant = true` → построение в `ModEntry`.

## Вкладка NPC

Строка NPC может нести метку `?`: янтарная — расписание зависит от непроверяемого условия (`NpcRegistry.ApproximatePaths`, заполняется в `CustomScheduleLoader`), серая — маршрута нет вовсе (имя отсутствует одновременно в `DayPaths`, `TimedDayPaths` и `GlobalPaths`).

Тултип есть у каждой строки, но не повторяет то, что видно: обрезанное имя или локация, мод-источник, следующая остановка, причина `?` и подсказка про правый клик. Диагностика разрывов (`NpcPathStore.Breaks`) в списке не показывается — только на карте при `DebugRouteBreaks`.

| Элемент | Поведение |
| --- | --- |
| Поле поиска | ввод через `Window.TextInput`, до 30 символов, `|` как курсор |
| Фильтр модов | ванильный `OptionsDropDown`: «All mods» и по пункту на каждый источник; подписи усечены, а наведение на пункт показывает полное название в тултипе |
| Кнопка Reset | снимает весь выбор |
| Строки списка | статус-точка, портрет, имя, локация + время; левый клик — выбрать, правый — инспектор тайла с текущей клеткой NPC |
| Счётчик | `npc.count` или `npc.countFiltered` + `npc.selectedCount` |
| Скролл | колесо или полоса справа |

Статусы (`NpcStatus`) и цвета точки:

| Статус | Условие | Цвет |
| --- | --- | --- |
| `Available` | NPC в текущей локации | зелёный |
| `Unavailable` | время больше `TimeFilter` | оранжевый |
| `Offline` | NPC не в текущей локации / нет ссылки | серый |

`Leaving` объявлен в enum, но в текущей логике не выставляется.

### Подсказка строки

Один формат для всех NPC: имя, `Сейчас: <локация>`, `Источник: <мод / Жители деревни>`, `Далее: → <локация> в <время>`, пометки о приблизительном или пустом маршруте, `ПКМ — инспектор тайла`. Имя всегда первая строка, поэтому подсказка не начинается с локации.

Дубли ванильных и модовых записей (Marlon / MarlonFay) склеиваются по `NPC.displayName`: остаётся запись с построенным маршрутом. `LocationNames` живёт в `Core`, поэтому и подсказка строки, и `ScheduleDisplayHelper` показывают очищенные имена локаций.

## Вкладка Settings

| Секция | Элементы |
| --- | --- |
| Keybinds | 3 кнопки, ожидание клавиши (`settings.keybind.waiting`), `Esc` отменяет |
| Time filter | ◄ ► и слайдер `TimeSteps` (`-1`, `600…2600`) |
| Appearance | цвет маршрута, цвет позиции (◄ ► + свотч), прозрачность (`AlphaSteps` 0.1…1.0) |
| Palette | 36 HEX-цветов, 12×3, открывается по клику на свотч |
| Reset | `ModConfig.ResetToDefaults()` + сброс `TimeFilter`, альфы и тайлов |

Цветовой цикл: 9 именованных цветов + «Custom» (`CUSTOM_COLOR_INDEX = 9`), который хранит `#RRGGBB`.

## Вкладка Info

Секции: `info.currentState` (сезон/день/год/локация), `info.npcStats` (tracked / in location / selected + список), `info.bySource` (группы «источник → N NPC»), `info.tip`.

Группировка кэшируется и пересчитывается только при изменении `NpcModSource.Count`.

## Ввод

| Метод | Что делает |
| --- | --- |
| `receiveLeftClick` | закрытие, скролл окна, вкладки, клики активной вкладки |
| `receiveRightClick` | на вкладке NPC — инспектор тайла для строки под курсором (`ClickNpcRight` → `ModEntry.OpenInspectorForNpc`) |
| `leftClickHeld` / `releaseLeftClick` | drag слайдеров и скролла |
| `receiveKeyPress` | rebind, ввод поиска, `←`/`→` вкладки |
| `receiveScrollWheelAction` | шаги (Main), список (NPC), скролл окна |
| `receiveGamePadButton` | вкладки, перемещение фокуса, активация, закрытие |
| `gameWindowSizeChanged` | `InitPosition()` + `RebuildTab()` |

`SwitchTab` сохраняет `ModConfig.LastActiveTab` и вызывает `_saveConfig()`.

## Правила расширения

1. Новая функция → сначала определить **вкладку**.
2. UI не парсит, не pathfind'ит, не сериализует.
3. Сложная операция → выставить флаг в `ModState`, обработка в `ModEntry`/backend.
4. Новый элемент → добавить регион в `RebuildInteractive()`, иначе геймпад его не увидит.
5. Текст — только через `T("ключ")`, значения добавлять в оба файла i18n.

## Разделители и текст

Тонкие линии-разделители удалены: секции разделяются отступом и заголовками. Текст рисуется нативным шрифтом без тени через `UiTheme.DrawText`.

## Связанные заметки

- [[Интерфейс и навигация]]
- [[ModConfig и ModState]]
- [[TileInspectMenu]]
- [[Формат i18n и локализация]]
