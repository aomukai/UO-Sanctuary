# Monster role animation art

The [illustrated asset catalogue](../../docs/custom-assets.md) lists the body IDs and their uses. Each creature sheet contains five facings across and six key poses down. The columns turn from front through left to back. The rows show standing, opposite strides, attacking, recoil and the fallen body. The client mirrors three facings. Walk cycles have ten frames. Casting uses the role's attack pose.

The stock orc captain (7), orc bomber (182) and sword ratman (45) supply the warrior orc, rogue orc and rogue ratman appearances. The other seventeen sheets were created with the built-in ImageGen using the matching local classic-client creature as reference. The ratman archer, ratman mage and orc mage now have distinct selectable silhouettes alongside the stock bodies.

## Rebuild

Run `python3 tools/build_monster_role_animations.py` from the repository root to pack the checked-in PNGs into the client IDX and MUL. The project copies both files to `Data/Sanctuary/Animations`.

To inspect the original standing poses and complete action strips from an installed classic client, run `python3 tools/export_monster_reference.py .local/uo-data .local/monster-role-art --strips 17 35 42 1 53`. These are the orc, lizardman, ratman, ogre and troll references respectively. Each numbered strip has one direction per row and one native frame per column. The direction rows share the same ground anchor throughout that action.

## ImageGen prompts

The lizardman warrior used this prompt with its native pose sheet as the image input.

> Edit the supplied Ultima Online classic lizardman sheet into production sprite animation keyframes for a heavily armoured lizardman warrior. Keep the exact creature, olive colours, crocodilian snout, tail, white back spines, short clawed legs, isometric camera, subdued 1997 pre-rendered pixel lighting, shape, scale, poses and pixel density of this reference. Add a practical dark weathered iron cuirass, overlapping iron shoulder and thigh plates, strapped greaves, iron mace instead of spear. Exposed head, tail and limbs recognizable. EXACTLY 5 equal columns and 6 equal rows; imitate each corresponding sprite's orientation (front, front-left, left, back-left, back) and action (idle, left stride, right stride, forward strike, hurt, fallen dead) from reference, same scale across poses. Each entire sprite stays centered and comfortably separated in its own cell. Compact game sprites with crisp clean silhouettes, no outlines, no text, no grid, no drop shadows. Transparent background.

Each other generated sheet used the corresponding species name and role description in this prompt with that species' native pose sheet.

> Use case: precise-object-edit. Production Ultima Online classic sprite atlas. Edit attached native SPECIES reference to outfit exactly this creature. ROLE DESCRIPTION Preserve original anatomy, facial structure, skin/fur colour, native body proportions, bare feet/paws, muted material palette and subdued 1997 pre-rendered isometric lighting. Native low-resolution shading, no cartoon outlines, no modern oversized equipment. Exactly FIVE columns by SIX rows, all 30 full-body sprites on transparent background, even cell grid, generous padding around all sprites. Each column matches reference rotation from viewer facing front to front-left, left profile, rear-left, back. Each row follows the source pose: 1 idle, 2 left foot well forward, 3 RIGHT foot well forward (opposite stride), 4 attack extended, 5 recoil when hit, 6 fully dead lying on the ground. Keep same camera, size and design in every cell. No labels, shadows, gradients or grid lines. Fit the equipment to this creature so the original monster unmistakably shows through.

- **archer** — A medium-armoured ranger with practical brown studded leather, visible quiver and a strung wooden bow. In the attack row turn torso and draw the bow, aim according to each facing.
- **caster** — An unarmoured caster wearing plain worn cloth, with one gnarled wooden staff topped with a small bone, raising and pointing it to cast in the attack row. Keep face visible.
- **rogue** — A lightly armoured rogue in a leather jerkin, belt and dark shoulder wrap, short iron knife in hand. Low swift knife thrust in attack row.
- **warrior** — A heavily armoured warrior in a weathered iron breastplate, overlapping iron pauldrons, greaves, carrying a stout iron melee weapon. Heavy swing in attack row.
