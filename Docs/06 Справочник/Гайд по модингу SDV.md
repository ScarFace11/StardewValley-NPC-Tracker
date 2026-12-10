---
tags:
  - npctracker/reference
  - npctracker/modding
type: reference
aliases:
  - Гайд по модингу
  - Modding guide
updated: 2026-11-08
---

# Гайд по модингу SDV

Конспект официального раздела вики [Modding: Modder Guide](https://stardewvalleywiki.com/Modding:Modder_Guide/Get_Started) и всех его подстраниц (снимок от 2026-11-08). Это не перевод, а выжимка правил, которые реально влияют на код мода: в первую очередь на UI, ввод, отрисовку и производительность. Сюда же вынесены расхождения с текущим состоянием проекта — их стоит перепроверять перед правками.

> [!important] Как пользоваться
> Перед изменением UI, ввода, отрисовки или манифеста — открыть соответствующий раздел и сверить решение. Если раздел противоречит коду проекта, источник истины — код, но расхождение нужно осознанно зафиксировать в [[Известные ограничения]].

## 1. Ловушки, на которых спотыкаются чаще всего

| Ловушка | Правило |
| --- | --- |
| Рисование не в том событии | `Rendering` и `RenderingWorld` бесполезны для своего UI — игра закрасит. Слой над фоном, но под NPC — `RenderedStep` с `RenderSteps.World_Background`. Поверх меню рисует только `RenderedActiveMenu`, поверх HUD — `RenderedHud`, поверх всего — `Rendered`. |
| Смешение систем координат | Мир — тайлы/абсолютные пиксели, UI — экранные пиксели с учётом UI-масштаба. Смешивать в одном расчёте нельзя. |
| Загрузка ассетов в `Draw` | `Content.Load` в кадре — удар по производительности. Грузить один раз и хранить. |
| Тяжёлая работа в частых событиях | `UpdateTicked`/`Rendered` приходят ~60 раз в секунду; всё дорогое кешировать. |
| `ButtonPressed` для проверки `KeybindList` | Событие поднимается на каждую нажатую кнопку: комбинация сработает дважды. Для `KeybindList` — только `ButtonsChanged`. |
| Прямое чтение net-полей | SMAPI выдаёт предупреждения и это источник тонких багов: читать `.Value`/свойство-обёртку. |
| `helper.ModRegistry.GetApi` в `Entry` | В `Entry` ещё не все моды инициализированы — API доступно только с `GameLaunched`. |
| `Assembly.Location` вместо `Helper.DirectoryPath` | SMAPI переписывает сборку, путь ломается. Только `Helper.DirectoryPath` + `Path.Combine`. |
| Сравнение имён ассетов через `==` | `Characters/Abigail` и `CHARACTERS\ABIGAIL` — один ассет. Нужен `IAssetName.IsEquivalentTo` или `PathUtilities.NormalizeAssetName`. |
| Harmony «на всякий случай» | Патчи — последнее средство: ломают совместимость и не переписываются SMAPI при обновлениях. |

## 2. Окружение и сборка

- Целевая платформа — **.NET 6** (`net6.0`), потому что на ней работает игра. Ставить более новый таргет нельзя: у игроков может не оказаться рантайма.
- SDK может быть новее таргета: SDK 7/8 спокойно собирает `net6.0`.
- Версия C# задаётся отдельно от .NET. В проекте `LangVersion` закреплён как `10.0` (C# 10) для `net6.0`. Не повышать без задачи.
- `Pathoschild.Stardew.ModBuildConfig` сам подставляет ссылки на игру/SMAPI/MonoGame под текущую платформу и создаёт релизный zip.
- Если пакет не нашёл игру: задать `<GamePath>` в `.csproj` или переменную окружения `GamePath`.
- Для проекта: сборка без деплоя в запущенную игру — `-p:EnableModDeploy=false` (иначе `IOException` на `NpcTrackerMod.dll`).
- `EnableHarmony` в `.csproj` включает Harmony из состава SMAPI. Включать только если патчи действительно нужны.

## 3. Манифест

Обязательные поля: `Name`, `Author`, `Version` (semver), `Description`, `UniqueID`, и **либо** `EntryDll`, **либо** `ContentPackFor` (взаимоисключающие).

- `UniqueID` после публикации не меняется: на него ссылаются зависимости, обновления и blacklist.
- `Version` двигать на каждый релиз — от неё работают проверки обновлений. Можно писать `%ProjectVersion%`, чтобы брать версию из `.csproj`.
- `MinimumApiVersion` / `MinimumGameVersion` дают игроку понятное сообщение вместо непонятного краша.
- `Dependencies` — обязательные и опциональные (`"IsRequired": false`).
- `UpdateKeys` — где SMAPI ищет новые версии. Если ключей несколько, SMAPI проверяет все. Форматы: `GitHub:user/repo` (нужен релиз с semver-тегом), `Nexus:<mod id>`, `ModDrop:<mod id>`, `CurseForge:<project id>`; `Chucklefish` устарел. ID — число из URL страницы мода: `nexusmods.com/stardewvalley/mods/50217` → `Nexus:50217`, `moddrop.com/stardew-valley/mods/706059-custom-tracker` → `ModDrop:706059`.
- Версия на странице должна быть semver и совпадать с манифестом: Nexus берёт `main`/`optional` files, ModDrop — файлы из `Main Versions`, CurseForge — версию в конце имени файла, GitHub — тег последнего релиза.
- Несколько модов на одной странице различаются подписью после `@`: `Nexus:2400@GeodeCrusher` — SMAPI учтёт только те файлы, где встречается `@GeodeCrusher`.
- У этого мода сейчас только GitHub-ключ; `Nexus`/`ModDrop`/`CurseForge` добавляются, когда есть числовые ID страниц.
- Monorepo не поддерживается для GitHub-ключей: тег один на репозиторий.

## 4. Жизненный цикл и `Entry`

`Entry(IModHelper)` вызывается очень рано:

| Доступно в `Entry` | Недоступно |
| --- | --- |
| события, конфиг, загрузка ассетов, `ModRegistry.Get`, реестр модов | `ModRegistry.GetApi` (моды ещё не инициализированы), поля `Game1.*` (в т.ч. `Game1.objectInformation`) |

Практический порядок: `Entry` — только подписки и чтение конфига; `GameLaunched` — интеграции и `GetApi`; `SaveLoaded` — данные мира; `DayStarted` — дневные пересчёты.

`Context` — дешёвые и обязательные guard'ы: `IsWorldReady`, `IsPlayerFree`, `IsMainPlayer`, `IsMultiplayer`, `IsSplitScreen`, `ScreenId`.

## 5. События

### Display (UI и отрисовка)

| Событие | Когда | Что рисовать |
| --- | --- | --- |
| `MenuChanged` | меню открыто/закрыто/заменено | не рисовать; состояние брать из `Game1.activeClickableMenu`, а не из `e.NewMenu` |
| `Rendering` | до всего кадра | бесполезно для своего UI |
| `Rendered` | после всей отрисовки | поверх всего, включая меню и курсор |
| `RenderingWorld` | до мира | бесполезно |
| `RenderedStep` | после конкретного шага (`World_Background`, `World_Sorted`, …) | слой между шагами: наш «пол» для клеток |
| `RenderedWorld` | после мира | над миром, под меню и HUD — наш слой тайлов |
| `RenderingActiveMenu` | до активного меню | под меню |
| `RenderedActiveMenu` | после активного меню | поверх меню и курсорного спрайта |
| `RenderingHud` / `RenderedHud` | до/после HUD | под/над HUD |
| `WindowResized` | изменился размер окна | пересчитать геометрию меню |

### GameLoop и Input

- `GameLaunched`, `SaveLoaded`, `DayStarted`, `DayEnding`, `Saving`, `UpdateTicked`, `OneSecondUpdateTicked`.
- `ButtonsChanged` — одно событие на тик для любого набора кнопок; **правильное место для `KeybindList.JustPressed()`**.
- `ButtonPressed` / `ButtonReleased` — по событию на каждую кнопку (удобно для одиночных `SButton`).
- `CursorMoved`, `MouseWheelScrolled` (`e.Delta`, не `e.NewValue`).

Приоритеты (`[EventPriority]`) — только при реальной необходимости: порядок между модами хрупок.

## 6. Координаты, зум и UI-масштаб

Три системы координат:

| Система | Отсчёт | Где используется |
| --- | --- | --- |
| тайлы | левый верхний угол карты, в тайлах | объекты, маршруты, `location.Objects` |
| абсолютные пиксели | левый верхний угол карты, в пикселях | движение NPC, мировые вычисления |
| экранные пиксели | левый верхний угол экрана | рисование |

Пересчёты:

```text
абсолютные → экранные:  x - Game1.viewport.X, y - Game1.viewport.Y
абсолютные → тайлы:     x / Game1.tileSize,    y / Game1.tileSize
экранные   → абсолютные: x + Game1.viewport.X, y + Game1.viewport.Y
тайлы      → абсолютные: x * Game1.tileSize,   y * Game1.tileSize
```

- Зум (75–200 %) — `Game1.options.zoomLevel`; координаты обычно уже скорректированы.
- UI-масштаб (75–150 %) — отдельно. Режим определяет `Game1.uiMode`. В UI-режиме вместо `Game1.viewport` берётся `Game1.uiViewport`; пересчёт — `Utility.ModifyCoordinatesForUIScale` / `FromUIScale`.
- Нарисовать UI вне UI-режима: `Game1.game1.InUIMode(() => { ... })`.
- Проверка корректности: выставить зум на максимум, а UI-масштаб на минимум (и наоборот) и проверить попадания кликов.
- Тайловые координаты от UI-масштаба не зависят.

## 7. Ввод

- `IsDown(button)` / `GetState(button)` → `Pressed`/`Held`/`Released`.
- `KeybindList` — предпочтительный формат для настраиваемых клавиш: строки вида `"F2, LeftShift + S"`, поддержка геймпада и альтернативных биндов. Читать через `JustPressed()` в `ButtonsChanged`.
- `Suppress(button)` / `SuppressActiveKeybinds(list)` / `SuppressScrollWheel()` — игра не увидит ввод; другие моды увидят. Побочный эффект: `IsDown` показывает «отпущено», физическое состояние — `IsSuppressed`.
- `Press(button)` — программное нажатие (сбрасывается на следующем тике).
- `GetCursorPosition()`: `ScreenPixels` и `AbsolutePixels` **не** учитывают UI-масштаб. Для меню — `GetScaledScreenPixels()` или `Utility.ModifyCoordinatesForUIScale`.
- Для мыши в меню проще брать `Game1.getMouseX()/getMouseY()` — они уже в UI-координатах.

## 8. Ассеты и контент

- Имя ассета = путь относительно `Content` без `.xnb`; сравнивать только через `e.Name.IsEquivalentTo(...)` / `e.NameWithoutLocale`.
- `AssetRequested` поднимается на каждую загрузку ассета, правки отложенные: `e.LoadFrom*`, `e.Edit(...)`.
- `IRawTextureData` — если нужны пиксели: без создания `Texture2D` и без GPU-вызовов.
- Инвалидация кеша ассета дорогая — не в каждом тике; локализованные версии кешируются отдельно.
- Свои файлы: `Helper.ModContent.Load<T>("assets/...")`; загружать один раз, хранить в поле.

## 9. Локализация

- Папка `i18n/`: `default.json` + `ru.json` и т.д. Файлы в **UTF-8**.
- Ключи регистронезависимы; допустимы буквы, цифры, `_`, `-`, `.`. Внутри — плоский словарь.
- Токены `{{name}}`: `T("key", new { name = value })`.
- Fallback: `pt-BR.json` → `pt.json` → `default.json`.
- `reload_i18n` в консоли SMAPI перечитывает переводы, но закешированные в моде строки не обновятся.
- Крупным модам помогает генератор strongly-typed классов (ошибки в токенах ловятся на компиляции).
- Правило проекта: строки UI — только через i18n (`default.json` + `ru.json`), см. [[Соглашения кода]].

## 10. Конфиг

- `ModConfig` — публичные свойства с дефолтами; `Helper.ReadConfig<T>()`, `Helper.WriteConfig(config)`.
- `ReadConfig` бросает исключение на невалидном JSON — файл игрока легко ломается вручную.
- `KeybindList` в модели конфига сериализуется строкой и даёт комбинации/альтернативы бесплатно; `SButton` — только одна кнопка.
- GMCM (Generic Mod Config Menu) — интеграция, а не зависимость: подключать через `GetApi` на `GameLaunched` и null-check.

## 11. Логирование

| Уровень | Назначение |
| --- | --- |
| `Trace` | детали для разработчика, в консоли по умолчанию не видны |
| `Debug` | диагностика, полезная игроку при проблеме |
| `Info` | значимые события, редко |
| `Warn` | потенциальная проблема |
| `Error` | что-то сломалось |
| `Alert` | почти только для SMAPI |

- `LogOnce` — предупреждение один раз за запуск.
- `VerboseLog` / `Monitor.IsVerbose` — вывод только при включённой подробной диагностике.
- Не логировать в `Draw`/`UpdateTicked`: строки и запись в файл — реальные просадки кадров.

## 12. Данные

- JSON в папке мода: `ReadJsonFile` / `WriteJsonFile` (пропадают при переустановке мода — только кеш/бандл).
- Данные сейва: `ReadSaveData` / `WriteSaveData` — только при загруженном мире и только у основного игрока; писать в `Saving`.
- Глобальные данные машины: `ReadGlobalData` / `WriteGlobalData`.
- `modData` у NPC/локаций/предметов синхронизируется в мультиплеере автоматически.
- Модели — публичные свойства + конструктор без параметров; сериализация Newtonsoft.

## 13. Мультиплеер

- Net-типы (`NetBool`, `NetInt`, `NetString`, `NetCollection`, словари) синхронизируются игрой; читать через `.Value`/`.Pairs`.
- **Теневая копия мира:** у фермера синхронизированы только активные локации. В `Game1.locations` есть и теневые копии — данные в них не соответствуют хосту. Проверять `IsActiveLocation()` / `Helper.Multiplayer.GetActiveLocations()`.
- `Game1.currentLocation` у фермера может быть `null` во время перехода.
- `SendMessage(data, type, modIDs, playerIDs)` + `ModMessageReceived`; у класса сообщения нужен конструктор по умолчанию.
- `PerScreen<T>` — для состояния, которое должно быть своим на каждом экране сплитскрина; поле обязательно `readonly`, менять `.Value`.
- Сетевой формат меняется только с подъёмом версии — см. [[Формат снимка маршрутов]].

## 14. UI: ванильные меню

- Меню — подкласс `IClickableMenu`, назначенный в `Game1.activeClickableMenu`. Минимум: `draw(SpriteBatch)` и `receiveLeftClick(int x, int y, bool playSound)`.
- `draw` вызывается каждый кадр → без `MeasureString`-россыпи, LINQ, форматирования строк и аллокаций на строку списка. Всё, что зависит от данных, а не от курсора, кешировать (см. [[Agent правила для ИИ]]).
- Клики — `receiveLeftClick`/`receiveRightClick`/`receiveScrollWheelAction`; клавиатура — `receiveKeyPress`; геймпад — `receiveGamepadButton`. Дублировать ввод через `ButtonPressed` не нужно: меню уже получает события.
- Ванильные спрайты: `Game1.menuTexture` (9-slice через `IClickableMenu.drawTextureBox`), `Game1.mouseCursors` (иконки, скроллбар, чекбоксы/крестики), `Game1.staminaRect` (заливки), `Game1.dialogueFont`/`smallFont`.
- Скругления и «срезы» углов: `IClickableMenu.drawHoverText`, `drawTextureBox` с `scale`, `Utility.drawTextWithShadow`.
- Звук на действие — `Game1.playSound("smallSelect"/"bigDeSelect"/"drumkit6")`.
- Поддержка геймпада: `snapToDefaultClickableComponent`, `allClickableComponents`, `setCurrentlySnappedComponentTo` — иначе меню мышью работает, а контроллером нет.
- Сетка 4 px: ванильные элементы выровнены по 4 px и по `Game1.tileSize`; произвольные координаты дают «неигровой» вид.
- Один проход отрисовки текста и целые координаты — иначе пиксельный шрифт размывается (проверено на этом моде).
- Декомпиляция ванильных меню (ILSpy / `ilspycmd`) — самый надёжный способ узнать точные прямоугольники спрайтов; см. [[UI-стили]].

## 15. Стоит ли подключать UI-фреймворк

**StardewUI** (focustense) — фактический стандарт UI для 1.6:

- Core — shared project с layout/виджетами, Framework — отдельный мод с MVVM-биндингами и языком разметки StarML.
- Даёт динамическую вёрстку (без ручных пикселей), готовые контролы (фреймы, кнопки, dropdown, редактор клавиш, ввод текста), поддержку геймпада и retained-mode обновления.
- Минусы для нашего случая: жёсткая зависимость игрока от отдельного мода; наш UI уже написан на ванильных спрайтах и повторяет их вручную; переход = переписывание меню и риск регрессий в навигации/вводе; разметка StarML — ещё один слой для отладки.
- Вывод: для новых больших меню фреймворк оправдан; для текущего мода — нет. Держим ванильный `IClickableMenu` и сверяемся со спрайтами игры. Решение пересматривать только при заметном росте UI.

## 16. Reflection, Harmony, консоль, обновления

- Reflection: `GetField`/`GetProperty`/`GetMethod`, `required: false` если поле может исчезнуть; повторно используемый `IReflectedField` кешировать.
- Harmony: только когда без патча нельзя. Postfix безопаснее prefix, transpiler — почти никогда. Ошибки в патче ловить и возвращать управление оригиналу. `[HarmonyPatch]`/`PatchAll` не использовать: SMAPI не умеет переписывать такие патчи.
- Консольные команды (`Helper.ConsoleCommands.Add`) — удобно для отладки, но не для игроков.
- Проверка обновлений: `UpdateKeys`; версия в манифесте должна совпадать с версией файла на странице релиза, иначе ложные алерты.

## 17. Тестирование и отладка

- Сборка → мод копируется в `Mods` → запуск через SMAPI → в логе не должно быть ошибок и предупреждений по моду.
- Частые предупреждения: неявное преобразование net-поля, обращение к net-полю, устаревшее поле. Все три чинятся переходом на обычное свойство/`.Value`.
- Лог: `ErrorLogs` в папке игры, пишется непрерывно; `smapi.io/log` помогает найти и показать.
- Мультиплеер тестируется двумя запусками SMAPI (хост + «join LAN»), для сплитскрина — `PerScreen`.
- Если DLL игры не находится: перезапустить IDE, проверить `GamePath`, убедиться что проект — .NET 6, а не .NET Framework.
- Юнит-тесты UI-математики (`UiMath`, `UiTextFit`) — единственный способ проверять геометрию без запуска игры, см. [[Тесты]].

## 18. Релиз

1. Поднять `Version` в манифесте.
2. Rebuild → в `bin/Release/net6.0` появляется zip с DLL, `manifest.json`, `i18n`, ассетами.
3. Загрузить zip на страницу мода; версия файла = версия манифеста.
4. Обновить `UpdateKeys`, чтобы игроки получали алерты.
5. В описании: установка (SMAPI → распаковать в `Mods` → запуск), управление, совместимость (1.6, Win/Linux/macOS, мультиплеер), ограничения.

## 19. Чек-лист перед правкой UI

- [ ] Понятно, в каком событии/методе это рисуется: `draw` меню, `RenderedWorld`, `RenderedHud`?
- [ ] Все координаты в одной системе; UI-масштаб и зум не смешаны.
- [ ] В `draw` нет `Content.Load`, LINQ, `string.Format`, `MeasureString` в цикле по строкам.
- [ ] Кеши имеют явную инвалидацию (день, время, фильтр, состав NPC).
- [ ] Клики, клавиатура и геймпад обрабатываются там, где меню их получает.
- [ ] Текст обрезается по измеренной ширине и не заезжает под соседние элементы.
- [ ] Новые строки — в `i18n/default.json` и `ru.json`.
- [ ] Спрайты — ванильные (`menuTexture`, `mouseCursors`, `staminaRect`), 9-slice где нужно.
- [ ] Звук на действие, курсор не «проваливается» за пределы панели.
- [ ] Проверено на узком окне и при UI-масштабе 75 % / 150 %.

## 20. Сверка с текущим модом

Вопросы, которые стоит держать в голове при следующей правке (не утверждения, а места для проверки):

| Тема | Что сверить |
| --- | --- |
| Конфиг | `MenuKey`/`DebugKey`/`SelectNpcKey` — `SButton`. `KeybindList` дал бы комбинации и геймпад; при сплитскрине одна кнопка на все экраны. |
| Ввод | Клавиши обрабатываются через `ButtonPressed`; при переходе на `KeybindList` — только `ButtonsChanged`. |
| Сплитскрин | `PerScreen<ScreenRuntime>`: у каждого экрана свои `ModState`, тайлы, маршруты и кэш NPC. Мировые события и очередь маршрутов обслуживает только экран 0. |
| Мультиплеер | Где перебираются `Game1.locations` — учитывается ли теневое копирование у фермера (`IsActiveLocation`). |
| UI-масштаб | Мышь берётся из `Game1.getMouseX/getMouseY`; проверить попадания при UI-масштабе 75 % и 150 %. |
| Локализация | «Инфо» берёт дату из `SDate.ToLocaleString`, погоду из `weather.*`, локацию через `DisplayText.Location`: алиас `location.<internal_name>`, иначе `DisplayName`, иначе `LocationNames.Clean`. |
| Даты и время | Дата — `DisplayText.Date()`; время — `DisplayText.Time()` всегда в 24-часовом формате `HH:mm`, независимо от языка. |
| Harmony | `EnableHarmony=true`, но патчей в коде нет — флаг можно убрать, если он не нужен. |

## Источники

- [Get Started](https://stardewvalleywiki.com/Modding:Modder_Guide/Get_Started)
- [Game Fundamentals](https://stardewvalleywiki.com/Modding:Modder_Guide/Game_Fundamentals)
- [Test and Troubleshoot](https://stardewvalleywiki.com/Modding:Modder_Guide/Test_and_Troubleshoot)
- [Release](https://stardewvalleywiki.com/Modding:Modder_Guide/Release)
- [APIs](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs) · [Mod structure](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Mod_structure) · [Manifest](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Manifest)
- [Events](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Events) · [Input](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Input) · [Content](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Content)
- [Translation](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Translation) · [Configuration](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Config) · [Logging](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Logging)
- [Data](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Data) · [Multiplayer](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Multiplayer) · [Utilities](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Utilities)
- [Reflection](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Reflection) · [Harmony](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Harmony) · [Console](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Console) · [Integrations](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Integrations)
- [Update checks](https://stardewvalleywiki.com/Modding:Modder_Guide/APIs/Update_checks) · [Common tasks](https://stardewvalleywiki.com/Modding:Common_tasks) · [Index](https://stardewvalleywiki.com/Modding:Index)
- [StardewUI](https://focustense.github.io/StardewUI) · [Документация Core Library](https://focustense.github.io/StardewUI/library)

## Связанные заметки

- [[Соглашения кода]]
- [[Agent правила для ИИ]]
- [[UI-стили]]
- [[TrackingMenu]]
- [[Интерфейс и навигация]]
- [[Известные ограничения]]
