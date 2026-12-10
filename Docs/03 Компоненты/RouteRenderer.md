---
tags:
  - npctracker/component
  - npctracker/rendering
type: component
file: NpcTrackerMod/Rendering/RouteRenderer.cs
aliases:
  - RouteRenderer
updated: 2026-11-17
status: stable
---

# RouteRenderer

Работает на каждом кадре. Читает готовые маршруты из [[NpcPathStore]] и **регистрирует тайлы** в [[TileRenderer и TooltipRenderer|TileRenderer]]; сам пиксели не рисует. Данных не хранит.

## Зависимости

```csharp
IMonitor _monitor;
ModState _state;
NpcPathStore _store;
TileRenderer _tiles;
ModConfig _config;
ITranslationHelper _i18n;
```

## Публичный API

| Метод | Описание |
| --- | --- |
| `DrawRoute(NPC)` | регистрирует тайлы маршрута; учитывает пошаговый режим, global и `TimeFilter`; в обычном просмотре дополнительно красит конец маршрута (`DrawRouteEndpoint`) |
| `DrawPositionTile(NPC)` | синий тайл под NPC + стирание предыдущего |
| `static FormatTime(int)` | оставлен для совместимости, делегирует в `DisplayText.Time`: `930 → "09:30"`, `2450 → "00:50"`; формат всегда 24-часовой |

## Ветвление `DrawRoute`

```mermaid
flowchart TD
    A["DrawRoute(npc)"] --> B{"SwitchGetNpcPath?"}
    B -- нет --> Z["выход"]
    B -- да --> C{"RouteStepMode && !SwitchGlobalNpcPath?"}
    C -- да --> D["DrawStepRoute(npc)"]
    C -- нет --> E{"SwitchGlobalNpcPath?"}
    E -- да --> F["GlobalPaths[name]"]
    E -- нет --> G{"TimeFilter >= 0 && TimedDayPaths[name]?"}
    G -- да --> H["слить тайлы до TimeFilter<br/>метка route.upTo"]
    G -- нет --> I["DayPaths[name] → fallback GlobalPaths"]
    F --> J["отрисовка тайлов текущей локации"]
    H --> J
    I --> J
```

Ключевая деталь: тайлы рисуются **только для `Game1.currentLocation.Name`**. Тайлы из других локаций имеют другие координаты и на текущей карте были бы мусором.

```csharp
string drawLocation = Game1.currentLocation?.Name ?? string.Empty;
if (pathData.TryGetValue(drawLocation, out var tileSet))
    foreach (var coord in tileSet)
    {
        var tile = new Point(coord.X, coord.Y);
        _tiles.MarkTile(tile, routeColor, 2);
        _tiles.RegisterOwner(tile, npc.Name, timeLabel);
    }
```

## Позиция NPC

```csharp
var currentTile = new Point(
    (int)Math.Floor((npc.Position.X + half) / _tiles.TileSize),
    (int)Math.Floor((npc.Position.Y + half) / _tiles.TileSize));
```

- Если NPC не в текущей локации — выход.
- Предыдущий тайл из `ModState.NpcPreviousPositions` стирается через `TileRenderer.RestorePosition` (только приоритет 1 — маршрутные тайлы не страдают).
- Новый тайл помечается `MarkNpcPosition(..., priority: 1)`.

## Пошаговый режим `DrawStepRoute`

1. Если выбран вариант и он построен — берём `VariantTimedPaths` + `GetVariantStepKeys`.
2. Иначе — `TimedDayPaths` + `GetStepKeys`.
3. `Core.RouteStepInfo.Refresh` заполняет `RouteStepTotal`, `RouteStepTime`, `RouteStepScheduleKey` и зажимает индекс — рендерер их только читает. При включении режима, смене NPC или расписания (`RouteStepSnapToTime` либо другой владелец шагов) индекс ставится на текущий отрезок: `RouteStepIndex.AtTime` берёт последний шаг с временем не позже `Game1.timeOfDay`, поэтому первым показывается тот отрезок, в котором NPC идёт сейчас.
4. Дальше отрисовка берёт шаг по `RouteStepIndex` (зажатому в диапазон ключей этого NPC); состояние навигатора в `ModState` пишет только NPC из `CurrentNpcName`, а тот же `Refresh` вызывает `ModEntry` каждый тик, поэтому значения не зависят от `EnableDisplay`.
5. Если данных нет: для варианта — просто ждём построения; для активного расписания — fallback на полный `DayPaths`.
6. Тайлы шага регистрируются с меткой `«09:30  (3/7)»`.
7. `DrawStepEndpoints` красит конечный тайл (`StepEndColor`, приоритет 3) и стартовый (`StepStartColor`) — только для активного дневного расписания и только если `npc.Schedule[timeKey].targetLocationName == targetLocation`.
8. В обычном просмотре (Day и `TimeFilter`, но не global) `DrawRouteEndpoint` красит тем же `StepEndColor` тайл последнего шага маршрута с подписью `route.end` («Конец маршрута · 21:00»); при `TimeFilter` берётся последний шаг до выбранного часа. Тайлы шага и обычный маршрут этот маркер не меняют — он добавляется отдельно и только если конечная точка в текущей локации.

