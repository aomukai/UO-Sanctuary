// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.Linq;
using ModernUO.Serialization;
using Server;
using Server.Gumps;
using Server.Items;
using Server.Mobiles;
using Server.Network;

namespace Sanctuary;

[SerializationGenerator(0)]
public partial class HavenHairStylist : ConversationNpc
{
    internal static readonly Point3D Chair = new(1681, 1572, 20);
    private static readonly Point3D _shopSign = new(1686, 1576, 20);

    public new static void Configure() => EventSink.ServerStarted += Install;

    private static void Install()
    {
        var map = Map.Trammel;
        var stylist = World.Mobiles.Values.OfType<HavenHairStylist>().FirstOrDefault(m => !m.Deleted)
            ?? new HavenHairStylist();
        if (stylist.Map != map || stylist.Location != Chair)
            stylist.MoveToWorld(Chair, map);
        stylist.Home = Chair;

        const string name = "Linnet’s Hair Studio";
        foreach (var sign in map.GetItemsAt<Sign>(_shopSign))
            if (sign.Location == _shopSign && sign.Name == name)
                return;

        new Sign(SignType.BarberShop, SignFacing.North) { Name = name }.MoveToWorld(_shopSign, map);
    }

    [Constructible]
    public HavenHairStylist()
    {
        Name = "Linnet";
        Title = "the hair stylist";
        Female = true;
        Body = 0x191;
        Hue = 0x83EF;
        HairItemID = Hair.BunElf;
        HairHue = 0x45A;
        CantWalk = true;
        Direction = Direction.East;
        AddItem(new PlainDress(0x0522));
        AddItem(new HalfApron(0x0590));
        AddItem(new Shoes(0x0455));
    }

    internal override void BeginConversation(PlayerMobile player)
    {
        if (MercenaryCare.ActiveStoryCompanion(player) is ConversationNpc companion &&
            StylistMirrorGump.CanStyleCompanion(player, this, companion))
        {
            ScriptedDialogue.Show(player, this, [_script[0] with
            {
                Replies = [ _script[0].Replies[0], new($"Style {companion.Name}", 0,
                    (owner, npc) => StylistMirrorGump.Open(owner, (HavenHairStylist)npc, companion)), _script[0].Replies[1] ]
            }, _script[1], _script[2]]);
            return;
        }
        base.BeginConversation(player);
    }

    internal override ushort Portrait => (ushort)NpcPortrait.HavenStylist;
    internal override IReadOnlyList<ScriptedDialogue.Node> Script => _script;
    private static readonly ScriptedDialogue.Node[] _script =
    [
        new("Come, have a look in my mirror. A cut is ten thousand gold, and so is a dye. Trying them on costs thee nothing.",
            [new("Look in the mirror", 0, (player, npc) => StylistMirrorGump.Open(player, (HavenHairStylist)npc)), new("How do you choose a colour?", 1)]),
        new("A woman once brought me a lock of hair in a locket and asked for that exact brown. I mixed three pots before she told me it was her own hair, from when she was twelve. We took it to the window to see it properly.", [new("Did she choose it?", 2)]),
        new("She chose the silver she came in with. Asked me to trim it above her ears so her grandchild could see her earrings. I like a mirror that earns its keep either way.", [])
    ];
}

public sealed class StylistMirrorGump : DynamicGump
{
    private readonly PlayerMobile _owner;
    private readonly HavenHairStylist _stylist;
    private readonly NetState _connection;
    private readonly AppearanceTemplate _look;
    private readonly ConversationNpc _companion;
    private Mobile Subject => (Mobile)_companion ?? _owner;
    private readonly int _originalCut, _originalHue, _cut, _hue;
    private bool _used;
    public override bool Singleton => true;

    private StylistMirrorGump(PlayerMobile owner, HavenHairStylist stylist, AppearanceTemplate look, ConversationNpc companion, int cut, int hue) : base(55, 42)
    {
        _owner = owner;
        _stylist = stylist;
        _connection = owner.NetState;
        _look = look;
        _companion = companion;
        _originalCut = Subject.HairItemID;
        _originalHue = Subject.HairHue;
        _cut = cut;
        _hue = hue;
    }

    internal static bool CanStyleCompanion(PlayerMobile owner, HavenHairStylist stylist, ConversationNpc companion) =>
        companion is { Deleted: false, Alive: true, IsDeadPet: false } && !companion.IsBodyMod
        && MercenaryCare.IsCompanion(owner, companion) && companion.Map == stylist.Map
        && companion.InRange(stylist, PortraitProtocol.NpcInteractionRange) && Math.Abs(companion.Z - stylist.Z) < 16
        && stylist.InLOS(companion) && StylistCatalogue.TryCompanion(companion.Portrait, out _);

    private static bool TrySubject(PlayerMobile owner, HavenHairStylist stylist, ConversationNpc companion, out AppearanceTemplate look)
    {
        look = default;
        if (!ScriptedDialogue.CanTalk(owner, stylist))
            return false;
        if (companion != null)
            return CanStyleCompanion(owner, stylist, companion) && StylistCatalogue.TryCompanion(companion.Portrait, out look);
        ushort id = ClassCreation.Profiles.AppearanceTemplate(owner.Serial);
        return StylistCatalogue.Supports(id) && AppearanceTemplates.TryGet(id, out look) && owner.Female == look.Female
            && owner.Race.RaceID + 1 == look.Race && !owner.IsBodyMod;
    }

