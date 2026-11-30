// SPDX-License-Identifier: GPL-3.0-or-later
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Sanctuary;

public readonly record struct NamedPropertyRoll(string Key, int Value, int Maximum)
{
    // Optional: old saved ranges did not retain property17's independent roll.
    [System.Text.Json.Serialization.JsonIgnore(Condition=System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull)]
    public int? ColdDurationFrames{get;init;}
}

// Source arguments differ between scalar rolls, combat ranges and scaled stats.
// Unknown effects remain in the catalogue and cannot enter live acquisition.
public static class NamedPropertyRuntime
{
    private static readonly HashSet<string> _scalar = new(StringComparer.Ordinal)
    {
        "str", "dex", "enr", "vit", "all-stats", "hp", "mana", "stam", "att", "att%", "ac", "ac%",
        "dmg%", "dmg-min", "dmg-max", "res-all", "res-fire", "res-cold", "res-ltng", "res-pois",
        "swing1", "swing2", "swing3", "cast1", "cast2", "cast3", "move1", "move2", "move3", "block",
        "balance1", "balance2", "balance3", "gold%", "mag%", "lifesteal", "manasteal", "regen", "regen-mana",
        "red-mag", "thorns", "dmg-undead", "ease", "dur", "sock",
        "allskills", "fireskill", "ama", "sor", "nec", "pal", "bar", "dru", "ass", "war", "skilltab", "skill",
        "hp%", "mana%", "regen-stam", "nofreeze", "half-freeze", "res-pois-len", "indestruct", "ethereal",
        "fire-min", "fire-max", "cold-min", "cold-max", "cold-len", "ltng-min", "ltng-max", "pois-min", "pois-max", "pois-len",
        "red-dmg", "red-dmg%", "res-all-max", "res-fire-max", "res-cold-max", "res-ltng-max", "res-pois-max",
        "mana-kill", "heal-kill", "demon-heal", "dmg-demon", "att-undead", "att-demon", "light-thorns", "dmg", "light",
        "deadly", "crush", "openwounds", "noheal", "ignore-ac", "reduce-ac", "ac-miss", "ac-hth", "block2", "block3", "knock",
        "res-mag", "extra-mag", "pierce-mag", "extra-fire", "extra-cold", "extra-ltng", "extra-pois", "pierce-fire", "pierce-cold", "pierce-ltng", "pierce-pois",
        "fade", "bloody", "pierce", "slow", "freeze", "stupidity", "howl", "stamdrain", "rip", "dmg-ac", "rep-dur", "rep-quant", "stack", "dmg-to-mana", "abs-fire", "abs-cold", "abs-ltng", "abs-fire%", "abs-cold%", "abs-ltng%", "addxp", "magicarrow", "explosivearrow"
    };
    private static readonly Dictionary<string, string> _aliases = new(StringComparer.Ordinal)
    {
        ["lifesteal"] = "life-steal%", ["manasteal"] = "mana-steal%", ["regen"] = "replenish-life",
        ["regen-mana"] = "mana-regen%", ["red-mag"] = "magic-reduction", ["dmg-undead"] = "dmg-undead%",
        ["red-dmg%"] = "res-physical", ["red-dmg"] = "physical-reduction", ["dmg-demon"] = "dmg-demon%"
    };
    private static readonly HashSet<string> _range = new(StringComparer.Ordinal) { "dmg-fire", "dmg-ltng", "dmg-cold", "dmg-pois", "dmg-norm", "dmg-mag", "dmg-elem" };
    private static readonly Dictionary<string, string> _scaled = new(StringComparer.Ordinal)
    {
        ["str/lvl"] = "str", ["dex/lvl"] = "dex", ["vit/lvl"] = "vit", ["hp/lvl"] = "hp",
        ["mana/lvl"] = "mana", ["stam/lvl"] = "stam", ["ac/lvl"] = "ac", ["att/lvl"] = "att",
        ["att%/lvl"] = "att%", ["mag%/lvl"] = "mag%", ["gold%/lvl"] = "gold%", ["dmg/lvl"] = "dmg-max",
        ["dmg%/lvl"] = "dmg-max%", ["thorns/lvl"] = "thorns", ["dmg-dem/lvl"] = "dmg-demon%",
        ["dmg-und/lvl"] = "dmg-undead%", ["att-dem/lvl"] = "att-demon", ["att-und/lvl"] = "att-undead",
        ["regen-stam/lvl"] = "regen-stam", ["dmg-cold/lvl"] = "cold-max", ["dmg-ltng/lvl"] = "ltng-max",
        ["deadly/lvl"] = "deadly", ["res-ltng/lvl"] = "res-ltng", ["abs-fire/lvl"] = "abs-fire",
        ["abs-cold/lvl"] = "abs-cold", ["abs-ltng/lvl"] = "abs-ltng", ["dmg-fire/lvl"] = "fire-max"
    };
    public static bool Supported(NamedProperty property) => !property.SourceEnabled
        || property.Code == "state" && property.Parameter?.ToString() == "fullsetgeneric"
        || TrangOulForm.IsLichState(property)
        || property.Code == "aura" && property.Parameter?.ToString() == "Sanctuary"
        || property.Code == "reanimate" && Parameter(property) == 1
            && property.SourceMin is > 0 && property.SourceMin == property.SourceMax
        || property.Code is "charged" or "oskill" && NamedChargeSpells.Supports(property)
        || property.Code is "roguesbow-affix1" or "magdam-rand" || RandomSkill(property) != null
        || _scalar.Contains(property.Code) || _range.Contains(property.Code) || _scaled.ContainsKey(property.Code);

