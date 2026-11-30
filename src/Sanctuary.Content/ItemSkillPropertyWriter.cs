// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Linq;

namespace Sanctuary;

internal sealed record ItemPropertySkill(int Id,string Name,int RequiredLevel,int MaximumLevel);
internal sealed record ItemSkillPropertyCatalog(string ReferenceVersion,int ChargedLevelBits,ItemPropertySkill[] Skills);
internal sealed record ItemSkillPropertyServices(int ItemLevel,int ChargedLevelBits,Func<int,ItemPropertySkill> Lookup);

internal static class ItemSkillProperties
{
    private static readonly Lazy<ItemSkillPropertyCatalog> Catalog=new(()=>
    {
        var c=BalanceCatalog.ReadObject<ItemSkillPropertyCatalog>("item-skill-properties");
        if(c is not{ReferenceVersion:"3.3.93847",ChargedLevelBits:6,Skills:{Length:429}}||c.Skills.Where((s,i)=>s.Id!=i||s.Name==null||(s.Name.Length==0)!=(i==362)
            ||s.RequiredLevel is <0 or >65535||s.MaximumLevel is <0 or >65535).Any())
        {throw new System.IO.InvalidDataException("Invalid current item skill-property metadata");}
        return c;
    });
    internal static ItemPropertySkill Skill(int id)=>id>=0&&id<Catalog.Value.Skills.Length?Catalog.Value.Skills[id]:null;
    internal static int Parameter(NamedProperty property)
    {
        if(property.Parameter is{} parameter)
        {
            int id;
            if(parameter.ValueKind==System.Text.Json.JsonValueKind.Number&&parameter.TryGetInt32(out id)
                ||parameter.ValueKind==System.Text.Json.JsonValueKind.String&&int.TryParse(parameter.GetString(),out id))
            {if(Skill(id)!=null){return id;}}
            else if(parameter.ValueKind==System.Text.Json.JsonValueKind.String)
            {
                var matches=Catalog.Value.Skills.Where(s=>s.Name.Length>0&&string.Equals(s.Name,parameter.GetString(),StringComparison.OrdinalIgnoreCase)).ToArray();
                if(matches.Length==1){return matches[0].Id;}
            }
        }
        throw new System.NotSupportedException("Item proc property has an unresolved source skill: "+property.Parameter);
    }
    internal static ItemSkillPropertyServices ForLevel(int level)=>new(level,Catalog.Value.ChargedLevelBits,Skill);
}

// Complete older property11/19 encoding for a valid item. This produces raw
// event/charge stats; actor registration,triggering and casting are separate.
internal static class ItemSkillPropertyWriter
{
    internal static bool Supports(EquipmentPropertyPlan p)=>p is{Steps.Length:>0}&&Array.TrueForAll(p.Steps,s=>s.Function is 11 or 19);
    private static int Level(EquipmentPropertyInput p,ItemPropertySkill skill,int itemLevel)
    {
        int level=p.Maximum;
        if(level<0)
        {
            int divisor=Math.Max(1,-(Math.Max(1,99-skill.RequiredLevel)/level));
            return Math.Max(1,(itemLevel-skill.RequiredLevel)/divisor);
        }
        if(level==0){return Math.Clamp((itemLevel-skill.RequiredLevel)/4+1,1,skill.MaximumLevel<=0?20:skill.MaximumLevel);}
        return level;
    }

    private static int Capacity(int minimum, int level) => minimum switch
    {
        0 => 5,
        < 0 => Math.Clamp(checked(level * -minimum / 8 - minimum), 1, 255),
        _ => Math.Clamp(minimum, 1, 255)
    };

    internal static (int Rank, int Capacity) ChargeLimits(NamedProperty property, int itemLevel)
    {
        int id = ItemSkillProperties.Parameter(property);
        int minimum = property.SourceMin ?? 0;
        int level = Level(new(minimum, property.SourceMax ?? 0, id), ItemSkillProperties.Skill(id), itemLevel);
        return (level & 63, Capacity(minimum, level));
    }
    internal static int ProcRank(NamedProperty property,NamedPropertyRoll roll,int itemLevel)
    {
        NamedPropertyRuntime.Validate(property,roll);
        if(!NamedPropertyRuntime.ProcArguments(property)||itemLevel is<1 or>787){throw new System.NotSupportedException("Proc rank needs its retained arguments and source item level");}
        int skill=ItemSkillProperties.Parameter(property);return Level(new(roll.Value,roll.Maximum,skill),ItemSkillProperties.Skill(skill),itemLevel)&63;
    }
    internal static void Apply(EquipmentPropertyPlan plan,EquipmentPropertyInput input,ItemSkillPropertyServices metadata,EquipmentPropertyServices target)
    {
        if(!Supports(plan)){throw new NotSupportedException("No encoded skill-property writer for "+plan?.Code);}
        if(metadata is not{Lookup:not null,ItemLevel:>=1 and <=787,ChargedLevelBits:>=1 and <=8}||target==null)
        {throw new ArgumentException("Explicit item level,skill lookup and charge-bit context required");}
        var skill=metadata.Lookup(input.Parameter);if(skill==null){return;}
        int level=Level(input,skill,metadata.ItemLevel);
        foreach(var step in plan.Steps)
        {
            if(step.Function==11)
            {
                int layer=unchecked((ushort)((level&63)+(input.Parameter<<6)));
                EquipmentPropertyWriter.Write(target,input,step.Set,step.Stat,layer,input.Minimum<=0?5:input.Minimum,0,0x40);
            }
            else
            {
                int capacity=Capacity(input.Minimum, level);
                int draw=target.Roll(capacity-capacity/8);
                int value=(capacity<<8)+((draw+capacity/8+1)&255);
                int layer=unchecked((ushort)((level&((1<<metadata.ChargedLevelBits)-1))+(input.Parameter<<metadata.ChargedLevelBits)));
                // Source19 consumes the draw and returns capacity even when
                // stat-list allocation fails; its null-safe setter then skips.
                if(target.GetOrCreateList(0,0x40)){target.SetList(step.Stat,value,layer);}
            }
        }
    }
}
