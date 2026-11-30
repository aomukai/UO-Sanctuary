# Named-item spells still to wire up

Each row names the remaining spell and how the item needs to deliver it. See [runtime readiness](named-item-readiness.md) for acquisition and equipment requirements.

0 source-spawnable items have a spell or skill dependency. 0 more Set pieces are waiting for their partners.

Regenerate with `python3 tools/build_named_skill_backlog.py`.

## Source-spawnable items to revisit

| ID | Item | Prerequisite spells/skills and systems |
| --- | --- | --- |

## Source-inactive or recipe-only definitions

| ID | Item | Prerequisite spells/skills and systems |
| --- | --- | --- |
| unique/420 | Defender's Bile | own `gethit-skill`: Bone Armor (mechanical route implemented) — on-taking-hit proc dispatcher |
| unique/421 | Guardian's Thunder | own `gethit-skill`: Cyclone Armor (mechanical route implemented) — on-taking-hit proc dispatcher |
| unique/422 | Protector's Frost | own `gethit-skill`: Frozen Armor (mechanical route implemented) — on-taking-hit proc dispatcher |
| unique/425 | Guardian's Light | own `gethit-skill`: Psychic Ward (mechanical route implemented) — on-taking-hit proc dispatcher |
| piece/127 | Warlord's Conquest | full `aura`: Meditation (mechanical route implemented) — equipped aura lifecycle, radius and stacking |
| piece/128 | Warlord's Lust | full `aura`: Meditation (mechanical route implemented) — equipped aura lifecycle, radius and stacking |
| piece/129 | Warlord's Mantle | full `aura`: Meditation (mechanical route implemented) — equipped aura lifecycle, radius and stacking |
| piece/130 | Warlord's Crushers | full `aura`: Meditation (mechanical route implemented) — equipped aura lifecycle, radius and stacking |
| piece/131 | Warlord's Authority | full `aura`: Meditation (mechanical route implemented) — equipped aura lifecycle, radius and stacking |

## Set-wide dependencies

| Set | Pieces withheld | Partial/full prerequisites |
| --- | --- | --- |
| Warlord's Glory | piece/127, piece/128, piece/129, piece/130, piece/131 | full `aura`: Meditation (mechanical route implemented) — equipped aura lifecycle, radius and stacking |

## Other pieces held with their set

| ID | Item | Set ID |
| --- | --- | --- |

Before releasing a row, implement and test every listed skill and its delivery mechanism, then review all remaining runtime gates. Test real acquisition, saved rolls/charges, equip/unequip, broken/unidentified suppression, death, trading and save/reload. Release complete sets together. Source-disabled definitions stay disabled. Renewed Cold Rupture also has the separately tracked missing source property `Gelid-Affix5`; no effect has been invented.
