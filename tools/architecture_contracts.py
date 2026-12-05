"""Static, read-only guards for the architectural contracts that keep Sanctuary coherent.

No C# toolchain is required: everything here is textual analysis with brace matching that
understands block bodies (``{ ... }``) and expression bodies (``=> expr;``). The extraction is a
heuristic, not a C# parser, and the tests written against it document exactly which structural
shapes are trusted.

Contracts checked
-----------------
1. **Configure wiring.** ``Configure`` may only assign hooks and create stores. It must not read
   the world or dereference another store, because ``Configure`` runs before the world and the
   save files exist (``Main.Configure`` precedes ``World.Load``). World reads belong in an
   ``Initialize`` / ``ServerStarted`` handler.
2. **Persistence dependencies.** A store must not read another store while deserializing:
   ``Deserialize`` runs in priority order and the other store may not be loaded yet. Cross-store
   reads are only valid from ``PostDeserialize``, which runs once every store has deserialized.
3. **Story discoveries.** The 64-bit ``StoryDiscoveries`` mask is full (bit 63 is the last), so
   new discoveries must use the ordered ``CompanionEntry`` axis rather than a new bit.
"""
from __future__ import annotations

import hashlib
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
CONTENT = ROOT / "src" / "Sanctuary.Content"
PORTRAIT_PROTOCOL = ROOT / "shared" / "PortraitProtocol.cs"
STORY_JOURNAL = ROOT / "shared" / "StoryJournal.cs"

# --------------------------------------------------------------------------- #
# Low-level source helpers
# --------------------------------------------------------------------------- #

_MODIFIERS = r"(?:public|internal|private|protected)\s+(?:static\s+|override\s+|new\s+|virtual\s+|sealed\s+)*"


def read_source(path: Path) -> str:
    return path.read_text(encoding="utf-8", errors="replace")


def content_sources() -> list[Path]:
    """Every content compilation unit, sorted for deterministic output."""
    return sorted(CONTENT.glob("*.cs"))


def line_of(src: str, index: int) -> int:
    return src.count("\n", 0, index) + 1


def _match_pair(src: str, start: int, opener: str, closer: str) -> int:
    """Index of the closer matching ``src[start] == opener``, or -1."""
    depth = 0
    for i in range(start, len(src)):
        ch = src[i]
        if ch == opener:
            depth += 1
        elif ch == closer:
            depth -= 1
            if depth == 0:
                return i
    return -1


def _expr_end(src: str, start: int, stops: tuple[str, ...] = (";",)) -> int:
    """Index of the first ``stops`` character at bracket depth 0 from ``start``."""
    depth = 0
    i = start
    while i < len(src):
        ch = src[i]
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
            if depth < 0:
                return i
        elif depth == 0 and ch in stops:
            return i
        i += 1
    return len(src)


def method_spans(src: str, name: str) -> list[tuple[int, str]]:
    """``(line, body)`` for every method called ``name`` with an access modifier.

    Both ``void Name() { ... }`` and ``void Name() => expr;`` are handled; the expression body is
    returned wrapped in braces so callers can treat both uniformly.
    """
    out: list[tuple[int, str]] = []
    pattern = re.compile(r"\b" + _MODIFIERS + r"void\s+" + re.escape(name) + r"\s*\(")
    for match in pattern.finditer(src):
        open_paren = src.find("(", match.end() - 1)
        close_paren = _match_pair(src, open_paren, "(", ")")
        if close_paren < 0:
            continue
        k = close_paren + 1
        while k < len(src) and src[k] in " \t\r\n":
            k += 1
        if src.startswith("=>", k):
            end = _expr_end(src, k + 2)
            out.append((line_of(src, match.start()), "{" + src[k + 2 : end] + "}"))
        elif src[k : k + 1] == "{":
            end = _match_pair(src, k, "{", "}")
            out.append((line_of(src, match.start()), src[k : end + 1]))
    return out


def top_level(body: str) -> str:
    """Strip nested brace blocks and lambda-expression bodies, leaving top-level statements.

    ``body`` is the ``{ ... }`` span returned by :func:`method_spans`. Nested blocks (``if``,
    ``foreach``, lambda bodies) are dropped whole, and ``=> expr`` lambda expressions are dropped
    up to the next top-level ``;`` or ``,``. What remains is the wiring that executes immediately
    when the method is called.
    """
    if not body.startswith("{") or not body.endswith("}"):
        return body
    depth = 0
    kept: list[str] = []
    for ch in body[1:-1]:
        if ch == "{":
            depth += 1
            continue
        if ch == "}":
            depth = max(0, depth - 1)
            continue
        if depth == 0:
            kept.append(ch)
    text = "".join(kept)
    out: list[str] = []
    i = 0
    while i < len(text):
        arrow = text.find("=>", i)
        if arrow < 0:
            out.append(text[i:])
            break
        out.append(text[i:arrow])
        i = _expr_end(text, arrow + 2, stops=(";", ","))
    return "".join(out)


