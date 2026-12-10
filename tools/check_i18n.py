#!/usr/bin/env python3
"""Проверка i18n NpcTrackerMod: ключи, токены, статические T(\"...\") и псевдо-длины."""

from __future__ import annotations

import argparse
import json
import re
import sys
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
I18N = ROOT / "NpcTrackerMod" / "i18n"
DEFAULT = I18N / "default.json"
# Русский переводится вместе с английским, поэтому его набор ключей строгий.
STRICT = "ru.json"
TOKEN_RE = re.compile(r"\{\{([^}]+)\}\}")
STATIC_T_CALL_RE = re.compile(r"(?<![A-Za-z0-9_])T\(")
STATIC_GET_CALL_RE = re.compile(r"LocalizationHelper\.Get\(")
STRING_RE = re.compile(r'"((?:[^"\\]|\\.)*)"')
KEY_RE = re.compile(r"^[A-Za-z0-9_]+(?:\.[A-Za-z0-9_]+)+$")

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
        "building", "routePending", "routeMissing", "noSchedule", "condition",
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


def skip_string(text: str, start: int) -> int:
    """Индекс после закрывающей кавычки, с учётом обратного слэша."""
    index = start + 1
    while index < len(text):
        if text[index] == "\\":
            index += 2
            continue
        if text[index] == '"':
            return index + 1
        index += 1
    return len(text)


def arguments(text: str, open_paren: int) -> list[str]:
    """Аргументы вызова: разрез по запятым верхнего уровня."""
    depth = 0
    index = open_paren + 1
    start = index
    parts: list[str] = []
    while index < len(text):
        char = text[index]
        if char == '"':
            index = skip_string(text, index)
            continue
        if char in "({[":
            depth += 1
        elif char in ")}]":
            if depth == 0:
                parts.append(text[start:index])
                return parts
            depth -= 1
        elif char == "," and depth == 0:
            parts.append(text[start:index])
            start = index + 1
        index += 1
    parts.append(text[start:])
    return parts


def first_argument(text: str, open_paren: int) -> str:
    parts = arguments(text, open_paren)
    return parts[0] if parts else ""


def literal_keys(argument: str) -> list[str]:
    """Все ключи-литералы аргумента: тернарники и вложенные вызовы тоже видит."""
    keys: list[str] = []
    for literal in STRING_RE.finditer(argument):
        before = argument[: literal.start()].rstrip()
        after = argument[literal.end() :].lstrip()
        # Склейка "prefix." + suffix — это динамический ключ, а не статический.
        if before.endswith("+") or after.startswith("+"):
            continue
        key = literal.group(1)
        if KEY_RE.match(key):
            keys.append(key)
    return keys


def call_keys(text: str) -> list[str]:
    """Ключи-литералы в аргументе T(...) и втором аргументе LocalizationHelper.Get(...)."""
    keys: list[str] = []
    for match in STATIC_T_CALL_RE.finditer(text):
        keys += literal_keys(first_argument(text, match.end() - 1))
    for match in STATIC_GET_CALL_RE.finditer(text):
        parts = arguments(text, match.end() - 1)
        if len(parts) > 1:
            keys += literal_keys(parts[1])
    return keys


def static_keys() -> dict[str, list[str]]:
    found: dict[str, list[str]] = {}
    for path in source_files():
        text = path.read_text(encoding="utf-8", errors="replace")
        for key in call_keys(text):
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


def check_locale(path: Path, default: dict[str, str]) -> tuple[list[str], list[str]]:
    """Ошибки и предупреждения одного файла: токены, лишние и недостающие ключи."""
    data = load(path)
    errors: list[str] = []
    warnings: list[str] = []
    name = path.name

    if name == STRICT:
        missing = sorted(set(default) - set(data))
        if missing:
            errors.append(f"{name}: отсутствуют ключи: " + ", ".join(missing))
    else:
        missing = sorted(set(default) - set(data))
        if missing:
            warnings.append(
                f"{name}: {len(missing)} ключей берутся из default.json "
                f"(перевод неполный)")

    extra = sorted(set(data) - set(default))
    if extra:
        errors.append(f"{name}: лишние ключи: " + ", ".join(extra))

    for key in sorted(set(default) & set(data)):
        if tokens(default[key]) != tokens(data[key]):
            errors.append(
                f"{name}: {key}: токены default={sorted(tokens(default[key]))}, "
                f"{name}={sorted(tokens(data[key]))}"
            )

    return errors, warnings


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument(
        "--pseudo",
        action="store_true",
        help="показать удлинённые строки и проверить сохранность токенов",
    )
    args = parser.parse_args()

    default = load(DEFAULT)
    locales = sorted(path for path in I18N.glob("*.json") if path != DEFAULT)
    errors: list[str] = []
    warnings: list[str] = []

    for path in locales:
        locale_errors, locale_warnings = check_locale(path, default)
        errors += locale_errors
        warnings += locale_warnings

    for prefix, values in DYNAMIC_KEYS.items():
        for value in values:
            key = prefix + value
            if key not in default:
                errors.append(f"динамический ключ {key} отсутствует в default.json")

    static = static_keys()
    for key in sorted(static):
        if key not in default:
            errors.append(
                f"ключ-литерал {key} отсутствует в default.json "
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

    for warning in warnings:
        print("i18n warning: " + warning, file=sys.stderr)

    if errors:
        print("i18n errors:", file=sys.stderr)
        for error in errors:
            print("  - " + error, file=sys.stderr)
        return 1

    print(
        f"i18n OK: {len(default)} keys in default, {len(locales)} locales "
        f"({', '.join(path.stem for path in locales)}), "
        f"{len(static)} static keys, tokens match."
    )
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
