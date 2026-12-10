---
tags:
  - npctracker/component
  - npctracker/tracking
type: component
file: NpcTrackerMod/Tracking/VillagerRoster.cs
aliases:
  - VillagerRoster
  - VillagerEntry
updated: 2026-12-04
status: stable
---

# VillagerRoster

Чистая функция без XNA/SMAPI, подключена в тестовый проект. Собирает единый список жителей, чтобы «Обзор» и вкладка NPC показывали одни и те же строки и имена.

## Вход и выход

```csharp
List<VillagerEntry> Build(
    IEnumerable<string> names,
    Func<string, string> displayNameOf,
    Func<string, int> rankOf,
    out Dictionary<string, string> canonicalByName,
    Func<string, string> spriteKeyOf = null)
```

- `VillagerEntry` — `Name` (внутреннее имя для маршрутов) и `DisplayName` (видимое имя).
- `canonicalByName` — карта любой алиас → выбранное внутреннее имя; по ней работает `NpcRegistry.CanonicalName`/`SameVillager`.
- `rankOf` задаёт приоритет записи: выше у жителя с построенным маршрутом, затем с данными расписания, затем 0.
- `spriteKeyOf` — необязательный ключ спрайта (`Sprite.Texture.Name`). Записи с одинаковым ключом склеиваются, если одна из них имеет ранг 0, то есть не имеет ни маршрута, ни данных расписания; остаётся запись с большим рангом.
- Дедуп по `DisplayName` идёт без учёта регистра; при равном ранге остаётся меньшее ordinal-имя, поэтому результат детерминирован.
- Второй проход (`MergeByIdentity`) склеивает записи по общему признаку имени: внутреннее имя и отображаемое, без регистра и пробелов по краям. Ванильный `Gunther` с переведённым «Гюнтер» и модовый `GuntherSilvian` с именем «Gunther» делят признак `gunther`, поэтому остаётся один житель. Признак не зависит от маршрута и расписания; запись с большим рангом становится каноном, при равенстве — меньшее ordinal-имя.

## Где используется

| Место | Что берёт |
| --- | --- |
| `NpcRegistry.Villagers` | кэш результата, пересобирается по `TotalNpcListVersion` |
| `NpcTableModel` | строки вкладки NPC, `NpcRow.DisplayName` |
| `TrackingMenu.MainTab` | `MainAllRows`, `MainTimeRows`, `MainLocationPresent`, `MainScheduleSpans` |
| `MainTabLayout.FilterSearch` / `NpcListQuery.Matches` | поиск по видимому имени |
| выбор и избранное | `CanonicalName`/`SameVillager` вместо сравнения строк |

Внутреннее имя не исчезает: оно остаётся ключом `TotalNpcList`, `DayPaths`, `NpcModSource` и печатается в тултипах в скобках и в диагностике.

## Тесты

`NpcTrackerMod.Tests/VillagerRosterTests.cs`: один житель на имя, приоритет записи с маршрутом, детерминированный выбор при равном ранге, заполнение `canonicalByName`, склейка одинакового спрайта при отсутствии расписания у одной записи и сохранение обеих записей, если расписание есть у обеих; склейка по общему признаку имени (`Build_SharedIdentityToken_*`) и сохранение разных имён (`Build_DifferentTokens_KeepBoth`).

## Связанные заметки

- [[NpcRegistry и NpcTracker]]
- [[Список NPC — NpcListQuery]]
- [[TrackingMenu]]
