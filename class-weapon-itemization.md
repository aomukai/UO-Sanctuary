# Class weapons — skill-itemization rules (apply later, fresh session)

**Context.** Class wands + offhand books (Infernal/Elemental/Necrotic). The initial build
grants a class's skills from the talent tree; this note defines *how many skills* and
*what per-skill values* those items carry, by rarity. Apply in a **fresh session**, not the
initial wand/book task.

---

## Per-skill values (the "+N" cap by rarity)
- **rare / yellow** — up to **+2** per skill
- **magic / blue** — up to **+3** per skill
- **unique / golden** — up to **+5** per skill

A high-level skill (e.g. *Bind Demon*, lvl 30) can be **+5 on a unique book**. That's
Diablo's model.

## Divergence from Diablo 2
D2 does **not** have: *craft a white base → imbue it to blue/yellow → socket it with
tinkering*. We do. So the rules below are a **simplification** of how rarity + skills interact.

## Simplified rules (Andi's spec)
- **crafted white** wands/books — up to **3 skills**, split between them: **3 skills at +1**,
  or **1 skill at +3**, anything between. (i.e. a small budget spread across ≤3 skills)
- **magic blue** drops — **3 guaranteed skills**
- **rare yellow** drops — **2 guaranteed skills**
- **unique golden** drops — **1–5 skills, 1 of them guaranteed**

---

## Open question to resolve when applying
The rules mix *count* (guaranteed skills) and *value* (per-skill cap). Pin down at
implementation time:
- Does a "blue = 3 skills" mean 3 skills each independently rolled up to +3, or a shared
  point budget?
- Does the yellow/blue/gold "guaranteed" count fix the *count* while the per-skill value
  rolls within its rarity cap?
- Confirm the crafted-white budget is exactly 3 points (3×+1 == 1×+3), not more.
- **Rarity is count-vs-magnitude, by design (confirmed).** Blue = fewer mods but higher
  per-mod values (cap +3) — so a well-rolled blue stays desirable all game. Yellow = more
  magic modifiers but lower per-mod values (cap +2) — breadth over depth. Not an inversion;
  intentional. (Blue also guarantees 3 *skills* to yellow's 2; yellow makes up the
  difference in non-skill mods, so blue is skill-dense/focused and yellow is broader.)

## Superseded
The initial Ninereeds build grants the class's **full 30-talent set at the level-35 Normal
tier**. That is a placeholder; these rarity rules supersede it.