| Цвет | Значение | Приоритет |
| --- | --- | --- |
| `RouteColor` (конфиг) | тайлы маршрута | 2 |
| `PositionColor` (конфиг) | позиция NPC | отдельный слой поверх маршрута |
| `StepStartColor` (30,185,215) | старт шага | 3 |
| `StepEndColor` (215,100,0) | конец шага | 3 |

## Кэши

| Поле | Что | Инвалидация |
| --- | --- | --- |
| `_cachedRouteColorName` / `_cachedRouteColor` | распарсенный цвет маршрута | смена строки в `ModConfig.RouteColor` |
| `_cachedPositionColorName` / `_cachedPositionColor` | цвет позиции | смена `ModConfig.PositionColor` |
| `_hereNowLabel` | строка `route.hereNow` | один раз за сессию |
| `_timedPathBuffer` | слитые тайлы до `TimeFilter` | `Clear()` перед каждым использованием |

## `DebugRouteBreaks`

После отрисовки тайлов `DrawRoute` вызывает `DrawBreaks`, если `ModConfig.DebugRouteBreaks` включён. Берутся только разрывы текущей локации из `NpcPathStore.Breaks`: обычный разрыв рисуется красным крестом с подсказкой `route.break`, а разрыв без найденного варпа — ещё и линией Брезенхема до следующей точки. Данные в `Breaks` пишет `ScheduleProcessor` во время `FilterRouteByLocation`.

`DrawBreaks` не создаёт `Texture2D` или список точек: он только помечает существующие тайлы в `TileRenderer` через `MarkBreak`, а линия идёт по ограниченному циклу (не более 512 шагов). Поэтому при включённом `DebugRouteBreaks` нет отдельной текстуры на каждый разрыв, но количество `MarkTile`/`RegisterOwner` растёт с длиной линии.

## Ошибки

Каждый `DrawRoute` обёрнут в `try/catch` с `Monitor.Log(Error)` — рендерер не должен ронять кадр. Отсутствие пути логируется на `Warn`.

## Маршруты на игровой карте

`WorldMapRouteRenderer` рисует маршруты, которые сейчас показывает мир, на ванильной карте (`MapPage` внутри `GameMenu`, вкладка Map / клавиша `M`). Harmony-патч `MapPage.drawMap` вставляет слой после текстуры карты, но до мини-портретов, строки прокрутки и подсказок локаций; поэтому названия и ванильный tooltip остаются поверх маршрутов. Если патч недоступен, `OnRenderedActiveMenu` рисует слой запасным путём. Настройка `ShowMapRoutes` полностью включает или выключает этот слой.

Набор NPC совпадает с мировым слоем: в пошаговом режиме — только текущий NPC, в режиме выбранных — все выбранные, без выбора — все отслеживаемые.

