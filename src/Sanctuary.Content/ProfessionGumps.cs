// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Net;
using Server;
using Server.Engines.Craft;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

public sealed class ProfessionChoiceGump : DynamicGump
{
    private readonly Serial _owner;
    private readonly ClassProfessions.Choice _choice;
    public override bool Singleton => true;
    private ProfessionChoiceGump(PlayerMobile owner, ClassProfessions.Choice choice) : base(100, 80)
    { _owner = owner.Serial; _choice = choice; }
    internal static void DisplayTo(PlayerMobile owner, ClassProfessions.Choice choice)
    {
        if (owner.NetState != null) { owner.SendGump(new ProfessionChoiceGump(owner, choice)); }
    }
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage(); b.AddBackground(0, 0, 510, 290, 5054);
        b.AddLabel(22, 20, 0x481, "Choose your first profession");
        b.AddLabel(22, 58, 0x47E, $"Choose {ClassProfessions.Name(_choice.Skill)}?");
        b.AddHtml(22, 90, 465, 110,
            "<BASEFONT COLOR=#FFFFFF>You can learn only one crafting skill until you find a way to learn more.<BR><BR>Gathering skills remain available. You may cancel and decide later.</BASEFONT>",
            background: false, scrollbar: false);
        b.AddButton(22, 235, 4005, 4007, 1); b.AddLabel(57, 235, 0x481, "Confirm profession");
        b.AddButton(290, 235, 4017, 4019, 0); b.AddLabel(325, 235, 0x481, "Cancel");
    }
    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (sender.Mobile is PlayerMobile player && player.Serial == _owner)
        { ClassProfessions.Respond(player, _choice.Token, info.ButtonID == 1); }
    }
}

public sealed class ProfessionTrainingGump : DynamicGump
{
    private static int Adjustment => 10 * ClassProfessions.GoldPerTenth;
    private readonly ClassProfessions.TrainingQuote _quote;
    private readonly int _amount;
    private bool _answered;
    public override bool Singleton => true;

    private ProfessionTrainingGump(ClassProfessions.TrainingQuote quote, int amount) : base(100, 80)
    {
        _quote = quote;
        _amount = amount;
    }

    internal static void DisplayTo(PlayerMobile owner, ClassProfessions.TrainingQuote quote, int amount) =>
        owner.SendGump(new ProfessionTrainingGump(quote, amount));

    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 390, 215, 5054);
        b.AddLabel(22, 20, 0x481, $"Training in {ClassProfessions.Name(_quote.Skill)}");
        b.AddLabel(22, 52, 0x47E, $"Current skill {_quote.Base / 10.0:F1}   ·   Train up to {Math.Min(300, _quote.Cap) / 10.0:F1}");
        b.AddLabel(22, 76, 0x47E, $"{ClassProfessions.GoldPerTenth} gold per 0.1 skill · Up to {ClassProfessions.TrainingMaximum(_quote)} gold");
        b.AddLabel(22, 114, 0x481, "Gold to spend");
        b.AddButton(148, 113, 4014, 4016, 2);
        b.AddBackground(183, 109, 90, 28, 3000);
        b.AddTextEntry(191, 113, 72, 22, 0, 0, _amount.ToString());
        b.AddButton(278, 113, 4005, 4007, 3);
        b.AddLabel(147, 139, 0x47E, $"-{Adjustment}");
        b.AddLabel(278, 139, 0x47E, $"+{Adjustment}");
        b.AddButton(22, 174, 4005, 4007, 1); b.AddLabel(57, 174, 0x481, "Train");
        b.AddButton(268, 174, 4017, 4019, 0); b.AddLabel(303, 174, 0x481, "Cancel");
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (_answered || sender.Mobile is not PlayerMobile owner || !ClassProfessions.ValidTraining(owner, _quote))
            return;

        _answered = true;
        int maximum = ClassProfessions.TrainingMaximum(_quote);
        int amount = int.TryParse(info.GetTextEntry(0), out int parsed) ? Math.Clamp(parsed, 0, maximum) : 0;
        switch (info.ButtonID)
        {
            case 1:
                if (!ClassProfessions.BuyTraining(owner, _quote, amount))
                    DisplayTo(owner, _quote, amount);
                break;
            case 2:
                DisplayTo(owner, _quote, Math.Max(0, amount - Adjustment));
                break;
            case 3:
                DisplayTo(owner, _quote, Math.Min(maximum, amount + Adjustment));
                break;
        }
    }
}

