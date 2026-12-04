// SPDX-License-Identifier: GPL-3.0-or-later
using System.Collections.Generic;
using ModernUO.Serialization;
using Server;
using Server.Engines.Craft;
using Server.Items;
using Server.Mobiles;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class ImbuingLadle : BaseTool
{
    [Constructible]
    public ImbuingLadle() : base(25, 0x9F8) { }
    public override string DefaultName => "imbuing ladle";
    public override CraftSystem CraftSystem => ImbuingPracticeSystem.Instance;
}

public sealed class ImbuingPracticeSystem : CraftSystem
{
    public static CraftSystem Instance { get; } = new ImbuingPracticeSystem();
    private ImbuingPracticeSystem() : base(1, 1, 1.0) { }
    public override SkillName MainSkill => SkillName.Imbuing;
    public override TextDefinition GumpTitle => "Imbuing";
    public override double GetChanceAtMin(CraftItem item) => 0;
    public override void InitCraftList() { }
    public override void PlayCraftEffect(Mobile from) { }
    public override int PlayEndingEffect(Mobile from, bool failed, bool lostMaterial, bool toolBroken,
        int quality, bool makersMark, CraftItem item) => 0;
    public override int CanCraft(Mobile from, BaseTool tool, System.Type itemType) =>
        tool is { Deleted: false, UsesRemaining: > 0 } && (tool.IsChildOf(from.Backpack) || tool.Parent == from) ? 0 : 1044038;
}

[SerializationGenerator(0)]
public partial class ProfessionInstructor : BaseVendor, IScriptedSpeaker
{
    private readonly List<SBInfo> _stock = new();
    [Constructible]
    public ProfessionInstructor() : base("the professions instructor")
    {
        foreach (byte skill in TradeSkills.Crafting) { SetSkill((SkillName)skill, 100); }
        foreach (byte skill in TradeSkills.Gathering) { SetSkill((SkillName)skill, 100); }
    }
    protected override List<SBInfo> SBInfos => _stock;
    public override void InitSBInfo() { }

    internal bool UsesDialogueTraining =>
        TownMarkets.Profiles?.Find(Serial)?.Site != null && TownMarkets.Role(this) is { } role && TownMarkets.Skill(role) != null;

    private bool HasTinkerClerk => TownMarkets.Profiles?.Find(Serial) is { Role: MarketRole.Tinker, Site: { } site }
        && site.Split('/') is ["Trammel", var town, "Tinker"]
        && TownBuildings.At($"Resident/{town}/SocketArtisan") != null;
    public override bool IsActiveSeller => !HasTinkerClerk && base.IsActiveSeller;
    public override bool IsActiveBuyer => !HasTinkerClerk && base.IsActiveBuyer;

    ushort IScriptedSpeaker.Portrait => TownMarkets.PortraitOf(this);
    bool IScriptedSpeaker.CanTalkTo(PlayerMobile player) => UsesDialogueTraining && ClassProfessions.Affected(player);

    private static string WorkshopMemory(SkillName skill) => skill switch
    {
        SkillName.Blacksmith => "My first customer was the baker. She brought me a bent rake for the oven and a loaf wrapped in a towel. I remember which one I put on the bench and which one I very nearly put in the fire.",
        SkillName.Tailoring => "Keep thy first sleeve. Mine would fit a man with his elbow on backwards. I show it to apprentices who think their first seam had better be perfect.",
        SkillName.Fletching => "I mark each bundle with the name of the archer who ordered it. They can tell their own arrows apart across the yard. Put two orders in one quiver and suddenly they all belong to the better shot.",
        SkillName.Carpentry => "The stools in this shop are all a little different. Every apprentice makes one. Sit down and thou canst tell exactly which of us took the trouble to try ours before calling it finished.",
        SkillName.Alchemy => "Write the label before filling the bottle. My mistress kept a shelf of things she was quite sure she would recognise in the morning. She made me dust that shelf for six years.",
        SkillName.Cooking => "Put a spoon by the door. The first person to come in from the cold has a much better idea how the stew tastes than the cook who has stood over it all day.",
        SkillName.Cartography => "A ferryman once turned my very best map on its side. From his bench in the stern that was how the harbour looked. I have drawn the landing stages a good deal larger ever since.",
        SkillName.Inscribe => "Leave a clean sheet under thy hand. My first commission ended with a splendid blue thumbprint beside the mayor’s name. He said it was the most convincing part of the document.",
        SkillName.Tinkering => "I ask an apprentice to bring me something broken from home. A little girl once brought a music box with one note missing. Her father knew the tune well enough to whistle the note while we listened for the fault.",
        SkillName.Imbuing => "Ask whose hand the piece is for. A customer once brought me her mother’s ring. I spent half the morning discussing its setting before she could get a word in. She wanted to wear it herself.",
        SkillName.Mining => "The person who marks the way back gets the first cup of tea. Everybody remembers the gleam ahead. Fewer remember which fork they took to get there.",
        SkillName.Lumberjacking => "Ask the carter how long his bed is before promising him a load. My first fine length of timber came home in two much less profitable pieces.",
        SkillName.Fishing => "Take a spare bit of line when a child asks to come along. Once they catch a fish they forget everything except the bit about pulling. I still have my father’s spare wound round a cork.",
        _ => "Keep the first thing thou makest. Bring it back in a year and see how much thine eye has learned."
    };

    void IScriptedSpeaker.BeginConversation(PlayerMobile player)
    {
        var skill = TownMarkets.Skill(TownMarkets.Role(this).Value).Value;
        var train = new ScriptedDialogue.Reply("Train", 0, (student, speaker) => ClassProfessions.OpenTraining(student, (BaseCreature)speaker, skill));
        var question = new ScriptedDialogue.Reply("What do you tell an apprentice?", 1);
        var answer = new ScriptedDialogue.Node(WorkshopMemory(skill), [new("Back to lessons", 0)]);
        if (HasTinkerClerk)
        {
            ScriptedDialogue.Show(player, this,
                [new("I teach Tinkering. The shop clerk sells tools, and the socket maker can cut the first socket in a piece of gear.", [train, question]), answer]);
            return;
        }
        ScriptedDialogue.Show(player, this,
        [
            new($"I teach {ClassProfessions.Name(skill)}. If thou wouldst learn, I can give thee a few lessons.",
                [train,
                    new("Buy", 0, (customer, speaker) => ((BaseVendor)speaker).VendorBuy(customer)),
                    new("Sell", 0, (customer, speaker) => ((BaseVendor)speaker).VendorSell(customer)), question]),
            answer
        ]);
    }

    public override void OnDoubleClick(Mobile from)
    {
        if (from is PlayerMobile player && UsesDialogueTraining && ClassProfessions.Affected(player))
            ScriptedDialogue.Open(player, this);
        else
            base.OnDoubleClick(from);
    }

    public override bool OnDragDrop(Mobile from, Item dropped)
    {
        if (dropped is Gold && UsesDialogueTraining && ClassProfessions.Affected(from))
        {
            from.SendMessage("Speak with the trainer to arrange a lesson.");
            return false;
        }
        return base.OnDragDrop(from, dropped);
    }
}