    private static readonly string[] _randomDamageBonuses =
        ["extra-mag", "dmg%", "extra-fire", "extra-cold", "extra-ltng", "extra-pois"];

    internal static (NamedProperty Property, NamedPropertyRoll Roll) DamageChoice(NamedProperty template,NamedPropertyRoll roll)
    {
        string code=_randomDamageBonuses[roll.Maximum];
        return (template with { Code=code, SourceCode=code, SourceMin=roll.Value, SourceMax=roll.Value },
            roll with { Maximum=roll.Value });
    }

    // These properties save the rank in Value and the selected skill or tree in Maximum.
    private static (int Rank, int First, int Last)? RandomSkill(NamedProperty property) => property switch
    {
        { Code: "skill-rand", SourceMin: int first, SourceMax: int last }
            when first >= 0 && last <= ushort.MaxValue && first <= last && Parameter(property) > 0
            => (Parameter(property), first, last),
        { Code: "skilltab-war", SourceMin: 1, SourceMax: 1 } => (1, 21, 23),
        _ => null
    };

    // Retaining raw property11 arguments is separate from admitting an item's
    // complete event/cast route. SourceMin is chance,SourceMax is rank input;
    // reversed,zero and negative arguments are not scalar roll bounds.
    internal static bool ProcArguments(NamedProperty property)=>EquipmentPropertyWriter.Plan(property.Code) is{Steps.Length:>0} plan
        &&plan.Steps.All(s=>s.Function==11);

    public static int Parameter(NamedProperty property) => property.Parameter is { } value
        && value.ValueKind == System.Text.Json.JsonValueKind.Number && value.TryGetInt32(out int number) ? number : 0;

    internal static bool IndependentColdDuration(NamedProperty property)=>property.Code=="dmg-cold"&&Parameter(property)==0;
    internal static int ColdFrames(NamedProperty property,NamedPropertyRoll roll)
        =>IndependentColdDuration(property)&&roll.ColdDurationFrames is{} frames?frames:Parameter(property);

