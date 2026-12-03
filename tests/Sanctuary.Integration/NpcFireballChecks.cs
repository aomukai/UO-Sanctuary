using System;
using System.Linq;
using Server;
using Server.Items;
using Server.Logging;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary.Integration;

public static class NpcFireballChecks
{
    private const string Command = "npc-fireball-check";
    private static readonly ILogger Log = LogFactory.GetLogger(typeof(NpcFireballChecks));

    public static void Configure() => ConsoleInputHandler.RegisterCommand(Command, "Wild and revived bank Fireball",
        _ => Core.LoopContext.Post(() => FixtureNetwork.Connected(Command, Run)));

    private static void Run(NetState connection)
    {
        var owner = NativeCorpseChecks.Fresh();
        var account = FixtureNetwork.Authenticate(connection, owner, "bank-fireball-");
        var map = owner.Map;
        var origin = owner.Location;
        Point3D At(int x, int y = 0) => new(origin.X + x, origin.Y + y, origin.Z);
        var caster = new GraveyardLich { CantWalk = true, NoKillAwards = true };
        var interceptor = new PlayerMobile { Body = 0x190, Player = true, Str = 1000 };
        var enemy = NativeCorpseChecks.Target(owner);
        var fireball = NpcUoAbilityBank.Find("Fireball");
        Corpse corpse = null;
        int ownerLife = 0;
        long reviveDeadline = 0;
        void Clean()
        {
            enemy.Delete();
            interceptor.Delete();
            corpse?.Delete();
            caster.Delete();
            NativeCorpseChecks.Clean(owner);
            account.Delete();
        }
        void Require(bool ok, string message)
        {
            if (!ok)
                throw new InvalidOperationException(message);
        }
        void Drain()
        {
            for (int i = 0; i < 24 && EliteBolts.Inspect(caster).Length > 0; i++)
                EliteBolts.Tick();
            Require(EliteBolts.Inspect(caster).Length == 0, "Fireball exceeded its flight lifetime");
        }
        void AfterRelease(Action inspect)
        {
            long deadline = Core.TickCount + 4000;
            void Poll()
            {
                try
                {
                    if (EliteBolts.Inspect(caster).Length > 0)
                    {
                        Require(caster.Mana == 0, "Fireball changed the zero-mana lich’s balance");
                        inspect();
                        return;
                    }
                    Require(Core.TickCount < deadline, "Windup ended without a Fireball in flight");
                    Timer.DelayCall(TimeSpan.FromMilliseconds(10), Poll);
                }
                catch (Exception error)
                {
                    Log.Error(error, "{Command}: failed", Command);
                    Clean();
                }
            }
            Poll();
        }

        try
        {
            caster.MoveToWorld(At(8), map);
            caster.Home = caster.Location;
            caster.HomeMap = map;
            caster.AIObject.AITimer.Stop();
            caster.Mana = 0;
            caster.Combatant = owner;
            Require(ClassCombatHooks.ControlThink(caster) && caster.Spell is { IsCasting: true },
                "Wild lich did not start its configured bank Fireball");
            ownerLife = SkillHealth.Balance256(owner);
            AfterRelease(WildImpact);
        }
        catch
        {
            Clean();
            throw;
        }

        void WildImpact()
        {
            owner.MoveToWorld(At(0, 2), map);
            interceptor.MoveToWorld(At(3), map);
            interceptor.Hits = interceptor.HitsMax;
            Require(NpcUoCombat.Enemy(caster, interceptor, fireball.Range), $"Intervening player is ineligible: {caster.Location}, {interceptor.Location}, visible={caster.CanSee(interceptor)}, harmful={caster.CanBeHarmful(interceptor, false)}");
            int before = SkillHealth.Balance256(interceptor);
            Drain();
            Require(SkillHealth.Balance256(owner) == ownerLife && SkillHealth.Balance256(interceptor) < before,
                $"Fireball dodge/interception: owner {ownerLife}/{SkillHealth.Balance256(owner)}, interceptor {before}/{SkillHealth.Balance256(interceptor)}, source {caster.Location} aim {origin}");

            owner.MoveToWorld(origin, map);
            interceptor.Internalize();
            EliteBolts.CastBankFireball(caster, origin, fireball, 20);
            int wallId = Enumerable.Range(1, TileData.ItemTable.Length - 1).First(id =>
                (TileData.ItemTable[id].Flags & TileFlag.Wall) != 0 && TileData.ItemTable[id].Height >= 16);
            var wall = new Static(wallId);
            wall.MoveToWorld(At(4), map);
            try { Drain(); }
            finally { wall.Delete(); }
            Require(SkillHealth.Balance256(owner) == ownerLife, "Fireball crossed a wall placed after release");

            // Keep an outgoing wild shot alive through the ownership change.
            EliteBolts.CastBankFireball(caster, origin, fireball, 20);
            caster.MoveToWorld(At(5), map);
            SkillCombat.HitParts(owner, caster, new(100000, 0, 0, 0, 0), recover: false);
            corpse = (Corpse)caster.Corpse;
            Require(ReviveCasts.Release(owner, corpse, true) && caster.ControlMaster == owner,
                "Could not revive the original Fireball caster");
            caster.AIObject.AITimer.Stop();
            Drain();
            Require(SkillHealth.Balance256(owner) == ownerLife, "A wild shot survived revival");

            caster.MoveToWorld(At(1), map);
            owner.MoveToWorld(At(3), map);
            enemy.MoveToWorld(At(7), map);
            caster.Combatant = enemy;
            caster.CantWalk = true;
            Require(!NpcUoCombat.TryCast(caster, owner, fireball), "Revived Fireball accepted its owner");
            Require(!NpcUoCombat.TryCast(caster, caster, NpcUoAbilityBank.Find("Bless")), "Revive enabled a support cast");
            // The actor keeps the cooldown from its wild cast.
            reviveDeadline = Core.TickCount + 10000;
            BeginRevived();
        }

        void BeginRevived()
        {
            try
            {
                caster.Combatant = enemy;
                int before = SkillHealth.Balance256(enemy);
                if (!ClassCombatHooks.ControlThink(caster) || caster.Spell is not { IsCasting: true })
                {
                    Require(Core.TickCount < reviveDeadline,
                        $"Revived lich did not cast (mana {caster.Mana}, active {ReviveNativeActivation.CanAct(caster)}, enemy {NpcUoCombat.Enemy(caster, enemy, fireball.Range)}, spell {caster.Spell}, frozen {caster.Frozen}, recovery {CreatureHitRecovery.Remaining(caster)}, busy {caster.CastingOrSwinging}, range {caster.RangePerception})");
                    Timer.DelayCall(TimeSpan.FromMilliseconds(50), BeginRevived);
                    return;
                }
                AfterRelease(() =>
                {
                    Drain();
                    Require(SkillHealth.Balance256(enemy) < before && SkillHealth.Balance256(owner) == ownerLife,
                        "Revived Fireball failed to pass its owner and hit the hostile target");
                    before = SkillHealth.Balance256(enemy);
                    EliteBolts.CastBankFireball(caster, enemy.Location, fireball, 20);
                    caster.Delete();
                    Drain();
                    Require(SkillHealth.Balance256(enemy) == before, "A dismissed caster dealt delayed damage");
                    Clean();
                    Log.Information("{Command}: passed", Command);
                });
            }
            catch (Exception error)
            {
                Clean();
                Log.Error(error, "{Command}: failed", Command);
            }
        }
    }
}
