#!/usr/bin/env python3
"""Сверяет partial-файлы и числа строк в Docs с фактическим кодом."""

from __future__ import annotations

import re
import sys
from collections import defaultdict
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
MOD = ROOT / "NpcTrackerMod"
UI_DOC = ROOT / "Docs/07 Рефакторинг/UI и DevMenu — partial-файлы.md"
MODENTRY_DOC = ROOT / "Docs/03 Компоненты/ModEntry.md"
ARCH_DOC = ROOT / "Docs/02 Архитектура/Архитектурный обзор.md"
SCHED_DOC = ROOT / "Docs/03 Компоненты/ScheduleProcessor.md"

errors: list[str] = []
all_files = sorted(MOD.rglob("*.cs"))
by_name: dict[str, list[Path]] = defaultdict(list)
for file in all_files:
    by_name[file.name].append(file)


def error(message: str) -> None:
    errors.append(message)


def read(path: Path) -> str:
    return path.read_text(encoding="utf-8")


def line_count(path: Path) -> int:
    return read(path).count("\n")


def resolve(token: str, previous: Path | None) -> Path | None:
    token = token.strip().strip("`")
    if token.startswith(".") and previous is not None:
        stem = previous.stem
        while stem:
            candidate = previous.parent / (stem + token)
            if candidate.exists():
                return candidate
            if "." not in stem:
                break
            stem = stem.rsplit(".", 1)[0]
        return None

    for base in (MOD / "UI", MOD, MOD / "Dev"):
        candidate = base / token
        if candidate.exists():
            return candidate

    matches = by_name.get(Path(token).name, [])
    if len(matches) == 1:
        return matches[0]
    return None


def check_count(label: str, path: Path | None, expected: int) -> None:
    if path is None:
        error(f"{label}: файл не найден")
        return
    actual = line_count(path)
    if actual != expected:
        error(f"{label}: в Docs {expected} строк, в {path.relative_to(MOD)} — {actual}")


def parse_ui_tables() -> None:
    text = read(UI_DOC)
    section = ""
    rows: dict[str, list[Path]] = defaultdict(list)

    for line in text.splitlines():
        if line.startswith("## "):
            section = line[3:].strip()
            continue
        if section not in {"TrackingMenu", "TileInspectMenu", "DevMenu", "ModEntry.Screen"}:
            continue
        if not line.lstrip().startswith("|"):
            continue

        cells = [cell.strip() for cell in line.strip().strip("|").split("|")]
        if len(cells) < 2 or cells[0] in {"Файл", "---"} or not cells[0]:
            continue

        tokens = re.findall(r"`([^`]+\.cs)`", cells[0])
        if not tokens:
            continue
        numbers = [int(value) for value in re.findall(r"\b(\d+)\b", cells[1])]
        if not numbers:
            error(f"{UI_DOC.name}: у строки «{cells[0]}» нет числа строк")
            continue

        previous: Path | None = None
        resolved: list[Path] = []
        for token in tokens:
            path = resolve(token, previous)
            if path is None:
                error(f"{UI_DOC.name}: не найден файл «{token}» в строке «{cells[0]}»")
                continue
            previous = path
            resolved.append(path)
            rows[section].append(path)

        if len(resolved) == len(numbers):
            for path, number in zip(resolved, numbers):
                check_count(f"{UI_DOC.name} / {section}", path, number)
        elif len(resolved) == 1:
            check_count(f"{UI_DOC.name} / {section}", resolved[0], numbers[-1])
        else:
            error(f"{UI_DOC.name}: в строке «{cells[0]}» {len(resolved)} файлов и {len(numbers)} чисел")

    expected = {
        "TrackingMenu": [MOD.glob("UI/TrackingMenu*.cs"), MOD.glob("UI/MainTab/*.cs")],
        "TileInspectMenu": [MOD.glob("UI/TileInspectMenu*.cs")],
        "DevMenu": [MOD.glob("Dev/DevMenu*.cs")],
        "ModEntry.Screen": [MOD.glob("ModEntry.Screen*.cs")],
    }
    for section, patterns in expected.items():
        actual: set[Path] = set()
        for pattern in patterns:
            actual.update(pattern)
        listed = set(rows[section])
        if actual != listed:
            missing = sorted(path.name for path in actual - listed)
            extra = sorted(path.name for path in listed - actual)
            if missing:
                error(f"{UI_DOC.name} / {section}: не перечислены {', '.join(missing)}")
            if extra:
                error(f"{UI_DOC.name} / {section}: указаны отсутствующие {', '.join(extra)}")