# --------------------------------------------------------------------------- #
# Contract 1 — Configure wires, it does not read the world or other stores
# --------------------------------------------------------------------------- #

#: Reads that must not appear at the top level of a ``Configure`` method.
FORBIDDEN_IN_CONFIGURE = re.compile(
    r"World\.(?:Mobiles|Items|FindMobile|FindItem|Load)\b"
    r"|\b[A-Z]\w*\.Profiles\.\w"
    r"|\b[A-Z]\w*Hooks\.\w+\.Invoke\b"
)


def configure_wiring_violations() -> list[dict[str, object]]:
    """Configure methods that read the world / another store outside a deferred handler."""
    violations: list[dict[str, object]] = []
    for path in content_sources():
        src = read_source(path)
        for line, body in method_spans(src, "Configure"):
            for match in FORBIDDEN_IN_CONFIGURE.finditer(top_level(body)):
                violations.append({"file": path.name, "line": line, "snippet": match.group(0)})
    return violations


def configure_method_count() -> int:
    return sum(len(method_spans(read_source(p), "Configure")) for p in content_sources())


# --------------------------------------------------------------------------- #
# Contract 2 — stores do not read other stores during Deserialize
# --------------------------------------------------------------------------- #

_DECL = re.compile(r"class\s+(\w+)\s*:\s*GenericPersistence\b")
_CTOR = re.compile(r'GenericPersistence\(\s*"([^"]+)"\s*,\s*(-?\d+)')
_BASE = re.compile(r'base\(\s*"([^"]+)"\s*,\s*(-?\d+)')
_STATIC_PROFILES = re.compile(r"static\s+(?:readonly\s+)?(\w+)\s+Profiles\b")
_PROFILES_USE = re.compile(r"\b(\w+)\.Profiles\b")


def parse_stores() -> dict[str, dict[str, object]]:
    """``store class -> {file, name, priority}`` for every ``GenericPersistence`` store."""
    stores: dict[str, dict[str, object]] = {}
    for path in content_sources():
        src = read_source(path)
        for match in _DECL.finditer(src):
            cls = match.group(1)
            window = src[match.end() : match.end() + 2000]
            ctor = _CTOR.search(window) or _BASE.search(window)
            stores[cls] = {
                "file": path.name,
                "name": ctor.group(1) if ctor else None,
                "priority": int(ctor.group(2)) if ctor else None,
            }
    return stores


def holder_map() -> dict[str, str]:
    """``Holder`` class -> store class it exposes through its ``Profiles`` property."""
    holders: dict[str, str] = {}
    for path in content_sources():
        match = _STATIC_PROFILES.search(read_source(path))
        if match:
            holders[path.stem] = match.group(1)
    # Static accessors whose declaring file name is not the holder name.
    holders["ClassCreation"] = "CharacterProfiles"
    holders["ClassGear"] = "GearProfiles"
    return holders


def file_methods(src: str) -> dict[str, list[str]]:
    out: dict[str, list[str]] = {}
    pattern = re.compile(
        r"\b(?:public|internal|private|protected|static|override|new|virtual|sealed|\s)+?"
        r"(\w+)\s*\(([^)]*)\)\s*(=>|\{)"
    )
    for match in pattern.finditer(src):
        name, kind = match.group(1), match.group(3)
        if kind == "{":
            start = src.index("{", match.end() - 1)
            end = _match_pair(src, start, "{", "}")
            out.setdefault(name, []).append(src[start : end + 1])
        else:
            end = _expr_end(src, match.end())
            out.setdefault(name, []).append("{" + src[match.end() : end] + "}")
    return out


_RECEIVER_CALL = re.compile(r"\b[A-Z]\w*\.(\w+)\s*\(")
_BARE_CALL = re.compile(r"(?<![\w.])([A-Z]\w*)\s*\(")


def expand_methods(methods: dict[str, list[str]], root: str, depth: int = 3) -> str:
    """Concatenate ``root`` and same-file methods it calls (receiver or bare), to ``depth``."""
    seen: set[str] = set()
    stack = [(root, 0)]
    text: list[str] = []
    while stack:
        name, d = stack.pop()
        if name in seen or d > depth:
            continue
        seen.add(name)
        for body in methods.get(name, []):
            text.append(body)
            for match in _RECEIVER_CALL.finditer(body):
                stack.append((match.group(1), d + 1))
            for match in _BARE_CALL.finditer(body):
                stack.append((match.group(1), d + 1))
    return "\n".join(text)


