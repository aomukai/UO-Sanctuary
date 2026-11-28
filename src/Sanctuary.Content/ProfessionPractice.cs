// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

public sealed record PracticeRecipe(int Skill, string Resource, int[] Amounts);

public static class ProfessionPractice
{
    internal const int MaxBatch = 9999;
    private const int AttemptInterval = 1000;
    private static readonly Dictionary<SkillName, PracticeRecipe> _recipes = new();
    private static readonly Dictionary<string, Type> _resources = new(StringComparer.Ordinal)
    {
        ["Ginseng"] = typeof(Ginseng), ["IronIngot"] = typeof(IronIngot), ["Log"] = typeof(Log),
        ["Board"] = typeof(Board), ["BlankScroll"] = typeof(BlankScroll), ["RawFishSteak"] = typeof(RawFishSteak),
        ["MagicEssence"] = typeof(MagicEssence), ["Cloth"] = typeof(Cloth)
    };
    public static void Load()
    {
        _recipes.Clear();
        foreach (var recipe in BalanceCatalog.Read<PracticeRecipe>("profession-practice"))
        {
            if (!TradeSkills.IsCraft(recipe.Skill) || !_resources.ContainsKey(recipe.Resource) || recipe.Amounts?.Length != 4)
            {
                throw new InvalidDataException("Invalid profession practice recipe.");
            }
            foreach (int amount in recipe.Amounts)
            {
                if (amount is < 1 or > 100) { throw new InvalidDataException("Invalid practice quantity."); }
            }
            _recipes.Add((SkillName)recipe.Skill, recipe);
        }
        if (_recipes.Count != TradeSkills.Crafting.Length) { throw new InvalidDataException("Practice must cover all ten crafts."); }
    }
    public static PracticeRecipe Recipe(SkillName skill) => _recipes.GetValueOrDefault(skill);
    public static string ResourceName(string resource) => resource switch
    {
        "IronIngot" => "Iron Ingots", "Log" => "Logs", "Board" => "Boards", "BlankScroll" => "Blank Scrolls",
        "RawFishSteak" => "Raw Fish Steaks", "MagicEssence" => "Magic Essence", _ => resource
    };
    public static int Band(int baseFixedPoint) => baseFixedPoint is >= 300 and < 700 ? baseFixedPoint / 100 - 3 : -1;
    public static int Chance(int baseFixedPoint) => Band(baseFixedPoint) < 0 ? 0 : 100 - baseFixedPoint % 100;

    internal static bool Attempt(PlayerMobile player, BaseTool tool, int expectedBand, out bool gained, Random random = null)
    {
        if (TryAttempt(player, tool, expectedBand, out gained, random) is { } failure)
        {
            player.SendMessage(failure);
            return false;
        }
        player.SendMessage(gained ? "Practice consumed its ingredients. You gained 0.1 skill." : "Practice consumed its ingredients. No skill gained.");
        return true;
    }

    internal static bool HasTool(PlayerMobile player, BaseTool tool) => tool is { Deleted: false, UsesRemaining: > 0 }
        && (tool.Parent == player || player.Backpack is { } pack && tool.IsChildOf(pack));

    private static string TryAttempt(PlayerMobile player, BaseTool tool, int expectedBand, out bool gained, Random random = null)
    {
        gained = false;
        if (!ClassProfessions.Affected(player) || !ClassProfessions.Ready(player) || !player.CanBeginAction<CraftSystem>()
            || player.NextSkillTime - Core.TickCount > 0)
        {
            return "You can’t practise right now.";
        }
        if (!HasTool(player, tool))
            return "Your tool has worn out or is out of reach.";

        var skillName = tool.CraftSystem.MainSkill;
        var skill = player.Skills[skillName];
        int band = Band(skill.BaseFixedPoint);
        var recipe = Recipe(skillName);
        if (band < 0 || recipe == null || skill.BaseFixedPoint >= skill.CapFixedPoint)
            return "You’ve reached the limit for practice, or your skill is below 30.0.";
        if (band != expectedBand)
            return "The cost of practice changed. Check the new cost before starting again.";
        if (skill.Lock != SkillLock.Up)
            return "Set this skill to increase before practising.";
        if (!ClassProfessions.Active(player, skillName))
            return $"Select {ClassProfessions.Name(skillName)} as your active craft before practising.";
        if (!CraftFacilities.Allows(player, skillName, message: false))
            return "Move within two tiles of a public station for this craft.";
        int badCraft = tool.CraftSystem.CanCraft(player, tool, null);
        if (badCraft != 0)
        {
            player.SendLocalizedMessage(badCraft);
            return "The tool or station can’t be used here.";
        }
        int needed = recipe.Amounts[band];
        var inputs = new List<Item>();
        // Exact types keep practice from consuming a player's colored materials as plain inputs.
        foreach (var item in player.Backpack.FindItemsByType<Item>(true))
        {
            if (item.GetType() != _resources[recipe.Resource] || !item.Movable) { continue; }
            inputs.Add(item);
            needed -= item.Amount;
            if (needed <= 0) { break; }
        }
        if (needed > 0)
            return $"You need {recipe.Amounts[band]} {ResourceName(recipe.Resource)} for the next attempt.";
        int chance = Chance(skill.BaseFixedPoint);
        needed = recipe.Amounts[band];
        foreach (var input in inputs)
        {
            int take = Math.Min(needed, input.Amount);
            input.Consume(take);
            needed -= take;
            if (needed == 0) { break; }
        }
        CraftTransactions.SpendUse(player, tool, random);
        if (tool.UsesRemaining == 0 && tool.BreakOnDepletion) { tool.Delete(); }
        gained = (random ?? Random.Shared).Next(100) < chance;
        if (gained) { skill.BaseFixedPoint++; }
        player.NextSkillTime = Core.TickCount + AttemptInterval;
        return null;
    }

    internal sealed class Batch(PlayerMobile player, BaseTool tool, int attempts, int initialBand, Action<string> finished)
    {
        private readonly Server.Network.NetState _connection = player.NetState;
        private TimerExecutionToken _timer;
        private int _completed, _gained;
        private bool _ended;

        internal void Start() => Tick();

        internal string Cancel()
        {
            _ended = true;
            _timer.Cancel();
            return Summary("Practice stopped.");
        }

        private void Tick()
        {
            _timer = default;
            if (_ended || _connection is not { Running: true } || !ReferenceEquals(player.NetState, _connection))
                return;

            long delay = player.NextSkillTime - Core.TickCount;
            if (delay > 0)
            {
                Timer.StartTimer(TimeSpan.FromMilliseconds(Math.Min(delay, AttemptInterval)), Tick, out _timer);
                return;
            }

            int band = _completed == 0 ? initialBand : Band(player.Skills[tool.CraftSystem.MainSkill].BaseFixedPoint);
            if (TryAttempt(player, tool, band, out bool gained) is { } failure)
            {
                Finish(failure);
                return;
            }

            _completed++;
            if (gained)
                _gained++;
            if (_completed == attempts)
                Finish();
            else
                Timer.StartTimer(TimeSpan.FromMilliseconds(AttemptInterval), Tick, out _timer);
        }

        private void Finish(string reason = null)
        {
            _ended = true;
            finished(Summary(reason));
        }

        private string Summary(string reason) =>
            $"{_completed} of {attempts} attempts. Gained {_gained / 10.0:F1} skill." + (reason == null ? "" : $"\n{reason}");
    }
}
