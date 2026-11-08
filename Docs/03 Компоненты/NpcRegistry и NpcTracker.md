---
tags:
  - npctracker/component
  - npctracker/tracking
type: component
file: NpcTrackerMod/Tracking/NpcRegistry.cs, NpcTrackerMod/Tracking/NpcTracker.cs
aliases:
  - NpcRegistry
  - NpcTracker
updated: 2026-11-06
status: stable
---

# NpcRegistry и NpcTracker

`Tracking/` работает с NPC как с игровыми объектами. Маршруты здесь **не строятся**.

## NpcRegistry (`Tracking/NpcRegistry.cs`)

Центральный реестр NPC: списки, источники, ключи вариантов. Не содержит данных о путях (только `Store` для чтения UI). Экранные данные — текущий список локации, выбор игрока и выбранный NPC — живут в `ModState`, потому что в сплитскрине они у каждого свои.

| Свойство | Тип | Назначение |
| --- | --- | --- |
| `TotalNpcList` | `HashSet<string>` | все отслеживаемые NPC, O(1) `Contains` |
| `GameNpcs` | `List<NPC>` | все NPC игры (обновляется в начале дня) |
| `NpcModSource` | `Dictionary<string,string>` | «Villagers» или имя мода |
| `NpcVariantKeys` | `Dictionary<string, List<string>>` | все ключи вариантов расписания |
| `Store` | `NpcPathStore` | доступ к маршрутам для UI |

### Методы

| Метод | Описание |
| --- | --- |
| `RefreshGameNpcs()` | собирает `GameNpcs` из `Game1.locations.SelectMany(characters)`; вызывается в `DayStarted` |
| `ClearDay()` | очищает `TotalNpcList` и `NpcVariantKeys`; выбор игрока не трогает |
| `SyncFromSnapshot(total, variantKeys)` | заменяет данные снимка, **сохраняя экранный выбор** |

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
| `DrawPaths(batch, cameraOffset)` | проверка кэша → для каждого NPC `DrawRoute` + `DrawPositionTile` → `TileRenderer.DrawAll` → сброс `SwitchGetNpcPath` |
| `RebuildNpcCache(allLocations)` | без LINQ: либо NPC текущей локации, либо все локации; только имена из `TotalNpcList` |

Условие пересборки кэша:

```csharp
if (_state.SwitchGetNpcPath || allLocations != _cachedAllLocations || _npcCacheDirty)
```

Фильтр отрисовки:

```csharp
if (!_state.SwitchTargetNPC || _state.SelectedNpcNames.Contains(npc.Name))
```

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
