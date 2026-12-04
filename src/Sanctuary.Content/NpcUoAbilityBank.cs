// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sanctuary;

public sealed record NpcUoAbilityUse(string Ability, int? Chance = null, int? CooldownMs = null,
    int? StrikeRange = null, bool InnateVenom = false);

internal enum NpcUoSchool { Magery, Mysticism, Spellweaving, Necromancy, Ninjitsu, Bushido, Weapon }
internal enum NpcUoDelivery { Cast, Strike, Ambush, Accuracy }
internal enum NpcUoTarget { Self, Enemy, EnemyArea, EnemiesAroundSelf, Ally, AlliesAroundAlly, Dispel, HiddenEnemy }
internal enum NpcUoEffect
{
    Missile, Damage, Field, Poison, Heal, Cure, Renewal, Stat, Paralyze, Sleep, Slow, ManaDrain, ManaVampire,
    Dispel, DispelField, Reveal, Teleport, Hide, Reflect, Ward, Form, Oath, Omen, Blood, Rot, Plague,
    PainSpike, CurseWeapon, Confidence, CounterAttack, Evasion, Focus, Attune, Honor, Momentum, KiAttack,
    DeathStrike, Mirror, Backstab, Surprise, ShadowJump, Bleed, Crush, ArmorPierce, DoubleStrike,
    Dismount, Mortal, Feint, Whirlwind, Infectious, Nerve, FireWeapon, Fireball, FrenziedWhirlwind
}
internal enum NpcUoElement { Physical, Fire, Cold, Poison, Energy, Chaos, Direct }

internal sealed record NpcUoAbility(
    string Name, NpcUoSchool School, NpcUoEffect Effect, NpcUoTarget Target,
    int Power, int WindupMs, int CooldownMs, int Range = 10, int Radius = 0,
    int DurationMs = 0, NpcUoElement Element = NpcUoElement.Physical, NpcUoDelivery Delivery = NpcUoDelivery.Cast,
    int Chance = 100, int SpellId = -1, int Graphic = 0, int Sound = 0, string Variant = "");

internal static class NpcUoAbilityBank
{
    private static Dictionary<string, NpcUoAbility> _abilities = new(StringComparer.OrdinalIgnoreCase);
    internal static IReadOnlyCollection<NpcUoAbility> All => _abilities.Values;

    internal static void Load()
    {
        var rows = BalanceCatalog.Read<NpcUoAbility>("npc-uo-abilities");
        var abilities = new Dictionary<string, NpcUoAbility>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in rows)
        {
            if (row == null || string.IsNullOrWhiteSpace(row.Name) || row.Name != row.Name.Trim()
                || !Enum.IsDefined(row.School) || !Enum.IsDefined(row.Effect) || !Enum.IsDefined(row.Target)
                || !Enum.IsDefined(row.Element) || !Enum.IsDefined(row.Delivery)
                || row.Power is < -200 or > 500
                || row.WindupMs is < 0 or > 5000 || row.CooldownMs is < 1000 or > 180000
                || row.Range is < 0 or > 14 || row.Radius is < 0 or > 8 || row.DurationMs is < 0 or > 90000
                || row.Chance is < 1 or > 100 || row.SpellId is < -1 or >= 700
                || row.Graphic is < 0 or > ushort.MaxValue || row.Sound is < 0 or > ushort.MaxValue
                || !abilities.TryAdd(row.Name, row))
                throw new InvalidDataException($"Invalid or duplicate NPC UO ability '{row?.Name}'.");
        }
        _abilities = abilities;
    }

    internal static NpcUoAbility Find(string name) =>
        name != null && _abilities.TryGetValue(name, out var row) ? row : null;

    internal static void ValidateLoadout(NpcUoAbilityUse[] loadout, string id)
    {
        if (loadout == null)
            return;

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var use in loadout)
        {
            if (use == null || Find(use.Ability) is not { } ability || !seen.Add(use.Ability)
                || use.Chance is < 0 or > 100 || use.CooldownMs is < 1000 or > 180000
                || use.InnateVenom && ability.Effect != NpcUoEffect.Infectious
                || use.StrikeRange.HasValue && (ability.Delivery != NpcUoDelivery.Strike || use.StrikeRange is < 1 or > 14))
                throw new InvalidDataException($"Invalid NPC UO ability '{use?.Ability}' in '{id}'.");
        }
    }

    internal static int ScalePercent(int basis, int level) =>
        Math.Sign(basis) * Math.Max(basis == 0 ? 0 : 1,
            Math.Abs(basis) * (25 + Math.Clamp(level, 1, 99) * 75 / 99) / 100);

    internal static int Damage(int level, int weight)
    {
        var profile = MonsterBalance.For(MonsterArchetype.Caster, Math.Clamp(level, 1, 99));
        return Math.Max(1, (profile.MinDamage + profile.MaxDamage) * weight / 200);
    }
}
