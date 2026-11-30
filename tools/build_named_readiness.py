#!/usr/bin/env python3
"""Check the real C# eligibility export and build the complete named-item return list."""
import argparse
import hashlib
import json
from collections import Counter
from pathlib import Path

ROOT = Path(__file__).resolve().parents[1]
AUDIT = ROOT / 'tools/reference/named-item-runtime-audit.json'
OUTPUT = ROOT / 'tools/reference/reports/named-item-readiness.md'


def digest(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def require(ok, why):
    if not ok:
        raise ValueError(why)


def revisit(reason):
    if reason == 'Named Grimoire loot and equip support':
        return 'Give named Grimoires a loot item, off-hand slot rules, identification, and save support.'
    if reason == 'No reviewed equipment appearance':
        return 'Review representation, slot/activation rules and client art; jewels need their socket consumers too.'
    if reason == 'Set has unavailable pieces':
        return 'Complete every held partner and bonus before enabling the whole set.'
    if reason == 'Set requires dual wielding':
        return 'Implement both-hand equipment, attack/stat rules and save/wardrobe/death behavior.'
    if reason.startswith('Effect: ') or reason.startswith('Set effect: '):
        code = reason.split(': ', 1)[1]
        if code.endswith(tuple('Affix' + str(n) for n in range(1, 7))) or code == 'roguesbow-affix1':
            return 'Resolve the exact pinned property group and all argument ranges/delivery systems; never invent missing Gelid-Affix5.'
        if code in {'hit-skill', 'gethit-skill', 'att-skill', 'kill-skill', 'death-skill', 'levelup-skill', 'charged', 'oskill', 'aura', 'skill'}:
            return 'Use the per-item skill list; implement both the skill and its exact trigger, aura, charges or granted-rank delivery.'
        guides = {
            'fireskill': 'Add source fire-skill tagging and learned-rank bonuses across classes; this does not grant unlearned spells.',
            'skill-rand': 'Persist the selected source skill and rank, then implement every possible skill effect.',
            'randclassskill': 'Persist the selected source class and apply its learned skill ranks correctly.',
            'skilltab': 'Bind the exact source class/tree and ensure every affected learned rank reaches its actual consumer.',
            'skilltab-war': 'Implement the Warlock source tree, bindings and skill consumers.',
            'war': 'Implement the source Warlock class and class skill bonuses.',
            'slow': 'Implement independent timed slow with source caps/duration, movement/attack consumers and persistence; Cannot Be Frozen must not remove it.',
            'freeze': 'Implement source freeze chance/duration, target restrictions, AI/root ownership and expiry/reload restoration.',
            'stupidity': 'Implement source blind/vision restriction and targeting/AI lifecycle.',
            'howl': 'Implement source flee behavior, target restrictions and AI restoration.',
            'dmg-ac': 'Implement source per-hit target defence reduction, stacking/scope and lifecycle.',
            'dmg-to-mana': 'Verify source event/mitigation order and route incoming damage to mana once; explicitly test damage-over-time and shield interactions.',
            'rep-dur': 'Implement source repair rate/clock, maximum durability and elapsed-time persistence without scanning the world.',
            'rep-quant': 'Implement replenishing throwing/ammunition quantities, rate/clock, stack caps and persistence.',
            'stack': 'Implement source stack capacity and quantity-consuming attacks/trade/save behavior.',
            'pierce': 'Implement projectile continuation, chance and repeat-hit/range/LOS/friendly checks; this is separate from resistance pierce.',
            'stamdrain': 'Implement the source running/stamina-drain consumer and verify its units.',
            'cheap': 'Apply the source discount consistently to actual vendor quotes and final transactions.',
            'rip': 'Mark appropriate corpses and honor the flag in every revival/corpse-skill consumer while preserving ordinary loot.',
            'bloody': 'Implement the source blood/death visual adaptation and actual client display.',
            'state': 'Implement the vampire transformation, class movement/casting/equipment rules and equip/break/unequip/save restoration; golden set auras already work.',
            'fade': 'Implement the source transparency/appearance state and removal/reload restoration.',
            'reanimate': 'Implement source monster template, on-kill ownership, AI, lifetime and persistence.',
            'magicarrow': 'Implement the source Magic Arrow replacement attack and its ammunition/damage rules.',
            'explosivearrow': 'Implement the source exploding-arrow replacement attack, area targeting and damage rules.',
        }
        if code.startswith('pierce-immunity-'):
            return 'Implement the source immunity-breaking mechanic, penalties, scope and interaction with ordinary pierce.'
        return guides.get(code, 'Audit the pinned property definition, arguments, units and all damage/skill consumers before enabling it.')
    return 'Honor the stated class, quest, recipe or source-acquisition restriction; add its actual prerequisite before enabling it.'


def runtime_inputs(root):
    inputs = {p.relative_to(root).as_posix()
              for directory in ['src/Sanctuary.Content', 'shared', 'data/Sanctuary/Balance']
              for p in (root / directory).iterdir() if p.is_file() and p.suffix in {'.cs', '.json'}}
    inputs.update(p.relative_to(root).as_posix() for p in (root / 'patches/ModernUO').glob('*.patch'))
    inputs.update(p.relative_to(root).as_posix() for p in (root / 'patches/ClassicUO').glob('*.patch'))
    inputs.update('tests/Sanctuary.Integration/' + name for name in ['NamedGearChecks.cs', 'NamedLifecycleChecks.cs', 'NamedVisualUiChecks.cs'])
    return inputs


def validate(audit, root=ROOT, assembly=None):
    require(audit['SchemaVersion'] == 1, 'Unknown runtime audit version')
    require(set(audit['InputHashes']) == runtime_inputs(root),
            'Incomplete runtime input inventory: reexport after adding/removing sources')
    for name, expected in audit['InputHashes'].items():
        path = (root / name).resolve()
        require(path.is_relative_to(root.resolve()), 'Audit input escapes workspace')
        require(digest(path) == expected, 'Stale named runtime evidence: ' + name)
    if assembly:
        require(digest(assembly) == audit['ContentAssemblySha256'], 'Runtime audit assembly differs')
    return validate_definitions(audit, root)


def validate_definitions(audit, root=ROOT):
    require(audit['SchemaVersion'] == 1, 'Unknown runtime audit version')
    balance = root / 'data/Sanctuary/Balance'
    source = {d['id']: d for file in ['unique-items', 'set-items']
              for d in json.loads((balance / (file + '.json')).read_text())}
    rows = audit['Definitions']
    ids = [r['Id'] for r in rows]
    require(len(set(ids)) == len(ids) and set(ids) == set(source), 'Runtime audit lost or duplicated named definitions')
    by_id = {r['Id']: r for r in rows}
    for row in rows:
        definition = source[row['Id']]
        for field in ['Name', 'Rarity', 'BaseCode', 'SetId', 'SourceAvailability']:
            require(row[field] == definition[field[0].lower() + field[1:]], 'Runtime identity differs: ' + row['Id'])
        require(isinstance(row['Available'], bool) and isinstance(row['Reasons'], list), 'Invalid runtime decision')
        require(row['Available'] == (not row['Reasons']), 'Eligibility and blockers disagree: ' + row['Id'])
        require(not row['Available'] or definition['sourceSpawnable'], 'Source-inactive definition enabled')
        if row['BaseCode'] in {'cm1', 'cm2', 'cm3'}:
            require(not row['Available'] and 'Charms are excluded by project policy' in row['Reasons'], 'Excluded charm enabled or lost policy')
    for item_set in json.loads((balance / 'equipment-sets.json').read_text()):
        active = [by_id[i]['Available'] for i in item_set['pieceIds']]
        require(not any(active) or all(active), 'Partially enabled set: ' + item_set['name'])
    return rows


def render(audit):
    rows = sorted(audit['Definitions'], key=lambda r: (r['Rarity'], int(r['Id'].split('/')[1])))
    ready = Counter(r['Rarity'] for r in rows if r['Available'])
    excluded = [r for r in rows if r['BaseCode'] in {'cm1', 'cm2', 'cm3'}
                or 'Quest artifacts are excluded by project policy' in r['Reasons']]
    crafted = [r for r in rows if 'Available from master Inscription' in r['Reasons']]
    blocked = [r for r in rows if not r['Available'] and r not in excluded and r not in crafted
               and r['SourceAvailability'] == 'SpawnableDefinition']
    inactive = [r for r in rows if not r['Available'] and r not in excluded and r['SourceAvailability'] != 'SpawnableDefinition']
    reasons = Counter(reason for r in blocked for reason in r['Reasons'])
    unique_work = [r for r in blocked if r['Rarity'] == 'Unique']
    quests = sum('Quest-only base requires its quest acquisition path' in row['Reasons'] for row in unique_work)
    facets = sum(row['Name'] == 'Rainbow Facet' for row in unique_work)
    grimoires = sum('Named Grimoire loot and equip support' in row['Reasons'] for row in unique_work)
    effects = len(unique_work) - quests - facets - grimoires
    unique_summary = ', '.join(f'{n} {label}' for n,label in [
        (quests,'quest items'), (facets,'Rainbow Facets'), (grimoires,'Grimoires'),
        (effects,'items with unfinished effects')] if n)
    set_work = [r for r in blocked if r['Rarity'] == 'Set']
    skill_rows = {row['id']: row for row in json.loads(
        (ROOT / 'data/Sanctuary/Balance/named-skill-backlog.json').read_text())['items']}
    lines = ['# Named-item readiness', '',
             f"**{ready['Unique']} Uniques and {ready['Set']} Set pieces are enabled.** "
             f"**{len(unique_work)} Uniques and {len(set_work)} Set pieces still need work.**", '',
             *(([f'The remaining Uniques include {unique_summary}.', '']) if unique_summary else []),
             f'{len(crafted)} Rainbow Facet variants come from successful rune recipes at 120 Inscription.', '',
             f'{len(inactive)} source records are inactive, incomplete, or recipe-only. '
             f'{len(excluded)} Charm and quest artifact definitions are excluded by project policy.', '',
             'Use [Uniques still to finish](#uniques-still-to-finish) for the per-item checklist and '
             '[remaining spell details](deferred-named-skills.md) for the source skills. '
             'The availability counts come from the server factory fixture. '
             'Regenerate with `python3 tools/build_named_readiness.py`.', '',
             '## Outstanding blocker inventory', '', '| Blocker | Definitions | Return requirement |', '| --- | ---: | --- |']
    def workstream(reason):
        code = reason.split(': ', 1)[-1]
        if code in {'skill', 'skilltab', 'war', 'skilltab-war', 'allskills', 'fireskill', 'oskill', 'skill-rand', 'randclassskill',
                    'hit-skill', 'gethit-skill', 'att-skill', 'kill-skill', 'death-skill', 'levelup-skill', 'charged', 'aura',
                    'reanimate', 'magicarrow', 'explosivearrow'}:
            return 'Class skills and effect delivery'
        if code in {'slow', 'freeze', 'stupidity', 'howl', 'dmg-ac', 'dmg-to-mana', 'pierce', 'rip', 'bloody', 'stamdrain'} or code.startswith('pierce-immunity-'):
            return 'Shared combat, statuses and projectiles'
        if code in {'rep-dur', 'rep-quant', 'stack', 'cheap'}:
            return 'Durability, quantities and prices'
        if code in {'state', 'fade'} or reason == 'No reviewed equipment appearance' or reason == 'Set requires dual wielding':
            return 'Equipment, sockets and appearance'
        if reason == 'Set has unavailable pieces':
            return 'Whole-set dependency gate'
        return 'Source groups, restrictions and unresolved data'
    groups = {}
    for row in blocked:
        for reason in row['Reasons']:
            name = workstream(reason)
            group = groups.setdefault(name, {'items': set(), 'reasons': set()})
            group['items'].add(row['Id']); group['reasons'].add(reason)
    board = ['', '## Dependency map', '',
             'Counts overlap: one item may need several systems. Shared combat, maintenance and set visuals are implemented. '
             'The remaining work is grouped below; whole-set partner gates clear automatically when every piece and bonus works.', '',
             '| Workstream | Held definitions | Remaining gates |', '| --- | ---: | --- |']
    descriptions = {
        'Class skills and effect delivery': 'Implement each listed skill/effect and its proc, aura, charge or cross-class delivery. A rank bonus alone does not complete these paths.',
        'Equipment, sockets and appearance': 'The item rows identify the remaining equipment and appearance dependencies, including vampire form.',
        'Source groups, restrictions and unresolved data': 'The item rows identify unresolved source data, saved source-group choices, or restrictions that still need implementation.',
        'Whole-set dependency gate': 'These are dependent partner pieces, not separate mechanics. Release the whole set after all pieces and bonuses work.',
    }
    for name, group in sorted(groups.items()):
        board.append(f"| {name} | {len(group['items'])} | {descriptions.get(name, '; '.join(sorted(group['reasons'])))} |")
    # Put the map ahead of the detailed blocker inventory.
    location = lines.index('## Outstanding blocker inventory')
    lines[location:location] = board + ['']
    lines += [f'| {reason} | {count} | {revisit(reason)} |' for reason, count in sorted(reasons.items())]
    for title, group in [('Uniques still to finish', unique_work),
                         ('Set pieces still to finish', set_work),
                         ('Restricted or inactive source records', inactive)]:
        lines += ['', '## ' + title, '', '| ID | Item | What still needs work |', '| --- | --- | --- |']
        for row in group:
            details = []
            for reason in row['Reasons']:
                if reason.startswith('Effect: '):
                    code = reason.removeprefix('Effect: ')
                    matches = [dep for dep in skill_rows.get(row['Id'], {}).get('dependencies', []) if dep['code'] == code]
                    label = {'charged': 'Charged cast', 'oskill': 'Equipment-granted skill',
                             'att-skill': 'On attack', 'hit-skill': 'On striking', 'gethit-skill': 'When struck',
                             'kill-skill': 'On kill', 'death-skill': 'On death', 'levelup-skill': 'On level-up',
                             'skill': 'Skill bonus', 'aura': 'Equipped aura'}.get(code)
                    names = sorted({skill['name'] for match in matches for skill in match['skills']})
                    if label and names:
                        details.append(f"{label} for {', '.join(names)}")
                        continue
                    if code == 'magdam-rand':
                        details.append('Save the rolled physical, magic, fire, cold, lightning, or poison damage bonus')
                        continue
                    if code == 'reanimate':
                        details.append('Spawn and own a temporary allied reanimation on kill')
                        continue
                details.append(reason)
            lines.append(f"| {row['Id']} | {row['Name'].replace('|', '/')} | {'<br>'.join(details).replace('|', '/')} |")
    lines += ['', '## Eligible definitions', '', '| ID | Item | Rarity |', '| --- | --- | --- |']
    lines += [f"| {r['Id']} | {r['Name'].replace('|', '/')} | {r['Rarity']} |" for r in rows if r['Available']]
    return '\n'.join(lines) + '\n'


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument('--audit', type=Path, default=AUDIT)
    parser.add_argument('--assembly', type=Path)
    parser.add_argument('--output', type=Path, default=OUTPUT)
    parser.add_argument('--check', action='store_true')
    args = parser.parse_args()
    audit = json.loads(args.audit.read_text())
    validate(audit, assembly=args.assembly)
    result = render(audit)
    if args.check:
        require(args.output.read_text() == result, 'Named readiness list is stale; regenerate from current runtime evidence')
    else:
        args.output.write_text(result)
    print(f"Named readiness: {len(audit['Definitions'])} definitions accounted for")


if __name__ == '__main__':
    main()
