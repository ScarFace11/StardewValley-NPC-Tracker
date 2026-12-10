---
tags:
  - npctracker/component
  - npctracker/tracking
type: component
file: NpcTrackerMod/Tracking/NpcRegistry.cs, NpcTrackerMod/Tracking/NpcTracker.cs, NpcTrackerMod/Tracking/VillagerRoster.cs
aliases:
  - NpcRegistry
  - NpcTracker
updated: 2026-12-04
status: stable
---

# NpcRegistry и NpcTracker

`Tracking/` работает с NPC как с игровыми объектами. Маршруты здесь **не строятся**.

## NpcRegistry (`Tracking/NpcRegistry.cs`)

Центральный реестр NPC: списки, источники, ключи вариантов. Не содержит данных о путях (только `Store` для чтения UI). Экранные данные — текущий список локации, выбор игрока и выбранный NPC — живут в `ModState`, потому что в сплитскрине они у каждого свои.

| Свойство | Тип | Назначение |
| --- | --- | --- |
| `TotalNpcList` | `HashSet<string>` | все отслеживаемые NPC, O(1) `Contains` |
| `TotalNpcListVersion` | `int` | версия состава `TotalNpcList` для кешей карты |
| `GameNpcs` | `List<NPC>` | все NPC игры (обновляется в начале дня) |
| `NpcModSource` | `Dictionary<string,string>` | «Villagers» или имя мода (с учётом `source.<mod_id>`) |
| `NpcModIds` | `Dictionary<string,string>` | `UniqueID` мода для алиаса `source.<mod_id>` и диагностического режима |
| `NpcVariantKeys` | `Dictionary<string, List<string>>` | все ключи вариантов расписания |
| `ApproximatePaths` | `HashSet<string>` | NPC, чей маршрут выбран по `When` с непроверяемым условием |
| `BuildStatus` | `RouteBuildStatus` | общий счётчик `N/из M`, последняя ошибка и флаг `Building` по NPC; `Issues` и `WasQueued` живут до конца дня и переживают пересборку, сбрасывает их только `Clear` |
| `ScheduleIssues` | `Dictionary<string, NpcScheduleIssue>` | причины загрузчика: условие, токен, NPC не найден, источник пропущен |
| `PartialScheduleCount` | `int` | сколько NPC имеет хотя бы одну причину частичной загрузки (для Info) |
| `Villagers` | `IReadOnlyList<VillagerEntry>` | единый список жителей: одна запись на отображаемое имя или общий спрайт с копией без расписания; кэш пересобирается при смене `TotalNpcListVersion`/`Store.Revision`/`GameNpcs`/количества имён |
| `Store` | `NpcPathStore` | доступ к маршрутам для UI; `Revision` меняется при записи/очистке |

### Методы

| Метод | Описание |
| --- | --- |
| `RefreshGameNpcs()` | собирает `GameNpcs` из `Game1.locations.SelectMany(characters)`; вызывается в `DayStarted` |
| `FindNpc(name)` | O(1) по индексу имён без учёта регистра; глобальная очередь не перебирает `GameNpcs` |
| `HasScheduleData(name)` | есть ли у NPC игровое или модовое расписание, даже если маршрут ещё не готов |
| `HasScheduleOrRoute(name)` | есть ли что показать: `HasScheduleData` или `HasRoute` |
| `HidesVillager(name, selected)` | правило скрытия строки: `NpcVisibility.HidesVillager` в `Core/`, вызывают «Обзор» и вкладка NPC; выбранный вручную житель остаётся в таблице |
| `ClearDay()` | очищает `TotalNpcList`, `GameNpcs`, индекс `_byName`, `NpcVariantKeys`, `ScheduleIssues` и `BuildStatus`; выбор игрока не трогает |
| `NotifyTotalNpcListChanged()` | увеличивает `TotalNpcListVersion` после изменения состава |
| `AddScheduleIssue(name, issue)` | добавляет причину, не теряя уже найденные |
| `GetIssues(name)` | объединяет причины загрузчика и текущей очереди построения |
| `SyncFromSnapshot(total, variantKeys, approximatePaths)` | заменяет данные снимка, **сохраняя экранный выбор** |
| `DisplayNameOf(name)` | видимое имя жителя (`Marlon` вместо `MarlonFay`), по нему печатают строки, карточки и поиск |
| `CanonicalName(name)` / `SameVillager(a, b)` | внутреннее имя-канон и сравнение жителей без учёта алиасов; используются выбором и избранным |

