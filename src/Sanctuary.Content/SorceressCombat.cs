// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public static class SorceressCombat
{
    public static bool Implemented(CombatAbility a) => a is CombatAbility.Inferno or CombatAbility.FireBolt or CombatAbility.Fireball
        or CombatAbility.IceBolt or CombatAbility.IceBlast or CombatAbility.GlacialSpike or CombatAbility.Nova
        or CombatAbility.FrostNova or CombatAbility.StaticField or CombatAbility.Warmth
        or CombatAbility.FrozenArmor or CombatAbility.ShiverArmor or CombatAbility.ChillingArmor or CombatAbility.EnergyShield
        or CombatAbility.Telekinesis or CombatAbility.ThunderStorm or CombatAbility.Lightning or CombatAbility.ChainLightning or CombatAbility.Enchant or CombatAbility.ChargedBolt
        or CombatAbility.Blaze or CombatAbility.FireWall or CombatAbility.Meteor or CombatAbility.Blizzard or CombatAbility.FrozenOrb or CombatAbility.Hydra
        or CombatAbility.FireMastery or CombatAbility.LightningMastery or CombatAbility.ColdMastery or CombatAbility.Teleport;
    public static bool Handles(CombatAbility a) => Implemented(a) && a != CombatAbility.Teleport && ClassAbilities.Find(a) is { Passive: false };
    public static bool Available(PlayerMobile owner, CombatAbility a) => Handles(a)
        && ClassCreation.Profiles.TryGet(owner.Serial, out var profile) && profile.Class == DiabloClass.Sorceress && SkillMechanics.Rank(owner, a) > 0;
    public static int Passive(PlayerMobile owner, CombatAbility ability)
    {
        if (!ClassCreation.Profiles.TryGet(owner.Serial, out var profile)
            || profile.Class != DiabloClass.Sorceress && ability != CombatAbility.FireMastery
            || SkillMechanics.Rank(owner, ability) <= 0) { return 0; }
        var row = SkillMechanics.For(ability); int rank = SkillMechanics.Rank(owner, ability);
        return (int)new SkillValues(row, key => key == row.SourceKey ? rank : 0, _ => 0, profile.Level).Eval("passivecalc1");
    }
    public static bool ValidTarget(PlayerMobile owner, CombatAbility ability, Serial selected, Point3D point)
    {
        if(ability==CombatAbility.Telekinesis){return TelekinesisWorld.Valid(owner,selected);}
        if(ability==CombatAbility.FrozenOrb){return PlayerFrozenOrbs.ValidAim(owner,selected,point,out _);}
        if(ability==CombatAbility.Hydra){return PlayerHydras.ValidAim(owner,selected,point,out _);}
        if(ability==CombatAbility.Blizzard){return PlayerBlizzards.ValidAim(owner,selected,point,out _);}
        if(ability==CombatAbility.Meteor){return Meteors.ValidAim(owner,selected,point,out _);}
        if(ability==CombatAbility.FireWall){return FireWalls.ValidAim(owner,selected,point,out _);}
        // Static's receiver needs a living world caster. Refuse before the
        // player's release payment, including direct server/API callers.
        if((ability is CombatAbility.StaticField or CombatAbility.ThunderStorm or CombatAbility.EnergyShield or CombatAbility.Blaze||SorceressEffects.IsArmor(ability))&&(owner is not{Alive:true,Deleted:false}||owner.Map==null||owner.Map==Map.Internal)){return false;}
        if (ability == CombatAbility.Enchant)
        {
            if (owner is not { Alive: true, Deleted: false } || owner.Map == null || owner.Map == Map.Internal) { return false; }
            if (selected == Serial.Zero) { return owner.Map != null && owner.Map != Map.Internal; }
            var actor = World.FindMobile(selected);
            return actor is { Alive: true, Deleted: false } && actor.Map == owner.Map && owner.InRange(actor, CombatProtocol.TeethRange)
                && owner.InLOS(actor) && (actor == owner || ClassCombat.Friendly(owner, actor) || ClassCombat.IsHostile(owner, actor));
        }
        if (ClassAbilities.SelfTarget(ability))
        { return ability is not (CombatAbility.ThunderStorm or CombatAbility.Blaze or CombatAbility.StaticField or CombatAbility.Nova or CombatAbility.FrostNova) || Server.Spells.SpellHelper.CheckTown(owner.Location, owner); }
        if (ability is CombatAbility.FireBolt or CombatAbility.Fireball or CombatAbility.IceBolt or CombatAbility.IceBlast or CombatAbility.GlacialSpike or CombatAbility.FireWall or CombatAbility.Meteor or CombatAbility.Blizzard or CombatAbility.FrozenOrb or CombatAbility.Hydra or CombatAbility.ChainLightning or CombatAbility.Lightning or CombatAbility.ChargedBolt && (!Server.Spells.SpellHelper.CheckTown(owner.Location, owner)
            || !Server.Spells.SpellHelper.CheckTown(point, owner))) { return false; }
        return owner.Map != null && owner.Map != Map.Internal && owner.InRange(point, CombatProtocol.TeethRange) && owner.InLOS(point)
            && point.X >= 0 && point.Y >= 0 && point.X < owner.Map.Width && point.Y < owner.Map.Height
            && (selected == Serial.Zero || ClassCombat.IsHostile(owner, World.FindMobile(selected)));
    }
    public static bool Begin(PlayerMobile owner, CombatAbility ability, Serial selected, Point3D point, long now)
        => ability!=CombatAbility.Inferno&&SkillCombat.Begin(owner, ability, selected, point, now, ValidTarget);
    public static bool Release(PlayerMobile owner, CombatAbility ability, Serial selected, Point3D point)
    {
        if (ability==CombatAbility.Inferno) { return false; } // Explicit held input owns its payment and release.
        if (!Available(owner, ability) || !ValidTarget(owner, ability, selected, point) || !FireGround.Ready(owner, ability)) { return false; }
        var values = SkillMechanics.Values(owner, ability);
        if (ability is CombatAbility.FireBolt or CombatAbility.Fireball or CombatAbility.IceBolt or CombatAbility.IceBlast or CombatAbility.GlacialSpike or CombatAbility.Lightning) { return SorceressSpellMissiles.Cast(owner, point, values); }
        if (ability==CombatAbility.ChargedBolt){return SorceressSpellMissiles.CastCharged(owner,point,values);}
        if (ability==CombatAbility.ChainLightning){return ChainLightning.Release(owner,point,values);}
        if (ability==CombatAbility.ThunderStorm){return ThunderStorm.Release(owner,values);}
        if (SorceressEffects.IsArmor(ability)) { return ColdArmors.Release(owner, values); }
        if(ability==CombatAbility.EnergyShield){return EnergyShields.Release(owner,values);}
        if(ability==CombatAbility.Blaze){return Blazes.Release(owner,values);}
        if(ability==CombatAbility.FrozenOrb){return PlayerFrozenOrbs.Release(owner,selected,point,values);}
        if(ability==CombatAbility.Hydra){return PlayerHydras.Release(owner,selected,point,values);}
        if(ability==CombatAbility.Blizzard){return PlayerBlizzards.Release(owner,selected,point,values);}
        if(ability==CombatAbility.Meteor){return Meteors.Release(owner,selected,point,values);}
        if(ability==CombatAbility.FireWall){return FireWalls.Release(owner,selected,point,values);}
        if(ability==CombatAbility.Enchant)
        {
            var selectedActor=World.FindMobile(selected);
            var recipient=selectedActor==owner||ClassCombat.Friendly(owner,selectedActor)?selectedActor:owner;
            // The shared source list helper refuses a weaker rank before the
            // outer handler reaches payment. Resolve fallback exactly once.
            if(!SorceressEffects.CanEnchant(recipient,values)||!NecromancerEffects.Pay(owner,values.Mana256)){return false;}
            SorceressEffects.CastEnchant(owner,recipient,values);
            owner.PlaySound(SorceressVisuals.CastSound(ability));return true;
        }
        if (SorceressSpellMissiles.Ring(ability)) { return SorceressSpellMissiles.CastRing(owner,values); }
        if(ability==CombatAbility.Telekinesis&&World.FindMobile(selected)!=null){return TelekinesisCombat.Release(owner,selected,values);}
        if (!NecromancerEffects.Pay(owner, values.Mana256)) { return false; }
        FireGround.Delay(owner, ability);
        if (ability == CombatAbility.Telekinesis)
        {
            if (World.FindItem(selected) is { } item)
            {
                var location = item.Location;
                if (TelekinesisWorld.Operate(owner, item))
                {
                    SorceressVisuals.Telekinesis(owner);
                    Effects.SendLocationEffect(location, owner.Map, SpellEffectGraphics.TelekinesisObject, SpellEffectGraphics.UtilityDuration);
                    if (item is not BaseDoor)
                    {
                        Effects.PlaySound(location, owner.Map, SpellEffectSounds.TelekinesisContact);
                    }
                }
                return true;
            }
            throw new InvalidOperationException("Telekinesis target changed during synchronous release");
        }
        if (ability == CombatAbility.StaticField) { owner.PlaySound(SorceressVisuals.CastSound(ability)); return StaticFields.Cast(owner,owner,values); }
        throw new NotSupportedException("Unmapped Sorceress release: "+ability);
    }
}
