---
tags:
  - npctracker/component
  - npctracker/state
type: component
file: NpcTrackerMod/ModConfig.cs, NpcTrackerMod/Core/ModState.cs
aliases:
  - ModConfig
  - ModState
updated: 2026-11-06
status: stable
---

# ModConfig и ModState

> [!warning] Не смешивать
> `ModConfig` — **настройки пользователя**, которые сохраняются на диск.
> `ModState` — **текущее состояние сессии**, которое живёт только в памяти.

## ModConfig (`ModConfig.cs`)

Сериализуется SMAPI в `config.json` через `Helper.ReadConfig<ModConfig>()` — при запуске в `ModEntry.Entry` и по команде `npctracker_reload` (`ModEntry.ReloadConfigCommand`). Перечитка не меняет объект: `Core/ConfigReload.Apply` переносит публичные свойства в тот же экземпляр, поэтому меню и рендереры сразу видят новые значения, а закрытые сеттеры (версии кешей) остаются на месте. Списки и словари сравниваются по содержимому: одинаковый `config.json` даёт 0 изменённых полей и не подменяет живые коллекции.

| Свойство | Тип | По умолчанию | Смысл |
| --- | --- | --- | --- |
| `MenuKey` | `SButton` | `G` | открыть меню |
| `DebugKey` | `SButton` | `Z` | dev-сборка: граф варпов и вывод варпов в лог |
| `SelectNpcKey` | `SButton` | `MouseMiddle` | инспектор тайла под курсором |
| `RouteColor` | `string` | `"Green"` | цвет маршрута в мире; карта NPC берёт цвет из спрайта жителя, палитра — запасной вариант |
| `PositionColor` | `string` | `"Blue"` | цвет позиции NPC |
| `LastActiveTab` | `int` | `0` | последняя вкладка меню по стабильному ID: 0 Main, 1 NPC, 2 Settings, 3 Info (только Debug), 4 Routes |
| `PerfDiagnostics` (только DEBUG) | `bool` | `false` | писать в лог замеры отрисовки и построения маршрутов; в Release-сборке поля нет |
| `FestivalRoutesGlobal` | `bool` | `true` | показывать фестивальные расписания (`NightMarket_3`, `NightMarket` и др.) в глобальном маршруте и списке шагов в любой день; `false` — только в день фестиваля |
| `ShowMapRoutes` | `bool` | `true` | маршруты NPC на игровой карте в `GameMenu` |
| `MapRoutesSingleColor` | `bool` | `false` | красить все маршруты на карте одним `RouteColor` вместо цветов по NPC; действует только при `ShowMapRoutes` |
| `MapRouteOffsetX` | `int` | `0` | ручной сдвиг маршрутов на карте по X в пикселях; входит в ключ оверлея |
| `MapRouteOffsetY` | `int` | `0` | ручной сдвиг маршрутов на карте по Y в пикселях; входит в ключ оверлея |
| `DrawRoutesOnTop` | `bool` | `false` | рисовать клетки поверх мира; `false` — до мира, как плитка пола |
| `ShowGameFaces` | `bool` | `false` | `true` — игровые лица из спрайта, `false` — портреты; в настройках галочка «Портреты NPC» использует обратное значение |
| `DebugRouteBreaks` | `bool` | `false` | красные кресты в точках обрыва дневного маршрута |
| `EnableRouteCache` | `bool` | `false` | кэш дневных и глобальных маршрутов после профилирования |
| `ShowTechnicalNames` | `bool` | `false` | диагностический режим: внутренние имена локаций и `UniqueID` модов вместо читаемых подписей |
| `DepartureAlertMinutes` | `int` | `30` | порог уведомления об уходе: 30, 60, 90 или 120 игровых минут, шаг совпадает с шагом игрового времени в 10 минут; ручное значение сводит `NearestAlertMinutes` через `AlertLimits.Nearest` (разница в `long`, без переполнения на `int.MinValue`) к ближайшему шагу `AlertMinuteSteps` |
| `QuietMode` | `bool` | `false` | не показывать уведомления об уходе |
| `DepartureAlertMutedNpcs` | `List<string>` | пусто | NPC, для которых уведомления отключены: переключает колокол в инспекторе |
| `NpcAlertMinutes` | `Dictionary<string, int>` | пусто | личный порог NPC; нет записи — действует `DepartureAlertMinutes`; читается `AlertMinutesFor` |

