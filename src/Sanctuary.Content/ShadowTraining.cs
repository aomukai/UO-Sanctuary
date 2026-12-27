// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using Server;
using Server.Mobiles;

namespace Sanctuary;

public partial class AssassinShadowBody
{
    internal int Training => State?.Training ?? 0;
    internal int ExtraSpeed => Training >= 5 ? EncounterProfiles.ModifierMovementPercent(EliteModifier.ExtraFast) : 0;
    private bool IsShadowMaster => State?.Capture.Ability == CombatAbility.ShadowMaster;
    private int PassiveBonus(CombatAbility ability) =>
        (int)SkillMechanics.UnsynergizedValues(ability,State.Capture.Rank).Eval("passivecalc1");

    internal int AvoidanceBonus(int stat) => IsShadowMaster ? 0 : stat switch
    {
        338 when Training >= 10 => PassiveBonus(CombatAbility.Dodge),
        339 when Training >= 15 => PassiveBonus(CombatAbility.Avoid),
        340 when Training >= 20 => PassiveBonus(CombatAbility.Evade),
        _ => 0
    };

    internal int IronSkinBonus => IsShadowMaster && Training >= 10 ? PassiveBonus(CombatAbility.IronSkin) : 0;
    public override int GetResistance(ResistanceType type) => base.GetResistance(type) +
        (IsShadowMaster && Training >= 15 && type != ResistanceType.Physical ? PassiveBonus(CombatAbility.NaturalResistance) : 0);

    internal void DressShadow(PlayerMobile owner)
    {
        int points=ClassCreation.Profiles.GetRank(owner.Serial,SkillMechanics.For(State.Capture.Ability).TalentId);
        RestorePrepared(State with { LearnedCast=true, Training=points });
        WorldGround.Store(IronGolemWorld.Park(WorldGround.State.Controller));
        // Hood, jacket, trousers and tabi. Plain art leaves the generated combat inventory intact.
        foreach(int graphic in new[]{0x278F,0x2793,0x2791,0x2797})
            AddItem(RoninLowEncounter.Costume(graphic,0x455));
        int[] weapons=[0x27A4,0x27AD,0x27AE,0x27AB,0x27AF];
        AddItem(RoninLowEncounter.Costume(weapons[Random.Shared.Next(weapons.Length)],0));
    }

    internal MirroredBladeValues MirrorValues => IsShadowMaster && Training >= 20
        ? MirroredBladesPrepared.Capture(SkillMechanics.UnsynergizedValues(CombatAbility.MirroredBlades,State.Capture.Rank))
        : null;

    private bool MirrorStrike(PlayerMobile owner,IronGolemWorldState state,BaseCreature target,DateTime at)
    {
        var skill=MirrorValues;
        bool Range(int bonus)=>IronGolemWorld.Melee(this,state,target,bonus);
        bool hit=false;
        foreach(var attack in MirroredBladesPrepared.Attacks(skill))
        {
            if(Deleted || !Alive || !IronGolemWorld.Eligible(this,owner,target) || !Range(3)) break;
            OriginalNpcMelee.RequireAllocation(this,target);
            var rules=IronGolemContact.Require(this,owner,target);
            int flags=NpcMeleeResult.Resolve(this,target,Range,()=>ClassCombat.IsHostile(owner,target),
                n=>NpcEquipmentRandom.Limited(this,n),skill.AttackPercent);
            int Scale(int value)=>MirroredBladesPrepared.ScaleSuppliedDirect256(value,attack);
            NpcFillPacket Copy(NpcFillPacket p)=>p with { Physical=Scale(p.Physical), Fire=Scale(p.Fire),
                Cold=Scale(p.Cold), Lightning=Scale(p.Lightning), Magic=Scale(p.Magic), Poison=Scale(p.Poison) };
            var impact=NpcEquipmentImpact.Fills(flags) ? OriginalNpcMelee.Impact(this,target,flags,afterFill:Copy)
                : NpcEquipmentImpact.Prepare(this,target,flags);
            MirroredBladesVisuals.Sweep(this,target.Location,attack.Ordinal);
            var result=IronGolemContact.Release(this,owner,target,new(rules,impact),Range,at);
            hit|=(result.Packet.ResultFlags&SourceMeleeResult.Successful)!=0;
        }
        return hit;
    }
}