public sealed class ProfessionGump : DynamicGump
{
    private readonly PlayerMobile _owner;
    public override bool Singleton => true;
    private ProfessionGump(PlayerMobile owner) : base(100, 80) { _owner = owner; }
    public static void DisplayTo(PlayerMobile owner)
    {
        if (owner?.NetState != null && ClassProfessions.Affected(owner)) { owner.SendGump(new ProfessionGump(owner)); }
    }
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        var state = ClassProfessions.Profiles.Find(_owner);
        b.AddPage(); b.AddBackground(0, 0, 500, 435, 5054);
        b.AddLabel(22, 20, 0x481, $"Craft: {ClassProfessions.Name(state.Craft)}");
        b.AddLabel(22, 48, 0x47E, TownRecognition.HasAccess(_owner) ? "Visit a public wardrobe to switch crafts freely" : state.Confirmed ? "First profession confirmed" : "Choice open: use a crafting tool or trainer");
        int y = 85;
        foreach (byte index in TradeSkills.Crafting)
        {
            var skill = _owner.Skills[(SkillName)index];
            b.AddLabel(22, y, 0x481, $"{ClassProfessions.Name((SkillName)index)}: {skill.Base:F1} / {skill.Cap:F1}");
            y += 25;
        }
        b.AddLabel(22, 350, 0x47E, "Mining, Lumberjacking and Fishing stay active.");
        b.AddLabel(22, 375, 0x47E, "Use your tool for practice from 30.0 through 70.0.");
        b.AddButton(445, 20, 4017, 4019, 0);
    }
}