def store_cross_reads() -> dict[str, object]:
    """Cross-store ``.Profiles`` reads by load phase.

    ``deserialize`` lists reads reachable from a store's ``Deserialize`` (these must be empty —
    they would impose a load-order dependency). ``postdeserialize`` maps each target store to the
    stores that read it from ``PostDeserialize`` (safe: all stores are loaded by then).
    """
    stores = parse_stores()
    holders = holder_map()
    file_cls = {row["file"]: cls for cls, row in stores.items()}
    deserialize: list[dict[str, object]] = []
    postdeserialize: dict[str, list[str]] = {}
    for path in content_sources():
        src = read_source(path)
        methods = file_methods(src)
        reader = file_cls.get(path.name)
        for phase in ("Deserialize", "PostDeserialize"):
            if phase not in methods:
                continue
            for match in _PROFILES_USE.finditer(expand_methods(methods, phase)):
                target = holders.get(match.group(1))
                if target not in stores:
                    continue
                if phase == "Deserialize":
                    deserialize.append({"file": path.name, "reader": reader, "target": target})
                else:
                    readers = postdeserialize.setdefault(target, [])
                    if reader not in readers:
                        readers.append(reader)
    return {"deserialize": deserialize, "postdeserialize": postdeserialize}


# --------------------------------------------------------------------------- #
# Contract 3 — the discovery mask is full; the ordered axis carries new entries
# --------------------------------------------------------------------------- #

_NUMERIC_SUFFIX = re.compile(r"(?i)[ul]+$")


def _as_int(token: str) -> int:
    token = token.strip()
    negative = token.startswith("-")
    if negative:
        token = token[1:]
    value = int(_NUMERIC_SUFFIX.sub("", token), 0)
    return -value if negative else value


def _eval_enum_value(expr: str) -> int:
    expr = expr.strip()
    if "(" in expr:  # e.g. (int)CompanionEntry.VaelAtRest + 1
        expr = expr.split(")", 1)[1].strip()
    if expr.startswith("+"):
        expr = expr[1:].strip()
    if "<<" in expr:
        base, _, shift = expr.partition("<<")
        return _as_int(base) << _as_int(shift)
    if "|" in expr:
        value = 0
        for part in expr.split("|"):
            value |= _as_int(part)
        return value
    return _as_int(expr)


def _split_top_commas(body: str) -> list[str]:
    parts: list[str] = []
    depth = 0
    current: list[str] = []
    for ch in body:
        if ch in "([{":
            depth += 1
        elif ch in ")]}":
            depth -= 1
        if ch == "," and depth == 0:
            parts.append("".join(current))
            current = []
        else:
            current.append(ch)
    parts.append("".join(current))
    return parts


def parse_enum_members(src: str, enum_name: str) -> list[tuple[str, int]]:
    """``(name, value)`` members of an enum, evaluating ``1UL << n`` and ``|`` initialisers."""
    match = re.search(r"enum\s+" + re.escape(enum_name) + r"\b[^{]*\{", src)
    if not match:
        raise KeyError(enum_name)
    start = match.end() - 1
    end = _match_pair(src, start, "{", "}")
    body = src[start + 1 : end]
    body = re.sub(r"//[^\n]*", "", body)
    body = re.sub(r"/\*.*?\*/", "", body, flags=re.S)
    members: list[tuple[str, int]] = []
    value = -1
    for chunk in _split_top_commas(body):
        chunk = chunk.strip()
        if not chunk:
            continue
        if "=" in chunk:
            name, expr = chunk.split("=", 1)
            value = _eval_enum_value(expr)
        else:
            name = chunk
            value += 1
        members.append((name.strip(), value))
    return members


def story_discoveries() -> list[tuple[str, int]]:
    return parse_enum_members(read_source(PORTRAIT_PROTOCOL), "StoryDiscoveries")


def companion_entries() -> list[tuple[str, int]]:
    return parse_enum_members(read_source(STORY_JOURNAL), "CompanionEntry")


def discovery_count() -> int:
    """Value of ``StoryJournal.DiscoveryCount`` — one past the last ordered id.

    Declared as ``(int)CompanionEntry.VaelAtRest + 1``; derived from the enum itself so the two
    cannot disagree.
    """
    entries = companion_entries()
    if not entries:
        raise KeyError("CompanionEntry")
    return max(value for _, value in entries) + 1


