# Custom assets for monster creation

## Choose a monster appearance

In `./dev mob-creator`, choose a **Base mob** for its stat profile and an **Appearance** for its look. For an in-game preview, type `[SpawnVariant Normal RatmanArcher ratman-archer` and click a tile. In a scripted dungeon profile, `MonsterVariants.FindAppearance("ratman-archer").Body` resolves the same ID. Set ranged attacks, spells and other abilities on the encounter separately. [Mob creator and spawners](worldbuilding.md) · [Ability bank](npc-uo-abilities.md)

![Monster appearances at game scale, with native UO body numbers in the three stock-art cells](../art/monster-roles/role-guide.png)

Appearance IDs use `species-role`, such as `ogre-caster`. Select a body number below to open its full sprite sheet. The three stock entries use art from the installed UO client.

| Species | Heavy warrior | Medium archer | Light rogue | Unarmoured caster |
| --- | --- | --- | --- | --- |
| Orc | 7 · native captain | [2019](../art/monster-roles/orc-archer.png) | 182 · native bomber | [2020](../art/monster-roles/orc-caster.png) |
| Lizardman | [2021](../art/monster-roles/lizardman-warrior.png) | [2022](../art/monster-roles/lizardman-archer.png) | [2023](../art/monster-roles/lizardman-rogue.png) | [2024](../art/monster-roles/lizardman-caster.png) |
| Ratman | [2025](../art/monster-roles/ratman-warrior.png) | [2026](../art/monster-roles/ratman-archer.png) | 45 · native swordsman | [2027](../art/monster-roles/ratman-caster.png) |
| Ogre | [2028](../art/monster-roles/ogre-warrior.png) | [2029](../art/monster-roles/ogre-archer.png) | [2030](../art/monster-roles/ogre-rogue.png) | [2031](../art/monster-roles/ogre-caster.png) |
| Troll | [2032](../art/monster-roles/troll-warrior.png) | [2033](../art/monster-roles/troll-archer.png) | [2034](../art/monster-roles/troll-rogue.png) | [2035](../art/monster-roles/troll-caster.png) |

**SwampLiz** shows how one family can read as four enemies. The warrior wears plate, the melee hunter wears ranger leathers and a quiver, the slingshot uses the light rogue, and the medic carries a staff. The hunter still uses Bleed Attack in melee and the slingshot still fires at range. [Spawner and combat profiles](../src/Sanctuary.Content/SwampLizardEncounter.cs)

The role sheets have five facings and six key poses. To inspect a native creature frame by frame or pack a new role at its species’ scale, follow the reference-export and build instructions. [Art workflow](../art/monster-roles/README.md) · [Runtime appearance catalogue](../data/Sanctuary/Balance/monster-appearances.json)

## Campaign bosses and arenas

The boss numbers are server body IDs. A new monster can use the body in its own profile. The campaign boss classes supply the original fight mechanics. Use the GM destinations to see the bosses at their intended scale. [Boss animation sheets and in-game preview](../art/campaign-bosses/README.md) · [Campaign encounters](campaign.md)

| Boss and body | Visit | Arena art and placement |
| --- | --- | --- |
| King Leoric · 2005 | `[go Leoric` | Hythloth throne hall, broken lion throne and standards. [Court preview](../art/world/leoric-throne/court.jpg) · [Artwork](../art/world/leoric-throne/) · [Room builder](../src/Sanctuary.Content/LeoricThroneRoom.cs) |
| Archbishop Lazarus · 2006 | `[go Lazarus` | Deceit mausoleum, raised chancel, sacrificial altar, piers and ritual circles. [Artwork and previews](../art/world/lazarus-mausoleum/README.md) · [Room builder](../src/Sanctuary.Content/LazarusMausoleum.cs) |
| Diablo · 2007 | `[go Diablo` | Volcanic chamber, basalt causeways, animated lava light and central pentagram. [Artwork and previews](../art/world/diablo-ritual/README.md) · [Room builder](../src/Sanctuary.Content/DiabloCave.cs) |

The room builders define walking surfaces, blockers and encounter positions. Use the matching layout when reusing a room painting so creatures and players meet its stairs, piers and walls at the right tiles.

## Summons, shapeshifts and encounter costumes

The mob creator's Appearance menu covers the twenty roles above. Several other looks use an **appearance packet**. For those, the server sends the underlying mobile body plus a costume or form, and ClassicUO selects the painted animation. The client numbers below identify the artwork. The reuse column gives the server-side route.

