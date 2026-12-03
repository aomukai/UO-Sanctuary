// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using Server;
using Server.Collections;

namespace Sanctuary;

public sealed partial class FoxPactEncounter
{
    private DateTime _nextShield, _nextSentinel;
    private bool _shieldUp;

    public override void OnDamage(int amount, Mobile from, bool willKill)
    {
        base.OnDamage(amount, from, willKill);
        if (Dungeon.Id == Lantern && amount > 0 && !willKill && EliteCombat.Enemy(this, from, 12) && Utility.Random(100) < 10)
            ShameCombat.Sidestep(this);
    }

    private void ThinkBlades()
    {
        if (Controlled || Summoned || !EliteCombat.CanAct(this) || ReturningHome || CreatureHitRecovery.Remaining(this) != 0
            || !EliteCombat.Enemy(this, Combatant, 14))
        {
            if (_shieldUp) AssassinBladeVisuals.ShieldClear(this);
            _shieldUp = false;
            return;
        }
        var now = Core.Now;
        if (now >= _nextShield)
        {
            if (!_shieldUp) AssassinBladeVisuals.ShieldRaise(this);
            _shieldUp = true;
            _nextShield = now.AddSeconds(1);
            AssassinBladeVisuals.ShieldRefresh(this, now.AddSeconds(1.2), now);
            StrikeWithBlades(Location, CombatAbility.BladeShield, null);
        }
        if (now >= _nextSentinel && EliteCombat.Enemy(this, Combatant, 8) && !InRange(Combatant, 1))
        {
            _nextSentinel = now.AddSeconds(8);
            SendSentinel(Combatant.Location);
        }
    }

    private void StrikeWithBlades(Point3D point, CombatAbility ability, HashSet<Serial> struck)
    {
        using var targets = PooledRefList<Mobile>.Create();
        foreach (var mobile in Map.GetMobilesInRange(point, 1))
            if (EliteCombat.Enemy(this, mobile, 12) && EncounterProfiles.ClearSight(Map, point, mobile.Location)
                && (struck == null || struck.Add(mobile.Serial))) targets.Add(mobile);
        foreach (var target in targets)
        {
            AssassinBladeVisuals.Impact(ability, target.Location, Map);
            EliteCombat.Damage(this, target, physical: Basis.MinDamage * (ability == CombatAbility.BladeShield ? 0.25 : 0.75));
        }
    }

    private void SendSentinel(Point3D end)
    {
        var start = Location;
        var map = Map;
        int length = Math.Max(Math.Abs(end.X - start.X), Math.Abs(end.Y - start.Y));
        var struck = new HashSet<Serial>();
        PlaySound(SpellEffectSounds.BladeSentinelRise);
        int step = 0;
        // Two out-and-back passes along the cast line. Each leg can hit an enemy once.
        TimerExecutionToken patrol = default;
        Timer.StartTimer(TimeSpan.Zero, TimeSpan.FromMilliseconds(180), length * 4 + 1, () =>
        {
            if (Deleted || !Alive || Map != map || Controlled || Summoned || ReturningHome)
            {
                patrol.Cancel();
                return;
            }
            int distance = step % (length * 2);
            if (distance > length) distance = length * 2 - distance;
            var point = new Point3D(start.X + (int)Math.Round((end.X - start.X) * (double)distance / length),
                start.Y + (int)Math.Round((end.Y - start.Y) * (double)distance / length), start.Z);
            if (!EncounterProfiles.ClearSight(map, start, point)) { patrol.Cancel(); return; }
            Effects.SendLocationEffect(point, map, step == length * 4 ? SpellEffectGraphics.BladeSentinelFade : SpellEffectGraphics.BladeSentinelBody, 5);
            StrikeWithBlades(point, CombatAbility.BladeSentinel, struck);
            if (++step % length == 0) struck.Clear();
        }, out patrol);
    }
}