# --------------------------------------------------------------------------- #
# Evidence freshness — stale provenance is not the same as failed qualification
# --------------------------------------------------------------------------- #

IN_REPO = ("src/", "shared/", "tests/", "tools/", "docs/", "art/", "patches/")
_HASH_KEYS = ("sha256", "hash", "digest", "sha1")
_PATH_KEYS = ("path", "file")


def _is_hash(value: object) -> bool:
    return isinstance(value, str) and len(value) in (40, 64) and all(c in "0123456789abcdefABCDEF" for c in value)


def _walk(node: object):
    if isinstance(node, dict):
        yield node
        for value in node.values():
            yield from _walk(value)
    elif isinstance(node, list):
        for value in node:
            yield from _walk(value)


_HASH_TABLES = ("sourceHashes", "inputHashes", "hashes")


def evidence_references(doc: object) -> list[tuple[str, str]]:
    """``(path, recorded_hash)`` pairs the evidence explicitly vouches for.

    Covers both ``{"path": ..., "sha256": ...}`` records and ``{"sourceHashes": {path: hash}}``
    tables. Only files the evidence names are returned.
    """
    refs: list[tuple[str, str]] = []
    for node in _walk(doc):
        if not isinstance(node, dict):
            continue
        for table_key in _HASH_TABLES:
            table = node.get(table_key)
            if isinstance(table, dict):
                for path, digest in table.items():
                    if isinstance(path, str) and _is_hash(digest):
                        refs.append((path, digest))
        path = next((node[k] for k in _PATH_KEYS if isinstance(node.get(k), str)), None)
        if path is None:
            continue
        digest = next((node[k] for k in _HASH_KEYS if _is_hash(node.get(k))), None)
        if digest:
            refs.append((path, digest))
    return refs


def classify_evidence(doc: object, root: Path | None = None) -> tuple[str, list[str]]:
    """Classify one evidence document.

    Returns ``(status, reasons)`` where status is one of:

    * ``failed``  — the evidence self-reports failure (``verified: false``); its own claim no
      longer holds.
    * ``stale``   — an in-repo file it vouches for has changed or vanished since qualification
      (provenance drift; expected history, surfaced for adjudication rather than auto-invalidated).
    * ``ok``      — every in-repo reference verified.
    * ``unverifiable`` — only external references, snapshot counters, or no hashes at all.

    Files the evidence does not name are never consulted, so an unrelated change cannot
    invalidate it.
    """
    root = root or ROOT
    reasons: list[str] = []

    if isinstance(doc, dict) and doc.get("verified") is False:
        return "failed", ["evidence self-reports verified=false"]

    checked = 0
    stale = False
    for path, digest in evidence_references(doc):
        if not path.startswith(IN_REPO):
            reasons.append(f"external reference not checked: {path}")
            continue
        target = root / path
        if not target.is_file():
            stale = True
            reasons.append(f"referenced file missing: {path}")
            continue
        checked += 1
        actual = hashlib.sha256(target.read_bytes()).hexdigest()
        if actual.lower() != digest.lower():
            stale = True
            reasons.append(f"hash changed since qualification: {path}")

    if stale:
        return "stale", reasons
    if checked:
        return "ok", reasons
    return "unverifiable", reasons


# --------------------------------------------------------------------------- #
# Small public helpers used directly by the tests
# --------------------------------------------------------------------------- #


def deserialize_cross_reads_in(src: str) -> list[str]:
    """Receivers of cross-store ``.Profiles`` reads reachable from ``Deserialize`` in ``src``.

    Thin wrapper over the same analysis :func:`store_cross_reads` uses, so the rule can be
    exercised on synthetic source.
    """
    holders = holder_map()
    methods = file_methods(src)
    if "Deserialize" not in methods:
        return []
    found = []
    for match in _PROFILES_USE.finditer(expand_methods(methods, "Deserialize")):
        if holders.get(match.group(1)):
            found.append(match.group(1))
    return found


def enum_underlying_type(src: str, enum_name: str) -> str | None:
    match = re.search(r"enum\s+" + re.escape(enum_name) + r"\s*:\s*(\w+)", src)
    return match.group(1) if match else None


def story_discoveries_consumers() -> set[str]:
    """Every ``StoryDiscoveries.<Name>`` token referenced anywhere in the sources."""
    used: set[str] = set()
    paths = list(content_sources()) + [PORTRAIT_PROTOCOL, STORY_JOURNAL]
    for path in paths:
        used |= set(re.findall(r"StoryDiscoveries\.(\w+)", read_source(path)))
    return used
