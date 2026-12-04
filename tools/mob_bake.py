"""Bake editable monster stats from the reviewed UO-to-Diablo II catalogue."""

import csv
import hashlib
import json
import re
from pathlib import Path

BALANCE = Path(__file__).resolve().parents[1] / "data/Sanctuary/Balance"
DIFFICULTIES = {"Normal": "", "Nightmare": "(N)", "Hell": "(H)"}
MAX_LEVEL = 99
MAX_LIFE = 65_000
PLAYER_COUNTS = (1, 3, 5)
LEVEL_COLUMNS = [
    f"L-{stat}{suffix}" for suffix in DIFFICULTIES.values()
    for stat in ("HP", "AC", "TH", "DM", "XP")
]
RESISTANCES = {
    "physical": "ResDm", "magic": "ResMa", "fire": "ResFi", "lightning": "ResLi",
    "cold": "ResCo", "poison": "ResPo",
}


def load_json(path):
    return json.loads(path.read_text(encoding="utf-8"))


def parse_spawn_chance(value):
    if value is None:
        return None
    if isinstance(value, str):
        value = value.strip()
        if not value:
            return None
        try:
            value = int(value.removesuffix("%"))
        except ValueError:
            raise ValueError("Enter a whole spawn chance from 1 to 100%, or leave it blank") from None
    if type(value) is not int or not 1 <= value <= 100:
        raise ValueError("Enter a whole spawn chance from 1 to 100%, or leave it blank")
    return value


def pool_chance_summary(mobs):
    chances = [mob["spawnChancePercent"] for mob in mobs if "spawnChancePercent" in mob]
    if not chances:
        return ""
    total = f"Pool total {sum(chances)}% / 100%"
    missing = len(mobs) - len(chances)
    if missing:
        total += f" · Missing chances {missing}"
    return total


def project_levels(source, pin):
    raw = source.read_bytes()
    if hashlib.sha256(raw).hexdigest() != pin["tables"]["MonLvl"]["sha256"]:
        raise ValueError("MonLvl.txt does not match Sanctuary’s pinned source")
    rows = csv.DictReader(raw.decode("utf-8-sig").splitlines(), delimiter="\t")
    levels = {int(row["Level"]): row for row in rows if row["Level"].isdigit()}
    return [[int(levels[level][column]) for column in LEVEL_COLUMNS] for level in range(1, MAX_LEVEL + 1)]


def write_level_table(source, balance=BALANCE):
    pin = load_json(balance / "d2-creature-fields.json")
    levels = project_levels(source, pin)
    # Keep each level on its own line so the checked-in projection stays easy to inspect.
    metadata = {
        "sourceCommit": pin["sourceCommit"],
        "sourceSha256": pin["tables"]["MonLvl"]["sha256"],
        "firstLevel": 1,
        "columns": LEVEL_COLUMNS,
    }
    text = json.dumps(metadata, indent=2).removesuffix("\n}") + ',\n  "levels": [\n'
    text += ",\n".join("    " + json.dumps(row) for row in levels) + "\n  ]\n}\n"
    (balance / "mob-bake-levels.json").write_text(text, encoding="utf-8")