    internal static void Open(PlayerMobile owner, HavenHairStylist stylist, ConversationNpc companion = null)
    {
        if (!TrySubject(owner, stylist, companion, out var look))
        {
            owner.SendMessage("Linnet cannot style this face here.");
            return;
        }
        Mobile subject = (Mobile)companion ?? owner;
        int cut = StylistCatalogue.CutIndex(look, subject.HairItemID);
        if (cut < 0)
        {
            owner.SendMessage("Linnet cannot match the current hairstyle.");
            return;
        }
        owner.SendGump(new StylistMirrorGump(owner, stylist, look, companion, cut, subject.HairHue));
    }

    private int Graphic => StylistCatalogue.GetCuts(_look)[_cut].Graphic;
    private int StartingHue => _originalCut == 0 ? (_look.HairHue == 0 ? StylistCatalogue.Hue(Elf, 0) : _look.HairHue) : _originalHue;
    private bool CanPaint => Graphic == 0 || StylistCatalogue.PortraitColumn(_look, _hue) >= 0;
    private int Price => (Graphic == _originalCut ? 0 : StylistCatalogue.Fee)
        + (Graphic != 0 && _hue != StartingHue ? StylistCatalogue.Fee : 0);
    private bool Elf => _look.Race == 2;
    private bool Horns => _look.Race == 3;

    protected override void BuildLayout(ref DynamicGumpBuilder b)
    {
        b.AddPage();
        b.AddBackground(0, 0, 468, 297, 5054);
        b.AddLabel(18, 12, 0x481, _companion == null ? "Linnet's mirror" : $"{_companion.Name} at the mirror");
        b.AddButton(432, 10, 4017, 4019, 0);
        // The client replaces this marker with its matching full portrait.
        b.AddCheckbox(16, 49, 210, 211, false, _companion == null ? (Graphic << 16) | _hue
            : (StylistCatalogue.CompanionMarker << 16) | StylistCatalogue.CompanionPortrait(_look, _cut, _hue));
        b.AddLabel(202, 53, 0x481, Horns ? "Horns" : "Hairstyle");
        b.AddLabel(202, 76, 0x47E, StylistCatalogue.GetCuts(_look)[_cut].Name);
        Button(ref b, 202, 104, 2, "Previous");
        Button(ref b, 324, 104, 3, "Next");
        if (!Horns && Graphic != 0)
        {
            b.AddLabel(202, 143, 0x481, "Colour");
            int dye = StylistCatalogue.DyeIndex(Elf, _hue);
            b.AddLabel(202, 166, 0x47E, dye < 0 ? "Current colour" : StylistCatalogue.Dyes[dye].Name);
            Button(ref b, 202, 194, 4, "Previous");
            Button(ref b, 324, 194, 5, "Next");
        }
        if (Price > 0 && !CanPaint)
            b.AddLabel(202, 250, 0x47E, "Choose a dye to apply this cut.");
        else if (Price > 0)
            Button(ref b, 202, 250, 1, $"Apply · {Price:N0} gold");
        else
            b.AddLabel(202, 250, 0x47E, "Current look");
    }

    private static void Button(ref DynamicGumpBuilder b, int x, int y, int id, string label)
    {
        b.AddButton(x, y, 4005, 4007, id);
        b.AddLabel(x + 35, y, 0x481, label);
    }

    public override void OnResponse(NetState sender, in RelayInfo info)
    {
        if (_used || sender != _connection || sender.Mobile != _owner)
            return;
        _used = true;
        if (info.ButtonID == 0 || !TrySubject(_owner, _stylist, _companion, out var look) || look.Id != _look.Id
            || Subject.HairItemID != _originalCut || Subject.HairHue != _originalHue)
            return;
        int cut = _cut, hue = _hue;
        switch (info.ButtonID)
        {
            case 1:
                if (Price <= 0 || !CanPaint)
                    return;
                if (SanctuaryBanking.TryPay(_owner, Price))
                {
                    Subject.HairItemID = Graphic;
                    if (Graphic != 0)
                        Subject.HairHue = hue;
                    if (_companion == null)
                    {
                        ClassCreation.Profiles.RecordHaircut(_owner.Serial);
                        ScriptedDialogue.SendPortrait(_owner);
                    }
                    else
                    {
                        var state = MercenaryCare.States[_companion.Serial];
                        MercenaryCare.States[_companion.Serial] = state with { Styled = true };
                    }
                    _owner.SendMessage("Linnet shows you your finished look.");
                    return;
                }
                _owner.SendMessage($"You need {Price:N0} gold for this change.");
                break;
            case 2:
            case 3:
                cut = Cycle(cut, info.ButtonID == 3, StylistCatalogue.GetCuts(_look).Length);
                if (Graphic == 0 && hue == 0)
                    hue = StartingHue;
                break;
            case 4 or 5 when !Horns && Graphic != 0:
                int dye = StylistCatalogue.DyeIndex(Elf, hue);
                bool extra = StylistCatalogue.DyeIndex(Elf, StartingHue) < 0;
                int next = Cycle(dye < 0 ? StylistCatalogue.Dyes.Length : dye, info.ButtonID == 5,
                    StylistCatalogue.Dyes.Length + (extra ? 1 : 0));
                hue = next == StylistCatalogue.Dyes.Length ? StartingHue : StylistCatalogue.Hue(Elf, next);
                break;
            default:
                return;
        }
        _owner.SendGump(new StylistMirrorGump(_owner, _stylist, _look, _companion, cut, hue));
    }

    private static int Cycle(int index, bool forward, int count) => (index + (forward ? 1 : count - 1)) % count;
}