Методы:

- `ResetToDefaults()` — восстанавливает ключи, цвета, прозрачность, уведомления и диагностический режим (кнопка «Сбросить настройки»). `LastActiveTab` **не** сбрасывает.
- `static ParseColor(string name, Color fallback)` — именованные цвета (`green`, `blue`, `red`, `yellow`, `orange`, `purple`, `white`, `cyan`, `pink`) или HEX `#RRGGBB`; иначе `fallback`.

> [!note] Почему цвет — строка
> SMAPI-конфиг читается человеком и правится вручную; `Color` сериализовался бы как объект с полями `R/G/B/A`. Строка + `ParseColor` даёт и именованные значения, и HEX.

## ModState (`Core/ModState.cs`)

Единый контейнер runtime-состояния. Передаётся через конструкторы — **никаких статиков и синглтонов**.

> [!note] Один экземпляр на экран
> `ModEntry` хранит `PerScreen<ScreenRuntime>`; каждый экран сплитскрина получает собственный `ModState`, `TileRenderer`, `RouteRenderer`, `TooltipRenderer` и `NpcTracker`. Общими остаются только мир и маршруты: `NpcPathStore`, `NpcRegistry` и очередь построения.

### Экранное состояние

| Свойство | Смысл |
| --- | --- |
| `SelectedNpcNames` | выбранные на этом экране NPC |
| `SelectedNpcOrder` | порядок добавления в избранное: панель карты не сортирует выбранных по имени |

Выбор меняется только через `AddSelectedNpc`, `RemoveSelectedNpc`, `ClearSelectedNpcs` и `ReplaceSelectedNpcs`: они держат `SelectedNpcNames` и `SelectedNpcOrder` вместе, поэтому порядок не расходится с набором.
| `SelectedNpcVersion` | версия набора выбранных NPC для кешей карты |
| `CurrentNpcName` | последний выбранный NPC этого экрана |
| `QuietToday` | тишина до конца дня: сбрасывается на `DayStarted` и при загрузке сохранения, `QuietMode` не меняет |
| `CurrentNpcList` | NPC текущей локации игрока этого экрана |
| `StepNpcName` / `StepNpc` | NPC, чьи шаги показывает пошаговый режим: явный выбор, пока он ещё выбран, иначе `CurrentNpcName` |
| `PreviousLocationName` | локация последнего перестроения тайлов |
| `LastGlobalMode`, `LastAllLocations` | предыдущие значения режимов для их отслеживания |

### Фильтры списка NPC

`MainSearch`, `MainLocationSearch`, `MapSearch`, `NpcSearch`, `NpcModFilter`, `NpcAvailableOnly`, `NpcHideNoRoute`, `NpcOnlyIssues` и `NpcSortMode` живут здесь, а не в `NpcTableModel`: закрытие и повторное открытие меню не сбрасывают поиск, фильтры и сортировку. Флажки фильтров и режим сортировки — единственные поля этого блока, которые ещё и сохраняются между запусками: меню пишет их в `ModConfig.NpcAvailableOnly`/`NpcHideNoRoute`/`NpcOnlyIssues`/`NpcSortMode` через `SaveNpcFilters`, а конструктор восстанавливает из конфига; `NpcHideNoRoute` по умолчанию `false`. Выбранные NPC всегда идут первыми, отдельного флага больше нет.

### Оформление маршрута