class MobCatalog:
    def __init__(self, balance=BALANCE):
        rewards = load_json(balance / "creature-rewards.json")
        variants = load_json(balance / "creature-difficulties.json")
        pin = load_json(balance / "d2-creature-fields.json")
        levels = load_json(balance / "mob-bake-levels.json")
        self.source_commit = rewards["sourceCommit"]
        if (any(table["sourceCommit"] != self.source_commit for table in (pin, variants, levels))
                or levels["sourceSha256"] != pin["tables"]["MonLvl"]["sha256"]
                or levels["firstLevel"] != 1 or levels["columns"] != LEVEL_COLUMNS
                or len(levels["levels"]) != MAX_LEVEL
                or any(len(row) != len(LEVEL_COLUMNS) for row in levels["levels"])):
            raise ValueError("The mob creator’s stat tables do not match the pinned creature catalogue")
        self.levels = levels["levels"]
        self.appearances = {row["id"]: row["body"] for row in load_json(balance / "monster-appearances.json")}
        self.sources = {
            variant["sourceStats"]["Id"]: variant["sourceStats"]
            for group in variants["groups"] for variant in group["variants"].values()
        }
        self.bases = {
            base: group["variants"]
            for group in rewards["groups"] for base in group["types"]
            if any(profile["enabled"] for profile in group["variants"].values())
        }
        for profiles in self.bases.values():
            for profile in profiles.values():
                if profile["enabled"] and profile["reference"] not in self.sources:
                    raise ValueError(f"Missing Diablo II source for {profile['reference']}")
        self.abilities_by_school = {}
        for row in load_json(balance / "npc-uo-abilities.json"):
            self.abilities_by_school.setdefault(row["school"], []).append(row["name"])
        self.abilities = {
            name for names in self.abilities_by_school.values() for name in names
        }

    def bake(self, name, base, level, difficulty, abilities=(), custom_ability="", *, players=1,
             spawn_chance=None, appearance=None, maximum_level=None):
        name = name.strip()
        if not name:
            raise ValueError("Enter a monster name")
        if difficulty not in DIFFICULTIES:
            raise ValueError("Choose Normal, Nightmare, or Hell")
        if type(level) is not int or not 1 <= level <= MAX_LEVEL:
            raise ValueError(f"Enter a whole level from 1 to {MAX_LEVEL}")
        if maximum_level is None:
            maximum_level = level
        if type(maximum_level) is not int or not level <= maximum_level <= MAX_LEVEL:
            raise ValueError(f"Enter a maximum level from {level} to {MAX_LEVEL}, or leave it blank")
        if type(players) is not int or players not in PLAYER_COUNTS:
            raise ValueError("Choose a player count of 1, 3, or 5")
        chance = parse_spawn_chance(spawn_chance)
        if base not in self.bases or not self.bases[base][difficulty]["enabled"]:
            raise ValueError(f"Choose a base mob with a reviewed {difficulty} counterpart")
        abilities = list(dict.fromkeys(abilities))
        unknown = set(abilities) - self.abilities
        if unknown:
            raise ValueError("Unknown NPC abilities: " + ", ".join(sorted(unknown)))

        reference = self.bases[base][difficulty]["reference"]
        row = self.sources[reference]
        mob = {
            "name": name,
            "baseMob": base,
            "counterpart": reference,
            "level": level,
            "difficulty": difficulty,
            "players": players,
            **self.level_stats(row, level, difficulty, players),
            "abilities": abilities,
            "customAbility": custom_ability.strip(),
        }
        if maximum_level > level:
            mob["maximumLevel"] = maximum_level
            mob["levelStats"] = {
                str(rank): self.level_stats(row, rank, difficulty, players)
                for rank in range(level, maximum_level + 1)
            }
        if chance is not None:
            mob["spawnChancePercent"] = chance
        if appearance:
            if appearance not in self.appearances:
                raise ValueError("Choose an appearance from the monster catalogue")
            mob["appearance"] = appearance
            mob["body"] = self.appearances[appearance]
        return mob

    def level_stats(self, row, level, difficulty, players):
        suffix = DIFFICULTIES[difficulty]
        factors = dict(zip(LEVEL_COLUMNS, self.levels[level - 1]))

        def raw(field):
            return int(row[field + suffix] or 0)

        def scaled(field, factor):
            value = raw(field)
            return value if row["noRatio"] == "1" else value * factors[f"L-{factor}{suffix}"] // 100

        def attack(mode):
            return {
                "minDamage": max(1, scaled(mode + "MinD", "DM")),
                "maxDamage": max(1, scaled(mode + "MaxD", "DM")),
                "attackRating": max(1, scaled(mode + "TH", "TH")),
            }

        attacks = {
            mode: attack(mode) for mode in ("A1", "A2")
            if any(raw(mode + field) for field in ("MinD", "MaxD", "TH"))
        }
        base_life = max(1, scaled("maxHP" if difficulty == "Normal" else "MaxHP", "HP"))
        base_xp = raw("Exp") * factors[f"L-XP{suffix}"] // 100
        # Match DungeonPlayerScaling.Scale after the one-player stats have been baked.
        multiplier = (players + 1) // 2
        return {
            "baseStats": {"life": base_life, "experience": base_xp},
            "stats": {
                "life": min(MAX_LIFE, base_life * multiplier),
                "defense": max(1, scaled("AC", "AC")),
                "attacks": attacks,
                "resistances": {element: raw(field) for element, field in RESISTANCES.items()},
                "blockChance": raw("ToBlock"),
                "drainEffectiveness": raw("Drain"),
                "chillEffectiveness": raw("coldeffect"),
                "experience": base_xp * multiplier,
            },
        }


def number_span(first, last):
    return f"{first:,}" if first == last else f"{first:,}–{last:,}"


def level_span(mob):
    return number_span(mob["level"], mob.get("maximumLevel", mob["level"]))


def stat_span(mob, stat):
    rows = mob.get("levelStats")
    values = [stat(row["stats"]) for row in rows.values()] if rows else [stat(mob["stats"])]
    return number_span(min(values), max(values))


def base_mob_label(type_name):
    name = type_name.rsplit(".", 1)[-1]
    return re.sub(r"(?<=[a-z0-9])(?=[A-Z])|(?<=[A-Z])(?=[A-Z][a-z])", " ", name)


def markdown_text(value):
    value = " ".join(value.split())
    return re.sub(r"([\\`*_{}\[\]()#+.!<>|~&])", r"\\\1", value)


def mob_sheet(title, mobs, source_commit):
    if not mobs:
        raise ValueError("Add at least one monster to the spawn plan")
    sections = [f"# {markdown_text(title) or 'Mob Sheet'}", f"Diablo II stat source `{source_commit}`."]
    if total := pool_chance_summary(mobs):
        sections.append(total)
    for mob in mobs:
        description = (
            f'{base_mob_label(mob["baseMob"])} · Level {level_span(mob)} · {mob["difficulty"]}'
            f' · Players {mob.get("players", 1)} · {stat_span(mob, lambda stats: stats["life"])} HP'
        )
        if "spawnChancePercent" in mob:
            description += f' · {mob["spawnChancePercent"]}% spawn chance'
        if "appearance" in mob:
            description += " · " + mob["appearance"].replace("-", " ").title()
        sections.extend([
            f'## {markdown_text(mob["name"])}',
            description,
            "```json\n" + json.dumps(mob, indent=2, ensure_ascii=False) + "\n```",
        ])
    return "\n\n".join(sections) + "\n"