| Look | Body or client artwork | How to reuse it |
| --- | --- | --- |
| Succubus | Server body 149 | The custom animation replaces the UO succubus. Use body 149 in a monster profile. The Warlock summon uses this same look under the internal name `SummonTainted`. [Packed animation](../art/succubus/) · [Warlock demon body mapping](../src/Sanctuary.Content/WarlockDemonAppearance.cs) |
| Druid ravens | 2000–2004, one through five ravens | The flock is one mobile. Its count selects the body and its dive uses action 4. [Sprite sheet](../art/raven/sheet.png) · [Flock body selection](../src/Sanctuary.Content/DruidRavenBody.cs) |
| Skeletal warriors | Client 2008 sword and shield, 2009 armoured | Set `DungeonProfile.SkeletalRole` to `Warrior` on a compatible skeleton body. Wild warriors progress from plain below level 10, to shield at 10, to armour at 50. [Wild monster selector](../src/Sanctuary.Content/MonsterSkeletonAppearance.cs) · [Summon artwork](../art/summon-bodies/README.md) |
| Skeletal mages | Client 2010 hat, 2011 hat and staff, 2012 robe and staff | Wild `SkeletalRole.Mage` uses the hat from level 10 and robe from level 50. Raised mages use hard ranks 5, 10 and 20 for the three outfits. Their cloth takes the ice-blue, fire-red or lightning-white palette. [Compatible bodies and colour variants](../shared/SkeletonAppearance.cs) |
| Blood, iron and fire golems | Client 2013, 2014, 2015 | Server body 14 plus the matching golem appearance selects the painted variant. [Pet appearance dispatch](../src/Sanctuary.Content/SkeletonPets.cs) · [Sheets](../art/summon-bodies/) |
| Amazon Valkyrie | Client 2016 | Female human body `0x191` plus the Valkyrie appearance selects the spear and engraved plate. [Painted sheet](../art/summon-bodies/valkyrie.png) · [Valkyrie implementation](../src/Sanctuary.Content/AmazonValkyrieBody.cs) |
| Druid Grizzly | Client 2045, 2046, 2047 | Server body `0xD4` selects the grizzled, leather-armoured or metal-armoured appearance at 1, 10 or 20 hard points when summoned. [Unarmoured](../art/summon-bodies/grizzly.png) · [Leather](../art/summon-bodies/grizzly-leather.png) · [Metal](../art/summon-bodies/grizzly-metal.png) |
| Tetsubo Oni | Server and client body 1999 | `RoninHigh` and `CitadelHigh` use a painted Oni carrying a Tetsubo. [Painted sheet](../art/monster-roles/oni-tetsubo.png) · [ImageGen prompt](../art/monster-roles/oni-tetsubo-prompts.md) |
| Yomotsu Miner | Server and client body 1998 | `Yomotsu` uses a miner with a pickaxe, leather apron, and lamp cap. [Painted sheet](../art/monster-roles/yomotsu-miner.png) · [ImageGen prompt](../art/monster-roles/yomotsu-miner-prompts.md) |
| Werewolf and werebear | Client 2017 and 2018 | The Druid form packet selects Wolf or Bear and returns the actor to human form when the shift ends. [Painted sheets](../art/druid-forms/) · [Form selector](../shared/DruidFormVisualProtocol.cs) |
| Small drakes and spiders | Native bodies at half scale | The Destard corrupted hatchling and the Solen spiderling show how to send a size override. [Destard encounter](../src/Sanctuary.Content/DestardEncounter.cs) · [Solen encounter](../src/Sanctuary.Content/SolenEncounter.cs) |
| Spectral pirate captains | Native costume plus spectral appearance | Shame dresses the captain and sends the ghost appearance to observers. [Captain costumes and dispatch](../src/Sanctuary.Content/ShamePirateGhosts.cs) |
| Other animal and demon summons | Native UO bodies | The spirit wolf uses timber wolf 225, the dire wolf uses 23, and the grizzly uses 212. Warlock Goatman and Defiler use imp 74 and gazer 22. [Spirit wolf](../src/Sanctuary.Content/DruidSpiritWolfBody.cs) · [Dire wolf](../src/Sanctuary.Content/DruidDireWolfBody.cs) · [Grizzly](../src/Sanctuary.Content/DruidGrizzlyBody.cs) · [Demon mapping](../src/Sanctuary.Content/WarlockDemonAppearance.cs) |

## Effects and scenery for an encounter

| Looking for | Where to start |
| --- | --- |
| Missiles, aura loops, impacts, summon arrivals and departures | Browse the school or skill directory, then look up its registered graphic in the shared constants. [Spell effects](../art/spell-effects/) · [Graphic IDs](../shared/SpellEffectGraphics.cs) · [Sound IDs](../shared/SpellEffectSounds.cs) |
| A camp or lair prop | The ettin bonfire includes an animated flame. Cindermaw’s nest includes a placement template and the GM command `[DragonHoard`. [Bonfire](../art/world/ettin-camp/README.md) · [Dragon hoard](../art/world/dragon-hoard/README.md) |
| A built-up quest location | The Buccaneer’s Den dry dock and Dagger Isle village pair registered artwork with placement data. [Dry dock layout](../shared/BucsShipyardLayout.cs) · [Village artwork](../art/world/dagger-isle/) · [Village layout](../shared/DaggerVillageLayout.cs) |
| Dialogue portraits and skill icons | The portrait guide lists asset paths and NPC assignments. The skill icon manifest maps talents to gump graphics. [NPC portraits](../art/player-ui/npc-portrait-prompts.md) · [Skill icons](../art/skill-icons/README.md) |