- Тайлы берутся из `NpcPathStore` тем же выбором режима, что и в мире: global, step, time filter, день или fallback на global.
- `MapRegion.GetPositionData(location, tile)` переводит тайл локации в область мировой карты. Если прямой позиции нет, используется fallback `MapPage`: центр `ParentBuilding` в родительской локации.
- `GetMapPixelPosition()` уже домножен на 4; к нему прибавляется `MapPage.mapBounds.X/Y`. `WorldMapProjection` отбрасывает точки за границами карты, где `mapBounds.Width/Height` — логические, а правая/нижняя границы умножаются на 4.
- Переход по варпу не оставляет разрыв: `NpcPathStore.Breaks` хранит для каждого прыжка локацию, тайл выхода, тайл входа и `Destination`, `AddBreak` пишет переход один раз: ключ «локация + тайл выхода + цель + тайл входа» лежит в `_breakKeys`, поэтому слоты и варианты расписания не копят дубли (сброс вместе с `Breaks` в `ClearDay`/`ClearAll`), а `AddWarpLinks` соединяет их пунктиром (`DashLength` 6, `DashGap` 5, `DashSize` 3). Пунктир рисуется во всех режимах, включая пошаговый (`Step` и `StepFallback`): условие одно — обе точки перехода лежат в показанных сегментах (`Contains`) и обе проецируются на эту карту (`TryGetMapPoint` через `MapRegion.GetPositionData` и `WorldMapProjection`). Ложных линий это не даёт: сегменты одного шага — проход слота целиком, поэтому в них попадают и локация выхода, и локация входа своего варпа (тайл прибытия пишет `RouteSegmenter` первым тайлом новой локации), а чужой переход не пройдёт проверку, потому что его тайл входа лежит в локации, которой в этом шаге нет, либо в другой точке входа. Если локация не имеет позиции на карте, выходит за её границы или точки ближе 18 px, пунктира нет. Штрихи лежат в `_dashPoints`, попадают в `_pointOwners` и пекутся в ту же текстуру до точек маршрута.
- Учитывается только текущий регион карты; координаты локаций из другого региона не рисуются. `HasPointOnMap` проверяет то же самое для панели: NPC с маршрутом только внутри интерьера или в локации без позиции на карте в список не попадает, потому что выбрать его на этой странице всё равно нельзя.
- Результат кешируется по региону, bounds, `NpcPathStore.Revision`, версии выбора/состава NPC и режиму маршрута; имена NPC не перебираются в каждом кадре, список точек пересобирается только при смене этих данных.

По умолчанию `MapRoutePalette` назначает видимым NPC стабильные контрастные цвета (после базовой палитры генерирует дополнительные оттенки), поэтому маршруты нескольких NPC различаются. Настройка `MapRoutesSingleColor` переключает карту на один общий цвет `ModConfig.RouteColor`; режим учитывается в ключе кеша и работает только при включённом `ShowMapRoutes`. Оформление отдельного NPC задаёт `Rendering/RouteStyle` (`ModConfig.NpcRouteStyles`): `unique` даёт стабильный цвет `RouteStyle.UniqueColor` — тот же, что рисует мир, — а `hidden` убирает NPC из точек и пунктира. Оба варианта действуют только пока NPC в избранном (`RouteStyle.Visible` получает признак выбора), поэтому снятый NPC сразу рисуется как все, и десять цветов не смешиваются на карте. Версия оформления (`NpcRouteStylesVersion`) входит в ключ кеша, поэтому переключение из инспектора сразу пересобирает слой. Для общей точки приоритет у текущего выбранного NPC, иначе берётся первый владелец по имени; hover-подсказка перечисляет всех владельцев.

Пока `SelectedNpcNames` не пуст, `Draw` кладёт под запечённые точки чёрный слой с альфой 64 по `MapRect` — ещё до проверки на пустой список точек, поэтому карта темнеет и на странице, где у выбранных NPC точек нет: это `page.mapRegion.GetBaseTexture().GetOffsetMapPixelArea(mapBounds.X, mapBounds.Y)` — ровно тот прямоугольник, куда ванильный `MapPage.drawMap` рисует базовую текстуру (её `MapPixelArea` уже умножен на 4). Без базовой текстуры берётся `mapBounds`, умноженный на `WorldMapProjection.MapPixelZoom`. Поэтому слой совпадает с картой по краям, а не закрывает её четверть в левом верхнем углу. Затем точки из одной текстуры рисуются одним `Draw` за кадр, без лишних `Draw` на каждую точку. Текстура пересобирается только при смене маршрута, региона, границ, выбора или режима; после неё курсор `MapPage` перерисовывается, чтобы не оказаться под маршрутом.