    public static NamedPropertyRoll Roll(string key, NamedProperty template, Random random, int itemLevel = 1)
    {
        if ((!Supported(template)&&!ProcArguments(template)) || !template.SourceEnabled) { throw new InvalidOperationException("A representable named property is required."); }
        if (template.Code == "magdam-rand")
        {
            int choice=random.Next(_randomDamageBonuses.Length);
            return new(key,choice==1?random.Next(20,41):random.Next(3,6),choice);
        }
        if (template.Code == "roguesbow-affix1")
            return new(key, random.Next(1, 4), random.Next(2) == 0 ? 7 : 11);
        if (RandomSkill(template) is { } selection)
            return new(key, selection.Rank, random.Next(selection.First, selection.Last + 1));
        if (template.Code == "charged")
        {
            int capacity = ItemSkillPropertyWriter.ChargeLimits(template, itemLevel).Capacity;
            return new(key, random.Next(capacity / 8 + 1, capacity + 1), capacity);
        }
        if(ProcArguments(template))
        {
            _=ItemSkillProperties.Parameter(template);
            return new(key,template.SourceMin??0,template.SourceMax??0);
        }
        if (_scaled.ContainsKey(template.Code))
        {
            int parameter=Parameter(template);
            if(parameter!=0){return new(key,parameter,parameter);}
            // PropertyFunc17 falls back to min/max when its parameter is0.
            int low=Math.Min(template.SourceMin??0,template.SourceMax??template.SourceMin??0);
            int high=Math.Max(template.SourceMin??0,template.SourceMax??template.SourceMin??0);
            int coefficient=low==high?low:random.Next(low,checked(high+1));
            return new(key,coefficient,coefficient);
        }
        if (template.Code is "rep-dur" or "rep-quant" || template.Code == "sock" && Parameter(template) > 0) { return new(key, Parameter(template), Parameter(template)); }
        int min = template.SourceMin ?? 0, max = template.SourceMax ?? min;
        if (_range.Contains(template.Code))
        {
            var range=new NamedPropertyRoll(key,min,max);
            if(IndependentColdDuration(template))
            {
                int low=Math.Min(min,max),high=Math.Max(min,max);
                range=range with{ColdDurationFrames=low==high?low:random.Next(low,checked(high+1))};
            }
            return range;
        }
        if (max < min) { throw new InvalidDataException("Invalid scalar property range."); }
        int rolled = random.Next(min, checked(max + 1));
        return new(key, rolled, rolled);
    }

    public static void Validate(NamedProperty template, NamedPropertyRoll roll, int itemLevel = 1)
    {
        if ((!Supported(template)&&!ProcArguments(template)) || !template.SourceEnabled) { throw new InvalidDataException("Unsupported saved named property."); }
        int min = template.SourceMin ?? 0, max = template.SourceMax ?? min;
        if (template.Code == "charged")
        {
            var limits = ItemSkillPropertyWriter.ChargeLimits(template, itemLevel);
            if (limits.Rank == 0 || roll.Maximum != limits.Capacity || roll.Value < 0 || roll.Value > roll.Maximum
                || roll.ColdDurationFrames != null)
                throw new InvalidDataException("Saved charges escaped their item definition.");
            return;
        }
        if (template.Code == "magdam-rand")
        {
            if (roll.Maximum < 0 || roll.Maximum >= _randomDamageBonuses.Length || roll.ColdDurationFrames != null
                || (roll.Maximum==1?roll.Value is <20 or >40:roll.Value is <3 or >5))
                throw new InvalidDataException("Saved random damage bonus escaped its source roll.");
            return;
        }
        if (template.Code == "roguesbow-affix1")
        {
            if (roll.Value is < 1 or > 3 || roll.Maximum is not (7 or 11) || roll.ColdDurationFrames != null)
                throw new InvalidDataException("Rogue's Bow skill escaped its two source choices.");
            return;
        }
        if (RandomSkill(template) is { } selection)
        {
            if (roll.Value != selection.Rank || roll.Maximum < selection.First || roll.Maximum > selection.Last || roll.ColdDurationFrames != null)
                throw new InvalidDataException("Saved random skill or tree escaped its definition.");
            return;
        }
        if(ProcArguments(template))
        {
            _=ItemSkillProperties.Parameter(template);
            if(roll.Value!=min||roll.Maximum!=(template.SourceMax??0)||roll.ColdDurationFrames!=null)
            {throw new InvalidDataException("Saved proc arguments escaped their source definition");}
            return;
        }
        if(roll.ColdDurationFrames is{} frames&&(!IndependentColdDuration(template)||frames<0||frames<Math.Min(min,max)||frames>Math.Max(min,max)))
        {throw new InvalidDataException("Saved independent cold duration escaped its property");}
        bool scaledFallback=_scaled.ContainsKey(template.Code)&&Parameter(template)==0;
        bool fixedParameter = _scaled.ContainsKey(template.Code)&&!scaledFallback || template.Code is "rep-dur" or "rep-quant" || template.Code == "sock" && Parameter(template) > 0;
        bool valid = fixedParameter ? roll.Value == Parameter(template) && roll.Maximum == roll.Value
            : scaledFallback ? roll.Maximum==roll.Value&&(roll.Value>=Math.Min(min,max)&&roll.Value<=Math.Max(min,max)
                || min==max&&roll.Value==0) // Load historical missing fixed coefficients without rewriting saves.
            : _range.Contains(template.Code) ? roll.Value == min && roll.Maximum == max
            : roll.Value >= min && roll.Value <= max && roll.Maximum == roll.Value;
        if (!valid) { throw new InvalidDataException("Named property escaped its definition."); }
    }

