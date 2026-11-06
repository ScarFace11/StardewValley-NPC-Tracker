---
tags:
  - npctracker/component
  - npctracker/scheduling
type: component
file: NpcTrackerMod/Scheduling/ScheduleVariantSelector.cs
aliases:
  - ScheduleVariantSelector
  - Выбор ключа расписания
updated: 2026-11-06
status: stable
---

# ScheduleVariantSelector

Чистая логика выбора активного ключа расписания: ни `Game1`, ни `NPC`, ни SMAPI. Поэтому файл включён в тестовый проект и покрыт юнит-тестами.

Появился при разделении [[ScheduleVariantResolver]]: резолвер собирает состояние мира, селектор решает, какой ключ взять.

## API

| Метод | Назначение |
| --- | --- |
| `GetDayOfWeek(int dayOfMonth)` | трёхбуквенный день недели из дня месяца 1–28 |
| `CandidateKeys(season, day, dayOfWeek, isMarried, isRaining, hearts)` | кандидаты в порядке убывания приоритета |
| `FindCandidateKey(availableKeys, …)` | первый кандидат, который есть в наборе; `null`, если совпадений нет |
| `SelectFallback(availableKeys)` | фолбэк: `SimpleDayKeys` → ключ без `_` → первый ключ |

## Приоритеты

```text
1. Брак:      marriage_{season}_rain → marriage_rain → marriage_{season}_{day}
              → marriage_{season}_{dayOfWeek} → marriage_{season} → marriage
2. Погода:    {season}_rain → rain_{day} → rain
3. Дружба:    {season}_{day}_{hearts} … {season}_{day}_2 (чётные уровни вниз)
4.            {season}_{day}
5.            {season}_{dayOfWeek} → {dayOfWeek}
6.            {day}
7.            {season}
8.            spring (только если сезон не spring)
9.            default → Default
```

> [!important] Порядок — контракт
> Он повторяет `NPC.getSchedule()` игры. Менять порядок можно только вместе с тестами `ScheduleVariantSelectorTests`: от него зависит, какое расписание увидит игрок.

## Фолбэк

`SimpleDayKeys` = `Mon..Sun`, `spring/summer/fall/winter`, `default`, `Default`, `rain`.

Если ни один кандидат не найден, выбирается первый «простой» ключ; иначе первый ключ без `_`; иначе первый доступный. Пустой набор → `null`.

> [!note] Почему не первый ключ сразу
> У модовых NPC ключи часто узкие (`fall_6_8`, `marriage_Mon`). Простой ключ дня или сезона почти всегда ближе к тому, что игрок увидит в игре.

## Тесты

`NpcTrackerMod.Tests/ScheduleVariantSelectorTests.cs`: день недели, отсутствие брачных ключей, порядок дождя, уровни сердечек, `spring`-дефолт, поиск совпадения, фолбэки и `null`-входы.

## Связанные заметки

- [[ScheduleVariantResolver]]
- [[Расписания и варианты]]
- [[Тесты]]
- [[Известные ограничения]]