Панель начинается с поля поиска `map.panel.search`, под ним — жёлтая плашка `map.panel.favorites` («Избранное (N)») со скруглёнными углами (`CutMapPlateCorners` закрывает углы ступеньками по 3 px цветом панели) и стрелкой на правом краю (`DrawMapChevron`, при открытом списке смотрит вверх). Плашка открывает выпадающий список выбранных NPC в порядке добавления (`ModState.SelectedNpcOrder`): в строке стоят портрет, образец цвета маршрута в деревянной рамке и имя, клик по строке снимает выбор. Последняя строка списка — кнопка `map.panel.favorites.reset` («Сбросить все»): она чистит весь выбор через `ClearMapFavorites`. Если имён больше, чем влезает строк, список листается колесом (`TryScrollMapPanel` сначала отдаёт колесо открытому избранному) и бегунком в стиле общего списка (`UiTheme.DrawScrollbar`, перетаскивание — общий `ThumbDrag.TryUpdate` на `UiMath.ScrollFromThumbY`), а панель при этом не растёт: число строк остаётся тем же, имена сдвигаются по `_mapFavScroll`. Выпадающий список рисуется поверх общего, поэтому общий список просто идёт по алфавиту и не прыгает при выборе; счётчика «Выбрано: N» больше нет. Поле поиска рисует общий `UI/UiSearchField` (тот же, что на вкладках): светлая плашка, серый текст-подсказка, мигающий курсор `|` и крестик очистки; длинный запрос показывается хвостом. Строки выбора в общем списке нет: выбранные живут в избранном, поэтому строка показывает только наведение — заливку `UiColors.RowHover` с рамкой `UiTheme.DrawRowFrame`. Цвет берётся из `WorldMapRouteRenderer.TryGetColor`: `BuildRouteColors` заранее назначает цвет каждому NPC из `TotalNpcList`, поэтому образцы не пропадают, когда выбрана лишь часть NPC. `MapPanelList` берёт только жителей с маршрутом (`NpcPathStore.HasRoute`) и точкой на открытой карте (`WorldMapRouteRenderer.HasPointOnMap`), а выбранных пропускает: они живут только в списке избранного, а затем фильтрует их через `NpcListQuery.MatchesName` по внутреннему и отображаемому имени: иначе выбор добавлял бы в список NPC, чей маршрут на карте не появится. Имя всегда цвета `UiColors.Ink` — выбор показывает рамка строки, а не цвет текста. `DrawMapNpcPanel` строит строки и кладёт их в `_mapPanelRows`, а `HandleMapPanelClick` переключает NPC тем же `ModEntry.ToggleNpc`, что и остальной интерфейс: выбор на карте — это тот же `SelectedNpcNames`, а не отдельный набор. Панель сначала пытается встать слева от карты, затем справа, а если карта занимает всю ширину экрана — остаётся у левого края с увеличенным отступом. Список прокручивается колесом над панелью; полоса прокрутки использует общий `UiTheme.DrawScrollbar`, а её бегунок можно тянуть мышью: `DrawMapNpcPanel` запоминает жёлоб и бегунок, а `ThumbDrag.TryUpdate` в том же кадре опрашивает `Mouse.GetState()`: на первом кадре с зажатой ЛКМ он берёт бегунок (или переставляет его под курсор при клике по жёлобу), дальше ведёт его по `Game1.getMouseY()`, а на отпускании сбрасывает перетаскивание. Событие клика для этого не используется: клики по панели подавляются, поэтому надёжнее читать состояние мыши напрямую. Клики по панели подавляются, чтобы `MapPage` не переключил вкладку GameMenu на инвентарь; колесо над ней не меняет масштаб карты. Ввод в поле поиска идёт через `Game1.game1.Window.TextInput` (`OnMapTextInput`): карта живёт внутри `GameMenu`, своего `IClickableMenu` у панели нет, поэтому фокус держит `_mapPanelSearchFocused`. Пока фокус есть, `OnButtonPressed` подавляет все клавиши, кроме мыши и Escape, — буквы не открывают меню, инвентарь и dev-меню; клик по карте остаётся карте и снимает фокус, Escape снимает его и не закрывает меню. Фокус не может пережить карту: `UpdateMapSearchFocus` в `OnUpdateTicked` сбрасывает его, когда карта закрыта, `ShowMapRoutes` выключен или `GetVisibleMapPage()` вернул null, а `OnRenderedActiveMenu` делает то же при закрытии GameMenu.

Вместе с точками кеш хранит их владельцев (`Point → HashSet<string>`), поэтому hover не перебирает маршруты: `TryGetOwnersAt` проверяет маркер 5×5 вокруг курсора и возвращает имена. `ModEntry.OnRenderedActiveMenu` рисует эти имена и подсказку `map.selection.hint` нативным tooltip до перерисовки курсора.

Выбор обрабатывает `ModEntry.TryHandleMapSelection` до общего выхода из `OnButtonPressed` при открытом меню. Потребляются ЛКМ по маркеру и ЛКМ по панели; остальные клики остаются ванильной карте. Клик по строке панели включает или выключает одного NPC, клик по маркеру выбирает всех его владельцев, повторный по той же группе снимает выбор. После изменения обновляются `SelectedNpcVersion`, `CurrentNpcName`, `SwitchTargetNPC` и кеш карты, как при выборе в мире. Клик по пустому месту карты ванильный: `MapPage.receiveLeftClick` переключает GameMenu на последнюю открытую вкладку, обычно инвентарь.

## Связанные заметки

- [[TileRenderer и TooltipRenderer]]
- [[NpcRegistry и NpcTracker]]
- [[Производительность и кэши]]
- [[Интерфейс и навигация]]