    public static int Bonus(NamedProperty template, NamedPropertyRoll roll, string code, int level)
    {
        if (template.Code == "magdam-rand")
            return _randomDamageBonuses[roll.Maximum] == code ? roll.Value : 0;
        if (_scaled.TryGetValue(template.Code, out string scaled))
        {
            return scaled == code ? ScaledBonus(template, roll, level, 0) : 0;
        }
        if (template.Code == "all-stats") { return code is "str" or "dex" or "enr" or "vit" ? roll.Value : 0; }
        if (template.Code == "dmg-norm") { return code == "dmg-min" ? roll.Value : code == "dmg-max" ? roll.Maximum : 0; }
        // Keep item_normaldamage distinct for shield-based Smite. Existing weapon
        // endpoints still consume its min/max projection exactly once.
        if (template.Code == "dmg") { return code is "dmg-min" or "dmg-max" or "normal-damage" ? roll.Value : 0; }
        return (_aliases.GetValueOrDefault(template.Code) ?? template.Code) == code ? roll.Value : 0;
    }
    private static int ScaledBonus(NamedProperty template, NamedPropertyRoll roll, int level, int valueShift)
    {
        // The four to-hit suppliers use op param1 (halves); the other
        // registered per-level suppliers use op param3 (eighths).
        int shift = template.Code is "att/lvl" or "att%/lvl" or "att-dem/lvl" or "att-und/lvl" ? 1 : 3;
        int coefficient=roll.Value;
        // Old fixed min/max coefficients were saved as0. Their exact value is
        // recoverable from the unchanged definition,without RNG or mutation.
        if(coefficient==0&&Parameter(template)==0&&template.SourceMin is{} fixedValue
            &&(template.SourceMax??fixedValue)==fixedValue){coefficient=fixedValue;}
        return checked((int)((long)coefficient * Math.Clamp(level, 1, 99) * (1 << valueShift) >> shift));
    }
    internal static int? ScaledDisplayValue(NamedProperty template,NamedPropertyRoll roll,int level)
        =>_scaled.ContainsKey(template.Code)?ScaledBonus(template,roll,level,0):null;
    internal static int Bonus256(NamedProperty template, NamedPropertyRoll roll, string code, int level)
    {
        if (_scaled.TryGetValue(template.Code, out string scaled)) { return scaled == code ? ScaledBonus(template, roll, level, 8) : 0; }
        return checked(Bonus(template, roll, code, level) * 256);
    }

    public static IEnumerable<(string Key, NamedProperty Property)> Templates(NamedItemDefinition item)
    {
        foreach (var property in item.Properties.Where(p => p.SourceEnabled)) { yield return ("p/" + property.Slot, property); }
        foreach (var property in item.AdditionalProperties.Where(p => p.SourceEnabled)) { yield return ("a/" + property.Slot, property); }
    }
}