`Villagers` собирает чистая функция `VillagerRoster.Build` (`Tracking/VillagerRoster.cs`): дедуп по `displayName`, склейка записей по общему признаку имени (внутреннее или отображаемое, без регистра) и склейка записей с одинаковым спрайтом, если у одной из них нет расписания; при равенстве ранга — меньшее ordinal-имя. Ранг выше у записи с построенным маршрутом, затем у записи с данными расписания (`VillagerRank`), ключ спрайта даёт `VillagerSpriteKey` из `FindNpc(name).Sprite.Texture.Name`. Внутреннее `Name` остаётся ключом для маршрутов, выбора и диагностики и печатается только в тултипах.

> [!important] Список текущей локации строит `ModEntry`
> `ModEntry.RefreshCurrentNpcList(ModState)` пересекает `TotalNpcList` с NPC локации и записывает результат в `ModState` нужного экрана. Он же защищён от `null`: `Game1.currentLocation` может быть `null` на загрузочном экране.

## NpcTracker (`Tracking/NpcTracker.cs`)

Оркестрирует **покадровую** отрисовку. Не хранит данных и не знает про расписания.

```csharp
private readonly List<NPC> _cachedNpcs;
private bool _cachedAllLocations;
private bool _npcCacheDirty = true;
```

| Метод | Описание |
| --- | --- |
| `InvalidateNpcCache()` | помечает кэш «грязным» (вызывает `ModEntry` при warp/изменении состава/снимке) |
| `DrawPaths(batch, cameraOffset)` | `PreparePaths` → `TileRenderer.DrawAll`; вызывается после мира, когда включён `DrawRoutesOnTop` |
| `PreparePaths()` | проверка кэша → для каждого NPC `DrawRoute` + `DrawPositionTile` → сброс `SwitchGetNpcPath`; в пошаговом режиме маршрут рисует только `CurrentNpcName` |
| `DrawTiles(batch, cameraOffset)` | рисует уже отмеченные клетки и стрелки; вызывается до мира при выключенном `DrawRoutesOnTop` |
| `RebuildNpcCache(allLocations)` | без LINQ: либо NPC текущей локации, либо все локации; только имена из `TotalNpcList` |

Условие пересборки кэша:

```csharp
if (_state.SwitchGetNpcPath || allLocations != _cachedAllLocations || _npcCacheDirty)
```

Фильтр отрисовки:

```csharp
if (!_state.SwitchTargetNPC || _state.SelectedNpcNames.Contains(npc.Name))
```

### Кто вызывает `DrawAll`

`TileRenderer.DrawAll` всегда вызывает `NpcTracker`, а не `ModEntry` напрямую:

- `DrawRoutesOnTop = true`: `ModEntry.OnRenderedWorld` → `NpcTracker.DrawPaths` → `PreparePaths` + `DrawAll`;
- `DrawRoutesOnTop = false`: `ModEntry.OnRenderedStep` на `World_Background` → `NpcTracker.PreparePaths` + `NpcTracker.DrawTiles` → `DrawAll`. В этом режиме `OnRenderedWorld` маршруты уже не рисует.

`ApproximatePaths` отмечается янтарным `?` только в списке NPC; в карточке `TileInspectMenu` отдельного значка нет.

> [!tip] Почему кэш, а не `Game1.getCharacterFromName` каждый кадр
> Перебор всех локаций и персонажей на 60 FPS — заметная нагрузка. Кэш живёт до события, а не до таймера.

## Связка с другими компонентами

```mermaid
flowchart LR
    ME["ModEntry"] --> REG["NpcRegistry"]
    ME --> TRK["NpcTracker"]
    TRK --> REG
    TRK --> RR["RouteRenderer"]
    TRK --> TI["TileRenderer"]
    RR --> STORE["NpcPathStore"]
    UI["TrackingMenu"] --> REG
```

## Связанные заметки

- [[ModEntry]]
- [[RouteRenderer]]
- [[Производительность и кэши]]
- [[Интерфейс и навигация]]