public sealed class ProfessionToolGump : DynamicGump
{
    private const int PracticeButton = 2, CountField = 0;
    private readonly Serial _owner;
    private readonly BaseTool _tool;
    private readonly SkillName _skill;
    private readonly int _baseSkill, _band, _count;
    private readonly bool _available;
    private readonly string _result;
    private ProfessionPractice.Batch _batch;
    private bool _used;
    public override bool Singleton => true;
    private ProfessionToolGump(PlayerMobile owner, BaseTool tool, int count = 1, string result = null) : base(100, 80)
    {
        _owner = owner.Serial; _tool = tool; _skill = tool.CraftSystem.MainSkill;
        _baseSkill = owner.Skills[_skill].BaseFixedPoint;
        _band = ProfessionPractice.Band(_baseSkill);
        _count = count;
        _result = result;
        _available = ClassProfessions.Ready(owner) && ProfessionPractice.HasTool(owner, tool);
    }
    public static void DisplayTo(PlayerMobile owner, BaseTool tool)
    {
        if (owner?.NetState is { Running: true } && ClassProfessions.Ready(owner) && ProfessionPractice.HasTool(owner, tool))
            owner.SendGump(new ProfessionToolGump(owner, tool));
    }
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        bool dedicated = EquipmentRepairs.DedicatedTool(_tool);
        b.AddPage(); b.AddBackground(0, 0, 500, 400, 5054);
        b.AddLabel(22, 20, 0x481, dedicated ? "Equipment repair" : ClassProfessions.Name(_skill));
        b.AddButton(445, 20, 4017, 4019, 0);
        if (dedicated)
            b.AddLabel(22, 55, 0x47E, "Repairs need your craft and a public town workshop.");
        else
        {
            b.AddImageTiled(300, 58, 1, 296, 2624);
            b.AddLabel(22, 55, 0x481, "Crafting");
            BuildPractice(ref b);
            if (_available)
            {
                b.AddButton(22, 95, 4005, 4007, 1);
                b.AddLabel(57, 95, 0x481, _skill == SkillName.Imbuing ? "Work with essence" : "Recipes");
            }
            else
                b.AddLabel(22, 95, 0x47E, "Tool unavailable");
        }
        if (!_available)
            return;
        if (_tool is ScribesPen)
        { b.AddButton(22, 270, 4005, 4007, 10); b.AddLabel(57, 270, 0x481, "Craft rune from mould"); }
        if (_tool is TinkerTools)
        { b.AddButton(22, 260, 4005, 4007, 11); b.AddLabel(57, 260, 0x481, "Upgrade matching socket gems"); }
        if (MaterialProcessing.Supports(_tool))
        {
            int processingY = _tool is TinkerTools ? 285 : 270;
            b.AddButton(22, processingY, 4005, 4007, 3); b.AddLabel(57, processingY, 0x481, "Process materials into scraps");
        }
        if (EquipmentSalvage.Supports(_tool))
        { b.AddButton(22, 310, 4005, 4007, 6); b.AddLabel(57, 310, 0x481, "Salvage gear — no skill, uses or fee"); }
        if (EquipmentRepairs.RepairTool(_tool))
        {
            b.AddButton(22, 345, 4005, 4007, 5); b.AddLabel(57, 345, 0x481, "Repair / recharge equipment");
        }
        if (_tool is TinkerTools)
        { b.AddButton(22, 210, 4005, 4007, 9); b.AddLabel(57, 210, 0x481, "Add one socket — failure destroys gear"); }
    }

    private void BuildPractice(ref DynamicGumpBuilder b)
    {
        b.AddLabel(320, 55, 0x481, "Practice");
        b.AddLabel(320, 87, 0x47E, $"Skill: {_baseSkill / 10.0:F1}");
        if (_batch != null)
        {
            b.AddLabel(320, 118, 0x481, $"Practising {_count:N0} times…");
            b.AddButton(320, 205, 4005, 4007, PracticeButton);
            b.AddLabel(355, 205, 0x481, "Stop");
        }
        else if (_available && _band >= 0 && ProfessionPractice.Recipe(_skill) is { } recipe)
        {
            b.AddLabel(320, 118, 0x47E, $"{recipe.Amounts[_band]} {ProfessionPractice.ResourceName(recipe.Resource)} each");
            b.AddLabel(320, 139, 0x47E, "One tool use each");
            b.AddLabel(320, 168, 0x481, "Attempts");
            b.AddBackground(395, 165, 71, 25, 3000);
            b.AddTextEntryLimited(402, 168, 56, 20, 0, CountField, _count.ToString(), size: 4);
            b.AddButton(320, 205, 4005, 4007, PracticeButton);
            b.AddLabel(355, 205, 0x481, "Practise");
            b.AddLabel(320, 234, 0x47E, "Costs rise by skill band.");
        }
        else if (_available)
        {
            b.AddHtml(320, 118, 159, 64, "<BASEFONT COLOR=#FFFFFF>Available from 30.0 to 70.0 skill.</BASEFONT>",
                background: false, scrollbar: false);
        }
        if (_result != null)
        {
            string result = WebUtility.HtmlEncode(_result).Replace("\n", "<BR>");
            b.AddHtml(320, 261, 160, 90, $"<BASEFONT COLOR=#FFFFFF>{result}</BASEFONT>", background: false, scrollbar: false);
        }
    }

    private void ShowResult(PlayerMobile owner, int count, string result)
    {
        if (owner.NetState is { Running: true })
            owner.SendGump(new ProfessionToolGump(owner, _tool, count, result));
    }

    private void StartPractice(PlayerMobile owner, string text)
    {
        if (!int.TryParse(text, out int count) || count is < 1 or > ProfessionPractice.MaxBatch)
        {
            ShowResult(owner, _count, $"Enter a number from 1 to {ProfessionPractice.MaxBatch:N0}.");
            return;
        }

        var menu = new ProfessionToolGump(owner, _tool, count);
        menu._batch = new ProfessionPractice.Batch(owner, _tool, count, _band, result => ShowResult(owner, count, result));
        owner.SendGump(menu);
        if (ReferenceEquals(owner.FindGump<ProfessionToolGump>(), menu))
            menu._batch.Start();
    }

    public override void OnServerClose(NetState owner) => _batch?.Cancel();

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (_used || sender.Mobile is not PlayerMobile owner || owner.Serial != _owner)
            return;
        _used = true;
        if (_batch != null)
        {
            string result = _batch.Cancel();
            if (info.ButtonID == PracticeButton)
            {
                ShowResult(owner, _count, result);
                return;
            }
        }
        if (info.ButtonID == 0 || !ClassProfessions.Affected(owner) || !ClassProfessions.Ready(owner)
            || !ProfessionPractice.HasTool(owner, _tool) || _tool.CraftSystem.MainSkill != _skill)
            return;
        if (EquipmentRepairs.DedicatedTool(_tool) && info.ButtonID != 5) { return; }
        if (info.ButtonID == 1)
        {
            if (_skill == SkillName.Imbuing)
            {
                if (ClassProfessions.Request(owner, _skill, _tool, true)) { EssenceGump.DisplayTo(owner); }
            }
            else if (ClassProfessions.Request(owner, _skill, _tool, true)) { CraftItem.ShowCraftMenu(owner, _tool.CraftSystem, _tool); }
        }
        else if (info.ButtonID == 11 && _tool is TinkerTools gemTool) { GemUpgradeGump.Target(owner, gemTool); }
        else if (info.ButtonID == 10 && _tool is ScribesPen pen) { RuneCraftGump.Target(owner, pen); }
        else if (info.ButtonID == 9 && _tool is TinkerTools socketTool) { SocketGump.Target(owner, socketTool); }
        else if (info.ButtonID == 6) { EssenceGump.TargetSalvage(owner, _tool); }
        else if (info.ButtonID == 5) { RepairGump.Target(owner, _tool, null); }
        else if (info.ButtonID == 3) { ProcessingGump.Target(owner, _tool); }
        else if (info.ButtonID == PracticeButton && _band >= 0 && ProfessionPractice.Recipe(_skill) != null)
        {
            StartPractice(owner, info.GetTextEntry(CountField));
        }
    }
}