`ModConfig.NpcRouteStyles` — словарь «имя NPC → оформление»: `unique` (свой стабильный цвет, тот же на карте и в мире) или `hidden` (маршрут не рисуется). Оба варианта действуют только пока NPC в `SelectedNpcNames`: `RouteStyle.Visible` возвращает `Default` для снятого NPC, поэтому запись хранится, но не красит карту вне избранного. Пишет его только `RouteStyle.Set` из инспектора тайла; значение по умолчанию удаляет запись. `NpcRouteStylesVersion` растёт при каждом изменении и входит в ключ кеша игровой карты.

`MapSearch` в `ModState` — поиск в панели выбора на карте мира; переживает закрытие карты, но не сохраняется в файл.

## Отображение

| Свойство | Смысл |
| --- | --- |
| `EnableDisplay` | показывать ли маршруты и позиции в мире; построение и оповещения от него не зависят |
| `DisplayGrid` | рисовать сетку тайлов |
| `SwitchTargetLocations` | учитывать NPC из всех локаций |
| `SwitchGlobalNpcPath` | показывать глобальный маршрут вместо дневного |
| `SwitchTargetNPC` | режим «только выбранные NPC» |
| `SwitchGetNpcPath` | требуется пересобрать/перерисовать тайлы |
| `NpcCount` | число NPC в локации (детектор изменений) |
| `NpcSelected` | индекс выбранного NPC в `CurrentNpcList` |
| `TimeFilter` | `-1` = весь день, иначе граница `HHmm` |

### Пошаговый режим

| Свойство | Смысл |
| --- | --- |
| `RouteStepMode` | режим включён |
| `RouteStepIndex` | текущий шаг (0-based) |
| `RouteStepSnapToTime` | запрос «начать с шага, который идёт сейчас»; ставится меню, сбрасывается в `RouteStepInfo.Refresh` |
| `RouteStepTotal` | всего шагов — **считает `Core.RouteStepInfo`** |
| `RouteStepTime` | игровое время шага — тоже `RouteStepInfo` |
| `RouteStepScheduleKey` | ключ отображаемого расписания — тоже `RouteStepInfo` |

### Варианты расписания

| Свойство | Смысл |
| --- | --- |
| `SelectedVariantKey` | выбранный ключ варианта (`null` = активное дневное расписание) |
| `SwitchBuildVariant` | запрос на построение варианта (обрабатывает `ModEntry`) |

### Прочее

- `ModConfig.DebugRouteBreaks` — красные кресты на точках обрыва дневного маршрута (`NpcPathStore.Breaks`); по умолчанию выключено, чекбокса в меню нет — только `config.json`.
- `ModConfig.ShowTechnicalNames` — диагностический режим без отдельного декора: локации показываются внутренним именем, источники — `UniqueID` мода.

- `NpcPreviousPositions: Dictionary<string, Point>` — предыдущий тайл NPC, чтобы стереть синий тайл после движения.
- `LocationSet: bool` — варп-таблица построена.

> [!important] Контракт «данные пишут, UI читает»
> `RouteStepTotal`, `RouteStepTime`, `RouteStepScheduleKey` заполняет `Core/RouteStepInfo.Refresh`: его вызывают `RouteRenderer.DrawStepRoute` (для тайлов шага) и `ModEntry.OnUpdateTicked` (каждый тик, пока включён пошаговый режим). Поэтому навигатор в меню работает и при выключенной отрисовке (`EnableDisplay == false`).
>
> `RouteStepIndex` при включении режима, выборе варианта, смене NPC или расписания ставится на текущий по времени шаг (`RouteStepSnapToTime` + `Core/RouteStepIndex.AtTime`); ручные шаги `◄ ►` и таймлайн его больше не сбрасывают.

## Куда добавлять новое

| Что | Куда |
| --- | --- |
| Настройка, которую пользователь меняет в меню | `ModConfig` + сохранить через `_saveConfig()` |
| Флаг «перерисовать/пересобрать» на время сессии | `ModState` |
| Данные маршрутов | `NpcPathStore` |
| Данные NPC | `NpcRegistry` |

## Связанные заметки

- [[config.json]]
- [[TrackingMenu]]
- [[Соглашения кода]]
