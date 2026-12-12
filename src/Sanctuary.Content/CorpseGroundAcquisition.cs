// SPDX-License-Identifier: GPL-3.0-or-later
using Server;
using Server.Items;
using Server.Mobiles;
namespace Sanctuary;

// Revive, GrimWard and FindPotion point-aim at the cursor like explosions but
// reach a corpse at the skill's owner range instead of the two-tile explosion
// tiles. Each predicate mirrors its cast's own validity gate; Begin re-checks
// the acquired corpse before paying or reserving.
internal static class CorpseGroundAcquisition
{
    internal static Corpse Acquire(PlayerMobile owner,CombatAbility ability,Point3D cursor)
        =>ability switch
        {
            CombatAbility.Revive=>NearClickTargets.AcquireCorpse(owner,cursor,SkeletonPets.Range,
                corpse=>CorpseSkillRules.UsableForRevive(owner,corpse,SkeletonPets.Range),stableTies:true),
            CombatAbility.GrimWard=>NearClickTargets.AcquireCorpse(owner,cursor,SkeletonPets.Range,
                corpse=>GrimWardActors.Target(owner,corpse),stableTies:true),
            CombatAbility.FindPotion=>NearClickTargets.AcquireCorpse(owner,cursor,SkeletonPets.Range,
                corpse=>BarbarianFindPotion.ValidTarget(owner,corpse.Serial),stableTies:true),
            _=>null
        };
}