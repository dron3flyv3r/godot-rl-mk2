using System;
using System.Reflection;
using System.Text;
using Godot;
using GodotRL.Agents;
using GodotRL.Distributed;
using GodotRL.Training;

namespace GodotRL.Bridge;

/// <summary>
/// Test helper for the C#↔GDScript parity test: every name and mirrored enum value in <see cref="RLContract"/> and
/// the slot enums as a Dictionary (section → name → value), so <c>tests/godot/test_contract_parity.gd</c> can
/// compare it with <c>rl_contract.gd</c> without reading internal C#. Loaded by path from that test only.
/// Names are given in GDScript spelling (<c>SetExternal</c> → <c>SET_EXTERNAL</c>).
/// </summary>
public partial class ContractGolden : RefCounted
{
    static readonly Type[] s_enums =
    [
        typeof(CloseSlot), typeof(DecisionSlot), typeof(EpisodeSlot), typeof(RecordSlot),
        typeof(StepOutcome), typeof(EndRequest), typeof(AgentPhase),
        typeof(BehaviorMode), typeof(ProcessRole), typeof(EpisodeResult),
    ];

    public Godot.Collections.Dictionary Names()
    {
        var sections = new Godot.Collections.Dictionary();
        foreach (var section in typeof(RLContract).GetNestedTypes(BindingFlags.Public | BindingFlags.Static))
            sections[section.Name] = NamesOf(section);
        foreach (var type in s_enums)
        {
            var values = new Godot.Collections.Dictionary();
            foreach (string name in Enum.GetNames(type))
                values[Upper(name)] = Convert.ToInt32(Enum.Parse(type, name));
            sections[type.Name] = values;
        }
        return sections;
    }

    static Godot.Collections.Dictionary NamesOf(Type section)
    {
        var names = new Godot.Collections.Dictionary();
        foreach (var field in section.GetFields(BindingFlags.Public | BindingFlags.Static))
            names[Upper(field.Name)] = field.GetValue(null) switch
            {
                StringName name => name.ToString(),
                GodotRL.Keys.Key key => key.Name,
                var value => value?.ToString() ?? "",
            };
        return names;
    }

    static string Upper(string pascal)
    {
        var upper = new StringBuilder();
        for (int i = 0; i < pascal.Length; i++)
        {
            if (i > 0 && char.IsUpper(pascal[i])) upper.Append('_');
            upper.Append(char.ToUpperInvariant(pascal[i]));
        }
        return upper.ToString();
    }
}
