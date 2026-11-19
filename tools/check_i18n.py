#!/usr/bin/env python3
"""Проверка i18n NpcTrackerMod: ключи, токены, статические T("...") и псевдо-длины."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
I18N = ROOT / "NpcTrackerMod" / "i18n"
DEFAULT = I18N / "default.json"
RU = I18N / "ru.json"
TOKEN_RE = re.compile(r"\{\{([^}]+)\}\}")
STATIC_T_RE = re.compile(r'(?<![A-Za-z0-9_])T\(\s*"([^"]+)"\s*(?=,|\))')
STATIC_GET_RE = re.compile(
    r"LocalizationHelper\.Get\(\s*[^,]+,\s*\"([^\"]+)\"\s*(?=,|\))", re.S
)

# Ключи, собираемые из литерального префикса и переменной.
DYNAMIC_KEYS = {
    "settings.color.": [
        "green", "blue", "red", "yellow", "orange",
        "purple", "white", "cyan", "pink",
    ],
    "main.season.": ["spring", "summer", "fall", "winter"],
    "main.weekday.": ["mon", "tue", "wed", "thu", "fri", "sat", "sun"],
    "main.variant.meaning.": [
        "marriage", "festival", "desertFestival", "day", "hearts", "rain",
    ],
    "weather.": ["sunny", "rainy", "stormy", "snowy", "windy", "foggy"],
    "npc.issue.": [
        "building", "routePending", "noSchedule", "condition",
        "tokenSkipped", "npcNotFound", "sourceSkipped", "error",
    ],
}


def load(path: Path) -> dict[str, str]:
    with path.open(encoding="utf-8") as handle:
        data = json.load(handle)
    if not isinstance(data, dict):
        raise ValueError(f"{path}: ожидался объект")
    return data


def tokens(text: str) -> set[str]:
    return set(TOKEN_RE.findall(text))


def source_files() -> list[Path]:
    files: list[Path] = []
    for path in (ROOT / "NpcTrackerMod").rglob("*.cs"):
        parts = set(path.parts)
        if "obj" in parts or "bin" in parts:
            continue
        files.append(path)
    return files


def static_keys() -> dict[str, list[str]]:
    found: dict[str, list[str]] = {}
    for path in source_files():
        text = path.read_text(encoding="utf-8", errors="replace")
        for match in list(STATIC_T_RE.finditer(text)) + list(STATIC_GET_RE.finditer(text)):
            key = match.group(1)
            found.setdefault(key, []).append(str(path.relative_to(ROOT)))
    return found


def pseudo(text: str) -> str:
    vowels = "aeiouyAEIOUY"
    parts = re.split(r"(\{\{[^}]+\}\})", text)
    expanded = "".join(
        part if part.startswith("{{") else
        "".join(ch * 2 if ch in vowels else ch for ch in part)
        for part in parts
    )
    return f"[{expanded}]"


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--pseudo",
        action="store_true",
        help="показать удлинённые строки и проверить сохранность токенов",
    )
    args = parser.parse_args()

    default = load(DEFAULT)
    ru = load(RU)
    errors: list[str] = []

    missing = sorted(set(default) - set(ru))
    extra = sorted(set(ru) - set(default))
    if missing:
        errors.append("ru.json: отсутствуют ключи: " + ", ".join(missing))
    if extra:
        errors.append("ru.json: лишние ключи: " + ", ".join(extra))

    for key in sorted(set(default) & set(ru)):
        if tokens(default[key]) != tokens(ru[key]):
            errors.append(
                f"{key}: токены default={sorted(tokens(default[key]))}, "
                f"ru={sorted(tokens(ru[key]))}"
            )

    for prefix, values in DYNAMIC_KEYS.items():
        for value in values:
            key = prefix + value
            if key not in default:
                errors.append(f"динамический ключ {key} отсутствует в default.json")

    static = static_keys()
    for key in sorted(static):
        if key not in default:
            errors.append(
                f"статический T(\"{key}\") отсутствует в default.json "
                f"({', '.join(sorted(set(static[key])))})"
            )

    if args.pseudo:
        longest = sorted(default.items(), key=lambda item: len(pseudo(item[1])), reverse=True)
        print("Pseudo-localization: top 10 lengths")
        for key, value in longest[:10]:
            expanded = pseudo(value)
            if tokens(value) != tokens(expanded):
                errors.append(f"{key}: pseudo string lost tokens")
            print(f"  {len(expanded):4}  {key}: {expanded}")

    if errors:
        print("i18n errors:", file=sys.stderr)
        for error in errors:
            print("  - " + error, file=sys.stderr)
        return 1

    print(
        f"i18n OK: {len(default)} keys in default/ru, "
        f"{len(static)} static keys, tokens match."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
