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
        b.AddLabel(22, 375, 0x47E, "Open your craft’s recipe book to practise up to 70.0.");
        b.AddButton(445, 20, 4017, 4019, 0);
    }
}

public sealed class ProfessionPracticeGump : DynamicGump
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
    private ProfessionPracticeGump(PlayerMobile owner, BaseTool tool, int count = 1, string result = null) : base(100, 80)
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
            owner.SendGump(new ProfessionPracticeGump(owner, tool));
    }
    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 360, 300, 5054);
        b.AddLabel(22, 17, 0x481, $"{ClassProfessions.Name(_skill)} practice");
        b.AddButton(312, 17, 4017, 4019, 0);
        b.AddLabel(22, 52, 0x47E, $"Skill {_baseSkill / 10.0:F1} / 70.0");
        if (_batch != null)
        {
            b.AddLabel(22, 83, 0x481, $"Practising {_count:N0} times…");
            b.AddButton(22, 145, 4005, 4007, PracticeButton);
            b.AddLabel(57, 145, 0x481, "Stop");
        }
        else if (_available && _band >= 0 && ProfessionPractice.Recipe(_skill) is { } recipe)
        {
            b.AddLabel(22, 80, 0x47E, $"{recipe.Amounts[_band]} {ProfessionPractice.ResourceName(recipe.Resource)} and one tool use per attempt");
            b.AddLabel(22, 110, 0x481, "Attempts");
            b.AddBackground(99, 107, 75, 25, 3000);
            b.AddTextEntryLimited(105, 110, 60, 20, 0, CountField, _count.ToString(), size: 4);
            b.AddButton(22, 145, 4005, 4007, PracticeButton);
            b.AddLabel(57, 145, 0x481, "Practise");
        }
        if (_result != null)
        {
            string result = WebUtility.HtmlEncode(_result).Replace("\n", "<BR>");
            b.AddHtml(22, 180, 312, 60, $"<BASEFONT COLOR=#FFFFFF>{result}</BASEFONT>");
        }
        b.AddButton(22, 250, 4014, 4015, 1);
        b.AddLabel(57, 250, 0x481, "Back to recipes");
    }

    private void ShowResult(PlayerMobile owner, int count, string result)
    {
        if (owner.NetState is { Running: true })
            owner.SendGump(new ProfessionPracticeGump(owner, _tool, count, result));
    }

    private void StartPractice(PlayerMobile owner, string text)
    {
        if (!int.TryParse(text, out int count) || count is < 1 or > ProfessionPractice.MaxBatch)
        {
            ShowResult(owner, _count, $"Enter a number from 1 to {ProfessionPractice.MaxBatch:N0}.");
            return;
        }

        var menu = new ProfessionPracticeGump(owner, _tool, count);
        menu._batch = new ProfessionPractice.Batch(owner, _tool, count, _band, result => ShowResult(owner, count, result));
        owner.SendGump(menu);
        if (ReferenceEquals(owner.FindGump<ProfessionPracticeGump>(), menu))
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
        if (info.ButtonID == 1)
            WorkshopActions.OpenBook(owner, _tool);
        else if (info.ButtonID == PracticeButton && _band >= 0 && ProfessionPractice.Recipe(_skill) != null)
        {
            StartPractice(owner, info.GetTextEntry(CountField));
        }
    }
}
