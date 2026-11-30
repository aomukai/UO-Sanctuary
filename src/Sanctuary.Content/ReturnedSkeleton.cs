// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using ModernUO.Serialization;
using Server;
using Server.Mobiles;
using Server.Spells;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class ReturnedSkeleton : SkeletonGuardian, IPersistentMinion
{
    internal static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(1);

    [SerializableField(0, setter: "private")]
    private DiabloClass _ownerClass;

    [SerializableField(1, setter: "private")]
    private DateTime _expireAt;

    public ReturnedSkeleton() => Name = "a Returned";

    public override DiabloClass SummonClass => _ownerClass;
    DateTime? IPersistentMinion.ExpiresUtc => _expireAt;

    public override bool Permitted(PlayerMobile owner) => ClassCreation.Profiles.HasHistory(owner.Serial, _ownerClass);
    public override bool UsesNativeSummonTimer => false;

    internal static ReturnedSkeleton TryRaise(RewardLife life, Random random)
    {
        var (victim, corpse, owner, _, _, _, _) = life;
        if (victim.LastKiller != owner || !CombatItemEvents.Allowed(owner, victim)
            || owner is not { Alive: true, Deleted: false, Map: not null } || owner.Map == Map.Internal
            || owner.Map != corpse.Map || !CorpseSkillRules.BodyAvailable(corpse)
            || SpellHelper.IsTown(owner.Location, owner) || SpellHelper.IsTown(corpse.Location, owner))
            return null;

        int chance = ClassGear.Bonus(owner, "reanimate");
        if (chance <= 0 || NamedChargeSpells.CasterClass(owner) is not { } characterClass
            || !CorpseSkillRules.UsableForRevive(owner, corpse, Core.GlobalMaxUpdateRange)
            || random.Next(100) >= chance
            || !PersistentMinions.FindPosition(owner.Map, corpse.Location, point =>
                owner.InLOS(point) && !SpellHelper.IsTown(point, owner), out var position))
            return null;

        var body = new ReturnedSkeleton { OwnerClass = characterClass, ExpireAt = TimedEffects.Now.Add(Lifetime) };
        bool committed = false;
        try
        {
            body.Initialize(owner, 1, 0);
            if (!body.SetControlMaster(owner))
                return null;
            body.MoveToWorld(position, owner.Map);
            if (!CorpseSkillRules.Reserve(corpse))
                return null;
            corpse.SanctuaryConsumed = true;
            PersistentMinions.Profiles.Track(body);
            body.IssueOrder(OrderType.Guard, null);
            UndeadSummonVisuals.Arrive(body);
            committed = true;
            return body;
        }
        finally
        {
            if (!committed)
                body.Delete();
        }
    }
}
