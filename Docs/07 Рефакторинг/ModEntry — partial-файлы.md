---
tags:
  - npctracker/refactoring
type: refactoring
file: NpcTrackerMod/ModEntry.cs, .Events, .Update, .RouteBuild, .Screen
aliases:
  - ModEntry partial
updated: 2026-12-04
---

# ModEntry — partial-файлы

**Файлы:** `NpcTrackerMod/ModEntry.cs` + `.Events.cs`, `.Update.cs`, `.RouteBuild.cs`, `.Screen.cs`
**Тесты:** своего набора нет — класс зависит от SMAPI/XNA, проверяется компиляцией и полным прогоном существующих тестов.

## Что было

Один файл `ModEntry.cs` на 805 строк: поля, `ScreenRuntime`, ленивый `Runtime`, 27 методов от `Entry` до `ClearDay`. Навигация по нему требовала поиска по имени метода.

## Что стало

Класс объявлен `partial`; текст перенесён без изменения логики — скриптом по имени метода и с подсчётом скобок, вручную ничего не перепечатывалось.

| Файл | Строк | Методы |
| --- | --- | --- |
| `ModEntry.cs` | 216 | поля, `ScreenRuntime`, `Runtime`, `_state`/`_tileRenderer`/`_routeRenderer`/`_tooltipRenderer`/`_tracker`, `Entry` |
| `ModEntry.Events.cs` | 534 | `OnGameLaunched`, `OnDayStarted`, `OnDayEnding`, `OnSaveLoaded`, `OnModMessageReceived`, `OnPeerConnected`, `OnMouseWheelScrolled`, `OnButtonPressed`, `OnRenderedStep`, `OnRenderedWorld`, `OnPlayerWarped` |
| `ModEntry.Update.cs` | 243 | `OnUpdateTicked`, `BuildSelectedVariantRoute` |
| `ModEntry.RouteBuild.cs` | 361 | `StartRouteBuild`, `QueueRoutesForNeededNpcs`, `QueueGlobalRoutes`, `SeedTrackedNpcList`, `ProcessRouteBuildQueue`, `CompleteRouteBuild`, `LogPerf` |
| `ModEntry.Screen.cs` | 191 → 765 → 439 | `OpenMenu`, `RefreshCurrentNpcList`, `ResetScreenState`, `RefreshAllScreens`, `LogCurrentLocationWarps`, `ToggleNpc`, `OpenInspectorNpcInMenu`, `PopulateModSources`, `ClearDay`; карта и граф варпов позже вынесены в отдельные файлы |

У каждого файла собственный `/// <summary>` над классом: по нему видно, за что он отвечает. Полный набор `using` продублирован осознанно — лишние директивы не ломают сборку и не дают предупреждений, зато перенос метода между файлами не требует правки заголовка.

## Что не изменилось

- Ни одна сигнатура, поле или порядок вызовов не тронуты: это механическое разбиение, а не переписывание.
- `partial` не делает файлы независимыми: это по-прежнему один класс с общим состоянием, поэтому правило «`ModEntry` координирует, а не выполняет работу» остаётся в силе.
- `Runtime` и `ScreenRuntime` остались в главном файле: их читают все остальные partial-файлы.

## Последующие разбиения

`ModEntry.Screen.cs` позже разделён по смыслу (см. [[UI и DevMenu — partial-файлы]]):

| Файл | Строк | Содержимое |
| --- | --- | --- |
| `ModEntry.Screen.cs` | 546 | выбор на карте, меню, общий `ResetNpcSelection`, перечитка конфига, refresh, инспектор, источники, `ClearDay` |
| `ModEntry.Screen.Map.cs` | 646 | оверлей мировой карты, панель выбора, drag/scroll, тултип |
| `ModEntry.Screen.WarpGraph.cs` | 58 | debug-граф варпов и тайлы выбранного маршрута |

## Проверка

Компиляция `Release` — 0 ошибок, 0 предупреждений. Актуальный прогон проекта — 717/717: разбиение не могло повлиять на чистую логику, но прогон подтверждает, что тестовый проект и мод собираются вместе. В игре не проверялось — поведение не менялось.
