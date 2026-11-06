---
tags:
  - npctracker/component
  - npctracker/multiplayer
type: component
file: NpcTrackerMod/Multiplayer/RouteSyncEnvelope.cs
aliases:
  - RouteSyncEnvelope
  - Конверт
updated: 2026-11-06
status: stable
---

# RouteSyncEnvelope

Сетевая обёртка снимка: версия формата + gzip-сжатый JSON.

## Зачем сжатие

Полный снимок маршрутов в JSON легко превышает лимит пакета SMAPI (524 288 байт): тайлы маршрутов сильно избыточны (соседние координаты, повторяющиеся локации). Gzip даёт многократное уменьшение.

```csharp
public int Version { get; set; }
public byte[] Data { get; set; }   // gzip(UTF8(JSON))
```

## API

| Метод | Описание |
| --- | --- |
| `static RouteSyncEnvelope Pack(RouteSnapshot)` | `JsonConvert.SerializeObject` → UTF8 → `GZipStream` → конверт с `Version = RouteSnapshot.CurrentVersion` |
| `static bool TryUnpack(envelope, out RouteSnapshot)` | проверка версии/данных → распаковка → десериализация; `false` при любой проблеме |

`TryUnpack` возвращает `false`, если:

- `envelope == null`;
- `Version != RouteSnapshot.CurrentVersion`;
- `Data == null` или пуст;
- распаковка/десериализация бросила исключение;
- получился `null`.

## Поток

```mermaid
flowchart LR
    S["RouteSnapshot"] --> J["JSON"] --> G["gzip"] --> E["RouteSyncEnvelope"]
    E --> N["SMAPI SendMessage"]
    N --> E2["Envelope (получен)"]
    E2 --> V{"TryUnpack"}
    V -- ok --> S2["RouteSnapshot"] --> A["ApplyTo"]
    V -- fail --> F["TriggerFallback"]
```

> [!note] `Version` дублируется
> Версия есть и в конверте, и в самом `RouteSnapshot`. Конверт проверяется первым — так несовместимый формат отсекается до десериализации.

## Сериализация

Используется `Newtonsoft.Json` **без настроек**: публичные свойства, `Dictionary<string, ...>`, `int`-ключи времени. Поэтому:

- `TilePoint` — структура с `X`/`Y`, сериализуется как объект;
- `List<TilePoint>` в снимке, `HashSet` — в runtime;
- никаких `[JsonIgnore]`/кастомных конвертеров нет — при добавлении полей они попадут в JSON автоматически.

> [!warning] Ограничение размера
> Если на большом модпаке снимок всё же не влезает в пакет, `SendMessage` бросит исключение → `LogLevel.Error`, а фарм-хэнд построит маршруты локально по таймауту. Это деградация, а не краш.

## Тесты

Покрыто в `RouteSnapshotTests`:

- `PackUnpack_RoundTripsAllData`
- `Pack_CompressesPayload`
- `PackUnpack_LargeSnapshot_RoundTripsAndCompresses`
- `PackUnpack_EmptySnapshot_RoundTrips`
- `TryUnpack_RejectsWrongVersion`
- `TryUnpack_RejectsCorruptData`
- `TryUnpack_RejectsNullAndEmpty`

## Связанные заметки

- [[RouteSync]]
- [[RouteSnapshot]]
- [[Формат снимка маршрутов]]
- [[Тесты]]