def parse_modentry() -> None:
    text = read(MODENTRY_DOC)
    section = ""
    listed: set[Path] = set()

    for line in text.splitlines():
        if line.startswith("## "):
            section = line[3:].strip()
        if not line.lstrip().startswith("|"):
            continue

        for match in re.finditer(r"`([^`]+\.cs)`", line):
            rest = line[match.end():]
            count = re.search(r"(\d+)\s+строк", rest)
            if count:
                check_count(MODENTRY_DOC.name, resolve(match.group(1), None), int(count.group(1)))
            if section == "Файлы":
                path = resolve(match.group(1), None)
                if path is not None:
                    listed.add(path)

    actual = set(MOD.glob("ModEntry*.cs"))
    if actual != listed:
        missing = sorted(path.name for path in actual - listed)
        extra = sorted(path.name for path in listed - actual)
        if missing:
            error(f"{MODENTRY_DOC.name}: не перечислены {', '.join(missing)}")
        if extra:
            error(f"{MODENTRY_DOC.name}: указаны отсутствующие {', '.join(extra)}")


def parse_architecture() -> None:
    text = read(ARCH_DOC)
    groups = {
        "TrackingMenu": ([MOD.glob("UI/TrackingMenu*.cs"), MOD.glob("UI/MainTab/*.cs")], "partial"),
        "TileInspectMenu": ([MOD.glob("UI/TileInspectMenu*.cs")], "partial"),
        "ScheduleProcessor": ([MOD.glob("Scheduling/ScheduleProcessor*.cs")], "файл"),
        "ModEntry": ([MOD.glob("ModEntry*.cs")], "partial"),
    }

    for name, (patterns, unit) in groups.items():
        match = re.search(
            rf"\| \[\[{name}\]\] \| ~(\d+) \((\d+) {re.escape(unit)}", text
        )
        if match is None:
            error(f"{ARCH_DOC.name}: не найдена строка размера «{name}»")
            continue
        files: set[Path] = set()
        for pattern in patterns:
            files.update(pattern)
        actual_lines = sum(line_count(path) for path in files)
        expected_lines, expected_files = int(match.group(1)), int(match.group(2))
        if actual_lines != expected_lines:
            error(f"{ARCH_DOC.name} / {name}: в Docs ~{expected_lines} строк, фактически {actual_lines}")
        if len(files) != expected_files:
            error(f"{ARCH_DOC.name} / {name}: в Docs {expected_files} файлов, фактически {len(files)}")


def parse_schedule_processor() -> None:
    text = read(SCHED_DOC)
    listed: set[Path] = set()
    for line in text.splitlines():
        if not line.lstrip().startswith("|"):
            continue
        for token in re.findall(r"`([^`]+\.cs)`", line):
            if "ScheduleProcessor" not in token:
                continue
            path = resolve(token, None)
            if path is None:
                error(f"{SCHED_DOC.name}: не найден файл «{token}»")
            else:
                listed.add(path)

    actual = {path for path in MOD.glob("Scheduling/ScheduleProcessor*.cs")}
    if actual != listed:
        missing = sorted(path.name for path in actual - listed)
        extra = sorted(path.name for path in listed - actual)
        if missing:
            error(f"{SCHED_DOC.name}: не перечислены {', '.join(missing)}")
        if extra:
            error(f"{SCHED_DOC.name}: указаны отсутствующие {', '.join(extra)}")

    words = {"двух": 2, "трёх": 3, "четырёх": 4, "пяти": 5, "шести": 6}
    match = re.search(r"partial`? из (двух|трёх|четырёх|пяти|шести) файл", text)
    if match is None:
        error(f"{SCHED_DOC.name}: не найдено «partial из N файлов»")
    elif words[match.group(1)] != len(actual):
        error(f"{SCHED_DOC.name}: в тексте {words[match.group(1)]} файлов, фактически {len(actual)}")


def main() -> int:
    parse_ui_tables()
    parse_modentry()
    parse_architecture()
    parse_schedule_processor()

    if errors:
        print("Docs sync FAILED:")
        for message in errors:
            print(f"  - {message}")
        return 1

    print("Docs sync OK: partial-файлы и числа строк совпадают с кодом.")
    return 0


if __name__ == "__main__":
    sys.exit(main())
