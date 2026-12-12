---
tags:
  - npctracker/component
  - npctracker/data
  - npctracker/multiplayer
type: component
file: NpcTrackerMod/Core/RouteSnapshot.cs, NpcTrackerMod/Core/RouteSnapshot.IO.cs
aliases:
  - RouteSnapshot.cs
  - Снимок маршрутов
updated: 2026-11-06
status: stable
---

# RouteSnapshot

Сериализуемый DTO полного состояния маршрутов. Не зависит от XNA/SMAPI в «чистой» части (`RouteSnapshot.cs`), поэтому тестируется без игры.

## Два файла — два слоя

| Файл | Содержимое | В тестовом проекте? |
| --- | --- | --- |
| `RouteSnapshot.cs` | поля DTO + конверсии `HashSet ↔ List` | ✅ да |
| `RouteSnapshot.IO.cs` | `Capture()` / `ApplyTo()` — работа с `NpcPathStore` и `NpcRegistry` | ❌ нет |

> [!important] Не добавлять в `RouteSnapshot.cs` зависимости от игры
> Этот файл включён в `NpcTrackerMod.Tests.csproj` через `Compile Include`. Любой `using StardewValley` сломает сборку тестов.

## Поля

| Поле | Тип | Назначение |
| --- | --- | --- |
| `Version` | `int` | версия формата, по умолчанию `CurrentVersion` |
| `DayPaths` | `NPC → Loc → List<TilePoint>` | дневные маршруты |
| `GlobalPaths` | `NPC → Loc → List<TilePoint>` | глобальные (только в полном снимке) |
| `IncludeGlobalPaths` | `bool` | снимок содержит полный набор глобальных путей и может заменить их у получателя |
| `ApproximatePaths` | `List<string>` | NPC с приблизительным маршрутом из-за `When` |
| `TimedDayPaths` | `NPC → Time → Loc → List<TilePoint>` | дневные по времени |
| `VariantTimedPaths` | `NPC → Variant → Time → Loc → List<TilePoint>` | построенные варианты |
| `TimedDaySteps` | `NPC → Time → Loc → List<TilePoint>` | упорядоченный путь дневного шага для стрелок |
| `TimedDayDestinations` | `NPC → Time → Loc` | конец дневного шага по проходу: цель уведомления об уходе |
| `Breaks` | `NPC → List<RouteBreak>` | переходы по варпам: локация, тайл выхода, цель, тайл входа и `NoWarp` — из них карта рисует пунктир |
| `VariantTimedSteps` | `NPC → Variant → Time → Loc → List<TilePoint>` | упорядоченный путь шага варианта |
| `VariantRawSchedules` | `NPC → Variant → string` | разрешённые строки вариантов без GOTO (для целей в инспекторе) |
| `ActiveScheduleKeys` | `NPC → string` | активные ключи |
| `NpcVariantKeys` | `NPC → List<string>` | все доступные варианты |
| `TotalNpcList` | `List<string>` | отслеживаемые NPC |

`public const int CurrentVersion = 6;`

Версия 3 добавила `VariantRawSchedules`: без неё инспектор на фарм-хэнде видел бы только тайминговый fallback и терял цель каждого слота варианта. Версия 4 добавила `TimedDaySteps` и `VariantTimedSteps`: по ним фарм-хэнд строит стрелки направления на каждом тайле шага. Версия 5 добавила `Breaks` (`RouteBreak`): без них у фарм-хэнда не было переходов и пунктир между варпами на карте не рисовался. Версия 6 добавила `TimedDayDestinations`: без неё цель ухода выбиралась по последнему ключу словаря сегментов и врала на маршруте с возвратом в уже посещённую локацию. `Capture` копирует `NpcPathStore.Breaks` в `RouteBreak` (кортежи не сериализуются), `ApplyTo` пишет их обратно через `AddBreak`, поэтому ключи дедупликации восстанавливаются вместе с данными.

## Capture

```csharp
RouteSnapshot.Capture(NpcPathStore store, NpcRegistry registry, bool includeGlobalPaths = true)
```

- `includeGlobalPaths: true` — полный снимок: глобальные пути включаются и заменяют их у получателя.
- `includeGlobalPaths: false` — промежуточная ежедневная рассылка: глобальные пути **не** включаются, фарм-хэнд сохраняет старые. После предзагрузки хост отправляет полный снимок, чтобы убрать устаревшие пути.

## ApplyTo

```csharp
snapshot.ApplyTo(NpcPathStore store, NpcRegistry registry)
```

Двухфазное применение, чтобы исключение не оставило хранилище в полупустом состоянии:

1. **Фаза построения.** Все `List` конвертируются в `HashSet`; упорядоченные шаги, `VariantRawSchedules` и `Breaks` копируются как списки/строки. Создаются новые словари, хранилище не трогается.
2. **Фаза замены.** `store.ClearDay()` (сохраняет `GlobalPaths`, очищает `Breaks` и ключи дедупликации), затем подстановка новых словарей, `AddBreak` по каждому переходу снимка; при `IncludeGlobalPaths` глобальные пути заменяются целиком, затем `registry.SyncFromSnapshot(...)` с `ApproximatePaths`.

> [!note] Почему `ClearDay`, а не `ClearAll`
> Промежуточный снимок не содержит глобальных путей: если их стереть, режим «Global route» у фарм-хэнда станет пустым. Поэтому `GlobalPaths` очищаются только снимком с `IncludeGlobalPaths`.

Пользовательский выбор NPC при этом **сохраняется**: `SyncFromSnapshot` меняет только `TotalNpcList`, `NpcVariantKeys` и `ApproximatePaths`. Выбор и текущий список локации хранятся в `ModState` каждого экрана и снимком не затрагиваются.

## Конверсии

| Метод | Направление |
| --- | --- |
| `ToListMap`, `ToListPaths`, `ToListTimed`, `ToListTimedPaths`, `ToListVariantPaths` | `HashSet → List` для отправки |
| `ToSetMap`, `ToSetPaths`, `ToSetTimedPaths`, `ToSetVariantPaths` | `List → HashSet` при приёме |
| `ToListBreaks`, `ToBreakMap` (`RouteSnapshot.IO.cs`) | кортежи `NpcPathStore.Breaks ↔ RouteBreak` |

`internal` — доступны тестам благодаря `InternalsVisibleTo`? Нет: тестовый проект компилирует сам файл, поэтому видит `internal` как часть той же сборки.

## Правила изменения формата

1. Проверить обратную совместимость и размер пакета (gzip).
2. Поднять `CurrentVersion`.
3. Обновить тесты сериализации (`RouteSnapshotTests`, `RouteSnapshotConversionTests`).
4. Проверить `RouteSyncEnvelope.TryUnpack` (несовпадение → false → fallback).
5. Проверить сценарий «фарм-хэнд со старой версией».

Подробнее: [[Формат снимка маршрутов]].

## Связанные заметки

- [[RouteSync]]
- [[RouteSyncEnvelope]]
- [[NpcPathStore]]
- [[Формат снимка маршрутов]]
