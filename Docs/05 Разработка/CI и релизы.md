---
tags:
  - npctracker/dev
  - npctracker/ci
type: guide
aliases:
  - CI
  - Релизы
  - GitHub Actions
updated: 2026-11-06
---

# CI и релизы

## `ci.yml` — на каждый push и PR

| Шаг | Что делает |
| --- | --- |
| `actions/checkout@v5` | код |
| `actions/setup-dotnet@v5` (8.0.x) | SDK |
| Validate JSON | `node -e` парсит `manifest.json`, `i18n/default.json`, `i18n/ru.json` — падает на невалидном JSON |
| Build & run tests | `dotnet test NpcTrackerMod.Tests/...` |
| Compile mod (optional) | только если задана переменная репозитория `GAME_PATH` |

Матрица: `ubuntu-latest`, `macos-latest`, `windows-latest`, `fail-fast: false`.

> [!note] Почему мод не собирается на hosted-раннерах
> `Pathoschild.Stardew.ModBuildConfig` требует DLL игры. В CI без `GAME_PATH` шаг пропускается; сборка мода проверяется на self-hosted раннере или в релизном workflow.

## `release.yml` — на тег `v*`

```text
tag v1.2.0
  ↓
Tests (gate, ubuntu)
  ↓
Verify manifest version matches tag   ← v<Version> == GITHUB_REF_NAME
  ↓
SteamCMD install game (optional, requires STEAM_USERNAME / STEAM_PASSWORD)
  ↓
dotnet build -c Release -p:GamePath=... -p:EnableModDeploy=false
  ↓
gh release create --generate-notes (+ upload *.zip если собрался)
```

| Секрет | Нужен для |
| --- | --- |
| `STEAM_USERNAME`, `STEAM_PASSWORD` | скачивание игры через SteamCMD (app 413150) и автосборка zip |

Без секретов релиз всё равно создаётся, но zip нужно приложить вручную (он лежит в `NpcTrackerMod/bin/Release/net6.0/` после локальной сборки).

## Чек-лист релиза

1. Поднять `Version` в `NpcTrackerMod/manifest.json`.
2. Обновить `CHANGELOG.md` (секция версии, Added/Changed/Removed).
3. Убедиться, что `dotnet test` проходит локально.
4. Проверить, что `default.json` и `ru.json` содержат одинаковый набор ключей.
5. Коммит, затем:
   ```bash
   git tag v1.2.0
   git push origin v1.2.0
   ```
6. Проверить, что workflow сверил версию и создал релиз.

> [!warning] Рассинхрон версии и тега — красный билд
> `Verify manifest version matches tag` падает, если `v<Version> != tag`. Это защита от релиза «не той» сборки.

## Локальный аналог CI

```bash
# JSON
python -c "import json;[json.load(open(f,encoding='utf-8')) for f in ['NpcTrackerMod/manifest.json','NpcTrackerMod/i18n/default.json','NpcTrackerMod/i18n/ru.json']];print('OK')"

# Тесты
dotnet test NpcTrackerMod.Tests/NpcTrackerMod.Tests.csproj -v minimal

# Мод (нужна игра)
dotnet build NpcTrackerMod/NpcTrackerMod.csproj -c Release -p:EnableModDeploy=false -v minimal
```

## Связанные заметки

- [[Тесты]]
- [[Сборка, установка, запуск]]
- [[Формат i18n и локализация]]
